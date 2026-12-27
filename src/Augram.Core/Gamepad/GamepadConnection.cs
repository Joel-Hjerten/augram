namespace Augram.Core.Gamepad;

/// <summary>How the gamepad that would be read is connected: a wireless one sends no swipes until it is switched (plan 0016 "Wireless").</summary>
public enum GamepadConnection
{
    None,
    Wired,
    Wireless,
}
