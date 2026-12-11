using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Media;
using System.Text.Json;
using System.IO;
using Biostar.Core;
using Biostar.Infrastructure;
namespace Biostar.Studio;
public sealed class MainViewModel:INotifyPropertyChanged {
    private Settings settings=new();private CancellationTokenSource? stop;private string status="Ready — hardware is not connected",fps="—",orderText="";private bool consent,busy;
    private readonly string directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BiostarRgbStudioV13");
    private readonly System.Windows.Threading.Dispatcher dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher;
    private Task? running;
    public MainViewModel(){Start=new Command(Run,()=>!Busy&&Consent);Stop=new Command(()=>stop?.Cancel(),()=>Busy);Save=new Command(SaveSettings,()=>true);ApplyOrder=new Command(SetOrder,()=>true);ResetOrder=new Command(ResetLedOrder,()=>true);
        try{var path=Path.Combine(directory,"settings.json");if(File.Exists(path)){var s=JsonSerializer.Deserialize<Settings>(File.ReadAllText(path))??throw new InvalidDataException("Empty settings");Profile.ValidateSettings(s);settings=s;}
            else{var old=Path.Combine(Path.GetDirectoryName(directory)!,"BiostarRgbStudioV12","settings.json");if(File.Exists(old)){var s=JsonSerializer.Deserialize<Settings>(File.ReadAllText(old))??throw new InvalidDataException("Empty v1.2 settings");settings=Profile.MigrateV12(s);status="v1.2 settings imported; old LED order retained in Legacy24.";}}}
        catch(Exception e){status="Settings not loaded: "+e.Message;}
        orderText=string.Join(", ",Profile.ActiveOrder(settings));ResizePreview();
    }
    public Effect[] Effects{get;}=Enum.GetValues<Effect>();public int[] Rates{get;}=[30,50];public int[] MeteorCounts{get;}=[1,2];
    public Effect Mode{get=>settings.Effect;set{if(Enum.IsDefined(value))Update(settings with{Effect=value});}}
    public int Speed{get=>settings.Speed;set=>Update(settings with{Speed=Math.Clamp(value,1,5)});}
    public int Brightness{get=>settings.Brightness;set=>Update(settings with{Brightness=Math.Clamp(value,0,100)});}
    public int Fps{get=>settings.Fps;set{if(value is 30 or 50)Update(settings with{Fps=value});}}
    public int MeteorCount{get=>settings.MeteorCount;set{if(value is 1 or 2)Update(settings with{MeteorCount=value});}}
    public bool SeparateClear{get=>settings.SeparateClear;set=>Update(settings with{SeparateClear=value});}
    public bool HueBlend{get=>settings.HueBlend;set=>Update(settings with{HueBlend=value});}
    public bool Reverse{get=>settings.Reverse;set=>Update(settings with{Reverse=value});}
    public bool CustomColors{get=>settings.CustomColors;set=>Update(settings with{CustomColors=value});}
    public bool LegacyLayout{get=>settings.Layout==Layout.Legacy24;set{var layout=value?Layout.Legacy24:Layout.Ring20;if(layout==settings.Layout)return;Update(settings with{Layout=layout});OrderText=string.Join(", ",Profile.ActiveOrder(settings));ResizePreview();Notify(nameof(ProfileDescription));}}
    public string ProfileDescription=>LegacyLayout?"24-slot legacy geometry • LampArray • 50 FPS target":"20-slot optical profile • 3 × 8 HID packets • 50 FPS target";
    public string Hex{get=>settings.Hex;set=>SetHex(value,false);}
    public string SecondaryHex{get=>settings.SecondaryHex;set=>SetHex(value,true);}
    private void SetHex(string value,bool secondary){string property=secondary?nameof(SecondaryHex):nameof(Hex);try{var hex=Profile.NormalizeHex(value);Update(secondary?settings with{SecondaryHex=hex,CustomColors=true}:settings with{Hex=hex,CustomColors=true},property);Notify(nameof(CustomColors));}
        catch(Exception){Status="Use six valid hex digits (RRGGBB).";}dispatcher.InvokeAsync(()=>Notify(property));}
    public string OrderText{get=>orderText;set{orderText=value;Notify();}}
    public bool Consent{get=>consent;set{consent=value;Notify();if(!value)stop?.Cancel();Refresh();}}
    public bool Busy{get=>busy;private set{busy=value;Notify();Refresh();}}
    public string Status{get=>status;private set{status=value;Notify();}}
    public string FrameRate{get=>fps;private set{fps=value;Notify();}}
    public System.Collections.ObjectModel.ObservableCollection<Brush> Lamps{get;}=new();
    public ICommand Start{get;}public ICommand Stop{get;}public ICommand Save{get;}public ICommand ApplyOrder{get;}public ICommand ResetOrder{get;}
    private void ResizePreview(){int n=Profile.DefaultOrder(settings.Layout).Length;Lamps.Clear();for(int i=0;i<n;i++)Lamps.Add(new SolidColorBrush(Colors.DimGray));}
    private void Update(Settings s,[CallerMemberName]string? property=null){if(s==settings)return;Profile.ValidateSettings(s);Volatile.Write(ref settings,s);if(property!=null)Notify(property);}
    private void SetOrder(){try{var a=OrderText.Split(',',StringSplitOptions.TrimEntries).Select(int.Parse).ToArray();a=Profile.Validate(a,settings.Layout);if(!a.SequenceEqual(Profile.ActiveOrder(settings)))Update(LegacyLayout?settings with{LegacyOrder=a}:settings with{Order=a},nameof(OrderText));OrderText=string.Join(", ",a);Status="LED order applied.";}catch(Exception e){Status=e.Message;}}
    private void ResetLedOrder(){OrderText=string.Join(", ",Profile.DefaultOrder(settings.Layout));SetOrder();}
    private void SaveSettings(){string? tmp=null;try{Directory.CreateDirectory(directory);var path=Path.Combine(directory,"settings.json");tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";File.WriteAllText(tmp,JsonSerializer.Serialize(settings,new JsonSerializerOptions{WriteIndented=true}));File.Move(tmp,path,true);Status="Settings saved.";}catch(Exception e){Status=e.Message;}finally{if(tmp!=null)try{File.Delete(tmp);}catch{}}}
    private void Run(){if(Busy||!Consent)return;Busy=true;Status="Checking device...";stop=new();running=RunAsync(stop.Token);}
    private void ErrorLog(string s){try{Directory.CreateDirectory(directory);File.AppendAllText(Path.Combine(directory,"errors.log"),$"{DateTimeOffset.Now:O} {s}\n");}catch{}}
    private async Task RunAsync(CancellationToken token){
        try{Directory.CreateDirectory(directory);string path=Path.Combine(directory,"session-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".log");void Log(string s){try{File.AppendAllText(path,$"{DateTimeOffset.Now:O} {s}\n");}catch{}}
            var lastLog=DateTime.UtcNow.AddSeconds(-3);Effect? lastLoggedEffect=null;
            await Task.Factory.StartNew(()=>new LampSession(Log).Run(()=>Volatile.Read(ref settings),token,s=>{_ = dispatcher.InvokeAsync(()=>Status=s);},p=>{_ = dispatcher.InvokeAsync(()=>{
                if(!Busy||p.Layout!=settings.Layout||p.Effect!=settings.Effect||p.Colors.Length!=Lamps.Count)return;
                for(int i=0;i<p.Colors.Length;i++){var c=p.Colors[i];((SolidColorBrush)Lamps[i]).Color=Color.FromRgb(c.R,c.G,c.B);}
                FrameRate=p.Effect==Effect.Static?"Static · color held":p.Fps==0?"Starting…":$"{p.Fps:F1} FPS · p95 {p.P95Gap:F2} ms";
            });if(p.Effect!=Effect.Static&&p.Fps>0&&(p.Effect!=lastLoggedEffect||(DateTime.UtcNow-lastLog).TotalSeconds>=2)){lastLog=DateTime.UtcNow;lastLoggedEffect=p.Effect;Log($"{p.Effect} {p.Fps:F2} FPS; p95 gap={p.P95Gap:F2}ms; max gap={p.MaxGap:F2}ms; mean USB/frame={p.MeanWork:F2}ms; reports={p.Reports}");}}),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        }catch(OperationCanceledException){Status="Stopped before hardware activation.";}
        catch(SessionFailedException e){ErrorLog(e+"\nRestore: "+e.RestoreError);Status=e.Restored?"Stopped: "+e.Message:"RESTORE NOT VERIFIED — check lighting; use Recovery if needed.";}
        catch(Exception e){ErrorLog(e.ToString());Status="Could not start / session ended: "+e.Message+". Check lighting; retry after resolving.";}
        finally{stop?.Dispose();stop=null;Busy=false;FrameRate="—";foreach(var lamp in Lamps)((SolidColorBrush)lamp).Color=Colors.DimGray;}
    }
    public async Task<bool> Shutdown(){stop?.Cancel();var task=running;if(task==null)return true;if(await Task.WhenAny(task,Task.Delay(5000))==task){await task;return true;}ErrorLog("Shutdown timeout: native operation not finished; restoration not confirmed.");return false;}
    public event PropertyChangedEventHandler? PropertyChanged;private void Notify([CallerMemberName]string? name=null)=>PropertyChanged?.Invoke(this,new(name));private void Refresh()=>CommandManager.InvalidateRequerySuggested();
    private sealed class Command(Action action,Func<bool> enabled):ICommand{public bool CanExecute(object? p)=>enabled();public void Execute(object? p)=>action();public event EventHandler? CanExecuteChanged{add=>CommandManager.RequerySuggested+=value;remove=>CommandManager.RequerySuggested-=value;}}
}
