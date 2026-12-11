namespace Biostar.Core;
public readonly record struct Rgb(byte R, byte G, byte B);
public enum Effect { Rainbow=1, Meteor, Scanner, Chase, Aurora, Static, Breathing }
public enum Layout { Ring20, Legacy24 }
public sealed record Settings(Effect Effect=Effect.Aurora,int Speed=4,int Brightness=80,string Hex="55C9EF",int Fps=50,bool Reverse=false,int[]? Order=null,bool CustomColors=false,string SecondaryHex="C296FF",Layout Layout=Layout.Ring20,int[]? LegacyOrder=null,int MeteorCount=2,bool HueBlend=false,bool SeparateClear=false,int SchemaVersion=3);
public static class Profile {
    private static readonly int[] legacy=[0,1,2,22,66,67,74,78,87,96,105,106,114,122,130,138,146,154,162,170,178,186,194,202];
    private static readonly int[] ring=[22,0,1,67,78,87,96,105,114,122,130,138,146,154,162,170,178,186,194,202];
    public const int LampCount=220;
    public static int[] DefaultOrder(Layout layout=Layout.Ring20) => (int[])(layout switch {Layout.Ring20=>ring,Layout.Legacy24=>legacy,_=>throw new ArgumentException("Unknown profile")}).Clone();
    public static int[] Validate(int[]? order,Layout layout=Layout.Ring20) {var ids=DefaultOrder(layout);var a=order??ids;if(a.Length!=ids.Length||!a.Order().SequenceEqual(ids.Order()))throw new ArgumentException($"Order must contain all {ids.Length} profile IDs exactly once.");return (int[])a.Clone();}
    public static int[] ActiveOrder(Settings s)=>Validate(s.Layout==Layout.Ring20?s.Order:s.LegacyOrder,s.Layout);
    // Retain exactly the original three groups of eight on the wire, regardless of slot order.
    public static int[] TransmitIds()=>DefaultOrder(Layout.Legacy24);
    public static void ValidateSettings(Settings s){if(!Enum.IsDefined(s.Effect)||!Enum.IsDefined(s.Layout)||s.Speed is <1 or >5||s.Brightness is <0 or >100||s.Fps is not (30 or 50)||s.MeteorCount is not (1 or 2)||s.SchemaVersion!=3)throw new ArgumentException("Invalid settings.");Parse(s.Hex);Parse(s.SecondaryHex);Validate(s.Order);Validate(s.LegacyOrder,Layout.Legacy24);}
    public static Rgb Parse(string hex){hex=hex.Trim().TrimStart('#');if(hex.Length!=6)throw new ArgumentException("Use RRGGBB hex color.");var a=Convert.FromHexString(hex);return new(a[0],a[1],a[2]);}
    public static string NormalizeHex(string hex){var c=Parse(hex);return $"{c.R:X2}{c.G:X2}{c.B:X2}";}
    public static Settings MigrateV12(Settings s){var oldOrder=Validate(s.Order,Layout.Legacy24);var result=s with {Layout=Layout.Ring20,Order=null,LegacyOrder=oldOrder,SchemaVersion=3};ValidateSettings(result);return result;}
}
public static class OutputColor {
    // Numerical per-lamp guard, not an electrical power rating.
    public const int ChannelBudget=288;
    public static Rgb Scale(double r,double g,double b,double level){
        r=Math.Clamp(r,0,1)*255;g=Math.Clamp(g,0,1)*255;b=Math.Clamp(b,0,1)*255;
        double f=Math.Min(1,ChannelBudget/Math.Max(1,r+g+b))*Math.Clamp(level,0,1);
        return new((byte)Math.Floor(r*f+1e-9),(byte)Math.Floor(g*f+1e-9),(byte)Math.Floor(b*f+1e-9));
    }
    public static bool Allowed(Rgb c)=>c.R+c.G+c.B<=ChannelBudget;
}
public sealed class AnimationClock {
    public double Phase {get;private set;}
    private Settings? previous;
    public static double Rate(Settings s)=>(s.Effect==Effect.Breathing ? .6+.45*s.Speed : .45+.19*s.Speed)*(s.Reverse&&s.Effect is not (Effect.Static or Effect.Breathing)?-1:1);
    public void Advance(double dt,Settings s){if(previous is null||previous.Effect!=s.Effect)Phase=0;else Phase+=Math.Max(0,dt)*Rate(previous);previous=s;}
}
public static class Renderer {
    private static readonly int[] legacy=Profile.DefaultOrder(Layout.Legacy24);
    public static void Render(Rgb[] frame,Settings s,double phase,int[] order){
        Array.Clear(frame);
        if(s.Effect is Effect.Static or Effect.Breathing){var c=Profile.Parse(s.Hex);double env=s.Effect==Effect.Static?1:.015+.985*Math.Pow(.5-.5*Math.Cos(phase),2.2);var rgb=OutputColor.Scale(c.R/255.0,c.G/255.0,c.B/255.0,s.Brightness/100.0*env);
            if(s.Effect==Effect.Static)Array.Fill(frame,rgb);else foreach(int id in order)frame[id]=rgb;return;}
        Rgb? primary=s.CustomColors?Profile.Parse(s.Hex):null, secondary=s.CustomColors?Profile.Parse(s.SecondaryHex):null;
        for(int i=0;i<order.Length;i++){double x=s.Layout==Layout.Legacy24?(legacy[i]+.5)/220:(i+.5)/order.Length;frame[order[i]]=SmoothEffects.Sample(s.Effect,x,phase,s.Brightness,primary,secondary,s.MeteorCount,s.HueBlend);}
    }
}
public interface ILightingSession {void Run(Func<Settings> settings,CancellationToken stop,Action<string> status,Action<FramePreview> preview);}
