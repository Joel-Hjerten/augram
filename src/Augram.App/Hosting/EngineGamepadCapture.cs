using Augram.App.Components.Capture;
using Augram.Core.Mapping;
using Augram.Engine.Hosting;

namespace Augram.App.Hosting;

/// <summary>
/// <see cref="IGamepadCapture"/> over <see cref="EngineHost.RecordGamepad"/>: what was recorded arrives on the pad reader's thread
/// and is marshalled to the UI thread through <c>marshal</c>. Answers null while the engine is not running.
/// </summary>
public sealed class EngineGamepadCapture : IGamepadCapture
{
    private readonly EngineHost _host;
    private readonly Action<Action> _marshal;

    public EngineGamepadCapture(EngineHost host, Action<Action> marshal)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(marshal);
        _host = host;
        _marshal = marshal;
    }

    public IDisposable? Begin(Action<Trigger.GamepadTrigger> onRecorded)
    {
        ArgumentNullException.ThrowIfNull(onRecorded);
        return _host.IsRunning ? _host.RecordGamepad(trigger => _marshal(() => onRecorded(trigger))) : null;
    }
}
