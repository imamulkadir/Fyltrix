using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Fyltrix.Core.Search;

/// <summary>Whether a folder is on a drive inside the computer. Windows doesn't report changes reliably for network drives, and an
/// external disk that is being watched can't be removed safely; many of those call themselves fixed drives.</summary>
internal static class BuiltInDrive
{
    internal static bool Has(string folder)
    {
        try
        {
            if (Path.GetPathRoot(folder) is not { Length: 3 } drive || new DriveInfo(drive).DriveType != DriveType.Fixed) return false;
            return BusOf(drive) is not (Usb or FireWire or Sd or Mmc);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    private const int FireWire = 4, Usb = 7, Sd = 12, Mmc = 13;

    /// <summary>How the drive is connected, or 0 when Windows can't say (drives made of several disks).</summary>
    internal static int BusOf(string drive)
    {
        using var volume = CreateFile($@"\\.\{drive[0]}:", 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); // asks only; no access to the data
        if (volume.IsInvalid) return 0;
        var query = new byte[12]; // StorageDeviceProperty, PropertyStandardQuery
        var answer = new byte[1024];
        const int busType = 28; // in STORAGE_DEVICE_DESCRIPTOR
        return DeviceIoControl(volume, 0x2D1400, query, query.Length, answer, answer.Length, out int got, IntPtr.Zero) && got >= busType + 4 ? BitConverter.ToInt32(answer, busType) : 0;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int returned, IntPtr overlapped);
}
