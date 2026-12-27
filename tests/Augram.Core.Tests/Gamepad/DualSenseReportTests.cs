using Augram.Core.Gamepad;
using Xunit;

namespace Augram.Core.Tests.Gamepad;

/// <summary>The DualSense's USB bytes as a <see cref="GamepadState"/>; the idle report is Joel's wired pad's, read 2026-12-27.</summary>
public sealed class DualSenseReportTests
{
    [Fact]
    public void AnIdlePad_HasNothingDown()
    {
        Assert.True(DualSenseReport.TryRead(Report(), GamepadButtons.None, out var state));

        Assert.Equal(GamepadButtons.None, state.Buttons);
        Assert.False(state.IsTouched);
    }

    [Theory]
    [InlineData(8, 0x20 | 8, GamepadButtons.South)]
    [InlineData(8, 0x6, GamepadButtons.DpadLeft)]
    [InlineData(8, 0x1, GamepadButtons.DpadUp | GamepadButtons.DpadRight)]
    [InlineData(9, 0x10, GamepadButtons.Create)]
    [InlineData(9, 0x20, GamepadButtons.Options)]
    [InlineData(10, 0x03, GamepadButtons.Home | GamepadButtons.TouchpadClick)]
    public void AButton_IsReadFromItsBit(int index, byte value, GamepadButtons expected)
    {
        var report = Report();
        report[index] = value;

        Assert.True(DualSenseReport.TryRead(report, GamepadButtons.None, out var state));
        Assert.Equal(expected, state.Buttons);
    }

    [Fact]
    public void L2AndR2_GoDownAtAFirmPull_AndStayDownUntilItIsLetGo()
    {
        var down = GamepadButtons.None;
        var seen = new List<GamepadButtons>();
        foreach (var pull in new byte[] { 0, 30, 70, 120, 80, 95, 60, 40, 70 })
        {
            var report = Report();
            report[6] = pull;
            report[9] = 0x08; // the pad's own bit, set from the lightest touch
            Assert.True(DualSenseReport.TryRead(report, down, out var state));
            seen.Add(down = state.Buttons);
        }

        const GamepadButtons no = GamepadButtons.None;
        const GamepadButtons r2 = GamepadButtons.R2;
        Assert.Equal([no, no, no, r2, r2, r2, r2, no, no], seen);
    }

    [Fact]
    public void ATouch_HasItsIdAndPosition()
    {
        var report = Report();
        (report[37], report[38], report[39], report[40]) = (0x05, 0x50, 0x74, 0x3D);

        Assert.True(DualSenseReport.TryRead(report, GamepadButtons.None, out var state));
        Assert.Equal(new GamepadTouch(true, 5, 0x450, 0x3D7), state.Second);
        Assert.False(state.First.IsDown);
    }

    [Fact]
    public void AnotherReport_IsNotRead()
    {
        var bluetooth = new byte[78];
        bluetooth[0] = 0x31;

        Assert.False(DualSenseReport.TryRead(bluetooth, GamepadButtons.None, out _));
        Assert.False(DualSenseReport.TryRead(new byte[10], GamepadButtons.None, out _));
    }

    private static byte[] Report()
    {
        var report = new byte[DualSenseReport.UsbLength];
        (report[0], report[8], report[33], report[37]) = (0x01, 0x08, 0x80, 0x80);
        return report;
    }
}
