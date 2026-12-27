using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Augram.Platform.Windows.Interop;

/// <summary>What <c>Gamepad/DualSenseSource</c> needs (plan 0016): the HID devices present, one opened to read, and the one request a wireless pad gets.</summary>
internal static partial class NativeMethods
{
    public const uint CmGetDeviceInterfaceListPresent = 0;
    public const uint GenericRead = 0x80000000;
    public const uint FileShareReadWrite = 0x00000003;
    public const uint OpenExisting = 3;
    public const uint FileFlagOverlapped = 0x40000000;

    /// <summary><c>GUID_DEVINTERFACE_HID</c>.</summary>
    public static readonly Guid HidInterface = new("4d1e55b2-f16f-11cf-88cb-001111000030");

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_List_SizeW")]
    public static partial int CmGetDeviceInterfaceListSize(out uint length, in Guid interfaceClass, nint deviceId, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_ListW")]
    public static partial int CmGetDeviceInterfaceList(in Guid interfaceClass, nint deviceId, [Out] char[] buffer, uint length, uint flags);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    public static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    /// <summary>Reads a feature report into <paramref name="report"/>, whose first byte names it. On a handle opened without <see cref="FileFlagOverlapped"/>.</summary>
    [LibraryImport("hid.dll", EntryPoint = "HidD_GetFeature", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool HidGetFeature(SafeFileHandle device, [In, Out] byte[] report, int length);
}
