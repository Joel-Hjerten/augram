# Learnings 0009: the DualSense over Bluetooth (2026-12-27, PC session)

**Wireless swipes do not work in Augram, and the obvious fix takes the controller away from some games.** Read this before adding Bluetooth to the Gamepad trigger ([plan 0016](../plans/0016-gamepad-trigger.md)).

## What happens today

Joel connected his DualSense wirelessly with 0.24.1: no swipe fires. `DualSensePath.IsWired` takes only the USB path, so Augram never opens the pad (log: `Gamepad gone`, then nothing).

## What the pad sends wirelessly

A passive read, nothing written to the pad, with Cold Steel III, Steam (Steam Input off) and Augram running:

| | USB cable | Bluetooth, as Windows starts it |
|---|---|---|
| Device path | `HID#VID_054C&PID_0CE6&MI_03#…` | `HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c_PID&0ce6#…` |
| Report | id 0x01, 64 bytes | id **0x01 too**, 78 bytes, everything after the first 10 zero |
| Rate | 251 a second | about 680 a second |
| Sticks, buttons, touchpad click | yes | yes |
| **Where the fingers are** | yes (bytes 33–40) | **no** |

- **Without finger positions there is no swipe to detect.** Letting the Bluetooth path through is not enough.
- **`DualSenseReport.TryRead` would misread this report.** It checks the id and a length of at least 64, and both pass, but the bytes are in another order: 5 the D-pad and face buttons, 6 the shoulders, 7 PS, touchpad click and mute (its upper bits a counter), 8 and 9 L2 and R2. Tell the two apart by the device path, never by the id. (That order is Linux's `hid-playstation.c`; only the idle D-pad and the counter were seen here.)

## The full report, and why not to just switch it on

The pad has a full Bluetooth report (id 0x31) with the touch points. It starts sending it once a program asks, by reading a feature report (0x05, the calibration, in Linux's driver). Not tried here, on purpose:

- **It breaks games that read the pad through DirectInput,** and it stays on until the pad is power-cycled ([SDL's own warning](https://wiki.libsdl.org/SDL3/SDL_HINT_JOYSTICK_ENHANCED_REPORTS)). Such a game sees a dead controller.
- **Cold Steel III is probably such a game:** with Steam Input off it still reacts to the touchpad press, which XInput does not have, and its exe names `DINPUT8.dll`.
- It would also end plan 0016's decisions 5 and 6: listen only, nothing asked of the pad.

## Ways to get wireless swipes

| Route | Swipes | Cost | Status |
|---|---|---|---|
| **A. Something that shows Windows a wired DualSense:** DSX+ (v3.2 beta, a virtual DualSense) or a DS5Dongle (firmware for a Raspberry Pi Pico 2 W) | should work with no change in Augram, if the USB ids and the report are copied | a paid add-on, or a small dongle | **untested; try this first** |
| **B. Augram reads the short report** | no, but buttons, combinations and the touchpad click | a second layout and path in Augram; still listen-only | not built |
| **C. Augram switches the pad to the full report** | yes | DirectInput games lose the pad until it is power-cycled; so only as an option that is off by default and says so | not built |
| **D. Another program has already switched it** (Steam Input does for its own use) | yes, by reading 0x31 when it is there and never asking for it | the 0x31 layout in Augram; works only while that program is used | not built |

B and D together keep listen-only and break nothing. C is the only one that gives wireless swipes on its own.

**To test route A:** connect through DSX or the dongle, no cable, and swipe down with Alt + Tab bound. If nothing fires, look in Diagnostics › Log. `Gamepad connected` means Augram found it and the report differs; no such line means the device path differs, or HidHide hides the pad (add `%LocalAppData%\Augram\current\Augram.exe` in HidHide Configuration Client).
