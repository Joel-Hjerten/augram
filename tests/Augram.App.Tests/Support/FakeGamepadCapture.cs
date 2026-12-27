using Augram.App.Components.Capture;
using Augram.Core.Mapping;

namespace Augram.App.Tests.Support;

/// <summary>
/// An <see cref="IGamepadCapture"/> a test drives by hand: <see cref="Play"/> reports a trigger as the engine's does after
/// marshalling, even after the handle is disposed (one already on its way); <see cref="Available"/> false plays <c>--no-engine</c>.
/// </summary>
internal sealed class FakeGamepadCapture : IGamepadCapture, IDisposable
{
    private Action<Trigger.GamepadTrigger>? _recorded;

    public bool Available { get; set; } = true;

    public bool IsArmed { get; private set; }

    public IDisposable? Begin(Action<Trigger.GamepadTrigger> onRecorded)
    {
        _recorded = onRecorded;
        IsArmed = Available;
        return Available ? this : null;
    }

    public void Play(Trigger.GamepadTrigger trigger) => _recorded?.Invoke(trigger);

    public void Dispose() => IsArmed = false;
}
