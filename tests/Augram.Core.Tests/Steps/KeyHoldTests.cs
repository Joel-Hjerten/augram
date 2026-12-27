using System.Diagnostics;
using System.Globalization;
using Augram.Core.Abstractions;
using Augram.Core.Config;
using Augram.Core.Diagnostics;
using Augram.Core.Mapping;
using Augram.Core.Steps;
using Augram.Core.Steps.Hotkey;
using Augram.Core.Steps.MediaKey;
using Augram.Core.Tests.Steps.Support;
using Xunit;
using static Augram.Core.Tests.Mapping.Support.MappingFixtures;

namespace Augram.Core.Tests.Steps;

/// <summary>
/// The hold time (<see cref="KeyHold"/>, plan 0017; schema 12), on a Hotkey step and a Media key step: keys down, the wait, keys up in reverse, the keys up again whatever
/// ends the wait; no hold time is the plain hotkey of before; and the <c>holdMs</c> parameter's round trip and refusals.
/// </summary>
public sealed class KeyHoldTests
{
    private static readonly HotkeyStepType Type = HotkeyStepType.Instance;

    private static readonly HotkeyStep CtrlRAltF10 = new(KeyModifiers.Control | KeyModifiers.Alt, KeyCode.F10, KeyModifiers.Alt);

    private static readonly string[] HeldOrder = ["press LeftControl", "press RightAlt", "press F10", "release F10", "release RightAlt", "release LeftControl"];

    [Fact]
    public void TheKeysGoDown_StayDownForTheHold_AndComeUpInReverse()
    {
        long pressed = 0;
        var held = TimeSpan.Zero;
        var input = new FakeInputSimulator();
        input.OnInjection = entry =>
        {
            if (entry == "press F10")
            {
                pressed = Stopwatch.GetTimestamp();
            }
            else if (entry == "release F10")
            {
                held = Stopwatch.GetElapsedTime(pressed);
            }
        };
        var log = new ListEventLog();

        var result = Type.Execute(CtrlRAltF10 with { HoldMs = 60 }, StepContexts.Create(input: input, log: log));

        Assert.Equal(StepResult.Done, result);
        Assert.Equal(HeldOrder, input.All);
        Assert.True(held.TotalMilliseconds >= 40, $"held for {held.TotalMilliseconds} ms"); // a coarse timer may wake a little early
        Assert.Contains(new LogProperty("holdMs", 60), Assert.Single(log.Events).Properties!);
    }

    [Fact]
    public void WithoutAHoldTimeItIsThePlainHotkey()
    {
        var input = new FakeInputSimulator();

        Type.Execute(CtrlRAltF10, StepContexts.Create(input: input));

        Assert.Equal(0, CtrlRAltF10.HoldMs);
        Assert.Equal(["hotkey Control, Alt+F10 right Alt"], input.All);
    }

    [Fact]
    public void CancellingDuringTheHoldReleasesTheKeysAtOnce()
    {
        using var cts = new CancellationTokenSource();
        var input = new FakeInputSimulator();
        input.OnInjection = entry =>
        {
            if (entry == "press F10")
            {
                cts.Cancel();
            }
        };
        var watch = Stopwatch.StartNew();

        Type.Execute(CtrlRAltF10 with { HoldMs = KeyHold.MaxMilliseconds }, StepContexts.Create(input: input, cancellation: cts.Token));

        Assert.Equal(HeldOrder, input.All);
        Assert.True(watch.ElapsedMilliseconds < KeyHold.MaxMilliseconds, $"released after {watch.ElapsedMilliseconds} ms");
    }

    [Theory]
    [InlineData("press F10")]
    [InlineData("release F10")]
    public void AnExceptionLeavesNoKeyDown(string at)
    {
        var input = new FakeInputSimulator { OnInjection = entry => ThrowAt(entry, at) };

        Assert.Throws<InvalidOperationException>(() => Type.Execute(CtrlRAltF10 with { HoldMs = 1 }, StepContexts.Create(input: input)));

        Assert.Equal(HeldOrder, input.All);
    }

