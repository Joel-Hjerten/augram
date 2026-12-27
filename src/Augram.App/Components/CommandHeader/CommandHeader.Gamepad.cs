using System.ComponentModel;
using Augram.App.Components.Capture;
using Augram.App.Components.CommandTree;
using Augram.App.Components.Parts;
using Augram.App.Hosting;
using Augram.Core.Gamepad;
using Augram.Core.Mapping;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Augram.App.Components.CommandHeader;

/// <summary>
/// The gamepad half of <see cref="CommandHeader"/> (plan 0016): for the Gamepad kind the pad's buttons take the place of the
/// mouse's and keyboard's "While holding" boxes (<c>PART_GamepadHeld</c>, one box per button, made here), and the "Then" row has
/// the input that fires it (<c>PART_GamepadInput</c>: the swipes, then the buttons) with <c>PART_RecordGamepad</c> beside it,
/// which fills both in from the pad (<see cref="GamepadRecording"/>). The button that fires cannot also be held, so its box is
/// locked unticked. A trigger that needs one (a swipe, Mute) has a note under the row that it requires a wired controller, and
/// that the one connected is wireless (<see cref="ComponentPorts.GamepadConnection"/>). Everything only asks (<see cref="CommandTreeAction.SetGamepadTrigger"/>), then shows the item's trigger.
/// </summary>
public sealed partial class CommandHeader
{
    public static readonly StyledProperty<bool> IsGamepadKindProperty =
        AvaloniaProperty.Register<CommandHeader, bool>(nameof(IsGamepadKind));

    public static readonly StyledProperty<bool> ShowsHoldProperty =
        AvaloniaProperty.Register<CommandHeader, bool>(nameof(ShowsHold));

    public static readonly StyledProperty<bool> IsRecordingGamepadProperty =
        AvaloniaProperty.Register<CommandHeader, bool>(nameof(IsRecordingGamepad));

    public static readonly StyledProperty<string> GamepadStatusProperty =
        AvaloniaProperty.Register<CommandHeader, string>(nameof(GamepadStatus), string.Empty);

    public static readonly StyledProperty<string?> WiredNoteProperty =
        AvaloniaProperty.Register<CommandHeader, string?>(nameof(WiredNote));

    public const string RequiresWiredText = "This requires a wired controller.";
    public const string WirelessNowText = "This requires a wired controller. Yours is wireless now, so it won't fire until you connect the cable.";

    private readonly Dictionary<GamepadButtons, CheckBox> _gamepadBoxes = [];
    private AskingDropdown? _gamepadInput;
    private GamepadRecording? _gamepadRecording;
    private CommandId? _recordingFor;
    private GamepadConnectionState? _followedConnection;

    /// <summary>The labels of the Then choice, in <see cref="GamepadInput.All"/> order.</summary>
    public static IReadOnlyList<string> GamepadInputLabels { get; } = [.. GamepadInput.All.Select(input => Augram.Core.Text.Sentence.Capitalised(input.Describe()))];

    /// <summary>The trigger is a gamepad trigger: the pad's rows show.</summary>
    public bool IsGamepadKind
    {
        get => GetValue(IsGamepadKindProperty);
        private set => SetValue(IsGamepadKindProperty, value);
    }

    /// <summary>Shows the mouse's and keyboard's "While holding" rows: every kind but a gamepad trigger and a hold remap's input.</summary>
    public bool ShowsHold
    {
        get => GetValue(ShowsHoldProperty);
        private set => SetValue(ShowsHoldProperty, value);
    }

    public bool IsRecordingGamepad
    {
        get => GetValue(IsRecordingGamepadProperty);
        private set => SetValue(IsRecordingGamepadProperty, value);
    }

    /// <summary>What Record says: the prompt while it listens, or why nothing came.</summary>
    public string GamepadStatus
    {
        get => GetValue(GamepadStatusProperty);
        private set => SetValue(GamepadStatusProperty, value);
    }

    /// <summary>That the trigger requires a wired controller (<see cref="CommandItem.RequiresWired"/>); null for any other, and while Options › Full wireless mode makes it untrue.</summary>
    public string? WiredNote
    {
        get => GetValue(WiredNoteProperty);
        private set => SetValue(WiredNoteProperty, value);
    }

    /// <summary>Explicit gamepad capture for Record (tests, gallery); null looks up the application resource.</summary>
    public IGamepadCapture? GamepadCapture { get; set; }

