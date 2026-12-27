namespace Augram.Platform.Windows.Gamepad;

/// <summary>
/// Which HID device path is a DualSense on a USB cable (plan 0016): Sony's vendor id with the DualSense's (0CE6) or the
/// DualSense Edge's (0DF2) product id, as USB writes them (<c>VID_054C&amp;PID_0CE6</c>). A pad on Bluetooth has another form
/// (<c>VID&amp;0002054C_PID&amp;0CE6</c>) and another report, so it is left alone.
/// </summary>
internal static class DualSensePath
{
    private static readonly string[] Wired = ["VID_054C&PID_0CE6", "VID_054C&PID_0DF2"];

    public static bool IsWired(string path) => Wired.Any(id => path.Contains(id, StringComparison.OrdinalIgnoreCase));
}
