using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningGroundMotion(float X,float Vx);
public sealed record SourceOpeningWalkRequest(int Site,string Kind,float Value);
public sealed record SourceOpeningWalkReceipt(SourceOpeningOwnedCursor Body,float BodyVelocity,SourceOpeningGroundMotion After,int[] Fired,SourceOpeningWalkRequest[] Requests);

/// <summary>Selected character-owned State 20, pinned native actionPrepare
/// walk/brake subsection and standing posUpdate friction. Limited to one
/// ordinary, non-contact grounded human walker at a time.</summary>
public sealed class SourceOpeningWalkProgram
{
    public const string Fingerprint="7d56863163af7a9927966b7dddc524da7161684ff73bcb47a3fb780e2715aa83";
    private readonly JsonElement[] _rows;
    private readonly Dictionary<int,int[]> _air;
    private readonly float _forward,_back,_friction;
    private SourceOpeningWalkProgram(JsonElement[] rows,Dictionary<int,int[]> air,float forward,float back,float friction)
    {_rows=rows;_air=air;_forward=forward;_back=back;_friction=friction;}
    private static void Need(bool valid,string why)=>SourceOrderedActorQueue.Require(valid,why);
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    public static SourceOpeningWalkProgram Parse(byte[] bytes,string pin)
    {
        Need(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==pin,"Unreviewed authored walk product.");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
        Need(N(d,"format")==1&&N(d,"line")==116&&S(d,"ownerSha256")=="ef7c9e4dc32b4e44e1d11dd40ae6881449380305daa28de07251f45f892fe933"&&
            S(d,"engineChar")=="57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed"&&
            S(d,"publicShadow")=="d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0"&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign authored walk authority.");
        var header=d.GetProperty("header");Need(S(header,"type")=="S"&&S(header,"physics")=="S"&&S(header,"sprpriority")=="0","Unproved authored walk header.");
        var rows=d.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
        Need(rows.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,6))&&rows.Select(x=>S(x,"kind")).SequenceEqual(new[]{"changestate","velset","velset","changeanim","changeanim","changestate"}),"Unproved walk row order.");
        var air=d.GetProperty("actions").EnumerateObject().ToDictionary(x=>int.Parse(x.Name),x=>x.Value.EnumerateArray().Select(y=>y.GetInt32()).ToArray());
        Need(air.Keys.Order().SequenceEqual(new[]{20,21})&&air.Values.All(f=>f.SequenceEqual(new[]{5,5,5,5,5,5})),"Unproved walk AIR.");
        var co=d.GetProperty("constants");float forward=co.GetProperty("walk.fwd").GetSingle(),back=co.GetProperty("walk.back").GetSingle(),friction=co.GetProperty("stand.friction").GetSingle();
        Need(forward==3.16796875f&&back==-forward&&friction==.85f,"Unproved source velocity constants.");
        return new(rows,air,forward,back,friction);
    }
    public bool OwnsAir(int anim)=>_air.ContainsKey(anim);
    public int Count(int anim)=>_air[anim].Length;
    public int ElemTime(int anim,int air,int element){Need(OwnsAir(anim)&&element>0&&element<=Count(anim)&&air>=0,"Foreign walk element.");return air-_air[anim].Take(element-1).Sum();}
    public int AnimTime(int anim,int air){Need(OwnsAir(anim)&&air>=0&&air<=_air[anim].Sum(),"Unproved walk AIR clock.");return air-_air[anim].Sum();}
    public int AdvanceAir(int anim,int air){_=AnimTime(anim,air);return air>=_air[anim].Sum()?1:checked(air+1);}
    internal SourceOpeningOwnedCursor Prepare(SourceOpeningOwnedCursor c,SourceOpeningPhysicalSample input)
    {
        if(!c.Ctrl)return c;
        Need(c.State is 0 or 20&&input.Facing is -1 or 1&&(input.Held is InputBits.None or InputBits.Left or InputBits.Right),"Unproved prepared motion.");
        // Native actionPrepare: held forward xor held back, no contact,
        // no guard threat and no nohardcodedkeys/nowalk flag. Braking is
        // the separate equal-directions state 20 transfer to 0.
        bool f=input.Held==(input.Facing==1?InputBits.Right:InputBits.Left),
            b=input.Held==(input.Facing==1?InputBits.Left:InputBits.Right);
        int next=f!=b?20:c.State==20?0:c.State;
        return next==c.State?c:c with {State=next,Time=0};
    }
    public SourceOpeningGroundMotion Integrate(SourceOpeningGroundMotion m,float bodyVelocity,int facing)
    {
        Need(float.IsFinite(m.X)&&float.IsFinite(bodyVelocity)&&Math.Abs(bodyVelocity)<=_forward&&facing is -1 or 1,"Unproved ground physics domain.");
        float position=m.X+bodyVelocity*facing,velocity=bodyVelocity*_friction;
        if(Math.Abs(velocity)<1f)velocity=0;
        return new(position,velocity);
    }
    internal SourceOpeningWalkReceipt Run(SourceOpeningOwnedCursor c,SourceOpeningBank bank,IReadOnlyList<string> names,SourceOpeningGroundMotion motion,int facing,int phase)
    {
        Need(c.State==20&&c.Ctrl&&phase==2&&bank.Vars[59]!=1&&float.IsFinite(motion.Vx),"Unproved authored walk control.");
        float vx=motion.Vx;int anim=c.Anim,air=c.Air;var fired=new List<int>();var requests=new List<SourceOpeningWalkRequest>();
        object Eval(JsonElement x){
            string k=S(x,"kind"),v=S(x,"value");var a=x.GetProperty("args");
            if(k=="number")return int.Parse(v);
            if(k=="string")return v;
            if(k=="symbol")return v switch{"time"=>c.Time,"roundstate"=>phase,"vel x"=>vx,"anim"=>anim,_=>throw new ArgumentException("Unproved walk symbol.")};
            if(k=="call"&&v=="var")return bank.Vars[int.Parse(S(a[0],"value"))];
            if(k=="binary"){
                if(S(a[0],"kind")=="symbol"&&S(a[0],"value")=="command"){Need(v=="=","Unproved walk command expression.");return names.Contains(S(a[1],"value"))?1:0;}
                double left=Convert.ToDouble(Eval(a[0])),right=Convert.ToDouble(Eval(a[1]));
                return (v switch{"="=>left==right,"!="=>left!=right,">"=>left>right,"<"=>left<right,">="=>left>=right,_=>throw new ArgumentException("Unproved walk comparator.")})?1:0;
            }
            throw new ArgumentException("Unproved walk AST.");
        }
        foreach(var r in _rows){
            bool fire=r.GetProperty("all").EnumerateArray().All(x=>(int)Eval(x)!=0)&&r.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(x=>(int)Eval(x)!=0));
            if(!fire)continue;
            int site=N(r,"site");var p=r.GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);fired.Add(site);
            switch(S(r,"kind")){
                case "velset":vx=p["x"] switch{"const(velocity.walk.fwd.x)"=>_forward,"const(velocity.walk.back.x)"=>_back,_=>throw new ArgumentException("Unproved walk constant.")};requests.Add(new(site,"vel",vx));break;
                case "changeanim":anim=int.Parse(p["value"]);air=0;Need(OwnsAir(anim),"Unproved walk AIR target.");requests.Add(new(site,"anim",anim));break;
                default:throw new ArgumentException("Walk AI/round-end transfer not linked.");
            }
        }
        Need(fired.Any(s=>s is 1 or 2)&&OwnsAir(anim),"Unproved actual walk command/body.");
        return new(c with {Anim=anim,Air=air,AnimTime=AnimTime(anim,air)},vx,Integrate(motion,vx,facing),fired.ToArray(),requests.ToArray());
    }
}
