// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using AgOpenWeb.Models;
using AgOpenWeb.Models.Configuration;
using AgOpenWeb.Models.Timing;
using AgOpenWeb.Services.Gps;
using AgOpenWeb.Services.Pipeline;

namespace AgOpenWeb.Services.Tests.Gps;

/// <summary>
/// One antenna, and the first move after a start is backing out of the shed (#1143): it was taken as forwards, so the
/// tractor stood 180° out with forwards and reverse swapped. The heading kept where it was parked is the first heading.
/// The tractor here faces east all along; the pose step runs with the real fusion and a file in a folder of the test's.
/// </summary>
[TestFixture]
[NonParallelizable] // sets the global clock
public class ParkedHeadingTests
{
    private const double Faces = 90, Lat = -26, Lon = -52;
    private static readonly double LonPerMetre = 1 / (111_195 * Math.Cos(Lat * Math.PI / 180));

    private ConfigurationStore _config = null!;
    private TestClock _clock = null!;
    private string _dir = null!, _file = null!;
    private PoseStep _pose = null!;
    private GpsHeadingFusionService _fusion = null!;
    private ParkedHeading _parked = null!;
    private double _x;         // the antenna, metres east
    private double? _imuZero;  // what the IMU reads facing east; null: no IMU
    private int _quality;

    [SetUp]
    public void SetUp()
    {
        _dir = Directory.CreateTempSubdirectory("aow-parked-").FullName;
        _file = Path.Combine(_dir, ParkedHeading.FileName);
        _config = new ConfigurationStore();
        var c = _config.Connections;
        c.IsDualGps = false; c.MinGpsStep = 0.05; c.FixToFixDistance = 0.5; c.HeadingFusionWeight = 0.3; c.ReverseDetection = true;
        Clock.Set(_clock = new TestClock());
        _x = 0; _imuZero = 200; _quality = 4;
        SwitchOn();
    }

    [TearDown]
    public void TearDown()
    {
        _parked.Written.Wait();
        Clock.Reset();
        Directory.Delete(_dir, true);
    }

    // The app started: nothing in memory, the file read again. The IMU starts from a new zero.
    private void SwitchOn(double? imuZero = 200)
    {
        _parked?.Written.Wait();
        _imuZero = imuZero;
        _clock.AdvanceSeconds(3600);
        _fusion = new GpsHeadingFusionService(_config);
        _parked = new ParkedHeading(_file);
        _pose = new PoseStep(_config, _fusion, _parked);
    }

    // Drives for this long at this speed (below 0 backing), 10 fixes a second. Gives the heading of the last fix.
    private double Drive(double seconds, double kmh, bool autoSteer = false, GpsSentenceType type = GpsSentenceType.Panda)
    {
        double heading = double.NaN;
        for (int i = 0; i < seconds * 10; i++)
        {
            _clock.AdvanceMs(100);
            _x += kmh / 3.6 * 0.1;
            var data = new GpsData
            {
                FixQuality = _quality, SentenceType = type, ImuValid = _imuZero.HasValue, ImuHeading = _imuZero ?? 0,
            };
            var pos = new Position
            {
                Latitude = Lat, Longitude = Lon + _x * LonPerMetre, Easting = 1000 + _x, Northing = 100,
                Heading = _imuZero ?? 0, Speed = Math.Abs(kmh) / 3.6,
            };
            _pose.Locate(data, ref pos, null, false, 0, 0, autoSteer, out _, out _, out _, out _, out _, out _,
                out _, out _, out _, out _, out _);
            heading = pos.Heading;
        }
        return heading;
    }

    private static double Off(double a) => Math.Abs(((a - Faces) % 360 + 540) % 360 - 180);

    // A day's work with AutoSteer, then parked.
    private void WorkAndPark()
    {
        Drive(5, 3);
        Drive(40, 8, autoSteer: true);
        Drive(4, 0);
        _parked.Written.Wait();
    }

    [TestCase(20.0, TestName = "With_an_IMU_that_starts_from_a_new_zero")]
    [TestCase(null, TestName = "With_no_IMU")]
    public void Backed_out_from_where_it_was_parked_it_faces_the_right_way_and_reads_reverse(double? imuZero)
    {
        WorkAndPark();
        Assert.That(File.Exists(_file), Is.True, "kept");

        SwitchOn(imuZero);
        Assert.That(Off(Drive(3, 0)), Is.LessThan(1), "standing");
        Assert.That(Off(Drive(6, -3)), Is.LessThan(2), "backing");
        Assert.That(_pose.IsReverse, Is.True);
        Drive(1, 0);
        Assert.That(Off(Drive(8, 5)), Is.LessThan(2), "then forwards");
        Assert.That(_pose.IsReverse, Is.False);
        _parked.Written.Wait();
        Assert.That(File.Exists(_file), Is.False, "driven off the spot: not kept for a start elsewhere");
    }

