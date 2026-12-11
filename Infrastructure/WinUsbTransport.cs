using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Biostar.Infrastructure;
public sealed class WinUsbTransport : IDisposable
{
    private readonly SafeFileHandle file;
    private IntPtr usb;
    private readonly Action<string> log;
    private static readonly Guid InterfaceGuid = new("6987B675-8CBC-4BD3-A557-C627CEA223DC");
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode, EntryPoint="CM_Get_Device_Interface_List_SizeW")]
    private static extern uint ListSize(out uint length, ref Guid guid, string? device, uint flags);
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode, EntryPoint="CM_Get_Device_Interface_ListW")]
    private static extern uint List(ref Guid guid, string? device, [Out] char[] buffer, uint length, uint flags);
    private static string Discover()
    {
        var guid=InterfaceGuid;
        if(ListSize(out uint n, ref guid,null,0)!=0 || n<2 || n>65536) throw new InvalidOperationException("WinUSB interface not found.");
        var buffer=new char[(int)n];
        if(List(ref guid,null,buffer,n,0)!=0) throw new InvalidOperationException("Interface discovery failed.");
        var matches=new string(buffer).Split('\0',StringSplitOptions.RemoveEmptyEntries).Where(x=>x.Contains("vid_04fb&pid_a072&mi_00#",StringComparison.OrdinalIgnoreCase)).ToArray();
        if(matches.Length!=1) throw new InvalidOperationException("Expected exactly one matching BIOSTAR interface.");
        return matches[0];
    }
    public WinUsbTransport(Action<string> log)
    {
        this.log=log;
        file=Native.CreateFile(Discover(),0xC0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
        try {
            if(file.IsInvalid || !Native.WinUsb_Initialize(file,out usb)) throw new Win32Exception(Marshal.GetLastWin32Error());
            var d=new byte[18];
            if(!Native.WinUsb_GetDescriptor(usb,1,0,0,d,18,out uint count) || count!=18 || BitConverter.ToUInt16(d,8)!=0x04FB || BitConverter.ToUInt16(d,10)!=0xA072) throw new InvalidOperationException("USB identity mismatch.");
            if(!Native.WinUsb_QueryInterfaceSettings(usb,0,out var i) || i.Number!=0 || i.Class!=255 || i.Endpoints!=0) throw new InvalidOperationException("USB interface mismatch.");
            uint timeout=2000;
            if(!Native.WinUsb_SetPipePolicy(usb,0,3,4,ref timeout)) throw new Win32Exception(Marshal.GetLastWin32Error());
            if(Convert.ToHexString(TransferRead(0x4000,2))!="7730") throw new InvalidOperationException("Chip ID mismatch.");
        } catch { Dispose(); throw; }
    }
    private byte[] TransferRead(ushort addr, ushort length)
    {
        var data=new byte[length]; var p=new Native.Setup{Type=0xC0,Request=0x81,Index=addr,Length=length};
        if(!Native.WinUsb_ControlTransfer(usb,p,data,length,out uint got,IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error());
        if(got!=length) throw new InvalidOperationException("Short USB read.");
        log($"IN {addr:X4} {Convert.ToHexString(data)}"); return data;
    }
    public byte[] Chip() => TransferRead(0x4000,2);
    public byte[] Snapshot(ushort addr) => addr switch {
        0xB8BC or 0xBE5C or 0xC450 => TransferRead(addr,138),
        0xE020 => TransferRead(addr,64),
        0xE6D0 => TransferRead(addr,48),
        _ => throw new ArgumentException("Outside read allowlist")
    };
    public void Dispose() { if(usb!=IntPtr.Zero){Native.WinUsb_Free(usb);usb=IntPtr.Zero;} file.Dispose(); }
}
