using Augram.Core.Abstractions;
using Augram.Core.Capture;
using Augram.Core.Diagnostics;
using Augram.Core.Gamepad;
using Augram.Core.Mapping;
using Augram.Engine.Execution;

namespace Augram.Engine.Hosting;

/// <summary>
/// Gamepad triggers (plan 0016; Engine README "Gamepad triggers"): listens to the pad while an active command here has one, or
/// while the editor records, and hands what fires to the command executor, which runs it on the app in front. Only a trigger
/// some command binds is handed on. <see cref="Refresh"/> (start, a mapping change, a recording's start and end, Enabled and
/// wireless swipes turned on or off) opens and closes the source under a lock; the reports, on the source's thread, take none and read what it published.
/// </summary>
internal sealed class GamepadWatch : IDisposable
{
    private readonly Lock _lock = new();
    private readonly IGamepadSource _source;
    private readonly ICursorProbe? _cursor;
    private readonly IClock _clock;
    private readonly IEventLog _log;
    private readonly HostPlatform _platform;
    private readonly Func<MappingDocument> _mapping;
    private readonly Func<bool> _enabled;
    private readonly Func<bool> _fullWirelessMode;
    private readonly CommandExecutor _executor;
    private readonly GamepadDetector _detector = new();
    private IReadOnlySet<Trigger.GamepadTrigger> _bindings = new HashSet<Trigger.GamepadTrigger>();
    private Recording? _recording;
    private IDisposable? _listening;
    private bool _running;
    private bool _touch;

    public GamepadWatch(EnginePorts ports, Func<MappingDocument> mapping, CommandExecutor executor, Func<bool> enabled, Func<bool> fullWirelessMode)
    {
        _source = ports.Gamepad;
        _cursor = ports.CursorProbe;
        _clock = ports.Clock;
        _log = ports.Log;
        _platform = ports.Platform;
        _mapping = mapping;
        _executor = executor;
        _enabled = enabled;
        _fullWirelessMode = fullWirelessMode;
    }

    public void Start()
    {
        lock (_lock)
        {
            _running = true;
        }

        Refresh();
    }

    /// <summary>Opens or closes the pad for the mapping as it is now. Any thread but the source's.</summary>
    public void Refresh()
    {
        lock (_lock)
        {
            var bindings = _running ? GamepadBindings.Of(_mapping(), _platform) : new HashSet<Trigger.GamepadTrigger>();
            Volatile.Write(ref _bindings, bindings);
            var recording = Volatile.Read(ref _recording) is not null;
            var needed = _running && (bindings.Count > 0 || recording);
            // Switching a wireless pad can take it from the game, so only while a trigger that needs it could fire or be recorded.
            var touch = needed && _fullWirelessMode() && _enabled() && (recording || bindings.Any(trigger => trigger.RequiresWired));
            if (needed == (_listening is not null) && touch == _touch)
            {
                return;
            }

            _touch = touch;
            _listening?.Dispose();
            _listening = null;
            if (needed)
            {
                _detector.Reset();
                _log.Info(LogSources.Gamepad, "Gamepad watched", ("triggers", bindings.Count), ("fullWirelessMode", touch));
                _listening = _source.Listen(OnReport, touch);
            }
            else
            {
                _log.Info(LogSources.Gamepad, "Gamepad not watched");
            }
        }
    }

    /// <summary>
    /// The editor's Record: <paramref name="recorded"/> gets the next combination or swipe, once, on the source's thread, and
    /// nothing fires until the result is disposed. A later recording replaces an earlier one.
    /// </summary>
    public IDisposable Record(Action<Trigger.GamepadTrigger> recorded)
    {
        var recording = new Recording(this, recorded);
        Volatile.Write(ref _recording, recording);
        Refresh();
        return recording;
    }

    /// <summary>Closes the pad; the source's last report is over when this returns.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            _running = false;
        }

        Refresh();
    }

    private void OnReport(GamepadState? report)
    {
        var recording = Volatile.Read(ref _recording);
        if (report is not { } state)
        {
            _detector.Reset();
            recording?.Recorder.Reset();
            return;
        }

        var now = _clock.MonotonicMs;
        var fired = _detector.Next(state, now);
        if (recording is not null)
        {
            recording.Feed(state, now);
            return;
        }

        var bindings = Volatile.Read(ref _bindings);
        foreach (var trigger in fired)
        {
            if (bindings.Contains(trigger) && _enabled())
            {
                // The point only matters to steps that act at the pointer (Scroll, a display step's "under the gesture").
                var (x, y) = _cursor is not null && _cursor.TryGetPosition(out var left, out var top) ? (left, top) : (0, 0);
                _executor.Enqueue(new ExecutionRequest(PressedTrigger.Of(trigger), new CapturePoint(x, y, now), null) { AtForeground = true });
            }
        }
    }

    private void End(Recording recording)
    {
        if (Interlocked.CompareExchange(ref _recording, null, recording) == recording)
        {
            Refresh();
        }
    }

    private sealed class Recording(GamepadWatch owner, Action<Trigger.GamepadTrigger> recorded) : IDisposable
    {
        private bool _done;

        public GamepadRecorder Recorder { get; } = new();

        /// <summary>On the source's thread only.</summary>
        public void Feed(GamepadState state, long atMs)
        {
            if (_done || Recorder.Next(state, atMs) is not { } trigger)
            {
                return;
            }

            _done = true;
            try
            {
                recorded(trigger);
            }
            catch (Exception exception)
            {
                owner._log.Error(LogSources.Gamepad, "Gamepad recording callback threw", exception);
            }
        }

        public void Dispose() => owner.End(this);
    }
}
