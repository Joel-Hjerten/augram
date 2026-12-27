using Augram.App.Dialogs;
using Augram.Core.Abstractions;
using Augram.Core.Config;
using Augram.Core.Gamepad;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Augram.App.Hosting;

/// <summary>
/// How the gamepad is connected and whether swipes and Mute can come from it (Joel, 2026-12-27: the app must say what requires a wired
/// controller), for the command header's note, Record's prompt and Options › General › Gamepad. Asked every
/// <see cref="Interval"/> from <see cref="Start"/> on, only while the main window shows; asking opens nothing. UI thread only.
/// </summary>
public sealed partial class GamepadConnectionState : ObservableObject, IDisposable
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    private readonly IGamepadSource _source;
    private readonly SettingsStore _settings;
    private readonly Action<Action> _marshal;
    private DispatcherTimer? _timer;

    /// <summary><paramref name="marshal"/> posts to the UI thread (<c>EngineModuleOptions.Marshal</c>).</summary>
    public GamepadConnectionState(IGamepadSource source, SettingsStore settings, Action<Action> marshal)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(marshal);
        _source = source;
        _settings = settings;
        _marshal = marshal;
        _settings.Changed += OnSettingsChanged;
        Refresh();
    }

    [ObservableProperty]
    public partial GamepadConnection Connection { get; private set; }

    /// <summary>Options › General › Gamepad › Full wireless mode is on: a wireless pad is switched, so nothing needs the cable.</summary>
    [ObservableProperty]
    public partial bool FullWirelessMode { get; private set; }

    /// <summary>A pad is connected, and neither a swipe nor Mute can come from it.</summary>
    public bool LacksFullReport => Connection == GamepadConnection.Wireless && !FullWirelessMode;

    /// <summary>From now on follows the pad being plugged in, unplugged or connected wirelessly. Once.</summary>
    public void Start()
    {
        _timer ??= new DispatcherTimer(Interval, DispatcherPriority.Background, (_, _) =>
        {
            if (DialogHost.MainWindow is { IsVisible: true })
            {
                Refresh();
            }
        });
        _timer.Start();
    }

    public void Refresh()
    {
        FullWirelessMode = _settings.Current.General.FullWirelessMode;
        Connection = _source.Connection;
    }

    public void Dispose()
    {
        _timer?.Stop();
        _settings.Changed -= OnSettingsChanged;
    }

    private void OnSettingsChanged(object? sender, EventArgs e) => _marshal(Refresh);
}
