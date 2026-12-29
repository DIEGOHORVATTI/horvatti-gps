// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

namespace AgOpenWeb.ViewModels.Tests;

[TestFixture]
public class SimulatorTests
{
    [Test]
    public void IsSimulatorEnabled_CanBeToggled()
    {
        var vm = new MainViewModelBuilder().Build();

        vm.IsSimulatorEnabled = true;
        Assert.That(vm.IsSimulatorEnabled, Is.True);

        vm.IsSimulatorEnabled = false;
        Assert.That(vm.IsSimulatorEnabled, Is.False);
    }

    [Test]
    public void ToggleSimulatorPanelCommand_TogglesPanelVisibility()
    {
        var vm = new MainViewModelBuilder().Build();

        bool initialVisible = vm.IsSimulatorPanelVisible;

        vm.ToggleSimulatorPanelCommand!.Execute(null);

        Assert.That(vm.IsSimulatorPanelVisible, Is.Not.EqualTo(initialVisible));
    }

    [Test]
    public void SimulatorSpeedKph_CanBeSet()
    {
        var vm = new MainViewModelBuilder().Build();

        vm.SimulatorSpeedKph = 15.0;
        Assert.That(vm.SimulatorSpeedKph, Is.EqualTo(15.0));
    }

    /// <summary>
    /// The app was closed with the simulator at -10 km/h. It opened moving by itself, that number taken as
    /// metres a step, and backwards: the first move teaches which way the tractor faces, so forwards read as
    /// reverse and AutoSteer steered away from the line.
    /// </summary>
    [TestCase(-10.0)]
    [TestCase(8.0)]
    public void The_simulator_starts_parked_whatever_speed_it_was_closed_at(double closedAtKph)
    {
        var state = AgOpenWeb.Models.State.PersistentAppState.Instance;
        double before = state.SimulatorSpeed;
        try
        {
            state.SimulatorSpeed = closedAtKph;
            var builder = new MainViewModelBuilder();
            var vm = builder.Build();

            Assert.That(builder.SimulatorService.StepDistance, Is.Zero);
            Assert.That(vm.SimulatorSpeedKph, Is.Zero, "the speed shown is the speed driven");
        }
        finally { state.SimulatorSpeed = before; }
    }
}
