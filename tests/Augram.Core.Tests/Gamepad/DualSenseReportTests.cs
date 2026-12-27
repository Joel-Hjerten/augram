using Augram.Core.Gamepad;
using Xunit;

namespace Augram.Core.Tests.Gamepad;

/// <summary>The DualSense's bytes as a <see cref="GamepadState"/>, over USB and Bluetooth; the idle reports are Joel's pad's, read 2026-12-27.</summary>
public sealed class DualSenseReportTests
{
    [Fact]
    public void AnIdlePad_HasNothingDown()
    {
        Assert.True(DualSenseReport.TryRead(Report(), wireless: false, GamepadButtons.None, out var state));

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

        Assert.True(DualSenseReport.TryRead(report, wireless: false, GamepadButtons.None, out var state));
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
            Assert.True(DualSenseReport.TryRead(report, wireless: false, down, out var state));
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

        Assert.True(DualSenseReport.TryRead(report, wireless: false, GamepadButtons.None, out var state));
        Assert.Equal(new GamepadTouch(true, 5, 0x450, 0x3D7), state.Second);
        Assert.False(state.First.IsDown);
    }

    [Fact]
    public void AnotherReport_IsNotRead()
    {
        var bluetooth = new byte[78];
        bluetooth[0] = 0x31;

        Assert.False(DualSenseReport.TryRead(bluetooth, wireless: false, GamepadButtons.None, out _));
        Assert.False(DualSenseReport.TryRead(new byte[10], wireless: false, GamepadButtons.None, out _));
    }

    [Fact]
    public void TheWirelessShortReport_HasTheButtonsInItsOwnOrder_AndNoTouch()
    {
        var report = new byte[DualSenseReport.WirelessLength];
        // Joel's pad at rest, its counter in byte 7's upper bits; then Create, D-pad left and the touchpad click, L2 pulled.
        new byte[] { 0x01, 0x84, 0x82, 0x82, 0x86, 0x08, 0x00, 0x34 }.CopyTo(report, 0);
        Assert.True(DualSenseReport.LacksTouch(report, wireless: true));
        Assert.True(DualSenseReport.TryRead(report, wireless: true, GamepadButtons.None, out var idle));
        Assert.Equal(new GamepadState(), idle);

        (report[5], report[6], report[7], report[8]) = (0x06, 0x10, 0x36, 200);
        Assert.True(DualSenseReport.TryRead(report, wireless: true, GamepadButtons.None, out var state));
        Assert.Equal(GamepadButtons.DpadLeft | GamepadButtons.Create | GamepadButtons.TouchpadClick | GamepadButtons.L2, state.Buttons);
        Assert.False(state.IsTouched);
    }

    [Fact]
    public void TheWirelessFullReport_IsTheUsbOneAByteLater()
    {
        var usb = Report();
        (usb[6], usb[8], usb[9]) = (200, 0x28, 0x10);
        (usb[33], usb[34], usb[35], usb[36]) = (0x05, 0x50, 0x74, 0x3D);
        var wireless = new byte[DualSenseReport.WirelessLength];
        usb.CopyTo(wireless, 1);
        wireless[0] = 0x31;

        Assert.False(DualSenseReport.LacksTouch(wireless, wireless: true));
        Assert.True(DualSenseReport.TryRead(usb, wireless: false, GamepadButtons.None, out var expected));
        Assert.True(DualSenseReport.TryRead(wireless, wireless: true, GamepadButtons.None, out var state));
        Assert.Equal(expected, state);
        Assert.Equal(new GamepadTouch(true, 5, 0x450, 0x3D7), state.First);
    }

    private static byte[] Report()
    {
        var report = new byte[DualSenseReport.UsbLength];
        (report[0], report[8], report[33], report[37]) = (0x01, 0x08, 0x80, 0x80);
        return report;
    }
}
