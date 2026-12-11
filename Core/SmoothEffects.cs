namespace Biostar.Core;
// Original palette and wave implementation. No third-party code copied.
public static class SmoothEffects {
    private static readonly (double R,double G,double B)[] Rainbow=[(1,0,0),(1,.75,0),(0,1,0),(0,1,1),(0,0,1),(.8,0,1)];
    private static readonly (double R,double G,double B)[] Aurora=[(0,.15,.12),(0,1,.4),(0,.65,1),(.38,.03,1),(.7,.03,.45),(0,.35,.25)];
    public static double Wrap(double x){double v=x-Math.Floor(x);return v>=1?0:v;}
    public static double Dist(double a,double b)=>Math.Abs(Wrap(a-b+.5)-.5);
    public static double Smooth(double x){x=Math.Clamp(x,0,1);return x*x*(3-2*x);}
    private static (double R,double G,double B) U(Rgb c)=>(c.R/255.0,c.G/255.0,c.B/255.0);
    private static (double R,double G,double B) Mix((double R,double G,double B) a,(double R,double G,double B) b,double f)=>(a.R+(b.R-a.R)*f,a.G+(b.G-a.G)*f,a.B+(b.B-a.B)*f);
    private static (double H,double S,double V) Hsv((double R,double G,double B) c){double max=Math.Max(c.R,Math.Max(c.G,c.B)),min=Math.Min(c.R,Math.Min(c.G,c.B)),d=max-min;double h=d==0?0:max==c.R?(c.G-c.B)/d:max==c.G?(c.B-c.R)/d+2:(c.R-c.G)/d+4;return(Wrap(h/6),max==0?0:d/max,max);}
    private static (double R,double G,double B) FromHsv(double h,double s,double v){double a=Wrap(h)*6;int i=(int)a;double f=a-i,p=v*(1-s),q=v*(1-s*f),t=v*(1-s*(1-f));return i switch{0=>(v,t,p),1=>(q,v,p),2=>(p,v,t),3=>(p,q,v),4=>(t,p,v),_=>(v,p,q)};}
    private static (double R,double G,double B) HueMix((double R,double G,double B) a,(double R,double G,double B) b,double f){var x=Hsv(a);var y=Hsv(b);if(x.S<1e-9)x.H=y.H;if(y.S<1e-9)y.H=x.H;return FromHsv(x.H+(Wrap(y.H-x.H+.5)-.5)*f,x.S+(y.S-x.S)*f,x.V+(y.V-x.V)*f);}
    private static (double R,double G,double B) Pal((double R,double G,double B)[] p,double x){double n=Wrap(x)*p.Length;int i=(int)n;return Mix(p[i],p[(i+1)%p.Length],n-i);}
    public static double MeteorEnvelope(double u){u=Wrap(u);double tail=Math.Exp(-u/.18)*(1-Smooth((u-.35)/.35));double lead=Smooth((u-.84)/.16);return Math.Max(tail,lead);}
    public static Rgb Sample(Effect effect,double x,double t,int brightness,Rgb? primary=null,Rgb? secondary=null,int meteorCount=2,bool hueBlend=false){
        var main=primary.HasValue?U(primary.Value):(1.0,0.0,0.0);var accent=secondary.HasValue?U(secondary.Value):main;
        (double R,double G,double B) P((double R,double G,double B)[] pal,double pos){if(!primary.HasValue)return Pal(pal,pos);double q=Wrap(pos)*2;double f=q<1?q:2-q;return hueBlend?HueMix(main,accent,f):Mix(main,accent,f);}
        var color=main;double env=1;
        switch(effect){
            case Effect.Rainbow:color=P(Rainbow,x-t*.22);break;
            case Effect.Meteor:color=primary.HasValue?main:(.18,.72,1);env=MeteorEnvelope(t*.42-x*meteorCount);break;
            case Effect.Scanner:color=primary.HasValue?main:(1,.035,.015);env=1-Smooth(Dist(x*2,.5+.43*Math.Sin(t*2.4))/.31);break;
            case Effect.Chase:double ph=Wrap(x*3-t*.47);env=Math.Pow(.5+.5*Math.Cos(2*Math.PI*ph),2);color=P(Rainbow,.65+.16*Math.Sin(2*Math.PI*ph));break;
            case Effect.Aurora:double w1=Math.Exp(-Math.Pow(Dist(x,t*.10)/.24,2)),w2=Math.Exp(-Math.Pow(Dist(x,.52-t*.14)/.22,2));var a=P(Aurora,x*.8+t*.08);var b=P(Aurora,x*.7-t*.07+.4);double norm=Math.Max(1,w1+w2);color=((a.R*w1+b.R*w2)/norm,(a.G*w1+b.G*w2)/norm,(a.B*w1+b.B*w2)/norm);break;
            default:throw new ArgumentOutOfRangeException(nameof(effect));
        }
        return OutputColor.Scale(color.Item1,color.Item2,color.Item3,env*brightness/100.0);
    }
}
