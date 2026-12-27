using Augram.Core.Abstractions;
using Augram.Core.Diagnostics;
using Augram.Core.Gamepad;
using Augram.Core.Mapping;
using Augram.Core.Steps.WindowOp;
using Augram.Engine.Tests.Execution;
using Xunit;

namespace Augram.Engine.Tests.Hosting;

/// <summary>
/// Gamepad triggers through the whole engine with a fake pad (plan 0016): the command runs on the app in front, the pad is open
/// only while it is needed, what no command binds goes nowhere, and Record takes the next input without firing it.
/// </summary>
public sealed class GamepadEngineTests
{
    private static readonly Trigger SwipeDown = Trigger.ForGamepad(new GamepadInput.Swipe(SwipeDirection.Down));

    [Fact]
    public void ASwipe_RunsItsCommandOnTheAppInFront_NotUnderThePointer()
    {
        using var harness = Playing();
        harness.Windows.Window = App("explorer.exe");

        harness.Gamepad.SwipeDown();
        harness.WaitForLog(LogSources.Execution, "Command fired");

        Assert.Equal("ed8_3_PC.exe", Assert.Single(harness.WindowOperations.Calls).Window.ProcessName);
        Assert.DoesNotContain(harness.Windows.Lookups, point => point == (0, 0));
    }

    [Fact]
    public void WhatNoCommandBinds_IsNeitherResolvedNorLogged_AndADisabledEngineFiresNothing()
    {
        using var harness = Playing();

        harness.Gamepad.Send(new GamepadState(), new GamepadState(GamepadButtons.South), new GamepadState());
        harness.Gamepad.SwipeDown(GamepadButtons.R2);
        harness.Host.Enabled = false;
        harness.Gamepad.SwipeDown();
        harness.Host.Enabled = true;
        harness.Gamepad.SwipeDown();
        harness.WaitForLog(LogSources.Execution, "Command fired");

        Assert.Single(harness.WindowOperations.Calls);
        Assert.Single(harness.Log.Events, e => e.Message == "Trigger resolved");
    }

    [Fact]
    public void ThePadIsOpen_OnlyWhileACommandUsesIt_OrARecordingRuns()
    {
        using var harness = new EngineHarness(mapping: Mappings.Global());
        Assert.False(harness.Gamepad.IsListening);

        harness.Mapping = Swipe();
        harness.Host.MappingChanged();
        Assert.True(harness.Gamepad.IsListening);
        harness.Host.MappingChanged();
        Assert.Equal(1, harness.Gamepad.Listens);

        harness.Mapping = Mappings.Global();
        harness.Host.MappingChanged();
        Assert.False(harness.Gamepad.IsListening);

        using (harness.Host.RecordGamepad(_ => { }))
        {
            Assert.True(harness.Gamepad.IsListening);
        }

        Assert.False(harness.Gamepad.IsListening);
        harness.Mapping = Swipe();
        harness.Host.MappingChanged();
        harness.Host.Stop();
        Assert.False(harness.Gamepad.IsListening);
    }

    [Fact]
    public void Record_ReportsOneTrigger_AndFiresNothing_UntilItEnds()
    {
        using var harness = Playing();
        var recorded = new List<Trigger>();
        var recording = harness.Host.RecordGamepad(recorded.Add);

        harness.Gamepad.SwipeDown();
        harness.Gamepad.SwipeDown();
        recording!.Dispose();

        Assert.Equal([SwipeDown], recorded);
        harness.Gamepad.SwipeDown();
        harness.WaitForLog(LogSources.Execution, "Command fired");
        Assert.Single(harness.WindowOperations.Calls);
    }

    [Fact]
    public void AnUnpluggedPad_StartsOver()
    {
        using var harness = Playing();
        var finger = new GamepadTouch(true, 1, 900, 100);

        harness.Gamepad.Send(new GamepadState(), new GamepadState(GamepadButtons.None, finger), null, new GamepadState(GamepadButtons.None, finger with { Y = 700 }), new GamepadState());
        harness.Gamepad.SwipeDown();
        harness.WaitForLog(LogSources.Execution, "Command fired");

        Assert.Single(harness.WindowOperations.Calls);
    }

    [Fact]
    public void AWirelessPadIsSwitched_OnlyWhenChosen_WhileATriggerNeedsIt_AndTheEngineIsOn()
    {
        using var harness = Playing();
        Assert.False(harness.Gamepad.FullWireless);

        harness.Host.FullWirelessMode = true;
        Assert.True(harness.Gamepad.FullWireless);
        harness.Host.Enabled = false;
        Assert.False(harness.Gamepad.FullWireless);
        harness.Host.Enabled = true;
        Assert.True(harness.Gamepad.FullWireless);

        harness.Mapping = Mappings.Global(Mappings.Command("Minimize", Trigger.ForGamepad(new GamepadInput.Press(GamepadButtons.DpadLeft)), new WindowOpStep(WindowOperation.Minimize)));
        harness.Host.MappingChanged();
        Assert.True(harness.Gamepad.IsListening);
        Assert.False(harness.Gamepad.FullWireless);
        using (harness.Host.RecordGamepad(_ => { }))
        {
            Assert.True(harness.Gamepad.FullWireless);
        }

        Assert.False(harness.Gamepad.FullWireless);

        harness.Mapping = Mappings.Global(Mappings.Command("Minimize", Trigger.ForGamepad(new GamepadInput.Press(GamepadButtons.Mute)), new WindowOpStep(WindowOperation.Minimize)));
        harness.Host.MappingChanged();
        Assert.True(harness.Gamepad.FullWireless);
    }

    /// <summary>The swipe bound in Global, with the game in front.</summary>
    private static EngineHarness Playing()
    {
        var harness = new EngineHarness(mapping: Swipe());
        harness.Windows.ForegroundWindow = App("ed8_3_PC.exe");
        return harness;
    }

    private static MappingDocument Swipe() => Mappings.Global(Mappings.Command("Minimize", SwipeDown, new WindowOpStep(WindowOperation.Minimize)));

    private static WindowIdentity App(string process) => new(1, 1, process, null, null, [], 42, IsFullScreen: false, IsDesktop: false);
}
