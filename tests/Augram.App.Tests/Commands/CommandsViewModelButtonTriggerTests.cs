using Augram.App.Components.CommandHeader;
using Augram.App.Components.CommandTree;
using Augram.App.Components.ListEditing;
using Augram.App.Components.StepList;
using Augram.App.ViewModels.Commands;
using Augram.Core.Abstractions;
using Augram.Core.Capture;
using Augram.Core.Mapping;
using Augram.Core.Steps;
using Augram.Core.Steps.Delay;
using Augram.Core.Steps.Hotkey;
using Augram.Core.Steps.Remap;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Xunit;
using static Augram.App.Tests.Commands.CommandsTestData;

namespace Augram.App.Tests.Commands;

/// <summary>
/// The Button trigger in the editor (plan 0005 step 5, Joel 2026-10-10: Eyeris's loupe chord "hold Right, press Left" in
/// Augram): the kind beside Gesture and Wheel with the pressed button chosen beside it, the "While holding" set without the
/// stroke button and never with the pressed button, a draft that waits for a button to hold, Swap and Take it on a chord
/// another command uses, and the Remap step offered on it with a key output only. Also the Click kind beside it (Joel,
/// 2026-10-13: a bare click of the stroke button).
/// </summary>
public sealed class CommandsViewModelButtonTriggerTests
{
    private static readonly TriggerHold Right = new(HeldButtons.Right);
    private static readonly Trigger RightLeft = Trigger.ForButton(MouseButton.Left, Right);
    private static readonly Trigger RightMiddle = Trigger.ForButton(MouseButton.Middle, Right);

    [AvaloniaFact]
    public void Button_KeepsTheButtonsHeldWithoutTheStrokeButton_PressesLeft_InOneUndoStep()
    {
        var (vm, store) = GlobalWith(("Zoom in", Trigger.ForWheel(WheelDirection.Up, Right with { Keys = KeyModifiers.Shift })));
        Select(vm, "Zoom in");

        Handle(vm, CommandTreeAction.SetTriggerKind, kind: TriggerKind.Button);

        var shiftRightLeft = Trigger.ForButton(MouseButton.Left, Right with { Keys = KeyModifiers.Shift });
        Assert.Equal(shiftRightLeft, Find(store, "Zoom in").Trigger);
        var header = vm.SelectedCommand!;
        Assert.Equal((TriggerKind.Button, "Shift + Right + Left", null), (header.TriggerKind, header.TriggerText, header.DraftNote));
        Assert.Equal("Hold Shift and Right, then press Left: it fires at the press, and a Remap step's key is held until either button is released.", header.TriggerHint);
        Assert.Equal("Right clicks in every app wait until you release or move.", header.AnchorWarning);
        Assert.True(header.ShowsDragDistance);
        Assert.Equal("Shift + Right + Left · Wait 10 ms", Item(vm, "Zoom in").StepSummary);

        Handle(vm, CommandTreeAction.Undo);
        Assert.IsType<Trigger.WheelTrigger>(Find(store, "Zoom in").Trigger);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaFact]
    public void Button_WithNoButtonLeftToHold_WaitsAsADraft_UntilOneIsTicked()
    {
        var (vm, store) = GlobalWith(("Zoom in", Trigger.ForWheel(WheelDirection.Down)));
        Select(vm, "Zoom in");

        // The stroke button is never held by a button trigger: nothing is left, so the draft says what to tick.
        Handle(vm, CommandTreeAction.SetTriggerKind, kind: TriggerKind.Button);

        Assert.Equal(Trigger.ForWheel(WheelDirection.Down), Find(store, "Zoom in").Trigger);
        Assert.Equal((TriggerKind.Button, Trigger.ForButton(MouseButton.Left, new TriggerHold(HeldButtons.None))), (vm.SelectedCommand!.TriggerKind, vm.SelectedCommand.Trigger));
        Assert.Equal("Not saved yet: tick a button to hold, as Right for Right + Left.", vm.SelectedCommand.DraftNote);
        Assert.Null(vm.SelectedCommand.TriggerHint);
        Assert.Equal(TriggerKind.Wheel, Item(vm, "Zoom in").TriggerKind);
        Assert.False(store.CanUndo);

        Handle(vm, CommandTreeAction.SetTriggerHold, hold: Right);

        Assert.Equal(RightLeft, Find(store, "Zoom in").Trigger);
        Assert.Null(vm.SelectedCommand!.DraftNote);
        Assert.Equal("Right + Left", Item(vm, "Zoom in").TriggerText);
        Handle(vm, CommandTreeAction.Undo);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaFact]
    public void ThePressedButtonNeverJoinsItsOwnSet()
    {
        var (vm, store) = GlobalWith(("Magnifier", RightLeft));
        Select(vm, "Magnifier");

        // Right pressed: Right leaves the set, which then holds nothing.
        Handle(vm, CommandTreeAction.SetTriggerButton, button: MouseButton.Right);
        Assert.Equal(RightLeft, Find(store, "Magnifier").Trigger);
        Assert.Equal(Trigger.ForButton(MouseButton.Right, new TriggerHold(HeldButtons.None)), vm.SelectedCommand!.Trigger);
        Assert.Equal("Not saved yet: tick a button to hold, as Left for Left + Right.", vm.SelectedCommand.DraftNote);

        Handle(vm, CommandTreeAction.SetTriggerHold, hold: new TriggerHold(HeldButtons.Left));
        var leftRight = Trigger.ForButton(MouseButton.Right, new TriggerHold(HeldButtons.Left));
        Assert.Equal(leftRight, Find(store, "Magnifier").Trigger);
        Assert.Equal("Left + Right", Item(vm, "Magnifier").TriggerText);

        // Ticking the pressed button as held changes nothing stored.
        var before = store.Current;
        Handle(vm, CommandTreeAction.SetTriggerHold, hold: new TriggerHold(HeldButtons.Left | HeldButtons.Right));
        Assert.Same(before, store.Current);
        Assert.Null(vm.SelectedCommand!.DraftNote);
    }

