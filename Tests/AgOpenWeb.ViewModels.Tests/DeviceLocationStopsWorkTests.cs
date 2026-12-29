// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using AgOpenWeb.RemoteWiring;
using AgOpenWeb.Services.Interfaces;
using NSubstitute;

namespace AgOpenWeb.ViewModels.Tests;

/// <summary>With the device's own GPS as the source the buttons only switch off.</summary>
[TestFixture, NonParallelizable] // the state singleton
public class DeviceLocationStopsWorkTests
{
    [Test]
    public void Turning_it_on_switches_the_sections_off_and_no_button_switches_them_on()
    {
        var builder = new MainViewModelBuilder();
        builder.SectionControlService.NumSections.Returns(3);
        var vm = builder.Build();
        vm.ToggleSectionMasterCommand!.Execute(null);
        Assert.That(vm.IsSectionMasterOn, Is.True, "without it the button works");

        vm.State.DeviceLocation.IsOn = true;
        try
        {
            RemoteServerWiring.StopWorkForDeviceLocation(vm);
            Assert.That(vm.IsSectionMasterOn || vm.IsManualSectionMode, Is.False);
            builder.SectionControlService.Received().SetAllSections(SectionButtonState.Off);

            builder.SectionControlService.ClearReceivedCalls();
            vm.ToggleSectionMasterCommand.Execute(null);
            vm.ToggleManualModeCommand!.Execute(null);
            vm.ToggleSectionCommand!.Execute("0");
            vm.ToggleZone(1);
            Assert.That(vm.IsSectionMasterOn || vm.IsManualSectionMode, Is.False);
            builder.SectionControlService.DidNotReceive().SetAllSections(Arg.Is<SectionButtonState>(s => s != SectionButtonState.Off));
            builder.SectionControlService.Received().SetSectionState(0, SectionButtonState.Off);
            builder.SectionControlService.DidNotReceive().SetSectionState(Arg.Any<int>(), Arg.Is<SectionButtonState>(s => s != SectionButtonState.Off));
        }
        finally { vm.State.DeviceLocation.IsOn = false; }
    }

    [Test]
    public void AutoSteer_does_not_engage()
    {
        var builder = new MainViewModelBuilder();
        var vm = builder.Build();
        vm.IsAutoSteerAvailable = true;
        string? said = null;
        vm.FailureReported += m => said = m;
        vm.State.DeviceLocation.IsOn = true;
        try
        {
            vm.ToggleAutoSteerCommand!.Execute(null);
            Assert.That(vm.IsAutoSteerEngaged, Is.False);
            Assert.That(said, Does.Contain("only for seeing the map"), "this is what refused it");
            builder.AutoSteerService.DidNotReceive().Engage();
        }
        finally { vm.State.DeviceLocation.IsOn = false; }
    }
}
