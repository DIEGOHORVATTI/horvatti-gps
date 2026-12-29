// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using AgOpenWeb.Services.Interfaces;
using AgOpenWeb.Models.Pipeline;
using AgOpenWeb.ViewModels;
using AgOpenWeb.ViewModels.LineTune;

namespace AgOpenWeb.RemoteWiring;

/// <summary>
/// Tuning on the line (the AutoSteer page), made on first use and fed one sample per GPS cycle while it runs.
/// Thread: the run lives on the host loop; the cycle's worker only asks whether it is active and posts the result.
/// </summary>
internal static class LineTuneWiring
{
    public static Lazy<LineTuneViewModel> For(MainViewModel vm, IServiceProvider services, IUiDispatcher dispatcher) => new(() =>
    {
        var pipeline = services.GetRequiredService<IGpsPipelineService>();
        var log = services.GetService<ILoggerFactory>()?.CreateLogger("AgOpenWeb.LineTune");
        var tune = new LineTuneViewModel(pipeline, services.GetRequiredService<IPipelineIntents>(),
            services.GetRequiredService<IConfigurationService>())
        {
            // What the run did: a bug report otherwise shows only the line jumping 0.30 m.
            Log = line => log?.LogInformation("[Line tune] {Line}", line),
        };
        pipeline.CycleCompleted += result =>
        {
            if (tune.Active) dispatcher.Post(() => tune.OnCycle(result, vm.SelectedTrack));
        };
        return tune;
    });
}
