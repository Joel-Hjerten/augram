using Augram.App.Declarations;
using Augram.Core.Steps;

namespace Augram.App.Components.Steps;

/// <summary>
/// The hold time's two rows in a step's form (plan 0017), the same in every step that taps a key: a switch, off by default, and
/// under it the milliseconds, shown only while it is on. Switching on starts at <see cref="KeyHold.StartMilliseconds"/>, or at
/// the number this form last had, so off and on again loses nothing; the stored step holds no number while off. One instance per
/// built form, declared again when the form re-declares itself.
/// </summary>
public sealed class HoldFields
{
    public const string SwitchLabel = "Hold the key down";

    public const string SwitchHelp = "For games and overlays that miss a very short press. Off releases the key at once.";

    public const string TimeLabel = "Hold for (ms)";

    public const string TimeHelp = "How long the key stays down. 50 is enough for most games; the next command waits until the key is up.";

    private int _last = KeyHold.StartMilliseconds;

    /// <summary>The two rows over <paramref name="form"/>; <paramref name="get"/> reads the step's hold time and <paramref name="set"/> emits the step with a new one.</summary>
    public IReadOnlyList<Field> Declare<TStep>(StepFormState<TStep> form, Func<int> get, Action<int> set)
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

        return
        [
            new ToggleField(SwitchLabel, form.Bind(IsOn, on => set(on ? Shown() : KeyHold.None), propertyName: "Hold"), SwitchHelp),
            new NumberField(
                TimeLabel,
                form.Refreshed<double>(
                    () => Shown(),
                    milliseconds =>
                    {
                        // The hidden editor echoes its value too; that must not switch the hold on.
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
                TimeHelp)
            {
                Visible = form.Refreshed(IsOn, _ => { }, propertyName: "Hold"),
            },
        ];
    }
}
