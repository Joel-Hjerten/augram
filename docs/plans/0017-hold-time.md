# Plan 0017: a hold time on the steps that tap a key

Status: **BUILT as 0.26.0, one row since 0.26.1 (2026-12-27, PC session), awaiting Joel's check** (last section).

Origin: Joel, 2026-12-27. A touchpad swipe up in Cold Steel III sends F10, which toggles ReShade's effects; F10 on the keyboard always works, most swipes did nothing. The log shows every swipe matched and fired. Augram posts a key's down and up back to back, about 1 ms apart; ReShade reads the keyboard once per frame (16.7 ms at 60 fps) and keeps one state per key, so an up in the same frame hides the down. This was read from both programs' code and the log, not measured: Joel's check is the proof.

## Decisions

1. **Off by default, for every step and every trigger** (Joel: today's instant press "seems to be working mostly everywhere"). An existing step reads, runs and is written as before.
2. **One row, "Key held for (ms)": a switch and the milliseconds beside it, disabled while off** (Joel). 0.26.0 had two rows, "Hold the key down" and "Hold for (ms)"; Joel: the first reads as if the key is held forever, and two rows take height. The number starts at 50, and comes back when switched off and on in the same form (both suggested by the session, not decided by Joel).
3. **On each kind of step that presses and releases something** (Joel: "Each step should probably have some kind of duration setting"). See the table.
4. **1 to 5000 ms** (the session's choice, for Joel to confirm). The next command waits while a key is held, so a long hold delays the gestures after it.
5. **One home each:** Core `Steps/KeyHold` (the parameter `holdMs`, its range, its words in a summary, the press), App `Components/Steps/HoldField` (the row). A guard in `OneHomePlatformTests` keeps the press and the parameter there.
6. **Not on Type text for now** (Joel, 2026-12-27). A hold per character adds up: 50 ms on 200 characters is 10 seconds, during which no other command runs.

| Step | Hold time |
|---|---|
| Hotkey | yes, one for the main shortcut and every keyboard layout's |
| Media key | yes |
| Type text, "Press keys", and the Enter between lines | not for now (decision 6); taps for about 1 ms |
| Type text, Unicode | no: characters are sent, no key is pressed |
| Remap | no: it lasts as long as the physical input |
| Scroll | no: a wheel notch has no down and up; its held keys already span the notches |
| Window, Display mode, HDR, Clear clipboard, Run, Open app, Delay | no: nothing is pressed |

Also instant, and not steps, so unchanged: a hold remap's replayed tap of its hold key (`EngineWorker.HoldRemaps.Tap`; it runs on the engine worker, where a wait would hold up every gesture and remap, so it would need another design), and the clicks Augram replays (`SharpHookInputSimulator.Click`, `ClickRelay`).

## How it runs

`KeyHold.Tap`: modifiers down, key down, the wait, key up, modifiers up in reverse. The wait blocks the command executor's thread, as a Delay step does, never the hook or the engine worker: gestures are still recognised and hold remaps still play; the commands they fire queue behind it (8, oldest dropped). It ends at once when Augram stops, and the keys come up after an exception too. An injected key does not auto-repeat while it is down.

Files: config schema 12, sync format 21 (an older build would drop the hold and publish the step without it). The Mac's sync pauses until it runs 0.26.0.

## Joel's check (PC)

1. Install 0.26.1 and start it from the Start Menu.
2. Commands › Apps › Game - Cold Steel 3 › ReShade SSGI (CRCGI) Toggle: open the Hotkey step, switch on "Key held for (ms)", leave 50.
3. In the game, swipe up ten times, about a second apart: the effects toggle every time. If some still miss, try 100.
