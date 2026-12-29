// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using Android.Content;
using Android.Locations;
using Android.OS;
using AgOpenWeb.Services.Interfaces;

namespace AgOpenWeb.Android.Services;

/// <summary>
/// The phone's or tablet's own location. Asks for leave when it is started; Android gives positions only
/// while the app is on screen (no background location is asked for). Everything here runs on the UI thread.
/// </summary>
internal sealed class AndroidLocationSource : Java.Lang.Object, ILocationListener, IDeviceLocationSource
{
    private readonly Handler _ui = new(Looper.MainLooper!);
    private Action<DeviceFix>? _fix;
    private Action<DeviceLocationFailure>? _failed;

    private static LocationManager? Manager =>
        global::Android.App.Application.Context.GetSystemService(Context.LocationService) as LocationManager;

    public void Start(Action<DeviceFix> fix, Action<DeviceLocationFailure> failed) => _ui.Post(() =>
    {
        (_fix, _failed) = (fix, failed);
        MainActivity.AskForLocation(granted =>
        {
            if (!ReferenceEquals(_fix, fix)) return; // turned off while the question was up
            if (!granted) { failed(DeviceLocationFailure.NoPermission); return; }
            try { Listen(failed); }
            catch (Java.Lang.Exception ex)
            {
                Console.WriteLine($"[location] not started: {ex.Message}");
                failed(DeviceLocationFailure.SwitchedOff);
            }
        });
    });

    private void Listen(Action<DeviceLocationFailure> failed)
    {
        // The system's own mix of GPS and networks finds a place indoors too; before Android 12, the GPS.
        var manager = Manager;
        string provider = OperatingSystem.IsAndroidVersionAtLeast(31) && manager?.IsProviderEnabled(LocationManager.FusedProvider) == true
            ? LocationManager.FusedProvider : LocationManager.GpsProvider;
        if (manager?.IsProviderEnabled(provider) != true) { failed(DeviceLocationFailure.SwitchedOff); return; }
        manager.RequestLocationUpdates(provider, 1000, 0f, this, Looper.MainLooper);
    }

    public void Stop() => _ui.Post(() =>
    {
        (_fix, _failed) = (null, null);
        Manager?.RemoveUpdates(this);
    });

    public void OnLocationChanged(Location location) => _fix?.Invoke(new DeviceFix(
        location.Latitude, location.Longitude, location.HasAltitude ? location.Altitude : 0,
        location.HasSpeed ? location.Speed : 0, location.HasBearing ? location.Bearing : null));

    public void OnProviderDisabled(string provider) => _failed?.Invoke(DeviceLocationFailure.SwitchedOff);

    public void OnProviderEnabled(string provider) { }

    public void OnStatusChanged(string? provider, Availability status, Bundle? extras) { }
}
