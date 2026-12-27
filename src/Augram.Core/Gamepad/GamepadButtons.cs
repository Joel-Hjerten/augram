namespace Augram.Core.Gamepad;

/// <summary>
/// The buttons of a gamepad (plan 0016), named by position so another make of pad can use the same commands (South is Cross on
/// a DualSense, A on an Xbox pad). Stored by these names; <see cref="GamepadButtonsExtensions.Label"/> is what a person reads.
/// </summary>
[Flags]
public enum GamepadButtons
{
    None = 0,
    South = 1 << 0,
    East = 1 << 1,
    West = 1 << 2,
    North = 1 << 3,
    DpadUp = 1 << 4,
    DpadDown = 1 << 5,
    DpadLeft = 1 << 6,
    DpadRight = 1 << 7,
    L1 = 1 << 8,
    R1 = 1 << 9,
    L2 = 1 << 10,
    R2 = 1 << 11,
    L3 = 1 << 12,
    R3 = 1 << 13,
    Create = 1 << 14,
    Options = 1 << 15,
    Home = 1 << 16,
    Mute = 1 << 17,
    TouchpadClick = 1 << 18,
}
