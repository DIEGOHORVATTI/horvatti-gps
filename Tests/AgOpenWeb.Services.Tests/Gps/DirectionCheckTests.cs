// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.IO;
using AgOpenWeb.Models;
using AgOpenWeb.Models.Configuration;
using AgOpenWeb.Models.Timing;
using AgOpenWeb.Services.Gps;
using AgOpenWeb.Services.Pipeline;
using NUnit.Framework;

namespace AgOpenWeb.Services.Tests.Gps;

/// <summary>#1143, parts 2 and 3: a one-antenna heading learned the wrong way round (backed out first) is turned round
/// by the first bend or by 100 m at speed, only when the operator chose it and only with AutoSteer off.</summary>
[TestFixture]
public class DirectionCheckTests
{
    private const double Wheelbase = 2.5;
    private ConfigurationStore _config = null!;
    private TestClock _clock = null!;
    private GpsHeadingFusionService _fusion = null!;
    private PoseStep _pose = null!;
    private double _e, _n, _body;       // the rear axle, and the way the tractor really faces (radians)
    private bool _imu, _invertWas;
    private readonly List<string> _said = new();

    [SetUp]
    public void SetUp()
    {
        _config = new ConfigurationStore();
        var c = _config.Connections;
        c.IsDualGps = false; c.MinGpsStep = 0.05; c.FixToFixDistance = 0.5; c.HeadingFusionWeight = 0.3;
        c.ReverseDetection = c.DirectionCheck = true;
        _config.Vehicle.Wheelbase = Wheelbase;
        Clock.Set(_clock = new TestClock());
        _clock.AdvanceSeconds(3600);
        _fusion = new GpsHeadingFusionService(_config);
        _pose = new PoseStep(_config, _fusion);
        _e = 1000; _n = 100; _body = Math.PI / 2; _imu = true; _invertWas = false;
        _said.Clear();
    }

    [TearDown]
    public void TearDown() => Clock.Reset();

    // Drives (below 0: backwards) with the wheels at this angle. Gives how far the heading is from the truth, degrees.
    private double Drive(double metres, double kmh, double wheels = 0, bool autoSteer = false, GpsSentenceType type = GpsSentenceType.Panda)
    {
        double step = kmh / 3.6 * 0.1, off = double.NaN;
        for (double done = 0; done < metres; done += Math.Abs(step))
        {
            _clock.AdvanceMs(100);
            _body += step * Math.Tan(wheels * Math.PI / 180) / Wheelbase;
            _e += step * Math.Sin(_body); _n += step * Math.Cos(_body);
            double imu = (_body * 180 / Math.PI + 200) % 360;
            var data = new GpsData { FixQuality = 4, SentenceType = type, ImuValid = _imu, ImuHeading = _imu ? imu : 0 };
            var pos = new Position { Latitude = 52, Longitude = 5, Easting = _e, Northing = _n, Heading = 0, Speed = Math.Abs(kmh) / 3.6 };
            _pose.WheelsDeg = _invertWas ? -wheels : wheels;
            _pose.Locate(data, ref pos, null, false, 0, 0, autoSteer, out _, out _, out _, out _, out _, out var notice,
                out _, out _, out _, out _, out _);
            if (notice != null) _said.Add(notice);
            off = Math.Abs(((pos.Heading - _body * 180 / Math.PI) % 360 + 540) % 360 - 180);
        }
        return off;
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Backed_out_first_the_first_bend_turns_it_round(bool imu)
    {
        _imu = imu;
        Assert.That(Drive(6, -3), Is.GreaterThan(170), "the first move is taken as forwards");
        Assert.That(Drive(8, -4, wheels: 25), Is.LessThan(15));
        Assert.That(_pose.IsReverse, Is.True);
        Assert.That(_said, Is.EqualTo(new[] { "Heading turned round: the first bend showed the tractor is reversing." }));
        Drive(4, 4);
        Assert.That(Drive(20, 6), Is.LessThan(5), "then forwards");
        Assert.That(_pose.IsReverse, Is.False);
    }

    [Test]
    public void Off_it_does_nothing()
    {
        Assert.That(new ConfigurationStore().Connections.DirectionCheck, Is.False, "the operator's choice");
        _config.Connections.DirectionCheck = false;
        Drive(6, -3); Drive(8, -4, wheels: 25);
        Assert.That(Drive(150, 10), Is.GreaterThan(170));
        Assert.That(_said, Is.Empty);
    }

    [Test]
    public void A_heading_that_is_right_is_left_alone([Values(true, false)] bool imu)
    {
        _imu = imu;
        Drive(6, 4); Drive(8, 5, wheels: 25); Drive(8, 5, wheels: -25);
        Drive(8, -4, wheels: 20);
        Drive(4, 4);
        Assert.That(Drive(200, 10), Is.LessThan(5));
        Assert.That(_said, Is.Empty);
    }

    [Test]
    public void A_hundred_metres_at_speed_turn_it_round_with_no_wheel_angle()
    {
        Drive(6, -3);
        Assert.That(Drive(80, 10), Is.GreaterThan(170), "not yet");
        Assert.That(Drive(40, 10), Is.LessThan(5));
        Assert.That(_pose.IsReverse, Is.False);
        Assert.That(_said, Has.Count.EqualTo(1));
    }

    [Test]
    public void Backing_slowly_for_long_is_no_proof()
    {
        Drive(6, 4);
        Assert.That(Drive(150, -6), Is.LessThan(5));
        Assert.That(_pose.IsReverse, Is.True);
        Assert.That(_said, Is.Empty);
    }

    [Test]
    public void With_AutoSteer_on_it_waits_and_says_so()
    {
        Drive(6, -3);
        Assert.That(Drive(130, 10, autoSteer: true), Is.GreaterThan(170), "the steering is not turned round under the operator");
        Assert.That(_said, Has.Count.EqualTo(1));
        Assert.That(Drive(1, 10), Is.LessThan(5));
        Assert.That(_said, Has.Count.EqualTo(2));
    }

    [Test]
    public void A_sensor_with_the_wrong_sign_is_put_right_by_the_travel()
    {
        _invertWas = true;
        Drive(6, 4);
        Assert.That(Drive(8, 5, wheels: 25), Is.GreaterThan(160), "the bend is read the wrong way round");
        Assert.That(Drive(130, 10), Is.LessThan(5));
        Assert.That(_said[^1], Does.Contain("check Invert WAS"));
        Drive(8, 5, wheels: 25);
        Assert.That(Drive(20, 6), Is.LessThan(5), "no bend is believed any more");
    }

    [Test]
    public void After_Reset_Direction_no_bend_says_otherwise()
    {
        _invertWas = true;
        Drive(6, 4);
        _fusion.ResetDirection();
        Drive(6, 4); Drive(8, 5, wheels: 25);
        Assert.That(Drive(20, 6), Is.LessThan(5));
        Assert.That(_said, Is.Empty);
    }

    [Test]
    public void The_simulator_and_Dual_GPS_are_left_alone()
    {
        Drive(6, -3, type: GpsSentenceType.Simulator);
        Assert.That(Drive(130, 10, type: GpsSentenceType.Simulator), Is.GreaterThan(170));
        Assert.That(_said, Is.Empty);
        _config.Connections.IsDualGps = true;
        Assert.That(_fusion.TurnRound(), Is.False);
    }
}
