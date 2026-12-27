using System.ComponentModel;
using Augram.App.Hosting;
using Augram.App.Hosting.Launch;
using Augram.App.Hosting.Startup;
using Augram.Core.Abstractions;
using Augram.Core.Capture;
using Augram.Core.Config;
using Augram.Core.Gamepad;
using Augram.Core.Recognition;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Augram.App.ViewModels;

/// <summary>
/// What the Options page binds to: a projection over <see cref="SettingsStore"/> (ADR-0002 §5a). Every
/// getter reads <c>Current</c>; every setter is one store change, saved at once (A3: live save, no
/// undo UI since 2026-10-07); every store change refreshes all bindings at once (an empty property name). Start at login
/// goes through <see cref="AppState"/>, which also keeps the OS registration in step (installed build only), and detect-to-assign
/// through <see cref="StrokeButtonDetection"/>. A rejected value (out of range) leaves the store untouched
/// and is reported in <see cref="LastError"/>.
/// </summary>
public sealed class AppSettingsViewModel : ObservableObject, IDisposable
{
    private readonly SettingsStore _settings;
    private readonly AppState _state;
    private readonly StrokeButtonDetection _detection;
    private readonly GamepadConnectionState? _gamepad;

    /// <summary><paramref name="gamepad"/> says how the gamepad is connected; null (tests) reads as not connected.</summary>
    public AppSettingsViewModel(SettingsStore settings, AppState state, StrokeButtonDetection detection, GamepadConnectionState? gamepad = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(detection);
        _settings = settings;
        _state = state;
        _detection = detection;
        _gamepad = gamepad;
        ConfigFolder = AppPaths.ConfigFolder;
        _settings.Changed += OnSettingsChanged;
        _state.PropertyChanged += OnStateChanged;
        _detection.PropertyChanged += OnDetectionChanged;
        if (_gamepad is not null)
        {
            _gamepad.PropertyChanged += OnGamepadChanged;
        }
    }

    public Settings Current => _settings.Current;

    public MouseButton StrokeButton
    {
        get => Current.General.StrokeButton;
        set => Apply(s => s with { General = s.General with { StrokeButton = value } });
    }

    public KeyModifiers IgnoreKey
    {
        get => Current.General.IgnoreKey;
        set => Apply(s => s with { General = s.General with { IgnoreKey = value } });
    }

    public bool StartAtLogin
    {
        get => _state.StartAtLogin;
        set => _state.StartAtLogin = value;
    }

    /// <summary>macOS: the colour app icon in the menu bar instead of the tinted template (<see cref="AppState.ColourMenuBarIcon"/>).</summary>
    public bool ColourMenuBarIcon
    {
        get => _state.ColourMenuBarIcon;
        set => _state.ColourMenuBarIcon = value;
    }

    /// <summary>Windows: switch a wireless DualSense so its touchpad can be read (plan 0016); the warning beside it says what that costs.</summary>
    public bool FullWirelessMode
    {
        get => Current.General.FullWirelessMode;
        set => Apply(s => s with { General = s.General with { FullWirelessMode = value } });
    }

    /// <summary>How the gamepad is connected and what works then, for Options › General › Gamepad.</summary>
    public string ControllerStatus => (_gamepad?.Connection ?? GamepadConnection.None) switch
    {
        GamepadConnection.Wired => "Wired: everything works.",
        GamepadConnection.Wireless when _gamepad!.LacksFullReport => "Wireless: buttons work; swipes and Mute require a wired controller.",
        GamepadConnection.Wireless => "Wireless in full mode: everything works.",
        _ => "No DualSense connected.",
    };

    /// <summary>False in a development build: Options shows the toggle disabled, with why (<see cref="AppState.CanChangeStartAtLogin"/>).</summary>
    public bool CanChangeStartAtLogin => _state.CanChangeStartAtLogin;

    /// <summary>The state note under the toggle (<see cref="AppState.StartAtLoginNote"/>); empty hides the row.</summary>
    public string StartAtLoginNote => _state.StartAtLoginNote;

    public bool HasStartAtLoginNote => StartAtLoginNote.Length > 0;

    /// <summary>This build, for Options › About.</summary>
    public AppInfo App => _state.App;

    /// <summary>Read-only for now: change it with <c>--config-folder &lt;path&gt;</c> (A17).</summary>
    public string ConfigFolder { get; }

    public double StartDistancePx
    {
        get => Current.Capture.StartDistancePx;
        set => Apply(s => s with { Capture = s.Capture with { StartDistancePx = (int)Math.Round(value) } });
    }

