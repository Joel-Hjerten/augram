using Augram.App.Components.CommandTree;
using Augram.App.Components.ListEditing;
using Augram.Core.HoldRemaps;
using Augram.Core.Mapping;

namespace Augram.App.ViewModels.Commands;

/// <summary>
/// The command half of <see cref="CommandsViewModel"/> (F5a, F3): new and paste into the selected section
/// (its group, on the Global tab its category, on the Apps tab a hold remap of the group, plan 0002), copy, delete with
/// confirmation and the category; the trigger and an input are <see cref="TriggerEditor"/>'s.
/// </summary>
public sealed partial class CommandsViewModel
{
    /// <summary>
    /// Where New command goes: the section acted on (its header's New command button), else the selected one; none when there is
    /// neither, on either tab (Joel, 2026-10-11: a category is chosen first, so nothing selected makes nothing).
    /// </summary>
    private SectionId? TargetOf(SectionItem? section) => section?.Id ?? SelectedSectionId;

    /// <summary>
    /// Where Paste goes: as <see cref="TargetOf"/>, but the Global group itself on the Global tab when there is no section: the
    /// copy arrives without a category, which the store files in Uncategorized (Joel, 2026-10-11).
    /// </summary>
    private SectionId? PasteTargetOf(SectionItem? section)
        => TargetOf(section) ?? (Scope == CommandsScope.Global ? SectionId.ForGroup(GroupId.Global) : null);

    /// <summary>"New command N" in the section (N free among the commands of its parent: <see cref="CommandNames"/>), unbound and empty, selected and handed to the tree for renaming.</summary>
    private void NewCommand(SectionId? target)
    {
        if (RequireTarget(target) is not { } section)
        {
            return;
        }

        var group = _store.RequireGroup(section.GroupId);
        Expand(section);
        var name = FreeNames.Next("New command", CommandNames.SiblingNames(group, group.Commands, section.HoldRemapId, section.CategoryId), MappingRules.NameComparer);
        var command = new Command(CommandId.New(), name, Trigger.None, IsActive: true, Steps: [], CategoryId: section.CategoryId) { HoldRemapId = section.HoldRemapId };
        var stored = _store.AddCommand(group.Id, command);
        Select(section, stored.Id);
        ProjectSelection();
        RenameRequested?.Invoke(this, stored.Id);
    }

    private void CopyCommand(CommandItem command)
    {
        _clipboard.Command = _store.RequireCommand(command.Id).Command;
        Message = $"Copied '{command.Name}'. Paste it into a group or a category with {EditKeymap.Current.Paste}.";
    }

    /// <summary>
    /// A copy with a fresh id and a name free among the commands of the parent it lands in (<see cref="CommandNames"/>: a hold
    /// remap, a Global category, or an app group's ordinary commands); when the group already uses the trigger (A7) it is pasted unbound rather than
    /// refused. Into a hold remap (plan 0002) it lands under it, keeping an input but no other trigger; elsewhere it lands an
    /// ordinary command, without the input it had under a hold remap. A copied hold remap pastes into the target's group.
    /// </summary>
    private void PasteCommand(SectionId? target)
    {
        if (_clipboard.HoldRemap is { } copiedHoldRemap)
        {
            if (RequireTarget(target) is { } groupTarget)
            {
                PasteHoldRemap(copiedHoldRemap, groupTarget);
            }

            return;
        }

        if (_clipboard.Command is not { } source)
        {
            Message = "Nothing to paste: copy a command first.";
            return;
        }

        if (RequireTarget(target) is not { } section)
        {
            return;
        }

        var group = _store.RequireGroup(section.GroupId);
        var category = PastedCategory(section, group, source);
        var name = NameScope.Free(source.Name, CommandNames.SiblingNames(group, group.Commands, section.HoldRemapId, category));
        var copy = Placed(source with { Id = CommandId.New(), Name = name, CategoryId = category, HoldRemapId = section.HoldRemapId }, section);
        Command stored;
        try
        {
            stored = _store.AddCommand(group.Id, copy);
        }
        catch (MappingValidationException refusal) when (copy.Trigger.IsBound || copy.OwnVersion?.Trigger is not null)
        {
            // Unbound on every platform: the original's trigger and an own version's.
            stored = _store.AddCommand(group.Id, copy with { Trigger = Trigger.None, OwnVersion = copy.OwnVersion is { } own ? own with { Trigger = null } : null });
            Message = group.HoldRemapOf(copy) is { } holdRemap
                ? $"Pasted '{stored.Name}' under '{holdRemap.Name}' without its trigger: {refusal.Message}"
                : $"Pasted '{stored.Name}' into '{group.Name}' without its trigger: that trigger is already used there.";
        }

        // The section the store put it in: the target, or Uncategorized for a copy pasted into Global with no category.
        var landed = CommandSections.SectionOf(Scope, _store.RequireGroup(group.Id), stored);
        Select(landed, stored.Id);
        if (Expand(landed))
        {
            Project();
        }
        else
        {
            ProjectSelection();
        }
    }