    [AvaloniaFact]
    public void FromAButtonTrigger_WheelKeepsTheSet_AndNoTriggerUnbinds()
    {
        var (vm, store) = GlobalWith(("Magnifier", RightLeft));
        Select(vm, "Magnifier");

        Handle(vm, CommandTreeAction.SetTriggerKind, kind: TriggerKind.Wheel);
        Assert.Equal(Trigger.ForWheel(WheelDirection.Up, Right), Find(store, "Magnifier").Trigger);

        Handle(vm, CommandTreeAction.SetTriggerKind, kind: TriggerKind.Button);
        Assert.Equal(RightLeft, Find(store, "Magnifier").Trigger);

        Handle(vm, CommandTreeAction.SetTriggerKind, kind: TriggerKind.None);
        Assert.Same(Trigger.None, Find(store, "Magnifier").Trigger);
    }

    [AvaloniaFact]
    public void Click_KeepsTheKeysHeld_UntickingThemLeavesABareClick_AndNoTriggerStillUnbinds()
    {
        var (vm, store) = GlobalWith(("Mission Control", Trigger.ForWheel(WheelDirection.Up, TriggerHold.WithStroke(KeyModifiers.Shift))));
        Select(vm, "Mission Control");

        Handle(vm, CommandTreeAction.SetTriggerKind, kind: TriggerKind.Click);
        Assert.Equal(Trigger.ForClick(TriggerHold.WithStroke(KeyModifiers.Shift)), Find(store, "Mission Control").Trigger);
        Assert.Equal((TriggerKind.Click, "Shift + click"), (vm.SelectedCommand!.TriggerKind, vm.SelectedCommand.TriggerText));

        Handle(vm, CommandTreeAction.SetTriggerHold, hold: TriggerHold.Default);
        var bare = Trigger.ForClick(TriggerHold.Default);
        Assert.Equal(bare, Find(store, "Mission Control").Trigger);
        var header = vm.SelectedCommand!;
        Assert.Equal((TriggerKind.Click, "Click", null), (header.TriggerKind, header.TriggerText, header.DraftNote));
        Assert.Equal("Click the stroke button without drawing; with nothing bound here the click goes to the app.", header.TriggerHint);
        Assert.Equal("Wait 10 ms", Item(vm, "Mission Control").StepSummary);

        Handle(vm, CommandTreeAction.SetTriggerKind, kind: TriggerKind.None);
        Assert.Same(Trigger.None, Find(store, "Mission Control").Trigger);
        Assert.Equal(TriggerKind.None, vm.SelectedCommand!.TriggerKind);
    }

