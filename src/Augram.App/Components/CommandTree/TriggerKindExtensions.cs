using Augram.Core.Abstractions;
using Augram.Core.Capture;
using Augram.Core.Gamepad;
using Augram.Core.Mapping;
using Augram.Core.Text;

namespace Augram.App.Components.CommandTree;

/// <summary>
/// The one place a <see cref="Trigger"/> becomes a <see cref="TriggerKind"/> and the words the header, the row badge and the
/// summary show for it: "Gesture" / "Wheel" / "Button" / "Drag" / "Click" / "No trigger" in the dropdown (Joel's order; Button
/// since plan 0005, Click since 2026-10-13, Drag since plan 0015), "Right + wheel up", "Right + Left", "Right + drag", "Shift +
/// Undo", "Shift + click", "Click" for a whole trigger, the hint beside the kind, the label of the row under While holding
/// ("Then press", "Then wheel", "Then drag"), and the trigger's words in the header's note on a draft ("Stroke button + wheel
/// up", "Change the direction, a button or a key.").
/// </summary>
public static class TriggerKindExtensions
{
    /// <summary>
    /// The dropdown's entries, in Joel's order (2026-10-09; Button after Wheel, plan 0005, the lead's order; Click before No
    /// trigger, 2026-10-13; Drag after Button, plan 0015; Gamepad after the mouse's kinds, plan 0016).
    /// </summary>
    public static IReadOnlyList<TriggerKind> All { get; } = [TriggerKind.Gesture, TriggerKind.Wheel, TriggerKind.Button, TriggerKind.Drag, TriggerKind.Click, TriggerKind.Gamepad, TriggerKind.None];

    /// <summary>The wheel direction choice beside the kind, in this order.</summary>
    public static IReadOnlyList<WheelDirection> Directions { get; } = [WheelDirection.Up, WheelDirection.Down];

    /// <summary>A button trigger's pressed button, chosen beside the kind (plan 0005), in this order; Left by default.</summary>
    public static IReadOnlyList<MouseButton> PressedButtons { get; } = HeldButtonsExtensions.DisplayOrder;

    /// <summary>The capture-mode choice, in this order (learnings 0003 §3.1: Either by default).</summary>
    public static IReadOnlyList<HoldCapture> Captures { get; } = [HoldCapture.Either, HoldCapture.Before, HoldCapture.After];

    public static string Label(this TriggerKind kind) => kind switch
    {
        TriggerKind.Gesture => "Gesture",
        TriggerKind.Wheel => "Wheel",
        TriggerKind.Button => "Button",
        TriggerKind.Drag => "Drag",
        TriggerKind.Click => "Click",
        TriggerKind.Gamepad => "Gamepad",
        _ => "No trigger",
    };

    /// <summary>
    /// The label of the header's row under While holding, in the order things happen (Joel, 2026-11-13: "While held… / then…"):
    /// "Then press" for a button trigger, "Then wheel" for a wheel trigger, "Then drag" for a drag trigger, "Then" for a gamepad trigger; null for the kinds
    /// that have no such row (a gesture, a click, no trigger).
    /// </summary>
    public static string? ThenLabel(this TriggerKind kind) => kind switch
    {
        TriggerKind.Button => "Then press",
        TriggerKind.Wheel => "Then wheel",
        TriggerKind.Drag => "Then drag",
        TriggerKind.Gamepad => "Then",
        _ => null,
    };

    public static string Label(this WheelDirection direction) => direction == WheelDirection.Up ? "Up" : "Down";

    /// <summary>When the held keys and buttons must have gone down, relative to the stroke button (or the anchor).</summary>
    public static string Label(this HoldCapture capture) => capture switch
    {
        HoldCapture.Before => "Held before the press",
        HoldCapture.After => "Pressed during the press",
        _ => "Before or during",
    };

    public static TriggerKind KindOf(Trigger trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        return trigger switch
        {
            Trigger.GestureTrigger => TriggerKind.Gesture,
            Trigger.WheelTrigger => TriggerKind.Wheel,
            Trigger.ButtonTrigger => TriggerKind.Button,
            Trigger.DragTrigger => TriggerKind.Drag,
            Trigger.ClickTrigger => TriggerKind.Click,
            Trigger.GamepadTrigger => TriggerKind.Gamepad,
            _ => TriggerKind.None,
        };
    }

