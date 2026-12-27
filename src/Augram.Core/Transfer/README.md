# Core/Transfer

Export and import of Augram JSON (requirements F8: "Export is the same format as the on-disk file … Import merges rather than replaces, with a per-item conflict choice"; [plan 0003](../../../docs/plans/0003-export-import.md), whose "Decided for Joel" list is the source of the rules below). A file is the config file with some members left out; an import is the sync's merge without a base. Pure, except `ImportResult.ApplyTo` and `ImportApplier`, which call the stores.

Why a folder of its own: it sits on `Config` (the format: reader, writer, migrations) and `Sync` (the item merge, its conflicts and repairs). Config may not reference Sync, and Sync is about machines.

## Types

| Type | Role |
|---|---|
| `TransferFile` | an Augram JSON file: `Gestures`, `Mapping` (null = none in the file), `Settings` (null = none; never with the sync or appearance section, `TransferFile.Portable`), `SchemaVersion` as written, `Notices` from reading; `Extension` = `.augram.json` |
| `TransferSerializer` | `Write(file)`: `schemaVersion`, then `settings` (only when there are some, **never its `sync` or `appearance` member**), `gestures` (always, maybe empty), `mapping` (only when there is one), each through the config file's own writers. `Read` / `TryRead(json, steps)`: `ConfigSerializer.Read(root, …, "The file")` (the config file's version check, migrations and deserialisation), then `GestureRules`, `MappingRules`, `SettingsRules`; the sync and appearance sections of a file that has them are dropped |
| `ExportScope` | `Everything`, `GesturesOnly`, `Of(groups, ignored apps)` (a `Selection`) |
| `Exporter` | `Export(scope, ConfigDocument)` → `TransferFile`; `SuggestedFileName(scope, mapping, date)` ("Augram Blender 2026-10-10.augram.json") |
| `TransferContents` | what a file holds, for both dialogs; `PrivateTextSteps` counts the steps whose type says `MayHoldPrivateText` (Type text, Run, imported placeholders), own versions included; a Global that is only a shell (`AppGroup.IsShell`) does not count |
| `ImportMatcher` (internal, + `.Mapping.cs`) | lines a file up with this configuration (below) |
| `ImportPlan`, `ImportEntry`, `ImportStatus`, `ImportMatch`, `ImportMatchKind` | `ImportPlan.Create(file, current, options)`: one entry per file item, New / Same / Different, with how it matched when not by id; the differing ones as `SyncConflict`s (`MachineName` = `ImportOptions.SourceName`); `HasSettings`, `SettingsDiffer`, `IsEmpty`, `Preview`; `Resolve(choices)` (below) |
| `ImportOptions`, `ImportChoices` | the source's name and whether to match gestures by shape (the App passes the recognition options); per-key `SyncChoice`s, a default for the rest, and whether to take the file's options |
| `ImportResult` | gestures, mapping, options, `SyncCounts`, `SyncRepair`s, notes; `ApplyTo(settings, gestures, mapping)` |
| `ImportApplier`, `ImportApplied` | `Apply(session, plan, choices, options)`: the reviewed plan's result, or, when the stores moved, a new plan from them with the same choices, at most `Attempts` (3) plans; returns the plan applied (or last tried), the result (null when nothing was applied) and how often it planned again. The App's review calls it once |

## Export

- **Everything:** the options without `sync` and `appearance` (this machine's look, plan 0006: a per-machine preference, never exported or imported), every gesture, the whole mapping. **Gestures only:** the library. **A selection:** its groups whole (header, categories, hold remaps, commands with their own versions; Global is selectable), its ignored apps (an Exclusions › While holding entry with its inputs on both sides, plan 0012), the gestures its commands' triggers name (original and own version), in library order, the Ignored › Per command entries its commands' "Not in" names and the Exclusions › Global entries their "Also in" names (below).
- **Every file has a Global group**, because the format requires one: when Global was not selected it is written as an empty shell (its header only, `AppGroup.HeaderOnly`). So an export always reads as a valid config file too.
- Ids, names, active flags and everything else are written exactly as on disk (a command's own drag distance, its "Not in" and an ignored app's `scope` too, schemas 5 and 6, plan 0004; a button trigger and a command's "Also in", schema 7, plan 0005; a While holding entry's `holding` and `ownHolding`, schema 9, plan 0012). Nothing is stripped from steps: the dialog warns with `TransferContents.PrivateTextSteps`.
- **A selection takes the Per command entries its commands name** (plan 0004 revised), whether or not they were selected: a selection is validated like any mapping, so without them the file would drop those ticks. Exporting Global alone therefore keeps Zoom In's "Not in" Spine, and importing it with Take theirs ticks the Spine here (until the revision "Not in" named app groups, and exporting Global without them dropped the ticks: plan 0004 step 2's known edge, now gone). They count among the file's ignored apps (`TransferContents`); the suggested file name names only what was selected. Entries no exported command names come only when selected.
- **A selection takes the Exclusions › Global entries its commands' "Also in" names** (plan 0005) the same way: exporting Global alone keeps the Magnifier's "Also in" Blender. Such an entry is an exclusion of its own, not only a reference: imported where no entry of its name exists, it is a New entry like any ignored app and puts Blender on Exclusions › Global there (gestures off over Blender; the Magnifier still works there).

## Import

**Reading:** a newer schema is refused ("The file was written by a newer Augram (schema version 8); this build reads up to version 7."), an older one migrated, a file breaking a rule refused whole ("The file breaks a rule: …"), a step of a type this build lacks kept as is with a notice (`../Steps/Unknown/`). Any Augram JSON reads: an export, `augram.json`, a file from `backup/`, a sync machine file (its machine header is passed over).

