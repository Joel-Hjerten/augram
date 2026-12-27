using Augram.App.Components.Fields.Toggle;
using Augram.App.Declarations;
using Augram.Core.Steps;

namespace Augram.App.Components.Steps;

/// <summary>
/// The hold time's row in a step's form (plan 0017), the same in every step that taps a key: "Key held for (ms)", a switch, off
/// by default, and the milliseconds beside it, disabled while it is off (Joel, 2026-12-27: one row, and no wording that reads as
/// held forever). Switching on starts at <see cref="KeyHold.StartMilliseconds"/>, or at the number this form last had, so off
/// and on again loses nothing; the stored step holds no number while off. One instance per built form, declared again when the
/// form re-declares itself.
/// </summary>
public sealed class HoldField
{
    public const string Label = "Key held for (ms)";

    public const string Help = "Keeps the key down this long. For games and overlays that miss a very short press: 50 is enough for most. Off releases it at once.";

    private int _last = KeyHold.StartMilliseconds;

    /// <summary>The row over <paramref name="form"/>; <paramref name="get"/> reads the step's hold time and <paramref name="set"/> emits the step with a new one.</summary>
    public Field Declare<TStep>(StepFormState<TStep> form, Func<int> get, Action<int> set)
        where TStep : class, IStep
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(set);

        // What the number shows: the step's while on, else what switching on brings back.
        int Shown()
        {
            if (get() > KeyHold.None)
            {
                _last = get();
            }

            return _last;
        }

        bool IsOn() => get() > KeyHold.None;

        var isOn = form.Refreshed(IsOn, on => set(on ? Shown() : KeyHold.None), propertyName: "Hold");
        return new NumberField(
            Label,
            form.Refreshed<double>(
                () => Shown(),
                milliseconds =>
                {
                    // The disabled editor echoes its value too; that must not switch the hold on.
                    if (IsOn())
                    {
                        _last = (int)milliseconds;
                        set(_last);
                    }
                },
                propertyName: "HoldMs"),
            KeyHold.MinMilliseconds,
            KeyHold.MaxMilliseconds,
            10,
            Help)
        {
            Enabled = isOn,
            Accessory = () => new ToggleFieldRenderer().Build(new ToggleField(Label, isOn)),
        };
    }
}
