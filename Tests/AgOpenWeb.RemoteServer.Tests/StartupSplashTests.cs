// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SkiaSharp;

namespace AgOpenWeb.RemoteServer.Tests;

/// <summary>
/// While the app starts, every head shows the app's mark above its name, on Android, iOS and the desktop
/// window alike. The mark is the app icon's, read from the RemoteServer assembly (<see cref="StartupSplash"/>).
/// </summary>
[TestFixture]
public class StartupSplashTests
{
    [Test]
    public void The_logo_is_the_apps_own_logo()
    {
        var png = StartupSplash.Logo;
        Assert.That(png, Is.Not.Null, "the logo is read from the assembly");
        var onDisk = File.ReadAllBytes(Path.Combine(RepoRoot(), "Shared", "AgOpenWeb.RemoteServer", "wwwroot", "icons", "startup-logo.png"));
        Assert.That(png, Is.EqualTo(onDisk), "the start-up logo, as Tools/app-icons.py makes it");
        using var logo = SKBitmap.Decode(png);
        Assert.That(logo, Is.Not.Null, "it decodes");
        Assert.That((logo.Width, logo.Height), Is.EqualTo((512, 512)), "square, as every head shows it");
        Assert.That(logo.Width, Is.GreaterThanOrEqualTo(StartupSplash.LogoSize * 2), "sharp at 2x the size it is shown");
        Assert.That(logo.GetPixel(0, 0).Alpha, Is.EqualTo(0), "the logo cut out, so it sits on the splash's ink");
        AppIconTests.AssertIsTheLogo(logo, "the splash's logo");
    }

    [Test]
    public void The_splash_shows_the_whole_mark()
    {
        using var logo = SKBitmap.Decode(StartupSplash.Logo);
        var (left, top, right, bottom) = Opaque(logo);
        Assert.That(left > 0 && top > 0 && right < logo.Width - 1 && bottom < logo.Height - 1, Is.True,
            "nothing of the mark touches the picture's edge: none of it cut off");
        Assert.That((double)(right - left + 1) / (bottom - top + 1), Is.InRange(1.25, 1.5), "the two t's, wider than they are tall");
    }

    [Test]
    public void The_desktop_splash_page_shows_the_logo_above_its_text()
    {
        var html = StartupSplash.Html(StartupSplash.StartingText);
        var img = Regex.Match(html, "<img src=\"data:image/png;base64,([A-Za-z0-9+/=]+)\" alt=\"Horvatti GPS\" width=\"" + StartupSplash.LogoSize + "\" height=\"" + StartupSplash.LogoSize + "\">");
        Assert.That(img.Success, Is.True, "the logo, inline: the page is loaded before any server is up");
        Assert.That(Convert.FromBase64String(img.Groups[1].Value), Is.EqualTo(StartupSplash.Logo), "the app's logo");
        int text = html.IndexOf("<p>" + StartupSplash.StartingText + "</p>", StringComparison.Ordinal);
        Assert.That(text, Is.GreaterThan(img.Index), "the text under the logo");
        Assert.That(html, Does.Contain("background:#0d0d0f"), "on the brand's ink");

        var escaped = StartupSplash.Html("<b>port 5174 in use</b>");
        Assert.That(escaped, Does.Contain("&lt;b&gt;port 5174 in use&lt;/b&gt;"), "the text is written as text, never markup");
    }

