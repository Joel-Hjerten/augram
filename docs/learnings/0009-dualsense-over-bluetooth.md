# Learnings 0009: the DualSense over Bluetooth (2026-12-27, PC session)

**A wireless DualSense does not send where the fingers are until it is switched to another report, and the switch takes it away from some games: Cold Steel III lost it (tested).** So Augram's switch for it is off by default (0.25.0, [plan 0016 "Wireless"](../plans/0016-gamepad-trigger.md)). Read this before changing anything about the pad over Bluetooth.

## How it came up

Joel connected his DualSense wirelessly with 0.24.1: no swipe fired. That version opened only the USB path.

## What the pad sends wirelessly

A passive read, nothing written to the pad, with Cold Steel III, Steam (Steam Input off) and Augram running:

| | USB cable | Bluetooth, as Windows starts it |
|---|---|---|
| Device path | `HID#VID_054C&PID_0CE6&MI_03#…` | `HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c_PID&0ce6#…` |
| Report | id 0x01, 64 bytes | id **0x01 too**, 78 bytes, everything after the first 10 zero |
| Rate | 251 a second | about 680 a second |
| Sticks, buttons, touchpad click | yes | yes |
| **Where the fingers are** | yes (bytes 33–40) | **no** |

- **Without finger positions there is no swipe to detect.** Reading the Bluetooth path is not enough.
- **The id does not tell the two apart.** Read as USB's, this report passes for one, but the bytes are in another order: 5 the D-pad and face buttons, 6 the shoulders, 7 PS and touchpad click in its two lowest bits and a counter in the rest (no mute button: read as USB's, the counter is a mute that flickers), 8 and 9 L2 and R2. So `DualSenseReport.TryRead` is told which connection it is, from the device path. (That order is Linux's `hid-playstation.c`; only the idle D-pad and the counter were seen here.)

## The full report, and what switching it on costs

The pad has a full Bluetooth report (id 0x31) with the touch points. It starts sending it once a program asks, by reading a feature report (0x05, the calibration, in Linux's driver). It is USB's report one byte later. Tried 2026-12-27 with Joel's OK, wireless, Cold Steel III running, Steam Input off: the pad worked in the game, the request was sent, report 0x31 came at once with a clean swipe in it (487 units in 145 ms), and **the game lost the pad**. The pad was then turned off and connected again; that it works in the game after that is SDL's word, not yet Joel's.

- **It breaks games that read the pad through DirectInput** in general, and it stays on until the pad is power-cycled ([SDL's own warning](https://wiki.libsdl.org/SDL3/SDL_HINT_JOYSTICK_ENHANCED_REPORTS)). Such a game sees a dead controller.
- **The signs of such a game,** all true of Cold Steel III: with Steam Input off it still reacts to the touchpad press, which XInput does not have, and its exe names `DINPUT8.dll`.

## Ways to get wireless swipes

| Route | Swipes | Cost | Status |
|---|---|---|---|
| **A. Something that shows Windows a wired DualSense:** DSX+ (v3.2 beta, a virtual DualSense) or a DS5Dongle (firmware for a Raspberry Pi Pico 2 W) | should work with no change in Augram, if the USB ids and the report are copied | a paid add-on, or a small dongle | untested; Joel does not want DSX (2026-12-27) |
| **B. Augram reads the short report** | no, but buttons, combinations and the touchpad click | none; still listen-only | **built, 0.25.0** |
| **C. Augram switches the pad to the full report** | yes | DirectInput games lose the pad until it is power-cycled; so only as an option that is off by default and says so | **built, 0.25.0** |
| **D. Another program has already switched it** (Steam Input does for its own use) | yes, by reading 0x31 when it is there and never asking for it | works only while that program is used | **built, 0.25.0** |
| **E. HidHide plus a virtual pad** | yes, in every game | two drivers, and Augram between the pad and the game | not planned |

**In a DirectInput game C does not help.** There, D with Steam Input on is the lightest route: Steam gives the game a virtual pad of its own, so the real pad's report should not matter to it, and Augram reads the swipe itself. Untested.

**To test route A:** connect through DSX or the dongle, no cable, and swipe down with Alt + Tab bound. If nothing fires, look in Diagnostics › Log. `Gamepad connected` means Augram found it and the report differs; no such line means the device path differs, or HidHide hides the pad (add `%LocalAppData%\Augram\current\Augram.exe` in HidHide Configuration Client).
