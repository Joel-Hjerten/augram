using Augram.Core.Mapping;

namespace Augram.Core.Gamepad;

/// <summary>
/// Turns a pad's reports into what they fire (plan 0016 decisions 2 and 3): each button going down, with the others down as
/// its held set, and each swipe, with the buttons that were down when the first finger touched. A swipe is reported when the
/// last finger lifts: every finger moved at least <see cref="MinSwipe"/> units the same way, mostly along one axis, within
/// <see cref="MaxSwipeMs"/>. A button pressed during the touch makes it no swipe (a touchpad click, a thumb resting while
/// playing), and so does a finger put down again before the others lift. The first report after a <see cref="Reset"/> only says
/// what is down already. Fed on one thread.
/// </summary>
public sealed class GamepadDetector
{
    /// <summary>How far a finger must go, in the pad's units: about a fifth of its width, a third of its height.</summary>
    public const int MinSwipe = 350;

    /// <summary>The longest touch that is still a swipe.</summary>
    public const long MaxSwipeMs = 700;

    /// <summary>How much further along its axis than across it a swipe goes.</summary>
    private const double Straightness = 1.5;

    private readonly Contact[] _contacts = new Contact[GamepadInput.MaxFingers];
    private GamepadState _last;
    private bool _started;
    private bool _touching;
    private bool _spoiled;
    private long _touchedAt;
    private GamepadButtons _heldAtTouch;

    /// <summary>Forgets everything: the pad was unplugged, or reading starts again.</summary>
    public void Reset()
    {
        _started = false;
        _touching = false;
        _last = default;
    }

    /// <summary>What this report fires: usually nothing.</summary>
    public IReadOnlyList<Trigger.GamepadTrigger> Next(GamepadState state, long atMs)
    {
        if (!_started)
        {
            // A finger already there has no start to measure from.
            _started = true;
            _last = state;
            _touching = state.IsTouched;
            _spoiled = true;
            return [];
        }

        if (state == _last)
        {
            return [];
        }

        var pressed = state.Buttons & ~_last.Buttons;
        List<Trigger.GamepadTrigger>? fired = null;
        foreach (var button in pressed.Buttons())
        {
            (fired ??= []).Add(Trigger.ForGamepad(new GamepadInput.Press(button), state.Buttons));
        }

        if (Touch(state, pressed, atMs) is { } swipe)
        {
            (fired ??= []).Add(Trigger.ForGamepad(swipe, _heldAtTouch));
        }

        _last = state;
        return fired ?? (IReadOnlyList<Trigger.GamepadTrigger>)[];
    }

    private GamepadInput.Swipe? Touch(GamepadState state, GamepadButtons pressed, long atMs)
    {
        if (!_touching)
        {
            if (!state.IsTouched)
            {
                return null;
            }

            _touching = true;
            _spoiled = false;
            _touchedAt = atMs;
            _heldAtTouch = state.Buttons;
            Array.Clear(_contacts);
        }

        _spoiled |= pressed != GamepadButtons.None;
        Follow(ref _contacts[0], state.First);
        Follow(ref _contacts[1], state.Second);
        if (state.IsTouched)
        {
            return null;
        }

        _touching = false;
        return _spoiled || atMs - _touchedAt > MaxSwipeMs ? null : SwipeOf(_contacts);
    }

    private void Follow(ref Contact contact, GamepadTouch touch)
    {
        if (!touch.IsDown)
        {
            contact.Lifted = contact.Used;
            return;
        }

        if (!contact.Used)
        {
            contact = new Contact { Used = true, Id = touch.Id, FromX = touch.X, FromY = touch.Y };
        }
        else if (contact.Lifted || contact.Id != touch.Id)
        {
            _spoiled = true;
        }

        contact.ToX = touch.X;
        contact.ToY = touch.Y;
    }

    private static GamepadInput.Swipe? SwipeOf(IEnumerable<Contact> contacts)
    {
        var directions = contacts.Where(contact => contact.Used).Select(DirectionOf).ToArray();
        return directions is [{ } first, ..] && directions.All(direction => direction == first)
            ? new GamepadInput.Swipe(first, directions.Length)
            : null;
    }

    private static SwipeDirection? DirectionOf(Contact contact)
    {
        var x = contact.ToX - contact.FromX;
        var y = contact.ToY - contact.FromY;
        var (along, across) = (Math.Max(Math.Abs(x), Math.Abs(y)), Math.Min(Math.Abs(x), Math.Abs(y)));
        if (along < MinSwipe || along < across * Straightness)
        {
            return null;
        }

        return Math.Abs(x) > Math.Abs(y)
            ? x > 0 ? SwipeDirection.Right : SwipeDirection.Left
            : y > 0 ? SwipeDirection.Down : SwipeDirection.Up;
    }

    /// <summary>One finger from where it landed to where it was last seen.</summary>
    private struct Contact
    {
        public bool Used;
        public bool Lifted;
        public int Id;
        public int FromX;
        public int FromY;
        public int ToX;
        public int ToY;
    }
}
