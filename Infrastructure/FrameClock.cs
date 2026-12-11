using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Biostar.Core;
namespace Biostar.Infrastructure;
internal sealed class FrameClock : IFrameClock, IDisposable {
    private const double SpinMs=1.0;
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private readonly CancellationToken token;
    private readonly Action<string> log;
    private NativeWaitHandle? timer;
    private WaitHandle[]? handles;
    private sealed class NativeWaitHandle : WaitHandle { public NativeWaitHandle(SafeWaitHandle h)=>SafeWaitHandle=h; }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    private static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes,string? name,uint flags,uint access);
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long due,int period,IntPtr callback,IntPtr argument,[MarshalAs(UnmanagedType.Bool)]bool resume);
    public FrameClock(CancellationToken token,Action<string> log){this.token=token;this.log=log;
        try{var h=CreateWaitableTimerExW(IntPtr.Zero,null,2,0x00100002);if(h.IsInvalid){int err=Marshal.GetLastWin32Error();h.Dispose();Log($"High-resolution timer unavailable ({err}); fallback.");}else{timer=new NativeWaitHandle(h);handles=[timer,token.WaitHandle];Log("High-resolution waitable timer enabled.");}}
        catch(Exception e){DisableTimer("Timer unavailable: "+e.Message);}
    }
    private void Log(string message){try{log(message);}catch{}}
    private void DisableTimer(string reason){timer?.Dispose();timer=null;handles=null;Log(reason+"; fallback.");}
    public double NowMs=>clock.ElapsedTicks*1000.0/Stopwatch.Frequency;
    public bool WaitUntil(double target,bool cancellable=true){
        while(true){if(cancellable&&token.IsCancellationRequested)return false;double remaining=target-NowMs;if(remaining<=0)return true;
            if(timer!=null&&remaining>SpinMs+.3){
                long due=-Math.Max(1,(long)((remaining-SpinMs)*10_000));
                if(!SetWaitableTimer(timer.SafeWaitHandle,ref due,0,IntPtr.Zero,IntPtr.Zero,false)){DisableTimer("SetWaitableTimer failed: "+Marshal.GetLastWin32Error());continue;}
                // Never wait indefinitely for a failed or unsignalled OS timer.
                int timeout=(int)Math.Clamp(Math.Ceiling(remaining)+25,1,1000);
                if(cancellable){int result=WaitHandle.WaitAny(handles!,timeout);if(result==1)return false;if(result==WaitHandle.WaitTimeout)DisableTimer("Timer wait timed out");}
                else if(!timer.WaitOne(timeout))DisableTimer("Timer wait timed out");
            }else if(timer==null&&remaining>16){int ms=(int)Math.Clamp(Math.Floor(remaining-15),1,100);if(cancellable){if(token.WaitHandle.WaitOne(ms))return false;}else Thread.Sleep(ms);}
            else {Thread.SpinWait(48);if(timer==null)Thread.Yield();}
        }
    }
    public void Dispose()=>timer?.Dispose();
}
