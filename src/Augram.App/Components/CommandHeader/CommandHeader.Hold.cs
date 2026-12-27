using Augram.App.Components.CommandTree;
using Augram.App.Components.Parts;
using Augram.Core.Abstractions;
using Augram.Core.Capture;
using Augram.Core.Mapping;
using Augram.Core.Steps.Hotkey;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Augram.App.Components.CommandHeader;

/// <summary>
/// The trigger-combination half of <see cref="CommandHeader"/> (F1 "Triggers as combinations", Joel 2026-10-09): the wheel
/// direction beside the kind (<c>PART_WheelDirection</c>: Up / Down), the "While holding" boxes for the buttons
/// (<c>PART_HoldStroke</c>, <c>PART_HoldLeft</c>, <c>PART_HoldRight</c>, <c>PART_HoldMiddle</c>, <c>PART_HoldX1</c>,
/// <c>PART_HoldX2</c>) and the keys (<c>PART_KeyControl</c>, <c>PART_KeyAlt</c>, <c>PART_KeyShift</c>, <c>PART_KeyMeta</c>,
/// labelled Ctrl / Alt / Shift / Win, or Ctrl / Opt / Shift / Cmd on a Mac, through <see cref="HotkeyText"/>), and when they
/// must have gone down (<c>PART_Capture</c>, shown once something besides the anchor is held). The stroke button's box is
/// ticked and locked for a gesture or a click (it draws, it clicks) and free for a wheel trigger. Every box only asks
/// (<see cref="CommandTreeAction.SetTriggerHold"/>); <see cref="ApplyHold"/> then shows the item's trigger: what is stored, or
/// the draft the host keeps while the combination is not valid yet, with <see cref="DraftNote"/> saying why (Joel, 2026-10-09).
/// </summary>
public sealed partial class CommandHeader
{
    public static readonly StyledProperty<bool> IsWheelKindProperty =
        AvaloniaProperty.Register<CommandHeader, bool>(nameof(IsWheelKind));

    public static readonly StyledProperty<bool> IsDragKindProperty =
        AvaloniaProperty.Register<CommandHeader, bool>(nameof(IsDragKind));

    public static readonly StyledProperty<string?> ThenLabelProperty =
        AvaloniaProperty.Register<CommandHeader, string?>(nameof(ThenLabel));

    public static readonly StyledProperty<bool> HasThenChoiceProperty =
        AvaloniaProperty.Register<CommandHeader, bool>(nameof(HasThenChoice));

    public static readonly StyledProperty<bool> HasHoldMembersProperty =
        AvaloniaProperty.Register<CommandHeader, bool>(nameof(HasHoldMembers));

    public static readonly StyledProperty<string?> AnchorWarningProperty =
        AvaloniaProperty.Register<CommandHeader, string?>(nameof(AnchorWarning));

    public static readonly StyledProperty<string?> TriggerNoteProperty =
        AvaloniaProperty.Register<CommandHeader, string?>(nameof(TriggerNote));

    public static readonly StyledProperty<string?> DraftNoteProperty =
        AvaloniaProperty.Register<CommandHeader, string?>(nameof(DraftNote));

    private static readonly (string Part, HeldButtons Flag)[] ButtonParts =
    [
        ("PART_HoldStroke", HeldButtons.Stroke),
        ("PART_HoldLeft", HeldButtons.Left),
        ("PART_HoldRight", HeldButtons.Right),
        ("PART_HoldMiddle", HeldButtons.Middle),
        ("PART_HoldX1", HeldButtons.X1),
        ("PART_HoldX2", HeldButtons.X2),
    ];

    private static readonly (string Part, KeyModifiers Flag)[] KeyParts =
    [
        ("PART_KeyControl", KeyModifiers.Control),
        ("PART_KeyAlt", KeyModifiers.Alt),
        ("PART_KeyShift", KeyModifiers.Shift),
        ("PART_KeyMeta", KeyModifiers.Meta),
    ];

    private readonly Dictionary<HeldButtons, CheckBox> _buttonBoxes = [];
    private readonly Dictionary<KeyModifiers, CheckBox> _keyBoxes = [];
    private AskingDropdown? _wheel;
    private AskingDropdown? _capture;

