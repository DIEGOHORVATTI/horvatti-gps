// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;

namespace AgOpenWeb.Models.Configuration;

/// <summary>The roll is zeroed only with the tractor standing: on its way its roll is not its level (#1218).</summary>
public static class RollZeroRule
{
    public const double MovingKmh = 0.5;
    public const string StopFirst = "Stop to zero the roll";

    public static bool Moving(double speedMs) => Math.Abs(speedMs) * 3.6 >= MovingKmh;
}