    [AvaloniaFact]
    public void AChordAnotherCommandUses_OffersSwapAndTakeIt_EachOneUndoStep()
    {
        var (vm, store) = GlobalWith(("Magnifier", RightLeft), ("Back", RightMiddle));
        Select(vm, "Back");

        Handle(vm, CommandTreeAction.SetTriggerButton, button: MouseButton.Left);

        var header = vm.SelectedCommand!;
        Assert.Equal("Not saved yet: 'Magnifier' already uses Right + Left here. Change the button pressed, a button held or a key.", header.DraftNote);
        Assert.Equal(("Magnifier", true, true), (header.ConflictName, header.CanSwapTrigger, header.CanTakeTrigger));

        Handle(vm, CommandTreeAction.SwapTrigger);

        Assert.Equal((RightLeft, RightMiddle), (Find(store, "Back").Trigger, Find(store, "Magnifier").Trigger));
        Assert.Equal($"Swapped with 'Magnifier', which now uses Right + Middle. {EditKeymap.Current.Undo} undoes both.", vm.Message);
        Handle(vm, CommandTreeAction.Undo);
        Assert.Equal((RightMiddle, RightLeft), (Find(store, "Back").Trigger, Find(store, "Magnifier").Trigger));
        Assert.False(vm.CanUndo);

        Select(vm, "Back");
        Handle(vm, CommandTreeAction.SetTriggerButton, button: MouseButton.Left);
        Handle(vm, CommandTreeAction.TakeTrigger);

        Assert.Equal(RightLeft, Find(store, "Back").Trigger);
        Assert.Same(Trigger.None, Find(store, "Magnifier").Trigger);
        Assert.Equal("Magnifier", vm.SelectedCommand!.Name);
    }

    [AvaloniaFact]
    public void TheHeaderChoosesThePressedButtonBesideTheKind_AndLocksTheStrokeAndPressedBoxes()
    {
        var (vm, store) = GlobalWith(("Magnifier", RightLeft));
        Select(vm, "Magnifier");
        var header = Bound(vm);

        Assert.True(header.IsButtonKind);
        Assert.False(header.IsWheelKind);
        Assert.Equal(TriggerKindExtensions.All.ToList().IndexOf(TriggerKind.Button), header.KindIndex);
        var pressed = Combo(header, "PART_TriggerButton");
        Assert.True(pressed.IsEffectivelyVisible);
        Assert.Equal(["Left", "Right", "Middle", "X1", "X2"], pressed.ItemsSource!.Cast<string>());
        Assert.Equal(0, header.PressedButtonIndex);
        Assert.Equal((false, false), (Box(header, "PART_HoldStroke").IsEnabled, Box(header, "PART_HoldStroke").IsChecked == true));
        Assert.Equal((false, false), (Box(header, "PART_HoldLeft").IsEnabled, Box(header, "PART_HoldLeft").IsChecked == true));
        Assert.Equal((true, true), (Box(header, "PART_HoldRight").IsEnabled, Box(header, "PART_HoldRight").IsChecked == true));

        pressed.SelectedIndex = TriggerKindExtensions.PressedButtons.ToList().IndexOf(MouseButton.Middle);

        Assert.Equal(RightMiddle, Find(store, "Magnifier").Trigger);
        Assert.Equal(2, header.PressedButtonIndex);
        Assert.Equal((true, false), (Box(header, "PART_HoldLeft").IsEnabled, Box(header, "PART_HoldLeft").IsChecked == true));
        Assert.False(Box(header, "PART_HoldMiddle").IsEnabled);

        Select(vm, "Close window");
        Assert.False(header.IsButtonKind);
        Assert.False(pressed.IsEffectivelyVisible);
        Assert.Equal(-1, header.PressedButtonIndex);
    }

