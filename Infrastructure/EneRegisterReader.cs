using System.ComponentModel;
using System.Runtime.InteropServices;
using Biostar.Core.Devices;
using Microsoft.Win32.SafeHandles;

namespace Biostar.Infrastructure;

/// <summary>
/// Read-only access to the ENE 6K7732 register space over its WinUSB interface (MI_00).
/// Only an allowlist of register blocks can be read; this class never writes.
/// </summary>
public sealed class EneRegisterReader : IDisposable
{
    public const ushort ModeBlock = 0xE020;
    public const ushort ColorBlock = 0xE6D0;

    private const ushort ChipIdRegister = 0x4000;
    private const string ExpectedChipId = "7730";
    private const byte VendorReadRequestType = 0xC0;
    private const byte VendorReadRequest = 0x81;
    private const uint ReadTimeoutMs = 2000;
    private static readonly Guid InterfaceGuid = new("6987B675-8CBC-4BD3-A557-C627CEA223DC");

    private static readonly Dictionary<ushort, ushort> AllowedBlocks = new()
    {
        [ModeBlock] = 64,
        [ColorBlock] = 48
    };

    private readonly SafeFileHandle file;
    private readonly Action<string> log;
    private IntPtr usb;

    public EneRegisterReader(DeviceProfile profile, Action<string> log)
    {
        this.log = log;
        file = Native.CreateFile(FindInterfacePath(profile), Native.GenericRead | Native.GenericWrite,
            Native.FileShareReadWrite, IntPtr.Zero, Native.OpenExisting, Native.FileFlagOverlapped, IntPtr.Zero);
        try
        {
            if (file.IsInvalid || !Native.WinUsb_Initialize(file, out usb))
                throw new Win32Exception(Marshal.GetLastWin32Error());

            VerifyIdentity(profile);
            uint timeout = ReadTimeoutMs;
            if (!Native.WinUsb_SetPipePolicy(usb, 0, Native.PipeTransferTimeoutPolicy, sizeof(uint), ref timeout))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            if (Convert.ToHexString(Read(ChipIdRegister, 2)) != ExpectedChipId)
                throw new InvalidOperationException("Chip ID mismatch.");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public byte[] ReadBlock(ushort address) =>
        AllowedBlocks.TryGetValue(address, out ushort length)
            ? Read(address, length)
            : throw new ArgumentException($"Register block {address:X4} is outside the read allowlist.");

    public void Dispose()
    {
        if (usb != IntPtr.Zero)
        {
            Native.WinUsb_Free(usb);
            usb = IntPtr.Zero;
        }
        file.Dispose();
    }

    private static string FindInterfacePath(DeviceProfile profile)
    {
        var guid = InterfaceGuid;
        if (Native.GetDeviceInterfaceListSize(out uint size, ref guid, null, 0) != 0 || size < 2 || size > 65536)
            throw new InvalidOperationException("WinUSB interface not found.");

        var buffer = new char[(int)size];
        if (Native.GetDeviceInterfaceList(ref guid, null, buffer, size, 0) != 0)
            throw new InvalidOperationException("Interface discovery failed.");

        string tag = $"vid_{profile.VendorId:x4}&pid_{profile.ProductId:x4}&mi_00#";
        var matches = new string(buffer)
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(path => path.Contains(tag, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        return matches.Length == 1
            ? matches[0]
            : throw new InvalidOperationException($"Expected exactly one {profile.DisplayName} register interface, found {matches.Length}.");
    }

    private void VerifyIdentity(DeviceProfile profile)
    {
        var descriptor = new byte[18];
        bool ok = Native.WinUsb_GetDescriptor(usb, Native.UsbDeviceDescriptorType, 0, 0, descriptor, 18, out uint count)
            && count == 18
            && BitConverter.ToUInt16(descriptor, 8) == profile.VendorId
            && BitConverter.ToUInt16(descriptor, 10) == profile.ProductId;
        if (!ok) throw new InvalidOperationException("USB identity mismatch.");

        if (!Native.WinUsb_QueryInterfaceSettings(usb, 0, out var settings)
            || settings.Number != 0 || settings.Class != 0xFF || settings.Endpoints != 0)
            throw new InvalidOperationException("USB interface mismatch.");
    }

    private byte[] Read(ushort address, ushort length)
    {
        var data = new byte[length];
        var setup = new Native.SetupPacket
        {
            RequestType = VendorReadRequestType,
            Request = VendorReadRequest,
            Index = address,
            Length = length
        };

        if (!Native.WinUsb_ControlTransfer(usb, setup, data, length, out uint received, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if (received != length) throw new InvalidOperationException("Short USB read.");

        log($"IN {address:X4} {Convert.ToHexString(data)}");
        return data;
    }
}
