using System.Collections.Frozen;
using Augram.Core.Abstractions;
using Augram.Core.Mapping;

namespace Augram.Core.Gamepad;

/// <summary>
/// Which gamepad triggers some command could fire on (plan 0016 decision 6). None: the pad is not even opened. Otherwise only
/// these reach the resolver, so the hundreds of presses of a game are neither resolved nor logged.
/// </summary>
public static class GamepadBindings
{
    /// <summary>The triggers of every active command used on <paramref name="platform"/>, whichever app group it is in.</summary>
    public static IReadOnlySet<Trigger.GamepadTrigger> Of(MappingDocument mapping, HostPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        return mapping.Groups
            .Where(group => group.IsActive && group.IsUsedOn(platform))
            .SelectMany(group => group.ActiveCommandsOn(platform))
            .Select(pair => pair.Trigger)
            .OfType<Trigger.GamepadTrigger>()
            .ToFrozenSet();
    }
}
