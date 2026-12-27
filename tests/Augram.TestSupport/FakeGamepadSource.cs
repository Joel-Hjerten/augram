using Augram.Core.Abstractions;
using Augram.Core.Gamepad;

namespace Augram.TestSupport;

/// <summary>
/// Fake <see cref="IGamepadSource"/> (plan 0016): a test sends the reports itself, on its own thread, and
/// <see cref="IsListening"/> says whether anything has the pad open.
/// </summary>
public sealed class FakeGamepadSource : IGamepadSource
{
    private Action<GamepadState?>? _report;

    public GamepadConnection Connection { get; set; }

    public bool IsListening => Volatile.Read(ref _report) is not null;

    /// <summary>How often the pad was opened.</summary>
    public int Listens { get; private set; }

    /// <summary>Whether the listener asked for a wireless pad's touchpad.</summary>
    public bool FullWireless { get; private set; }

    public IDisposable Listen(Action<GamepadState?> report, bool fullWireless)
    {
        Listens++;
        FullWireless = fullWireless;
        Volatile.Write(ref _report, report);
        return new Listening(this);
    }

    /// <summary>Sends each report in order; null is the pad unplugged. Nothing when nobody listens.</summary>
    public void Send(params GamepadState?[] reports)
    {
        foreach (var report in reports)
        {
            Volatile.Read(ref _report)?.Invoke(report);
        }
    }

    /// <summary>A pad at rest, then a one-finger swipe straight down with <paramref name="held"/> down throughout.</summary>
    public void SwipeDown(GamepadButtons held = GamepadButtons.None)
        => Send(new(held), new(held, new GamepadTouch(true, 1, 900, 100)), new(held, new GamepadTouch(true, 1, 900, 700)), new(held));

    private sealed class Listening(FakeGamepadSource source) : IDisposable
    {
        public void Dispose() => Volatile.Write(ref source._report, null);
    }
}
