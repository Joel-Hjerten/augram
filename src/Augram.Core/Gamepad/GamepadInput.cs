namespace Augram.Core.Gamepad;

/// <summary>
/// The one input that fires a gamepad trigger (plan 0016): a button pressed, or a swipe over the touchpad. A closed set of
/// records with value equality.
/// </summary>
public abstract record GamepadInput
{
    /// <summary>The most fingers a swipe can have: the DualSense reports two.</summary>
    public const int MaxFingers = 2;

    private GamepadInput()
    {
    }

    /// <summary>Everything the editor offers, swipes first (what Joel mostly uses), then the buttons in their display order.</summary>
    public static IReadOnlyList<GamepadInput> All { get; } =
    [
        .. from fingers in Enumerable.Range(1, MaxFingers) from direction in Enum.GetValues<SwipeDirection>() select new Swipe(direction, fingers),
        .. GamepadButtonsExtensions.DisplayOrder.Select(button => new Press(button)),
    ];

    /// <summary>The words in a trigger: "swipe down", "two-finger swipe down", "D-pad left".</summary>
    public abstract string Describe();

    /// <summary>One button going down.</summary>
    public sealed record Press(GamepadButtons Button) : GamepadInput
    {
        public override string Describe() => Button.Label();
    }

    /// <summary>One or two fingers swiped over the touchpad, fired when the last one lifts.</summary>
    public sealed record Swipe(SwipeDirection Direction, int Fingers = 1) : GamepadInput
    {
        public override string Describe()
        {
            var direction = Direction switch
            {
                SwipeDirection.Up => "up",
                SwipeDirection.Down => "down",
                SwipeDirection.Left => "left",
                _ => "right",
            };
            return Fingers == 1 ? $"swipe {direction}" : $"two-finger swipe {direction}";
        }
    }
}
