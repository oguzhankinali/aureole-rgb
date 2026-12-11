using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Biostar.Infrastructure;

internal static class Native
{
    internal const uint GenericRead = 0x80000000;
    internal const uint GenericWrite = 0x40000000;
    internal const uint FileShareReadWrite = 3;
    internal const uint OpenExisting = 3;
    internal const uint FileFlagOverlapped = 0x40000000;

    internal const byte UsbDeviceDescriptorType = 1;
    internal const uint PipeTransferTimeoutPolicy = 3;

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_Initialize(SafeFileHandle file, out IntPtr usb);

    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_Free(IntPtr usb);

    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_GetDescriptor(IntPtr usb, byte type, byte index, ushort language, [Out] byte[] buffer, uint length, out uint received);

    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_QueryInterfaceSettings(IntPtr usb, byte alternate, out InterfaceDescriptor descriptor);

    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_SetPipePolicy(IntPtr usb, byte pipe, uint policy, uint length, ref uint value);

    [DllImport("winusb.dll", SetLastError = true)]
    internal static extern bool WinUsb_ControlTransfer(IntPtr usb, SetupPacket packet, [Out] byte[] buffer, uint length, out uint received, IntPtr overlapped);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_Interface_List_SizeW")]
    internal static extern uint GetDeviceInterfaceListSize(out uint length, ref Guid interfaceClass, string? deviceId, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_Interface_ListW")]
    internal static extern uint GetDeviceInterfaceList(ref Guid interfaceClass, string? deviceId, [Out] char[] buffer, uint length, uint flags);

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct SetupPacket
    {
        public byte RequestType;
        public byte Request;
        public ushort Value;
        public ushort Index;
        public ushort Length;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct InterfaceDescriptor
    {
        public byte Length, Type, Number, Alternate, Endpoints, Class, Subclass, Protocol, StringIndex;
    }
}
