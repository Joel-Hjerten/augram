using Augram.App.Components;
using Augram.App.Components.Capture;
using Augram.App.Components.CommandHeader;
using Augram.App.Components.CommandTree;
using Augram.App.Hosting;
using Augram.App.Tests.Support;
using Augram.App.ViewModels.Commands;
using Augram.Core.Config;
using Augram.Core.Gamepad;
using Augram.Core.Mapping;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Xunit;
using static Augram.App.Tests.Commands.CommandsTestData;

namespace Augram.App.Tests.Commands;

/// <summary>
/// The Gamepad trigger in the editor (plan 0016), the header over a real view model: the kind starts as a swipe down, the pad's
/// boxes replace the mouse's and keyboard's, the Then choice and Record set what fires, and a swipe another command has waits
/// as a draft with Swap and Take it.
/// </summary>
public sealed class CommandHeaderGamepadTests
{
    private static readonly Trigger.GamepadTrigger SwipeDown = Trigger.ForGamepad(new GamepadInput.Swipe(SwipeDirection.Down));
    private static readonly Trigger.GamepadTrigger CreateLeft = Trigger.ForGamepad(new GamepadInput.Press(GamepadButtons.DpadLeft), GamepadButtons.Create);

    [AvaloniaFact]
    public void Gamepad_StartsAsASwipeDown_AndThePadsBoxesReplaceTheMouses()
    {
        var (header, vm, store) = Show(("Alt + Tab", Trigger.None));

        header.ChooseKind(TriggerKind.Gamepad);

        Assert.Equal(SwipeDown, Find(store, "Alt + Tab").Trigger);
        Assert.Equal((TriggerKind.Gamepad, "Swipe down"), (vm.SelectedCommand!.TriggerKind, vm.SelectedCommand.TriggerText));
        Assert.False(Part<CheckBox>(header, "PART_HoldLeft").IsEffectivelyVisible);
        Assert.False(Part<CheckBox>(header, "PART_KeyShift").IsEffectivelyVisible);

        Part<CheckBox>(header, "PART_GamepadCreate").IsChecked = true;
        Part<ComboBox>(header, "PART_GamepadInput").SelectedIndex = CommandHeader.GamepadInputLabels.ToList().IndexOf("D-pad left");

        Assert.Equal(CreateLeft, Find(store, "Alt + Tab").Trigger);
        Assert.Equal("Create + D-pad left", vm.SelectedCommand!.TriggerText);
        Assert.False(Part<CheckBox>(header, "PART_GamepadDpadLeft").IsEnabled, "the button that fires cannot also be held");

        header.ChooseKind(TriggerKind.Wheel);
        Assert.True(Part<CheckBox>(header, "PART_HoldLeft").IsEffectivelyVisible);
        Assert.False(Part<Button>(header, "PART_RecordGamepad").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void Record_FillsInWhatThePadDid_Once()
    {
        var (header, _, store) = Show(("Alt + Tab", SwipeDown));
        var pad = (FakeGamepadCapture)header.GamepadCapture!;

        Click(Part<Button>(header, "PART_RecordGamepad"));
        Assert.Equal((true, GamepadRecording.ListeningText), (header.IsRecordingGamepad, header.GamepadStatus));
        pad.Play(CreateLeft);
        pad.Play(SwipeDown);

        Assert.Equal(CreateLeft, Find(store, "Alt + Tab").Trigger);
        Assert.Equal((false, false, string.Empty), (header.IsRecordingGamepad, pad.IsArmed, header.GamepadStatus));

        pad.Available = false;
        header.RecordGamepad();
        Assert.Equal((false, GamepadRecording.EngineOffText), (header.IsRecordingGamepad, header.GamepadStatus));
    }

    [AvaloniaFact]
    public void ASwipe_SaysItRequiresAWiredController_AndFollowsTheConnection()
    {
        var pad = new FakeGamepadSource { Connection = GamepadConnection.Wired };
        var settings = new SettingsStore(Settings.Default);
        using var connection = new GamepadConnectionState(pad, settings, action => action());
        var (header, vm, store) = Show(connection, ("Alt + Tab", SwipeDown), ("Desktop", CreateLeft));
        Assert.Equal(CommandHeader.RequiresWiredText, header.WiredNote);

        pad.Connection = GamepadConnection.Wireless;
        connection.Refresh();
        Assert.Equal(CommandHeader.WirelessNowText, header.WiredNote);
        header.RecordGamepad();
        Assert.Equal(GamepadRecording.ButtonsOnlyText, header.GamepadStatus);

        settings.Apply(s => s with { General = s.General with { FullWirelessMode = true } });
        Assert.Null(header.WiredNote);
        header.RecordGamepad();
        Assert.Equal(GamepadRecording.ListeningText, header.GamepadStatus);

        settings.Apply(s => s with { General = s.General with { FullWirelessMode = false } });
        vm.ShowCommand(Find(store, "Desktop").Id);
        Assert.Null(header.WiredNote);
    }

    [AvaloniaFact]
    public void ARow_SaysWired_ForACommandThatNeedsIt_AndForNoOther()
    {
        var mute = Trigger.ForGamepad(new GamepadInput.Press(GamepadButtons.South), GamepadButtons.Mute);
        var (_, vm, store) = Show(("Alt + Tab", SwipeDown), ("Mute", mute), ("Desktop", CreateLeft));

        bool Says(string name)
        {
            vm.ShowCommand(Find(store, name).Id);
            var row = new CommandRow { Item = vm.SelectedCommand };
            new Window { Content = row }.Show();
            return row.GetVisualDescendants().OfType<TextBlock>().Single(part => part.Name == "PART_Wired").IsVisible;
        }

        Assert.Equal((true, true, false), (Says("Alt + Tab"), Says("Mute"), Says("Desktop")));
    }

    [AvaloniaFact]
    public void SelectingAnotherCommand_StopsTheRecording()
    {
        var (header, vm, store) = Show(("Alt + Tab", SwipeDown), ("Desktop", CreateLeft));
        header.RecordGamepad();

        vm.ShowCommand(Find(store, "Desktop").Id);

        Assert.False(((FakeGamepadCapture)header.GamepadCapture!).IsArmed);
        Assert.False(header.IsRecordingGamepad);
    }

    [AvaloniaFact]
    public void ASwipeAnotherCommandHas_WaitsAsADraft_WithSwapAndTakeIt()
    {
        var (header, vm, store) = Show(("Desktop", CreateLeft), ("Alt + Tab", SwipeDown));

        header.ChooseGamepad(SwipeDown);

        Assert.Equal(CreateLeft, Find(store, "Desktop").Trigger);
        Assert.Equal("Not saved yet: 'Alt + Tab' already uses Swipe down here. Change the swipe or button, or what is held.", vm.SelectedCommand!.DraftNote);
        Assert.True(vm.SelectedCommand.CanSwapTrigger);
        Assert.True(vm.SelectedCommand.CanTakeTrigger);
    }

    /// <summary>The first command selected in a header bound to its view model, with a fake pad.</summary>
    private static (CommandHeader Header, CommandsViewModel ViewModel, MappingStore Store) Show(params (string Name, Trigger Trigger)[] commands) => Show(null, commands);

    private static (CommandHeader Header, CommandsViewModel ViewModel, MappingStore Store) Show(GamepadConnectionState? connection, params (string Name, Trigger Trigger)[] commands)
    {
        var (vm, store) = CommandsViewModelButtonTriggerTests.GlobalWith(commands);
        vm.ShowCommand(Find(store, commands[0].Name).Id);
        var header = new CommandHeader { GamepadCapture = new FakeGamepadCapture() };
        header.Bind(CommandHeader.ItemProperty, new Binding(nameof(CommandsViewModel.SelectedCommand)) { Source = vm });
        header.ActionRequested += (_, e) => vm.Handle(e);
        // The connection comes as it does in the app: from the ports, looked up when the header is attached.
        var window = new Window { Content = header, Width = 1000, Height = 700 };
        window.Resources[ComponentPorts.ResourceKey] = new ComponentPorts { GamepadConnection = connection };
        window.Show();
        return (header, vm, store);
    }

    private static T Part<T>(CommandHeader header, string name)
        where T : Control
        => header.GetVisualDescendants().OfType<T>().Single(part => part.Name == name);

    private static void Click(Button button) => button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
}