    /// <summary>The labels of the wheel direction choice, in <see cref="TriggerKindExtensions.Directions"/> order.</summary>
    public static IReadOnlyList<string> DirectionLabels { get; } = [.. TriggerKindExtensions.Directions.Select(direction => direction.Label())];

    /// <summary>The labels of the capture choice, in <see cref="TriggerKindExtensions.Captures"/> order.</summary>
    public static IReadOnlyList<string> CaptureLabels { get; } = [.. TriggerKindExtensions.Captures.Select(capture => capture.Label())];

    /// <summary>The key box labels on this platform, Ctrl / Alt / Shift / Win or Ctrl / Opt / Shift / Cmd (<see cref="HotkeyText.Names"/>).</summary>
    public static string KeyLabel(KeyModifiers key) => HotkeyText.Format(key, KeyCode.None);

    /// <summary>Shows the Up / Down choice: the trigger is a wheel trigger.</summary>
    public bool IsWheelKind
    {
        get => GetValue(IsWheelKindProperty);
        private set => SetValue(IsWheelKindProperty, value);
    }

    /// <summary>The trigger is a drag trigger (plan 0015): the Drag distance row is its "Then drag" row.</summary>
    public bool IsDragKind
    {
        get => GetValue(IsDragKindProperty);
        private set => SetValue(IsDragKindProperty, value);
    }

    /// <summary>
    /// The label of the row under While holding (Joel, 2026-11-13: the card reads in the order things happen): "Then press" with
    /// the pressed button, "Then wheel" with Up / Down, "Then drag" on the drag distance row; null hides the row (and for a drag
    /// trigger, whose row is the Drag distance row).
    /// </summary>
    public string? ThenLabel
    {
        get => GetValue(ThenLabelProperty);
        private set => SetValue(ThenLabelProperty, value);
    }

    /// <summary>Shows the row under While holding with the wheel's direction, the pressed button or a gamepad trigger's input.</summary>
    public bool HasThenChoice
    {
        get => GetValue(HasThenChoiceProperty);
        private set => SetValue(HasThenChoiceProperty, value);
    }

    /// <summary>Shows the capture choice: the trigger holds keys, or buttons besides its anchor.</summary>
    public bool HasHoldMembers
    {
        get => GetValue(HasHoldMembersProperty);
        private set => SetValue(HasHoldMembersProperty, value);
    }

    /// <summary>Which clicks now wait for release or a move (an anchor other than the stroke button; <see cref="CommandItem.AnchorWarning"/>).</summary>
    public string? AnchorWarning
    {
        get => GetValue(AnchorWarningProperty);
        private set => SetValue(AnchorWarningProperty, value);
    }

    /// <summary>F8 for the trigger (<see cref="CommandItem.TriggerNote"/>): converted from the other platform, own here, or none here.</summary>
    public string? TriggerNote
    {
        get => GetValue(TriggerNoteProperty);
        private set => SetValue(TriggerNoteProperty, value);
    }

    /// <summary>
    /// The warning under the trigger rows while the item is a draft the host could not save yet (<see cref="CommandHeaderItem.DraftNote"/>:
    /// "Not saved yet: 'Volume up' already uses Stroke button + wheel up here. …"); null for a stored trigger.
    /// </summary>
    public string? DraftNote
    {
        get => GetValue(DraftNoteProperty);
        private set => SetValue(DraftNoteProperty, value);
    }

    /// <summary>The direction the wheel choice shows; -1 without a wheel trigger.</summary>
    public int WheelIndex => _wheel?.SelectedIndex ?? -1;

    /// <summary>What a "While holding" box or the capture choice does: asks the host for the command's trigger to hold <paramref name="hold"/>.</summary>
    public void ChooseHold(TriggerHold hold)
    {
        ArgumentNullException.ThrowIfNull(hold);
        if (Item is { } item && hold != item.Trigger.Hold)
        {
            ActionRequested?.Invoke(this, new CommandTreeActionEventArgs(CommandTreeAction.SetTriggerHold, command: item, hold: hold));
        }

        ApplyHold();
    }

    /// <summary>What the Up / Down choice does: asks the host for the other direction.</summary>
    public void ChooseWheel(WheelDirection direction)
    {
        if (Item is { Trigger: Trigger.WheelTrigger wheel } item && wheel.Direction != direction)
        {
            ActionRequested?.Invoke(this, new CommandTreeActionEventArgs(CommandTreeAction.SetWheelDirection, command: item, wheel: direction));
        }

        ApplyHold();
    }

