// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

namespace AgOpenWeb.Models.State;

/// <summary>
/// Whether the device the app runs on (a phone, a tablet) is the GPS source. Its own receiver is
/// metres out, so it is for seeing where one is on the map: AutoSteer and the sections stay off.
/// Written on the host loop by <c>DeviceLocationService</c> only.
/// </summary>
public sealed class DeviceLocationState
{
    /// <summary>This head can read its device's location (Android).</summary>
    public bool IsAvailable { get; set; }

    /// <summary>The device's location is the GPS source: no steering, no sections.</summary>
    public bool IsOn { get; set; }
}
