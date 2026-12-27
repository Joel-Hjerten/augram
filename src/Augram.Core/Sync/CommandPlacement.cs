using Augram.Core.Gestures;
using Augram.Core.HoldRemaps;
using Augram.Core.Mapping;

namespace Augram.Core.Sync;

/// <summary>
/// The command part of <see cref="SyncDocumentBuilder"/>: puts every merged command into its group (Global
/// when the group is gone), clears references the merge left dangling (a gesture, a category, a hold remap), then makes
/// names unique within each parent (a hold remap, a Global category, or an app group's ordinary commands: <see cref="CommandNames"/>) and binds each
/// trigger once per group (A7; an input once per hold remap), the commands already here first.
/// Every change is a <see cref="SyncRepair"/>.
/// </summary>
internal sealed class CommandPlacement
{
    private readonly Dictionary<GroupId, AppGroup> _groups;
    private readonly Dictionary<GroupId, string> _groupNames;
    private readonly Dictionary<GroupId, List<CommandCategory>> _categories;
    private readonly Dictionary<GroupId, List<HoldRemap>> _holdRemaps;
    private readonly HashSet<GestureId> _gestures;
    private readonly SyncItemSet _before;
    private readonly List<SyncRepair> _repairs;

    public CommandPlacement(
        IReadOnlyList<AppGroup> groups,
        Dictionary<GroupId, List<CommandCategory>> categories,
        Dictionary<GroupId, List<HoldRemap>> holdRemaps,
        HashSet<GestureId> gestures,
        SyncItemSet before,
        List<SyncRepair> repairs)
    {
        _groups = groups.ToDictionary(group => group.Id);
        _groupNames = groups.ToDictionary(group => group.Id, group => group.Name);
        _categories = categories;
        _holdRemaps = holdRemaps;
        _gestures = gestures;
        _before = before;
        _repairs = repairs;
    }

    /// <summary>The commands of every group (every group has an entry, maybe empty).</summary>
    public Dictionary<GroupId, List<Command>> Place(IEnumerable<SyncItem.CommandItem> items, IReadOnlySet<SyncItemKey> incoming)
    {
        var placed = _groupNames.Keys.ToDictionary(id => id, _ => new List<(Command Command, SyncItemKey Key, bool Incoming)>());
        foreach (var item in items)
        {
            var (groupId, command, isIncoming) = Located(item, incoming.Contains(item.Key));
            placed[groupId].Add((Unreferenced(command, groupId, item.Key, isIncoming), item.Key, isIncoming));
        }

        return placed.ToDictionary(pair => pair.Key, pair => Unique(pair.Key, pair.Value));
    }

    /// <summary>
    /// The command's group, or Global (without a category, so the rules put it in Uncategorized; out of its hold remap) when its
    /// group is gone; a displaced command counts as incoming.
    /// </summary>
    private (GroupId Group, Command Command, bool Incoming) Located(SyncItem.CommandItem item, bool isIncoming)
    {
        if (_groupNames.ContainsKey(item.GroupId))
        {
            return (item.GroupId, item.Command, isIncoming);
        }

        _repairs.Add(new(item.Key, SyncRepairKind.MovedToGlobal, $"Command '{item.Command.Name}' moved to Global, in {CategoryRules.UncategorizedName}: its app group is gone."));
        return (GroupId.Global, HoldRemapRules.Detached(item.Command) with { CategoryId = null }, true);
    }

    /// <summary>
    /// Clears a gesture trigger whose gesture is gone (only when the merge removed it or the command is incoming:
    /// a reference that was already dangling here is not the merge's to touch), a category that is gone, and a hold remap that
    /// is gone (the command becomes an ordinary one without its input).
    /// </summary>
    private Command Unreferenced(Command command, GroupId groupId, SyncItemKey key, bool isIncoming)
    {
        if (command.Trigger is Trigger.GestureTrigger trigger
            && !_gestures.Contains(trigger.GestureId)
            && (isIncoming || _before.Contains(SyncItemKey.ForGesture(trigger.GestureId))))
        {
            _repairs.Add(new(key, SyncRepairKind.TriggerCleared, $"Command '{command.Name}' in '{_groupNames[groupId]}' unbound: its gesture is gone."));
            command = command with { Trigger = Trigger.None };
        }

        if (command.CategoryId is { } category && !_categories[groupId].Any(candidate => candidate.Id == category))
        {
            // On Global the rules then put it in Uncategorized (CategoryRules.Normalised).
            var now = groupId == GroupId.Global ? $"is in {CategoryRules.UncategorizedName} now" : "has no category now";
            _repairs.Add(new(key, SyncRepairKind.CategoryCleared, $"Command '{command.Name}' in '{_groupNames[groupId]}' {now}: its category is gone."));
            command = command with { CategoryId = null };
        }

        if (command.HoldRemapId is { } holdRemap && !_holdRemaps[groupId].Any(candidate => candidate.Id == holdRemap))
        {
            _repairs.Add(new(key, SyncRepairKind.HoldRemapCleared, $"Command '{command.Name}' in '{_groupNames[groupId]}' is now an ordinary command without its input: its hold remap is gone."));
            command = HoldRemapRules.Detached(command);
        }

        return command;
    }

    /// <summary>
    /// Names unique within each command's parent (<see cref="CommandNames"/>: a hold remap, a Global category, or an app group's
    /// ordinary commands) and each trigger bound once among its siblings (A7), the commands already here first.
    /// </summary>
    private List<Command> Unique(GroupId groupId, List<(Command Command, SyncItemKey Key, bool Incoming)> entries)
    {
        var result = new List<Command>(entries.Count);

        // Where each command is used (group, category, hold remap) decides A7, so the rule sees the merged ones.
        var group = _groups[groupId] with { Categories = _categories[groupId], HoldRemaps = _holdRemaps[groupId] };
        foreach (var (original, key, _) in entries.OrderBy(entry => entry.Incoming ? 1 : 0))
        {
            var command = original;
            var where = CommandNames.Where(_groupNames[groupId], HoldRemapName(groupId, command));
            var name = SyncDocumentBuilder.Claimed(new NameScope(CommandNames.SiblingNames(group, result, command.HoldRemapId, command.CategoryId)), command.Name, key, "command", where, _repairs);
            if (name != command.Name)
            {
                command = command with { Name = name };
            }

            // A7 as MappingRules has it: overlapping triggers (combinations included) on a platform both are used on.
            if (command.Trigger.IsBound && Clash(group, command, result) is { } clash)
            {
                _repairs.Add(new(key, SyncRepairKind.Unbound, $"Incoming command '{command.Name}' {where} unbound: '{clash.Holder.Name}' already uses {clash.Phrase}."));
                command = command with { Trigger = Trigger.None };
            }

            result.Add(command);
        }

        return result;
    }

    private string? HoldRemapName(GroupId groupId, Command command)
        => command.HoldRemapId is { } id ? _holdRemaps[groupId].FirstOrDefault(holdRemap => holdRemap.Id == id)?.Name : null;

    private static (Command Holder, string Phrase)? Clash(AppGroup group, Command command, List<Command> placed)
    {
        foreach (var other in placed)
        {
            if (MappingRules.Overlap(group, command, other) is { } phrase)
            {
                return (other, phrase);
            }
        }

        return null;
    }
}
