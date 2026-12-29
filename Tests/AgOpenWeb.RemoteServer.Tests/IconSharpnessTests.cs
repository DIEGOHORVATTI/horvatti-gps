// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SkiaSharp;

namespace AgOpenWeb.RemoteServer.Tests;

/// <summary>
/// The app's icons are drawn in one style by <c>Tools/icones.mjs</c>: large enough to stay sharp on a screen at 200 %,
/// none left over from AgOpenGPS, and shown on the day theme with light and dark changed places.
/// </summary>
[TestFixture]
public class IconSharpnessTests
{
    // not icons: the brand's, the ground and the vehicles on the map
    private static readonly string[] NotDrawn =
    {
        "ArticulatedFrontAoG", "ArticulatedRearAoG", "FrontWheels", "GroundTextureDark", "GroundTextureLight",
        "HarvesterAoG", "ToolAxle", "TractorAoG", "DrillBody", "DrillHeadstock", "SprayerBoom", "SprayerTank", "appicon-192", "appicon-512", "appicon-maskable-512", "apple-touch-icon", "startup-logo",
    };

    [Test]
    public void Every_icon_is_one_the_tool_draws_large_and_not_blank()
    {
        var root = RepoRoot();
        var tool = File.ReadAllText(Path.Combine(root, "Tools", "icones.mjs"));
        var files = Directory.GetFiles(Path.Combine(root, "Shared", "AgOpenWeb.RemoteServer", "wwwroot", "icons"), "*.*")
            .Where(f => !f.EndsWith(".txt") && !NotDrawn.Contains(Path.GetFileNameWithoutExtension(f))).ToList();
        Assert.That(files, Has.Count.GreaterThan(150));
        foreach (var file in files)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            Assert.That(Path.GetExtension(file), Is.EqualTo(".png"), name);
            Assert.That(Regex.IsMatch(tool, $@"(^  |, ){Regex.Escape(name)}: ", RegexOptions.Multiline), name + " is drawn by Tools/icones.mjs");
            using var icon = SKBitmap.Decode(file);
            Assert.That(icon, Is.Not.Null, name);
            Assert.That(icon.Width, Is.GreaterThanOrEqualTo(256), name);
            Assert.That(icon.Height, Is.GreaterThanOrEqualTo(180), name);
            int ink = 0;
            for (var y = 0; y < icon.Height; y += 2)
                for (var x = 0; x < icon.Width; x += 2)
                    if (icon.GetPixel(x, y).Alpha > 128) ink++;
            int all = (icon.Width / 2) * (icon.Height / 2);
            Assert.That(ink, Is.InRange(all / 50, all * 95 / 100), name + " has a drawing in it");
        }
    }

    // On is green and off is red (AutoSteer, the U-turn), as they were: the colour is what the operator reads first.
    [TestCase("AutoSteerOn", 'g'), TestCase("AutoSteerOff", 'r'), TestCase("AutoSteerGray", '-')]
    [TestCase("YouTurnYes", 'g'), TestCase("YouTurnNo", 'r'), TestCase("SectionMasterOn", 'g')]
    public void The_state_icons_keep_the_colour_of_their_state(string name, char colour)
    {
        using var icon = SKBitmap.Decode(Path.Combine(RepoRoot(), "Shared", "AgOpenWeb.RemoteServer", "wwwroot", "icons", name + ".png"));
        int red = 0, green = 0;
        for (var y = 0; y < icon.Height; y++)
            for (var x = 0; x < icon.Width; x++)
            {
                var c = icon.GetPixel(x, y);
                if (c.Alpha < 200) continue;
                if (c.Red > c.Green + 80) red++;
                if (c.Green > c.Red + 80) green++;
            }
        Assert.That(green > 2000 ? 'g' : red > 2000 ? 'r' : '-', Is.EqualTo(colour));
        Assert.That(colour == 'g' ? red : green, Is.LessThan(200), "and not the other");
    }

    [Test]
    public void By_day_light_and_dark_change_places()
    {
        var css = File.ReadAllText(Path.Combine(RepoRoot(), "Shared", "AgOpenWeb.RemoteServer", "wwwroot", "css", "base.css"));
        Assert.That(css, Does.Contain("[data-theme=\"day\"] img[src^=\"/icons/\"] { filter: invert(1) hue-rotate(180deg)"));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AgOpenWeb.sln"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null, "Could not locate repo root (AgOpenWeb.sln) from test base dir.");
        return dir!.FullName;
    }
}
