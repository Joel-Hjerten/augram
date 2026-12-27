using Augram.Core.Abstractions;
using Augram.Core.Diagnostics;
using Augram.Core.Mapping;

namespace Augram.Engine.Hosting;

/// <summary>
/// Everything outside the engine that <see cref="EngineHost"/> talks to, resolved by the App's
/// composition root. The two required ports have no safe default; the rest default to null
/// objects so a test or a headless run needs only an input source and a simulator.
/// </summary>
public sealed record EnginePorts
{
    private readonly HostPlatform? _platform;

    public required IInputSource Input { get; init; }

    public required IInputSimulator Simulator { get; init; }

    public IClock Clock { get; init; } = SystemClock.Instance;

    public IEventLog Log { get; init; } = NullEventLog.Instance;

    public IStrokeTrail Trail { get; init; } = NullStrokeTrail.Instance;

    public RecognitionLog RecognitionLog { get; init; } = new();

    /// <summary>When present, the host contributes hook and stroke health to it.</summary>
    public HealthRegistry? Health { get; init; }

    /// <summary>When absent, the hook watchdog relies on the source's own loss signal only.</summary>
    public ICursorProbe? CursorProbe { get; init; }

    public ISystemEvents? SystemEvents { get; init; }

    /// <summary>Window lookup and activation for the command executor (M2); the null object knows no windows, so nothing resolves to an app group and nothing is activated.</summary>
    public IWindowSystem Windows { get; init; } = NullWindowSystem.Instance;

    /// <summary>What a <c>WindowOp</c> step acts through (M2); the null object declines every operation.</summary>
    public IWindowOperations WindowOperations { get; init; } = NullWindowOperations.Instance;

    /// <summary>
    /// The platform the engine runs as: which steps a command plans, which app group names match, whether a Win or Alt held
    /// before a press is masked. <see cref="WindowOperations"/>' platform unless set.
    /// </summary>
    public HostPlatform Platform
    {
        get => _platform ?? WindowOperations.Platform;
        init => _platform = value;
    }

    /// <summary>What a <c>Run</c> step starts programs through (M2); the null object declines every launch.</summary>
    public IProcessLauncher ProcessLauncher { get; init; } = NullProcessLauncher.Instance;
    /// <summary>What the Display steps read and change (learnings 0002); the null object knows no displays, so they skip.</summary>
    public IDisplayModes DisplayModes { get; init; } = NullDisplayModes.Instance;

    /// <summary>What the Clear clipboard step empties; the null object declines, so the step skips.</summary>
    public IClipboard Clipboard { get; init; } = NullClipboard.Instance;

    /// <summary>Which keyboard layout is active and what a key prints under it, for a Hotkey step with layout shortcuts (plan 0011); the null object knows none, so the main shortcut runs.</summary>
    public IKeyboardLayouts Layouts { get; init; } = NullKeyboardLayouts.Instance;

    /// <summary>The gamepad behind Gamepad triggers (plan 0016), opened only while one is in use; the null object has none.</summary>
    public IGamepadSource Gamepad { get; init; } = NullGamepadSource.Instance;

    /// <summary>What the Open app step brings a running app forward with; the null object leaves it to the launcher.</summary>
    public IAppActivator Apps { get; init; } = NullAppActivator.Instance;

    /// <summary>Augram's own window, for the Open app step's "This app"; the null object has none.</summary>
    public IAppWindow AppWindow { get; init; } = NullAppWindow.Instance;

    /// <summary>The current mapping, read once per stroke by the executor; null means no executor at all (recognise and report only, as in M1).</summary>
    public Func<MappingDocument>? Mapping { get; init; }

    /// <summary>Asked before a recognised stroke or wheel tick is executed; true claims the event (the training popup consuming a stroke drawn over its canvas, F3/A6) and nothing fires.</summary>
    public Func<EngineEvent, bool>? Intercept { get; init; }
}
