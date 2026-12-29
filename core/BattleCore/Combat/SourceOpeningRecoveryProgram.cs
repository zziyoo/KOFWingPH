using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>A source-owned 5001 body receipt. Cursor is the action result
/// before the host advances the AIR and StateTime. A return requests the
/// real standing body in the same action pass, not a synthetic standing pose.
/// This component does not itself settle damage, own the actor queue or
/// advance a BattleSession.</summary>
public sealed record SourceOpeningRecoveryReceipt(SourceOpeningOwnedCursor Body,
    SourceOpeningGroundMotion Motion,int HitTime,int? DustAge,int Seed,SourceOpeningRootDraw[] Draws,
    int[] Fired,bool DefenseReset,bool Returned,int[] Mask);

public sealed class SourceOpeningRecoveryProgram
{
    public const string Fingerprint="d281d3e6414cd3c91f87e8a642a1f9c0f2c7dca039d9425d6a10ee32e35dcb63";
    private readonly JsonElement[] _rows;
    private readonly int[] _finiteAir;
    private readonly float _friction,_cutoff;
    public const string EffectFingerprint="2b147b7ddd7b74b26b2feeee73a3c2373210fb5720d07b0f867f7122aab460bb";
    public const int SparkEndAge=15,DustEndAge=21;
    public const string LowReceiverFingerprint="dff7662010934edb8acf9c81efb0e65bab8de5427a48768d895fcc887866a91e";
    public const string HardReceiverFingerprint="7e71d98fa7a568c560bccdfdaadfd8476212de77ec517ced740a28404d52dcc7";
    public bool HardLinked{get;private init;}
    public bool LowLinked{get;private init;}
    internal int[] FiniteTimes(int anim)=>anim==5002&&HardLinked?[1,2]:_finiteAir;
    public SourceOpeningRecoveryProgram WithHardReceiver(byte[] bytes){
        Need(LowLinked&&Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==HardReceiverFingerprint,"Unreviewed hard receiver source.");
        using var d=JsonDocument.Parse(bytes);var root=d.RootElement;var a=root.GetProperty("air");
        Need(S(root,"recovery")==Fingerprint&&a.GetProperty("5002").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{1,2})&&a.GetProperty("5007").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{4,5,-1})&&a.GetProperty("6001").EnumerateArray().Sum(x=>x.GetInt32())==SparkEndAge,"Unproved hard receiver and effect clocks.");
        return new(_rows,_finiteAir,_friction,_cutoff){EffectsLinked=EffectsLinked,LowLinked=true,HardLinked=true};
    }
    internal bool OwnsFiniteAir(int anim)=>anim==5000||LowLinked&&anim==5010||HardLinked&&anim==5002;
    internal bool OwnsHeldAir(int anim)=>anim==5005||LowLinked&&anim==5015||HardLinked&&anim==5007;
    public SourceOpeningRecoveryProgram WithLowReceiver(byte[] bytes)
    {
        Need(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==LowReceiverFingerprint,"Unreviewed low receiver source.");
        using var d=JsonDocument.Parse(bytes);var root=d.RootElement;var a=root.GetProperty("air");
        Need(S(root,"recovery")==Fingerprint&&a.GetProperty("5010").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(_finiteAir)&&a.GetProperty("5015").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{-1}),"Unproved original low receiver timing.");
        return new(_rows,_finiteAir,_friction,_cutoff){EffectsLinked=EffectsLinked,LowLinked=true};
    }
    public bool EffectsLinked {get;private init;}
    private SourceOpeningRecoveryProgram(JsonElement[] rows,int[] finite,float friction,float cutoff)
    {_rows=rows;_finiteAir=finite;_friction=friction;_cutoff=cutoff;}
    private static void Need(bool ok,string why)=>SourceOrderedActorQueue.Require(ok,why);
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    public static SourceOpeningRecoveryProgram Parse(byte[] bytes,string pin)
    {
        Need(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==pin,"Unreviewed grounded recovery product.");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;var r=d.GetProperty("receiver");var header=r.GetProperty("header");var con=d.GetProperty("constants");
        Need(N(d,"format")==1&&S(d,"contact")==SourceOpeningContactProgram.Fingerprint&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean()&&N(r,"state")==5001&&S(header,"type")=="S"&&S(header,"movetype")=="H"&&S(header,"physics")=="S","Unproved recovery authority.");
        var rows=r.GetProperty("rows").EnumerateArray().Select(r=>r.Clone()).ToArray();
        Need(rows.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,8))&&rows.Select(x=>S(x,"kind")).SequenceEqual(new[]{"hitvelset","explod","changeanim","velmul","velset","defencemulset","nothitby","changestate"}),"Unproved recovery controller order.");
        var air=r.GetProperty("air");var finite=air.GetProperty("5000").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        Need(finite.SequenceEqual(new[]{1,4})&&air.GetProperty("5005").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{-1}),"Unproved recovery AIR.");
        float friction=con.GetProperty("friction").GetSingle(),cutoff=con.GetProperty("runtimeCutoffAtUnitOriginScale").GetSingle();
        Need(friction>0&&friction<1&&cutoff>0&&float.IsFinite(cutoff),"Unproved grounded friction.");
        return new(rows,finite,friction,cutoff);
    }
    public SourceOpeningRecoveryProgram WithEffects(byte[] bytes)
    {
        Need(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==EffectFingerprint,"Unreviewed recovery effect lifetime product.");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;var e=d.GetProperty("effects");
        Need(S(d,"receiverSha256")==Fingerprint&&e.GetProperty("6000").EnumerateArray().Sum(v=>v.GetInt32())==SparkEndAge&&e.GetProperty("6051").EnumerateArray().Sum(v=>v.GetInt32())==DustEndAge,"Unproved recovery effect duration.");
        return new(_rows,_finiteAir,_friction,_cutoff){EffectsLinked=true,LowLinked=LowLinked};
    }
    public int AnimTime(int anim,int air)
    {
        Need(air>=0&&(OwnsFiniteAir(anim)&&air<=FiniteTimes(anim).Sum()||OwnsHeldAir(anim)),"Unproved recovery animation cursor.");
        return OwnsFiniteAir(anim)?air-FiniteTimes(anim).Sum():checked(air+1);
    }
    public IReadOnlyDictionary<int,int> Elements(int anim,int air)
    {
        _=AnimTime(anim,air);var t=FiniteTimes(anim);return OwnsFiniteAir(anim)?Enumerable.Range(1,t.Length).ToDictionary(i=>i,i=>air-t.Take(i-1).Sum()):anim==5007?new Dictionary<int,int>{{1,air},{2,air-4},{3,air-9}}:new Dictionary<int,int>{{1,air}};
    }
    public SourceOpeningRecoveryReceipt Run(SourceOpeningOwnedCursor cursor,SourceOpeningGroundMotion motion,
        SourceOpeningContactPending hit,int facing,int previousState,int? dustAge,int seed)
    {
        Need(cursor.State==5001&&!cursor.Ctrl&&cursor.Id==hit.ReceiverId&&cursor.Seat==hit.ReceiverSeat&&previousState==5000&&hit.Paid&&!hit.GetHitPending&&hit.ReceiverHitShake==0&&hit.AttackerHitPause==0&&hit.ReceiverHitVelY==0&&(hit.ReceiverGroundType==1||LowLinked&&hit.ReceiverGroundType==2)&&(hit.ReceiverAnimType==0||HardLinked&&hit.ReceiverAnimType==2)&&hit.ReceiverSlide==hit.HitDef.Slide&&hit.ReceiverHitTime==hit.HitDef.HitTime-cursor.Time&&cursor.Time>=0&&cursor.Time<=hit.HitDef.HitTime+1&&cursor.AnimTime==AnimTime(cursor.Anim,cursor.Air)&&facing is -1 or 1&&float.IsFinite(motion.X)&&float.IsFinite(motion.Vx)&&motion.Vx<=0&&motion.Vx>=-Math.Abs(hit.ReceiverHitVelX)&&seed is >0 and <int.MaxValue,"Unproved ground recovery boundary.");
        int initialAnim=SourceOpeningNormalProgram.ReceiveAnim(hit);
        Need(cursor.Time==0?cursor.Anim==initialAnim&&cursor.Air==0&&motion.Vx==0&&dustAge==null:
            (cursor.Time<=SourceOpeningNormalProgram.ReceiveFiniteDuration(hit)?cursor.Anim==initialAnim&&cursor.Air==cursor.Time:cursor.Anim==initialAnim+5&&cursor.Air==cursor.Time-SourceOpeningNormalProgram.ReceiveFiniteDuration(hit))&&(dustAge==null||dustAge==cursor.Time-1),"Unproved recovery AIR/effect identity.");
        int anim=cursor.Anim,air=cursor.Air;float vx=motion.Vx;bool returned=false,defenseReset=false;int[] mask=[0,0,0];
        var draws=new List<SourceOpeningRootDraw>();var fired=new List<int>();int? dust=dustAge is int da?da+1:null;
        double Eval(JsonElement e,int site)
        {
            string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");double A(int i)=>Eval(a[i],site);
            if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
            if(k=="symbol")return v switch{
                "time"=>cursor.Time,"facing"=>facing,"animtime"=>AnimTime(anim,air),"hitover"=>hit.ReceiverHitTime<0?1:0,"random"=>Random(site),
                _=>throw new ArgumentException("Unlinked recovery symbol "+v)};
            if(k=="call"&&v=="gethitvar")return S(a[0],"value") switch{"xvel"=>hit.ReceiverHitVelX,"slidetime"=>hit.ReceiverSlide,_=>throw new ArgumentException("Unlinked recovery hit query")};
            Need(k=="binary","Unlinked recovery expression.");double left=A(0),right=A(1);
            return v switch{"="=>left==right?1:0,"<"=>left<right?1:0,"<="=>left<=right?1:0,">="=>left>=right?1:0,"*"=>(float)left*(float)right,_=>throw new ArgumentException("Unlinked recovery operation.")};
        }
        int Random(int site){int prior=seed,q=seed/127773;seed=checked((seed-q*127773)*16807-q*2836);if(seed<=0)seed+=int.MaxValue-(seed==0?1:0);int value=seed/(int.MaxValue/1000+1);draws.Add(new(site,prior,seed,0,999,value));return value;}
        foreach(var row in _rows)
        {
            int site=N(row,"site");
            if(!row.GetProperty("all").EnumerateArray().All(e=>Eval(e,site)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Eval(e,site)!=0)))continue;
            var p=row.GetProperty("params").EnumerateArray().ToDictionary(e=>e[0].GetString()!,e=>e[1].GetString()!);
            fired.Add(site);
            switch(S(row,"kind")){
                case "hitvelset":Need(p["x"]=="1","Unlinked recovery velocity selector.");vx=hit.ReceiverHitVelX*facing;break;
                case "explod":Need(p["anim"]=="6051"&&p["postype"]=="P1"&&p["pos"]=="32, 0"&&p["ownpal"]=="1","Unproved dust source.");dust=0;break;
                case "changeanim":Need(previousState==5000&&anim==initialAnim,"Unproved next recovery animation.");
                    // The selected previous-state branch adds five to the
                    // current animation; the other branch is not admitted.
                    anim+=5;air=0;break;
                case "velmul":vx*=float.Parse(p["x"],CultureInfo.InvariantCulture);break;
                case "velset":vx=float.Parse(p["x"],CultureInfo.InvariantCulture);break;
                case "defencemulset":Need(p["value"]=="1","Unlinked recovery defense.");defenseReset=true;break;
                case "nothitby":Need(p["value"]=="SCA"&&p["time"]=="1","Unlinked recovery mask.");mask=[1,7,1];break;
                case "changestate":Need(p["value"]=="0"&&p["ctrl"]=="1","Unlinked recovery return.");returned=true;break;
                default:throw new ArgumentException("Unlinked recovery controller.");
            }
            if(returned)break;
        }
        Need(draws.Count==(cursor.Time==0&&hit.ReceiverHitVelX*facing<0?1:0)&&!(returned&&!defenseReset),"Unproved recovery return or random.");
        // Native posUpdate at unit origin scale: position first, then
        // standing friction, then zero small local velocity.
        float x=motion.X+vx*facing;vx*=_friction;if(Math.Abs(vx)<_cutoff)vx=0;
        var body=cursor with{State=returned?0:5001,Time=returned?0:cursor.Time,Anim=anim,Air=air,AnimTime=AnimTime(anim,air),Ctrl=returned};
        return new(body,new(x,vx),Math.Max(-1,hit.ReceiverHitTime-1),dust,seed,draws.ToArray(),fired.ToArray(),defenseReset,returned,mask);
    }
}
