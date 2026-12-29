// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using AgOpenWeb.Models;
using AgOpenWeb.Services.Interfaces;
using AgOpenWeb.Services.Update;

namespace AgOpenWeb.Desktop.Services;

/// <summary>
/// Updates the app where the Windows installer put it: the new installer runs, waits for this process to end
/// (<c>/waitpid</c>, deploy/windows/horvatti-gps.iss) and starts the app again. Anywhere else (a folder unpacked by
/// hand, the service, Linux, macOS) the operator is only told of the new version.
/// </summary>
internal sealed class DesktopUpdateInstaller : IUpdateInstaller
{
    /// <summary>Stops the backend, which saves everything, and ends the process. Set by the launcher window.</summary>
    internal static Action? Quit { get; set; }

    public string? AssetName =>
        OperatingSystem.IsWindows() && Quit != null && File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"))
            ? "horvatti-gps-setup-x64.exe" : null;

    public void Install(string path, Action<OperatorText> tell)
    {
        try
        {
            // Through the shell, so that Windows asks for the administrator's leave.
            Process.Start(new ProcessStartInfo(path, $"/SILENT /SUPPRESSMSGBOXES /NORESTART /waitpid={Environment.ProcessId}") { UseShellExecute = true });
        }
        catch (Win32Exception ex) // the operator answered No
        {
            Console.WriteLine($"[update] installer not started: {ex.Message}");
            tell(UpdateService.NotInstalled);
            return;
        }
        Quit?.Invoke();
    }
}
