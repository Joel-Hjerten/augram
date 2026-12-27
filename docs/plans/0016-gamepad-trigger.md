# Plan 0016: a Gamepad trigger: DualSense swipes and button combinations fire commands

Status: **BUILT as 0.24.0 (2026-12-27, PC session), wireless added as 0.25.0 the same day (its own section below, Joel's check pending); Joel's first swipes work in the game the same day, the rest of the check is pending.** Origin: Joel, 2026-12-27: "we need to add gamepad as a new kind of input to trigger commands. And I usually want to use swipes on the trackpad… In some instances, I prefer to use a combination of, say, select or start key, maybe with a directional button or another face button." The case it is for: Alt+Tab in and out of a game (Trails of Cold Steel III, DS5 wired, Steam Input on) without the mouse. Augram's own Alt+Tab already works in that game; only the pad's input was missing. Nothing goes through Steam.

Joel asked whether the pad should be a trigger kind of its own or a second trigger on an existing command. Recommended and taken: a kind of its own, and one command per device.

## What was measured (2026-12-27)

A read-only, shared read of the wired DS5 (`VID_054C&PID_0CE6&MI_03`) from an ordinary process, with Steam and the game running: opened, 251 reports a second, 64 bytes, report id 0x01, buttons and touch points where Linux's `hid-playstation.c` puts them. HidHide is installed on the PC and was not hiding this pad. While Joel played, the pad's own bits for L2 and R2 went on and off several times a second under a resting finger, so those two are read from how far they are pulled, with a gap between down (100 of 255) and up (50).

## Decisions

1. **A trigger kind of its own, Gamepad,** in the trigger dropdown. The mouse's Alt+Tab and the pad's are two commands. *Why not two triggers on one command:* a mouse trigger acts on the window under the pointer and a pad on the app in front, and the clash rule, Swap, Take it, Not in and own versions all assume one trigger per command. An "also triggered by" list can come later without undoing this.
2. **What fires:** one input, a button pressed or a touchpad swipe (up, down, left, right; one or two fingers), while exactly the held set is down. Exact, as every other trigger: "D-pad left" does not fire while Create is held, "Create + D-pad left" does. The held set lives in the trigger (`GamepadTrigger.Held`), not in `TriggerHold`, which is about the mouse and the keyboard.
3. **When:** a button at its press; a swipe when the last finger lifts (recognition never runs during a stroke, as with the mouse). A swipe moves at least 350 of the pad's 1920 × 1080 units within 700 ms, mostly along one axis; both fingers of a two-finger swipe go the same way. A button pressed during the touch (a touchpad click included) makes it no swipe, so a thumb resting on the pad while playing fires nothing.
4. **Where:** the app in front, whatever the pointer is over (as a hold remap's hold key). A command that must work both in the game and outside it, Alt+Tab, goes in Global.
5. **Listen only.** The game and Steam still see every press: a gamepad report cannot be held back without a driver that hides the pad and a virtual pad in its place (HidHide and ViGEm), which is not in this plan. The touchpad's own bindings in Steam must be removed, or both act.
6. **The pad is opened only while it is needed:** an active Gamepad command on this platform, or a recording. Opened shared and read-only; nothing is ever written to it. Only inputs some command binds leave the reader's thread, so playing logs nothing.
7. **Record:** press the combination or swipe, and the trigger is filled in. A combination is taken at the first release, so holding Create and then pressing D-pad left gives both. Nothing fires while recording.
8. **Names:** stored by position (South, East, West, North, Create, Options, Home…) so another make of pad can use the same commands, shown with the DualSense's names (Cross, Circle, Square, Triangle, PS).
9. **Platforms:** the trigger is stored and shown on both. macOS has no reader yet, so there it fires nothing.
10. **Files:** config schema 11, sync format 19: a build before this one refuses a file with a Gamepad trigger. The Mac's sync pauses ("uses a newer Augram") until it has this version too. (0.24.1 raised the sync format to 20: a Global command's name is unique within its category, so the pad's Alt + Tab need not be "Alt + Tab (2)".)
11. **Not in this plan:** turning the pad off, other pads, several pads at once (the first one found is read), the Edge's back buttons, auto-fire, sticks and trigger pressure, holding a Remap while a pad button is down, drawn gestures on the touchpad.

## Wireless (0.25.0)

Joel, 2026-12-27, after trying the pad over Bluetooth: he does not want DSX; "having a simple setup in augram where I can modify things the way I like them could be a good thing". Measured first ([learnings 0009](../learnings/0009-dualsense-over-bluetooth.md)): the pad starts without its touchpad, and switching it to the report that has it took the pad away from Cold Steel III.

12. **A wireless DualSense is read** as a wired one is. Without anything switched on, buttons, combinations and the touchpad's click work; swipes and Mute do not, since the pad does not send them.
13. **Options › General › Gamepad › Full wireless mode, off by default,** with the warning in plain text beside it, not in a tooltip. On, Augram asks the pad once per connection for its full report. That is the one exception to decision 5: a request, still nothing that changes what the game is sent by Augram.
14. **Asked only when it is of use:** the switch on, Augram enabled, and an active command that needs it (a swipe, or Mute since 0.25.1) or a recording. A pad already on the full report (Steam Input switches it) is read as it is and not asked, so swipes work then with the switch off.
15. **The cable comes first:** with both present the wired pad is read, also when it is plugged in later.
16. **Turning the switch off does not bring the pad back** in a game that lost it; the pad must be turned off (PS for about 10 seconds) and on. The warning says so.
17. **Swipes over Bluetooth in a DirectInput game** need something between the pad and the game: Steam Input (untested; the swipe would still be Augram's), or HidHide with a virtual pad. Not in this plan.
18. **What needs the cable says so (0.25.1; Joel, 2026-12-27: "every command that would require full mode or wired mode, it should probably be stated, perhaps as a within parentheses or a different color on the text").** The row says "(wired only)" after the name in the warning colour ("(wired)" in 0.25.1, which read as the current status; Joel, the same day), whatever is connected; the open command has the sentence under Then, in the same colour and the fields' size (0.25.3: small and grey it was missed), and that the pad is wireless now when it is; Record says it takes only buttons then; Options › General › Gamepad has a Controller row. The switch, "Wireless swipes" in 0.25.0, is **Full wireless mode** (`general.fullWirelessMode`; 0.25.0's member is not read, so it starts off).

**Joel's check, wireless:** (a) switch off, pad freshly turned on, in Cold Steel III: the pad works, and a button combination bound with Record fires; (b) switch on, at the desktop: swipe down fires; (c) the warning reads clearly; (d) plug the cable in: swipes work within a few seconds.

## Steps

1. **Core:** `Gamepad/` (the buttons, input, state, `DualSenseReport`, `GamepadDetector`, `GamepadRecorder`, `GamepadBindings`), `Trigger.GamepadTrigger`, its rules, JSON, the version bumps, the `IGamepadSource` port.
2. **Platform.Windows:** `Gamepad/DualSenseSource`.
3. **Engine:** `Hosting/GamepadWatch`; an `ExecutionRequest` that targets the app in front; `EngineHost.RecordGamepad`.
4. **App:** the kind, the pad's While holding boxes, the Then choice, Record.
5. **Docs and version** 0.24.0.

## Joel's check (PC, DS5 wired)

1. Install 0.24.0. In Steam, remove the touchpad's bindings for the game.
2. Commands › Global › Games - Dual Sense 5 › Alt + Tab (2): Trigger **Gamepad**, then **Record** and swipe down. The row reads "Swipe down".
3. In the game, swipe down: Windows switches away. Swipe down again: back in the game.
4. Set it to Create + D-pad left with Record (hold Create, press left, let go) and try again.
5. Play for a few minutes: nothing fires by itself. Unplug the pad and plug it back in: the swipe still works.
6. Diagnostics › Log: `Gamepad connected`, and one `Command fired` per swipe.
