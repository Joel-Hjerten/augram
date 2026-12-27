using Augram.Core.Abstractions;
using Augram.Core.Capture;
using Augram.Core.HoldRemaps;
using Augram.Core.Mapping;
using Xunit;
using static Augram.Core.Tests.HoldRemaps.Support.Blender;
using static Augram.Core.Tests.Mapping.Support.MappingFixtures;

namespace Augram.Core.Tests.Mapping;

/// <summary>
/// Command names are unique within their parent (Joel, 2026-10-10): the hold remap a command sits under, its category
/// on Global (Joel, 2026-12-27), or an app group's ordinary commands (<see cref="CommandNames"/>, run by <see cref="MappingRules"/>); and how a command is named for the user.
/// </summary>
public sealed class CommandNamesTests
{
    [Fact]
    public void TwoOrbitsUnderTwoHoldRemapsOfOneGroupAreFine_AndSoIsAnOrdinaryOrbitBesideThem()
    {
        var space = NewSpace();
        var s = HoldRemap.For(KeyCode.S);

        var valid = MappingRules.ValidDocument(Document(NewGlobal(), BlenderWith(
            [space, s],
            Remap(space, "Orbit", HoldInput.Of(MouseButton.Left), Middle),
            Remap(s, "Orbit", HoldInput.Of(MouseButton.Left), Middle),
            NewCommand("orbit", Up))));

        Assert.Equal(3, valid.Groups[1].Commands.Count(command => MappingRules.NameComparer.Equals(command.Name, "Orbit")));
    }

    [Fact]
    public void TwoOrbitsUnderOneHoldRemapAreRefused_NamingTheParent()
    {
        var space = NewSpace();

        var twice = Refused(BlenderWith(
            [space],
            Remap(space, "Orbit", HoldInput.Of(MouseButton.Left), Middle),
            Remap(space, "ORBIT", HoldInput.Of(MouseButton.Right), Middle)));

        Assert.Equal("A command named 'Orbit' already exists under 'Space' in 'Blender'.", twice.Message);
    }

    [Fact]
    public void TwoOrdinaryOrbitsAreRefusedAsBefore()
    {
        var ordinary = Refused(BlenderWith([NewSpace()], NewCommand("Orbit", Up), NewCommand("orbit", Down)));

        Assert.Equal("A command named 'Orbit' already exists in 'Blender'.", ordinary.Message);
    }

    [Fact]
    public void ARenameIsRefusedOnlyWithinTheParent_AndSoIsAMoveIntoAHoldRemapWithTheName()
    {
        var space = NewSpace();
        var s = HoldRemap.For(KeyCode.S);
        var store = new MappingStore(Document(NewGlobal(), BlenderWith(
            [space, s],
            Remap(space, "Orbit", HoldInput.Of(MouseButton.Left), Middle),
            Remap(space, "Pan", HoldInput.Of(MouseButton.Right), Middle),
            Remap(s, "Scale", HoldInput.Of(MouseButton.Left), Middle),
            NewCommand("Close", Up))));
        var blender = store.Current.Groups[1];
        Command Named(string name) => store.Current.Groups[1].Commands.Single(command => command.Name == name);

        var underS = store.UpdateCommand(blender.Id, Named("Scale") with { Name = "Orbit" });
        var ordinary = store.UpdateCommand(blender.Id, Named("Close") with { Name = "Orbit" });
        var refused = Assert.Throws<MappingValidationException>(() => store.UpdateCommand(blender.Id, Named("Pan") with { Name = "orbit" }));

        Assert.Equal(("Orbit", (HoldRemapId?)s.Id), (underS.Name, underS.HoldRemapId));
        Assert.Equal(("Orbit", (HoldRemapId?)null), (ordinary.Name, ordinary.HoldRemapId));
        Assert.Equal("A command named 'Orbit' already exists under 'Space' in 'Blender'.", refused.Message);
        var move = Assert.Throws<MappingValidationException>(() => store.UpdateCommand(blender.Id, underS with { HoldRemapId = space.Id, Trigger = Trigger.ForInput(HoldInput.Of(MouseButton.Middle)) }));
        Assert.Equal("A command named 'Orbit' already exists under 'Space' in 'Blender'.", move.Message);
    }

    [Fact]
    public void SiblingNamesAreTheNamesOfTheCommandsWithTheSameParent()
    {
        var space = NewSpace();
        var s = HoldRemap.For(KeyCode.S);
        var orbit = Remap(space, "Orbit", HoldInput.Of(MouseButton.Left), Middle);
        var commands = new[] { orbit, Remap(space, "Pan", HoldInput.Of(MouseButton.Right), Middle), Remap(s, "Scale", HoldInput.Of(MouseButton.Left), Middle), NewCommand("Close", Up) };

        var group = BlenderWith([space, s], commands);

        Assert.Equal(["Orbit", "Pan"], CommandNames.SiblingNames(group, commands, space.Id, null));
        Assert.Equal(["Scale"], CommandNames.SiblingNames(group, commands, s.Id, null));
        Assert.Equal(["Close"], CommandNames.SiblingNames(group, commands, null, null));
        Assert.Empty(CommandNames.SiblingNames(group, commands, HoldRemapId.New(), null));
        Assert.True(CommandNames.AreSiblings(orbit, commands[1]));
        Assert.False(CommandNames.AreSiblings(orbit, commands[2]));
        Assert.False(CommandNames.AreSiblings(orbit, commands[3]));
    }

