using Augram.App.Declarations;
using Augram.App.Hosting;
using Augram.App.Hosting.Launch;
using Augram.App.Hosting.Startup;
using Augram.App.Screens;
using Augram.App.Tests.Support;
using Augram.App.ViewModels;
using Augram.Core.Abstractions;
using Augram.Core.Capture;
using Augram.Core.Config;
using Augram.Core.Diagnostics;
using Augram.Core.Gamepad;
using Augram.Core.Mapping;
using Augram.Core.Steps.Hotkey;
using Xunit;

namespace Augram.App.Tests.Hosting;

/// <summary>The Options view model round-trips through <see cref="SettingsStore"/> and follows every store change.</summary>
public sealed class AppSettingsViewModelTests
{
    [Fact]
    public void SettersWriteTheStore_OneVersionEach()
    {
        using var engine = new EngineFixture(start: false);
        using var vm = Create(engine);

        vm.StrokeButton = MouseButton.Middle;
        vm.StartDistancePx = 40;
        vm.TrailColour = new RgbColor(1, 2, 3);
        vm.Threshold = 80;

        var current = engine.Settings.Current;
        Assert.Equal(MouseButton.Middle, current.General.StrokeButton);
        Assert.Equal(40, current.Capture.StartDistancePx);
        Assert.Equal(new RgbColor(1, 2, 3), current.Trail.Colour);
        Assert.Equal(80, current.Recognition.Threshold);
        Assert.Equal(4, engine.Settings.Version);
    }

    [Fact]
    public void FullWirelessMode_AreOffUntilChosen_AndReachTheEngine()
    {
        using var engine = new EngineFixture(start: false);
        using var link = new EngineSettingsLink(engine.Settings, new MappingStore(), engine.Host);
        using var vm = Create(engine);
        Assert.False(vm.FullWirelessMode);

        vm.FullWirelessMode = true;

        Assert.True(engine.Settings.Current.General.FullWirelessMode);
        Assert.True(engine.Host.FullWirelessMode);
    }

    [Fact]
    public void ControllerStatus_SaysHowThePadIsConnected_AndWhatWorks()
    {
        using var engine = new EngineFixture(start: false);
        using var link = new StartAtLoginLink(engine.Settings, new NullStartupRegistration(), NullEventLog.Instance, TestBuilds.Release);
        using var state = new AppState(engine.Settings, link);
        using var detection = new StrokeButtonDetection(engine.Host, engine.Settings, action => action());
        var pad = new FakeGamepadSource();
        using var connection = new GamepadConnectionState(pad, engine.Settings, action => action());
        using var vm = new AppSettingsViewModel(engine.Settings, state, detection, connection);
        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        Assert.Equal("No DualSense connected.", vm.ControllerStatus);

        pad.Connection = GamepadConnection.Wireless;
        connection.Refresh();
        Assert.Equal("Wireless: buttons work; swipes and Mute require a wired controller.", vm.ControllerStatus);
        Assert.Contains(nameof(vm.ControllerStatus), raised);

        vm.FullWirelessMode = true;
        Assert.Equal("Wireless in full mode: everything works.", vm.ControllerStatus);

        pad.Connection = GamepadConnection.Wired;
        connection.Refresh();
        Assert.Equal("Wired: everything works.", vm.ControllerStatus);
    }

    [Fact]
    public void SettingTheSameValueIsNotAChange()
    {
        using var engine = new EngineFixture(start: false);
        using var vm = Create(engine);

        vm.StrokeButton = vm.StrokeButton;
        vm.TrailWidth = vm.TrailWidth;

        Assert.Equal(0, engine.Settings.Version);
    }

