using Augram.Core.Abstractions;
using Augram.Core.Capture;
using Augram.Core.Gamepad;
using Augram.Core.Gestures;
using Augram.Core.HoldRemaps;

namespace Augram.Core.Mapping;

/// <summary>
/// The business rules of the mapping (ADR-0002 §5a: one home, called by the store; view models only display the outcome).
/// Names compare trimmed and case-insensitively, like gesture names. Group, command and category order is not a user choice
/// (F5a): <see cref="ValidDocument"/> sorts groups Global first and then by name, and commands and categories by name, so
/// every snapshot the store hands out is already in display order. A group's categories follow <see cref="CategoryRules"/>,
/// its hold remaps and the commands under them <see cref="HoldRemapRules"/> (F9).
/// </summary>
public static class MappingRules
{
    public static StringComparer NameComparer => GestureRules.NameComparer;

    /// <summary>
    /// Refuses renaming the Global group (Joel, 2026-10-11, plan 0007 Q10): "Global" is a tab's title, never renamed; the
    /// categories under it are what the user names and renames. The store asks it on every group update.
    /// </summary>
    /// <exception cref="MappingValidationException"><paramref name="next"/> gives the stored Global group another name.</exception>
    public static void EnsureNotRenamingGlobal(AppGroup stored, AppGroup next)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(next);
        if (stored.IsGlobal && !string.Equals(Trimmed(stored.Name), Trimmed(next.Name), StringComparison.Ordinal))
        {
            throw new MappingValidationException("The Global group cannot be renamed.");
        }
    }

    /// <summary>Normalises and validates a whole document (a load, an import, every store commit) and returns it sorted.</summary>
    public static MappingDocument ValidDocument(MappingDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var groups = new List<AppGroup>();
        foreach (var group in document.Groups)
        {
            var normalised = Normalised(group);
            EnsureValid(normalised, groups);
            groups.Add(normalised);
        }

        if (!groups.Any(group => group.IsGlobal))
        {
            throw new MappingValidationException("The Global group is missing.");
        }

        EnsureCommandIdsUnique(groups);

        var ignored = new List<IgnoredApp>();
        foreach (var app in document.Ignored)
        {
            var normalised = Normalised(app);
            EnsureValid(normalised, ignored);
            ignored.Add(normalised);
        }

        var perCommand = ignored.Where(app => app.IsPerCommand).Select(app => app.Id).ToHashSet();
        var plainGlobal = ignored.Where(app => app.IsGlobal && !app.DisableEntirely).Select(app => app.Id).ToHashSet();
        groups = [.. groups.Select(group => WithKnownAlsoIn(WithKnownNotIn(group, perCommand), plainGlobal))];

        var sortedGroups = groups
            .OrderBy(group => group.IsGlobal ? 0 : 1)
            .ThenBy(group => group.Name, NameComparer)
            .ToArray();
        return new MappingDocument(sortedGroups, ignored.ToArray());
    }

    /// <summary>
    /// Trims the name, normalises and sorts the commands, categories and hold remaps (a command in a category the group lacks
    /// has none, which on Global puts it in Uncategorized, <see cref="CategoryRules.Normalised"/>; one under a hold remap it
    /// lacks becomes ordinary); Global never has a matcher, suppresses or stays off a platform.
    /// </summary>
    public static AppGroup Normalised(AppGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        var commands = group.Commands.Select(Normalised).OrderBy(command => command.Name, NameComparer).ToArray();
        return HoldRemapRules.Normalised(CategoryRules.Normalised(group.IsGlobal
            ? group with { Name = Trimmed(group.Name), Matcher = null, SuppressGlobals = false, UseOn = PlatformSet.All, Commands = commands }
            : group with { Name = Trimmed(group.Name), Commands = commands }));
    }

    /// <summary>Trims the name and normalises the trigger and an own version's trigger (<see cref="Trigger.Normalised"/>: a gesture or click holds the stroke button, a click holding nothing else is no trigger).</summary>
    public static Command Normalised(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var own = command.OwnVersion is { Trigger: { } trigger } version ? version with { Trigger = trigger.Normalised() } : command.OwnVersion;
        return command with { Name = Trimmed(command.Name), Trigger = command.Trigger.Normalised(), OwnVersion = own };
    }

    /// <summary>
    /// The group with its commands' "Not in" lists naming only Per command entries in <paramref name="perCommand"/>, once each,
    /// sorted by id, and empty under a hold remap (its hold remap plays it, never the resolver; plan 0004).
    /// </summary>
    private static AppGroup WithKnownNotIn(AppGroup group, HashSet<GroupId> perCommand)
    {
        if (group.Commands.All(command => command.NotIn.Count == 0))
        {
            return group;
        }

        return group with
        {
            Commands = [.. group.Commands.Select(command => command.NotIn.Count == 0 ? command : command with
            {
                NotIn = command.HoldRemapId is not null ? [] : [.. command.NotIn.Where(perCommand.Contains).Distinct().OrderBy(id => id.Value)],
            })],
        };
    }

    /// <summary>
    /// The group with its commands' "Also in" lists (plan 0005 decision 7) naming only Exclusions › Global entries without the
    /// disable-while-focused mode in <paramref name="plainGlobal"/>, once each, sorted by id; empty under a hold remap and on a
    /// command whose trigger holds the stroke button on both platforms (nothing that uses it is allowed back into an excluded app).
    /// </summary>
    private static AppGroup WithKnownAlsoIn(AppGroup group, HashSet<GroupId> plainGlobal)
    {
        if (group.Commands.All(command => command.AlsoIn.Count == 0))
        {
            return group;
        }

        return group with
        {
            Commands = [.. group.Commands.Select(command => command.AlsoIn.Count == 0 ? command : command with
            {
                AlsoIn = !CanWorkOverExcluded(command)
                    ? []
                    : [.. command.AlsoIn.Where(plainGlobal.Contains).Distinct().OrderBy(id => id.Value)],
            })],
        };
    }

    /// <summary>
    /// True when the command may keep an "Also in" (plan 0005 decision 7): not under a hold remap, and its trigger holds a button
    /// other than the stroke button, without it, on Windows or on macOS. The Also in dialog's row and an excluded app's Allowed
    /// for list offer exactly these commands.
    /// </summary>
    public static bool CanWorkOverExcluded(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.HoldRemapId is null
            && (command.TriggerFor(HostPlatform.Windows) is { IsBound: true, Hold.HandsBackDrags: true }
                || command.TriggerFor(HostPlatform.MacOS) is { IsBound: true, Hold.HandsBackDrags: true });
    }

    /// <summary>
    /// Trims the name; only a Global entry disables Augram while focused (a Per command entry stops only the commands that name
    /// it, a While holding entry only the presses made while an input is held, plan 0012). Only a While holding entry keeps a
    /// list of inputs, each side with valid inputs only, each once (<see cref="NormalisedHolding"/>).
    /// </summary>
    public static IgnoredApp Normalised(IgnoredApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app with
        {
            Name = Trimmed(app.Name),
            DisableEntirely = app.DisableEntirely && app.IsGlobal,
            Holding = app.IsWhileHolding ? NormalisedHolding(app.Holding) : PlatformList<WhileHoldingInput>.Empty,
        };
    }

    /// <summary>
    /// A While holding entry's inputs as the rules keep them (plan 0012), normalised, never refused: on each side a recorded
    /// modifier key is its modifier (<see cref="KeyOrButton.FromKey"/>), an invalid input (no key, two modifiers) is dropped,
    /// and an input already on that side is dropped. The same instance when nothing changes.
    /// </summary>
    public static PlatformList<WhileHoldingInput> NormalisedHolding(PlatformList<WhileHoldingInput> holding)
    {
        ArgumentNullException.ThrowIfNull(holding);
        var original = Distinct(holding.Original);
        var own = holding.Own;
        if (own is not null && Distinct(own.Items) is var items && !ReferenceEquals(items, own.Items))
        {
            own = own with { Items = items };
        }

        return ReferenceEquals(original, holding.Original) && ReferenceEquals(own, holding.Own) ? holding : new PlatformList<WhileHoldingInput>(original, own);

        static IReadOnlyList<WhileHoldingInput> Distinct(IReadOnlyList<WhileHoldingInput> rows)
        {
            var kept = new List<WhileHoldingInput>(rows.Count);
            foreach (var row in rows)
            {
                var input = row.Input is KeyOrButton.Key key && KeyOrButton.FromKey(key.KeyCode) is KeyOrButton.Modifier folded ? folded : row.Input;
                if (input.IsValid && !kept.Any(other => other.Input == input))
                {
                    kept.Add(input == row.Input ? row : row with { Input = input });
                }
            }

            return kept.Count == rows.Count && kept.Zip(rows).All(pair => ReferenceEquals(pair.First, pair.Second)) ? rows : kept;
        }
    }

    /// <summary>Checks a normalised group, its categories and each of its commands against the groups it will sit beside.</summary>
    public static void EnsureValid(AppGroup group, IEnumerable<AppGroup> others)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(others);

        if (group.Name.Length == 0)
        {
            throw new MappingValidationException("An app group needs a name.");
        }

        Unique.Ensure(
            others,
            other => other.Id == group.Id,
            other => other.Name,
            group.Name,
            group.IsGlobal ? "Only one Global group is allowed." : $"An app group with id {group.Id} already exists.",
            taken => $"An app group named '{taken}' already exists.");

        if (group.UseOn == PlatformSet.None)
        {
            throw new MappingValidationException($"Use '{group.Name}' on at least one platform.");
        }

        if (group.Matcher is not null)
        {
            EnsureValid(group.Matcher);
        }

        CategoryRules.EnsureValid(group);
        HoldRemapRules.EnsureValid(group);
        var commands = new List<Command>();
        foreach (var command in group.Commands)
        {
            EnsureValid(command, group, commands);
            commands.Add(command);
        }
    }

    /// <summary>
    /// Checks a normalised command against the other commands of its group: ids unique; a name unique in its parent
    /// (<see cref="CommandNames.ShareNames"/>: its hold remap, its category on Global, or an app group's ordinary commands); A7
    /// among its siblings (<see cref="CommandNames.AreSiblings"/>, whatever their category: one command per trigger, an input once per hold remap, where two triggers are the same when they overlap on
    /// a platform both commands are used on, <see cref="SharesTriggerOn"/>, learnings 0003 §3.5); that every trigger it has can
    /// be held (a wheel trigger needs a button to hold); and <see cref="HoldRemapRules.EnsureValid(Command, AppGroup)"/>.
    /// </summary>
    public static void EnsureValid(Command command, AppGroup group, IEnumerable<Command> others)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(others);

        if (command.Name.Length == 0)
        {
            throw new MappingValidationException("A command needs a name.");
        }

        if (command.UseOn == PlatformSet.None)
        {
            throw new MappingValidationException($"Use '{command.Name}' on at least one platform.");
        }

        EnsureHoldable(command, command.Trigger);
        if (command.OwnVersion?.Trigger is { } own)
        {
            EnsureHoldable(command, own);
        }

        HoldRemapRules.EnsureValid(command, group);

        Unique.Ensure(
            others,
            other => other.Id == command.Id,
            other => other.Name,
            command.Name,
            $"A command with id {command.Id} already exists.",
            taken => $"A command named '{taken}' already exists {CommandNames.WhereNamed(group, command)}.",
            other => CommandNames.ShareNames(group, command, other));
        foreach (var other in others)
        {
            if (CommandNames.AreSiblings(command, other))
            {
                if (OverlapOf(group, command, other) is { } clash)
                {
                    throw new MappingValidationException($"'{other.Name}' {CommandNames.Where(group, command)} already uses {clash}.");
                }
            }
        }
    }

    /// <summary>
    /// A7 between two commands of <paramref name="group"/>: the phrase of the trigger they share on some platform ("Shift + this
    /// gesture", with " on macOS" when they share it on one platform only), or null when they share none
    /// (<see cref="SharesTriggerOn"/>). The group gives where each is used, so <paramref name="command"/> may be a candidate not
    /// yet among its commands.
    /// </summary>
    public static string? Overlap(AppGroup group, Command command, Command other)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(other);
        return CommandNames.AreSiblings(command, other) ? OverlapOf(group, command, other) : null;
    }

    /// <summary>
    /// A7 on one platform, the one place it is decided: two commands of <paramref name="group"/> share a trigger on
    /// <paramref name="platform"/> when they are siblings (commands under different hold remaps, or one under a hold remap and
    /// one not, share none: an input is unique per hold remap, F9, plan 0002), both are used there
    /// (<see cref="AppGroup.IsCommandUsedOn"/>: the same gesture may be bound twice in a group when the two are used on
    /// different platforms, Joel 2026-10-14) and their triggers there overlap (<see cref="Trigger.Overlaps"/>).
    /// </summary>
    public static bool SharesTriggerOn(AppGroup group, Command command, Command other, HostPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(other);
        return CommandNames.AreSiblings(command, other) && SharedOn(group, command, other, platform);
    }

    private static bool SharedOn(AppGroup group, Command command, Command other, HostPlatform platform)
        => group.IsCommandUsedOn(command, platform)
            && group.IsCommandUsedOn(other, platform)
            && command.TriggerFor(platform).Overlaps(other.TriggerFor(platform));

    private static string? OverlapOf(AppGroup group, Command command, Command other)
    {
        var onWindows = SharedOn(group, command, other, HostPlatform.Windows);
        var onMac = SharedOn(group, command, other, HostPlatform.MacOS);
        return (onWindows, onMac) switch
        {
            (true, true) => command.TriggerFor(HostPlatform.Windows).Describe(),
            (true, false) => $"{command.TriggerFor(HostPlatform.Windows).Describe(HostPlatform.Windows)} on Windows",
            (false, true) => $"{command.TriggerFor(HostPlatform.MacOS).Describe(HostPlatform.MacOS)} on macOS",
            _ => null,
        };
    }

    private static void EnsureHoldable(Command command, Trigger trigger)
    {
        if (trigger is Trigger.ButtonTrigger button)
        {
            // Plan 0005 decision 2: held back by another button, never by the stroke button (whose presses draw or click).
            if (trigger.Hold.HoldsStroke)
            {
                throw new MappingValidationException($"'{command.Name}' holds the stroke button: a button trigger holds another button, as Right in Right + {button.Button}.");
            }

            if (trigger.Hold.Physical == HeldButtons.None)
            {
                throw new MappingValidationException($"'{command.Name}' holds no button: a button trigger needs a button to hold, as Right in Right + {button.Button}.");
            }
        }

        if (trigger is Trigger.DragTrigger)
        {
            // Plan 0015 decision 1: exactly one button is dragged, any but the stroke button (whose movement draws), keys allowed.
            if (trigger.Hold.HoldsStroke)
            {
                throw new MappingValidationException($"'{command.Name}' holds the stroke button: a drag trigger drags another button, as Right in Right + drag.");
            }

            if (trigger.Hold.Physical.Buttons().Count() != 1)
            {
                throw new MappingValidationException($"'{command.Name}' must hold exactly one button: a drag trigger drags one button, as Right in Right + drag.");
            }
        }

        // Plan 0016: only a hand-edited file can name no button, several, or three fingers; the editor offers GamepadInput.All.
        if (trigger is Trigger.GamepadTrigger { Input: var input } && !GamepadInput.All.Contains(input))
        {
            throw new MappingValidationException($"'{command.Name}' needs one gamepad button, or a swipe with one or two fingers.");
        }

        if (trigger.IsBound && !trigger.Hold.HasAnchor)
        {
            throw new MappingValidationException($"'{command.Name}' holds no button: a wheel trigger needs the stroke button or another button to hold.");
        }

        if (trigger.Hold.DragDistancePx is { } distance && distance is < 1 or > TriggerHold.MaxDragDistancePx)
        {
            throw new MappingValidationException($"The drag distance of '{command.Name}' must be between 1 and {TriggerHold.MaxDragDistancePx} px.");
        }
    }

    public static void EnsureValid(IgnoredApp app, IEnumerable<IgnoredApp> others)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(others);

        if (app.Name.Length == 0)
        {
            throw new MappingValidationException("An excluded app needs a name.");
        }

        // Names unique like group names (Joel, 2026-10-09), within the entry's own list: Global, Per command and While holding
        // may each hold a "Blender" (Joel, 2026-10-12: the picked one was stuck as "Blender (2)"). Ids are unique across all three.
        Unique.Ensure(
            others,
            other => other.Id == app.Id,
            other => other.Name,
            app.Name,
            $"An excluded app with id {app.Id} already exists.",
            taken => $"An excluded app named '{taken}' already exists on {ListName(app)}.",
            isSibling: other => other.Scope == app.Scope);

        EnsureValid(app.Matcher);
    }

    /// <summary>"Global", "Per command" or "While holding": the Exclusions list the entry is on, for the name rule's refusal and the sync's repair line.</summary>
    public static string ListName(IgnoredApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.Scope switch
        {
            IgnoreScope.PerCommand => "Per command",
            IgnoreScope.WhileHolding => "While holding",
            _ => "Global",
        };
    }

    /// <summary>A regex field that is switched on must hold a pattern the regex engine accepts.</summary>
    public static void EnsureValid(AppMatcher matcher)
    {
        ArgumentNullException.ThrowIfNull(matcher);
        foreach (var name in matcher.WindowsProcessNames)
        {
            EnsurePattern("executable name", name, matcher.WindowsProcessNamesAreRegex);
        }

        foreach (var name in matcher.MacProcessNames)
        {
            EnsurePattern("macOS executable name", name, matcher.MacProcessNamesAreRegex);
        }

        EnsurePattern("path", matcher.ProcessPath, matcher.ProcessPathIsRegex);
        EnsurePattern("macOS path", matcher.MacProcessPath, matcher.MacProcessPathIsRegex);
        EnsurePattern("title", matcher.Title, matcher.TitleIsRegex);
        EnsurePattern("macOS title", matcher.MacTitle, matcher.MacTitleIsRegex);
        foreach (var (name, pattern, isRegex, _) in matcher.WindowFields)
        {
            EnsurePattern(name, pattern, isRegex);
        }
    }

    /// <summary>The regex engine's complaint about <paramref name="pattern"/>, or null when it is valid (the importer checks each field it reads).</summary>
    public static string? PatternProblem(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        return MatcherRegexCache.Problem(pattern);
    }

    private static void EnsurePattern(string field, string? pattern, bool isRegex)
    {
        if (!isRegex || string.IsNullOrWhiteSpace(pattern))
        {
            return;
        }

        var problem = MatcherRegexCache.Problem(pattern);
        if (problem is not null)
        {
            throw new MappingValidationException($"The {field} pattern '{pattern}' is not a valid regular expression: {problem}");
        }
    }

    private static void EnsureCommandIdsUnique(List<AppGroup> groups)
    {
        var seen = new HashSet<CommandId>();
        foreach (var group in groups)
        {
            foreach (var command in group.Commands)
            {
                if (!seen.Add(command.Id))
                {
                    throw new MappingValidationException($"A command with id {command.Id} exists in more than one group.");
                }
            }
        }
    }

    private static string Trimmed(string? name) => name?.Trim() ?? string.Empty;
}
