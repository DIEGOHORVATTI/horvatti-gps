// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using AgOpenWeb.Models.GPS;
using AgOpenWeb.Services.Interfaces;

namespace AgOpenWeb.Services.Gps;

/// <summary>
/// Turns a one-antenna heading round when the driving shows it is the wrong way round (#1143, parts 2 and 3; after
/// StartDirectionService in renatorgr/AgOpenWeb #738). Off unless <c>Connections.DirectionCheck</c> is on: a patent on
/// telling reverse from the steering is in force in some countries (US8798925B2, EP2596380B1), so it is the
/// operator's choice.
/// <list type="bullet">
/// <item><b>The first bend</b> (<see cref="BendDirection"/>): the wheels' side and the way the tractor turns agree going
/// forwards. It checks only a heading nothing has shown yet, and never one the operator set with Reset Direction.</item>
/// <item><b>Travel</b>: nobody backs up <see cref="TravelM"/> at over <see cref="TravelKmh"/>. Read as forwards all that
/// way the heading is right; read as reversing, it is turned round, however it was learned.</item>
/// </list>
/// Turned round only while AutoSteer is off; found with it on, it waits until it goes off.
/// <para><b>Thread.</b> The GPS cycle's worker only (<c>PoseStep</c>). Allocates only when it says something.</para>
/// </summary>
public sealed class DirectionCheck
{
    public const double TravelM = 100, TravelKmh = 7;
    private const double SilenceSeconds = 2; // the key off with the tablet on: it may face another way now

    private enum Found : byte { Nothing, ByBend, ByTravel }

    private readonly BendDirection _bend = new();
    private int _learned = -1;        // the fusion's FirstHeadings the rest is about
    private bool _shown;              // the heading was shown to be right
    private bool _turnedByBend, _bendOff; // travel said the opposite of a bend: the wheel angle is not believed
    private bool _reverse;            // the state the distances and the bend are measured in
    private double _travelled;        // m at speed without a change of way
    private Found _waiting;           // the wrong way round, and not turned yet

    /// <summary>One fix after the fusion took it: turns <paramref name="headingDeg"/> round when it was the wrong way
    /// round, and gives what the operator is to be told, or null.</summary>
    public string? AfterFix(IGpsHeadingFusionService fusion, double easting, double northing, double speedMs, double seconds,
        ref double headingDeg, double wheelsDeg, double wheelbase, bool autoSteerEngaged)
    {
        if (!fusion.HasFirstHeading || fusion.FirstHeadings != _learned || !(seconds <= SilenceSeconds))
        {
            _learned = fusion.HasFirstHeading ? fusion.FirstHeadings : -1;
            _shown = fusion.DirectionByOperator && seconds <= SilenceSeconds;
            _turnedByBend = false;
            _waiting = Found.Nothing;
            Restart(fusion.IsReverse);
            return null;
        }
        if (fusion.IsReverse != _reverse || fusion.IsChangingDirection) Restart(fusion.IsReverse);

        double kmh = Math.Abs(speedMs) * 3.6;
        _travelled = kmh > TravelKmh ? _travelled + Math.Abs(speedMs) * seconds : 0;
        bool far = _travelled >= TravelM;
        string? say = null;
        var found = Found.Nothing;
        if (far && !_reverse)
        {
            _shown = true;
            bool bendWaited = _waiting == Found.ByBend;
            _waiting = Found.Nothing;
            if (bendWaited)
            {
                _bendOff = true;
                say = "Heading left as it is: 100 m driven at over 7 km/h say it is right. Check Invert WAS.";
            }
        }
        else if (far)
        {
            found = Found.ByTravel;
            _bendOff |= _turnedByBend;
        }
        else if (!_shown && !_bendOff && _waiting == Found.Nothing)
        {
            var way = _bend.Add(easting, northing, headingDeg * Math.PI / 180, wheelsDeg, kmh, wheelbase);
            if (way != BendDirection.Way.None)
            {
                if ((way == BendDirection.Way.Reverse) == _reverse) _shown = true;
                else found = Found.ByBend;
            }
        }

        if (found != Found.Nothing && _waiting == Found.Nothing)
        {
            _waiting = found;
            if (autoSteerEngaged)
                say = "The heading looks the wrong way round (forwards and reverse swapped). It is turned round when AutoSteer goes off.";
        }
        if (_waiting == Found.Nothing || autoSteerEngaged) return say;

        bool byBend = _waiting == Found.ByBend;
        _waiting = Found.Nothing;
        if (!fusion.TurnRound()) return say;
        headingDeg = (headingDeg + 180) % 360;
        _learned = fusion.FirstHeadings;
        _shown = true;
        _turnedByBend = byBend;
        Restart(fusion.IsReverse);
        return !byBend
            ? _bendOff ? "Heading turned round: 100 m driven at over 7 km/h read as reversing. A bend had said so: check Invert WAS."
                       : "Heading turned round: 100 m driven at over 7 km/h read as reversing."
            : fusion.IsReverse ? "Heading turned round: the first bend showed the tractor is reversing."
                               : "Heading turned round: the first bend showed the tractor is going forwards.";
    }

    private void Restart(bool reverse)
    {
        _reverse = reverse;
        _travelled = 0;
        _bend.Clear();
    }
}
