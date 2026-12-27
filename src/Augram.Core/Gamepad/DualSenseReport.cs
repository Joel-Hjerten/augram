namespace Augram.Core.Gamepad;

/// <summary>
/// Reads the DualSense's USB input report (plan 0016; 64 bytes, id 0x01), pure bytes so any platform's reader can use it. The
/// layout is the one Linux's <c>hid-playstation.c</c> documents (<c>struct dualsense_input_report</c>), checked against Joel's
/// wired pad on 2026-12-27: byte 8 the D-pad (low nibble, 0 up and clockwise, 8 none) and the face buttons, 9 the shoulders,
/// sticks, Create and Options, 10 PS, touchpad and mute; 5 and 6 how far L2 and R2 are pulled; 33 and 37 the touch points, four bytes each. Bluetooth is not
/// read: it starts with a report of the same id in another order and without the touch points
/// (<c>docs/learnings/0009-dualsense-over-bluetooth.md</c>), so tell the two apart by the device path.
/// </summary>
public static class DualSenseReport
{
    public const int UsbLength = 64;
    public const byte UsbReportId = 0x01;

    /// <summary>How far L2 or R2 must be pulled, of 255, to go down, and below what it comes up again.</summary>
    public const byte PullDown = 100;
    public const byte PullUp = 50;

    private const int FirstTouch = 33;
    private const int SecondTouch = 37;

    /// <summary>
    /// False for a report that is not the USB one (another id, or shorter). <paramref name="before"/> is what was down in the
    /// report before: L2 and R2 are read from their pull with a gap between down and up, since the pad's own bits for them
    /// flicker several times a second under a resting finger (measured 2026-12-27).
    /// </summary>
    public static bool TryRead(ReadOnlySpan<byte> report, GamepadButtons before, out GamepadState state)
    {
        if (report.Length < UsbLength || report[0] != UsbReportId)
        {
            state = default;
            return false;
        }

        state = new GamepadState(ButtonsOf(report[8], report[9], report[10]) | Pulled(report[5], GamepadButtons.L2, before) | Pulled(report[6], GamepadButtons.R2, before), TouchOf(report[FirstTouch..]), TouchOf(report[SecondTouch..]));
        return true;
    }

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

    private static GamepadButtons Pulled(byte pull, GamepadButtons button, GamepadButtons before)
        => pull >= ((before & button) != 0 ? PullUp : PullDown) ? button : GamepadButtons.None;

    private static GamepadButtons If(byte bits, int mask, GamepadButtons button) => (bits & mask) != 0 ? button : GamepadButtons.None;

    /// <summary>The contact id with its top bit set while no finger is there, then X and Y of 12 bits each.</summary>
    private static GamepadTouch TouchOf(ReadOnlySpan<byte> point)
        => new((point[0] & 0x80) == 0, point[0] & 0x7F, point[1] | ((point[2] & 0x0F) << 8), (point[2] >> 4) | (point[3] << 4));
}
