using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace Biostar.Infrastructure;
internal static class Native
{
    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_Initialize(SafeFileHandle file, out IntPtr usb);
    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_Free(IntPtr usb);
    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_GetDescriptor(IntPtr usb, byte type, byte index, ushort language, [Out] byte[] buffer, uint length, out uint received);
    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_QueryInterfaceSettings(IntPtr usb, byte alternate, out Interface descriptor);
    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_SetPipePolicy(IntPtr usb, byte pipe, uint policy, uint length, ref uint value);
    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_ControlTransfer(IntPtr usb, Setup packet, [Out] byte[] buffer, uint length, out uint received, IntPtr overlapped);
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct Setup { public byte Type, Request; public ushort Value, Index, Length; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct Interface { public byte Length, Type, Number, Alternate, Endpoints, Class, Subclass, Protocol, StringIndex; }
}
