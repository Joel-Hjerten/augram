using System.Text.Json.Serialization;
using Augram.Core.Abstractions;
using Augram.Core.Capture;

namespace Augram.Core.Config;

/// <summary>
/// Settings that are not thresholds of one subsystem. The default stroke button is Right
/// while StrokesPlus.net still owns Middle on the development machine (session handoff;
/// revisit at M3).
/// </summary>
/// <param name="StrokeButton">The button that, held, starts a gesture.</param>
/// <param name="IgnoreKey">
/// Modifier keys that, when held while the stroke button goes down, make Augram pass the button through untouched (the
/// Ignore Key, requirements F1); any held member of the set ignores. Written as <c>"Control, Win"</c>
/// (<see cref="IgnoreKeyJsonConverter"/>), as the file always has.
/// </param>
/// <param name="StartAtLogin">Register Augram with the OS login items.</param>
/// <param name="Enabled">The tray toggle: when false the hook passes everything through.</param>
/// <param name="ColourMenuBarIcon">macOS: the colour app icon in the menu bar instead of the single-colour shape the system tints (Joel, 2026-10-08, as in Eyeris).</param>
/// <param name="FullWirelessMode">
/// Windows: let Augram switch a wireless DualSense to the report that has its touchpad (plan 0016). Off by default: games that
/// read the pad through DirectInput lose it until it is turned off and on (Joel, 2026-12-27).
/// </param>
public sealed record GeneralSettings(
    MouseButton StrokeButton = MouseButton.Right,
    [property: JsonConverter(typeof(IgnoreKeyJsonConverter))] KeyModifiers IgnoreKey = KeyModifiers.None,
    bool StartAtLogin = false,
    bool Enabled = true,
    bool ColourMenuBarIcon = false,
    bool FullWirelessMode = false)
{
    public static GeneralSettings Default { get; } = new();
}
