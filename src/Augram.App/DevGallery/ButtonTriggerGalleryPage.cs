#if DEBUG
using Augram.App.Components.CommandHeader;
using Augram.App.Components.CommandTree;
using Augram.App.Components.FormDialog;
using Augram.App.Components.StepList;
using Augram.App.Components.Steps;
using Augram.App.Components.Steps.Remap;
using Augram.App.Declarations;
using Augram.App.Dialogs;
using Augram.App.ViewModels.Commands;
using Augram.Core.Abstractions;
using Augram.Core.Capture;
using Augram.Core.Gamepad;
using Augram.Core.Gestures;
using Augram.Core.Mapping;
using Augram.Core.Steps.Remap;
using Avalonia.Data;

namespace Augram.App.DevGallery;

/// <summary>
/// The Button trigger (plan 0005, Joel 2026-10-10: "Right + Left", Eyeris's loupe chord in Augram) over
/// <see cref="CommandGalleryFakes.MappingWithMagnifier"/>, each part live over its own throwaway store: the Global workbench with
/// Magnifier selected (the pressed button beside the kind, the While holding boxes with the stroke button's and Left's locked, the
/// Drag distance row, the Also in row naming Blender, its Remap step's form offering a key only, the step picker offering
/// Remap); headers in the states of the trigger: Magnifier as stored (with its Also in row), pressed with Right instead (the
/// draft waits for a button to hold), and Back given Left, which Magnifier uses (Take it and Swap in the note); Zoom in's wheel
/// trigger and Back changed to Drag (plan 0015), each with its Then row under While holding, a gesture changed to Drag (the draft
/// waits for the button), the Remap form on a drag trigger with Left with Space held; and the Also in
/// dialog (plan 0005 decision 7) with entries, the unused ones with their ✕, and with none.
/// </summary>
public static class ButtonTriggerGalleryPage
{
    /// <summary>The Global sub-tab with Magnifier selected and its Remap step open.</summary>
    public static ScreenDeclaration WorkbenchPage()
    {
        var (vm, store) = ViewModel();
        vm.ShowCommand(Find(store, "Magnifier").Id);
        vm.Handle(new StepListActionEventArgs(StepListAction.ToggleOpen, vm.Steps[0]));
        return Screens.CommandsScreen.Declare(vm);
    }

    public static ScreenDeclaration Page() => new FormScreen("Button trigger",
    [
        new Section("Global › Media › Magnifier: Right + Left, with Left's and the stroke button's boxes locked",
        [
            new CustomField("Magnifier", () => Header("Magnifier")),
        ]),
        new Section("Magnifier pressed with Right instead: the draft waits for a button to hold",
        [
            new CustomField("Right pressed", () => Header("Magnifier", item => new(CommandTreeAction.SetTriggerButton, command: item, button: MouseButton.Right))),
        ]),
        new Section("Back given Left, which Magnifier uses: Take it and Swap in the note",
        [
            new CustomField("Back", () => Header("Back", item => new(CommandTreeAction.SetTriggerButton, command: item, button: MouseButton.Left))),
        ]),
        new Section("Zoom in, Right + wheel up: Then wheel under While holding, then the Drag distance row (Joel, 2026-11-13)",
        [
            new CustomField("Zoom in", () => Header("Zoom in")),
        ]),
        new Section("Back changed to Drag (plan 0015): Right + drag, the Then drag row with its distance",
        [
            new CustomField("Back", () => Header("Back", item => new(CommandTreeAction.SetTriggerKind, command: item, kind: TriggerKind.Drag))),
        ]),
        new Section("Close window (a gesture) changed to Drag: no button to keep, the draft waits for the one to hold",
        [
            new CustomField("Close window", () => Header("Close window", item => new(CommandTreeAction.SetTriggerKind, command: item, kind: TriggerKind.Drag))),
        ]),
        new Section("Back changed to Gamepad (plan 0016): the pad's buttons under While holding, then a swipe or a button, with Record",
        [
            new CustomField("Swipe", () => Header("Back", item => new(CommandTreeAction.SetTriggerKind, command: item, kind: TriggerKind.Gamepad))),
            new CustomField("Create + D-pad left", () => Header("Back", item => new(CommandTreeAction.SetGamepadTrigger, command: item, gamepad: Trigger.ForGamepad(new GamepadInput.Press(GamepadButtons.DpadLeft), GamepadButtons.Create)))),
        ]),
        new Section("The Remap form on a drag trigger: Button only, Left with Space held",
        [
            new CustomField("Remap", () => new RemapStepForm().Build(
                new RemapStep(new RemapOutput.Button(MouseButton.Left) { HeldKey = KeyCode.Space }),
                _ => { },
                StepFormContext.For(Trigger.ForDrag(new TriggerHold(HeldButtons.Right))))),
        ]),
        new Section("The Also in dialog for Magnifier: the plain Exclusions › Global entries by name, Blender ticked, A Plague Tale inactive and DaVinci Resolve unused with their ✕ (VMware disables Augram while focused: not offered)",
        [
            new CustomField("Also in", () => AlsoInDialog(MappingRules.ValidDocument(CommandGalleryFakes.MappingWithMagnifier()))),
        ]),
        new Section("The Also in dialog with no plain entry on Exclusions › Global",
        [
            new CustomField("Empty", () =>
            {
                var mapping = MappingRules.ValidDocument(CommandGalleryFakes.MappingWithMagnifier());
                return AlsoInDialog(mapping with { Ignored = [.. mapping.Ignored.Where(app => !AlsoInEditViewModel.Offered(app))] });
            }),
        ]),
    ]);

    private static FormDialog AlsoInDialog(MappingDocument mapping)
    {
        var edit = AlsoInEditViewModel.For(mapping.Global.Commands.Single(command => command.Name == "Magnifier"), mapping);
        var dialog = FormDialogPresenter.Build(FormDialogs.Request(edit));
        dialog.Width = 560;
        return dialog;
    }

    /// <summary>A command header bound to a view model over a throwaway store, <paramref name="name"/> selected and the edit <paramref name="draft"/> asks for applied.</summary>
    private static CommandHeader Header(string name, Func<CommandItem, CommandTreeActionEventArgs>? draft = null)
    {
        var (vm, store) = ViewModel();
        vm.ShowCommand(Find(store, name).Id);
        if (draft is not null)
        {
            vm.Handle(draft(vm.SelectedCommand!));
        }

        var header = new CommandHeader { Width = 760 };
        header.Bind(CommandHeader.ItemProperty, new Binding(nameof(CommandsViewModel.SelectedCommand)) { Source = vm });
        header.ActionRequested += (_, e) => vm.Handle(e);
        return header;
    }

    private static (CommandsViewModel Vm, MappingStore Store) ViewModel()
    {
        var library = new GestureLibrary(StarterGestures.All());
        var store = new MappingStore(CommandGalleryFakes.MappingWithMagnifier());
        var vm = new CommandsViewModel(CommandsScope.Global, store, library, new CommandGalleryFakes.GesturePicker(library), new CommandGalleryFakes.FormDialogs(), new CommandGalleryFakes.Confirm(), new CommandClipboard(), HostPlatform.Windows);
        return (vm, store);
    }

    private static Command Find(MappingStore store, string name) => store.Current.Global.Commands.Single(command => command.Name == name);
}
#endif
