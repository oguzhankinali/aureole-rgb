namespace Biostar.Core;
public interface ILampDevice {void SetFeature(byte[] report);string Snapshot();}
public interface IFrameClock {double NowMs{get;}bool WaitUntil(double target,bool cancellable=true);}
public sealed record FramePreview(Rgb[] Colors, Layout Layout, Effect Effect, double Fps,double P95Gap,double MaxGap,double MeanWork,int Reports);
public sealed class PreflightException(string message):Exception(message) {}
public sealed class SessionFailedException(string message,Exception? inner,bool restored,string? restoreError):Exception(message,inner){public bool Restored{get;}=restored;public string? RestoreError{get;}=restoreError;}
public sealed class SessionEngine(Action<string> log){
    private void Log(string s){try{log(s);}catch{}}
    public void Run(ILampDevice dev,IFrameClock clock,Func<Settings> get,CancellationToken stop,Action<string> status,Action<FramePreview> preview){
        var baseline=dev.Snapshot();Log("Baseline "+baseline);
        if(!baseline.StartsWith("E021=02 E051=01 E6F2=00",StringComparison.Ordinal))throw new PreflightException("Restore BIOS breathing first.");
        Profile.ValidateSettings(get());stop.ThrowIfCancellationRequested();
        var p=new byte[LampPackets.Size];Exception? failure=null;string? restoreError=null;bool restored=false;
        try{LampPackets.Auto(p,false);dev.SetFeature(p);clock.WaitUntil(clock.NowMs+100,false);status("Running — software lighting");Frames(dev,clock,get,stop,preview);}
        catch(Exception e){failure=e;Log("Run failed "+e);}
        finally{try{LampPackets.Auto(p,true);dev.SetFeature(p);clock.WaitUntil(clock.NowMs+150,false);var after=dev.Snapshot();restored=after==baseline;Log("Restoration "+after);if(!restored)restoreError="Register baseline differs: "+after;}catch(Exception e){restoreError=e.ToString();Log("Restore failed "+e);}}
        if(failure!=null||!restored)throw new SessionFailedException(failure?.Message??restoreError??"Restore not verified",failure,restored,restoreError);
        status("Stopped — register baseline restored. Check physical lighting.");
    }
    private void Frames(ILampDevice dev,IFrameClock clock,Func<Settings> get,CancellationToken stop,Action<FramePreview> preview){
        byte[] p=new byte[51];var frame=new Rgb[220];var ids=Profile.TransmitIds();var anim=new AnimationClock();
        int[] order=[];Settings? previous=null;Effect? lastMode=null;Rgb? lastStatic=null;double lastCommit=clock.NowMs-1000,lastStaticSent=-1e9,lead=8,lastTick=clock.NowMs,window=lastTick;int frames=0,reports=0;double work=0;var gaps=new List<double>(32);bool firstPreview=true;
        while(!stop.IsCancellationRequested){
            var s=get();if(!ReferenceEquals(previous,s)){Profile.ValidateSettings(s);order=Profile.ActiveOrder(s);previous=s;}
            double period=1000.0/s.Fps;bool uniform=s.Effect==Effect.Static;
            double wake=uniform?lastCommit+period:lastCommit+period-lead;
            if(!clock.WaitUntil(wake)||stop.IsCancellationRequested)break;
            double now=clock.NowMs;anim.Advance((now-lastTick)/1000,s);lastTick=now;
            Renderer.Render(frame,s,anim.Phase,order);
            if(uniform&&lastMode==Effect.Static&&frame[0]==lastStatic&&now-lastStaticSent<1000){
                if(firstPreview||now-window>=500){Publish();}if(!clock.WaitUntil(now+20))break;continue;
            }
            double start=clock.NowMs,frameWork=0;
            void Transfer(){double t=clock.NowMs;dev.SetFeature(p);frameWork+=clock.NowMs-t;reports++;}
            void Commit(){clock.WaitUntil(lastCommit+period,false);double stamp=clock.NowMs;double gap=stamp-lastCommit;Transfer();if(lastMode.HasValue&&lastMode!=Effect.Static&&!uniform)gaps.Add(gap);lastCommit=stamp;}
            if(uniform){LampPackets.Range(p,0,219,frame[0],true);Commit();lastStatic=frame[0];lastStaticSent=lastCommit;}
            else{
                // Initial black uses the verified legacy clear. Mixed staging is new; optional separate-clear fallback.
                if(lastMode is null||(lastMode==Effect.Static&&s.SeparateClear)){LampPackets.Range(p,0,219,default,true);Commit();}
                else if(lastMode==Effect.Static){LampPackets.Range(p,0,219,default,false);Transfer();}
                for(int offset=0;offset<ids.Length;offset+=8){bool last=offset+8==ids.Length;LampPackets.Multi(p,ids.AsSpan(offset,8),frame,last);if(last){lead=Math.Clamp(.9*lead+.1*(clock.NowMs-start+.5),1,period-4);Commit();}else Transfer();}
            }
            lastMode=s.Effect;frames++;work+=frameWork;
            if(firstPreview||clock.NowMs-window>=500)Publish();
            void Publish(){double elapsed=Math.Max(1,clock.NowMs-window);var sorted=gaps.Order().ToArray();double p95=sorted.Length==0?0:sorted[(int)Math.Ceiling(sorted.Length*.95)-1];double max=sorted.Length==0?0:sorted[^1];var data=new FramePreview(order.Select(i=>frame[i]).ToArray(),s.Layout,s.Effect,firstPreview?0:frames*1000/elapsed,p95,max,frames==0?0:work/frames,reports);preview(data);window=clock.NowMs;frames=0;reports=0;work=0;gaps.Clear();firstPreview=false;}
        }
    }
}