    [Fact]
    public void ACommandIsLabelledGroupHoldRemapCommand_AnOrdinaryOneGroupCommand()
    {
        var space = NewSpace();
        var blender = MappingRules.ValidDocument(Document(NewGlobal(), BlenderWith([space], Remap(space, "Orbit", HoldInput.Of(MouseButton.Left), Middle), NewCommand("Close", Up)))).Groups[1];
        var orbit = blender.Commands.Single(command => command.Name == "Orbit");
        var close = blender.Commands.Single(command => command.Name == "Close");

        Assert.Equal("Blender › Space › Orbit", CommandNames.Label(blender, orbit));
        Assert.Equal("Blender › Close", CommandNames.Label(blender, close));
        Assert.Equal("Global › Minimize", CommandNames.Label(AppGroup.EmptyGlobal, NewCommand("Minimize", Up)));
        Assert.Equal("under 'Space' in 'Blender'", CommandNames.Where(blender, orbit));
        Assert.Equal("in 'Blender'", CommandNames.Where(blender, close));
    }

    /// <summary>Plan 0007 Q9: one label everywhere; a Global command shows its category, an app command never does.</summary>
    [Fact]
    public void AGlobalCommandIsLabelledWithItsCategory_AnAppCommandWithoutOne()
    {
        var media = new CommandCategory(CategoryId.New(), "Media");
        var global = AppGroup.EmptyGlobal with { Categories = [media] };
        var general = new CommandCategory(CategoryId.New(), "General");
        var photoshop = NewGroup("Photoshop") with { Categories = [general] };

        Assert.Equal("Global › Media › Volume up", CommandNames.Label(global, NewCommand("Volume up", Up) with { CategoryId = media.Id }));
        Assert.Equal("Global › Gone", CommandNames.Label(global, NewCommand("Gone", Up) with { CategoryId = CategoryId.New() }));
        Assert.Equal("Photoshop › Brush", CommandNames.Label(photoshop, NewCommand("Brush", Up) with { CategoryId = general.Id }));
    }

    /// <summary>Joel, 2026-10-12: Uncategorized says nothing, so a Global command in it is labelled without it; another category stays.</summary>
    [Fact]
    public void AGlobalCommandInUncategorizedIsLabelledWithoutIt()
    {
        var media = new CommandCategory(CategoryId.New(), "Media");
        var global = MappingRules.ValidDocument(new MappingDocument([NewGlobal(NewCommand("Minimize", Up), NewCommand("Mute", Down).In(media)) with { Categories = [media] }], [])).Global;

        Assert.NotNull(CategoryRules.Uncategorized(global));
        Assert.Equal("Global › Minimize", CommandNames.Label(global, global.Commands.Single(command => command.Name == "Minimize")));
        Assert.Equal("Global › Media › Mute", CommandNames.Label(global, global.Commands.Single(command => command.Name == "Mute")));
    }

    /// <summary>Joel, 2026-12-27: the mouse's and the gamepad's "Alt + Tab". Triggers still clash across categories (A7).</summary>
    [Fact]
    public void OnGlobalANameIsUniqueInItsCategory_ATriggerInTheWholeGroup()
    {
        var keys = new CommandCategory(CategoryId.New(), "Keys");
        var games = new CommandCategory(CategoryId.New(), "Games");
        AppGroup Global(params Command[] commands) => NewGlobal(commands) with { Categories = [keys, games] };

        var valid = MappingRules.ValidDocument(Of(Global(NewCommand("Alt + Tab", Up).In(keys), NewCommand("Alt + Tab", Down).In(games)))).Global;
        var name = Assert.Throws<MappingValidationException>(() => MappingRules.ValidDocument(Of(Global(NewCommand("Alt + Tab", Up).In(games), NewCommand("alt + tab", Down).In(games)))));
        var trigger = Assert.Throws<MappingValidationException>(() => MappingRules.ValidDocument(Of(Global(NewCommand("Alt + Tab", Up).In(keys), NewCommand("Alt + Tab", Up).In(games)))));

        Assert.Equal(["Global › Games › Alt + Tab", "Global › Keys › Alt + Tab"], valid.Commands.Select(command => CommandNames.Label(valid, command)).Order(StringComparer.Ordinal));
        Assert.Equal("A command named 'Alt + Tab' already exists in 'Games' in 'Global'.", name.Message);
        Assert.StartsWith("'Alt + Tab' in 'Global' already uses ", trigger.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void InAnAppGroupANameIsUniqueWhateverItsCategory_ItsLabelNamesNone()
    {
        var general = new CommandCategory(CategoryId.New(), "General");

        var refused = Refused(BlenderWith([], NewCommand("Orbit", Up).In(general), NewCommand("Orbit", Down)) with { Categories = [general] });

        Assert.Equal("A command named 'Orbit' already exists in 'Blender'.", refused.Message);
    }

    [Fact]
    public void AGlobalCommandWhoseCategoryIsGoneTakesAFreeNameInUncategorized()
    {
        var stays = NewCommand("Mute", Up);
        var homeless = NewCommand("Mute", Down) with { CategoryId = CategoryId.New() };
        var uncategorized = new CommandCategory(CategoryRules.UncategorizedId, CategoryRules.UncategorizedName);

        var global = MappingRules.ValidDocument(Of(NewGlobal(homeless, stays.In(uncategorized)) with { Categories = [uncategorized] })).Global;

        Assert.Equal(("Mute", "Mute (2)"), (global.FindCommand(stays.Id)!.Name, global.FindCommand(homeless.Id)!.Name));
    }

    private static MappingDocument Of(AppGroup global) => new([global], []);

    private static AppGroup BlenderWith(HoldRemap[] holdRemaps, params Command[] commands) => NewGroup("Blender", null, commands) with { HoldRemaps = holdRemaps };

    private static MappingValidationException Refused(AppGroup group)
        => Assert.Throws<MappingValidationException>(() => MappingRules.ValidDocument(Document(NewGlobal(), group)));
}