    [Test]
    public void The_IMU_heard_only_after_the_start_is_set_on_the_parked_heading()
    {
        WorkAndPark();
        SwitchOn(null);
        Drive(2, 0);
        _imuZero = 310;
        Assert.That(Off(Drive(1, 0)), Is.LessThan(1));
        Assert.That(Off(Drive(6, -3)), Is.LessThan(2));
        Assert.That(_pose.IsReverse, Is.True);
    }

    [Test]
    public void The_key_off_and_the_tablet_left_on_starts_from_it_too()
    {
        WorkAndPark();
        _clock.AdvanceSeconds(3600); // no fixes: the module and the receiver are off
        _imuZero = 20;
        Assert.That(Off(Drive(1, 0)), Is.LessThan(1));
        Assert.That(Off(Drive(6, -3)), Is.LessThan(2));
        Assert.That(_pose.IsReverse, Is.True);
    }

    [Test]
    public void Parked_again_on_the_way_out_it_is_kept_again()
    {
        WorkAndPark();
        SwitchOn();
        Drive(3, 0); Drive(8, -3); Drive(4, 0); // out of the shed, and switched off there
        SwitchOn(77);
        Drive(1, 0);
        Assert.That(Off(Drive(6, -3)), Is.LessThan(2));
        Assert.That(_pose.IsReverse, Is.True);
    }

    [Test]
    public void Elsewhere_the_first_move_is_taken_as_forwards_as_before()
    {
        WorkAndPark();
        _x += 5; // moved with the app off
        SwitchOn();
        Drive(1, 0);
        Assert.That(Off(Drive(6, -3)), Is.GreaterThan(178));
        Assert.That(_pose.IsReverse, Is.False);
        _parked.Written.Wait();
        Assert.That(File.Exists(_file), Is.False);
    }

    [TestCase(4, 2.0, false, TestName = "Two_metres_off_with_RTK_is_another_spot")]
    [TestCase(1, 2.0, true, TestName = "Two_metres_off_without_RTK_is_the_receiver_wandering")]
    [TestCase(1, 3.5, false, TestName = "Three_and_a_half_metres_off_is_another_spot")]
    public void How_near_is_the_same_spot(int qualityNow, double moved, bool same)
    {
        WorkAndPark();
        _x += moved;
        _quality = qualityNow;
        SwitchOn();
        Drive(1, 0);
        Assert.That(_fusion.HasFirstHeading, Is.EqualTo(same));
    }

    [Test]
    public void A_heading_not_shown_to_be_right_is_not_kept()
    {
        Drive(6, -3); Drive(4, 0);                      // the first move, taken as forwards: it was backing
        Drive(60, 8); Drive(4, 0);                      // no AutoSteer
        Drive(10, 8, autoSteer: true); Drive(4, 0);     // too short
        _parked.Written.Wait();
        Assert.That(File.Exists(_file), Is.False);
    }

    [Test]
    public void Reset_Direction_makes_it_show_itself_right_again()
    {
        Drive(5, 3); Drive(40, 8, autoSteer: true);
        _fusion.ResetDirection();
        Drive(6, -3); Drive(4, 0);
        _parked.Written.Wait();
        Assert.That(File.Exists(_file), Is.False);
    }

    // Turned round by hand and put back on the spot: the kept heading is wrong, and the tap must win over it.
    [Test]
    public void Reset_Direction_on_the_spot_wins_over_the_kept_heading()
    {
        WorkAndPark();
        SwitchOn(20);
        Drive(1, 0);
        _fusion.ResetDirection();
        Drive(2, 0);
        Assert.That(_fusion.HasFirstHeading, Is.False, "not given back while it stands there");
        Assert.That(Off(Drive(6, -3)), Is.GreaterThan(170), "the way it drives off is forwards");
        Assert.That(_pose.IsReverse, Is.False);
    }

    [Test]
    public void The_simulator_and_Dual_GPS_neither_keep_nor_use_it()
    {
        Drive(5, 3, type: GpsSentenceType.Simulator);
        Drive(40, 8, autoSteer: true, type: GpsSentenceType.Simulator);
        Drive(4, 0, type: GpsSentenceType.Simulator);
        _parked.Written.Wait();
        Assert.That(File.Exists(_file), Is.False);

        _x = 0; SwitchOn(); WorkAndPark();
        _config.Connections.IsDualGps = true;
        SwitchOn();
        Drive(1, 0);
        Assert.That(_fusion.HasFirstHeading, Is.False);
    }

    [TestCase("{ not json"), TestCase(""), TestCase("null"), TestCase("{\"Latitude\":900,\"Longitude\":0,\"HeadingDeg\":1,\"FixQuality\":4}")]
    public void A_damaged_file_is_no_file(string text)
    {
        File.WriteAllText(_file, text);
        SwitchOn();
        Drive(1, 0);
        Assert.That(_fusion.HasFirstHeading, Is.False);
        Assert.That(Off(Drive(5, 3)), Is.LessThan(2), "and the start is as before");
    }
}
