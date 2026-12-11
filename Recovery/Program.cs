using Biostar.Infrastructure;
using HidSharp;
using System.Buffers.Binary;
using var mutex=new Mutex(false,"Local\\BiostarRgbStudio_04FB_A072");
bool owned=false;
try {
 try{owned=mutex.WaitOne(0);}catch(AbandonedMutexException){owned=true;}
 if(!owned)throw new InvalidOperationException("Close Studio first.");
 var devices=DeviceList.Local.GetHidDevices(0x04FB,0xA072).Where(d=>d.DevicePath.Contains("mi_02",StringComparison.OrdinalIgnoreCase)&&d.GetMaxFeatureReportLength()==51).ToArray();
 if(devices.Length!=1)throw new InvalidOperationException("MI_02 mismatch.");
 using var bus=new WinUsbTransport(Console.WriteLine);using var hid=devices[0].Open();
 var p=new byte[51];p[0]=1;hid.GetFeature(p);
 if(p[0]!=1||BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(1,2))!=220||BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(19,4))!=20000)throw new InvalidOperationException("Unexpected LampArray descriptor.");
 string Snap(){var a=bus.Snapshot(0xE020);var b=bus.Snapshot(0xE6D0);return $"E021={a[1]:X2} E051={a[49]:X2} E6F2={b[34]:X2} RGB={Convert.ToHexString(b.AsSpan(36,3))}";}
 Console.WriteLine("Before: "+Snap());Console.WriteLine("Close all RGB apps, Dynamic Lighting off. Type RESTORE to request autonomous mode:");
 if(Console.ReadLine()!="RESTORE")return;
 Array.Clear(p);p[0]=6;p[1]=1;hid.SetFeature(p);Thread.Sleep(200);
 var after=Snap();Console.WriteLine("After: "+after);
 Console.WriteLine(after.StartsWith("E021=02 E051=01 E6F2=00")?"Breathing register mode restored. Check physical lighting.":"Expected breathing registers not restored. Set breathing in BIOS.");
}catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}finally{if(owned)mutex.ReleaseMutex();}