    [Fact]
    public void TheAppearanceSetters_CommitOneStoreChangeEach()
    {
        using var engine = new EngineFixture(start: false);
        using var vm = Create(engine);

        vm.Theme = AppTheme.Light;
        vm.WindowBackground = WindowBackground.WallpaperTint;
        vm.TintPercent = 40.4;
        vm.CornerRadiusPx = 6;
        vm.AccentFollowsTrail = false;
        vm.Accent = new RgbColor(91, 155, 255);
        vm.Theme = AppTheme.Light;

        var expected = new AppearanceSettings
        {
            Theme = AppTheme.Light,
            WindowBackground = WindowBackground.WallpaperTint,
            TintPercent = 40,
            CornerRadiusPx = 6,
            AccentFollowsTrail = false,
            Accent = new RgbColor(91, 155, 255),
        };
        Assert.Equal(expected, engine.Settings.Current.Appearance);
        Assert.Equal((AppTheme.Light, WindowBackground.WallpaperTint, 40d, 6d, false), (vm.Theme, vm.WindowBackground, vm.TintPercent, vm.CornerRadiusPx, vm.AccentFollowsTrail));
        Assert.Equal(expected.Accent, vm.Accent);
        Assert.Equal(6, engine.Settings.Version);
    }

    [Fact]
    public void AnOutOfRangeCornerRounding_LeavesTheStoreAlone_AndReportsWhy()
    {
        using var engine = new EngineFixture(start: false);
        using var vm = Create(engine);

        vm.CornerRadiusPx = 30;

        Assert.Equal(12, vm.CornerRadiusPx);
        Assert.Equal(0, engine.Settings.Version);
        Assert.NotNull(vm.LastError);
        Assert.Contains("Corner rounding", vm.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public void AStoreChangeFromOutsideRefreshesEveryBinding()
    {
        using var engine = new EngineFixture(start: false);
        using var vm = Create(engine);
        var raised = new List<string?>();
        vm.StrokeButton = MouseButton.X1;
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        engine.Settings.Undo();

        Assert.Equal(MouseButton.Right, vm.StrokeButton);
        Assert.Contains(string.Empty, raised);
    }

    [Fact]
    public void ARejectedValueLeavesTheStoreAlone_AndReportsWhy()
    {
        using var engine = new EngineFixture(start: false);
        using var vm = Create(engine);

        vm.TrailWidth = 500;

        Assert.Equal(5, vm.TrailWidth);
        Assert.Equal(0, engine.Settings.Version);
        Assert.NotNull(vm.LastError);
        Assert.Contains("Trail width", vm.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public void TheThemeSection_DisablesTintUnderSolid_AndShowsTheAccentColourOnlyWhenItDoesNotFollowTheTrail()
    {
        using var engine = new EngineFixture(start: false);
        using var link = new StartAtLoginLink(engine.Settings, new NullStartupRegistration(), NullEventLog.Instance, TestBuilds.Release);
        using var state = new AppState(engine.Settings, link);
        using var detection = new StrokeButtonDetection(engine.Host, engine.Settings, action => action());
        using var vm = new AppSettingsViewModel(engine.Settings, state, detection);
        var fields = Assert.IsType<FormScreen>(OptionsScreen.DeclareAppearance(vm)).Sections.Single(section => section.Title == OptionsScreen.ThemeTitle).Fields;
        var tint = fields.Single(field => field.Label == "Tint");
        var accent = fields.Single(field => field.Label == "Accent colour");

        Assert.True(tint.Enabled!.Get());
        Assert.False(accent.Visible!.Get());

        vm.WindowBackground = WindowBackground.Solid;
        vm.AccentFollowsTrail = false;

        Assert.False(tint.Enabled.Get());
        Assert.True(accent.Visible.Get());
        Assert.Equal(WindowBackground.Solid, engine.Settings.Current.Appearance.WindowBackground);
    }

    [Fact]
    public void StartAtLoginGoesThroughAppState()
    {
        using var engine = new EngineFixture(start: false);
        var registration = new NullStartupRegistration();
        using var link = new StartAtLoginLink(engine.Settings, registration, NullEventLog.Instance, TestBuilds.Release);
        using var state = new AppState(engine.Settings, link);
        using var detection = new StrokeButtonDetection(engine.Host, engine.Settings, action => action());
        using var vm = new AppSettingsViewModel(engine.Settings, state, detection);
        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        vm.StartAtLogin = true;

        Assert.True(registration.IsEnabled);
        Assert.True(engine.Settings.Current.General.StartAtLogin);
        Assert.Contains(nameof(AppSettingsViewModel.StartAtLogin), raised);
    }

    [Fact]
    public void TheStartAtLoginNote_IsARowUnderTheToggle_ShownOnlyWhileThereIsOne()
    {
        using var engine = new EngineFixture(start: false);
        engine.Settings.SetGeneral(engine.Settings.Current.General with { StartAtLogin = true });
        var registration = new RecordingStartupRegistration(StartupStatus.DisabledByUser);
        using var link = new StartAtLoginLink(engine.Settings, registration, NullEventLog.Instance, TestBuilds.Release);
        using var state = new AppState(engine.Settings, link);
        using var detection = new StrokeButtonDetection(engine.Host, engine.Settings, action => action());
        using var vm = new AppSettingsViewModel(engine.Settings, state, detection);
        var fields = Assert.IsType<FormScreen>(OptionsScreen.DeclareGeneral(vm)).Sections.Single(section => section.Title == "General").Fields.ToList();
        var toggle = fields.FindIndex(field => field.Label == "Start at login");
        var note = Assert.IsType<NoteField>(fields[toggle + 1]);
        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        Assert.Equal(OptionsScreen.StartAtLoginNoteLabel, note.Label);
        Assert.False(note.Visible!.Get());

        link.SyncStartupRegistration();

        Assert.True(note.Visible.Get());
        Assert.Equal(state.StartAtLoginNote, note.Text.Get());
        Assert.False(vm.StartAtLogin);
        Assert.Contains(nameof(AppSettingsViewModel.StartAtLoginNote), raised);
        Assert.Contains(nameof(AppSettingsViewModel.HasStartAtLoginNote), raised);
    }

    [Fact]
    public void ConfigFolderIsTheAppPath()
    {
        using var engine = new EngineFixture(start: false);
        using var vm = Create(engine);

        Assert.Equal(AppPaths.ConfigFolder, vm.ConfigFolder);
    }

    [Fact]
    public void TheIgnoreKeysAreFourCheckBoxes_AndSeveralCanBeTicked()
    {
        using var engine = new EngineFixture(start: false);
        using var vm = Create(engine);
        var general = Assert.IsType<FormScreen>(OptionsScreen.DeclareGeneral(vm)).Sections.Single(section => section.Title == "General");
        var keys = Assert.Single(general.Fields.OfType<TogglesField>(), field => field.Label == "Ignore keys");

        Assert.Equal(
            new[] { KeyModifiers.Control, KeyModifiers.Alt, KeyModifiers.Shift, KeyModifiers.Meta }.Select(key => HotkeyText.Format(key, KeyCode.None)),
            keys.Options.Select(option => option.Caption));

        keys.Options[0].Value.Set(true);
        keys.Options[3].Value.Set(true);
        Assert.Equal(KeyModifiers.Control | KeyModifiers.Meta, engine.Settings.Current.General.IgnoreKey);

        keys.Options[0].Value.Set(false);
        Assert.Equal(KeyModifiers.Meta, engine.Settings.Current.General.IgnoreKey);
        Assert.False(keys.Options[0].Value.Get());
        Assert.True(keys.Options[3].Value.Get());
    }

    private static AppSettingsViewModel Create(EngineFixture engine)
    {
        var link = new StartAtLoginLink(engine.Settings, new NullStartupRegistration(), NullEventLog.Instance, TestBuilds.Release);
        var state = new AppState(engine.Settings, link);
        var detection = new StrokeButtonDetection(engine.Host, engine.Settings, action => action());
        return new AppSettingsViewModel(engine.Settings, state, detection);
    }
}