    [Fact]
    public void AFailedPressFailsTheStepWithoutWaiting_AndStillReleases()
    {
        var input = new FakeInputSimulator { PressResult = SimulationResult.Failed };
        var watch = Stopwatch.StartNew();

        var result = Type.Execute(CtrlRAltF10 with { HoldMs = KeyHold.MaxMilliseconds }, StepContexts.Create(input: input));

        Assert.Equal((StepOutcome.Failed, "Ctrl+RAlt+F10: Failed"), (result.Outcome, result.Reason));
        Assert.Equal(HeldOrder, input.All);
        Assert.True(watch.ElapsedMilliseconds < KeyHold.MaxMilliseconds, $"returned after {watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void ALayoutsShortcutIsHeldToo()
    {
        var input = new FakeInputSimulator();
        var step = new HotkeyStep(KeyModifiers.None, KeyCode.F10)
        {
            HoldMs = 1,
            Layouts = new Dictionary<string, HotkeyBinding> { [FakeKeyboardLayouts.Swedish.Id] = new(KeyModifiers.None, KeyCode.F11) },
        };

        Type.Execute(step, StepContexts.Create(input: input, layouts: new FakeKeyboardLayouts(FakeKeyboardLayouts.Swedish)));

        Assert.Equal(["press F11", "release F11"], input.All);
    }

    [Fact]
    public void TheHoldTimeIsWrittenOnlyWhenSet_AndRoundTrips()
    {
        var step = new HotkeyStep(KeyModifiers.None, KeyCode.F10) { HoldMs = 50 };

        var written = Type.Write(step);

        Assert.Equal("""{"modifiers":"None","key":"F10","holdMs":50}""", written.ToJsonString());
        Assert.Equal(step, Type.Read(written));
        Assert.NotEqual(step, step with { HoldMs = 0 });
        Assert.Equal("F10 · held 50 ms", step.Summary);
        Assert.Equal("""{"modifiers":"None","key":"F10"}""", Type.Write(step with { HoldMs = 0 }).ToJsonString());
        Assert.Equal(step with { HoldMs = 0 }, Type.Read(StepJson.Object("""{ "modifiers": "None", "key": "F10" }""")));
    }

    [Theory]
    [InlineData("-1", "'holdMs' must be between 0 and 5000; got -1.")]
    [InlineData("5001", "'holdMs' must be between 0 and 5000; got 5001.")]
    [InlineData("\"50\"", "'holdMs' must be an integer.")]
    public void ABadHoldTimeNamesTheMember(string value, string expectedMessage)
        => Assert.Equal(expectedMessage, Assert.Throws<StepFormatException>(() => Type.Read(StepJson.Object($$"""{ "key": "F10", "holdMs": {{value}} }"""))).Message);

    [Theory]
    [InlineData(KeyModifiers.Control, KeyCode.W, KeyModifiers.Meta, KeyCode.W)]
    [InlineData(KeyModifiers.Alt, KeyCode.F4, KeyModifiers.Meta, KeyCode.W)] // the exception table
    public void TheHoldTimeSurvivesTheConversion(KeyModifiers modifiers, KeyCode key, KeyModifiers macModifiers, KeyCode macKey)
        => Assert.Equal(
            new HotkeyStep(macModifiers, macKey) { HoldMs = 50 },
            Type.Convert(new HotkeyStep(modifiers, key) { HoldMs = 50 }, HostPlatform.Windows, HostPlatform.MacOS).Step);

    [Fact]
    public void AConfigFileKeepsTheHoldTime_AndASchemaElevenFileReadsWithoutOne()
    {
        var step = new HotkeyStep(KeyModifiers.None, KeyCode.F10) { HoldMs = 50 };
        var registry = new StepRegistry([Type]);
        var json = ConfigSerializer.Write(new ConfigDocument { Mapping = Document(NewGlobal(NewCommand("Toggle", Up, new CommandStep(step, HostPlatform.Windows)))) });
        var older = json
            .Replace(string.Create(CultureInfo.InvariantCulture, $"\"schemaVersion\": {ConfigDocument.CurrentSchemaVersion}"), "\"schemaVersion\": 11", StringComparison.Ordinal)
            .Replace("\"holdMs\": 50", "\"unknown\": 50", StringComparison.Ordinal);

        Assert.Equal(step, StepOf(ConfigSerializer.Read(json, registry, null)));
        Assert.Equal(step with { HoldMs = 0 }, StepOf(ConfigSerializer.Read(older, registry, null)));
    }

    [Fact]
    public void AMediaKeyIsHeldTheSameWay_AndWithoutAHoldTimeIsTappedAsBefore()
    {
        var input = new FakeInputSimulator();
        var step = new MediaKeyStep(MediaKeyKind.PlayPause) { HoldMs = 50 };

        var result = step.Type.Execute(step, StepContexts.Create(input: input));

        Assert.Equal(StepResult.Done, result);
        Assert.Equal(["press MediaPlay", "release MediaPlay"], input.All);
        Assert.Equal("Play/pause · held 50 ms", step.Summary);
        Assert.Equal("""{"key":"PlayPause","holdMs":50}""", step.Type.Write(step).ToJsonString());
        Assert.Equal(step, step.Type.Read(step.Type.Write(step)));
        Assert.Equal(KeyHold.None, Assert.IsType<MediaKeyStep>(step.Type.Read(StepJson.Object("""{ "key": "PlayPause" }"""))).HoldMs);
    }

    [Fact]
    public void AHeldMediaKeyThatFailsNamesTheAnswer_AndCancellingReleasesIt()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var step = new MediaKeyStep(MediaKeyKind.Stop) { HoldMs = KeyHold.MaxMilliseconds };
        var refused = new FakeInputSimulator { PressResult = SimulationResult.Unsupported };
        var cancelled = new FakeInputSimulator();
        var watch = Stopwatch.StartNew();

        Assert.Equal("MediaStop: Unsupported", step.Type.Execute(step, StepContexts.Create(input: refused)).Reason);
        step.Type.Execute(step, StepContexts.Create(input: cancelled, cancellation: cts.Token));

        Assert.Equal(["press MediaStop", "release MediaStop"], cancelled.All);
        Assert.True(watch.ElapsedMilliseconds < KeyHold.MaxMilliseconds, $"released after {watch.ElapsedMilliseconds} ms");
    }

    private static IStep StepOf(ConfigDocument document) => Assert.Single(document.Mapping.Global.Commands.Single().Steps).Step;

    private static void ThrowAt(string entry, string at)
    {
        if (entry == at)
        {
            throw new InvalidOperationException(at);
        }
    }
}