    /// <summary>
    /// The pasted copy outside a hold remap: an ordinary command, without the input it had under one
    /// (<see cref="HoldRemapRules.Detached"/>, Core's own move rule); the message says so. Under a hold remap it is pasted as it
    /// is, and a trigger the rules refuse there (a gesture, an input already used) is dropped with their words.
    /// </summary>
    private Command Placed(Command copy, SectionId target)
    {
        if (target.HoldRemapId is not null)
        {
            return copy;
        }

        var detached = HoldRemapRules.Detached(copy);
        if (detached != copy)
        {
            Message = $"Pasted '{copy.Name}' without its input: only a command under a hold remap has one.";
        }

        return detached;
    }

    /// <summary>
    /// A Global section decides the category (none for the Global group itself: the store files it in Uncategorized); an app
    /// group keeps the copied command's category when it has one of the same name, else the copy has none there; under a hold
    /// remap it has none.
    /// </summary>
    private CategoryId? PastedCategory(SectionId target, AppGroup group, Command source)
    {
        if (group.IsGlobal)
        {
            return target.CategoryId;
        }

        if (target.HoldRemapId is not null)
        {
            return null;
        }

        return _store.FindCommand(source.Id) is { } found ? CategoryRules.Carried(source.CategoryId, found.Group, group) : null;
    }

    private async Task DeleteCommandAsync(CommandItem command)
        => await DeleteAsync("Delete command", $"Delete command '{command.Name}'?", () => Deleted(_store.RemoveCommand(command.Id).Name, EditKeymap.Current.Undo)).ConfigureAwait(true);

    /// <summary>
    /// The header's Category dropdown; the section it lands in is expanded so the selected row stays in sight. A name taken there
    /// gets the first free " (2)" (<see cref="NameScope"/>), as a paste does, and the message says so (Joel, 2026-12-27).
    /// </summary>
    private void SetCategory(CommandItem command, CategoryId? category)
    {
        var (group, stored) = _store.RequireCommand(command.Id);
        var name = NameScope.Free(stored.Name, CommandNames.SiblingNames(group, group.Commands.Where(other => other.Id != stored.Id), stored.HoldRemapId, category));
        var updated = _store.UpdateCommand(group.Id, stored with { CategoryId = category, Name = name });
        if (updated.Name != stored.Name)
        {
            Message = $"Moved '{stored.Name}' as '{updated.Name}': the name is taken there.";
        }

        if (Expand(CommandSections.SectionOf(Scope, _store.RequireGroup(group.Id), updated)))
        {
            Project();
        }
    }

    /// <summary>Without a section selected, New command (and Paste on the Apps tab, which has none to fall back to) says so and does nothing.</summary>
    private SectionId? RequireTarget(SectionId? target)
    {
        if (target is null)
        {
            Message = Scope == CommandsScope.Global
                ? $"Select a category first, or make one with {NewSectionLabel}."
                : $"Select an app group first, or make one with {NewSectionLabel}";
        }

        return target;
    }

    private void UpdateCommand(CommandId id, Func<Command, Command> change)
    {
        var (group, command) = _store.RequireCommand(id);
        _store.UpdateCommand(group.Id, change(command));
    }
}