    [Test]
    public void A_start_that_failed_shows_its_reason_without_the_logo()
    {
        // The splash is centred with nothing holding it on the screen: the logo, its gap and a long reason
        // taller than the window cut off the text the operator has to read (Chris's review of #1119).
        Assert.That(StartupSplash.Html(StartupSplash.StartingText), Does.Contain("<img"), "starting: the logo");
        var failed = StartupSplash.Html("Horvatti GPS failed to start.\n\nport 5174 in use", showLogo: false);
        Assert.That(failed, Does.Not.Contain("<img"), "failed: no logo");
        Assert.That(failed, Does.Contain("<p>Horvatti GPS failed to start.\n\nport 5174 in use</p>"), "the reason, alone");

        var root = RepoRoot();
        var desktop = File.ReadAllText(Path.Combine(root, "Platforms", "AgOpenWeb.Desktop", "Launcher", "WebViewLauncher.cs"));
        Assert.That(desktop, Does.Contain("LauncherEntry.SplashHtml($\"Horvatti GPS failed to start.\\n\\n{msg}\", showLogo: false)"),
            "the desktop window's page when the start failed");
        var android = File.ReadAllText(Path.Combine(root, "Platforms", "AgOpenWeb.Android", "MainActivity.cs"));
        Assert.That(ShowSplashError(android), Does.Contain("_splashLogo.Visibility = ViewStates.Gone"), "Android hides the logo");
        var ios = File.ReadAllText(Path.Combine(root, "Platforms", "AgOpenWeb.iOS", "LauncherViewController.cs"));
        Assert.That(ShowSplashError(ios), Does.Contain("_splashLogo.Hidden = true"), "iOS hides the logo");
        foreach (var head in new[] { android, ios })
            Assert.That(head, Does.Contain("_splashLogo = logo;"), "the logo the splash shows is the one hidden");
    }

    [Test]
    public void Every_head_shows_the_logo_while_it_starts()
    {
        var root = RepoRoot();
        var desktop = File.ReadAllText(Path.Combine(root, "Platforms", "AgOpenWeb.Desktop", "Launcher", "LauncherEntry.cs"));
        Assert.That(desktop, Does.Contain("SplashHtml(string text, bool showLogo = true) => AgOpenWeb.RemoteServer.StartupSplash.Html(text, showLogo)"),
            "the desktop window's page");

        var android = File.ReadAllText(Path.Combine(root, "Platforms", "AgOpenWeb.Android", "MainActivity.cs"));
        Assert.That(android, Does.Contain("AgOpenWeb.RemoteServer.StartupSplash.Logo")
            .And.Contain("BitmapFactory.DecodeByteArray(png, 0, png.Length)")
            .And.Contain("splash.AddView(logo, new LinearLayout.LayoutParams(size, size)"), "Android's splash");
        Assert.That(android.IndexOf("splash.AddView(logo", StringComparison.Ordinal),
            Is.LessThan(android.IndexOf("splash.AddView(splashText", StringComparison.Ordinal)), "Android: the logo above the text");

        var ios = File.ReadAllText(Path.Combine(root, "Platforms", "AgOpenWeb.iOS", "LauncherViewController.cs"));
        Assert.That(ios, Does.Contain("AgOpenWeb.RemoteServer.StartupSplash.Logo")
            .And.Contain("UIImage.LoadFromData(NSData.FromArray(png))"), "iOS's splash");
        Assert.That(ios.IndexOf("stack.AddArrangedSubview(logo)", StringComparison.Ordinal),
            Is.LessThan(ios.IndexOf("stack.AddArrangedSubview(splashText)", StringComparison.Ordinal)).And.GreaterThan(0),
            "iOS: the logo above the text");

        foreach (var head in new[] { android, ios })
            Assert.That(head, Does.Not.Contain("Text = \"Starting AgOpenWeb…\""), "the text alone, as before, is gone");
    }

    /// <summary>A head's <c>ShowSplashError</c> method, from its signature to the next member.</summary>
    private static string ShowSplashError(string source)
    {
        int start = source.IndexOf("private void ShowSplashError(", StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThan(0), "the head has ShowSplashError");
        int end = source.IndexOf("\n    }", start, StringComparison.Ordinal);
        Assert.That(end, Is.GreaterThan(start), "its end");
        return source.Substring(start, end - start);
    }

    private static (int Left, int Top, int Right, int Bottom) Opaque(SKBitmap image)
    {
        int left = image.Width, top = image.Height, right = -1, bottom = -1;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (image.GetPixel(x, y).Alpha > 128)
                {
                    left = Math.Min(left, x); right = Math.Max(right, x);
                    top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
        Assert.That(right, Is.GreaterThanOrEqualTo(0), "a picture");
        return (left, top, right, bottom);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AgOpenWeb.sln")))
            dir = dir.Parent;
        Assert.That(dir, Is.Not.Null, "Could not locate repo root (AgOpenWeb.sln) from test base dir.");
        return dir!.FullName;
    }
}
