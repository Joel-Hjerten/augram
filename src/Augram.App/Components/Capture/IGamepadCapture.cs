using Augram.App.Hosting;
using Augram.Core.Mapping;

namespace Augram.App.Components.Capture;

/// <summary>
/// The header's Record for a gamepad trigger (plan 0016): the next combination or swipe on the pad, reported once to
/// <c>onRecorded</c> on the UI thread; no gamepad trigger fires until the handle is disposed. <see cref="Begin"/> returns null
/// when nothing can listen (the engine is off: <c>--no-engine</c>). Implemented by <see cref="EngineGamepadCapture"/>; faked in tests.
/// </summary>
public interface IGamepadCapture
{
    IDisposable? Begin(Action<Trigger.GamepadTrigger> onRecorded);
}
