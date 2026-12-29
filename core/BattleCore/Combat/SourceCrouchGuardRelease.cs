using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchReleaseCursor(int State,int Prev,int Time,int Anim,int Air,int Facing,int Life,float X,float Y,float Vx,float Vy,string Type,string Physics,string Move,bool Control,bool Guard);
public sealed record SourceCrouchReleaseFacts(int Down,int Back,int Forward,int Up,bool HoldDown,bool HoldBack,bool InGuardDist,bool PrevNoStandGuard,bool KeyCtrl,bool NoHardcoded,bool NoJump,bool NoCrouch,bool NoStand,bool NoWalk,int Var59,int Var55);
public sealed record SourceCrouchReleaseBody(SourceCrouchReleaseCursor Before,int[] Sites,SourceCrouchReleaseCursor? Transfer);
public sealed record SourceCrouchReleaseStep(SourceCrouchReleaseCursor? Next,SourceCrouchReleaseCursor? Handoff,string? Phase,SourceCrouchReleaseBody[] Bodies);

/// <summary>Authored guard hold/release after Q204 and the two directly
/// witnessed native basic-action phases. Held back with guard distance false
/// releases guard, not necessarily standing idle: standing may walk at
/// actionPrepare, while crouch falls through 140's post-body expiry to 11.
/// Stops before the requested walking/crouching body and production scheduler.</summary>
public sealed class SourceCrouchGuardRelease
{
    public const string Fingerprint="4e1ffdcb6b265e9e69e9827903698c6968ef4d12e9e5ff94edacc9ad473439b4";
    private readonly Dictionary<int,JsonElement> _states;
    private readonly Dictionary<int,int[]> _actions;
    private SourceCrouchGuardRelease(Dictionary<int,JsonElement> states,Dictionary<int,int[]> actions)=>(_states,_actions)=(states,actions);
    private static void Need(bool yes,string why){if(!yes)throw new ArgumentException(why);}
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    public static SourceCrouchGuardRelease Parse(byte[] bytes)
    {
        Need(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==Fingerprint,"Unreviewed guard release source");using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
        Need(N(d,"format")==1&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign guard release authority");
        var states=d.GetProperty("states").EnumerateArray().ToDictionary(s=>N(s,"state"),s=>s.Clone());Need(states.Keys.Order().SequenceEqual(new[]{130,131,140}),"Foreign guard release states");
        foreach(var (n,b) in states){var h=b.GetProperty("header");string type=n==130?"S":n==131?"C":"U";Need(S(h,"type")==type&&S(h,"physics")==type&&(n!=140||S(h,"ctrl")=="1"),"Foreign guard release header");var rows=b.GetProperty("rows").EnumerateArray().ToArray();string[] kinds=n==140?["changeanim","statetypeset","statetypeset","statetypeset","statetypeset","statetypeset"]:["ctrlset","turn","changeanim","changestate","changestate","changestate"];Need(rows.Select(r=>N(r,"site")).SequenceEqual(Enumerable.Range(0,kinds.Length))&&rows.Select(r=>S(r,"kind")).SequenceEqual(kinds),"Foreign release controller order");}
        var acts=d.GetProperty("actions").EnumerateObject().ToDictionary(e=>int.Parse(e.Name),e=>e.Value.EnumerateArray().Select(v=>v.GetInt32()).ToArray());Need(acts.Count==6&&acts[130].SequenceEqual(new[]{1})&&acts[131].SequenceEqual(new[]{1})&&acts[140].SequenceEqual(new[]{2,2})&&acts[141].SequenceEqual(new[]{1})&&acts[150].SequenceEqual(new[]{1})&&acts[151].SequenceEqual(new[]{1}),"Foreign guard release AIR");return new(states,acts);
    }
    public int AnimTime(SourceCrouchReleaseCursor c){Need(_actions.TryGetValue(c.Anim,out var frames)&&c.Air>=0&&c.Air<=frames.Sum(),"Foreign guard AIR");return c.Air-frames!.Sum();}
    public SourceCrouchReleaseCursor Begin(int state,int previous,int anim,int air,int facing,int life,float x,float y,float vx,float vy)
    {
        Need(state is 130 or 131&&previous==(state==130?151:153)&&anim==(state==130?150:151)&&air==1&&facing is -1 or 1&&life>0&&float.IsFinite(x)&&y==0&&vx==0&&vy==0,"Unproved guard handoff");string type=state==130?"S":"C";return new(state,previous,0,anim,air,facing,life,x,y,vx,vy,type,type,"H",true,true);
    }
    public SourceCrouchReleaseStep Step(SourceCrouchReleaseCursor c,SourceCrouchReleaseFacts f)
    {
        Need(_states.ContainsKey(c.State)&&c.Control&&c.Guard&&c.Type is "S" or "C"&&c.Physics==c.Type&&c.Life>0&&float.IsFinite(c.X)&&c.Y==0&&c.Vx==0&&c.Vy==0,"Unproved release cursor");_=AnimTime(c);
        Need(f.Var59==-1&&f.Var55==0&&f.KeyCtrl&&!f.NoHardcoded&&!f.NoJump&&!f.NoCrouch&&!f.NoStand&&!f.NoWalk&&f.Up<=0&&f.Forward<=0&&f.Back>0&&f.HoldBack&&f.HoldDown==(f.Down>0)&&f.HoldDown==(c.Type=="C")&&!f.InGuardDist&&!f.PrevNoStandGuard,"Unproved human guard release boundary");
        var receipts=new List<SourceCrouchReleaseBody>();
        // Q204 hands us 130/131 after actionPrepare has run in this native
        // tick. Only a persisted 140 cursor enters the next prepare phase.
        if(c.State==140&&c.Time>0)
        {
            // Native char.go actionPrepare: 140 counts as inGuardState;
            // held-down crouch does not request a stance change, whereas
            // standing back is allowed to walk outside actual guard distance.
            if(c.Type=="S"&&!f.NoWalk&&((f.Forward>0)!=((!f.InGuardDist||f.PrevNoStandGuard)&&f.Back>0)))
                return new(null,c with{State=20,Prev=140,Time=0},"prepare",[]);
        }
        for(int depth=0;depth<2;depth++)
        {
            var h=_states[c.State].GetProperty("header");string type=S(h,"type"),physics=S(h,"physics");
            // No explicit MoveType in these original state headers: native
            // defaults to idle on entry. U retains previous type/physics.
            if(c.Time==0)c=c with{Type=type=="U"?c.Type:type,Physics=physics=="U"?c.Physics:physics,Move="I",Control=h.TryGetProperty("ctrl",out var cv)?cv.GetString()=="1":c.Control};
            var before=c;int anim=c.Anim,air=c.Air;type=c.Type;physics=c.Physics;bool ctrl=c.Control;int? target=null;var sites=new List<int>();
            static double F(object v)=>v is int i?i:v is double d?d:throw new ArgumentException("Foreign guard operand");static bool T(object v)=>F(v)!=0;static int B(bool v)=>v?1:0;
            object Eval(JsonElement e){string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");object A(int i)=>Eval(a[i]);
                if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);if(k=="string")return v;
                if(k=="symbol")return v switch{"time"=>c.Time,"anim"=>anim,"statetype"=>type,"ctrl"=>B(ctrl),"inguarddist"=>B(f.InGuardDist),_=>throw new ArgumentException("Foreign guard release symbol "+v)};
                if(k=="call"&&v=="var")return F(A(0)) switch{59=>f.Var59,55=>f.Var55,_=>throw new ArgumentException("Foreign guard variable")};
                if(k=="unary"&&v=="!")return B(!T(A(0)));
                Need(k=="binary","Foreign reached guard expression");
                if(S(a[0],"kind")=="symbol"&&S(a[0],"value")=="command"){bool held=S(a[1],"value") switch{"holdback"=>f.HoldBack,"holddown"=>f.HoldDown,_=>throw new ArgumentException("Foreign source command")};Need(v is "=" or "!=","Foreign command comparison");return B(v=="="?held:!held);}
                object l=A(0);if(v=="&&")return B(T(l)&&T(A(1)));if(v=="||")return B(T(l)||T(A(1)));object r=A(1);
                if(l is string||r is string){Need(v is "=" or "!=","Foreign type comparison");bool same=l is string q&&r is string z&&StringComparer.OrdinalIgnoreCase.Equals(q,z);return B(v=="="?same:!same);}
                return v switch{"="=>B(F(l)==F(r)),"!="=>B(F(l)!=F(r)),"+"=>F(l)+F(r),"*"=>F(l)*F(r),_=>throw new ArgumentException("Foreign guard release operator "+v)};
            }
            foreach(var row in _states[c.State].GetProperty("rows").EnumerateArray())
            {
                if(!row.GetProperty("all").EnumerateArray().All(e=>T(Eval(e)))||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>T(Eval(e)))))continue;
                var p=row.GetProperty("params").EnumerateArray().ToDictionary(v=>v[0].GetString()!,v=>v[1].GetString()!);sites.Add(N(row,"site"));
                switch(S(row,"kind")){
                    case "changeanim":anim=checked((int)F(Eval(row.GetProperty("effect"))));air=0;break;
                    case "changestate":target=checked((int)F(Eval(row.GetProperty("effect"))));Need(target==140&&c.State is 130 or 131,"Unproved guard release transfer");break;
                    case "statetypeset":if(p.TryGetValue("statetype",out var st))type=st;if(p.TryGetValue("physics",out var ph))physics=ph;break;
                    default:throw new ArgumentException("Unproved reached guard controller");
                }
                if(target.HasValue)break;
            }
            var body=c with{Anim=anim,Air=air,Type=type,Physics=physics,Control=ctrl};var transfer=target.HasValue?body with{State=target.Value,Prev=c.State,Time=0}:null;receipts.Add(new(before,sites.ToArray(),transfer));
            if(transfer!=null){c=transfer;continue;}
            // Native char.go action post-body loop. This occurs before host
            // position update, and only after the actual authored 140 body.
            int duration=_actions[anim].Sum();if(c.State==140&&c.Time>=duration){Need(type=="C","Unproved non-crouch release expiry");return new(null,body with{State=11,Prev=140,Time=0},"postbody",receipts.ToArray());}
            Need(c.State==140,"Guard hold outside admitted release path");return new(body with{Time=checked(c.Time+1),Air=Math.Min(checked(air+1),duration)},null,null,receipts.ToArray());
        }
        throw new ArgumentException("Unproved nested release depth");
    }
}
