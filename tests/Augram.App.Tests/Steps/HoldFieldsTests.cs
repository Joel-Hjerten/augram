using Augram.App.Components.SectionForm;
using Augram.App.Components.Steps;
using Augram.Core.Abstractions;
using Augram.Core.Steps;
using Augram.Core.Steps.Hotkey;
using Augram.Core.Steps.MediaKey;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Xunit;

namespace Augram.App.Tests.Steps;

/// <summary>The hold time's switch and number (plan 0017), shared by the forms of the steps that tap a key.</summary>
public sealed class HoldFieldsTests
{
    [AvaloniaTheory]
    [InlineData("hotkey")]
    [InlineData("mediaKey")]
    public void OffByDefault_OnStartsAtFifty_AndOffAndOnAgainKeepsTheNumber(string typeKey)
    {
        IStep step = typeKey == "hotkey" ? new HotkeyStep(KeyModifiers.None, KeyCode.F10) : new MediaKeyStep(MediaKeyKind.PlayPause);
        var changes = new List<IStep>();
        var form = Show(step, changes.Add);
        Assert.False(Switch(form).IsChecked);
        Assert.False(Row(form, HoldFields.TimeLabel).IsVisible);
        Assert.Empty(changes);

        Switch(form).IsChecked = true;
        Assert.True(Row(form, HoldFields.TimeLabel).IsVisible);
        Assert.Equal(KeyHold.StartMilliseconds, Time(form).Value);

        Time(form).Value = 80;
        Switch(form).IsChecked = false;
        Assert.False(Row(form, HoldFields.TimeLabel).IsVisible);
        Switch(form).IsChecked = true;

        Assert.Equal([50, 80, 0, 80], changes.Select(HoldOf));
        Assert.Equal(80, Time(form).Value);
        Assert.Equal(step, changes[2]);
    }

    [AvaloniaFact]
    public void AStepWithAHoldOpensOn_AndAnEditOfItsKeyKeepsIt()
    {
        var changes = new List<IStep>();
        var form = Show(new MediaKeyStep(MediaKeyKind.PlayPause) { HoldMs = 120 }, changes.Add);

        Assert.True(Switch(form).IsChecked);
        Assert.Equal(120, Time(form).Value);
        form.GetVisualDescendants().OfType<ComboBox>().Single().SelectedIndex = (int)MediaKeyKind.VolumeMute;

        Assert.Equal(new MediaKeyStep(MediaKeyKind.VolumeMute) { HoldMs = 120 }, Assert.Single(changes));
    }

    private static int HoldOf(IStep step) => step switch
    {
        HotkeyStep hotkey => hotkey.HoldMs,
        MediaKeyStep media => media.HoldMs,
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };

    private static Control Show(IStep step, Action<IStep> changed)
    {
        var form = StepFormRegistry.Default.Build(step, changed);
        var window = new Window { Width = 700, Height = 600, Content = form };
        window.Show();
        window.UpdateLayout();
        return form;
    }

    private static FieldRow Row(Control form, string label) => form.GetVisualDescendants().OfType<FieldRow>().Single(row => row.Label == label);

    private static CheckBox Switch(Control form) => (CheckBox)Row(form, HoldFields.SwitchLabel).Editor!;

    private static NumericUpDown Time(Control form) => (NumericUpDown)Row(form, HoldFields.TimeLabel).Editor!;
}
