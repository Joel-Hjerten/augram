using Augram.Core.Gamepad;

namespace Augram.Core.Abstractions;

/// <summary>
/// A gamepad the user has connected (plan 0016), listened to and never written to: the game and Steam read the same pad.
/// Implemented by Platform.Windows (the DualSense, on a cable or wireless); <see cref="NullGamepadSource"/> has none.
/// </summary>
public interface IGamepadSource
{
    /// <summary>How the pad <see cref="Listen"/> would read is connected now. Looks it up without opening it, listening or not; any thread.</summary>
    GamepadConnection Connection { get; }

    /// <summary>
    /// Listens until the result is disposed, waiting for a pad when none is connected and again after it is unplugged.
    /// <paramref name="report"/> gets every report that differs from the one before, and null when the pad is gone, one at a
    /// time on the source's own thread; it must not block and must not dispose the result. Disposing waits for the last call.
    /// <paramref name="fullWireless"/>: ask a wireless pad for its full report, the only one with the touchpad in it (Options › General › Full wireless mode). The
    /// pad keeps to it until it is turned off, and games that read it through DirectInput lose it, so false unless the user chose it.
    /// </summary>
    IDisposable Listen(Action<GamepadState?> report, bool fullWireless);
}
