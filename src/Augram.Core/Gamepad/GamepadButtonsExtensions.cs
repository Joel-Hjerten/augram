using System.Numerics;

namespace Augram.Core.Gamepad;

/// <summary>The names, the order and the set helpers of <see cref="GamepadButtons"/>.</summary>
public static class GamepadButtonsExtensions
{
    /// <summary>Every button, in the order the editor and a trigger's words list them: the ones usually held first.</summary>
    public static IReadOnlyList<GamepadButtons> DisplayOrder { get; } =
    [
        GamepadButtons.Create, GamepadButtons.Options, GamepadButtons.Home, GamepadButtons.Mute, GamepadButtons.TouchpadClick,
        GamepadButtons.L1, GamepadButtons.R1, GamepadButtons.L2, GamepadButtons.R2, GamepadButtons.L3, GamepadButtons.R3,
        GamepadButtons.DpadUp, GamepadButtons.DpadDown, GamepadButtons.DpadLeft, GamepadButtons.DpadRight,
        GamepadButtons.South, GamepadButtons.East, GamepadButtons.West, GamepadButtons.North,
    ];

    /// <summary>Every flag a stored set may hold.</summary>
    public static GamepadButtons All { get; } = DisplayOrder.Aggregate((all, button) => all | button);

    /// <summary>The buttons in the set, in <see cref="DisplayOrder"/>.</summary>
    public static IEnumerable<GamepadButtons> Buttons(this GamepadButtons set) => DisplayOrder.Where(button => (set & button) != 0);

    /// <summary>True for exactly one known button.</summary>
    public static bool IsSingle(this GamepadButtons set) => (set & ~All) == 0 && BitOperations.PopCount((uint)set) == 1;

    /// <summary>One button's name as the DualSense has it: "Create", "Cross", "D-pad left".</summary>
    public static string Label(this GamepadButtons button) => button switch
    {
        GamepadButtons.South => "Cross",
        GamepadButtons.East => "Circle",
        GamepadButtons.West => "Square",
        GamepadButtons.North => "Triangle",
        GamepadButtons.DpadUp => "D-pad up",
        GamepadButtons.DpadDown => "D-pad down",
        GamepadButtons.DpadLeft => "D-pad left",
        GamepadButtons.DpadRight => "D-pad right",
        GamepadButtons.Home => "PS",
        GamepadButtons.TouchpadClick => "Touchpad click",
        _ => button.ToString(),
    };
}