    private void FindHoldParts(TemplateAppliedEventArgs e)
    {
        _buttonBoxes.Clear();
        _keyBoxes.Clear();
        foreach (var (part, flag) in ButtonParts)
        {
            if (e.NameScope.Find<CheckBox>(part) is { } box)
            {
                _buttonBoxes[flag] = box;
                box.IsCheckedChanged += (_, _) => Toggled(hold => hold with { Buttons = Flip(hold.Buttons, flag, box.IsChecked == true) });
            }
        }

        foreach (var (part, flag) in KeyParts)
        {
            if (e.NameScope.Find<CheckBox>(part) is { } box)
            {
                box.Content = KeyLabel(flag);
                _keyBoxes[flag] = box;
                box.IsCheckedChanged += (_, _) => Toggled(hold => hold with { Keys = box.IsChecked == true ? hold.Keys | flag : hold.Keys & ~flag });
            }
        }

        if (e.NameScope.Find<ComboBox>("PART_WheelDirection") is { } wheel)
        {
            _wheel = new AskingDropdown(wheel, index => ChooseWheel(TriggerKindExtensions.Directions[index]));
        }

        if (e.NameScope.Find<ComboBox>("PART_Capture") is { } capture)
        {
            _capture = new AskingDropdown(capture, index =>
            {
                if (Item is { } item)
                {
                    ChooseHold(item.Trigger.Hold with { Capture = TriggerKindExtensions.Captures[index] });
                }
            });
        }
    }

    private static HeldButtons Flip(HeldButtons buttons, HeldButtons flag, bool on) => on ? buttons | flag : buttons & ~flag;

    private void Toggled(Func<TriggerHold, TriggerHold> change)
    {
        if (!_applying && Item is { } item)
        {
            ChooseHold(change(item.Trigger.Hold));
        }
    }

    /// <summary>
    /// Puts the boxes and the choices on the command's real trigger: the stroke box is locked ticked for a gesture or a click,
    /// free for a wheel trigger, and locked unticked for a button trigger (plan 0005 decision 2) or a drag trigger (plan 0015: the
    /// stroke button's movement draws); a button trigger's pressed button's box is locked unticked too (it is never a member of
    /// its own set). The row under While holding ("Then press", "Then wheel") follows the kind.
    /// </summary>
    private void ApplyHold()
    {
        var item = Item;
        var trigger = item?.Trigger ?? Trigger.None;
        var hold = trigger.Hold;
        var isWheel = trigger is Trigger.WheelTrigger;
        var isDrag = trigger is Trigger.DragTrigger;
        var pressed = trigger is Trigger.ButtonTrigger button ? button.Button.Flag() : (HeldButtons?)null;
        IsWheelKind = isWheel;
        IsDragKind = isDrag;
        ThenLabel = TriggerKindExtensions.KindOf(trigger).ThenLabel();
        HasThenChoice = isWheel || pressed is not null || trigger is Trigger.GamepadTrigger;
        HasHoldMembers = trigger.IsBound && hold.HasMembers;
        _applying = true;
        try
        {
            foreach (var (flag, box) in _buttonBoxes)
            {
                var stroke = flag == HeldButtons.Stroke;
                var locked = stroke ? !isWheel : flag == pressed;
                box.IsEnabled = item is not null && !locked;
                box.IsChecked = stroke && !isWheel ? pressed is null && !isDrag : !locked && (hold.Buttons & flag) != 0;
            }

            foreach (var (flag, box) in _keyBoxes)
            {
                box.IsEnabled = item is not null;
                box.IsChecked = (hold.Keys & flag) != 0;
            }
        }
        finally
        {
            _applying = false;
        }

        _wheel?.Show(DirectionLabels, trigger is Trigger.WheelTrigger wheel ? TriggerKindExtensions.Directions.ToList().IndexOf(wheel.Direction) : -1);
        _capture?.Show(CaptureLabels, item is null ? -1 : TriggerKindExtensions.Captures.ToList().IndexOf(hold.Capture));
        ApplyPressedButton(trigger);
    }
}