    /// <summary>
    /// The whole trigger as a row and a summary show it: the held keys and buttons (named for <paramref name="names"/>), then
    /// <paramref name="gestureText"/> for a gesture, "wheel up", "click"; a hold remap command's input ("Left + Right",
    /// <see cref="InputKindExtensions.Text"/>); "No trigger" when unbound.
    /// </summary>
    public static string Text(Trigger trigger, string gestureText, HostPlatform names)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        var held = trigger.IsBound ? trigger.Hold.Describe(names, trigger.NeedsStroke) : string.Empty;
        return trigger switch
        {
            Trigger.GestureTrigger => held.Length == 0 ? gestureText : $"{held} + {gestureText}",
            Trigger.InputTrigger => InputKindExtensions.Text(trigger),
            Trigger.NoTrigger => "No trigger",
            _ => held.Length == 0 ? Sentence.Capitalised(trigger.KindPhrase) : $"{held} + {trigger.KindPhrase}",
        };
    }

    /// <summary>
    /// The whole trigger inside a sentence (the header's note on a trigger not saved yet): <see cref="Text"/>, except that a wheel
    /// trigger names the stroke button it holds, since for a wheel that box is a choice ("Stroke button + wheel up", "Stroke
    /// button + Shift + wheel up"), and a gesture is called one ("Shift + gesture 'Up'").
    /// </summary>
    public static string Phrase(Trigger trigger, string gestureName, HostPlatform names)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        if (trigger is not Trigger.WheelTrigger || !trigger.Hold.HoldsStroke)
        {
            return Text(trigger, $"gesture '{gestureName}'", names);
        }

        var held = trigger.Hold.Describe(names, strokeImplied: true);
        return held.Length == 0 ? $"Stroke button + {trigger.KindPhrase}" : $"Stroke button + {held} + {trigger.KindPhrase}";
    }

    /// <summary>What the user can change to get past a trigger another command already uses: the gesture or the direction, a button, a key.</summary>
    public static string FixHint(Trigger trigger) => trigger switch
    {
        Trigger.WheelTrigger => "Change the direction, a button or a key.",
        Trigger.GestureTrigger => "Change the gesture, a button or a key.",
        Trigger.InputTrigger => "Choose another input.",
        Trigger.ButtonTrigger => "Change the button pressed, a button held or a key.",
        Trigger.DragTrigger => "Change the button held or a key.",
        Trigger.GamepadTrigger => "Change the swipe or button, or what is held.",
        _ => "Change a button or a key.",
    };

    /// <summary>
    /// What a drag trigger that does not hold exactly one button lacks (plan 0015 decision 1), for the header's note: "tick the
    /// button to hold, as Right for Right + drag." with none ticked, "hold one button only, as Right for Right + drag." with several.
    /// </summary>
    public static string HoldOneButton(Trigger.DragTrigger trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        return trigger.Hold.Physical == HeldButtons.None
            ? "tick the button to hold, as Right for Right + drag."
            : "hold one button only, as Right for Right + drag.";
    }

    /// <summary>
    /// What a button trigger that holds no button lacks (plan 0005 decision 2), for the header's note: "tick a button to hold, as
    /// Right for Right + Left." (Left for Left + Right when Right is the button pressed).
    /// </summary>
    public static string HoldAButton(Trigger.ButtonTrigger trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        var example = trigger.Button == MouseButton.Right ? MouseButton.Left : MouseButton.Right;
        return $"tick a button to hold, as {example} for {example} + {trigger.Button}.";
    }

    /// <summary>
    /// One line on how the trigger fires, for the kinds a user cannot guess from the name: the wheel, the click (a bare one says
    /// the click no longer reaches the app where it is bound) and a button trigger work only while the buttons are held. Null
    /// for a plain gesture, for no trigger, and for a button trigger that holds no button yet (the draft's note says what it lacks).
    /// </summary>
    public static string? Hint(Trigger trigger, HostPlatform names)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        var holding = Holding(trigger.Hold, names);
        return trigger switch
        {
            Trigger.GestureTrigger => $"Hold {holding} and draw the gesture; it fires when you let go. Change… picks another gesture or draws a new one.",
            Trigger.WheelTrigger wheel => $"Hold {holding} and turn the mouse wheel {(wheel.Direction == WheelDirection.Up ? "up" : "down")}; every notch fires.",
            Trigger.ClickTrigger when trigger.Hold.IsDefault => "Click the stroke button without drawing; with nothing bound here the click goes to the app.",
            Trigger.ClickTrigger => $"Click the stroke button while holding {holding}; with nothing else bound here the click goes to the app, keys and all.",
            Trigger.ButtonTrigger button when trigger.Hold.Physical != HeldButtons.None
                => $"Hold {holding}, then press {button.Button}: it fires at the press, and a Remap step's key is held until either button is released.",
            Trigger.DragTrigger when trigger.Hold.Physical.Buttons().Count() == 1
                => $"Hold {holding} and move past the drag distance: it fires there, and a Remap step's output is held until you let go. A click without moving still reaches the app.",
            Trigger.GamepadTrigger when names == HostPlatform.MacOS => "Augram cannot read a gamepad on macOS yet, so this fires nothing here.",
            Trigger.GamepadTrigger pad => $"{(pad.Input is GamepadInput.Swipe ? "Fires when you lift off the touchpad" : "Fires at the press")}, on the app in front, wherever the pointer is. The game sees it too: remove what Steam has bound to the same input.",
            _ => null,
        };
    }

    /// <summary>
    /// The anchors other than the stroke button (Joel, 2026-10-09: per app): their clicks in this group wait for release or a
    /// move. "Right clicks in Chrome wait until you release or move." / "…in every app" for Global; null when none.
    /// </summary>
    public static string? AnchorWarning(Trigger trigger, AppGroup group)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(group);
        if (!trigger.IsBound || trigger.Hold.HoldsStroke || trigger.Hold.Physical == HeldButtons.None)
        {
            return null;
        }

        var buttons = string.Join(" and ", trigger.Hold.Physical.Buttons().Select(button => button.ToString()));
        var where = group.IsGlobal ? "in every app" : $"in {group.Name}";
        return $"{buttons} clicks {where} wait until you release or move.";
    }

    /// <summary>"the stroke button", "Right", "Shift and the stroke button", "Ctrl, Alt and Right".</summary>
    private static string Holding(TriggerHold hold, HostPlatform names)
    {
        var parts = new List<string>(8);
        var keys = (hold with { Buttons = HeldButtons.None }).Describe(names, strokeImplied: true);
        parts.AddRange(keys.Split(" + ", StringSplitOptions.RemoveEmptyEntries));
        if (hold.HoldsStroke)
        {
            parts.Add("the stroke button");
        }

        parts.AddRange(hold.Physical.Buttons().Select(button => button.ToString()));
        return parts.Count == 0 ? "the stroke button" : Sentence.List(parts);
    }
}
