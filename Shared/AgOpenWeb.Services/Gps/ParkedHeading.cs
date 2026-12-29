// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using AgOpenWeb.Models.Timing;
using AgOpenWeb.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace AgOpenWeb.Services.Gps;

/// <summary>
/// The way the tractor faced where it was parked, for the next start on that spot (#1143, its first part). With one
/// antenna the first move after a start is taken as forwards, so a tractor that backs out of the shed was drawn 180° out,
/// forwards and reverse swapped, until the operator tapped it. An IMU can't tell: its zero is a new one at every power-up.
/// <list type="bullet">
/// <item><b>Kept</b> (<c>ParkedHeading.json</c>) after <see cref="StandSeconds"/> standing, only when the heading was
/// shown to be right: AutoSteer held the line forwards for <see cref="ShownM"/>, or it came from this file.</item>
/// <item><b>Used</b> as the first heading while standing within <see cref="SameSpotRtkM"/> of there (RTK fixed then and
/// now), else <see cref="SameSpotM"/>; also when the fixes come back after a silence (the key off, the tablet left on).</item>
/// <item><b>Deleted</b> when the tractor drives off the spot: parked anywhere else, the start is as it always was.</item>
/// </list>
/// It never turns a heading round, and does nothing with Dual GPS on, on the simulator or on the device's own location.
/// Limit: turned round and put back on the same spot with the app off, it starts 180° out, until the tap.
/// <para><b>Thread.</b> The GPS cycle's worker only (<see cref="PoseStep"/> calls it round the fusion). The file is read
/// when this is made, before the first fix, and written on the thread pool, one write after the other.</para>
/// </summary>
public sealed class ParkedHeading
{
    public const string FileName = "ParkedHeading.json";
    public const double SameSpotRtkM = 1, SameSpotM = 3;
    public const double StandSeconds = 2, SilenceSeconds = 2;
    public const double ShownM = 50, ShownKmh = 5;
    private const double StandingKmh = 0.5, StartKmh = 1.5; // the fusion takes no first heading under 1.5 km/h

    private sealed record Spot(double Latitude, double Longitude, double HeadingDeg, int FixQuality);

    private readonly string _path;
    private readonly ILogger<ParkedHeading>? _logger;
    private Spot? _spot;          // what the file has
    private Task _write = Task.CompletedTask;

    private bool _shown;          // the heading in use was shown to be right
    private double _shownM;       // the way driven so far that shows it
    private int _learned;         // the fusion's FirstHeadings the above is about
    private bool _hasFix;
    private long _lastFix;        // the monotonic clock
    private double _standing;     // seconds
    private bool _kept;           // written for this stand

    public ParkedHeading(string path, ILogger<ParkedHeading>? logger = null)
    {
        _path = path;
        _logger = logger;
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<Spot>(File.ReadAllText(path)) is { } s
                && Math.Abs(s.Latitude) <= 90 && Math.Abs(s.Longitude) <= 180 && double.IsFinite(s.HeadingDeg)) _spot = s;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger?.LogWarning(ex, "[Heading] The parked heading could not be read: the first move is taken as forwards");
        }
    }

    /// <summary>The last write, for a test to wait on.</summary>
    internal Task Written => _write;

    /// <summary>Before the fusion takes this fix: on the spot, it starts from the heading kept there.</summary>
    public void BeforeFix(IGpsHeadingFusionService fusion, double latitude, double longitude, double speedMs, int fixQuality)
    {
        if (fixQuality <= 0) return;
        long now = Clock.Current.GetTimestamp();
        double since = _hasFix ? Clock.Current.ElapsedSeconds(_lastFix, now) : double.PositiveInfinity;
        _hasFix = true; _lastFix = now;
        bool again = since > SilenceSeconds; // it may have been moved, and the IMU has a new zero
        if (again) { _shown = false; _shownM = 0; _standing = 0; _kept = false; }
        else if (Math.Abs(speedMs) * 3.6 < StandingKmh) _standing += since;
        else { _standing = 0; _kept = false; }

        if (_spot != null && fusion.DirectionByOperator)
        {   // tapped while standing on the spot: the heading kept there is the one the operator says is wrong
            _spot = null;
            Write(null);
        }
        if (_spot is not { } s || !(again || !fusion.HasFirstHeading) || Math.Abs(speedMs) * 3.6 >= StartKmh
            || !OnSpot(s, latitude, longitude, fixQuality)) return;
        fusion.StartFromParked(s.HeadingDeg);
        _learned = fusion.FirstHeadings;
        _shown = _kept = true; // the file has it already
        _logger?.LogInformation("[Heading] Started from the heading the tractor was parked with: {Heading:F0}°", s.HeadingDeg);
    }

    /// <summary>After the fusion took it: whether its heading was shown to be right, and the file kept in step.</summary>
    public void AfterFix(IGpsHeadingFusionService fusion, double latitude, double longitude, double speedMs, int fixQuality,
        double headingDeg, bool autoSteerEngaged, double seconds)
    {
        if (fixQuality <= 0) return;
        if (fusion.FirstHeadings != _learned)
        {   // learned again from a first move taken as forwards (a start, Reset Direction)
            _learned = fusion.FirstHeadings;
            _shown = false; _shownM = 0;
        }
        double kmh = Math.Abs(speedMs) * 3.6;
        if (!_shown)
        {
            _shownM = autoSteerEngaged && !fusion.IsReverse && kmh >= ShownKmh ? _shownM + Math.Abs(speedMs) * seconds : 0;
            _shown = _shownM >= ShownM;
        }
        if (_spot is { } s && kmh >= StandingKmh && !OnSpot(s, latitude, longitude, fixQuality))
        {
            _spot = null;
            Write(null);
        }
        if (_shown && !_kept && _standing >= StandSeconds && double.IsFinite(headingDeg))
        {
            _kept = true;
            _spot = new Spot(latitude, longitude, headingDeg, fixQuality);
            Write(JsonSerializer.Serialize(_spot));
        }
    }

    private static bool OnSpot(Spot s, double latitude, double longitude, int fixQuality)
    {
        const double MetresPerDegree = 111_195;
        double n = (latitude - s.Latitude) * MetresPerDegree;
        double e = (longitude - s.Longitude) * MetresPerDegree * Math.Cos(s.Latitude * Math.PI / 180);
        double within = s.FixQuality == 4 && fixQuality == 4 ? SameSpotRtkM : SameSpotM; // 4 = RTK fixed
        return n * n + e * e <= within * within;
    }

    // Written whole or not at all: a power cut in the middle leaves the old file.
    private void Write(string? json) => _write = _write.ContinueWith(_ =>
    {
        try
        {
            if (json is null) { File.Delete(_path); return; }
            File.WriteAllText(_path + ".tmp", json);
            File.Move(_path + ".tmp", _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger?.LogWarning(ex, "[Heading] The parked heading could not be written");
        }
    }, TaskScheduler.Default);
}
