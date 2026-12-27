using Augram.Core.Gamepad;

namespace Augram.Core.Abstractions;

/// <summary>Has no gamepad: the default before the App sets the port, on macOS (no reader yet) and in tests.</summary>
public sealed class NullGamepadSource : IGamepadSource, IDisposable
{
    public static NullGamepadSource Instance { get; } = new();

    private NullGamepadSource()
    {
    }

    public IDisposable Listen(Action<GamepadState?> report, bool wirelessTouch) => this;

    public void Dispose()
    {
    }
}
