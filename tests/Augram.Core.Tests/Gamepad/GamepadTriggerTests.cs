using Augram.Core.Abstractions;
using Augram.Core.Config;
using Augram.Core.Gamepad;
using Augram.Core.Mapping;
using Augram.Core.Steps;
using Xunit;
using static Augram.Core.Tests.Mapping.Support.MappingFixtures;

namespace Augram.Core.Tests.Gamepad;

/// <summary>
/// The Gamepad trigger in the mapping (plan 0016): matched exactly, clashing in one group, overridden per app and stopped by Not
/// in as any other (Joel, 2026-12-27: one swipe in Global for every game, remapped or off in the games that use it), and on disk.
/// </summary>
public sealed class GamepadTriggerTests
{
    private static readonly Trigger SwipeDown = Trigger.ForGamepad(new GamepadInput.Swipe(SwipeDirection.Down));
    private static readonly Trigger CreateLeft = Trigger.ForGamepad(new GamepadInput.Press(GamepadButtons.DpadLeft), GamepadButtons.Create);

    [Fact]
    public void ItKeepsWhatIsHeldOnThePad_NeverThePressedButton()
    {
        var pressed = Trigger.ForGamepad(new GamepadInput.Press(GamepadButtons.South), GamepadButtons.South | GamepadButtons.L1);

        Assert.Equal("L1 + Cross", pressed.Describe());
        Assert.Equal(pressed, pressed.WithHold(TriggerHold.WithStroke(KeyModifiers.Shift)));
        Assert.Equal(pressed, TriggerConversion.Convert(pressed, HostPlatform.Windows, HostPlatform.MacOS).Trigger);
    }

    [Fact]
    public void APress_MatchesTheSameInputAndHeldSetOnly()
    {
        Assert.True(PressedTrigger.Of(CreateLeft).Matches(CreateLeft));
        Assert.False(PressedTrigger.Of(CreateLeft).Matches(Trigger.ForGamepad(new GamepadInput.Press(GamepadButtons.DpadLeft))));
        Assert.False(PressedTrigger.Of(CreateLeft).Matches(SwipeDown));
    }

    [Fact]
    public void TwiceInAGroup_IsRefused_AndSoIsAnInputThatIsNotOne()
    {
        var clash = Assert.Throws<MappingValidationException>(() => MappingRules.ValidDocument(Document(NewGlobal(NewCommand("Alt + Tab", SwipeDown), NewCommand("Desktop", SwipeDown)))));
        Assert.Contains("already uses swipe down", clash.Message);
        Assert.NotNull(MappingRules.ValidDocument(Document(NewGlobal(NewCommand("Alt + Tab", SwipeDown), NewCommand("Desktop", CreateLeft)))));

        var two = Trigger.ForGamepad(new GamepadInput.Press(GamepadButtons.South | GamepadButtons.East));
        Assert.Throws<MappingValidationException>(() => MappingRules.ValidDocument(Document(NewGlobal(NewCommand("Two", two)))));
    }

    [Fact]
    public void AGlobalSwipe_WorksEverywhere_ExceptWhereAGameOverridesItOrTheCommandIsNotIn()
    {
        var tekken = new IgnoredApp(GroupId.New(), "Tekken", IsActive: true, ByProcess("tekken.exe"), DisableEntirely: false) { Scope = IgnoreScope.PerCommand };
        var altTab = NewCommand("Alt + Tab", SwipeDown, NewStep("Alt+Tab")) with { NotIn = [tekken.Id] };
        var map = NewCommand("Map", SwipeDown, NewStep("m"));
        var mapping = MappingRules.ValidDocument(new MappingDocument([NewGlobal(altTab), NewGroup("FF7", ByProcess("ff7.exe"), map)], [tekken]));

        Assert.Equal("Alt + Tab", FiredOver("ed8_3_PC.exe"));
        Assert.Equal("Map", FiredOver("ff7.exe"));
        Assert.Null(FiredOver("tekken.exe"));

        string? FiredOver(string process) => CommandResolver.Resolve(mapping, Window(process), SwipeDown, HostPlatform.Windows).Command?.Name;
    }

    [Fact]
    public void OnlyActiveCommandsUsedHere_NeedThePad()
    {
        var mapping = Document(NewGlobal(
            NewCommand("On", SwipeDown),
            NewCommand("Off", CreateLeft) with { IsActive = false },
            NewCommand("Mac", Trigger.ForGamepad(new GamepadInput.Press(GamepadButtons.Home))) with { UseOn = PlatformSet.MacOS }));

        Assert.Equal([SwipeDown], GamepadBindings.Of(mapping, HostPlatform.Windows));
    }

    [Fact]
    public void BothKinds_RoundTrip_InTheirDocumentedShape()
    {
        var twoFingers = Trigger.ForGamepad(new GamepadInput.Swipe(SwipeDirection.Left, 2));
        var mapping = MappingRules.ValidDocument(Document(NewGlobal(NewCommand("A", SwipeDown), NewCommand("B", CreateLeft), NewCommand("C", twoFingers))));

        var json = ConfigSerializer.Write(new ConfigDocument { Mapping = mapping });
        var back = ConfigSerializer.Read(json, new StepRegistry([]), notice => Assert.Fail(notice)).Mapping;

        Assert.Equal([SwipeDown, CreateLeft, twoFingers], back.Global.Commands.Select(command => command.Trigger));
        var compact = string.Concat(json.Where(character => !char.IsWhiteSpace(character)));
        Assert.Contains("\"trigger\":{\"gamepad\":{\"swipe\":\"Down\"}}", compact, StringComparison.Ordinal);
        Assert.Contains("\"trigger\":{\"gamepad\":{\"press\":\"DpadLeft\",\"held\":\"Create\"}}", compact, StringComparison.Ordinal);
        Assert.Contains("\"trigger\":{\"gamepad\":{\"swipe\":\"Left\",\"fingers\":2}}", compact, StringComparison.Ordinal);
    }
}
