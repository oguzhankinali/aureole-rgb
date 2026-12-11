using Biostar.Core;
using HidSharp;
using System.Buffers.Binary;
namespace Biostar.Infrastructure;
public sealed class LampSession(Action<string> log):ILightingSession {
    private sealed class Device(HidStream hid,WinUsbTransport bus):ILampDevice {
        public void SetFeature(byte[] report)=>hid.SetFeature(report);
        public string Snapshot(){var a=bus.Snapshot(0xE020);var b=bus.Snapshot(0xE6D0);return $"E021={a[1]:X2} E051={a[49]:X2} E6F2={b[34]:X2} RGB={Convert.ToHexString(b.AsSpan(36,3))}";}
    }
    public void Run(Func<Settings> settings,CancellationToken stop,Action<string> status,Action<FramePreview> preview){
        using var mutex=new Mutex(false,"Local\\BiostarRgbStudio_04FB_A072");bool owned=false;
        try{
            try{owned=mutex.WaitOne(0);}catch(AbandonedMutexException){owned=true;}
            if(!owned)throw new PreflightException("Another Studio session is active.");
            stop.ThrowIfCancellationRequested();
            var devices=DeviceList.Local.GetHidDevices(0x04FB,0xA072).Where(d=>d.DevicePath.Contains("mi_02",StringComparison.OrdinalIgnoreCase)&&d.GetMaxFeatureReportLength()==51).ToArray();
            if(devices.Length!=1)throw new PreflightException("MI_02 mismatch.");
            using var bus=new WinUsbTransport(log);using var hid=devices[0].Open();byte[] p=new byte[51];p[0]=1;hid.GetFeature(p);
            if(p[0]!=1||BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(1,2))!=220||BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(19,4))!=20000)throw new PreflightException("Unexpected LampArray descriptor.");
            using var clock=new FrameClock(stop,log);
            new SessionEngine(log).Run(new Device(hid,bus),clock,settings,stop,status,preview);
        }finally{if(owned)mutex.ReleaseMutex();}
    }
}
