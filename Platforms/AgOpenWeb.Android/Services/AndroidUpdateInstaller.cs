// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using System.IO;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Provider;
using AgOpenWeb.Models;
using AgOpenWeb.Services.Interfaces;
using AgOpenWeb.Services.Update;

namespace AgOpenWeb.Android.Services;

/// <summary>
/// Hands the downloaded APK to Android's package installer, which asks the operator and refuses an APK that is not
/// signed with this app's key. The first time, Android wants the operator to allow this app to install.
/// </summary>
internal sealed class AndroidUpdateInstaller : IUpdateInstaller
{
    internal static Action<OperatorText>? Tell { get; private set; }

    public string? AssetName => "agopenweb-android.apk";

    public void Install(string path, Action<OperatorText> tell)
    {
        Tell = tell;
        var context = global::Android.App.Application.Context;
        var packages = context.PackageManager!;
        if (OperatingSystem.IsAndroidVersionAtLeast(26) && !packages.CanRequestPackageInstalls())
        {
            context.StartActivity(new Intent(Settings.ActionManageUnknownAppSources,
                global::Android.Net.Uri.Parse("package:" + context.PackageName)).AddFlags(ActivityFlags.NewTask));
            tell(UpdateService.AllowInstalls);
            return;
        }

        var installer = packages.PackageInstaller;
        int id = installer.CreateSession(new PackageInstaller.SessionParams(PackageInstallMode.FullInstall));
        using var session = installer.OpenSession(id);
        using (var from = File.OpenRead(path))
        using (var to = session.OpenWrite("app", 0, from.Length))
        {
            from.CopyTo(to);
            session.Fsync(to);
        }
        // Mutable: the installer adds its answer to the intent. It names the receiver, so no other app gets it.
        var flags = PendingIntentFlags.UpdateCurrent;
        if (OperatingSystem.IsAndroidVersionAtLeast(31)) flags |= PendingIntentFlags.Mutable;
        var answer = PendingIntent.GetBroadcast(context, id, new Intent(context, typeof(UpdateAnswerReceiver)), flags)!;
        session.Commit(answer.IntentSender);
    }
}

/// <summary>What the package installer says: its question to put on the screen, or that it did not install.</summary>
[BroadcastReceiver(Exported = false)]
internal sealed class UpdateAnswerReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null || intent == null) return;
        int status = intent.GetIntExtra(PackageInstaller.ExtraStatus, (int)PackageInstallStatus.Failure);
        if (status == (int)PackageInstallStatus.PendingUserAction)
        {
#pragma warning disable CA1422 // the typed overload is Android 13's
            var question = intent.GetParcelableExtra(Intent.ExtraIntent) as Intent;
#pragma warning restore CA1422
            if (question != null) context.StartActivity(question.AddFlags(ActivityFlags.NewTask));
        }
        else if (status != (int)PackageInstallStatus.Success)
        {
            Console.WriteLine($"[update] not installed: {status} {intent.GetStringExtra(PackageInstaller.ExtraStatusMessage)}");
            AndroidUpdateInstaller.Tell?.Invoke(UpdateService.NotInstalled);
        }
    }
}
