// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using AgOpenWeb.Models;
using AgOpenWeb.Models.State;
using AgOpenWeb.Models.Timing;
using AgOpenWeb.Services.AutoSteer;
using AgOpenWeb.Services.Gps;
using AgOpenWeb.Services.Interfaces;
using AgOpenWeb.Services.Threading;
using NSubstitute;
using NUnit.Framework;

namespace AgOpenWeb.Services.Tests.Gps;

/// <summary>The phone's own GPS shows the map and nothing else: no steering, no section, whatever is engaged.</summary>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class DeviceLocationServiceTests
{
    private sealed class Source : IDeviceLocationSource
    {
        public Action<DeviceFix>? Fix;
        public Action<DeviceLocationFailure>? Failed;
        public bool Stopped;
        public void Start(Action<DeviceFix> fix, Action<DeviceLocationFailure> failed) => (Fix, Failed, Stopped) = (fix, failed, false);
        public void Stop() => Stopped = true;
    }

    private sealed class Timers : IUiTimerFactory
    {
        public readonly ManualUiTimer Timer = new();
        public IUiTimer Create() => Timer;
    }

    private readonly IGpsService _gps = Substitute.For<IGpsService>();
    private readonly IAutoSteerService _steer = Substitute.For<IAutoSteerService>();
    private readonly Source _source = new();
    private readonly Timers _timers = new();
    private readonly ApplicationState _state = new();
    private readonly List<GpsData> _sent = new();
    private readonly List<OperatorText> _told = new();

    private DeviceLocationService Make(IDeviceLocationSource? source)
    {
        _gps.ClearReceivedCalls(); _steer.ClearReceivedCalls(); _sent.Clear(); _told.Clear();
        _gps.IsGpsLive.Returns(false);
        _gps.When(g => g.UpdateGpsData(Arg.Any<GpsData>())).Do(c => _sent.Add(c.Arg<GpsData>()));
        var service = new DeviceLocationService(_gps, _steer, _state.DeviceLocation, new InlineUiDispatcher(), _timers, source);
        service.Notice += _told.Add;
        return service;
    }

    [Test]
    public void Nothing_works_from_the_devices_own_position()
    {
        var state = new AgOpenWeb.Models.VehicleState
        {
            IsAutoSteerEngaged = true, GpsValid = true, GuidanceValid = true, SectionStates = ulong.MaxValue,
            DeviceLocationHoldsWork = true,
        };
        var steer = PgnBuilder.BuildAutoSteerPgn(ref state);
        Assert.That(new[] { steer[7], steer[11], steer[12] }, Is.All.Zero, "PGN 254: status and sections");
        var machine = PgnBuilder.BuildMachinePgn(ref state, uturn: 1, hydLift: 2, tram: 3);
        Assert.That(new[] { machine[5], machine[7], machine[8], machine[11], machine[12] }, Is.All.Zero, "PGN 239: U-turn, lift, tramline, sections");
        Assert.That(PgnBuilder.BuildSection64Pgn(ref state, 0)[5..13], Is.All.Zero, "PGN 229: sections");

        state.DeviceLocationHoldsWork = false;
        Assert.That(PgnBuilder.BuildAutoSteerPgn(ref state)[7], Is.EqualTo(1), "a receiver's position steers as before");
        Assert.That(PgnBuilder.BuildSection64Pgn(ref state, 0)[5..13], Is.All.EqualTo(255));
    }

    [Test]
    public void The_hold_is_on_before_the_first_position_and_until_it_is_off()
    {
        var service = Make(_source);
        service.TurnedOn += () =>
        {
            _steer.Received(1).SetDeviceLocationHoldsWork(true);
            Assert.That(_state.DeviceLocation.IsOn, Is.True);
            Assert.That(_sent, Is.Empty);
        };
        service.TurnOn();
        _steer.DidNotReceive().SetDeviceLocationHoldsWork(false);

        service.TurnOff();
        _steer.Received(1).SetDeviceLocationHoldsWork(false);
        Assert.That(_source.Stopped, Is.True);
        Assert.That(_state.DeviceLocation.IsOn, Is.False);
    }

    [Test]
    public void Between_two_positions_it_moves_on_and_stops_when_they_stop()
    {
        var before = Clock.Current;
        var clock = new TestClock(new DateTime(2026, 12, 28, 12, 0, 0));
        Clock.Set(clock);
        try
        {
            var service = Make(_source);
            service.TurnOn();
            _source.Fix!(new DeviceFix(0, -55, 400, 10, 90)); // east at 10 m/s, on the equator
            clock.Advance(TimeSpan.FromSeconds(1));
            _timers.Timer.Fire();
            Assert.That((_sent[^1].CurrentPosition.Longitude + 55) * 111_320, Is.EqualTo(10).Within(0.01));
            Assert.That(_sent[^1].CurrentPosition.Latitude, Is.EqualTo(0).Within(1e-9));
            Assert.That(_sent[^1].IsValid, Is.True);

            _source.Fix!(new DeviceFix(0, -55, 400, 0.2, 200)); // standing: noise neither moves nor turns it
            clock.Advance(TimeSpan.FromSeconds(1));
            _timers.Timer.Fire();
            Assert.That(_sent[^1].CurrentPosition.Speed, Is.Zero);
            Assert.That(_sent[^1].CurrentPosition.Heading, Is.EqualTo(90));

            int sent = _sent.Count;
            clock.Advance(DeviceLocationService.FixLifetime);
            _timers.Timer.Fire();
            Assert.That(_sent, Has.Count.EqualTo(sent), "no more positions: the app must say the GPS is lost");
        }
        finally { Clock.Set(before); }
    }

    [Test]
    public void A_receiver_goes_first()
    {
        var service = Make(_source);
        service.TurnOn();
        _source.Fix!(new DeviceFix(-12.6, -55.8, 400, 3, 10));
        _gps.IsGpsLive.Returns(true);
        _timers.Timer.Fire();
        Assert.That(_state.DeviceLocation.IsOn, Is.False);
        Assert.That(_sent, Is.Empty, "not one position after the receiver's");
        Assert.That(_told, Is.EqualTo(new[] { DeviceLocationService.GivesWayMessage }));

        service.TurnOn();
        Assert.That(_state.DeviceLocation.IsOn, Is.False);
        Assert.That(_told[^1], Is.SameAs(DeviceLocationService.ReceiverMessage));
    }

    [Test]
    public void No_leave_turns_it_off_and_says_why_and_a_late_position_is_dropped()
    {
        var service = Make(_source);
        service.TurnOn();
        var late = _source.Fix!;
        _source.Failed!(DeviceLocationFailure.NoPermission);
        Assert.That(_state.DeviceLocation.IsOn, Is.False);
        Assert.That(_told, Is.EqualTo(new[] { DeviceLocationService.NoPermissionMessage }));
        late(new DeviceFix(-12.6, -55.8, 400, 3, 10));
        _timers.Timer.Fire();
        Assert.That(_sent, Is.Empty);
    }

    [Test]
    public void Without_a_receiver_of_its_own_it_is_not_offered()
    {
        var service = Make(null);
        service.TurnOn();
        Assert.That(_state.DeviceLocation.IsAvailable, Is.False);
        Assert.That(_state.DeviceLocation.IsOn, Is.False);
    }
}