    /// <summary>What a pad box, the Then choice and Record do: asks the host for <paramref name="trigger"/>.</summary>
    public void ChooseGamepad(Trigger.GamepadTrigger trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        if (Item is { Trigger: Trigger.GamepadTrigger current } item && current != trigger)
        {
            ActionRequested?.Invoke(this, new CommandTreeActionEventArgs(CommandTreeAction.SetGamepadTrigger, command: item, gamepad: trigger));
        }

        ApplyGamepad();
    }

    /// <summary>Record: waits for the next combination or swipe on the pad and asks for it.</summary>
    public void RecordGamepad()
    {
        if (Item is not { Trigger: Trigger.GamepadTrigger } item)
        {
            return;
        }

        if (_gamepadRecording is null)
        {
            var recording = new GamepadRecording(this, ChooseGamepad);
            recording.Changed += (_, _) =>
            {
                IsRecordingGamepad = recording.IsListening;
                GamepadStatus = recording.Status;
            };
            _gamepadRecording = recording;
        }

        _recordingFor = item.Id;
        _gamepadRecording.Capture = GamepadCapture;
        _gamepadRecording.ButtonsOnly = _followedConnection?.LacksFullReport == true;
        _gamepadRecording.Start();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _followedConnection = ComponentPorts.Near(this)?.GamepadConnection;
        if (_followedConnection is { } connection)
        {
            connection.PropertyChanged += OnGamepadConnectionChanged;
        }

        ApplyWiredNote();
    }

    private void UnfollowGamepadConnection()
    {
        if (_followedConnection is { } connection)
        {
            connection.PropertyChanged -= OnGamepadConnectionChanged;
            _followedConnection = null;
        }
    }

    private void OnGamepadConnectionChanged(object? sender, PropertyChangedEventArgs e) => ApplyWiredNote();

    private void ApplyWiredNote()
    {
        WiredNote = Item?.RequiresWired == true && _followedConnection?.FullWirelessMode != true
            ? _followedConnection?.LacksFullReport == true ? WirelessNowText : RequiresWiredText
            : null;
    }

    private void FindGamepadParts(TemplateAppliedEventArgs e)
    {
        _gamepadBoxes.Clear();
        if (e.NameScope.Find<Panel>("PART_GamepadHeld") is { } held)
        {
            held.Children.Clear();
            foreach (var button in GamepadButtonsExtensions.DisplayOrder)
            {
                var box = new CheckBox { Name = "PART_Gamepad" + button, Content = button.Label() };
                box.Classes.Add("toggle-option");
                box.IsCheckedChanged += (_, _) =>
                {
                    if (!_applying && Item is { Trigger: Trigger.GamepadTrigger trigger })
                    {
                        ChooseGamepad(Trigger.ForGamepad(trigger.Input, box.IsChecked == true ? trigger.Held | button : trigger.Held & ~button));
                    }
                };
                _gamepadBoxes[button] = box;
                held.Children.Add(box);
            }
        }

        if (e.NameScope.Find<ComboBox>("PART_GamepadInput") is { } input)
        {
            _gamepadInput = new AskingDropdown(input, index =>
            {
                if (Item is { Trigger: Trigger.GamepadTrigger trigger })
                {
                    ChooseGamepad(Trigger.ForGamepad(GamepadInput.All[index], trigger.Held));
                }
            });
        }

        e.OnClick("PART_RecordGamepad", RecordGamepad);
    }

    /// <summary>Puts the pad's rows on the item's trigger; a recording for another command, or for a trigger no longer a gamepad's, stops.</summary>
    private void ApplyGamepad()
    {
        var trigger = Item?.Trigger as Trigger.GamepadTrigger;
        if (_recordingFor is { } id && (trigger is null || Item?.Id != id))
        {
            _recordingFor = null;
            _gamepadRecording?.Stop();
        }

        IsGamepadKind = trigger is not null;
        ShowsHold = trigger is null && !IsInputCommand;
        var fires = trigger?.Input is GamepadInput.Press press ? press.Button : GamepadButtons.None;
        _applying = true;
        try
        {
            foreach (var (button, box) in _gamepadBoxes)
            {
                box.IsEnabled = button != fires;
                box.IsChecked = trigger is not null && (trigger.Held & button) != 0;
            }
        }
        finally
        {
            _applying = false;
        }

        ApplyWiredNote();
        _gamepadInput?.Show(GamepadInputLabels, trigger is null ? -1 : GamepadInput.All.ToList().IndexOf(trigger.Input));
    }
}