    [AvaloniaFact]
    public void TheRemapStepIsOfferedOnAButtonTrigger_AndStartsAsAKeyWithNoKeySet()
    {
        var (vm, store) = GlobalWithSteps("Magnifier", RightLeft);
        Select(vm, "Close window");
        Assert.Equal("Remap is for a command under a hold remap or with a button or drag trigger.", Assert.Single(vm.SelectedCommand!.StepRefusals).Value);

        Select(vm, "Magnifier");
        Assert.Empty(vm.SelectedCommand!.StepRefusals);

        vm.Handle(new StepListActionEventArgs(StepListAction.Add, type: RemapStepType.Instance));

        Assert.Equal(new RemapStep(new RemapOutput.Key(KeyCode.None)), Assert.Single(Find(store, "Magnifier").Steps).Step);
        Assert.Null(vm.Message);
    }

    /// <summary>
    /// Joel, 0.11.3: the magnifier (a button trigger whose only step is its Remap step) takes no other step, so every type is
    /// refused with Core's reason (the picker greys them all, "New step…" is disabled), and a paste says the same and stores nothing.
    /// </summary>
    [AvaloniaFact]
    public void AButtonTriggerWhoseOnlyStepIsARemapStep_TakesNoOtherStep_APasteSaysWhy()
    {
        const string OnlyStep = "A Remap step is a command's only step.";
        var (vm, store) = GlobalWithSteps("Magnifier", RightLeft, new RemapStep(new RemapOutput.Key(KeyCode.X, KeyModifiers.Meta | KeyModifiers.Shift)));
        Select(vm, "Close window");
        vm.Handle(new StepListActionEventArgs(StepListAction.Copy, vm.Steps[0]));

        Select(vm, "Magnifier");

        var refusals = vm.SelectedCommand!.StepRefusals;
        Assert.Equal(vm.StepTypes.Count, refusals.Count);
        Assert.All(refusals.Values, reason => Assert.Equal(OnlyStep, reason));

        vm.Handle(new StepListActionEventArgs(StepListAction.Paste));
        Assert.Equal(OnlyStep, vm.Message);
        vm.Handle(new StepListActionEventArgs(StepListAction.Duplicate, vm.Steps[0]));
        Assert.Equal(OnlyStep, vm.Message);
        Assert.Single(Find(store, "Magnifier").Steps);
        Assert.False(store.CanUndo);
    }

    /// <summary>
    /// "Change to…" (Joel, 2026-10-11) is judged as a replacement: the magnifier's only step, its Remap step, may become a Hotkey
    /// step in place (adding one is refused), and a step among others on a button trigger may not become a Remap step.
    /// </summary>
    [AvaloniaFact]
    public void TheMagnifiersRemapStepMayBecomeAHotkeyStep_AStepAmongOthersMayNotBecomeARemapStep()
    {
        const string OnlyStep = "A Remap step is a command's only step.";
        var (vm, store) = GlobalWithSteps("Magnifier", RightLeft, new RemapStep(new RemapOutput.Key(KeyCode.X, KeyModifiers.Meta | KeyModifiers.Shift)));
        Select(vm, "Magnifier");
        var refusal = Assert.Single(Assert.Single(vm.SelectedCommand!.ChangeRefusals));
        Assert.Equal((RemapStepType.Instance, "This step is Remap already."), (refusal.Key, refusal.Value));

        vm.Handle(new StepListActionEventArgs(StepListAction.ChangeType, vm.Steps[0], type: HotkeyStepType.Instance));

        Assert.Equal(HotkeyStepType.Instance.CreateDefault(), Assert.Single(Find(store, "Magnifier").Steps).Step);
        Assert.Equal(0, vm.SelectedStepIndex);
        Assert.Equal(OnlyStep, Assert.Single(vm.SelectedCommand!.StepRefusals).Value);
        Assert.DoesNotContain(RemapStepType.Instance, Assert.Single(vm.SelectedCommand.ChangeRefusals).Keys);

        var (chordVm, chordStore) = GlobalWithSteps("Chord", RightMiddle, new DelayStep(10), new DelayStep(20));
        Select(chordVm, "Chord");
        Assert.Equal(OnlyStep, chordVm.SelectedCommand!.ChangeRefusals[0][RemapStepType.Instance]);
        chordVm.Handle(new StepListActionEventArgs(StepListAction.ChangeType, chordVm.Steps[0], type: RemapStepType.Instance));
        Assert.Equal(OnlyStep, chordVm.Message);
        Assert.All(Find(chordStore, "Chord").Steps, step => Assert.IsType<DelayStep>(step.Step));
        Assert.False(chordStore.CanUndo);
    }