    public double ButtonDragDistancePx
    {
        get => Current.Capture.ButtonDragDistancePx;
        set => Apply(s => s with { Capture = s.Capture with { ButtonDragDistancePx = (int)Math.Round(value) } });
    }

    public double CancelDelayMs
    {
        get => Current.Capture.CancelDelayMs;
        set => Apply(s => s with { Capture = s.Capture with { CancelDelayMs = (int)Math.Round(value) } });
    }

    public NoMatchBehaviour NoMatch
    {
        get => Current.NoMatch;
        set => Apply(s => s with { NoMatch = value });
    }

    public RgbColor TrailColour
    {
        get => Current.Trail.Colour;
        set => Apply(s => s with { Trail = s.Trail with { Colour = value } });
    }

    public double TrailWidth
    {
        get => Current.Trail.WidthPx;
        set => Apply(s => s with { Trail = s.Trail with { WidthPx = value } });
    }

    public double TrailOpacity
    {
        get => Current.Trail.Opacity;
        set => Apply(s => s with { Trail = s.Trail with { Opacity = value } });
    }

    /// <summary>Options › Appearance › Theme (plan 0006 decision 10): Dark, Light or Follow system.</summary>
    public AppTheme Theme
    {
        get => Current.Appearance.Theme;
        set => Apply(s => s with { Appearance = s.Appearance with { Theme = value } });
    }

    public WindowBackground WindowBackground
    {
        get => Current.Appearance.WindowBackground;
        set => Apply(s => s with { Appearance = s.Appearance with { WindowBackground = value } });
    }

    public double TintPercent
    {
        get => Current.Appearance.TintPercent;
        set => Apply(s => s with { Appearance = s.Appearance with { TintPercent = (int)Math.Round(value) } });
    }

    public double CornerRadiusPx
    {
        get => Current.Appearance.CornerRadiusPx;
        set => Apply(s => s with { Appearance = s.Appearance with { CornerRadiusPx = (int)Math.Round(value) } });
    }

    /// <summary>"Same as the trail colour" (decision 6); off, <see cref="Accent"/> is the accent.</summary>
    public bool AccentFollowsTrail
    {
        get => Current.Appearance.AccentFollowsTrail;
        set => Apply(s => s with { Appearance = s.Appearance with { AccentFollowsTrail = value } });
    }

    public RgbColor Accent
    {
        get => Current.Appearance.Accent;
        set => Apply(s => s with { Appearance = s.Appearance with { Accent = value } });
    }

    public double Threshold
    {
        get => Current.Recognition.Threshold;
        set => Apply(s => s with { Recognition = s.Recognition with { Threshold = value } });
    }

    public double Precision
    {
        get => Current.Recognition.Precision;
        set => Apply(s => s with { Recognition = s.Recognition with { Precision = (int)Math.Round(value) } });
    }

    public ScoringMode ScoringMode
    {
        get => Current.Recognition.ScoringMode;
        set => Apply(s => s with { Recognition = s.Recognition with { ScoringMode = value } });
    }

    public string DetectStatus => _detection.Status;

    public bool IsDetecting => _detection.IsListening;

    /// <summary>The last validation message from the store, or null; cleared by the next accepted change.</summary>
    public string? LastError { get; private set => SetProperty(ref field, value); }

    public void DetectButton() => _detection.Start();

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _state.PropertyChanged -= OnStateChanged;
        _detection.PropertyChanged -= OnDetectionChanged;
        if (_gamepad is not null)
        {
            _gamepad.PropertyChanged -= OnGamepadChanged;
        }
    }

    private void Apply(Func<Settings, Settings> change)
    {
        var next = change(Current);
        if (next == Current)
        {
            return;
        }

        try
        {
            _settings.Apply(_ => next);
            LastError = null;
        }
        catch (SettingsValidationException exception)
        {
            LastError = exception.Message;
            OnPropertyChanged(string.Empty);
        }
    }

    private void OnSettingsChanged(object? sender, EventArgs e) => OnPropertyChanged(string.Empty);

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.StartAtLogin) or nameof(AppState.ColourMenuBarIcon))
        {
            OnPropertyChanged(e.PropertyName);
        }
        else if (e.PropertyName == nameof(AppState.StartAtLoginNote))
        {
            OnPropertyChanged(nameof(StartAtLoginNote));
            OnPropertyChanged(nameof(HasStartAtLoginNote));
        }
    }

    private void OnGamepadChanged(object? sender, PropertyChangedEventArgs e) => OnPropertyChanged(nameof(ControllerStatus));

    private void OnDetectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(DetectStatus));
        OnPropertyChanged(nameof(IsDetecting));
    }
}
