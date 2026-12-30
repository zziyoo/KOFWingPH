using System.Globalization;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

// Authenticated original quiet neutral state and nested rise return product.
// Callers construct this only after Q252 source validation. No observed future
// position, timing or reaction is an input.
internal sealed class SourceTerryNeutralBodyProgram
{
    readonly JsonElement[] _idle;
    readonly int _duration;
    internal SourceTerryNeutralBodyProgram(JsonElement[] idle,int duration)=>(_idle,_duration)=(idle,duration);
    static void Need(bool b,string why){if(!b)throw new ArgumentException(why);}
    static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    static bool Finite(SourceTerryJumpPose p)=>new[]{p.X,p.Y,p.Vx,p.Vy}.All(float.IsFinite);
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static double Bit(bool b)=>b?1:0;
    static bool Stationary(SourceTerryJumpPose p)=>Finite(p)&&Bits(p.Y)==0&&Bits(p.Vy)==0&&p.Facing is -1 or 1&&p.Control&&p.Move=="I"&&p.Life>0&&p.Power>=0&&MathF.Abs(p.X)<150;
    int IdleTime(int time)=>((time-1)%_duration)+1-_duration;
    // Only the witnessed state 0 idle domain and release destination are
    // admitted: actually execute the authenticated ordered guards, animation
    // switch and zero velocity. Afterimage is retained as a source site;
    // presentation is outside this positive-pose bridge.
    internal (SourceTerryJumpPrepBody Body,SourceTerryJumpPose Action,SourceTerryJumpPose End) Step(SourceTerryJumpPose before,SourceTerryJumpPose peer,int human,int? mode)
    {
        Need(Stationary(before)&&before.State==0&&before.Type=="S"&&before.Physics=="S"&&human is -1 or 0&&
            (before.Time>0&&before.Animation==0&&before.AnimTime==IdleTime(before.Time)&&mode==null||
             before.Time==0&&before.Previous==12&&before.Animation==12&&before.AnimTime==0&&mode==0),"Unproved neutral body boundary");
        var p=before;var sites=new List<int>();
        double Eval(JsonElement e)
        {
            string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");double E(int n)=>Eval(a[n]);
            if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
            if(k=="symbol")return v switch{"anim"=>p.Animation,"animtime"=>p.AnimTime,"time"=>p.Time,"alive"=>Bit(p.Life>0),"ishelper"=>0,"ctrl"=>Bit(p.Control),"p2dist x"=>(peer.X-p.X)*p.Facing,_=>throw new ArgumentException("Unproved neutral symbol "+v)};
            if(k=="unary"){Need(v=="!","Unproved neutral unary");return Bit(E(0)==0);}
            if(k=="interval"){Need(v=="!=[]","Unproved neutral interval");double n=E(0);return Bit(!(E(1)<=n&&n<=E(2)));}
            if(k=="call"){
                if(v=="ifelse")return E(0)!=0?E(1):E(2);
                Need(v=="var","Unproved neutral call");return E(0) switch{59=>human,10=>mode??throw new ArgumentException("Missing source mode bank"),_=>throw new ArgumentException("Unproved neutral variable")};
            }
            Need(k=="binary","Unproved neutral expression");double l=E(0);
            if(v=="&&")return Bit(l!=0&&E(1)!=0);if(v=="||")return Bit(l!=0||E(1)!=0);
            double r=E(1);return v switch{"="=>Bit(l==r),"!="=>Bit(l!=r),"<"=>Bit(l<r),_=>throw new ArgumentException("Unproved neutral operator "+v)};
        }
        foreach(var row in _idle){
            if(!row.GetProperty("all").EnumerateArray().All(e=>Eval(e)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Eval(e)!=0)))continue;
            Need(before.Time==0,"Unproved continuing neutral effect");sites.Add(N(row,"site"));var op=row.GetProperty("operands");
            switch(S(row,"kind")){
                case "changeanim":int anim=checked((int)Eval(op.GetProperty("value")));Need(anim==0,"Unproved neutral return animation");p=p with{Animation=anim,AnimTime=-_duration};break;
                case "velset":float vx=(float)Eval(op.GetProperty("x")),vy=(float)Eval(op.GetProperty("y"));Need(Bits(vx)==0&&Bits(vy)==0,"Unproved neutral motion effect");p=p with{Vx=vx,Vy=vy};break;
                case "afterimage":Need(row.GetProperty("params").EnumerateArray().Any(e=>e[0].GetString()=="time"&&e[1].GetString()=="1"),"Unproved neutral afterimage");break;
                default:throw new ArgumentException("Unproved neutral source effect");
            }
        }
        Need(sites.SequenceEqual(before.Time==0?new[]{0,1,4}:Array.Empty<int>())&&p.Animation==0&&p.AnimTime>=-_duration&&p.AnimTime<=0,"Unproved neutral ordered sites/clock");
        var action=p with{Time=p.Time+1,Vx=0f,Vy=0f};
        var end=action with{AnimTime=action.AnimTime==0?1-_duration:action.AnimTime+1};
        return(new(before,sites.ToArray()),action,end);
    }
}