    [AvaloniaFact]
    public void AButtonTriggerTurnsARemapButtonOutputIntoAKey_InTheSameUndoStep()
    {
        // An ordinary command that kept its Remap step (pasted out of a hold remap, say), held with Right.
        var remap = new RemapStep(new RemapOutput.Button(MouseButton.Middle, KeyModifiers.Shift));
        var (vm, store) = GlobalWithSteps("Orbit", Trigger.ForWheel(WheelDirection.Down, Right), remap);
        Select(vm, "Orbit");

        Handle(vm, CommandTreeAction.SetTriggerKind, kind: TriggerKind.Button);

        var orbit = Find(store, "Orbit");
        Assert.Equal(RightLeft, orbit.Trigger);
        Assert.Equal(new RemapStep(new RemapOutput.Key(KeyCode.None, KeyModifiers.Shift)), Assert.Single(orbit.Steps).Step);

        Handle(vm, CommandTreeAction.Undo);
        Assert.Equal(remap, Assert.Single(Find(store, "Orbit").Steps).Step);
        Assert.False(vm.CanUndo);
    }

    /// <summary>Plan 0015: Drag keeps the one button held besides the stroke button, and the card reads "Then drag" under While holding.</summary>
    [AvaloniaFact]
    public void Drag_KeepsTheOneButtonHeld_AndTheCardReadsThenDrag()
    {
        var (vm, store) = GlobalWith(("Pan", Trigger.ForWheel(WheelDirection.Up, Right with { Keys = KeyModifiers.Shift })));
        Select(vm, "Pan");
        var header = Bound(vm);

        Handle(vm, CommandTreeAction.SetTriggerKind, kind: TriggerKind.Drag);

        var shiftRightDrag = Trigger.ForDrag(Right with { Keys = KeyModifiers.Shift });
        Assert.Equal(shiftRightDrag, Find(store, "Pan").Trigger);
        Assert.Equal(TriggerKind.Drag, TriggerKindExtensions.KindOf(shiftRightDrag));
        Assert.Equal((TriggerKind.Drag, "Shift + Right + drag", null), (vm.SelectedCommand!.TriggerKind, vm.SelectedCommand.TriggerText, vm.SelectedCommand.DraftNote));
        Assert.Equal("Shift + Right + drag", Item(vm, "Pan").TriggerText);
        Assert.Equal("Right clicks in every app wait until you release or move.", vm.SelectedCommand.AnchorWarning);
        Assert.Equal(TriggerKindExtensions.All.ToList().IndexOf(TriggerKind.Drag), header.KindIndex);
        Assert.Equal((true, false, true, "Then drag"), (header.IsDragKind, header.HasThenChoice, header.ShowsDragDistanceRow, header.DragDistanceLabel));
        Assert.Equal((false, false), (Box(header, "PART_HoldStroke").IsEnabled, Box(header, "PART_HoldStroke").IsChecked == true));
        Assert.Equal((true, true), (Box(header, "PART_HoldRight").IsEnabled, Box(header, "PART_HoldRight").IsChecked == true));

        // Back to Wheel keeps the set, and the card reads "Then wheel" with the drag distance on its own row again.
        Handle(vm, CommandTreeAction.SetTriggerKind, kind: TriggerKind.Wheel);
        Assert.Equal(Trigger.ForWheel(WheelDirection.Up, Right with { Keys = KeyModifiers.Shift }), Find(store, "Pan").Trigger);
        Assert.Equal((false, true, "Then wheel", "Drag distance"), (header.IsDragKind, header.HasThenChoice, header.ThenLabel, header.DragDistanceLabel));
    }

