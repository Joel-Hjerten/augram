namespace Augram.Core.Steps.MediaKey;

/// <summary>Taps one media or volume key (F5). The same key means the same thing on every platform, so there is nothing to convert (F8).</summary>
public sealed record MediaKeyStep(MediaKeyKind Key) : IStep
{
    public IStepType Type => MediaKeyStepType.Instance;

    /// <summary>How long the key stays down, in milliseconds (<see cref="KeyHold"/>); <see cref="KeyHold.None"/>, the default, releases it at once.</summary>
    public int HoldMs { get; init; }

    public string Summary => KeyHold.Summary(KeyName, HoldMs);

    private string KeyName => Key switch
    {
        MediaKeyKind.VolumeUp => "Volume up",
        MediaKeyKind.VolumeDown => "Volume down",
        MediaKeyKind.VolumeMute => "Mute",
        MediaKeyKind.PlayPause => "Play/pause",
        MediaKeyKind.NextTrack => "Next track",
        MediaKeyKind.PreviousTrack => "Previous track",
        MediaKeyKind.Stop => "Stop",
        _ => Key.ToString(),
    };
}
