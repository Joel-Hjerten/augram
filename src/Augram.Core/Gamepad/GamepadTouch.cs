namespace Augram.Core.Gamepad;

/// <summary>
/// One of the touchpad's two touch points: whether a finger is there, the id the pad gave that contact (a new one for every
/// finger put down) and where, in units of a <see cref="GamepadState.TouchWidth"/> by <see cref="GamepadState.TouchHeight"/> pad.
/// </summary>
public readonly record struct GamepadTouch(bool IsDown, int Id, int X, int Y);