    [AvaloniaFact]
    public void Drag_WithNoButtonToKeep_WaitsAsADraft_UntilExactlyOneIsTicked()
    {
        var (vm, store) = GlobalWith();
        Select(vm, "Close window");
        var stored = Find(store, "Close window").Trigger;

        Handle(vm, CommandTreeAction.SetTriggerKind, kind: TriggerKind.Drag);

        Assert.Equal(stored, Find(store, "Close window").Trigger);
        Assert.Equal((TriggerKind.Drag, "Not saved yet: tick the button to hold, as Right for Right + drag."), (vm.SelectedCommand!.TriggerKind, vm.SelectedCommand.DraftNote));
        Assert.False(store.CanUndo);

        Handle(vm, CommandTreeAction.SetTriggerHold, hold: new TriggerHold(HeldButtons.Right | HeldButtons.Left));
        Assert.Equal("Not saved yet: hold one button only, as Right for Right + drag.", vm.SelectedCommand!.DraftNote);

        Handle(vm, CommandTreeAction.SetTriggerHold, hold: new TriggerHold(HeldButtons.Left));
        Assert.Equal(Trigger.ForDrag(new TriggerHold(HeldButtons.Left)), Find(store, "Close window").Trigger);
        Assert.Null(vm.SelectedCommand!.DraftNote);
        Assert.Equal("Left + drag", Item(vm, "Close window").TriggerText);
    }

    /// <summary>The test mapping's Global group with <paramref name="commands"/> added to Media (a 10 ms wait each), and no undo history.</summary>
    internal static (CommandsViewModel Vm, MappingStore Store) GlobalWith(params (string Name, Trigger Trigger)[] commands)
        => Global([.. commands.Select(command => (command.Name, command.Trigger, new IStep[] { new DelayStep(10) }))]);

    /// <summary>The test mapping's Global group with one command in Media with <paramref name="steps"/>, and no undo history.</summary>
    private static (CommandsViewModel Vm, MappingStore Store) GlobalWithSteps(string name, Trigger trigger, params IStep[] steps)
        => Global([(name, trigger, steps)]);

    private static (CommandsViewModel Vm, MappingStore Store) Global(IReadOnlyList<(string Name, Trigger Trigger, IStep[] Steps)> commands)
    {
        var (vm, store, _, _) = Create(CommandsScope.Global);
        var media = Category(store, "Media").Id;
        foreach (var (name, trigger, steps) in commands)
        {
            store.AddCommand(GroupId.Global, new Command(CommandId.New(), name, trigger, IsActive: true, [.. steps.Select(step => new CommandStep(step, HostPlatform.Windows))]) { CategoryId = media });
        }

        store.ClearHistory();
        return (vm, store);
    }

    private static CommandHeader Bound(CommandsViewModel vm)
    {
        var header = new CommandHeader();
        header.Bind(CommandHeader.ItemProperty, new Binding(nameof(CommandsViewModel.SelectedCommand)) { Source = vm });
        header.ActionRequested += (_, e) => vm.Handle(e);
        new Window { Content = header, Width = 900 }.Show();
        return header;
    }

    private static void Select(CommandsViewModel vm, string name)
    {
        var item = Item(vm, name);
        vm.Handle(new CommandTreeActionEventArgs(CommandTreeAction.Select, vm.Sections.Single(section => section.Id == item.Section), item));
    }

    /// <summary>What the header raises for the selected command (the draft, when one waits).</summary>
    private static void Handle(CommandsViewModel vm, CommandTreeAction action, TriggerKind? kind = null, TriggerHold? hold = null, MouseButton? button = null)
        => vm.Handle(new CommandTreeActionEventArgs(action, command: vm.SelectedCommand, kind: kind, hold: hold, button: button));

    private static CheckBox Box(CommandHeader header, string name) => header.GetVisualDescendants().OfType<CheckBox>().Single(box => box.Name == name);

    private static ComboBox Combo(CommandHeader header, string name) => header.GetVisualDescendants().OfType<ComboBox>().Single(combo => combo.Name == name);
}
