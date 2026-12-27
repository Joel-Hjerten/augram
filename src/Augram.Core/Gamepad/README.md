# Core/Gamepad

A gamepad's input as commands see it (plan 0016): pure, no device. The reader is a Platform adapter behind `Abstractions/IGamepadSource` (Windows: `Augram.Platform.Windows/Gamepad/DualSenseSource`; macOS has none yet), and the Engine's `Hosting/GamepadWatch` puts the two together. The trigger itself is `Mapping/Trigger.GamepadTrigger`.

| Type | Job |
|---|---|
| `GamepadButtons` (+ extensions) | The buttons, stored by position (South, Home), shown with the DualSense's names (`Label`: Cross, PS), in `DisplayOrder`. |
| `GamepadInput` | What fires a trigger: `Press(button)` or `Swipe(direction, fingers)`; `All` is what the editor offers. |
| `GamepadState`, `GamepadTouch` | One report: buttons down, two touch points on a 1920 × 1080 pad. |
| `DualSenseReport` | The pad's bytes to a `GamepadState`. The one place that knows the layouts: USB's, and Bluetooth's short one (no touch points) and full one ([learnings 0009](../../../docs/learnings/0009-dualsense-over-bluetooth.md)). The caller says which connection; the report id alone does not tell. |
| `GamepadDetector` | Reports to fired triggers: the rules for a press's held set and for what counts as a swipe. |
| `GamepadRecorder` | Record in the editor: one trigger, a combination taken at the first release. |
| `GamepadBindings` | The triggers in use on a platform; what decides whether a pad is opened at all. |

| The touch | Result |
|---|---|
| One finger moves 350 units or more along one axis and lifts within 700 ms | a swipe |
| Two fingers do so the same way | a two-finger swipe |
| Shorter, slower or diagonal; two fingers going different ways | nothing |
| A button goes down during it, the touchpad's own click included | nothing for the touch; the press fires as a press |
| A finger is lifted and put down again before the other lifts | nothing |
| A finger was there already when reading began | nothing until all fingers have lifted |

A held set is exact, like every trigger's: "D-pad left" does not fire while Create is held. Two buttons that go down in one report each fire with the other as held, so a chord pressed at once works in either order.
