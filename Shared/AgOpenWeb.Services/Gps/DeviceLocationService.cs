// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using AgOpenWeb.Models;
using AgOpenWeb.Models.State;
using AgOpenWeb.Models.Timing;
using AgOpenWeb.Services.Interfaces;

namespace AgOpenWeb.Services.Gps;

/// <summary>
/// The phone's or tablet's own location as the GPS source, to see where one is on the map without a
/// receiver. It is metres out, so nothing works from it: while it is on, PGN 254 never says steer and
/// no section bit goes out (<see cref="VehicleState.DeviceLocationHoldsWork"/>), whatever the app's
/// buttons say, and the buttons refuse too (<see cref="DeviceLocationState.IsOn"/>).
/// It gives way to a receiver by itself, and it is never saved: each start begins without it.
/// <para>The device gives about one position a second and the app expects ten, so between two of them the
/// position moves on at the last speed and heading.</para>
/// <para>Thread: the host loop owns all of its state. The device's callbacks come on another thread and are
/// posted to it; the control tick sees only the hold, through <see cref="IAutoSteerService"/>.</para>
/// </summary>
public sealed class DeviceLocationService
{
    internal static readonly OperatorText ReceiverMessage = OperatorText.Say("A GPS receiver is sending positions: it is used, not this device's GPS");
    internal static readonly OperatorText GivesWayMessage = OperatorText.Say("This device's GPS is off: a GPS receiver started sending positions");
    internal static readonly OperatorText NoPermissionMessage = OperatorText.Say("This app may not use the device's precise location. Allow it in the system's settings.");
    internal static readonly OperatorText SwitchedOffMessage = OperatorText.Say("Location is switched off on this device. Turn it on and try again.");

    /// <summary>Longer without a position and nothing more is sent: the app then says the GPS is lost.</summary>
    internal static readonly TimeSpan FixLifetime = TimeSpan.FromSeconds(4);
    /// <summary>Slower than this it is the receiver's noise, not a movement.</summary>
    internal const double StandingMps = 0.5;
    private const double CarryOnSeconds = 1.5;
    private const double MetresPerDegree = 111_320;

    private readonly IGpsService _gps;
    private readonly IAutoSteerService _steer;
    private readonly DeviceLocationState _state;
    private readonly IUiDispatcher _loop;
    private readonly IUiTimer _timer;
    private readonly IDeviceLocationSource? _source;
    private DeviceFix? _fix;
    private DateTime _fixAt;
    private double _heading;
    private int _run; // a callback of a run that has ended is dropped

    public DeviceLocationService(IGpsService gps, IAutoSteerService steer, ApplicationState state,
        IUiDispatcher loop, IUiTimerFactory timers, IDeviceLocationSource? source = null)
    {
        (_gps, _steer, _state, _loop, _source) = (gps, steer, state.DeviceLocation, loop, source);
        _state.IsAvailable = source != null;
        _timer = timers.Create();
        _timer.Interval = TimeSpan.FromMilliseconds(100);
        _timer.Tick += (_, _) => Send();
    }

    /// <summary>It is on from now: the simulator, AutoSteer and the sections go off. Before the first position.</summary>
    public event Action? TurnedOn;

    /// <summary>Why it did not go on, or went off by itself, for the operator.</summary>
    public event Action<OperatorText>? Notice;

    public void TurnOn()
    {
        if (_source == null || _state.IsOn) return;
        if (_gps.IsGpsLive) { Notice?.Invoke(ReceiverMessage); return; }

        _steer.SetDeviceLocationHoldsWork(true); // first: nothing may work from what follows
        _state.IsOn = true;
        _fix = null;
        int run = ++_run;
        TurnedOn?.Invoke();
        _timer.Start();
        _source.Start(
            fix => _loop.Post(() => { if (run == _run) Take(fix); }),
            why => _loop.Post(() => { if (run == _run) { TurnOff(); Notice?.Invoke(why == DeviceLocationFailure.SwitchedOff ? SwitchedOffMessage : NoPermissionMessage); } }));
    }

    public void TurnOff()
    {
        if (!_state.IsOn) return;
        _run++;
        _source!.Stop();
        _timer.Stop();
        // Standing still, or the map would go on moving for a second at the last speed.
        if (_fix is { } last && !_gps.IsGpsLive) Send(last with { SpeedMps = 0 });
        _fix = null;
        _state.IsOn = false;
        _steer.SetDeviceLocationHoldsWork(false);
    }

    private void Take(DeviceFix fix)
    {
        if (!double.IsFinite(fix.Latitude) || !double.IsFinite(fix.Longitude)) return;
        if (!(fix.SpeedMps >= StandingMps)) fix = fix with { SpeedMps = 0 };
        else if (fix.HeadingDegrees is { } heading && double.IsFinite(heading)) _heading = heading;
        (_fix, _fixAt) = (fix, Clock.Current.Now);
    }

    private void Send()
    {
        if (!_state.IsOn) return;
        if (_gps.IsGpsLive) { TurnOff(); Notice?.Invoke(GivesWayMessage); return; }
        if (_fix is not { } fix) return;
        var age = Clock.Current.Now - _fixAt;
        if (age > FixLifetime) return;

        double moved = fix.SpeedMps * Math.Clamp(age.TotalSeconds, 0, CarryOnSeconds), h = _heading * Math.PI / 180;
        Send(fix with
        {
            Latitude = fix.Latitude + moved * Math.Cos(h) / MetresPerDegree,
            Longitude = fix.Longitude + moved * Math.Sin(h) / (MetresPerDegree * Math.Max(0.01, Math.Cos(fix.Latitude * Math.PI / 180))),
        });
    }

    private void Send(DeviceFix fix) => _gps.UpdateGpsData(new GpsData
    {
        CurrentPosition = new Position
        {
            Latitude = fix.Latitude, Longitude = fix.Longitude, Altitude = fix.Altitude,
            Heading = _heading, Speed = fix.SpeedMps,
        },
        FixQuality = 1,
        IsValid = true, // the device does not say how many satellites it uses
        Hdop = double.NaN,
        DifferentialAge = double.NaN,
        SentenceType = GpsSentenceType.DeviceLocation,
        Timestamp = Clock.Current.Now,
    });
}
