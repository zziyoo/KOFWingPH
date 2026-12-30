using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

// Actual source actor, after native command observation. The slice is
// stationary/control-owned or native walking, no collision or global pause.
public sealed record SourceActualNeutralFrame(string Owner,int State,int PreviousState,int Time,int Animation,int AirTime,
    int Facing,uint PositionX,uint VelocityX,int Power,IReadOnlyList<int> Variables)
{
    public IReadOnlyList<int> Variables {get;init;}=Array.AsReadOnly(Variables.ToArray());
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceActualAttackFrame? Attack {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceActualHit? Hit {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ContactFreeze {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceOwnedGlobalState? Owned {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceHelperEpoch? PrecedingHelper {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceContactSignals? Signals {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceStandingBlock? Block {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceExchange? Exchanges {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceLaunch? CompletedLaunch {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourcePursuit? Pursuit {get;init;}
    private IReadOnlyList<SourceActualHit>? _session;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceActualHit>? Session {get=>_session;init=>_session=value is null?null:Array.AsReadOnly(value.ToArray());}
}
public sealed record SourceActualAttackFrame(int EntryFrame,int Juggle,int SpritePriority,int HitDefSite,bool HitDefActive=false,int? ActivatedFrame=null);
public sealed record SourceActualRequest(int Seat,int State,int Site,string Kind,int Group=0,int Sample=0,int Channel=0)
{ public NewKOF.BattleCore.Simulation.ActualSourceAuxCue? Aux {get;init;} }
public sealed record SourceActualNeutralPair(SourceActualNeutralFrame P1,SourceActualNeutralFrame P2,SourceRandomState Random,int Frame);
/// <summary>Observed publication order. Never consulted by the simulation.</summary>
public readonly record struct SourceContactWrite(string Kind,int Seat,int Value,int Target=-1,
    int Priority=0,bool Helper=false)
{
    // Keep the previous constructor, deconstruction and JSON for old observers.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ActorId {get;init;}
}

public sealed record SourceActualNeutralStep(SourceActualNeutralPair After,int EvaluatedSites,int TriggerReads,int VariableWrites,int RandomReads,int StateChanges,int AnimationWrites)
{
    [System.Text.Json.Serialization.JsonIgnore]
    internal SourceBodyPush? BodyPush {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<SourceContactWrite> ContactWrites {get;init;}=[];
    public IReadOnlyList<SourceActualRequest> Requests {get;init;}=[];
}
public sealed partial class SourceActualNeutralProgram
{
    private string _owner;
    private readonly string _archiveSha256;
    private readonly SourceCommonWalkProgram? _publicWalk;
    private SourceCommonWalkProgram _walk => _publicWalk ?? throw new ArgumentException("No external walking library.");
    private readonly Dictionary<int,JsonElement> _states=new();
    private readonly HashSet<string> _commands;
    internal int SourceLife {get;}
    internal int SourceFront {get;}
    internal int SourceBack {get;}
    internal int ForwardTapWindow {get;}
    internal int BackTapWindow {get;}
    internal bool HasHorizontalInputProof {get;}
    internal bool HasQuietSource {get;private set;}
    internal bool HasQuietWalk {get;private set;}
    internal bool HasQuietAttack {get;private set;}
    internal bool HasQuietContact {get;private set;}
    internal bool HasQuietSettlement {get;private set;}
    internal bool HasQuietRecovery {get;private set;}
    internal bool HasQuietNear {get;private set;}
    internal bool HasQuietSession {get;private set;}
    private int QuietTickLimit=>HasQuietSession?600:HasQuietWalk?112:30;
    private SourceCommonStateProgram? _quietStand;
    private int _quietPowerLimit;
    internal bool HasNormalAttack {get;}
    internal int AttackState {get;private set;}=200;
    internal string AttackEdge=>AttackState==230?"a":"x";
    internal string AttackHold=> (HasQuietAttack?"hold":"hold_")+AttackEdge;
    internal int AttackProfile=>HasNormalSet?(HasQuietRecovery?(HasQuietSession?57:56):_profiles!.ContainsKey(201)?49:48):AttackState==200?0:AttackState;
    internal int QuietFrames {get;}
    private int[] _attackDurations=[];
    private int _activationTick,_hitSite,_juggle,_priority;
    private const string AnimationSource="6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2";
    private int Duration(int a)=>HasWallWalk && !HasQuietSource && a is 10 or 12?
        _launch!.Low!.Durations[a]:_standingGuard!=null && a is >=120 and <=151?
        _contactAir[a].Durations.Sum():a==AttackState&&HasNormalAttack?_attackDurations.Sum():_ownedMotion?.Duration(a)??_walk.Duration(a);
    internal string Owner=>_owner;
    static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    static float F(uint x)=>BitConverter.UInt32BitsToSingle(x);
    static bool Hash(string? x)=>x is {Length:64}&&x.All(Uri.IsHexDigit);
    public static SourceActualNeutralProgram Parse(JsonElement doc)=>doc.TryGetProperty("actualNormalSet",out _)?ParseSet(doc):new(doc);
    private SourceActualNeutralProgram(JsonElement d)
    {
        HasQuietSource=d.TryGetProperty("quietInput",out var quiet);
        if(d.GetProperty("format").GetInt32()!=1||d.GetProperty("dependencyClosed").GetBoolean()||d.GetProperty("finalLinked").GetBoolean()||
            d.GetProperty("charSha256").GetString()!="57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed"||
            d.GetProperty("compilerSha256").GetString()!="34d82a65dac5e51077781833ef0c76f3a6790216dfd71a7afcb9237dc2adf6fb"||
            d.GetProperty("bytecodeSha256").GetString()!="919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8"||
            !new[]{"archiveSha256","definitionSha256","airSha256"}.All(k=>Hash(d.GetProperty(k).GetString()))||
            !(HasQuietSource?d.GetProperty("version").GetString()=="absent":System.Text.RegularExpressions.Regex.IsMatch(d.GetProperty("version").GetString()??"",@"^\d{2},\d{2},\d{4}[a-z]?$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))||
            !d.GetProperty("localcoord").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{320,240}))
            throw new ArgumentException("Unproved actual neutral source scope.");
        _owner=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(d)));
        _archiveSha256=d.GetProperty("archiveSha256").GetString()!;
        _publicWalk=SourceCommonWalkProgram.Parse(d.GetProperty("walk"));
        _commands=d.GetProperty("commands").EnumerateArray().Select(x=>x.GetString()!).ToHashSet(StringComparer.Ordinal);
        if(_commands.Count is <1 or >512||_commands.Any(string.IsNullOrWhiteSpace))throw new ArgumentException("Unproved source command inventory.");
        if(HasQuietSource)
        {
            HasQuietSession=quiet.GetProperty("scope").GetString() is "human-near-normal-session-v1" or "human-normal-session-v1";
            HasQuietNear=quiet.GetProperty("scope").GetString() is "human-near-normal-session-v1" or "human-stationary-near-normal-recovery-v1";
            HasQuietRecovery=HasQuietSession||HasQuietNear||quiet.GetProperty("scope").GetString()=="human-stationary-normal-recovery-v1";
            HasQuietSettlement=HasQuietRecovery||quiet.GetProperty("scope").GetString()=="human-stationary-normal-settlement-v1";
            HasQuietContact=HasQuietSettlement||quiet.GetProperty("scope").GetString()=="human-stationary-normal-contact-v1";
            HasQuietAttack=HasQuietContact||quiet.GetProperty("scope").GetString()=="human-horizontal-normal-public-stand-walk-v1";
            HasQuietWalk=HasQuietAttack||quiet.GetProperty("scope").GetString()=="human-horizontal-public-stand-walk-v1";
            if(!HasQuietWalk&&quiet.GetProperty("scope").GetString()!="human-empty-input-public-stand-v1"||
                quiet.GetProperty("versionSourceSha256").GetString()!="1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b"||
                quiet.GetProperty("inputSha256").GetString()!="8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37"||
                d.TryGetProperty("horizontalInput",out _)||d.TryGetProperty("normalAttack",out _)!=HasQuietAttack||
                !quiet.GetProperty("effectAir").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{6000,6001}))
                throw new ArgumentException("Unproved quiet owner manifest.");
            var carrier=quiet.GetProperty("carrier");
            SourceLife=carrier.GetProperty("life").GetInt32();SourceFront=carrier.GetProperty("front").GetInt32();SourceBack=carrier.GetProperty("back").GetInt32();
            _quietPowerLimit=carrier.GetProperty("power").GetInt32();
            if(SourceLife is <1 or >10000||SourceFront is <1 or >40||SourceBack is <1 or >40||_quietPowerLimit is <1 or >10000||
                !Hash(carrier.GetProperty("sha256").GetString()))throw new ArgumentException("Unproved quiet carrier.");
            var rows=quiet.GetProperty("commands").EnumerateArray().ToArray();
            if(!rows.Select(x=>x.GetProperty("name").GetString()!).ToHashSet(StringComparer.Ordinal).SetEquals(_commands)||
                rows.Any(x=>!Hash(x.GetProperty("sha256").GetString())||x.GetProperty("line").GetInt32()<1))
                throw new ArgumentException("Unproved quiet command inventory.");
            if(HasQuietWalk)
            {
                int hf=0,hb=0,ff=0,bb=0,ai=0;
                foreach(var row in rows)
                {
                    string name=row.GetProperty("name").GetString()!;var time=row.GetProperty("time");
                    int? n=time.ValueKind==JsonValueKind.Null?null:time.GetInt32();
                    switch(row.GetProperty("kind").GetString())
                    {
                        case "hold-forward" when name=="holdfwd"&&n==1:hf++;break;
                        case "hold-back" when name=="holdback"&&n==1:hb++;break;
                        case "double-forward" when name=="FF"&&n==10:ff++;break;
                        case "double-back" when name=="BB"&&n==10:bb++;break;
                        case "repeated-ai" when name is "AI7" or "AI9" or "AI25" or "AI27" && n==0:ai++;break;
                        case "button":case "vertical":break;
                        default:throw new ArgumentException("Unproved quiet horizontal CMD inventory.");
                    }
                }
                if(hf!=1||hb!=1||ff!=1||bb!=1||ai!=4)throw new ArgumentException("Incomplete quiet horizontal CMD proof.");
                ForwardTapWindow=BackTapWindow=10;
            }
            _quietStand=SourceCommonStateProgram.Parse(quiet.GetProperty("standing"));
        }
        if(d.TryGetProperty("horizontalInput",out var horizontal))
        {
            if(horizontal.GetProperty("inputSha256").GetString()!="8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37")throw new ArgumentException("Unproved native horizontal input source.");
            var carrier=horizontal.GetProperty("carrier");
            SourceLife=carrier.GetProperty("life").GetInt32();SourceFront=carrier.GetProperty("front").GetInt32();SourceBack=carrier.GetProperty("back").GetInt32();
            if(!Hash(carrier.GetProperty("sha256").GetString())||string.IsNullOrWhiteSpace(carrier.GetProperty("file").GetString())||
                SourceLife is <1 or >10000||SourceFront is <1 or >40||SourceBack is <1 or >40||carrier.GetProperty("power").GetInt32()!=3000)
                throw new ArgumentException("Unproved actual carrier source.");
            var recognized=new HashSet<string>(StringComparer.Ordinal);var coords=new HashSet<(string,int)>();
            int holdF=0,holdB=0,f=0,b=0;
            foreach(var c in horizontal.GetProperty("commands").EnumerateArray())
            {
                string name=c.GetProperty("name").GetString()!;
                int line=c.GetProperty("line").GetInt32();string file=c.GetProperty("file").GetString()!;
                if(!_commands.Contains(name)||line<1||string.IsNullOrWhiteSpace(file)||!coords.Add((file,line))||!Hash(c.GetProperty("sha256").GetString()))
                    throw new ArgumentException("Unproved actual CMD site.");
                recognized.Add(name);var kind=c.GetProperty("kind").GetString();
                int? time=c.GetProperty("time").ValueKind==JsonValueKind.Null?null:c.GetProperty("time").GetInt32();
                switch(kind)
                {
                    case "button":case "vertical":break;
                    case "hold-forward" when name=="holdfwd"&&time==1:holdF++;break;
                    case "hold-back" when name=="holdback"&&time==1:holdB++;break;
                    case "double-forward" when time is >=1 and <=120:f=Math.Max(f,time.Value);break;
                    case "double-back" when time is >=1 and <=120:b=Math.Max(b,time.Value);break;
                    default:throw new ArgumentException("Unproved actual horizontal recognition.");
                }
            }
            if(!recognized.SetEquals(_commands)||holdF!=1||holdB!=1||f==0||b==0)
                throw new ArgumentException("Incomplete actual CMD proof.");
            ForwardTapWindow=f;BackTapWindow=b;HasHorizontalInputProof=true;
        }
        if(d.TryGetProperty("normalAttack",out var normal))
        {
            var header=normal.GetProperty("header");
            AttackState=header.GetProperty("state").GetInt32();
            if(AttackState is not(200 or 201 or 230)&&!(HasQuietNear&&AttackState==205)||((AttackState!=200&&!HasQuietNear)?(!normal.TryGetProperty("attackButton",out var button)||button.GetString()!=AttackEdge):normal.TryGetProperty("attackButton",out _)))
                throw new ArgumentException("Unproved actual attack profile.");
            if(!HasHorizontalInputProof&&!HasQuietAttack||normal.GetProperty("animationSourceSha256").GetString()!=AnimationSource||normal.GetProperty("versionSourceSha256").GetString()!="1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b"||
                header.GetProperty("animation").GetInt32()!=AttackState||header.GetProperty("ctrl").GetBoolean()||
                header.GetProperty("powerAdd").GetInt32()!=0||!header.GetProperty("velocity").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{0,0})||
                normal.GetProperty("maxAttackReach").GetInt32() is <1 or >120||normal.GetProperty("maxHurtReach").GetInt32() is <1 or >120||
                normal.GetProperty("maxAttackReach").GetInt32()+normal.GetProperty("maxHurtReach").GetInt32()>=240||
                (_attackDistance=normal.GetProperty("attackDistance").GetInt32())+SourceFront*2>=240)
                throw new ArgumentException("Unproved far whiff header/geometry.");
            _juggle=header.GetProperty("juggle").GetInt32();_priority=header.GetProperty("spritePriority").GetInt32();
            _attackDurations=normal.GetProperty("durations").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            if(_attackDurations.Length is <2 or >128||_attackDurations.Any(v=>v<=0||v>600)||_attackDurations.Sum()>600)
                throw new ArgumentException("Unproved normal attack AIR.");
            QuietFrames=normal.GetProperty("quietFrames").GetInt32();
            var cmd=normal.GetProperty("commands").EnumerateArray().ToArray();
            if(QuietFrames is <16 or >301||!cmd.Select(x=>x.GetProperty("name").GetString()!).ToHashSet(StringComparer.Ordinal).SetEquals(_commands)||
                cmd.Count(x=>x.GetProperty("kind").GetString()=="edge"&&x.GetProperty("name").GetString()==AttackEdge)!=1||
                cmd.Count(x=>x.GetProperty("kind").GetString()=="hold"&&x.GetProperty("name").GetString()==AttackHold)!=1||
                cmd.Any(x=>x.GetProperty("kind").GetString() is not("edge" or "hold" or "direction" or "other-button")&&!(HasQuietAttack&&x.GetProperty("kind").GetString()=="repeated-ai-x"&&x.GetProperty("name").GetString() is "AI3" or "AI13" or "AI21" or "AI31")))
                throw new ArgumentException("Unproved isolated x command inventory.");
            if(HasQuietAttack)
            {
                var proof=normal.GetProperty("ownSoundProof");
                if(normal.TryGetProperty("contactGeometry",out _)!=HasQuietContact||normal.TryGetProperty("settlement",out _)!=HasQuietSettlement||QuietFrames!=36||AttackState!=(HasQuietNear?205:200)||proof.GetProperty("src/compiler_functions.go").GetString()!="9a970c936abab09906305d6b81017111b52c4b05abca2dc99b7c201bf3604a96"||proof.GetProperty("src/sound.go").GetString()!="8648f1a497f1e2795b83f740de58e204b77152fbe386629247b17178a3b75925"||cmd.Count(x=>x.GetProperty("kind").GetString()=="repeated-ai-x")!=4)throw new ArgumentException("Unproved quiet attack input/sound defaults.");
            }
            HasNormalAttack=true;
        }
        foreach(var row in d.GetProperty("states").EnumerateArray())
        {
            int id=row.GetProperty("state").GetInt32();
            if((id is not(-3 or -2 or -1 or 0)&&!(HasNormalAttack&&id==AttackState))||!Hash(row.GetProperty("sha256").GetString())||row.GetProperty("line").GetInt32()<1||
                !_states.TryAdd(id,row.GetProperty("controllers").Clone()))throw new ArgumentException("Unproved source state inventory.");
            var sites=_states[id];
            if(sites.GetArrayLength() is <1 or >512)throw new ArgumentException("Unproved source controller inventory.");
            int last=row.GetProperty("line").GetInt32();
            foreach(var c in sites.EnumerateArray())
            {
                if(c.GetProperty("file").GetString()!=row.GetProperty("file").GetString()||c.GetProperty("sha256").GetString()!=row.GetProperty("sha256").GetString()||
                    c.GetProperty("line").GetInt32()<=last||c.GetProperty("persistent").GetInt32() is <0 or >1||
                    c.GetProperty("groups").GetArrayLength() is <1 or >128)throw new ArgumentException("Unproved ordered source controller.");
                last=c.GetProperty("line").GetInt32();
            }
        }
        if(_states.Count!=(HasQuietSource?(HasQuietAttack?4:3):HasNormalAttack?5:4)||HasQuietSource&&_states.ContainsKey(0))throw new ArgumentException("Missing earlier root phase.");
        if(HasNormalAttack)
        {
            var a=_states[AttackState];if(!a.EnumerateArray().Select(c=>c.GetProperty("kind").GetString()).SequenceEqual(HasQuietAttack?new[]{"hitdef","playsnd","playsnd","changestate"}:new[]{"hitdef","changestate"}))
                throw new ArgumentException("Unproved normal attack body.");
            var h=a[0];var g=h.GetProperty("groups");
            if(h.GetProperty("all").GetArrayLength()!=0||g.GetArrayLength()!=1||g[0].GetArrayLength()!=1)throw new ArgumentException("Unproved HitDef activation.");
            var expr=g[0][0];var args=expr.GetProperty("args");
            int elem=1;
            if(args.GetArrayLength()!=2||(HasQuietAttack?expr.GetProperty("kind").GetString()!="binary"||args[0].GetProperty("kind").GetString()!="symbol"||args[0].GetProperty("value").GetString()!="time":expr.GetProperty("kind").GetString()!="legacy-animelem"||!int.TryParse(args[0].GetProperty("value").GetString(),out elem)||elem<1||elem>_attackDurations.Length)||expr.GetProperty("value").GetString()!="="||
                args[1].GetProperty("value").GetString()!="0"||
                !Hash(h.GetProperty("effect").GetProperty("sourcePayloadSha256").GetString()))
                throw new ArgumentException("Unproved original HitDef site.");
            var effect=h.GetProperty("effect");
            var authored=effect.GetProperty("payload").EnumerateObject().ToDictionary(x=>x.Name,x=>x.Value.GetString(),StringComparer.Ordinal);
            var ordered=new SortedDictionary<string,string?>(authored,StringComparer.Ordinal);
            string payloadHash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(ordered)));
            if(!payloadHash.Equals(effect.GetProperty("sourcePayloadSha256").GetString(),StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Actual normal HitDef literal receipt drift.");
            _activationTick=_attackDurations.Take(elem-1).Sum();_hitSite=h.GetProperty("line").GetInt32();
            if(d.GetProperty("normalAttack").TryGetProperty("contactGeometry",out var contact))
            {
                if(HasQuietContact&&(authored["hitflag"]?.ToUpperInvariant()!="MAF"||authored["attr"]?.Replace(" ","").ToUpperInvariant()!="S,NA"||
                    !System.Text.RegularExpressions.Regex.IsMatch(authored["priority"]??"",@"^\d+\s*,\s*hit$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)||contact.TryGetProperty("sessionWalk",out _)!=HasQuietSession))
                    throw new ArgumentException("Unproved quiet contact eligibility.");
                _contactPayloadSha=payloadHash;
                ParseContactGeometry(contact);
                if(_sizeDisjoint&&contact.GetProperty("sizeDisjoint").GetProperty("ownerSha256").GetString()!=d.GetProperty(HasQuietContact?"quietInput":"horizontalInput").GetProperty("carrier").GetProperty("sha256").GetString())throw new ArgumentException("Actual standing size owner drift.");
                if(d.GetProperty("normalAttack").TryGetProperty("settlement",out var settlement))ParseSettlement(settlement,authored,d);
            }
        }
        if(AttackState!=200&&!HasQuietNear&&!HasContactSession)throw new ArgumentException("Alternate attack requires proved session.");
    }
    public SourceActualNeutralFrame Enter(int facing,float position,int[] bank,int power=0,int previous=0)
    {
        if(_battle!=null||HasPublicEntry)throw new ArgumentException("First round requires its opening host.");
        if(HasQuietSource&&(power!=0||previous!=0||bank.Any(x=>x!=0)))throw new ArgumentException("Unproved quiet initial source bank.");
        var f=new SourceActualNeutralFrame(_owner,0,previous,0,0,0,facing,Bits(position),0,power,Array.AsReadOnly(bank.ToArray()));
        if(HasOwnedRoot)
        {
            if(power!=0||previous!=0||bank.Any(x=>x!=0))throw new ArgumentException("Unproved initial owned bank.");
            f=f with{Owned=SourceOwnedGlobalState.Empty};
        }
        Validate(f);return f;
    }
    internal void Validate(SourceActualNeutralFrame f)=>ForRoot(f).ValidateSingle(f);
    private void ValidateSingle(SourceActualNeutralFrame f)
    {
        if(!HasContinuous && (f.Exchanges!=null || f.Hit?.Origin?.Mutual==true) || !HasCastSession && (f.PrecedingHelper!=null || f.Signals!=null || f.Block!=null))
            throw new ArgumentException("Unexpected prior helper receipt.");
        if(HasOwnedRoot!=(f.Owned!=null))throw new ArgumentException("Owned state scope mismatch.");
        f.Owned?.Validate(f);
        // The paid cast can leave less than one stock. Its exact balance
        // is checked by the shared settlement ledger, including late gains.
        int carried=HasRecast?f.PrecedingHelper?.OwnerPower??0:0;
        bool between=HasRecast && f.Power==CastPower-1000 && f.PrecedingHelper==null;
        if(HasQuietSource&&((HasQuietSession?f.Power!=CastPower && !between && (f.Power<0||f.Power>MixedLimit*(_attackPower+_receivePower)+carried):HasQuietSettlement?f.Power!=0&&f.Power!=_attackPower&&f.Power!=_receivePower:f.Power!=0)||f.Time>QuietTickLimit||f.Variables.Count!=60||f.Variables.Where((v,i)=>i!=22&&!(HasQuietRecovery&&i==4)).Any(v=>v!=0)||HasQuietRecovery&&(f.Variables[4] is <0 or >30||!HasQuietSession&&(f.Hit==null||f.Hit.Clock.ActiveTicks<2)&&f.Variables[4]!=0)||
            (HasQuietWalk?(HasQuietSettlement&&(f.State==5000||HasQuietRecovery&&f.State==5001)?(f.Hit==null||f.Variables[22]!=SourceLife):f.State==AttackState?(!HasQuietAttack||f.Animation!=AttackState||f.Variables[22]!=SourceLife):
                (f.State is not(0 or 20)||(f.Time==0?f.Animation is not(0 or 20 or 21):f.State==20?f.Animation is not(20 or 21):f.Animation!=0)||
                (f.Variables[22]!=0&&f.Variables[22]!=SourceLife))):
                (f.State!=0||f.Animation!=0||f.VelocityX!=0||f.Variables[22]!=(f.Time>=2?SourceLife:0)))))
            throw new ArgumentException("Unproved quiet source cursor.");
        if(f.Hit!=null)
        {
            if(f.Owner!=_owner||f.Facing is not(-1 or 1)||f.Variables is not {Count:60}||f.Variables[20]!=0||!SourceFloat32.Finite(f.PositionX)||!SourceFloat32.Finite(f.VelocityX)||Math.Abs(F(f.PositionX))>600)throw new ArgumentException("Invalid actual hit root.");
            ValidateActualHit(f);return;
        }
        if(HasAirIntercept && !HasQuietSource && f.Pursuit?.Run is {Running:true,Body:{} run})
        {
            if(!run.Matches(f) || f.Owner!=Owner || f.Attack!=null || f.Block!=null ||
               f.Variables.Count!=60 || f.Variables.Any(v=>v!=0) || f.ContactFreeze!=0)
                throw new ArgumentException("Invalid intercept receiver.");
            return;
        }
        if(f.ContactFreeze<0||f.ContactFreeze>0&&!HasContactSettlement||f.Owner!=_owner||(f.State is not(0 or 20)&&!(HasNormalAttack&&f.State==AttackState))||f.PreviousState<0||f.Time<0||f.Time>1000000||f.Facing is not(-1 or 1)||
            f.Variables is not {Count:60}||f.Variables[20]!=0||f.Variables.Any(x=>x is < -1000000 or >1000000)||f.Power is <0 or >3000||!SourceFloat32.Finite(f.PositionX)||
            !SourceFloat32.Finite(f.VelocityX)||Math.Abs(F(f.PositionX))>600||Math.Abs(F(f.VelocityX))>32||
            f.AirTime<0||f.AirTime>Duration(f.Animation)||
            (f.State==AttackState?(f.Attack is not {} a||a.Juggle!=_juggle||a.SpritePriority!=_priority||a.HitDefSite!=_hitSite||f.Animation!=AttackState||f.Time!=f.AirTime||
                a.EntryFrame<0||a.HitDefActive!=(f.Time>_activationTick)||a.ActivatedFrame!=(a.HitDefActive?a.EntryFrame+_activationTick:(int?)null)):
                f.Attack is not null||f.Animation==AttackState))throw new ArgumentException("Unproved controlled actual neutral cursor.");
    }
    private SourceActualNeutralFrame Prepare(SourceActualNeutralFrame f,HashSet<string> input)
    {
        Validate(f);if(input.Any(x=>!_commands.Contains(x)))throw new ArgumentException("Unowned command observation.");
        bool back=input.Contains("holdback"),forward=input.Contains("holdfwd");
        if(f.State==AttackState){if(back||forward||input.Contains(AttackEdge))throw new ArgumentException("Unproved attack cancel.");return f;}
        if(back!=forward&&f.State!=20)return f with{State=20,PreviousState=f.State,Time=0};
        if(back==forward&&f.State==20)return f with{State=0,PreviousState=20,Time=0};
        return f;
    }
    private SourceActualNeutralStep StepSingle(SourceActualNeutralPair pair,IEnumerable<string> p1Commands,IEnumerable<string> p2Commands)
    {
        if(pair.Frame<0||pair.Frame>=1000000)throw new ArgumentException("Unproved source frame.");
        var input1=p1Commands.ToHashSet(StringComparer.Ordinal);var input2=p2Commands.ToHashSet(StringComparer.Ordinal);
        if(HasQuietSource&&(pair.Frame>=QuietTickLimit||
            (HasQuietWalk?(input1.Concat(input2).Any(s=>s is not("holdfwd" or "holdback")&&!(HasQuietAttack&&s is ("x" or "holdx")))||new[]{input1,input2}.Any(i=>i.Count>1&&!(HasQuietAttack&&i.SetEquals(new[]{"x","holdx"})))||
                pair.Frame<2&&(input1.Count!=0||input2.Count!=0)||
                new[]{pair.P1,pair.P2}.Any(f=>f.Time>pair.Frame||f.Variables[22]!=(pair.Frame>=2?SourceLife:0))):
                (input1.Count!=0||input2.Count!=0||pair.P1.Time!=pair.Frame||pair.P2.Time!=pair.Frame))))throw new ArgumentException("Unproved quiet source continuation.");
        pair=RetireIfComplete(pair);
        var pending=ValidateHitPair(pair,input1,input2);
        if(HasQuietSettlement&&!HasQuietSession&&pending==null&&(pair.P1.Power!=0||pair.P2.Power!=0))throw new ArgumentException("Unproved power before quiet settlement.");
        if(pending is null)RequireStationaryContact(pair.P1,pair.P2,input1,input2);
        var f1=pending is null?Prepare(pair.P1,input1):pair.P1;var f2=pending is null?Prepare(pair.P2,input2):pair.P2;
        Validate(f1);Validate(f2);
        foreach(var f in new[]{f1,f2})if(f.Attack is {} attackFrame&&pair.Frame!=attackFrame.EntryFrame+f.Time+(HasContactRecovery&&pending!=null?Math.Min(pending.Clock.ActiveTicks,_pause-1):0))
            throw new ArgumentException("Actual attack frame drift.");
        bool actionRequested=f1.Attack!=null||f2.Attack!=null||input1.Contains(AttackEdge)||input2.Contains(AttackEdge);
        if(actionRequested&&(!HasNormalAttack||!HasContactGeometry&&F(f2.PositionX)-F(f1.PositionX)<240||
            input1.Contains("holdfwd")||input1.Contains("holdback")||input2.Contains("holdfwd")||input2.Contains("holdback")||f1.State==20||f2.State==20))
            throw new ArgumentException("Unproved far whiff source scope.");
        if(F(f2.PositionX)-F(f1.PositionX)<MinimumActualGap||f1.Facing!=1||f2.Facing!=-1)throw new ArgumentException("Source geometry outside no-contact domain.");
        // Native actionPrepare runs before global -3/-2/-1. Control
        // and movement state are already selected when these triggers read them.
        var random=new SourceRandomFrame(pair.Random);var trace=new ActualRunTrace();
        // Sort before actionPrepare. A newly selected normal cannot jump
        // the queue. A finishing attacker still runs ahead of an idle peer.
        var a=f1;
        var b=f2;
        bool secondFirst=HasPublicEntry && RootPriority(pair.P2)>RootPriority(pair.P1);
        if(secondFirst)b=ActRoot(f2,f1,input2,1,pair.Frame,pending,SourceFront,random,trace);
        a=ActRoot(f1,b,input1,0,pair.Frame,pending,SourceFront,random,trace);
        if(!secondFirst)b=ActRoot(f2,a,input2,1,pair.Frame,pending,SourceFront,random,trace);
        if(F(b.PositionX)-F(a.PositionX)<MinimumActualGap)throw new ArgumentException("Source movement reaches unlinked contact domain.");
        if(pending is null&&FindContactBoundary(a,b,pair.Frame) is {} boundary)
        {
            CommitActualHit(ref a,ref b,boundary);
            if(_publicEntry!=null)trace.requests.Add(_publicEntry.ContactSound(boundary,AttackState));
        }
        Validate(a);Validate(b);
        return new(new(a,b,random.State,pair.Frame+1),trace.sites,trace.reads,trace.writes,trace.draws,
            (f1.State!=pair.P1.State?1:0)+(f2.State!=pair.P2.State?1:0)+trace.transfers,trace.animWrites){Requests=trace.requests.AsReadOnly()};
    }
    private sealed class ActualRunTrace
    {
        internal int sites,reads,writes,draws,animWrites,transfers;
        internal List<SourceOwnedSchedule>? owned;
        internal readonly List<SourceContactWrite> payments=[];
        internal readonly List<SourceActualRequest> requests=[];
    }
    private SourceActualNeutralFrame ActRoot(SourceActualNeutralFrame f,SourceActualNeutralFrame enemy,HashSet<string> input,int seat,int frame,
        SourceActualHit? pending,int enemyFront,SourceRandomFrame random,ActualRunTrace trace,SourceActualNeutralProgram? foreignAttacker=null,
        OwnedOpponent? ownedOpponent=null,RoundPass? battle=null,ForeignHitPass? incoming=null,ForeignOpeningPass? prelude=null,EntryPass? entry=null,CastPass? cast=null,LaunchPass? launch=null,SprintPass? sprint=null,bool wallSlot=false)
    {
        var owned=HasOwnedRoot && battle==null ? new OwnedPass(this,f,enemy,ownedOpponent,seat,frame,trace) : null;
        var body=this;
        int lastSite=0;
        bool reentryTest=false;
        var bank=f.Variables.ToArray();f=f with{Variables=Array.AsReadOnly(bank)};
        object Eval(JsonElement e)
        {
            trace.reads++;
            var kind=e.GetProperty("kind").GetString();var key=e.GetProperty("value").GetString();var a=e.GetProperty("args");
            object E(int i)=>Eval(a[i]);
            if(kind=="symbol" && f.Signals is {} signals)
            {
                if(key=="movecontact")return (float)(signals.MoveHit+signals.MoveGuarded);
                if(key=="movehit")return (float)signals.MoveHit;
                if(key=="moveguarded")return (float)signals.MoveGuarded;
                if(key=="movecountered")return (float)signals.Countered;
                if(f.Pursuit!=null && !HasQuietSource)
                {
                    if(key=="p2movetype" && enemy.State is 5020 or 5030)return "H";
                    if(key=="p2movetype" && enemy.State==600)return "A";
                    if(key=="p2statetype" && enemy.State is 105 or 600 or 5020 or 5030 or 5040)return "A";
                }
                if(key=="p2movetype" && enemy.Block?.Impact!=null)return "H";
                if(key=="movetype" && f.Block?.Impact!=null)return "H";
                if(key=="ctrl" && f.Block?.Impact!=null)return 0f;
                if(sprint!=null)
                {
                    if(key=="ctrl")return Controlled(f.State) || f.State==101 && sprint.Data.Far!=null?1f:0f;
                    if(key=="movetype")return MoveType(f);
                    if(key=="animtime" && f.Animation>=5000)return (float)_hitBody!.SourceAnimTime(f.Animation,f.AirTime);
                }
            }
            // Prepare changes StateNo before -1. The posture belongs to
            // the incoming body until StateDef initialization in this slot.
            if(HasWallWalk && HasQuietSource && kind=="symbol" && key=="p2statetype" && enemy.Animation==10)
                return "C";
            if(wallSlot && kind=="symbol")
            {
                if(key=="statetype" && f.Animation==10)return "C";
                if(key=="animtime" && f.Animation is 10 or 12)
                    return (float)(f.AirTime-_launch!.Low!.Durations[f.Animation]);
            }
            if(launch!=null && launch.Resolve(kind!,key!,a,Eval,f,enemy) is {} result)return result;
            if(cast!=null && cast.Resolve(kind!,key!,a,f,enemy) is {} castValue)return castValue;
            if(entry!=null && kind=="symbol")
            {
                if(key=="roundstate")return entry.Phase;
                if(key=="ctrl")return entry.Control?1f:0f;
                if(key=="animtime" && f.State is not (0 or 5900))return (float)(f.AirTime-entry.Body.Duration(f.State));
            }
            if(prelude!=null && kind=="symbol")
            {
                if(key=="roundstate")return (float)prelude.Phase;
                if(key=="ctrl")return (prelude.Round?.Data.Control??prelude.Control)?1f:0f;
                if(prelude.Round is {} live && live.PeerSymbol(key!,f,enemy) is {} symbol)return symbol;
                if(key=="animtime" && f.Animation==192)return (float)(f.AirTime-prelude.Body.Duration(192));
            }
            if(battle!=null && battle.Resolve(kind!,key!,a,Eval,f,enemy) is {} resolved)return resolved;
            if(owned!=null && owned.Resolve(kind!,key!,a,Eval) is {} value)return value;
            if(kind=="number")return float.Parse(key!,CultureInfo.InvariantCulture);
            if(kind=="string")return key!;
            if(kind=="opaque")throw new ArgumentException("Reached an unproved native trigger at "+lastSite);
            if(kind=="symbol")return key switch
            {
                "stateno"=>(float)f.State,"prevstateno"=>(float)f.PreviousState,"time"=>(float)f.Time,
                "anim"=>(float)f.Animation,"animtime"=>(float)((f.Hit!=null||incoming!=null)&&f.Animation>=5000?_hitBody!.SourceAnimTime(f.Animation,f.AirTime):f.AirTime-body.Duration(f.Animation)),
                "vel x"=>F(f.VelocityX),"pos y"=>0f,"alive"=>1f,"ctrl"=>f.State==AttackState||f.State is 5000 or 5001?0f:1f,
                "statetype" or "p2statetype"=>"S","movetype"=>f.State==AttackState?"A":f.State is 5000 or 5001?"H":"I","p2movetype"=>(HasClose?enemy.Attack!=null:enemy.State==AttackState)?"A":enemy.State is 5000 or 5001?"H":"I",
                "p2bodydist x" when HasClose=>(float)StandingDistance((F(enemy.PositionX)-F(f.PositionX))*f.Facing,enemyFront),
                "p2bodydist x"=>(float)(int)((F(enemy.PositionX)-F(f.PositionX))*f.Facing-(SourceFront+enemyFront)),
                "p2stateno"=>(float)enemy.State,"movehit" or "movecontact"=>pending!=null&&seat==pending.Boundary.Attacker&&f.State==AttackState?1f+Math.Max(0,pending.Clock.ActiveTicks-(_pause-1)):0f,"projcontact7350" or "projhit"=>0f,
                "roundstate"=>2f,"power"=>(float)f.Power,"facing"=>(float)f.Facing,
                "life" when HasQuietSettlement=>(float)(SourceLife-PriorDamage(f)-(f.Hit is {Paid:true} paidHit?paidHit.Damage:0)),
                "life" or "lifemax" when HasQuietSource=>(float)SourceLife,
                "powermax" when HasQuietSource=>(float)_quietPowerLimit,
                "inguarddist" when f.Signals is {} flags=>flags.InGuardDistance?1f:0f,
                "inguarddist" when HasQuietContact=>throw new ArgumentException("Unproved reached guard-distance trigger."),
                "p2bodydist y" or "winko" or "roundsexisted" or "inguarddist" or "moveguarded" when HasQuietSource=>0f,
                "roundno" when HasQuietSource=>1f,
                "palno" when HasQuietSource=>(float)(_publicEntry?.Palette??1),
                "gametime" when HasQuietSource=>(float)frame,
                "teamside" when HasQuietSource=>(float)(seat+1),
                "gamewidth" when HasQuietSource=>320f,"gameheight" when HasQuietSource=>240f,
                "teammode" when HasQuietSource=>"single","turns" when HasQuietSource=>"turns",
                "random"=>Draw(),_=>throw new ArgumentException("Reached unsupported source symbol.")
            };
            float Draw()
            {
                trace.draws++;
                int value=random.Next();
                owned?.ObserveDraw(lastSite,value);
                return value;
            }
            float Num(object v)=>v is float x?x:throw new ArgumentException("Expected numeric source value.");
            bool Bool(object v)=>Num(v)!=0;
            float Flag(bool v)=>v?1f:0f;
            if(kind=="redirect"&&a.GetArrayLength()==2&&a[0].GetProperty("kind").GetString()=="symbol"&&
                a[0].GetProperty("value").GetString()=="enemynear"&&a[1].GetProperty("kind").GetString()=="symbol"&&
                a[1].GetProperty("value").GetString()=="facing")
                return (float)enemy.Facing;
            if(HasQuietSource&&kind=="redirect"&&a.GetArrayLength()==2&&a[0].GetProperty("value").GetString() is "enemy" or "enemynear")
                return a[1].GetProperty("value").GetString() switch{"stateno"=>(float)enemy.State,"vel x"=>F(enemy.VelocityX),_=>throw new ArgumentException("Unproved quiet enemy redirect.")};
            if(kind=="call")
            {
                if(HasQuietRecovery&&key=="ishelper"){if(a.GetArrayLength()>1)throw new ArgumentException("Unproved helper query.");if(a.GetArrayLength()==1)_=Num(E(0));return 0f;}
                if(key=="var"){float s=Num(E(0));if(s!=MathF.Truncate(s)||s<0||s>=60)throw new ArgumentException("Unowned variable.");return (float)f.Variables[(int)s];}
                if(key=="numexplod"){float id=Num(E(0));if(HasQuietSource&&id is not(6002 or 9910))throw new ArgumentException("Unproved quiet effect consumer.");return 0f;}
                if(HasQuietSource&&key=="projhittime"){_=Num(E(0));return -1f;}
                if(HasQuietSource&&key=="fvar"&&Num(E(0))==1)return 0f;
                if(HasQuietSource&&key=="const"&&a[0].GetProperty("value").GetString()=="data.life")return (float)SourceLife;
                if((HasQuietSource||launch!=null)&&key=="ifelse"){var first=E(0);var yes=E(1);var no=E(2);return Bool(first)?yes:no;}
                if(key=="abs")return MathF.Abs(Num(E(0)));
                throw new ArgumentException($"Reached unsupported source call {key} at {lastSite}.");
            }
            if(kind=="unary")return key switch{"!"=>Flag(!Bool(E(0))),"-"=>-Num(E(0)),"+"=>Num(E(0)),_=>throw new ArgumentException("Unproved source unary.")};
            if(kind is "binary" or "group")
            {
                if(a[0].GetProperty("kind").GetString()=="symbol"&&a[0].GetProperty("value").GetString()=="command"&&
                    key is "=" or "!="&&a[1].GetProperty("kind").GetString()=="string")
                {
                    string command=a[1].GetProperty("value").GetString()!;
                    bool present=input.Contains(command);
                    if(present && command==AttackEdge)launch?.ReadButton(seat);
                    if(present && HasReentry && HasQuietSource && command==_cast?.Command &&
                       f.Power==CastPower-1000 && f.Power<1000)reentryTest=true;
                    return Flag(present==(key=="="));
                }
                // Native CNS c.block uses eager boolean operators. Only
                // separate trigger fields and groups short-circuit.
                var x=E(0);var y=E(1);
                if(key=="&&")return Flag(Bool(x)&Bool(y));if(key=="||")return Flag(Bool(x)|Bool(y));
                if(key=="="||key=="!=")return Flag(Equals(x,y)==(key=="="));
                float l=Num(x),r=Num(y);
                return key switch{"<"=>Flag(l<r),">"=>Flag(l>r),"<="=>Flag(l<=r),">="=>Flag(l>=r),
                    "%"=>r!=0&&l==MathF.Truncate(l)&&r==MathF.Truncate(r)?l%r:throw new ArgumentException("Unproved modulo."),
                    "/" when cast!=null && r!=0=>l/r,
                    // Both ordered -1 candidates eagerly evaluate the life
                    // ratio after reading the same newly recognized command.
                    "/" when reentryTest && r>0 &&
                        a[0].GetProperty("value").GetString()=="lifemax" &&
                        a[1].GetProperty("value").GetString()=="life"=>l/r,
                    "+"=>l+r,"-"=>l-r,"*"=>l*r,_=>throw new ArgumentException("Reached unsupported source arithmetic.")};
            }
            if(kind=="legacy-animelem"&&f.Animation==body.AttackState&&HasNormalAttack)
            {
                int elem=(int)Num(E(0)),offset=(int)Num(E(1));
                if(elem<1||elem>body._attackDurations.Length||key!="=")throw new ArgumentException("Unproved attack AnimElem.");
                return Flag(f.AirTime-body._attackDurations.Take(elem-1).Sum()==offset);
            }
            if(kind=="interval")
            {
                float v=Num(E(0)),lo=Num(E(1)),hi=Num(E(2));
                if(key is not("=[]" or "=[)" or "=(]" or "=()" or "!=[]" or "!=[)" or "!=(]" or "!=()"))throw new ArgumentException("Unproved interval.");
                bool within=(key!.Contains('[')?v>=lo:v>lo)&&(key.Contains(']')?v<=hi:v<hi);
                return Flag(key.StartsWith('!')?!within:within);
            }
            throw new ArgumentException($"Reached unsupported source expression {kind}/{key} site {lastSite}.");
        }
        bool All(JsonElement es)
        {
            foreach(var e in es.EnumerateArray())
            {
                owned?.ObserveGuard();
                if(Eval(e) is not float v)throw new ArgumentException("Nonboolean source trigger.");
                if(v==0)return false;
            }
            return true;
        }
        void Run(int state)
        {
            foreach(var c in body._states[state].EnumerateArray())
            {
                trace.sites++;lastSite=c.GetProperty("line").GetInt32();
                owned?.ObserveSite(state);
                if(f.ContactFreeze>0&&!c.GetProperty("ignoreHitPause").GetBoolean())continue;
                reentryTest=false;
                if(!All(c.GetProperty("all"))||!c.GetProperty("groups").EnumerateArray().Any(All))continue;
                reentryTest=false;
                if(battle==null && (c.GetProperty("persistent").GetInt32()!=1||!HasQuietSource&&owned==null&&c.GetProperty("ignoreHitPause").GetBoolean()))throw new ArgumentException("Reached excluded controller modifier.");
                var kind=c.GetProperty("kind").GetString();var effect=c.GetProperty("effect");
                if(entry!=null && state==-2 && lastSite==entry.Body.NoBarSite && kind=="assertspecial")
                {
                    entry.Hidden=true;
                    trace.requests.Add(new(seat,state,lastSite,"aux"){Aux=new("nobardisplay",lastSite,1,0,0,0)});
                    continue;
                }
                if(state==-1 && launch!=null && !launch.CanAnswer(f) && launch.Begin(lastSite,effect,ref f))return;
                if(state==-1 && cast!=null && cast.Begin(lastSite,effect,ref f,Eval))return;
                if(state==-1&&battle?.BeginCapture(lastSite,ref f)==true)return;
                if(state==-1&&prelude?.Round?.BeginSpecial(lastSite,ref f,trace.requests)==true)return;
                if(state==-1&&(battle??prelude?.Round)?.BeginGround(lastSite,ref f,trace.requests)==true)return;
                if(battle!=null)
                {
                    if(battle.Apply(state,lastSite,kind!,effect,bank,Eval,ref f))return;
                    continue;
                }
                if(effect.ValueKind!=JsonValueKind.Object)throw new ArgumentException("Reached unlinked source controller at "+lastSite);
                if(owned!=null)
                {
                    owned.Apply(state,lastSite,kind!,effect,bank,Eval);
                    continue;
                }
                if(HasQuietSource&&!(HasQuietAttack&&kind is ("changestate" or "hitdef" or "playsnd")))
                {
                    int Int(JsonElement expression)=>Eval(expression) is float val&&float.IsFinite(val)?(int)val:throw new ArgumentException("Unproved quiet effect operand.");
                    void Aux(string cue,int x=0,int y=0,int z=0,int w=0)=>trace.requests.Add(new(seat,0,lastSite,"aux")
                        {Aux=new(cue,lastSite,x,y,z,w)});
                    switch(kind)
                    {
                        case "varset":case "varadd":
                            int index=effect.GetProperty("slot").GetInt32(),value=Int(effect.GetProperty("expression"));
                            if(index==-1&&kind=="varset"&&value==0){trace.writes++;continue;}
                            if(index is <0 or >=60)throw new ArgumentException("Unproved quiet bank write.");
                            bank[index]=kind=="varadd"?checked(bank[index]+value):value;trace.writes++;
                            // The public reset runs after the first global pass. Only
                            // this compiled site may temporarily enter the alternate mode.
                            if(state==-2 && f.State==5900 && frame==0 && entry?.Body.PreResetWrite(lastSite,index)==true &&
                                bank[index]==1 && kind=="varset")
                            {
                                trace.requests.Add(new(seat,state,lastSite,"aux")
                                    {Aux=new("pre-reset-var",lastSite,index,value,0,0)});
                                continue;
                            }
                            if(bank[59]!=0||bank[5]!=0||bank[7]!=0||bank[33]!=0)throw new ArgumentException("Quiet source mode drift.");
                            continue;
                        case "displaytoclipboard":
                            var parms=effect.GetProperty("params");if(parms.GetArrayLength()!=3||!Hash(effect.GetProperty("textSha256").GetString()))throw new ArgumentException("Unproved quiet debug request.");
                            Aux("debug",Int(parms[0]),Int(parms[1]),Int(parms[2]));continue;
                        case "explod":
                            int id=effect.GetProperty("id").GetInt32(),anim=Int(effect.GetProperty("animation"));
                            if(id!=6000||anim!=6000)throw new ArgumentException("Unproved quiet effect ownership.");
                            Aux("explod",id,anim,Int(effect.GetProperty("x")),Int(effect.GetProperty("y")));continue;
                        case "stopsnd":Aux("stopsnd",effect.GetProperty("channel").GetInt32());continue;
                        case "assertspecial":
                            if(effect.GetProperty("flag").GetString()!="noshadow")throw new ArgumentException("Unproved quiet flag.");
                            Aux("noshadow");continue;
                        case "varrandom":
                            if(!HasQuietRecovery||!(f.State==5000 || f.State==5020 && launch?.AirHit!=null)||f.Time!=1||effect.GetProperty("slot").GetInt32()!=4||effect.GetProperty("min").GetInt32()!=0||effect.GetProperty("max").GetInt32()!=30)
                                throw new ArgumentException("Unproved receiver voice roll.");
                            bank[4]=random.NextRange(0,30);if(HasQuietSession&&launch==null)f=f with{Hit=f.Hit! with{VoiceRoll=bank[4]}};trace.draws++;trace.writes++;continue;
                        case "afterimage":
                            if(!HasQuietSettlement||(f.State!=5000&&!(HasQuietRecovery&&f.State==5001)&&!(HasCastSession&&f.Block?.Impact!=null)&&!(launch!=null&&LaunchPass.Hurt(f)))||effect.GetProperty("time").GetInt32()!=1)throw new ArgumentException("Unproved afterimage request.");
                            Aux("afterimage",1);continue;
                        case "attackmulset":
                            if(effect.GetProperty("value").GetInt32()!=1)throw new ArgumentException("Unproved quiet multiplier.");
                            trace.writes++;continue;
                        default:throw new ArgumentException("Reached unlinked quiet controller "+kind+" at "+lastSite);
                    }
                }
                switch(kind)
                {
                    case "varset":
                        int slot=effect.GetProperty("slot").GetInt32();if(slot is <0 or >=60)throw new ArgumentException("Invalid source var slot.");
                        bank[slot]=effect.GetProperty("value").GetInt32();trace.writes++;
                        if(f.Variables[20]!=0)throw new ArgumentException("AI entry outside actual human neutral scope.");break;
                    case "changeanim":
                        int a=effect.GetProperty("value").GetInt32();_= Duration(a);
                        f=f with{Animation=a,AirTime=0};trace.animWrites++;break;
                    case "velset":
                        foreach(var v in effect.EnumerateObject())
                        {if(v.Value.GetInt32()!=0||v.Name is not("x" or "y"))throw new ArgumentException("Unproved authored velocity.");
                         if(v.Name=="x")f=f with{VelocityX=0};}
                        break;
                    case "changestate":
                        int target=effect.GetProperty("value").GetInt32();
                        if(state==-1 && sprint!=null){sprint.Select(target,lastSite,ref f);return;}
                        if(state==-1&&prelude?.Round is {} menu&&menu.BeginRoll(lastSite,target,input,ref f,enemy))return;
                        var selected=prelude?.Round?.PeerProfile(target)??body;
                        if(selected.HasNormalAttack&&state==-1&&target==selected.AttackState&&input.Contains(selected.AttackEdge)&&
                            (f.State==0||launch?.CanAnswer(f)==true||prelude?.Round!=null&&f.State==body.AttackState))
                        {
                            body=selected;
                            f=f with{State=target,PreviousState=f.State,Time=0,Animation=target,AirTime=0,VelocityX=0,
                                Attack=new(frame,body._juggle,body._priority,body._hitSite)};
                            trace.transfers++;trace.animWrites++;trace.requests.Add(new(seat,target,lastSite,"start"));return;
                        }
                        if(HasNormalAttack&&state==body.AttackState&&target==0&&effect.GetProperty("ctrl").GetInt32()==1&&f.AirTime==body.Duration(body.AttackState))
                        {
                            f=f with{State=0,PreviousState=body.AttackState,Time=0,Attack=null};trace.transfers++;if(HasQuietAttack)ApplyQuietStand();else Run(0);return;
                        }
                        throw new ArgumentException(HasQuietContact||HasRelease?$"Reached unlinked source state transfer {target} at {lastSite}.":"Reached unlinked source state transfer.");
                    case "playsnd":
                        // The receiver's own -2 landing voice uses the shared
                        // random trigger already evaluated above, before 5100.
                        bool landingVoice=launch?.Data.Route!=null && HasQuietRecovery && state==-2 &&
                            lastSite==655 && f.State==5100 && f.Time==1 && effect.GetProperty("group").GetInt32()==5000 &&
                            effect.GetProperty("sample").GetInt32()==2 && effect.GetProperty("channel").GetInt32()==-1;
                        bool lowVoice=launch?.Data.Crouched==true && !HasQuietSource && state==-3 &&
                            f.State==400 && f.Time==1 && lastSite is 3109 or 3143;
                        bool airVoice=launch?.AirHit!=null && HasQuietRecovery && HasQuietSource &&
                            f.State==5020 && state==-2 && f.Time==1 && lastSite is 604 or 614 or 624 or 635 or 645;
                        bool sweepVoice=prelude?.Round?.Data.Sweep is {ActiveTicks:0}&&
                            f.State==5070&&state==-3&&effect.GetProperty("group").GetInt32()==10&&
                            effect.GetProperty("channel").GetInt32()==0;
                        if(!sweepVoice&&!airVoice && !lowVoice && !landingVoice && (!HasNormalAttack||f.State!=body.AttackState&&f.State is not(5000 or 5001)&&prelude?.Round?.Data.Match?.Knockout==null&&prelude?.Round?.IsNormal(f.State)!=true||state!=-3&&!(HasQuietAttack&&state==AttackState)&&!(HasQuietRecovery&&state==-2&&f.State==5000&&f.Time==1)))throw new ArgumentException("Unlinked source sound request.");
                        int sample=effect.GetProperty("sample").GetInt32();
                        if(HasQuietAttack&&effect.TryGetProperty("randomModulo",out _))throw new ArgumentException("Unproved quiet sound randomness.");
                        if(!airVoice&&!landingVoice&&HasQuietAttack&&!(HasQuietRecovery&&state==-2&&f.State==5000&&f.Time==1&&effect.GetProperty("channel").GetInt32()==-1&&(effect.GetProperty("group").GetInt32()==5000&&sample is >=0 and <=3||effect.GetProperty("group").GetInt32()==0&&sample==99))&&(state!=AttackState||sample!=0||((effect.GetProperty("group").GetInt32(),effect.GetProperty("channel").GetInt32()) is not((10,4) or (0,-1)))||effect.TryGetProperty("randomModulo",out _)))throw new ArgumentException("Unproved quiet own sound request.");
                        if(effect.TryGetProperty("randomModulo",out var mod))
                        {
                            if(!sweepVoice&&f.State is not(5000 or 5001)&&prelude?.Round?.Data.Match?.Knockout==null&&prelude?.Round?.IsNormal(f.State)!=true||mod.GetInt32()!=2)throw new ArgumentException("Unproved receiver voice.");
                            trace.draws++;sample+=random.Next()%mod.GetInt32();
                        }
                        int group=effect.GetProperty("group").GetInt32();
                        trace.requests.Add(new(seat,f.State,lastSite,"sound",group,sample,effect.GetProperty("channel").GetInt32()));
                        if(_publicEntry?.MissingSound(group,sample)==true)
                            trace.requests.Add(new(seat,f.State,lastSite,"aux"){Aux=new("missing-sample",lastSite,group,sample,0,0)});
                        break;
                    case "hitdef":
                        if(!HasNormalAttack||state!=body.AttackState||f.Attack is not {} attack||attack.HitDefActive||lastSite!=body._hitSite||f.AirTime!=body._activationTick)
                            throw new ArgumentException("Unproved ordinary HitDef activation.");
                        f=f with{Attack=attack with{HitDefActive=true,ActivatedFrame=frame}};trace.requests.Add(new(seat,body.AttackState,lastSite,"hitdef"));break;
                    default:throw new ArgumentException("Reached unlinked source controller at "+lastSite);
                }
            }
        }
        // A normal keyctrl=0 helper has its own action slot without root globals.
        if(cast?.Parent!=null){cast.Execute(this,ref f,seat,Eval,All);return f;}
        if((battle??prelude?.Round)?.Borrowed!=true&&(battle??prelude?.Round)?.Data.BorrowedNormal is not {Cursor.StateOwned:false})Run(-3);
        Run(-2);
        if((battle??prelude?.Round)?.Borrowed!=true&&(battle??prelude?.Round)?.Data.BorrowedNormal is not {Cursor.StateOwned:false})Run(-1);
        if(wallSlot && f.State is 10 or 12 &&
           RunPosture(ref f,Eval,_launch!.Low!.Posture,true,trace))return f;
        if(sprint!=null && sprint.Execute(ref f))return f;
        if(f.State==600 && f.ContactFreeze>0 && f.Pursuit?.Run?.Impact!=null)
            return f with{ContactFreeze=f.ContactFreeze-1};
        if(launch!=null && launch.Advance(ref f,Eval,bank))
        {
            if(!launch.Reenter(ref f,Run))return f;
            // A nested -1 selected this body after the guard body already ran.
            if(f.State==105 && launch.DashBody(ref f,Eval))return f;
        }
        if(cast!=null && (f.State is 2000 or 2010 or 5000 || cast.IsFalling(f)))
        {
            cast.Execute(this,ref f,seat,Eval,All);
            if(f.State!=0)return f;
        }
        if(entry!=null && f.State!=0)
        {
            f=entry.Body.Step(f,seat,true,trace.requests);
            if(f.State!=0)return f;
        }
        if(incoming!=null)
        {
            f=incoming.Advance(f);
            if(incoming.Returned){Run(0);f=incoming.Commit(f);}
            return f;
        }
        if(prelude?.Round is {} round)
        {
            if(round.Data.BorrowedNormal!=null)
            {
                f=round.AdvanceBorrowedNormal(f);
                if(f.State!=0)return f;
            }
            if(round.Data.Sweep!=null)
            {
                f=round.AdvanceSweep(f);
                if(f.State!=0)return f;
            }
            if(round.Borrowed||round.Data.Match?.Special?.Recovery!=null)
            {
                f=round.AdvanceCaptured(f,enemy,trace.requests);
                if(f.State!=0)return f;
            }
            if(round.Data.Match?.PeerVictoryOwner!=null&&f.State is 180 or 184)
                return round.AdvancePeerWin(f,input,trace.requests);
            if(round.Data.Match?.Knockout!=null)return round.AdvanceKo(f,trace.requests);
            if(round.Data.Match?.Clock.Number==2&&f.State==5900)f=round.ReturnEntry(f,trace.requests);
            if(f.State is 1010 or 1012)
            {
                f=round.AdvanceSpecial(f,enemy,trace.requests);
                if(f.State!=0)return f;
            }
            if(round.HandlesGround(f.State))
            {
                f=round.AdvanceGround(f,enemy,trace.requests);
                if(f.State!=0)return f;
            }
            // The attacker still evaluated eligible ignorehitpause globals.
            if(f.ContactFreeze>0)return f with{ContactFreeze=f.ContactFreeze-1};
            if(round.Roll is {} roll&&f.State==roll.State)
            {
                f=round.RollBody(f);
                if(f.State!=0)return f;
            }
            if(round.Data.Guard!=null||round.Data.GuardHit!=null)
            {
                f=round.AdvanceGuard(f,input);
                if(f.State!=0)return f;
            }
        }
        if(prelude!=null && f.State is 5900 or 192)
        {
            f=prelude.Body.Step(f,seat,true,trace.requests);
            if(f.State!=0)return f;
        }
        if(battle!=null)
        {
            for(int depth=0;f.State is 5900 or 190;depth++)
            {
                if(depth>=2)throw new ArgumentException("Opening transfer cycle.");
                int state=f.State;
                f=battle.Header(f);
                Run(state);
                if(f.State==state)break;
            }
            return battle.Finish(f,enemy,input);
        }
        if(f.Block is {ReturnFrame:<0})
        {
            f=AdvanceBlock(f,input.Contains("holdback"),frame,seat,trace,cast?.GuardImpact,cast?.Data.Chain?.InGuardDistance);
            if(cast!=null)cast.PublishGuard(ref f,seat);
            if(f.State!=0)return f;
        }
        if(f.ContactFreeze>0 && pending==null && f.Pursuit?.Hit is {} airHit && seat==airHit.Boundary.Attacker)
        {
            if(!airHit.Paid)trace.payments.Add(new("attack",seat,airHit.Gain));
            return f with{ContactFreeze=f.ContactFreeze-1,Power=PriorPower(f)+(airHit.Paid?0:airHit.Gain)};
        }
        if(enemy.Block!=null && f.ContactFreeze>0)return f with{ContactFreeze=f.ContactFreeze-1};
        if(owned!=null)return owned.Finish(_ownedMotion!,f,input);
        if(f.ContactFreeze>0)
        {
            if(HasContinuous && pending is {Paid:false})trace.payments.Add(new("attack",seat,pending.AttackPower));
            return f with{ContactFreeze=f.ContactFreeze-1,Power=Math.Min(3000,PriorPower(f)+pending!.AttackPower)};
        }
        if(f.Hit is {} hit)
        {
            var step=(foreignAttacker==null?BindActualHit(f.Facing):foreignAttacker.BindActualHit(f.Facing,this)).Step(hit.Clock,false);
            if(HasContinuous && !hit.Paid)
            {
                trace.payments.Add(new("damage",seat,hit.Damage));
                trace.payments.Add(new("receive",seat,hit.ReceivePower));
                if(hit.Origin?.Mutual==true)trace.payments.Add(new("attack",seat,_attackPower));
            }
            if(HasCastSession && step.Reaction.Feedback is {} feedback)
                trace.requests.Add(new(seat,feedback.State,0,"aux"){Aux=new("forcefeedback",0,feedback.Duration,0,0,0)});
            if(!HasContactRecovery&&(step.After.ActiveTicks!=1||step.After.Reaction.State!=5000||step.Reaction.LocalDisplacementX!=0||step.After.Reaction.VelocityX!=0))
                throw new ArgumentException("Unproved first source hit initialization.");
            var r=step.After.Reaction;
            var worldDx=f.Facing==1?step.Reaction.LocalDisplacementX:SourceFloat32.Negate(step.Reaction.LocalDisplacementX);
            if(step.Reaction.ReturnState==0)
            {
                if(!HasContactRecovery||r.VelocityX!=0||step.Reaction.LocalDisplacementX!=0)
                    throw new ArgumentException("Unproved actual terminal motion.");
                f=f with{State=0,PreviousState=f.State,Time=0,VelocityX=0,Power=Math.Min(3000,PriorPower(f)+hit.ReceivePower+(hit.Origin?.Mutual==true?_attackPower:0)),Hit=hit with{Clock=step.After,Paid=true}};
                if(HasQuietRecovery)ApplyQuietStand();else Run(0);
                if(f.Animation!=0||f.AirTime!=0||f.VelocityX!=0)throw new ArgumentException("Unproved actual owned state 0 return.");
                return f with{Time=1,AirTime=1};
            }
            if(step.Reaction.ReturnState!=null)throw new ArgumentException("Unproved actual return route.");
            return f with{State=r.State,PreviousState=r.State==f.State?f.PreviousState:f.State,
                Time=r.Time,Animation=r.Animation,AirTime=r.ControlTick,VelocityX=r.VelocityX,
                PositionX=foreignAttacker?.WallHit(hit)==true?ScreenX(SourceFloat32.Add(f.PositionX,worldDx)):SourceFloat32.Add(f.PositionX,worldDx),Power=Math.Min(3000,PriorPower(f)+hit.ReceivePower+(hit.Origin?.Mutual==true?_attackPower:0)),Hit=hit with{Clock=step.After,Paid=true}};
        }
        void ApplyQuietStand()
        {
            int animTime=launch!=null && f.Animation is 5120 or 140 or 12 or 106 or 47?launch.AnimTime(f):cast!=null && f.Animation==2010 ? f.AirTime-cast.Duration(f.Animation)
                : entry!=null && f.Time==0 && f.PreviousState!=0
                ? f.AirTime-entry.Body.Duration(f.PreviousState)
                : HasQuietRecovery&&f.Animation>=5000?_hitBody!.SourceAnimTime(f.Animation,f.AirTime):f.AirTime-body.Duration(f.Animation);
            var tick=_quietStand!.Execute(new(f.Time,f.Animation,animTime,f.VelocityX,0,entry?.Control??true,true,0));
            if(tick.RequestedState!=null||!HasQuietWalk&&tick.After.VelocityX!=0||tick.After.VelocityY!=0||tick.After.Animation!=0)
                throw new ArgumentException("Unproved quiet positive state.");
            if(f.Animation!=tick.After.Animation)trace.animWrites++;
            f=f with{Animation=tick.After.Animation,AirTime=tick.After.AnimTime+Duration(0),VelocityX=tick.After.VelocityX};
        }
        if(HasQuietSource&&f.State==0)ApplyQuietStand();
        else if(f.State==0)Run(0);
        else if(f.State==body.AttackState)Run(body.AttackState);
        else
        {
            bool fromGuard=HasRelease && f.Block?.WalkForward==true;
            int prior=HasGuardEdges && launch!=null && f.Animation==140?_standingGuard!.Pose.Duration(140):
                fromGuard?Duration(f.Animation):prelude?.Round?.PriorWalkAir(f)??0;
            var w=f.Pursuit?.Drive?.Walk==frame && f.PreviousState==52 && HasQuietSource
                ?_walk.EnterFromLanding(new(f.Time,f.Animation,f.AirTime-_launch!.AirNormal!.LandingDuration,f.VelocityX,true))
                :launch!=null && HasCrouchExit && f.Animation==12
                ?_walk.EnterFromRise(new(f.Time,f.Animation,launch.AnimTime(f),f.VelocityX,true),input.Contains("holdback"))
                :prior!=0?_walk.EnterFromGuard(new(f.Time,f.Animation,f.AirTime-prior,f.VelocityX,true),prior,fromGuard):
                _walk.Execute(new(f.Time,f.Animation,f.AirTime-_walk.Duration(f.Animation),f.VelocityX,true),
                input.Contains("holdback"),input.Contains("holdfwd"));
            if(w.Animation!=f.Animation)trace.animWrites++;
            f=f with{Animation=w.Animation,AirTime=w.AnimTime+_walk.Duration(w.Animation),VelocityX=w.VelocityX};
        }
        if(launch!=null && launch.LateGuard(ref f))return f;
        if(prelude?.Round is {} pass&&pass.LateGuard(f,input))return pass.StartLateGuard(f,input);
        var motion=f.State==body.AttackState?new SourceCommonStandPhysics(0,0):_walk.AdvanceStandPhysics(new(f.Time,f.Animation,f.AirTime-body.Duration(f.Animation),f.VelocityX,true),Bits(1));
        int clock=f.AirTime>=body.Duration(f.Animation)?(f.Animation==body.AttackState?0:_walk.LoopStartTick(f.Animation)??0):f.AirTime;
        var world=f.Facing==1?motion.LocalDisplacementX:SourceFloat32.Negate(motion.LocalDisplacementX);
        f=f with{Time=checked(f.Time+1),AirTime=clock+1,PositionX=SourceFloat32.Add(f.PositionX,world),VelocityX=motion.VelocityAfterX};
        if(wallSlot)f=f with{PositionX=ScreenX(f.PositionX)};
        if(prelude?.Round==null||f.Attack==null)Validate(f);
        return f;
    }
}
