// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;

namespace AgOpenWeb.Services.Interfaces;

/// <summary>One position from the device's own receiver. No heading while it stands still.</summary>
public readonly record struct DeviceFix(double Latitude, double Longitude, double Altitude, double SpeedMps, double? HeadingDegrees);

/// <summary>Why the device gives no location.</summary>
public enum DeviceLocationFailure
{
    /// <summary>The person did not give leave, or only for the approximate place.</summary>
    NoPermission,
    /// <summary>Location is switched off on the device.</summary>
    SwitchedOff,
}

/// <summary>
/// The location of the device the app runs on, from its system (asking the person for leave first).
/// A head that has one registers it; without one the choice is not offered.
/// </summary>
public interface IDeviceLocationSource
{
    /// <summary>Start; both callbacks may come on any thread. <paramref name="failed"/> says why there is none.</summary>
    void Start(Action<DeviceFix> fix, Action<DeviceLocationFailure> failed);

    void Stop();
}
