namespace Augram.Platform.Windows.Gamepad;

/// <summary>
/// Which HID device path is a DualSense, and over what (plan 0016): Sony's vendor id with the DualSense's (0CE6) or the
/// DualSense Edge's (0DF2) product id, as USB writes them (<c>VID_054C&amp;PID_0CE6</c>) or as Bluetooth does
/// (<c>VID&amp;0002054C_PID&amp;0CE6</c>). The two send different reports, so the reader must know which it has.
/// </summary>
internal static class DualSensePath
{
    private static readonly string[] Wired = ["VID_054C&PID_0CE6", "VID_054C&PID_0DF2"];

    private static readonly string[] Wireless = ["VID&0002054C_PID&0CE6", "VID&0002054C_PID&0DF2"];

    /// <summary>The pad to read among <paramref name="paths"/>: one on a cable first, since it always has its touchpad; null for none.</summary>
    public static string? Choose(IReadOnlyList<string> paths) => paths.FirstOrDefault(IsWired) ?? paths.FirstOrDefault(IsWireless);

    public static bool IsWireless(string path) => Wireless.Any(id => path.Contains(id, StringComparison.OrdinalIgnoreCase));

    public static bool IsWired(string path) => Wired.Any(id => path.Contains(id, StringComparison.OrdinalIgnoreCase));
}
