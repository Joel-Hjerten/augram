namespace Augram.Core.Gamepad;

/// <summary>
/// Reads the DualSense's input reports (plan 0016), pure bytes so any platform's reader can use it: USB's (64 bytes, id 0x01). The
/// layout is the one Linux's <c>hid-playstation.c</c> documents (<c>struct dualsense_input_report</c>), checked against Joel's
/// wired pad on 2026-12-27: byte 8 the D-pad (low nibble, 0 up and clockwise, 8 none) and the face buttons, 9 the shoulders,
/// sticks, Create and Options, 10 PS, touchpad and mute; 5 and 6 how far L2 and R2 are pulled; 33 and 37 the touch points, four bytes each.
/// Bluetooth has two of 78 bytes (<c>docs/learnings/0009-dualsense-over-bluetooth.md</c>): the full one, id 0x31, is USB's one
/// byte later; the short one it starts with has USB's id, the buttons in another order and no touch points. So the caller says
/// which connection a report came over; the id alone does not tell.
/// </summary>
public static class DualSenseReport
{
    public const int UsbLength = 64;
    public const int WirelessLength = 78;
    public const byte UsbReportId = 0x01;
    public const byte WirelessShortReportId = 0x01;
    public const byte WirelessFullReportId = 0x31;

    /// <summary>The feature report (the calibration) that, once read over Bluetooth, makes the pad send its full report until it is turned off.</summary>
    public const byte FullReportRequestId = 0x05;
    public const int FullReportRequestLength = 41;

    /// <summary>How far L2 or R2 must be pulled, of 255, to go down, and below what it comes up again.</summary>
    public const byte PullDown = 100;
    public const byte PullUp = 50;

    private const int FirstTouch = 33;
    private const int SecondTouch = 37;

    /// <summary>
    /// False for a report that is not one of the connection's (another id, or shorter). <paramref name="before"/> is what was down in the
    /// report before: L2 and R2 are read from their pull with a gap between down and up, since the pad's own bits for them
    /// flicker several times a second under a resting finger (measured 2026-12-27).
    /// </summary>
    public static bool TryRead(ReadOnlySpan<byte> report, bool wireless, GamepadButtons before, out GamepadState state)
    {
        state = default;
        if (report.Length < (wireless ? WirelessLength : UsbLength))
        {
            return false;
        }

        if (LacksTouch(report, wireless))
        {
            // The rest of byte 7 counts the reports; where USB has the mute button, this one has the counter's lowest bit.
            state = new GamepadState(ButtonsOf(report[5], report[6], (byte)(report[7] & 0x03)) | Pulls(report[8], report[9], before));
            return true;
        }

        if (report[0] != (wireless ? WirelessFullReportId : UsbReportId))
        {
            return false;
        }

        var full = wireless ? report[1..] : report;
        state = new GamepadState(ButtonsOf(full[8], full[9], full[10]) | Pulls(full[5], full[6], before), TouchOf(full[FirstTouch..]), TouchOf(full[SecondTouch..]));
        return true;
    }

    /// <summary>True for the short report a wireless pad sends until something asks for the full one: no swipe can come from it.</summary>
    public static bool LacksTouch(ReadOnlySpan<byte> report, bool wireless) => wireless && report.Length > 0 && report[0] == WirelessShortReportId;

    private static GamepadButtons ButtonsOf(byte face, byte shoulders, byte system)
    {
        var buttons = (face & 0x0F) switch
        {
            0 => GamepadButtons.DpadUp,
            1 => GamepadButtons.DpadUp | GamepadButtons.DpadRight,
            2 => GamepadButtons.DpadRight,
            3 => GamepadButtons.DpadRight | GamepadButtons.DpadDown,
            4 => GamepadButtons.DpadDown,
            5 => GamepadButtons.DpadDown | GamepadButtons.DpadLeft,
            6 => GamepadButtons.DpadLeft,
            7 => GamepadButtons.DpadLeft | GamepadButtons.DpadUp,
            _ => GamepadButtons.None,
        };
        return buttons
            | If(face, 0x10, GamepadButtons.West)
            | If(face, 0x20, GamepadButtons.South)
            | If(face, 0x40, GamepadButtons.East)
            | If(face, 0x80, GamepadButtons.North)
            | If(shoulders, 0x01, GamepadButtons.L1)
            | If(shoulders, 0x02, GamepadButtons.R1)
            | If(shoulders, 0x10, GamepadButtons.Create)
            | If(shoulders, 0x20, GamepadButtons.Options)
            | If(shoulders, 0x40, GamepadButtons.L3)
            | If(shoulders, 0x80, GamepadButtons.R3)
            | If(system, 0x01, GamepadButtons.Home)
            | If(system, 0x02, GamepadButtons.TouchpadClick)
            | If(system, 0x04, GamepadButtons.Mute);
    }

    private static GamepadButtons Pulls(byte left, byte right, GamepadButtons before)
        => Pulled(left, GamepadButtons.L2, before) | Pulled(right, GamepadButtons.R2, before);

    private static GamepadButtons Pulled(byte pull, GamepadButtons button, GamepadButtons before)
        => pull >= ((before & button) != 0 ? PullUp : PullDown) ? button : GamepadButtons.None;

    private static GamepadButtons If(byte bits, int mask, GamepadButtons button) => (bits & mask) != 0 ? button : GamepadButtons.None;

    /// <summary>The contact id with its top bit set while no finger is there, then X and Y of 12 bits each.</summary>
    private static GamepadTouch TouchOf(ReadOnlySpan<byte> point)
        => new((point[0] & 0x80) == 0, point[0] & 0x7F, point[1] | ((point[2] & 0x0F) << 8), (point[2] >> 4) | (point[3] << 4));
}
