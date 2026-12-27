namespace Augram.Core.Gamepad;

/// <summary>What a gamepad reports at one moment, as far as commands care: the buttons down and the two touch points.</summary>
public readonly record struct GamepadState(GamepadButtons Buttons, GamepadTouch First = default, GamepadTouch Second = default)
{
    public const int TouchWidth = 1920;
    public const int TouchHeight = 1080;

    public bool IsTouched => First.IsDown || Second.IsDown;
}