**Matching (`ImportMatcher`).** Ids are kept: a file item whose id is here is that item. A file item whose id is unknown here takes the id of the local item it matches, and the file's references to it follow (a command's gesture, original and own trigger; its category; its hold remap; a command's "Not in" in any group, plan 0004: each file Ignored › Per command entry's id becomes the id of the local ignored app it matched by name, a new entry keeps its id, and the list is sorted as the rules keep it so an unchanged one reads Same. Names are unique across both Ignored lists, so a file's Per command Spine can match a Spine here on Ignored › Global: that ignored item is Different, and with Keep mine the imported tick names a Global entry, which the rules drop; a command's "Also in", plan 0005, follows the same matches: the file's Blender on Exclusions › Global becomes the Blender here, and when the Blender here disables Augram while focused or is a Per command entry, that item is Different and with Keep mine the rules drop the imported "Also in"; a While holding entry matches by name only another While holding entry, and a Global or Per command one only an entry on those two lists, plan 0012):

| Kind | By, in order | Within |
|---|---|---|
| gesture | id, name, shape (`ConfusionCheck.Duplicate`: the first sample scoring ≥ `DuplicateCutOff` against a gesture not yet matched, inactive ones too; only with `ImportOptions.MatchShapes`) | the library |
| app group | id (Global is always Global), name | the mapping |
| category | id, name (Global's Uncategorized has a fixed id on every install, so it matches by id; a file from before 2026-10-11 gets it as it is read, its Global commands in it: Joel, 2026-10-11, `../Mapping/README.md` rule 8) | the matched group |
| hold remap | id, hold key, name | the matched group |
| command | id, name among its siblings (same hold remap, same Global category, or an app group's ordinary commands: `CommandNames.ShareNames`) | the matched group |
| ignored app | id, name | the ignore list |

A local item matched once (by id, or by an earlier file item) is never matched again, so no two file items share a key; a file group with no counterpart keeps its ids, its children too. A command matched by id may sit in another group here: the merge reads that as a change (a move).

**The plan.** The matched file is split into sync items (`SyncItemSet.From`), minus the Global header when the file's Global is a shell (`AppGroup.IsShell`: what an export without Global writes; it imports nothing, not even its active flag). That is the shell's whole role on import; `TransferContents` leaves it out of what a file holds the same way. Each item against this configuration, by key: absent here → **New**; the same content → **Same**; other content → **Different**, a `SyncConflict` keeping mine until chosen. That is the sync's merge table (`ThreeWayMerge.Decide`, the one merge decision) with an empty base (`../Sync/README.md`); no row deletes, so an import never removes what the file lacks. A command's own steps (`version:` items) are an entry of their own unless their command is Different; then they follow its choice and are no entry.

**Resolving (`ImportPlan.Resolve`).** The sync's `ConflictResolution` (`../Sync/README.md`) over the file's items by the statuses the plan holds: the local items in order; a New file item appended (Take theirs on an item that is not here); a Same one skipped; a Different one by its effective choice (`SyncChoiceRules.Effective`, the sync's: Keep both only for gestures and commands, else Take theirs with a note); a differing command's own steps follow it. The import's two extras live there too: the arriving commands bind to the copy of every gesture kept both, and own steps follow their command:

| Choice | Gesture | Command | Anything else |
|---|---|---|---|
| Keep mine | mine stays; the file's commands bind to it | mine stays, and the file's own steps for it are left out | mine stays |
| Take theirs | the file's in place of mine, under my id: every command using it gets the file's shape | the file's in place of mine, with the file's own steps | the file's in place of mine |
| Keep both | the file's added under a new id; **the file's commands that arrive (added, taken or copied) bind to it**, mine keep mine | the file's added under a new id with the file's own steps | (Take theirs, with the note) |

Then `SyncDocumentBuilder.Build(items, arriving, local)`, exactly as a sync merge: what was here keeps its name and trigger, an arriving item that clashes is renamed " (2)" or unbound (A7), dangling references are cleared, the hold remap rules are checked, and the result passes `GestureRules` and `MappingRules`. With every choice Keep mine the result equals `ThreeWayMerge.Merge(SyncItemSet.Empty, mine, file)` (a test holds that).

**Options** (`ImportChoices.TakeSettings`, off by default): capture, trail, recognition and no-match whole, and General's stroke button and ignore keys; never the sync section, the appearance, start at login, enabled or the menu-bar icon (`ImportPlan.WithOptionsFrom`, the one place that decides).

**Applying.** `ImportResult.ApplyTo` replaces what changed through the sync's store-thread apply (`SyncStoreWriter.StillHolds` and `Replace`: one `ReplaceAll` per store, one undo step each), then the options (`SettingsStore.Apply`); the config file's backup before every write keeps the previous file. Make the plan from the stores' snapshots (`ConfigSession.Document`): `ApplyTo` refuses (false, nothing applied) when a store no longer holds them (a sync applied while the review was open), and `ImportApplier` plans again with the same choices, which are keyed by item and so carry over.

## Threading

Everything but `ApplyTo` and `ImportApplier` is pure and may run anywhere. Those two run on the stores' thread (the UI thread in the app), like every store mutation.

**May reference:** `Config`, `Gestures`, `Mapping`, `HoldRemaps`, `Recognition`, `Steps`, `Sync`, `Abstractions`. **Referenced by:** the App's export and import (`src/Augram.App/Transfer/`, the view models `ExportViewModel` and `AugramImportViewModel`; plan 0003 steps 3–4, built 2026-10-10; `src/Augram.App/Transfer/README.md`).
