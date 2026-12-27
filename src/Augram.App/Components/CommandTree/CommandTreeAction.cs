namespace Augram.App.Components.CommandTree;

/// <summary>
/// The intents a <see cref="CommandTree"/> (and the <see cref="CommandHeader.CommandHeader"/>) raises for the host
/// view model (F5a list editing). The event args say which section and command they apply to: an
/// action with a command set acts on the command, one with only a section set acts on the section.
/// A section is an app group on the Apps tab and a category on the Global tab; what
/// a section's header offers is on its <see cref="SectionItem"/>.
/// </summary>
public enum CommandTreeAction
{
    /// <summary>The user selected a section row (command null) or a command row.</summary>
    Select,

    /// <summary>Show or hide the section's commands.</summary>
    ToggleExpanded,

    /// <summary>
    /// A new section, labelled by the host (<see cref="CommandTree.NewSectionLabel"/>): the app group form
    /// on the Apps tab, a "New category N" ready to rename on the Global tab.
    /// </summary>
    NewSection,

    /// <summary>A "New command N" in the selected section, selected and ready to rename.</summary>
    NewCommand,

    /// <summary>A new hold remap in the selected app group (F9, plan 0002; the group's menu), selected so its form shows.</summary>
    NewHoldRemap,

    /// <summary>Show or hide the groups and commands used only on the other platform (F8; the toolbar toggle).</summary>
    ToggleOtherPlatforms,

    /// <summary>The find key (plan 0009): the tree focuses its search box itself; the host never sees it.</summary>
    Find,

    /// <summary>Set where the command takes part (F8 "Use on"; the header's two check boxes; <see cref="CommandTreeActionEventArgs.UseOn"/>).</summary>
    SetUseOn,

    /// <summary>Choose the Exclusions › Per command entries a command is not used over (plan 0004; the header's Not in › Change…): the host opens the check list.</summary>
    EditNotIn,

    /// <summary>Choose the Exclusions › Global entries a command still works over (plan 0005; the header's Also in › Change…): the host opens the check list.</summary>
    EditAlsoIn,

    /// <summary>
    /// Show the command's steps for a platform (plan 0010 decision 1; the header's "Steps for" switch,
    /// <see cref="CommandTreeActionEventArgs.Platform"/>): a view change only, never an edit.
    /// </summary>
    ShowStepsFor,

    /// <summary>
    /// Copy from the other platform (plan 0010 decision 5; the header's "Copy from Windows"): the side of the steps in view
    /// drops its own steps and takes the other side's, converted, so it is inferred again; one undo step.
    /// </summary>
    CopyStepsFromOtherPlatform,

    /// <summary>Mark this platform's own steps as checked against the current original, clearing the "original changed" flag (F8).</summary>
    MarkOwnVersionChecked,

    /// <summary>Rename the section or command to the name typed in place.</summary>
    Rename,

    /// <summary>
    /// Delete the section (an app group or a hold remap with its commands, a category whose commands move to Uncategorized, or
    /// Uncategorized with its commands) or the command; the host asks first.
    /// </summary>
    Delete,

    ToggleActive,

    /// <summary>Copy the command, or a hold remap with its commands, to the in-memory clipboard.</summary>
    Copy,

    /// <summary>Paste the copied command into the section (a hold remap keeps it under it), or a copied hold remap into the section's app group.</summary>
    Paste,

    /// <summary>Duplicate the section's app group (Joel, 2026-11-14): a second group with the same commands, hold remaps and app identification, inactive until the user turns it on.</summary>
    Duplicate,

    /// <summary>Export the section's app group to an Augram file (plan 0003; a group's or a category's menu): the export dialog with that group, or Global, preselected.</summary>
    Export,

    /// <summary>Change the command's trigger kind (the header dropdown); Gesture opens the picker.</summary>
    SetTriggerKind,

    /// <summary>Change what the trigger holds (the header's "While holding" boxes, capture choice and drag distance; <see cref="CommandTreeActionEventArgs.Hold"/>).</summary>
    SetTriggerHold,

    /// <summary>Change a wheel trigger's direction (the Up / Down choice beside the kind; <see cref="CommandTreeActionEventArgs.Wheel"/>).</summary>
    SetWheelDirection,

    /// <summary>Change a button trigger's pressed button (plan 0005; the button choice beside the kind; <see cref="CommandTreeActionEventArgs.Button"/>).</summary>
    SetTriggerButton,

    /// <summary>Set a gamepad trigger's input and what it holds (plan 0016; the pad's boxes, the Then choice and Record; <see cref="CommandTreeActionEventArgs.Gamepad"/>).</summary>
    SetGamepadTrigger,

    /// <summary>Change the kind of a hold remap command's input (the header's Input dropdown; <see cref="CommandTreeActionEventArgs.InputKind"/>).</summary>
    SetInputKind,

    /// <summary>Set a hold remap command's input: a detected button added or a chip removed, a wheel direction, a captured key (<see cref="CommandTreeActionEventArgs.Input"/>).</summary>
    SetInput,

    /// <summary>
    /// Swap (the draft note's button, Joel 2026-10-10): the command takes its draft trigger (or input), and the command that
    /// uses it here (<see cref="CommandHeader.CommandHeaderItem.ConflictName"/>) takes the command's stored one; one undo step.
    /// </summary>
    SwapTrigger,

    /// <summary>
    /// Take it (the draft note's button, Joel 2026-10-10): the command takes its draft trigger (or input), the command that uses
    /// it here is left with none and is selected so it can be given a new one; one undo step.
    /// </summary>
    TakeTrigger,

    /// <summary>Move the command into another category of its group (the header's Category dropdown); an app group's "No category" clears it.</summary>
    SetCategory,

    /// <summary>Open the Select Gesture picker for the command (the header's glyph button).</summary>
    PickGesture,

    Undo,

    Redo,
}
