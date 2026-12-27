using Augram.Core.Mapping;

namespace Augram.Core.Gamepad;

/// <summary>
/// The editor's Record (plan 0016 decision 7): one trigger from what the user does on the pad. A swipe is taken as soon as it
/// fires; a press waits for the first release, so holding Create and then pressing D-pad left gives "Create + D-pad left" and
/// not "Create". One recorder per recording, fed on one thread.
/// </summary>
public sealed class GamepadRecorder
{
    private readonly GamepadDetector _detector = new();
    private Trigger.GamepadTrigger? _pressed;
    private GamepadButtons _down;

    /// <summary>The recorded trigger, or null while there is more to come.</summary>
    public Trigger.GamepadTrigger? Next(GamepadState state, long atMs)
    {
        foreach (var fired in _detector.Next(state, atMs))
        {
            if (fired.Input is GamepadInput.Swipe)
            {
                return fired;
            }

            _pressed = fired;
        }

        var released = _down & ~state.Buttons;
        _down = state.Buttons;
        return released == GamepadButtons.None ? null : _pressed;
    }

    /// <summary>The pad went away: what was held is not any more.</summary>
    public void Reset()
    {
        _detector.Reset();
        _pressed = null;
        _down = GamepadButtons.None;
    }
}
