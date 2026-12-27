using Augram.Platform.Windows.Gamepad;
using Xunit;

namespace Augram.Platform.Windows.Tests.Gamepad;

/// <summary>Which device paths are a DualSense on a USB cable (plan 0016): by vendor and product, never another Sony pad; and which over Bluetooth.</summary>
public sealed class DualSensePathTests
{
    [Theory]
    [InlineData(@"\\?\HID#VID_054C&PID_0CE6&MI_03#8&24e85be4&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", true)]
    [InlineData(@"\\?\hid#vid_054c&pid_0ce6&mi_03#8&24e85be4&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", true)]
    [InlineData(@"\\?\HID#VID_054C&PID_0DF2&MI_03#8&1&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", true)]
    [InlineData(@"\\?\HID#VID_054C&PID_09CC&MI_03#8&1&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", false)]
    [InlineData(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c_PID&0ce6#9&1&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", false)]
    public void IsWired_TakesTheDualSensesOnUsbOnly(string path, bool expected) => Assert.Equal(expected, DualSensePath.IsWired(path));

    [Fact]
    public void Choose_TakesTheCableFirst_ThenBluetooth_AndNoOtherPad()
    {
        const string wired = @"\\?\HID#VID_054C&PID_0CE6&MI_03#8&24e85be4&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";
        const string wireless = @"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c_PID&0ce6#9&1&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";
        const string dualShock = @"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c_PID&09cc#9&1&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";

        Assert.Equal(wired, DualSensePath.Choose([dualShock, wireless, wired]));
        Assert.Equal(wireless, DualSensePath.Choose([dualShock, wireless]));
        Assert.Null(DualSensePath.Choose([dualShock]));
    }
}
