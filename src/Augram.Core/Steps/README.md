# Core/Steps

A **step** is one executable unit of a command (F5a: app group › command › step). This folder holds the contract every step type implements and one folder per type, each a vertical slice (ADR-0002 §4, requirement N3): record · type metadata and factory · executor. Nowhere in the codebase is there a `switch` over step kinds; everything that needs to know "what kinds exist" asks `StepRegistry`.

## The contract

| Type | Role |
|---|---|
| `IStep` | an immutable record holding one step's parameters: `Type` (its `IStepType`), `Summary` (one line for the command row: "Minimize window", "Wait 30 ms"), `SummaryOn(platform)` (the same in that platform's words; only platform-bound types differ) |
| `IStepType` | what the rest of Augram knows about a kind of step: `Key` (stable, written to the config, never renamed), `DisplayName` and `Category` (the picker), `HoldRemapsOnly` (plan 0002, plan 0005 decision 8, default false: a command takes the type only under a hold remap or with a button trigger, elsewhere the picker greys it and a paste is refused, `../Mapping/StepOffer`; loading never checks it; the Remap step), `MayHoldPrivateText` (plan 0003, default false; true for Type text, Run and Imported: an export counts such steps and warns that they travel as written), `IsPlatformNeutral` (F8: no conversion or override needed), `Convert(step, from, to)` (F8: the step on the other platform, a `StepConversion`: unchanged, converted, or none with the reason), `CreateDefault()`, `Read(JsonObject)` / `Write(IStep)` (the parameters only), `Execute(IStep, StepExecutionContext)` |
| `StepCategory` | `System`, `Display`, `Keyboard`, `Mouse` (pointer input into the window under the gesture start: Scroll, later clicks), `Text`, `Run`, `Timing`, and `Other` (never offered by the picker; placeholders only). The picker shows them in this order |
| `StepRegistry` | `BuiltIn`: the static registration list, one line per type; `All`, `Find(key)` (null when unknown: the config reader then keeps the step as an Unknown one, `Unknown/`); duplicate keys are refused at construction |
| `StepExecutionContext` | what a step may touch while running: `Target` (window under the gesture start, already activated per A20, null when nothing was there), `Start`, `Windows` (`IWindowOperations`), `Input` (`IInputSimulator`), `Log`, `Cancellation`, `FocusMoved`, `Processes` (`IProcessLauncher`, init-only, the null object by default), `Displays` (`IDisplayModes`, init-only, the null object by default), `Clipboard` (`IClipboard`, init-only, the null object by default), `Apps` (`IAppActivator`) and `AppWindow` (`IAppWindow`) for the Open app step (init-only, the null objects by default), `Layouts` (`IKeyboardLayouts`, init-only, the null object by default: the Hotkey step's layout shortcuts, plan 0011) |
| `StepResult` / `StepOutcome` | `Done`, `Skipped(reason)`, `Failed(reason)` |
| `StepFormatException` | a stored parameter cannot be read; the message names the member and is fit for the config notice |
| `StepParameters` | the reader every `Read` uses, a thin front for `../Json/JsonMember` (the one JSON member reader, shared with the mapping's `Config/JsonMembers`): `ReadEnum` (one of the enum's names, case-insensitive; a number, even as a string such as `"3"`, is refused), `ReadFlags` (names separated by commas, "None" or an empty string for none: the modifiers of Hotkey, Scroll and Remap), `ReadInt32(min, max)`, `ReadString`, `ReadBoolean` return null (`ReadFlags` none) when the member is absent and throw a `StepFormatException` naming the member otherwise; `Required(name, when)`; `Expect<TStep>` for `Write`/`Execute` handed a foreign step |
| `KeyHold` | the hold time of a step that taps a key ("Hold time" below): `Read`/`Write` its parameter, `Summary`, `Tap` |

## Hold time (plan 0017)

A step that taps a key may keep it down for a while: `KeyHold`, used by Hotkey and Media key. For games and overlays that read the keyboard once per frame (ReShade's toggle keys) and miss a press of about 1 ms.

- **`holdMs`** (schema 12): 1..5000 ms, written only when there is a hold; absent (or 0) = none, so every file from before reads and writes as it did. Out of range or not an integer is a `StepFormatException` naming `holdMs`. The step keeps it as `HoldMs`, and its summary ends with " · held 50 ms".
- **`Tap`**: modifiers down, key down, the wait, key up, modifiers up in reverse. A refused press is not waited for; the keys come up whatever ends the wait: the time, a cancelled command (Augram stopping ends it at once) or an exception. A step without a hold never goes through it and presses as it always did.
- **What waits** is the command executor's thread, as for a Delay step: the next command runs after it (the queue holds 8, oldest dropped); the hook, recognition and hold remaps go on. Never call it from the hook or the engine worker.
- **Adding it to a step:** `int HoldMs { get; init; }`, `KeyHold.Read`/`Write`/`Summary`/`Logged`, `Tap` when it is set, and `HoldFields` in its form. Which steps have it, and why the others do not: [plan 0017](../../../docs/plans/0017-hold-time.md).

## Shipped types

Picker order within a category is `BuiltIn` order.

| Key | Folder | Display name | Category | Neutral? | Summary examples |
|---|---|---|---|---|---|
| `windowOp` | `WindowOp/` | Window | System | yes | "Close window", "Maximize or restore", "Set size 1280×720", "Snap to left half" |
| `mediaKey` | `MediaKey/` | Media key | System | yes | "Volume up", "Mute", "Play/pause", "Next track" |
| `clearClipboard` | `ClearClipboard/` | Clear clipboard | System | yes | "Clear clipboard" |
| `displayMode` | `DisplayMode/` | Display mode | Display | yes (resolution in each platform's units) | "Display 1920×1080 at 119.88 Hz", "Display refresh 24 Hz", "Display 3840×2160 (main display)" |
| `hdr` | `Hdr/` | HDR | Display | yes | "Toggle HDR", "HDR on", "HDR off" |
| `hotkey` | `Hotkey/` | Hotkey | Keyboard | no (F8: Ctrl ↔ Cmd, Alt ↔ Option, exception table) | "Ctrl+Shift+T", "Alt+F4", "Esc", "Cmd+[ · per layout", "Hotkey (no key set)" |
| `scroll` | `Scroll/` | Scroll | Mouse | yes (held keys swap Ctrl ↔ Cmd like a hotkey's) | "Scroll up", "Ctrl + scroll down ×3", "Scroll right" |
| `remap` | `Remap/` | Remap (offered only under a hold remap, F9, or on a button trigger, plan 0005; a command's only step) | Mouse | yes (never converted: "same on both"; a platform version gives another output) | "Remap to Middle", "Remap to Shift + Middle", "Remap to G"; never run by the command executor (Skipped), the engine worker plays it |
| `typeText` | `TypeText/` | Type text | Text | yes | `Type "fov 67.5⏎"`, `Type "hello" (by keys)`, "Type text (no text set)" |
| `run` | `Run/` | Run | Run | no (F8: only http/https/mailto/ftp links carry over; a program or path needs its own version) | "Run explorer", "Run taskkill.exe /f /im yuzu.exe (as admin, hidden)", "Open ms-settings:display", "Run (no program set)" |
| `openApp` | `OpenApp/` | Open app | Run | yes (it carries both platforms' app names; an empty one uses the known-app guess) | "Open Augram", "Open chrome.exe", "Open app (no app set)" |
| `delay` | `Delay/` | Delay | Timing | yes | "Wait 30 ms" |
| `imported` | `Imported/` | Imported (not supported yet) | Other | yes (nothing to convert) | "SendAltDown (not supported yet)" |
| `unknown` | `Unknown/` | Needs a newer Augram | Other | yes (nothing to convert) | "'scroll' step (needs a newer Augram)"; never written under this key: the file keeps the original type key and `params` (`IStep.StoredKey`) |

Not built yet: `MouseClick` (plan 0001: M3 if not needed sooner).

**Naming a type.** Nothing outside a type's folder names its step record: the rest of Augram asks `IStepType` (`HoldRemapsOnly`, `MayHoldPrivateText`, …). One documented exception (plan 0007, Joel 2026-10-11): the Remap step exists only for hold remaps and button triggers, so `../HoldRemaps/HoldRemapRules.Commands.cs` names it (its output fitted to a trigger, the output a command plays, the step the rules check) and `HoldRemapPlan` asks whether a command has one; Mapping and the App go through those, never `is RemapStep`.

## Adding a type (the recipe)

One folder `Steps/<Name>/`, nothing outside it but one line:

1. `<Name>Step.cs`: a `sealed record` implementing `IStep`; `Type => <Name>StepType.Instance`; a `Summary`.
2. `<Name>StepType.cs`: a `sealed class` implementing `IStepType` with a private constructor and a static `Instance`. `Read` goes through `StepParameters` so every refusal names the member and missing members take defaults; `Write` emits exactly the members `Read` accepts, so a round trip is byte-stable; `Execute` delegates to the executor after `StepParameters.Expect<TStep>`.
3. `<Name>Executor.cs`: an `internal static class` with `Execute(<Name>Step, StepExecutionContext)`. It returns a `StepResult`, never throws for an expected failure, and logs one line with source `steps`.
4. `README.md`: purpose, the parameter shape, the execute branches, and, for a platform-bound type, the conversion rule and what each platform adapter does.
5. Tests in `tests/Augram.Core.Tests/Steps/`: default instance, read/write round trip including every parameter, every bad input, every execute branch. Fakes live in `Steps/Support/` there.
6. One line in `StepRegistry.BuiltIn`, in picker position.
7. The parameter form lands separately under `App/Components/Steps/<Name>/` (ADR-0002 §4) and is declared as a `SectionForm` tree (§5c); the App's step list finds it by the type's `Key`.

## Execution rules the executors rely on

These belong to the Engine's command executor (M2 step 3); every step is written against them.

- Steps of a command run **in order on one executor thread**, one command at a time (serialized task chain). A step may block that thread (Delay does); nothing on the hook or UI thread waits on it.
- `Skipped` **continues** the command (not supported on this platform, no target window, cancelled, placeholder). `Failed` **stops** it at that step. Both carry a reason the executor logs and the UI can show on the step.
- The **settle delay (A8)** is the executor's: applied once, before the first Keyboard, Mouse or Text step, only when `FocusMoved` is true because activation per A20 changed the foreground window. Window operations, media keys, the clipboard and delays never wait for it, and no step applies it itself.
- The **target** (`StepExecutionContext.Target`) is resolved and activated once per command before the first step; a step never looks windows up.
- **Cancellation** (`StepExecutionContext.Cancellation`) is cooperative: a blocking step must wake on it and report `Skipped("cancelled")`; the executor then stops the chain.
- Only the executor thread calls `IInputSimulator`, `IWindowOperations`, `IProcessLauncher` and `IClipboard` (A19: never the hook thread).

## Where the JSON goes

`Write()` returns the step's parameters only. The **Mapping** subsystem (`Core/Mapping`) owns the envelope it is stored in, per F8:

```json
{ "type": "windowOp", "authoredOn": "Windows", "isActive": true, "params": { "operation": "Minimize" } }
```

`type` is the registry key, `authoredOn` a `HostPlatform`, `params` what `Write` produced. On the other platform the step runs as its type's `Convert` says; a platform that needs different steps gets the command's own version (`Mapping/CommandVersion`), not a per-step override. `Config/CommandStepJsonReader` calls `StepRegistry.Find(type)` and then its `Read(params)` on load (an unknown type or refused parameters keep the step as an Unknown one); this folder never sees the envelope.

**May reference:** `Abstractions`, `Capture` (the start point), `Diagnostics`. **Referenced by:** `Mapping`, the Engine executor, the importer, the App's step list and picker.
