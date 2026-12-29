using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Committed receiver hitshake cursor. At native contact-end, Time 0
/// still owns the previous animation; its display clock is not owned until the
/// first authored receiver body initializes it.</summary>
public sealed record SourceCrouchShakeCursor(int State,int Time,int Anim,int? Air,int Shake,int HitTime,
    int GroundType,int ReactionAnim,bool Fall,float YVelocity,int Facing,string Type,string Physics,string Move,bool Control,bool HeaderLoaded);
public sealed record SourceCrouchShakeTransfer(int Previous,int State,int Anim,int Air,int HitTime,int Facing);
public sealed record SourceCrouchShakeStep(SourceCrouchShakeCursor? Cursor,int? TargetState,int[] Sites,SourceCrouchShakeCursor BeforeBody,SourceCrouchShakeTransfer? Transfer=null);

/// <summary>Original receiver admission and authored shake-state body. Scope:
/// actual Terry source normal hit/guard contacts. The subsequent destination
/// body, motion, full negative scheduler and production state are not linked.</summary>
public sealed class SourceCrouchReceiverShake
{
    public const string Fingerprint="d52aad65985167a9ae09a39bcc245317ee533821858ef4e4a880522a2bd07f07";
    private readonly Dictionary<int,JsonElement> _states,_attacks;
    private readonly Dictionary<int,int[]> _air;
    private SourceCrouchReceiverShake(Dictionary<int,JsonElement> states,Dictionary<int,JsonElement> attacks,Dictionary<int,int[]> air)
    {_states=states;_attacks=attacks;_air=air;}
    private static void Need(bool condition,string why)=>SourceOrderedActorQueue.Require(condition,why);
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    public static SourceCrouchReceiverShake Parse(byte[] bytes,string pin)
    {
        Need(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==pin,"Unreviewed receiver source product");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
        Need(N(d,"format")==1&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign receiver source");
        var states=d.GetProperty("states").EnumerateArray().ToDictionary(x=>N(x,"state"),x=>x.Clone());
        var attacks=d.GetProperty("attacks").EnumerateArray().ToDictionary(x=>N(x,"state"),x=>x.Clone());
        var air=d.GetProperty("actions").EnumerateObject().ToDictionary(x=>int.Parse(x.Name,CultureInfo.InvariantCulture),x=>x.Value.EnumerateArray().Select(t=>t.GetInt32()).ToArray());
        Need(states.Keys.Order().SequenceEqual(new[]{150,152,5000,5070})&&attacks.Keys.Order().SequenceEqual(new[]{400,410,430,440})&&
            air.Keys.Order().SequenceEqual(new[]{150,151,5000,5002,5010,5070}),"Unproved receiver source domain");
        return new(states,attacks,air);
    }
    public SourceCrouchShakeCursor Begin(int attackState,SourceOpeningNormalHitDef hit,SourceCrouchPending p,
        string targetType,int facing,int previousAnim,string previousPhysics)
    {
        Need(_attacks.TryGetValue(attackState,out var a)&&hit.Attr==66&&p.Outcome is 1 or 2&&p.ReceiverLife>p.Damage&&
            facing is -1 or 1&&targetType is "S" or "C"&&previousPhysics==targetType&&previousAnim>=0&&hit.Pause.Length==2&&hit.GuardPause.Length==2&&hit.GroundVel.Length==3,"Unproved receiver contact admission");
        int ground=S(a,"ground") switch{"high"=>1,"low"=>2,"trip"=>3,_=>throw new ArgumentException("Unproved ground type")};
        Need(ground==hit.GroundType,"Source ground type mismatch");
        bool guarded=p.Outcome==2;
        bool fall=!guarded&&a.GetProperty("fall").GetBoolean();
        Need(guarded||targetType=="S","Unproved crouching receiver hit");
        int reaction=fall?(S(a,"airAnim")=="back"?3:throw new ArgumentException("Unproved fall animation")):
            S(a,"anim") switch{"light"=>0,"hard"=>2,_=>throw new ArgumentException("Unproved receiver animation")};
        float vy=guarded?0:hit.GroundVel[1];
        Need(float.IsFinite(vy)&&(ground==3&&!guarded?fall&&vy<0:!fall&&vy==0),"Unproved vertical receiver reaction");
        int state=guarded?(targetType=="S"?150:152):ground==3?5070:5000;
        // Original Mugen defaults: guard.hittime uses ground.slidetime;
        // source grounded hits use ground.hittime, or air.hittime with yvel.
        // The native Mugen compatibility lane adds one hit-time tick on hit.
        int timing=guarded?hit.Slide:checked((vy==0?hit.HitTime:N(a,"airHitTime"))+1);
        int shake=guarded?hit.GuardPause[1]:hit.Pause[1];
        // The native collision-finish transition installs the state number and
        // move type first. Its S/C physics and display are still the prior
        // owner's; declared receiver header applies on the next action pass.
        var c=new SourceCrouchShakeCursor(state,0,previousAnim,null,shake,timing,ground,reaction,fall,vy,facing,targetType,previousPhysics,"H",false,false);
        Validate(c);
        return c;
    }
    public void Validate(SourceCrouchShakeCursor c)
    {
        Need(_states.TryGetValue(c.State,out var b)&&c.Time>=0&&c.Shake>=0&&c.HitTime>=0&&c.GroundType is >=1 and <=3&&c.ReactionAnim is 0 or 2 or 3&&
            c.Facing is -1 or 1&&!c.Control&&c.Move=="H"&&float.IsFinite(c.YVelocity)&&
            (c.Time==0?!c.HeaderLoaded&&c.Air==null:c.HeaderLoaded&&c.Air==1&&_air.ContainsKey(c.Anim)),"Unproved receiver shake cursor");
        var header=b.GetProperty("header");
        Need((c.HeaderLoaded?c.Type==S(header,"type")&&c.Physics==S(header,"physics"):c.Type is "S" or "C"&&c.Physics==c.Type)&&(c.State==5070?c.Fall&&c.YVelocity<0:c.YVelocity==0&&!c.Fall),"Foreign receiver posture/physics");
    }
    public SourceCrouchShakeStep Step(SourceCrouchShakeCursor c,bool down,int peerFacing,int var1)
    {
        Validate(c);Need(peerFacing is -1 or 1&&var1==0,"Unproved source peer selector");
        if(!c.HeaderLoaded){var h=_states[c.State].GetProperty("header");c=c with{Type=S(h,"type"),Physics=S(h,"physics"),Move=S(h,"movetype"),HeaderLoaded=true};}
        int anim=c.Anim;var sites=new List<int>();int? target=null;bool reset=false;
        static double F(object? n)=>n is int i?i:n is double d?d:throw new ArgumentException("Unproved shake operand");
        static bool T(object? n)=>F(n)!=0;
        static int B(bool b)=>b?1:0;
        object? Eval(JsonElement e,int depth=0)
        {
            Need(depth<100,"Receiver expression depth");string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");
            object? A(int i)=>Eval(a[i],depth+1);
            if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
            if(k=="string")return v;
            if(k=="symbol")return v switch{"time"=>c.Time,"anim"=>anim,"facing"=>c.Facing,"hitshakeover"=>B(c.Shake<=0),"statetype"=>c.Type,"pos y"=>0,_=>throw new ArgumentException("Unproved receiver symbol "+v)};
            if(k=="unary")return v switch{"-"=>-F(A(0)),"!"=>B(!T(A(0))),_=>throw new ArgumentException("Unproved receiver unary")};
            if(k=="call"&&v=="gethitvar")return S(a[0],"value") switch{"groundtype"=>c.GroundType,"animtype"=>c.ReactionAnim,"yvel"=>(double)c.YVelocity,"fall"=>B(c.Fall),_=>throw new ArgumentException("Unproved hit query")};
            if(k=="call"&&v=="ifelse")return T(A(0))?A(1):A(2);
            if(k=="redirect")
            {
                Need(S(a[0],"kind")=="call"&&S(a[0],"value")=="enemynear"&&S(a[0].GetProperty("args")[0],"value")=="var"&&
                    S(a[0].GetProperty("args")[0].GetProperty("args")[0],"value")=="1"&&S(a[1],"value")=="facing","Unproved receiver redirection");
                return peerFacing;
            }
            if(k=="interval")
            {
                Need(v is "=[]" or "!=[]","Unproved receiver interval");
                bool inside=F(A(0))>=F(A(1))&&F(A(0))<=F(A(2));return B(v=="=[]"?inside:!inside);
            }
            if(k=="binary")
            {
                if(S(a[0],"kind")=="symbol"&&S(a[0],"value")=="command")
                {
                    Need(S(a[1],"value")=="holddown"&&v is "=" or "!=","Unproved receiver command");
                    return B(v=="="?down:!down);
                }
                var x=A(0);if(v=="&&")return B(T(x)&&T(A(1)));if(v=="||")return B(T(x)||T(A(1)));
                var y=A(1);
                if(x is string||y is string)
                {
                    Need(v is "=" or "!=","Unproved receiver type comparison");bool eq=x is string q&&y is string r&&StringComparer.OrdinalIgnoreCase.Equals(q,r);return B(v=="="?eq:!eq);
                }
                double l=F(x),r0=F(y);
                return v switch{"="=>B(l==r0),"!="=>B(l!=r0),"<"=>B(l<r0),">"=>B(l>r0),"<="=>B(l<=r0),">="=>B(l>=r0),"+"=>l+r0,"*"=>l*r0,_=>throw new ArgumentException("Unproved receiver binary")};
            }
            throw new ArgumentException("Unproved reached receiver operand "+k+"/"+v);
        }
        foreach(var row in _states[c.State].GetProperty("rows").EnumerateArray())
        {
            string kind=S(row,"kind");
            if(kind=="null")continue;
            if(!row.GetProperty("all").EnumerateArray().All(e=>T(Eval(e)))||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>T(Eval(e)))))continue;
            sites.Add(N(row,"site"));
            if(kind=="changeanim")
            {
                anim=checked((int)F(Eval(row.GetProperty("effect"))));Need(_air.ContainsKey(anim),"Foreign receiver animation request");reset=true;
            }
            else if(kind=="changestate")
            {
                target=checked((int)F(Eval(row.GetProperty("effect"))));
                Need(target is 151 or 153 or 5001 or 5071,"Unproved receiver destination");break;
            }
            else throw new ArgumentException("Unproved executed receiver controller "+kind);
        }
        if(target.HasValue)return new(null,target,sites.ToArray(),c,new(c.State,target.Value,anim,reset?0:c.Air??0,c.HitTime,c.Facing));
        Need(reset,"Unproved receiver AIR advance");
        int shake=Math.Max(0,c.Shake-1);
        int hitTime=shake==0?Math.Max(-1,c.HitTime-1):c.HitTime;
        var next=c with{Time=checked(c.Time+1),Anim=anim,Air=1,Shake=shake,HitTime=hitTime};
        Validate(next);return new(next,null,sites.ToArray(),c);
    }
}
