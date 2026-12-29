using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningNormalHitDef(int Attr,int HitFlag,int GuardFlag,int Damage,int GuardDamage,int GetPower,int GivePower,int[] Pause,int[] GuardPause,int GroundType,int Slide,int HitTime,float[] GroundVel,float[] AirVel,int Id);
public sealed record SourceOpeningNormalState(int Entries,int Draws,bool GuardThreat,SourceOpeningNormalHitDef? HitDef,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int[]? BodyOnce=null);
public sealed record SourceOpeningNormalSound(int Site,int Group,int Sample);
public sealed record SourceOpeningNormalReceipt(SourceOpeningOwnedCursor Before,SourceOpeningOwnedCursor Body,SourceOpeningBank Bank,int Seed,string Move,
    int[] Fired,SourceOpeningNormalSound[] Sounds,SourceOpeningRootDraw[] Draws,SourceOpeningNormalHitDef[] HitDefs,SourceOpeningNormalState State,bool Returned,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] float PositionDelta=0);

/// <summary>Exact authored far standing light punch, one unguarded whiff per
/// independent first-round source graph. Actual state-1 selection and body
/// run on the ordered root, and no-contact is proved by source box separation.
/// No audio, renderer or general collision/receiver simulation is installed.</summary>
public sealed class SourceOpeningNormalProgram
{
    public const string Fingerprint="7a0b4082070866b4a07091e390c1423e163e60b9433f666e65943cf0704665d6";
    private readonly JsonElement[] _rows;private readonly JsonElement _payload;private readonly int[] _times;private readonly float _reach;
    public int GuardDist{get;}
    private SourceGroundNormalBodyProgram? _groundBody;
    public const string NearLightFingerprint=SourceGroundNormalBodyProgram.Fingerprint+":near-light-v1";
    public const string KickLightFingerprint=NearLightFingerprint+":near-kick-v1:"+SourceOpeningRecoveryProgram.LowReceiverFingerprint;
    public const string FarKickFingerprint=KickLightFingerprint+":far-kick-v1";
    public const string HeavyFingerprint=FarKickFingerprint+":far-heavy-v1:"+SourceOpeningRecoveryProgram.HardReceiverFingerprint;
    public const string NearHeavyKickFingerprint=HeavyFingerprint+":near-heavy-kick-v1";
    public const string FarHeavyKickFingerprint=NearHeavyKickFingerprint+":far-heavy-kick-v1";
    public const string NearHeavyPunchFirstFingerprint=FarHeavyKickFingerprint+":near-heavy-punch-first-v1";
    public const string NearHeavyPunchFullFingerprint=NearHeavyPunchFirstFingerprint+":second-epoch-v1";
    internal bool NearHeavyPunchFullLinked{get;private init;}
    internal bool NearHeavyPunchFirstLinked{get;private init;}
    internal bool FarHeavyKickLinked{get;private init;}
    private int[]? _farHeavyKickTimes;
    internal bool NearHeavyKickLinked{get;private init;}
    private int[]? _nearHeavyKickTimes;
    internal bool HeavyLinked{get;private init;}
    private int[]? _heavyTimes;
    internal bool FarKickLinked{get;private init;}
    internal bool KickLightLinked{get;private init;}
    private int[]? _farKickTimes;
    internal static bool KickMarker(string? marker)=>marker==KickLightFingerprint||FarKickMarker(marker);
    internal static bool FarKickMarker(string? marker)=>marker==FarKickFingerprint||HeavyMarker(marker);
    internal static bool HeavyMarker(string? marker)=>marker==HeavyFingerprint||NearHeavyKickMarker(marker);
    internal static bool NearHeavyKickMarker(string? marker)=>marker==NearHeavyKickFingerprint||FarHeavyKickMarker(marker);
    internal static bool FarHeavyKickMarker(string? marker)=>marker==FarHeavyKickFingerprint||NearHeavyPunchMarker(marker);
    internal static bool NearHeavyPunchMarker(string? marker)=>marker==NearHeavyPunchFirstFingerprint||marker==NearHeavyPunchFullFingerprint;
    internal static bool NearMarker(string? marker)=>marker==NearLightFingerprint||KickMarker(marker);
    internal static bool MarkerOwnsState(int state,string? marker)=>IsLightState(state,NearMarker(marker),KickMarker(marker),FarKickMarker(marker),HeavyMarker(marker),NearHeavyKickMarker(marker),FarHeavyKickMarker(marker),NearHeavyPunchMarker(marker));
    internal static int TerminalAge(SourceOpeningContactPending h)
    {
        Need(h.Geometry!=null&&h.HitDef?.Pause is {Length:2},"Missing authored return-age clock.");
        return Math.Max(ReceiverReturnAge(h),ReturnAge(h));
    }
    internal bool NearLightLinked{get;private init;}
    private int[]? _kickTimes;
    internal static int ReceiverReturnAge(SourceOpeningContactPending h)=>h.HitDef.Pause[1]+h.HitDef.HitTime+2;
    internal static int ReceiveFiniteDuration(SourceOpeningContactPending h)=>h.ReceiverAnimType==2?3:5;
    internal static int PaidWriteSite(int state)=>state==215?10:state==240?9:state==210?6:5;
    internal static int HitAnimationType(int state)=>state is 210 or 215 or 245 or 240?2:0;
    internal static int SparkAnimation(int state)=>state is 210 or 215 or 245 or 240?6001:6000;
    internal static int[] AuthoredTimes(int state)=>state switch {200 or 205=>[3,4,5],215=>[3,3,7,7,8],235=>[1,3,5,3,4],230=>[2,3,3,3,4,4],210=>[2,3,8,8,9],245=>[1,2,3,3,4,5,5,6],240=>[1,2,2,2,2,2,2,3,3,3,3,3,3,3,4],_=>throw new ArgumentException("Unlinked authored light state")};
    internal static int ActiveElement(int state)=>state==240?8:state is 235 or 230 or 210 or 245?3:2;
    internal static int IdleElement(int state)=>state==215?4:state==245?5:ActiveElement(state)+1;
    internal static int Startup(int state)=>AuthoredTimes(state).Take(ActiveElement(state)-1).Sum();
    internal static int AttackEnd(int state)=>AuthoredTimes(state).Take(IdleElement(state)-1).Sum();
    internal static int Length(int state)=>AuthoredTimes(state).Sum();
    internal static int ReturnAge(SourceOpeningContactPending h)=>Length(h.Geometry.AttackAnim)-h.Geometry.AttackAir+h.HitDef.Pause[0];
    internal static int ReceiveAnim(SourceOpeningContactPending h)=>(h.ReceiverGroundType==2?5010:5000)+h.ReceiverAnimType;
    internal static int HitContactLimit(int state,bool kick)=>kick&&state==235?12:kick&&state==230?14:state is 210 or 240?25:state==245?26:state==215?22:9;
    internal string? GroundBodyFingerprint=>_groundBody==null?null:NearHeavyPunchFullLinked?NearHeavyPunchFullFingerprint:NearHeavyPunchFirstLinked?NearHeavyPunchFirstFingerprint:FarHeavyKickLinked?FarHeavyKickFingerprint:NearHeavyKickLinked?NearHeavyKickFingerprint:HeavyLinked?HeavyFingerprint:FarKickLinked?FarKickFingerprint:KickLightLinked?KickLightFingerprint:NearLightLinked?NearLightFingerprint:SourceGroundNormalBodyProgram.Fingerprint;
    internal bool OwnsState(int n)=>IsLightState(n,NearLightLinked,KickLightLinked,FarKickLinked,HeavyLinked,NearHeavyKickLinked,FarHeavyKickLinked,NearHeavyPunchFirstLinked);
    internal static bool IsLightState(int n,bool near,bool kick=false,bool farKick=false,bool heavy=false,bool nearHeavyKick=false,bool farHeavyKick=false,bool nearHeavyPunchFirst=false)=>n==200||near&&n==205||kick&&n==235||farKick&&n==230||heavy&&n==210||nearHeavyKick&&n==245||farHeavyKick&&n==240||nearHeavyPunchFirst&&n==215;
    public SourceOpeningNormalProgram WithGroundBody(byte[] product,bool nearLight=false,bool kickLight=false,bool farKick=false,bool heavy=false,bool nearHeavyKick=false,bool farHeavyKick=false,bool nearHeavyPunchFirst=false,bool nearHeavyPunchFull=false)
    {
        Need(_groundBody==null&&(!nearHeavyPunchFull||nearHeavyPunchFirst),"Source normal body already linked or missing first epoch.");
        // Preserve the independently pinned original geometry, AIR and collision host.
        var program=SourceGroundNormalBodyProgram.Parse(product,SourceGroundNormalBodyProgram.Fingerprint);
        int[]? k=null;int[]? fk=null;int[]? ht=null;int[]? nhk=null;int[]? fhk=null;
        if(kickLight){Need(nearLight,"Kick source requires prior near/far body binding.");using var d=JsonDocument.Parse(product);k=d.RootElement.GetProperty("actions").GetProperty("235").GetProperty("times").EnumerateArray().Select(x=>x.GetInt32()).ToArray();Need(k.SequenceEqual(AuthoredTimes(235)),"Unproved kick source clock.");}
        if(farKick){Need(kickLight,"Far kick requires the low receiver and prior near kick source.");using var d=JsonDocument.Parse(product);fk=d.RootElement.GetProperty("actions").GetProperty("230").GetProperty("times").EnumerateArray().Select(x=>x.GetInt32()).ToArray();Need(fk.SequenceEqual(AuthoredTimes(230)),"Unproved far kick source clock.");}
        if(heavy){
            Need(farKick,"Heavy source requires prior far kick binding.");
            using var d=JsonDocument.Parse(product);ht=d.RootElement.GetProperty("actions").GetProperty("210").GetProperty("times").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            var state=d.RootElement.GetProperty("states").EnumerateArray().Single(x=>N(x,"state")==210);
            var hit=state.GetProperty("rows").EnumerateArray().Single(x=>N(x,"site")==3).GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);
            Need(ht.SequenceEqual(AuthoredTimes(210))&&hit["animtype"]=="Hard"&&hit["sparkno"]=="s6001+ifelse(var(40),3,0)"&&hit["ground.type"]=="High"&&hit["ground.slidetime"]=="17"&&hit["ground.hittime"]=="17","Unproved hard normal source facts.");
        }
        if(nearHeavyKick){
            Need(heavy,"Near heavy kick requires prior hard body and receiver binding.");
            using var d=JsonDocument.Parse(product);nhk=d.RootElement.GetProperty("actions").GetProperty("245").GetProperty("times").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            var state=d.RootElement.GetProperty("states").EnumerateArray().Single(x=>N(x,"state")==245);
            var hit=state.GetProperty("rows").EnumerateArray().Single(x=>N(x,"site")==2).GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);
            Need(nhk.SequenceEqual(AuthoredTimes(245))&&hit["animtype"]=="Hard"&&hit["sparkno"]=="s6001+ifelse(var(40),3,0)"&&hit["ground.type"]=="High"&&hit["ground.slidetime"]=="17"&&hit["ground.hittime"]=="17","Unproved near heavy kick source facts.");
        }
        if(farHeavyKick){
            Need(nearHeavyKick,"Far heavy kick requires prior hard body and geometry.");
            using var d=JsonDocument.Parse(product);fhk=d.RootElement.GetProperty("actions").GetProperty("240").GetProperty("times").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            var state=d.RootElement.GetProperty("states").EnumerateArray().Single(x=>N(x,"state")==240);
            var rows=state.GetProperty("rows").EnumerateArray().ToArray();
            var hit=rows.Single(x=>N(x,"site")==6).GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);
            Need(fhk.SequenceEqual(AuthoredTimes(240))&&hit["animtype"]=="Hard"&&hit["sparkno"]=="s6001+ifelse(var(40),3,0)"&&hit["ground.type"]=="High"&&hit["ground.slidetime"]=="17"&&hit["ground.hittime"]=="17"&&new[]{1,4}.All(i=>S(rows[i],"kind")=="posadd"&&rows[i].GetProperty("params")[0][1].GetString()=="16"),"Unproved far heavy kick source facts.");
        }
        if(nearHeavyPunchFirst){
            Need(farHeavyKick,"Near heavy punch requires prior normal bindings.");
            using var d=JsonDocument.Parse(product);
            var times=d.RootElement.GetProperty("actions").GetProperty("215").GetProperty("times").EnumerateArray().Select(x=>x.GetInt32());
            var state=d.RootElement.GetProperty("states").EnumerateArray().Single(x=>N(x,"state")==215);
            var rows=state.GetProperty("rows").EnumerateArray().ToArray();
            var hit=rows.Single(x=>N(x,"site")==5).GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);
            Need(times.SequenceEqual(AuthoredTimes(215))&&S(rows[4],"kind")=="movehitreset"&&S(rows[6],"kind")=="hitdef"&&S(rows[10],"kind")=="varadd"&&hit["ground.velocity"]=="0"&&hit["animtype"]=="Hard"&&hit["sparkno"]=="s6001+ifelse(var(40),3,0)"&&hit["ground.hittime"]=="17","Unproved near heavy punch first segment authority.");
        }
        return new(_rows,_payload,_times,_reach,GuardDist){_groundBody=program,NearLightLinked=nearLight,KickLightLinked=kickLight,FarKickLinked=farKick,HeavyLinked=heavy,NearHeavyKickLinked=nearHeavyKick,FarHeavyKickLinked=farHeavyKick,NearHeavyPunchFirstLinked=nearHeavyPunchFirst,NearHeavyPunchFullLinked=nearHeavyPunchFull,_farHeavyKickTimes=fhk,_nearHeavyKickTimes=nhk,_kickTimes=k,_farKickTimes=fk,_heavyTimes=ht};
    }
    private SourceOpeningNormalProgram(JsonElement[] rows,JsonElement payload,int[] times,float reach,int guard){_rows=rows;_payload=payload;_times=times;_reach=reach;GuardDist=guard;}
    static void Need(bool ok,string why)=>SourceOrderedActorQueue.Require(ok,why);
    static string S(JsonElement x,string k)=>x.GetProperty(k).GetString()!;
    static int N(JsonElement x,string k)=>x.GetProperty(k).GetInt32();
    public static SourceOpeningNormalProgram Parse(byte[] bytes,string pin)
    {
        Need(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==pin,"Unreviewed authored normal product.");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;var h=d.GetProperty("header");
        Need(N(d,"format")==1&&N(d,"line")==15&&S(d,"ownerSha256")=="776d3c6ec592f81d4cc4041e9d0dbc6221e35966c511245daebbbb2a9c029bd2"&&S(d,"opening")==SourceOpeningRootPositiveProgram.Fingerprint&&N(d,"selectSite")==67&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign actual normal source.");
        Need(S(h,"type")=="S"&&S(h,"movetype")=="A"&&S(h,"physics")=="N"&&S(h,"anim")=="200"&&S(h,"ctrl")=="0"&&S(h,"velset")=="0,0"&&S(h,"poweradd")=="0"&&S(h,"facep2")=="1","Unproved authored attack header.");
        var rows=d.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
        Need(rows.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,8))&&rows.Select(x=>S(x,"kind")).SequenceEqual(new[]{"playsnd","playsnd","hitdef","hitdef","varadd","varadd","statetypeset","changestate"}),"Unproved authored normal rows.");
        var actions=d.GetProperty("actions");var times=actions.GetProperty("200").GetProperty("times").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        Need(times.SequenceEqual(new[]{3,4,5})&&N(d,"guardDist")==230,"Unproved authored normal AIR/distance.");
        static int Bound(JsonElement ac,string clsn,bool max){
            var x=ac.GetProperty("geometry").EnumerateArray().Select(e=>S(e,"source")).Where(s=>s.StartsWith(clsn+"[",StringComparison.OrdinalIgnoreCase)).Select(s=>s.Split('=')[1].Split(',').Select(v=>int.Parse(v.Trim(),CultureInfo.InvariantCulture)).ToArray());
            return max?x.Max(a=>Math.Max(a[0],a[2])):x.Min(a=>Math.Min(a[0],a[2]));
        }
        int reach=Bound(actions.GetProperty("200"),"Clsn1",true)-Math.Min(Bound(actions.GetProperty("0"),"Clsn2",false),Bound(actions.GetProperty("1"),"Clsn2",false));
        Need(reach==79,"Unproved authored disjoint box support.");return new(rows,d.GetProperty("payload").Clone(),times,reach,N(d,"guardDist"));
    }
    internal int ContactSpark(int var40,int state=200)
    {
        var p=_rows[2].GetProperty("params").EnumerateArray().ToDictionary(e=>e[0].GetString()!,e=>e[1].GetString()!);
        Need(p["sparkno"]=="s6000+ifelse(var(40),3,0)"&&var40==0,"Unproved source spark selector");
        Need(state!=210||HeavyLinked,"Unlinked hard hit spark.");Need(state!=245||NearHeavyKickLinked,"Unlinked near heavy kick spark.");Need(state!=240||FarHeavyKickLinked,"Unlinked far heavy kick spark.");Need(state!=215||NearHeavyPunchFirstLinked,"Unlinked near heavy punch spark.");return SparkAnimation(state)+(var40!=0?3:0);
    }
    public bool OwnsAir(int anim)=>OwnsState(anim);
    public int Count=>_times.Length;
    private int[] Times(int anim)=>anim==215&&NearHeavyPunchFirstLinked?AuthoredTimes(215):anim==240&&FarHeavyKickLinked?_farHeavyKickTimes!:anim==245&&NearHeavyKickLinked?_nearHeavyKickTimes!:anim==210&&HeavyLinked?_heavyTimes!:anim==230&&FarKickLinked?_farKickTimes!:anim==235&&KickLightLinked?_kickTimes!:OwnsState(anim)?_times:throw new ArgumentException("Unlinked normal animation");
    public int CountFor(int anim)=>Times(anim).Length;
    public int ElemTimeFor(int anim,int air,int n){var t=Times(anim);Need(air>=0&&air<=t.Sum()&&n>=1&&n<=t.Length,"Unproved normal AIR.");return air-t.Take(n-1).Sum();}
    public int AnimTimeFor(int anim,int air){var t=Times(anim);Need(air>=0&&air<=t.Sum(),"Unproved normal AIR clock.");return air-t.Sum();}
    public int AdvanceAirFor(int anim,int air){_=AnimTimeFor(anim,air);return Math.Min(Times(anim).Sum(),checked(air+1));}
    public int ElemTime(int air,int n){Need(air is >=0 and <=12&&n>=1&&n<=Count,"Unproved normal AIR.");return air-_times.Take(n-1).Sum();}
    public int AnimTime(int air){Need(air is >=0 and <=12,"Unproved normal AIR clock.");return air-_times.Sum();}
    public int AdvanceAir(int air){_=AnimTime(air);return Math.Min(12,checked(air+1));}
    public void RequireWhiff(float distance){Need(float.IsFinite(distance)&&distance>_reach&&distance<GuardDist,"Unproved normal whiff collision/guard geometry.");}
    internal SourceOpeningNormalReceipt Run(SourceOpeningOwnedCursor c,SourceOpeningNegativeOneReceipt n,SourceOpeningNormalState state,int config0,string peerMove,float distance,string move,SourceOpeningContactProgram? contact=null,bool hitpause=false,bool alreadyPaid=false,int moveContact=0,bool recovery=false,bool continuation=false,int facing=1)
    {
        Need(OwnsState(n.State)&&(n.Bank.Vars[59]==-1||FarHeavyKickLinked&&n.State==240&&n.Time<=1&&n.Bank.Vars[59]==0)&&(peerMove=="I"||(hitpause||alreadyPaid)&&peerMove=="H")&&state.Entries>=0&&state.Entries<=(continuation?2:1)&&state.Draws==state.Entries,"Unproved actual human normal boundary.");if(contact==null)RequireWhiff(distance);else if(recovery&&alreadyPaid)Need(float.IsFinite(distance)&&distance>(NearLightLinked?35:46)&&distance<160,"Unproved recovery separation.");else if(continuation)contact.RequireContinuationRange(distance);else contact.RequireApproach(distance,n.State==240);
        bool entry=!OwnsState(c.State);Need(n.State!=215||NearHeavyPunchFirstLinked&&(distance==41.984375f||NearHeavyPunchFullLinked&&alreadyPaid&&c.Air>=7&&distance>35&&distance<160)&&(entry?state.Entries==0:c.Air<=(NearHeavyPunchFullLinked?28:6)),"Unproved near heavy punch epoch range or clock.");Need(!entry||n.State!=240||FarHeavyKickLinked&&distance==80&&state.Entries==0,"Unproved far heavy kick entry distance.");Need(entry?c.State==0&&c.Ctrl&&n.Time==0&&state.Entries<(continuation?2:1):c.State==n.State&&!c.Ctrl&&n.Time==c.Time&&state.Entries>=1,"Unproved actual normal entry/clock.");
        var before=entry?c with{State=n.State,Time=0,Anim=n.State,Air=0,AnimTime=AnimTimeFor(n.State,0),Ctrl=false}:c;
        Need((state.BodyOnce!=null)==(_groundBody!=null),"Foreign source body persistence binding.");
        if(entry){state=state with{Entries=state.Entries+1,HitDef=null,BodyOnce=_groundBody==null?null:[]};move="A";}
        if(_groundBody!=null){
            // Q169 links the generic source body into the already differential-
            // verified State 200 scheduler, without widening selection, collision
            // or receiver eligibility to the seven not-yet-linked bodies.
            Need(continuation&&facing is -1 or 1&&OwnsState(before.State)&&before.Anim==before.State,"Unlinked general normal host domain.");
            var r=_groundBody.Run(new(before.State,before.Time,before.Anim,before.Air,move,facing,n.Seed,n.Bank,config0,2,peerMove,hitpause,moveContact,moveContact,0,0,state.BodyOnce!));
            bool shift=before.State==240&&before.Air==28&&!hitpause;
            bool reset=NearHeavyPunchFullLinked&&before.State==215&&before.Air==6&&!hitpause&&alreadyPaid&&moveContact==3;
            Need(!reset||r.Fired.Contains(4)&&r.Hits is {Length:1}&&r.Hits[0].Site==6&&r.Contact==0&&r.Hit==0,"Unproved second authored HitDef reset.");
            Need(r.Anim==before.Anim&&r.Air==before.Air&&r.PositionDelta==(shift?32*facing:0)&&(!shift||FarHeavyKickLinked&&r.Fired.Contains(1)&&r.Fired.Contains(4))&&r.Contact==(reset?0:moveContact)&&r.Hit==(reset?0:moveContact)&&r.Guarded==0&&r.Reversed==0&&r.RngDraws.Length==(entry?1:0),"Unproved source 200 body successor.");
            var hitDefs=r.Hits.Select(h=>h.Definition).ToArray();
            var next=state with{Draws=checked(state.Draws+r.RngDraws.Length),HitDef=r.ReturnRequested?null:hitDefs.LastOrDefault()??state.HitDef,BodyOnce=r.ReturnRequested?[]:r.Once};
            var successor=r.ReturnRequested?before with{State=0,Time=0,Ctrl=true}:before;
            return new(before,successor,r.Bank,r.Seed,r.Move,r.Fired,r.Sounds,r.RngDraws,hitDefs,next,r.ReturnRequested,r.PositionDelta);
        }
        var bank=new SourceOpeningBank((int[])n.Bank.Vars.Clone(),(float[])n.Bank.Floats.Clone());int seed=n.Seed;var fired=new List<int>();var sounds=new List<SourceOpeningNormalSound>();var draws=new List<SourceOpeningRootDraw>();var hits=new List<SourceOpeningNormalHitDef>();bool returned=false;
        double Eval(JsonElement e,int site){
            var k=S(e,"kind");var v=S(e,"value");var a=e.GetProperty("args");double A(int i)=>Eval(a[i],site);
            if(k=="number")return double.Parse(v,CultureInfo.InvariantCulture);
            if(k=="symbol")return v switch{"random"=>Random(site),"animelem"=>throw new ArgumentException("Unlinked bare element."),"animtime"=>before.AnimTime,"roundstate"=>2,"movecontact" or "movehit"=>moveContact,"moveguarded" or "movereversed"=>0,_=>throw new ArgumentException("Unlinked normal symbol "+v)};
            if(k=="legacy-animelem"){Need(v=="=","Unproved normal element comparator.");return ElemTime(before.Air,(int)A(0))==(int)A(1)?1:0;}
            if(k=="unary"){double x=A(0);return v switch{"!"=>x==0?1:0,"-"=>-x,_=>throw new ArgumentException("Unlinked unary.")};}
            if(k=="assign"){Need(v==":="&&S(a[0],"kind")=="call"&&S(a[0],"value")=="var"&&S(a[0].GetProperty("args")[0],"value")=="28","Unproved normal guard assignment.");return bank.Vars[28]=checked((int)A(1));}
            if(k=="call")return v switch{"animelemtime"=>ElemTime(before.Air,(int)A(0)),"var"=>bank.Vars[(int)A(0)],"fvar"=>bank.Floats[(int)A(0)],"ifelse"=>A(0)!=0?A(1):A(2),"floor"=>MathF.Floor((float)A(0)),_=>throw new ArgumentException("Unlinked normal call "+v)};
            if(k=="redirect"){Need(S(a[0],"value")=="helper"&&S(a[0].GetProperty("args")[0],"value")=="40000"&&S(a[1],"value")=="var"&&S(a[1].GetProperty("args")[0],"value")=="0","Unproved normal helper query.");return config0;}
            Need(k=="binary","Unproved normal AST "+k);
            if(S(a[0],"kind")=="symbol"&&S(a[0],"value")=="p2movetype"){Need(v=="="&&S(a[1],"value")=="H","Unproved normal peer movement compare.");return peerMove=="H"?1:0;}
            double x0=A(0);if(v=="&&")return x0!=0&&A(1)!=0?1:0;if(v=="||")return x0!=0||A(1)!=0?1:0;double x1=A(1);
            return v switch{"="=>x0==x1?1:0,"!="=>x0!=x1?1:0,"<"=>x0<x1?1:0,">"=>x0>x1?1:0,">="=>x0>=x1?1:0,"<="=>x0<=x1?1:0,"+"=>(float)x0+(float)x1,"-"=>(float)x0-(float)x1,"*"=>(float)x0*(float)x1,"/"=>(float)x0/(float)x1,_=>throw new ArgumentException("Unproved normal operation "+v)};
        }
        int Random(int site){int prior=seed,q=seed/127773;seed=checked((seed-q*127773)*16807-q*2836);if(seed<=0)seed+=int.MaxValue-(seed==0?1:0);int val=seed/(int.MaxValue/1000+1);draws.Add(new(site,prior,seed,0,999,val));return val;}
        int[] Num(string k,int site)=>_payload.GetProperty(k).EnumerateArray().Select(e=>checked((int)Eval(e,site))).ToArray();
        float[] Vel(string k,int site){var a=_payload.GetProperty(k).EnumerateArray().Select(e=>(float)Eval(e,site)).ToList();while(a.Count<3)a.Add(0);return a.ToArray();}
        foreach(var row in _rows){int site=N(row,"site");if(alreadyPaid&&site==5){Need(row.GetProperty("params").EnumerateArray().Any(x=>x[0].GetString()=="persistent"&&x[1].GetString()=="0"),"Missing once-only paused normal row");continue;}if(hitpause&&!row.GetProperty("params").EnumerateArray().Any(x=>x[0].GetString()=="ignorehitpause"&&x[1].GetString()=="1"))continue;if(!row.GetProperty("all").EnumerateArray().All(e=>Eval(e,site)!=0)||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Eval(e,site)!=0)))continue;
            var p=row.GetProperty("params").EnumerateArray().ToDictionary(e=>e[0].GetString()!,e=>e[1].GetString()!);fired.Add(site);
            switch(S(row,"kind")){
                case "playsnd":var a=p["value"][1..].Split(',');sounds.Add(new(site,int.Parse(a[0]),int.Parse(a[1])));break;
                case "hitdef":Need(site==2&&p["attr"]=="S, NA"&&p["hitflag"]=="MAF"&&p["guardflag"]=="M"&&p["ground.type"]=="High","Unproved active normal HitDef.");var damage=Num("damage",site);var h=new SourceOpeningNormalHitDef(65,23,3,damage[0],damage[1],Num("getpower",site)[0],Num("givepower",site)[0],Num("pausetime",site),Num("guard.pausetime",site),1,Num("ground.slidetime",site)[0],Num("ground.hittime",site)[0],Vel("ground.velocity",site),Vel("air.velocity",site),Num("id",site)[0]);hits.Add(h);state=state with{HitDef=h};break;
                case "varadd":Need(hitpause&&site==5&&p["fvar(13)"]=="floor((4-var(21))*fvar(16))","Unproved normal paused bank write.");bank.Floats[13]+=MathF.Floor((4-bank.Vars[21])*bank.Floats[16]);break;
                case "statetypeset":Need(p["movetype"]=="I","Unlinked normal recovery move type.");move="I";break;
                case "changestate":Need(p["value"]=="0"&&p["ctrl"]=="1","Unlinked normal return.");returned=true;state=state with{HitDef=null};break;
                default:throw new ArgumentException("Unlinked normal controller reached: "+site);
            }
            if(returned)break;
        }
        Need(draws.Count==(entry?1:0),"Unproved extra normal source random.");state=state with{Draws=checked(state.Draws+draws.Count)};
        var body=returned?before with{State=0,Time=0,Ctrl=true}:before;
        return new(before,body,bank,seed,move,fired.ToArray(),sounds.ToArray(),draws.ToArray(),hits.ToArray(),state,returned);
    }
}
