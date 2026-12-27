using System.Text.Json.Nodes;
using Augram.Core.Abstractions;
using Augram.Core.Steps.Hotkey;

namespace Augram.Core.Steps;

/// <summary>
/// The hold time of a step that taps a key (plan 0017): how long the key stays down before it is released, for games and
/// overlays that read the keyboard once per frame and miss a press shorter than that. The one home for its parameter
/// (<c>holdMs</c>), its range, its words in a summary and the press itself; a step that offers it keeps an <c>int HoldMs</c>, 0
/// for none, and calls <see cref="Tap"/> only when it is set, so a step without one runs as it always did.
/// </summary>
public static class KeyHold
{
    public const string Member = "holdMs";

    /// <summary>No hold: the key is released at once. What an absent <see cref="Member"/> means.</summary>
    public const int None = 0;

    public const int MinMilliseconds = 1;

    /// <summary>The next command waits for a held key, so a hold is a few seconds at most.</summary>
    public const int MaxMilliseconds = 5_000;

    /// <summary>What the editor starts at when the hold is switched on: several frames at 60 fps, more than one at 30.</summary>
    public const int StartMilliseconds = 50;

    /// <summary>The step's hold time, <see cref="None"/> when absent; out of range or not an integer is a <see cref="StepFormatException"/> naming <c>holdMs</c>.</summary>
    public static int Read(JsonObject parameters) => StepParameters.ReadInt32(parameters, Member, None, MaxMilliseconds) ?? None;

    /// <summary>Adds <c>holdMs</c> to <paramref name="parameters"/> when there is a hold, so a step without one writes what it always did.</summary>
    public static void Write(JsonObject parameters, int holdMs)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (holdMs > None)
        {
            parameters[Member] = holdMs;
        }
    }

    /// <summary><paramref name="summary"/>, with " · held 50 ms" when there is a hold.</summary>
    public static string Summary(string summary, int holdMs) => holdMs > None ? $"{summary} · held {holdMs} ms" : summary;

    /// <summary>The hold as the step's log line has it: null when there is none, as a step without a reason logs a null reason.</summary>
    public static int? Logged(int holdMs) => holdMs > None ? holdMs : null;

    /// <summary>
    /// The modifiers down, <paramref name="key"/> down, the wait, the key up, the modifiers up in reverse; the worst answer. The
    /// wait blocks the command executor's thread, as a Delay step does: the next command waits, while the hook, the engine
    /// worker and hold remaps go on. It ends at once when <paramref name="cancellation"/> fires (Augram stopping), a press that
    /// failed is not waited for, and the keys come up whatever happens in between. Never on the hook thread.
    /// </summary>
    public static SimulationResult Tap(IInputSimulator input, KeyModifiers modifiers, KeyCode key, KeyModifiers rightHand, int holdMs, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(input);
        return input.WithModifiersHeld(HotkeyKeys.Keys(modifiers, rightHand), () =>
        {
            var result = SimulationResult.Success;
            try
            {
                result = input.KeyPress(key);
                if (result == SimulationResult.Success)
                {
                    cancellation.WaitHandle.WaitOne(holdMs);
                }
            }
            finally
            {
                result = InputSimulation.Worst(result, input.KeyRelease(key));
            }

            return result;
        });
    }
}
