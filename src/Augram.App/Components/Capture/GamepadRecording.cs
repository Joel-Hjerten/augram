using Augram.App.Hosting;
using Augram.Core.Mapping;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Augram.App.Components.Capture;

/// <summary>
/// One recording at a time for the header's Record (plan 0016), as <see cref="ButtonDetector"/> is for a mouse button:
/// <see cref="Start"/> listens for the next combination or swipe and reports it once, then stops. The pad comes from
/// <see cref="Capture"/>, else <see cref="ComponentPorts.GamepadCapture"/>; a window has no pad of its own to fall back to, so
/// without the engine it only says so. It gives up after <see cref="Timeout"/>. <see cref="Status"/> is the line to show;
/// <see cref="Changed"/> says when it or <see cref="IsListening"/> moved. UI thread only.
/// </summary>
public sealed class GamepadRecording
{
    public const string ListeningText = "Swipe on the touchpad, or press the buttons together and let go…";
    public const string ButtonsOnlyText = "Press the buttons together and let go… Swipes and Mute can't be recorded now: they require a wired controller, and yours is wireless.";
    public const string EngineOffText = "The engine is off, so the gamepad cannot be read.";
    public const string TimedOutText = "Nothing from a gamepad in 10 seconds. It must be a DualSense, on Windows; swipes require it to be wired.";
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    private readonly Control _owner;
    private readonly Action<Trigger.GamepadTrigger> _recorded;
    private IDisposable? _engine;
    private DispatcherTimer? _timer;
    private int _session;

    public GamepadRecording(Control owner, Action<Trigger.GamepadTrigger> recorded)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(recorded);
        _owner = owner;
        _recorded = recorded;
    }

    /// <summary>Raised when <see cref="IsListening"/> or <see cref="Status"/> changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Explicit capture service (tests, gallery); null looks up <see cref="ComponentPorts.GamepadCapture"/>.</summary>
    public IGamepadCapture? Capture { get; set; }

    /// <summary>Whether the pad connected now sends no swipes and no Mute (<see cref="GamepadConnectionState.LacksFullReport"/>): the prompt then asks for buttons only.</summary>
    public bool ButtonsOnly { get; set; }

    public TimeSpan Timeout { get; set; } = DefaultTimeout;

    public bool IsListening { get; private set; }

    /// <summary>What to say under the button: the prompt while listening, why nothing came, or nothing.</summary>
    public string Status { get; private set; } = string.Empty;

    public void Start()
    {
        End(string.Empty);
        var session = _session;
        _engine = (Capture ?? ComponentPorts.Near(_owner)?.GamepadCapture)?.Begin(trigger => Recorded(session, trigger));
        if (_engine is null)
        {
            SetStatus(EngineOffText);
            return;
        }

        _timer = new DispatcherTimer { Interval = Timeout };
        _timer.Tick += (_, _) => End(TimedOutText);
        _timer.Start();
        IsListening = true;
        SetStatus(ButtonsOnly ? ButtonsOnlyText : ListeningText);
    }

    /// <summary>Stops listening and clears the status.</summary>
    public void Stop() => End(string.Empty);

    /// <summary>A trigger marshalled here after the recording ended belongs to an earlier session and is dropped.</summary>
    private void Recorded(int session, Trigger.GamepadTrigger trigger)
    {
        if (session == _session && IsListening)
        {
            End(string.Empty);
            _recorded(trigger);
        }
    }

    private void End(string status)
    {
        _session++;
        _engine?.Dispose();
        _engine = null;
        _timer?.Stop();
        _timer = null;
        IsListening = false;
        SetStatus(status);
    }

    private void SetStatus(string status)
    {
        Status = status;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
