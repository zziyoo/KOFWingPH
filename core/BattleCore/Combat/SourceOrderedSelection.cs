using System.Globalization;
using System.Security.Cryptography;
using System.Runtime.CompilerServices;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public enum SourceRouteStatus { None, Selected, Refused, Suppressed }

// The host supplies current, typed source facts at the actual -1 execution
// boundary (after -3/-2), not guessed defaults or a precalculated route.
public sealed record SourceRouteFacts(IReadOnlyDictionary<string,int> Integers,
    IReadOnlyDictionary<string,float> Floats,IReadOnlyDictionary<string,string> Strings,
    bool HitPause,bool OwnState,bool KeyControl,bool GlobalPaused,int? HitPauseLastControllerIndex=null)
{
    [System.Text.Json.Serialization.JsonIgnore] internal Func<string,int?>? LiveInteger {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal bool ProvenSingleEnemyNames {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal Func<int,bool>? KnownUndefinedLegacyAnimElem {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal SourceRootExplodTransaction? ExplodTransaction {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal SourceRootHelperTransaction? HelperTransaction {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal int HelperSeat {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal int? HelperCreatorInstance {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal IReadOnlyDictionary<string,IReadOnlyCollection<string>>? SubjectCommands {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal IReadOnlyDictionary<string,string>? HitAttributes {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal int? HelperScriptId {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal SourceRootWidthTransaction? WidthTransaction {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal SourceRootVelocityTransaction? VelocityTransaction {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal bool AcceptRootGuardMask {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal bool AcceptRootPower {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal SourceTargetTransfer? TargetTransfer {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal bool AcceptRootReactionVisual {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] internal bool AcceptRootPresentationVisual {get;init;}
}
internal sealed class SourceTargetTransfer(int hitId,int priorState,Action<int> apply)
{
    internal int? State {get;private set;}
    internal void Request(int id,int state)
    {
        if(id>=0&&id!=hitId)return;
        if(State!=null||state<0)throw new InvalidOperationException("Unlinked repeated target state transfer.");
        apply(state);State=state;
    }
    internal int? Integer(string key)
    {
        if(State is not int state)return null;
        if(key=="p2stateno")return state;
        var prefixes=new[]{"target(-1),",$"target({hitId}),","enemy(0),","enemynear(0),"};
        foreach(string prefix in prefixes)
            if(key.StartsWith(prefix,StringComparison.Ordinal))
                return key[prefix.Length..] switch{"stateno"=>state,"prevstateno"=>priorState,"time"=>0,_=>null};
        return null;
    }
}
public sealed record SourcePositiveScriptPause(int Frame,string ActionOwner,SourceActionEffect Effect);
public sealed record SourceScriptPauseRequest(int Phase,int SourceLine,int NativeActorId,int Duration)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourcePositiveScriptPause? Positive {get;init;}
    internal bool Valid=>SourceLine>0&&NativeActorId>=0&&Duration is >=1 and <=600&&
        (Phase is -3 or -2?Positive==null:Phase==0&&Positive is {Frame:>=1,ActionOwner:{Length:64},Effect:{} e} origin&&
            origin.ActionOwner.All(Uri.IsHexDigit)&&e.Line==SourceLine&&e.Time<=origin.Frame&&TryPositiveDuration(e,out int evaluated)&&evaluated==Duration);
    internal static bool TryPositiveDuration(SourceActionEffect e,out int duration)
    {
        duration=0;
        if(e.Kind!="pause"||e.State<0||e.Time<0||e.Site<0||e.Line<=0||e.CallPath!=null||e.CallOrdinal!=0||e.ProjectileOrigin!=null||
            e.Values==null||!e.Values.Keys.SequenceEqual(new[]{"time","movetime","pausebg","endcmdbuftime"}))return false;
        try
        {
            duration=e.Values["time"].AsInt;
            return duration is >=1 and <=600&&e.Values["movetime"].AsInt==0&&e.Values["pausebg"].AsInt==1&&e.Values["endcmdbuftime"].AsInt==0;
        }
        catch(Exception x)when(x is InvalidOperationException or ArithmeticException){return false;}
    }
}
public sealed record SourceRouteSoundStop(int Phase,int SourceLine,int NativeActorId,int Channel);
/// <summary>Ordered, evaluated source sound request. No sound asset lookup, mixer admission or playback here.</summary>
public sealed record SourceRouteSoundPlay(int Phase,int SourceLine,int NativeActorId,string Bank,int Group,int Sample,
    int Channel,bool LowPriority,bool StopOnGetHit,IReadOnlyDictionary<string,SourceActionValue> Options);
public sealed record SourceRouteDiagnostic(int Phase,int SourceLine,string Kind,string Text,IReadOnlyList<SourceActionValue> Parameters);
public sealed record SourceRouteChoice(SourceRouteStatus Status,int? State,int? Animation,bool? Control,
    int? ControllerIndex,int? SourceLine,string? Reason,IReadOnlyDictionary<int,int> VariableWrites)
{
    public IReadOnlyDictionary<int,float> FloatWrites {get;init;}=new Dictionary<int,float>();
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? PowerWrite {get;init;}
    public SourceRootAssertions Assertions {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceScriptPauseRequest? Pause {get;init;}
    public SourceRootDefense? DefenseWrite {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceRootAttack? AttackWrite {get;init;}
    public IReadOnlyList<SourceRouteSoundStop> SoundStops {get;init;}=Array.Empty<SourceRouteSoundStop>();
    public IReadOnlyList<SourceRouteSoundPlay> SoundPlays {get;init;}=Array.Empty<SourceRouteSoundPlay>();
    public IReadOnlyList<SourceRouteDiagnostic> Diagnostics {get;init;}=Array.Empty<SourceRouteDiagnostic>();
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceActionEffect>? HitByWrites {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceActionEffect>? ReactionVisuals {get;init;}
}

/// <summary>Ordered legacy authored -1 dispatch, driven by the real source CMD cursor.
/// No ownership of -3/-2, common-state scheduling, redirects, RNG or positive state body.
/// An unsupported reached predicate/effect refuses the entire transaction.</summary>
public sealed class SourceOrderedSelection
{
    private const string Engine="5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0";
    private readonly JsonElement[] _rows;
    internal bool HasUncompiledRootPowerWrites=>_rows.Any(UncompiledRootPowerWrite);
    internal static bool UncompiledRootPowerWrite(JsonElement row)=>
        row.TryGetProperty("effect",out var effect)&&effect.ValueKind==JsonValueKind.Object&&
        effect.TryGetProperty("kind",out var kind)&&kind.GetString()=="unsupported"&&
        effect.TryGetProperty("sourceKind",out var source)&&source.GetString() is "poweradd" or "powerset";
    private readonly string _bank;
    private readonly string _archive;
    private static readonly HashSet<string> IntegerSymbols=new(StringComparer.Ordinal)
        {"id","ctrl","roundstate","stateno","prevstateno","anim","animtime","time","power","powermax",
         "life","lifemax","palno","numproj","numhelper","numenemy","numpartner","numtarget","movecontact","movehit","moveguarded","movereversed",
         "alive","win","winko","lose","matchover","facing","hitpausetime","pausetime","hitshakeover","hitover","canrecover","inguarddist","ishelper",
         "p2stateno","p2life","roundno","gametime","teamside","numexplod","roundsexisted","backedgedist","frontedgedist","backedgebodydist","frontedgebodydist"};
    private static readonly HashSet<string> FloatSymbols=new(StringComparer.Ordinal)
        {"gamewidth","gameheight","p2bodydist x","p2bodydist y","p2dist x","p2dist y","vel x","vel y","pos x","pos y"};
    private static readonly HashSet<string> StringSymbols=new(StringComparer.Ordinal)
        {"statetype","movetype","p2statetype","p2movetype"};
    private static readonly string[] SoundOptions=["channel","lowpriority","pan","abspan","volume","volumescale","freqmul","loop","priority","loopstart","loopend","startposition","loopcount","stopongethit","stoponchangestate"];
    private sealed class Gap(string reason):Exception(reason);
    private static void Need(bool value,string reason){if(!value)throw new ArgumentException(reason);}
    private static bool Hex(string? s)=>s is {Length:64}&&s.All(Uri.IsHexDigit);
    private SourceOrderedSelection(JsonElement root,SourceCommandBank bank)
    {
        _bank=root.GetProperty("commandBank").GetString()!;
        _archive=root.GetProperty("archive").GetString()!;
        Need(root.GetProperty("schema").GetString()=="source-ordered-selection-v1"&&root.GetProperty("engine").GetString()==Engine&&
            string.Equals(root.GetProperty("source").GetString(),bank.CommandSource,StringComparison.OrdinalIgnoreCase)&&_archive==bank.Archive&&
            string.Equals(_bank,bank.Identity,StringComparison.OrdinalIgnoreCase),"Invalid selection identity.");
        _rows=root.GetProperty("controllers").EnumerateArray().Select(x=>x.Clone()).ToArray();
        Need(_rows.Length > 0,"Invalid selection controller count.");
        ValidateRows(_rows);
    }
    internal static void ValidateRows(JsonElement[] rows)
    {
        Need(rows.Length<=4096,"Invalid selection controller count.");
        int prior=0;
        foreach(var row in rows)
        {
            int line=row.GetProperty("line").GetInt32();
            Need(line>prior,"Selection rows must preserve source order.");prior=line;
            _=row.GetProperty("ignoreHitPause").GetBoolean();
            _=row.GetProperty("gap").GetString();
            var all=row.GetProperty("all").EnumerateArray().ToArray();
            var groups=row.GetProperty("groups").EnumerateArray().ToArray();
            Need(groups.Length<=128&&all.Length+groups.Sum(g=>g.GetArrayLength())<=256,"Selection trigger budget.");
            foreach(var expr in all.Concat(groups.SelectMany(g=>g.EnumerateArray())))ValidateExpr(expr,0);
            var effect=row.GetProperty("effect");
            Need(effect.GetProperty("kind").ValueKind==JsonValueKind.String,"Invalid effect kind.");
            if(effect.GetProperty("kind").GetString()=="explod-root")
            {
                Need(effect.GetProperty("postype").GetString() is "p1" or "p2" or "left" or "right","Invalid Explod postype.");
                string[] keys=["anim","id","x","y","bindtime","removetime","ownpal","ontop","pausemovetime","supermovetime","sprpriority","facing","scalex","scaley","ignorehitpause"];
                bool hasRandom=effect.TryGetProperty("randomx",out var rx);
                Need(hasRandom==effect.TryGetProperty("randomy",out var ry)&&(!hasRandom||effect.GetProperty("postype").GetString()=="p2"),"Invalid Explod random pair.");
                if(hasRandom){ValidateExpr(rx,0);ValidateExpr(ry,0);Need(rx.GetProperty("kind").GetString()=="number"&&ry.GetProperty("kind").GetString()=="number","Unproved Explod random expression.");}
                Need(effect.EnumerateObject().Count()==keys.Length+2+(hasRandom?2:0),"Invalid Explod shape.");
                foreach(string key in keys)ValidateExpr(effect.GetProperty(key),0);
            }
            if(effect.GetProperty("kind").GetString()=="helper-root")
            {
                string[] keys=["id","stateno","x","y","facing","ownpal","pausemovetime","supermovetime"];
                bool keyControl=effect.TryGetProperty("keyctrl",out var keyctrl);
                bool screen=effect.TryGetProperty("postype",out var postype);
                if(screen)Need(postype.GetString() is "left" or "right","Invalid Helper screen anchor.");
                Need(effect.EnumerateObject().Count()==keys.Length+2+(keyControl?1:0)+(screen?1:0)&&effect.GetProperty("name").GetString() is {Length:<=128},"Invalid root Helper shape.");
                if(keyControl){ValidateExpr(keyctrl,0);Need(keyctrl.GetProperty("kind").GetString()=="number"&&keyctrl.GetProperty("value").GetString()=="1","Invalid helper keyctrl.");}
                foreach(string key in keys)ValidateExpr(effect.GetProperty(key),0);
            }
            if(effect.GetProperty("kind").GetString() is "velset-root" or "veladd-root" or "velmul-root" or "posset-root" or "posadd-root")
            {
                var axes=effect.EnumerateObject().Where(p=>p.Name!="kind").ToArray();
                Need(axes.Length is 1 or 2&&axes.All(a=>a.Name is "x" or "y"),"Invalid root position/velocity shape.");
                foreach(var axis in axes)ValidateExpr(axis.Value,0);
                continue;
            }
            if(effect.GetProperty("kind").GetString()=="width-root")
            {
                var vectors=effect.EnumerateObject().Where(p=>p.Name!="kind").ToArray();
                Need(vectors.Length is 1 or 2&&vectors.All(v=>v.Name is "edge" or "player" or "value")&&
                    (!vectors.Any(v=>v.Name=="value")||vectors.Length==1),"Invalid root Width shape.");
                foreach(var v in vectors)
                {
                    Need(v.Value.ValueKind==JsonValueKind.Array&&v.Value.GetArrayLength() is 1 or 2,"Invalid Width vector.");
                    foreach(var e in v.Value.EnumerateArray())ValidateExpr(e,0);
                }
                continue;
            }
            if(effect.GetProperty("kind").GetString()=="pause-root")
            {
                Need(effect.EnumerateObject().Count()==2&&effect.TryGetProperty("time",out _),"Invalid scripted Pause shape.");
                ValidateExpr(effect.GetProperty("time"),0);
            }
            if(effect.GetProperty("kind").GetString()=="attackmulset")
                Need(effect.EnumerateObject().Count()==2&&effect.TryGetProperty("value",out _),"Invalid AttackMulSet shape.");
            if(effect.GetProperty("kind").GetString()=="modifyexplod-root")
            {
                string[] keys=["kind","id","scalex","scaley","ignorehitpause"];
                Need(effect.EnumerateObject().All(p=>keys.Contains(p.Name))&&effect.EnumerateObject().Count() is 4 or 5,"Invalid ModifyExplod shape.");
                foreach(string key in keys.Skip(1).Take(3))ValidateExpr(effect.GetProperty(key),0);
                if(effect.TryGetProperty("ignorehitpause",out var ihp))ValidateExpr(ihp,0);
            }
            if(effect.GetProperty("kind").GetString() is "poweradd-root" or "powerset-root")
            {Need(effect.EnumerateObject().Count()==2,"Invalid root power write shape.");ValidateExpr(effect.GetProperty("value"),0);}
            if(effect.GetProperty("kind").GetString()=="removeexplod-root")ValidateExpr(effect.GetProperty("id"),0);
            if(effect.GetProperty("kind").GetString()=="targetstate-root"){ValidateExpr(effect.GetProperty("id"),0);ValidateExpr(effect.GetProperty("destination"),0);}
            if(effect.GetProperty("kind").GetString() is "displaytoclipboard" or "appendtoclipboard")
            {
                var format=effect.GetProperty("text").GetString();
                var parameters=effect.GetProperty("params");
                Need(format is not null&&format.Length<=512&&format.All(c=>c is >= ' ' and <= '~' or '\n' or '\r' or '\t')&&parameters.GetArrayLength()<=100,"Invalid diagnostic controller.");
                foreach(var expr in parameters.EnumerateArray())ValidateExpr(expr,0);
            }
            if(effect.GetProperty("kind").GetString()=="playsnd-local")
            {
                string[] required=["kind","bank","group","sample"];
                var names=effect.EnumerateObject().Select(p=>p.Name).ToArray();
                // The ordered bank JSON encoder sorts object keys. Native
                // operand order is explicit in EvaluateRows, not JSON order.
                Need(effect.GetProperty("bank").GetString() is "S" or "F"&&required.All(k=>names.Contains(k))&&
                    names.Distinct(StringComparer.Ordinal).Count()==names.Length&&names.All(k=>required.Contains(k)||SoundOptions.Contains(k)),"Invalid source PlaySnd shape.");
                foreach(var field in effect.EnumerateObject().Where(p=>p.Name is not ("kind" or "bank")))ValidateExpr(field.Value,0);
            }
            if(effect.GetProperty("kind").GetString()=="assertspecial-nomusic")
                Need(effect.EnumerateObject().Count()==1,"Invalid global NoMusic assertion.");
            if(effect.GetProperty("kind").GetString()=="assertspecial-local")
            {
                var flags=effect.GetProperty("flags");
                Need(flags.GetArrayLength() is >=1 and <=3&&flags.EnumerateArray().All(f=>f.GetString() is "noairguard" or "nojugglecheck" or "noshadow" or "unguardable"),"Invalid local assertion.");
            }
            if(effect.GetProperty("kind").GetString()=="afterimagetime-local")
                Need(effect.EnumerateObject().Count()==2&&effect.GetProperty("time").GetInt32() is >=-1 and <=3600,"Invalid local AfterImageTime.");
            if(effect.GetProperty("kind").GetString()=="envcolor-local")
                Need(effect.EnumerateObject().Count()==6&&new[]{"red","green","blue"}.All(k=>effect.GetProperty(k).GetInt32()==255)&&
                    effect.GetProperty("time").GetInt32()==1&&effect.GetProperty("under").GetInt32()==1,"Invalid local environment flash.");
            if(effect.GetProperty("kind").GetString()=="afterimage-local")
            {
                Need(effect.EnumerateObject().Count()==2,"Invalid local AfterImage shape.");
                var operands=effect.GetProperty("values").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value,StringComparer.Ordinal);
                SourceActionBank.ValidateAfterImageLiteralFields(operands);
                Need((operands.TryGetValue("ignorehitpause",out var ignore)&&ignore.GetProperty("value").GetString()=="1")==row.GetProperty("ignoreHitPause").GetBoolean(),"Mixed local AfterImage hitpause receipt.");
            }
            if(effect.GetProperty("kind").GetString()=="reaction-afterimage")
                Need(effect.EnumerateObject().Count()==2&&effect.GetProperty("time").GetInt32()==1&&!row.GetProperty("ignoreHitPause").GetBoolean(),"Invalid reaction AfterImage.");
            if(effect.GetProperty("kind").GetString() is "guard-throw-mask" or "root-exclusion-mask")
            {
                Need(effect.EnumerateObject().Count()==4&&effect.GetProperty("slot").GetInt32() is 0 or 1&&
                    effect.GetProperty("mask").GetString()==(effect.GetProperty("kind").GetString()=="guard-throw-mask"?",AT":"SCA"),"Invalid native root exclusion mask.");
                ValidateExpr(effect.GetProperty("time"),0);
            }
            if(effect.GetProperty("kind").GetString()=="varrandom")
            {
                var range=effect.GetProperty("range");
                Need(range.GetArrayLength() is 1 or 2,"Invalid VarRandom range.");
                foreach(var expr in range.EnumerateArray())ValidateExpr(expr,0);
            }
            if(effect.GetProperty("kind").GetString()=="defencemulset")
            {
                var mt=effect.GetProperty("multype");
                ValidateExpr(mt,0);ValidateExpr(effect.GetProperty("onhit"),0);
                Need(mt.GetProperty("kind").GetString()=="number"&&mt.GetProperty("value").GetString() is "0" or "1","Invalid defense mulType.");
            }
            foreach(var p in effect.EnumerateObject())
                if(p.Name is "destination" or "anim" or "ctrl" or "index" or "value" or "channel")ValidateExpr(p.Value,0);
        }
    }
    private static void ValidateExpr(JsonElement expression,int depth)
    {
        Need(depth<=48&&expression.GetProperty("kind").ValueKind==JsonValueKind.String&&
             expression.GetProperty("value").ValueKind==JsonValueKind.String,"Invalid source expression.");
        var args=expression.GetProperty("args");
        Need(args.GetArrayLength()<=256,"Source expression argument limit.");
        foreach(var arg in args.EnumerateArray())ValidateExpr(arg,depth+1);
    }
    public static SourceOrderedSelection Parse(byte[] wire,string digest,SourceCommandBank bank)
    {
        Need(Hex(digest)&&wire.Length is >0 and <=32*1024*1024&&
             Convert.ToHexString(SHA256.HashData(wire)).Equals(digest,StringComparison.OrdinalIgnoreCase),"Selection digest mismatch.");
        try{using var doc=JsonDocument.Parse(wire,new JsonDocumentOptions{MaxDepth=128});return new(doc.RootElement,bank);}
        catch(Exception ex)when(ex is JsonException or InvalidOperationException or KeyNotFoundException or NullReferenceException or FormatException or OverflowException)
        {throw new ArgumentException("Invalid selection bank.",ex);}
    }

    public SourceRouteChoice Select(SourceCommandBank bank,SourceCommandBankCursor cursor,SourceRouteFacts facts)
    {
        Need(_archive==bank.Archive&&string.Equals(_bank,bank.Identity,StringComparison.OrdinalIgnoreCase),"Wrong command bank for selection.");
        return EvaluateRows(_rows,bank.ActiveNames(cursor).ToHashSet(StringComparer.Ordinal),facts,
            !facts.OwnState||!facts.KeyControl||facts.GlobalPaused,phase:-1);
    }
    public (SourceRouteChoice Choice, SourceRandomState? Random) SelectTransaction(SourceCommandBank bank,SourceCommandBankCursor cursor,SourceRouteFacts facts,SourceRandomState? random)
    {
        Need(_archive==bank.Archive&&string.Equals(_bank,bank.Identity,StringComparison.OrdinalIgnoreCase),"Wrong command bank for selection.");
        var frame=random is {} value?new SourceRandomFrame(value):null;
        var choice=EvaluateRows(_rows,bank.ActiveNames(cursor).ToHashSet(StringComparer.Ordinal),facts,
            !facts.OwnState||!facts.KeyControl||facts.GlobalPaused,phase:-1,random:frame);
        return (choice,choice.Status==SourceRouteStatus.Refused?random:frame?.State);
    }
    // Decode immutable controller predicates once per actual source-bank array.
    // Cache syntax only: every live value, RNG draw and side effect still runs
    // in its original order for every frame. Weak keys free unloaded banks.
    private sealed record ExprNode(string Kind,string Op,ExprNode[] Args)
    {
        internal static ExprNode Parse(JsonElement e)=>new(e.GetProperty("kind").GetString()!,e.GetProperty("value").GetString()!,
            e.GetProperty("args").EnumerateArray().Select(Parse).ToArray());
    }
    private sealed record RowPredicates(ExprNode[] All,ExprNode[][] Groups);
    private static readonly ConditionalWeakTable<JsonElement[],RowPredicates[]> ParsedPredicates=new();
    private static RowPredicates[] ParsePredicates(JsonElement[] rows)=>rows.Select(r=>new RowPredicates(
        r.GetProperty("all").EnumerateArray().Select(ExprNode.Parse).ToArray(),
        r.GetProperty("groups").EnumerateArray().Select(g=>g.EnumerateArray().Select(ExprNode.Parse).ToArray()).ToArray())).ToArray();
    internal static SourceRouteChoice EvaluateRows(JsonElement[] rows,HashSet<string> active,SourceRouteFacts facts,bool suppressed,int phase,SourceRandomFrame? random=null)
    {
        var writes=new Dictionary<int,int>();
        var floatWrites=new Dictionary<int,float>();
        var diagnostics=new List<SourceRouteDiagnostic>();
        var soundStops=new List<SourceRouteSoundStop>();
        var soundPlays=new List<SourceRouteSoundPlay>();
        var assertions=SourceRootAssertions.None;
        var hitBy=new List<SourceActionEffect>();var visuals=new List<SourceActionEffect>();
        SourceRootDefense? defense=null;
        SourceRootAttack? attack=null;
        SourceScriptPauseRequest? pause=null;
        var eval=new Evaluation(facts,active,writes,floatWrites,random);
        SourceRouteChoice Result(SourceRouteStatus status,int? state,int? anim,bool? ctrl,int? row,string? reason)
            =>new(status,state,anim,ctrl,row,row is int r?rows[r].GetProperty("line").GetInt32():null,
                reason,status==SourceRouteStatus.Refused?new Dictionary<int,int>():new Dictionary<int,int>(writes)){PowerWrite=status==SourceRouteStatus.Refused?null:eval.PowerWrite,FloatWrites=status==SourceRouteStatus.Refused?new Dictionary<int,float>():new Dictionary<int,float>(floatWrites),Diagnostics=status==SourceRouteStatus.Refused?Array.Empty<SourceRouteDiagnostic>():diagnostics.ToArray(),Assertions=status==SourceRouteStatus.Refused?SourceRootAssertions.None:assertions,DefenseWrite=status==SourceRouteStatus.Refused?null:defense,AttackWrite=status==SourceRouteStatus.Refused?null:attack,Pause=status==SourceRouteStatus.Refused?null:pause,SoundStops=status==SourceRouteStatus.Refused?Array.Empty<SourceRouteSoundStop>():soundStops.ToArray(),SoundPlays=status==SourceRouteStatus.Refused?Array.Empty<SourceRouteSoundPlay>():soundPlays.ToArray(),HitByWrites=status==SourceRouteStatus.Refused||hitBy.Count==0?null:hitBy.ToArray(),ReactionVisuals=status==SourceRouteStatus.Refused||visuals.Count==0?null:visuals.ToArray()};
        if(suppressed)return Result(SourceRouteStatus.Suppressed,null,null,null,null,null);
        var predicates=ParsedPredicates.GetValue(rows,ParsePredicates);
        for(int i=0;i<rows.Length;i++)
        {
            var row=rows[i];
            try
            {
                if(facts.HitPause)
                {
                    if(!row.GetProperty("ignoreHitPause").GetBoolean())continue;
                    if(facts.HitPauseLastControllerIndex is not int previous)throw new Gap("missing live hitpause controller index");
                    if(phase != -1&&previous!=-1)throw new Gap("unproved negative-phase hitpause controller history");
                    if(previous==i)continue;
                }
                if(row.GetProperty("gap").GetString() is {Length:>0} gap)throw new Gap(gap);
                bool AllTrue(ExprNode[] nodes){foreach(var expr in nodes)if(!eval.Read(expr).Truth())return false;return true;}
                if(!AllTrue(predicates[i].All))continue;
                bool any=false;foreach(var group in predicates[i].Groups)if(AllTrue(group)){any=true;break;}
                if(!any)continue;
                var effect=row.GetProperty("effect");
                string kind=effect.GetProperty("kind").GetString()!;
                switch(kind)
                {
                    case "afterimagetime-local":
                        if(!facts.AcceptRootPresentationVisual||phase==-1)throw new Gap("Unlinked root AfterImageTime presentation host.");
                        // Literal duration request only: native no-history branch does not evaluate dynamic operands.
                        visuals.Add(new(phase,0,i,row.GetProperty("line").GetInt32(),"afterimagetime",new Dictionary<string,SourceActionValue>{{"time",new(effect.GetProperty("time").GetInt32())}}));
                        continue;
                    case "envcolor-local":
                        if(!facts.AcceptRootPresentationVisual||phase==-1)throw new Gap("Unlinked root environment flash presentation host.");
                        visuals.Add(new(phase,0,i,row.GetProperty("line").GetInt32(),"envcolor",new Dictionary<string,SourceActionValue>
                            {{"red",new(255)},{"green",new(255)},{"blue",new(255)},{"time",new(1)},{"under",new(1)}}));
                        continue;
                    case "afterimage-local":
                        if(!facts.AcceptRootPresentationVisual||phase==-1)throw new Gap("Unlinked local AfterImage presentation host.");
                        var afterimageValues=effect.GetProperty("values").EnumerateObject().ToDictionary(p=>p.Name,p=>eval.Read(p.Value).Diagnostic(),StringComparer.Ordinal);
                        visuals.Add(new(phase,0,i,row.GetProperty("line").GetInt32(),"afterimage",afterimageValues));
                        continue;
                    case "reaction-afterimage":
                        if(!facts.AcceptRootReactionVisual||phase==-1)throw new Gap("Unlinked root reaction AfterImage host.");
                        visuals.Add(new(phase,0,i,row.GetProperty("line").GetInt32(),"afterimage",new Dictionary<string,SourceActionValue>{{"time",new(1)}}));
                        continue;
                    case "guard-throw-mask": case "root-exclusion-mask":
                        if(!facts.AcceptRootGuardMask||phase==-1)throw new Gap("Unlinked root guard throw mask host.");
                        int slot=effect.GetProperty("slot").GetInt32(),duration=eval.Read(effect.GetProperty("time")).Integer();
                        if(duration is < -1 or >3600)throw new Gap("Unproved guard mask duration.");
                        hitBy.Add(new(phase,0,i,row.GetProperty("line").GetInt32(),"nothitby",
                            new Dictionary<string,SourceActionValue>{{slot==0?"value":"value2",SourceActionValue.Literal(effect.GetProperty("mask").GetString()!)},{"time",new(duration)}}));
                        continue;
                    case "null":continue;
                    case "poweradd-root":
                    case "powerset-root":
                        if(!facts.AcceptRootPower)throw new Gap("Unlinked local root power write host.");
                        int rootPower=eval.Read(effect.GetProperty("value")).Integer();
                        if(kind=="poweradd-root")eval.AddPower(rootPower);
                        else eval.SetPower(rootPower);
                        continue;
                    case "varset":
                    case "varadd":
                        int index=eval.Read(effect.GetProperty("index")).Integer();
                        if(index is <0 or >=60)throw new Gap("unproved root variable index");
                        int val=eval.Read(effect.GetProperty("value")).Integer();
                        writes[index]=kind=="varadd"?checked(eval.Variable(index)+val):val;
                        continue;
                    case "fvarset":
                    case "fvaradd":
                        int fi=eval.Read(effect.GetProperty("index")).Integer();
                        if(fi is <0 or >=40)throw new Gap("unproved root float variable index");
                        float fv=eval.Read(effect.GetProperty("value")).Numeric();
                        float value=kind=="fvaradd"?eval.FloatVariable(fi).Numeric()+fv:fv;
                        if(!float.IsFinite(value))throw new Gap("nonfinite root float write");
                        floatWrites[fi]=value;
                        continue;
                    case "varrandom":
                        int ri=eval.Read(effect.GetProperty("index")).Integer();
                        if(ri is <0 or >=60)throw new Gap("unproved VarRandom index");
                        var range=effect.GetProperty("range");
                        int lo=0,hi=eval.Read(range[0]).Integer();
                        if(range.GetArrayLength()==2)(lo,hi)=(hi,eval.Read(range[1]).Integer());
                        writes[ri]=(random??throw new Gap("missing shared VarRandom state")).NextRange(lo,hi);
                        continue;
                    case "defencemulset":
                        float defenseValue=eval.Read(effect.GetProperty("value")).Numeric();
                        bool reciprocal=eval.Read(effect.GetProperty("multype")).Integer()==0;
                        bool onHit=eval.Read(effect.GetProperty("onhit")).Truth();
                        defense=SourceRootDefense.FromNative(defenseValue,reciprocal,onHit);
                        if(!defense.Value.Valid)throw new Gap("unproved defense multiplier");
                        continue;
                    case "helper-root":
                        var helpers=facts.HelperTransaction??throw new Gap("missing live root Helper transaction");
                        if(!helpers.HasCapacity(facts.HelperSeat))continue;
                        bool HasRandom(JsonElement e)=>e.GetProperty("kind").GetString()=="assign"||e.GetProperty("kind").GetString()=="symbol"&&e.GetProperty("value").GetString()=="random"||
                            e.GetProperty("args").EnumerateArray().Any(HasRandom);
                        var helperFields=effect.EnumerateObject().Where(p=>p.Name is not ("kind" or "name" or "postype")).ToArray();
                        if(helperFields.Any(p=>HasRandom(p.Value)))throw new Gap("unproved helper operand RNG order");
                        var helperValues=helperFields.ToDictionary(p=>p.Name,p=>eval.Read(p.Value).Diagnostic(),StringComparer.Ordinal);
                        helpers.Create(facts.HelperSeat,phase,row.GetProperty("line").GetInt32(),effect.GetProperty("name").GetString()!,helperValues,effect.TryGetProperty("postype",out var anchor)?anchor.GetString()!:"p1",facts.HelperCreatorInstance,facts.WidthTransaction?.CurrentPosition);
                        continue;
                    case "velset-root": case "veladd-root": case "velmul-root":
                        var velocityTx=facts.VelocityTransaction??throw new Gap("missing native root velocity transaction");
                        foreach(var axis in new[]{"x","y"})
                            if(effect.TryGetProperty(axis,out var operand))velocityTx.Write(kind,axis,eval.Read(operand).Numeric());
                        continue;
                    case "posset-root": case "posadd-root":
                        var positionTx=facts.WidthTransaction??throw new Gap("missing native root position transaction");
                        foreach(var axis in new[]{"x","y"})
                            if(effect.TryGetProperty(axis,out var positionOperand))positionTx.Move(kind,axis,eval.Read(positionOperand).Numeric());
                        continue;
                    case "width-root":
                        var widthTx=facts.WidthTransaction??throw new Gap("missing live root Width transaction");
                        foreach(var name in new[]{"edge","player","value"})
                        {
                            if(!effect.TryGetProperty(name,out var vector))continue;
                            float front=eval.Read(vector[0]).Numeric();
                            float back=vector.GetArrayLength()==2?eval.Read(vector[1]).Numeric():0;
                            widthTx.Set(name,front,back);
                        }
                        continue;
                    case "attackmulset":
                        attack=new(eval.Read(effect.GetProperty("value")).Numeric());
                        if(!attack.Value.Valid)throw new Gap("unproved attack multiplier");
                        continue;
                    case "modifyexplod-root":
                        var modify=facts.ExplodTransaction??throw new Gap("missing root Explod transaction");
                        int selector=eval.Read(effect.GetProperty("id")).Integer();
                        if(selector < -1)throw new Gap("unproved root ModifyExplod selector");
                        // Native looks up matches before evaluating modifier operands.
                        if(modify.Count(selector)==0)continue;
                        float mx=eval.Read(effect.GetProperty("scalex")).Numeric();
                        float my=eval.Read(effect.GetProperty("scaley")).Numeric();
                        bool? ih=effect.TryGetProperty("ignorehitpause",out var ignore)?eval.Read(ignore).Truth():null;
                        modify.Modify(selector,mx,my,ih);
                        continue;
                    case "removeexplod-root":
                        (facts.ExplodTransaction??throw new Gap("missing root Explod transaction")).Remove(eval.Read(effect.GetProperty("id")).Diagnostic().AsInt);
                        continue;
                    case "explod-root":
                        var transaction=facts.ExplodTransaction??throw new Gap("missing root Explod transaction");
                        // Compile semantic fields explicitly; each scalar evaluates once.
                        bool RandomOperand(JsonElement e)=>(e.GetProperty("kind").GetString()=="symbol"&&e.GetProperty("value").GetString()=="random")||e.GetProperty("args").EnumerateArray().Any(RandomOperand);
                        var fields=effect.EnumerateObject().Where(p=>p.Name is not ("kind" or "postype")).ToArray();
                        if(fields.Any(p=>RandomOperand(p.Value)))throw new Gap("unproved native Explod random operand order");
                        var operands=fields.Where(p=>p.Name is not ("randomx" or "randomy")).ToDictionary(p=>p.Name,p=>eval.Read(p.Value).Diagnostic(),StringComparer.Ordinal);
                        if(effect.TryGetProperty("randomx",out var randomX))
                        {
                            var rng=random??throw new Gap("missing shared Explod random state");
                            float dx=eval.Read(randomX).Numeric()/2f,dy=eval.Read(effect.GetProperty("randomy")).Numeric()/2f;
                            operands["x"]=SourceActionValue.Number(operands["x"].AsFloat+rng.NextFloat(-dx,dx));
                            operands["y"]=SourceActionValue.Number(operands["y"].AsFloat+rng.NextFloat(-dy,dy));
                        }
                        transaction.Create(phase,i,row.GetProperty("line").GetInt32(),effect.GetProperty("postype").GetString()!,operands,facts.WidthTransaction?.CurrentPosition);
                        continue;
                    case "playsnd-local":
                        int soundActor=eval.NativeId();
                        if(soundActor<0)throw new Gap("unproved local PlaySnd owner");
                        int group=eval.Read(effect.GetProperty("group")).Diagnostic().AsInt;
                        int sample=eval.Read(effect.GetProperty("sample")).Diagnostic().AsInt;
                        var options=new Dictionary<string,SourceActionValue>(StringComparer.Ordinal);
                        foreach(string field in SoundOptions)
                        {
                            if(!effect.TryGetProperty(field,out var operand))continue;
                            var evaluated=eval.Read(operand);
                            options[field]=field is "lowpriority" or "loop" or "stopongethit" or "stoponchangestate"
                                ?new(evaluated.Truth()?1:0):field is "pan" or "abspan" or "freqmul"
                                ?SourceActionValue.Number(evaluated.Numeric()):new(evaluated.Diagnostic().AsInt);
                        }
                        int sc=options.TryGetValue("channel",out var requestedChannel)?requestedChannel.AsInt:-1;
                        bool low=options.TryGetValue("lowpriority",out var lowPriority)&&lowPriority.Truth;
                        if(sc < -1)throw new Gap("unproved local PlaySnd channel");
                        bool stop=options.TryGetValue("stopongethit",out var stopOnHit)?stopOnHit.Truth:sc==0;
                        soundPlays.Add(new(phase,row.GetProperty("line").GetInt32(),soundActor,effect.GetProperty("bank").GetString()!,
                            group,sample,sc,low,stop,new System.Collections.ObjectModel.ReadOnlyDictionary<string,SourceActionValue>(options)));
                        continue;
                    case "stopsnd-local":
                        int actorId=eval.NativeId(),channel=eval.Read(effect.GetProperty("channel")).Integer();
                        if(actorId<0||channel<0)throw new Gap("unproved local sound-stop owner/channel");
                        soundStops.Add(new(phase,row.GetProperty("line").GetInt32(),actorId,channel));
                        continue;
                    case "assertspecial-nomusic":
                        if(phase is not (-3 or -2)||!facts.Integers.TryGetValue("roundstate",out int musicPhase)||musicPhase is <0 or >=2)throw new Gap("Unlinked global NoMusic phase");
                        assertions|=SourceRootAssertions.NoMusic;
                        continue;
                    case "assertspecial-local":
                        foreach(var f in effect.GetProperty("flags").EnumerateArray())
                            assertions|=f.GetString() switch{"noairguard"=>SourceRootAssertions.NoAirGuard,"nojugglecheck"=>SourceRootAssertions.NoJuggleCheck,"noshadow"=>SourceRootAssertions.NoShadow,"unguardable"=>SourceRootAssertions.Unguardable,_=>throw new Gap("unproved local assertion")};
                        continue;
                    case "displaytoclipboard":
                    case "appendtoclipboard":
                        var parameters=effect.GetProperty("params").EnumerateArray().Select(p=>eval.Read(p).Diagnostic()).ToArray();
                        diagnostics.Add(new(phase,row.GetProperty("line").GetInt32(),kind,effect.GetProperty("text").GetString()!,parameters));
                        continue;
                    case "pause-root":
                        if(phase is not (-3 or -2)||facts.HitPause||pause!=null||!facts.OwnState||
                           !facts.Integers.TryGetValue("id",out int pauseOwner))
                            throw new Gap("Unlinked scripted Pause owner, phase or clock.");
                        pause=new(phase,row.GetProperty("line").GetInt32(),pauseOwner,eval.Read(effect.GetProperty("time")).Integer());
                        if(!pause.Valid)throw new Gap("Unproved scripted Pause duration.");
                        continue;
                    case "targetstate-root":
                        if(phase!=-3||facts.TargetTransfer is not {} transfer)throw new Gap("Reached unsupported target state transfer host.");
                        transfer.Request(eval.Read(effect.GetProperty("id")).Integer(),eval.Read(effect.GetProperty("destination")).Integer());continue;
                    case "changestate":
                        if(phase != -1)throw new Gap("reached negative state transition requires a live state-transfer host");
                        int destination=eval.Read(effect.GetProperty("destination")).Integer();
                        if(destination<0)throw new Gap("unproved negative ChangeState destination");
                        int? anim=effect.TryGetProperty("anim",out var a)?eval.Read(a).Integer():null;
                        if(anim is < -1)throw new Gap("unproved negative animation");
                        if(anim==-1)anim=null;
                        int? requestedCtrl=effect.TryGetProperty("ctrl",out var c)?eval.Read(c).Integer():null;
                        if(requestedCtrl is not (null or -1 or 0 or 1))throw new Gap("unproved control override");
                        bool? ctrl=requestedCtrl is null or -1?null:requestedCtrl==1;
                        return Result(SourceRouteStatus.Selected,destination,anim,ctrl,i,null);
                    default:throw new Gap("reached unsupported controller: "+(effect.TryGetProperty("sourceKind",out var k)?k.GetString():kind));
                }
            }
            catch(Exception error)when(error is Gap or OverflowException or DivideByZeroException or FormatException or KeyNotFoundException or InvalidOperationException)
            {return Result(SourceRouteStatus.Refused,null,null,null,i,error.Message);}
        }
        return Result(SourceRouteStatus.None,null,null,null,null,null);
    }

    // The source bytecode distinguishes integer, single precision and string.
    // Do not silently coerce an absent fact, undefined redirect or overflow.
    private readonly record struct Value(int Kind,int I,float F,string? S)
    {
        public static Value Int(int v)=>new(0,v,0,null);
        public static Value Float(float v)=>float.IsFinite(v)?new(1,0,v,null):throw new Gap("nonfinite source float");
        public static Value String(string v)=>new(2,0,0,v);
        public static Value Label(string v)=>new(3,0,0,v);
        public static Value Undefined()=>new(4,0,0,null);
        public static Value DirectUndefined()=>new(5,0,0,null);
        public static Value MissingEnemyName()=>new(6,0,0,null);
        public int Integer()=>Kind==0?I:throw new Gap("unproved integer conversion");
        public float Numeric()=>Kind==0?I:Kind==1?F:throw new Gap("numeric operand required");
        public SourceActionValue Diagnostic()=>Kind switch{0=>new(I),1=>new(0,F),4 or 5 or 6=>throw new Gap("unproved undefined diagnostic value"),_=>new(0,null,S)};
        public bool Truth()=>Kind is 4 or 5?false:Kind>=2?throw new Gap("numeric condition required"):Kind==0?I!=0:F!=0;
    }
    private sealed class Evaluation(SourceRouteFacts facts,HashSet<string> active,Dictionary<int,int> writes,Dictionary<int,float> floatWrites,SourceRandomFrame? random)
    {
        public int? PowerWrite {get;private set;}
        public void AddPower(int delta)
        {
            int current=IntegerFact("power"),max=IntegerFact("powermax");
            if(max<0||current<0||current>max)throw new Gap("Invalid live root power boundary.");
            PowerWrite=(int)Math.Clamp((long)current+delta,0,max);
        }
        public void SetPower(int value)
        {
            int current=IntegerFact("power"),max=IntegerFact("powermax");
            if(max<0||current<0||current>max)throw new Gap("Invalid live root power boundary.");
            PowerWrite=Math.Clamp(value,0,max);
        }
        public int Variable(int index)
        {
            if(index is <0 or >=60)throw new Gap("unproved root variable index");
            if(writes.TryGetValue(index,out int value))return value;
            return IntegerFact($"var({index})");
        }
        public int NativeId()=>IntegerFact("id");
        private int IntegerFact(string key)
        {
            if(key=="power"&&PowerWrite is int power)return power;
            if(facts.HelperTransaction is {} helpers)
            {
                int seat=facts.HelperSeat;string member=key;
                foreach(string prefix in new[]{"enemy(0),","enemynear(0),"})if(member.StartsWith(prefix,StringComparison.Ordinal))
                {seat=1-seat;member=member[prefix.Length..];break;}
                if(member=="numhelper")return helpers.Count(seat);
                if(member.StartsWith("numhelper(",StringComparison.Ordinal)&&member.EndsWith(')')&&
                    int.TryParse(member.AsSpan(10,member.Length-11),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int helperId))
                    return helpers.Count(seat,helperId);
                if(member.StartsWith("helper(",StringComparison.Ordinal)&&member.IndexOf("),",StringComparison.Ordinal) is int end&&end>7&&
                   int.TryParse(member.AsSpan(7,end-7),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int selector))
                {
                    var h=helpers.Subjects(seat).FirstOrDefault(a=>selector<=0||a.Id==selector);
                    string field=member[(end+2)..];
                    if(h is null)throw new Gap("missing helper "+selector);
                    int? result=field switch{"stateno"=>h.State,"time"=>h.Time,"anim"=>h.Animation,"facing"=>h.Facing,
                        "id"=>h.NativeId,"ishelper"=>1,"ctrl"=>h.Control is bool ctrl?ctrl?1:0:null,_=>null};
                    if(field.StartsWith("var(",StringComparison.Ordinal)&&field.EndsWith(')')&&
                       int.TryParse(field.AsSpan(4,field.Length-5),out int slot)&&h.Variables is {} vars&&vars.TryGetValue(slot,out int v))result=v;
                    return result??throw new Gap("missing helper read: "+field);
                }
            }
            if(facts.ExplodTransaction is {} transaction)
            {
                if(key=="numexplod")return transaction.Count();
                if(key.StartsWith("numexplod(",StringComparison.Ordinal)&&key.EndsWith(')')&&
                   int.TryParse(key.AsSpan(10,key.Length-11),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int id))return transaction.Count(id);
            }
            if(facts.TargetTransfer?.Integer(key) is int targetFact)return targetFact;
            if(facts.WidthTransaction?.Integer(key) is int widthFact)return widthFact;
            return facts.Integers.TryGetValue(key,out var value)?value:facts.LiveInteger?.Invoke(key)??throw new Gap("missing live integer: "+key);
        }
        public Value FloatVariable(int index)
        {
            if(index is <0 or >=40)throw new Gap("unproved root float variable index");
            return floatWrites.TryGetValue(index,out float value)?Value.Float(value):FloatFact($"fvar({index})");
        }
        private Value Label(string key)
            =>facts.Strings.TryGetValue(key,out string? value)&&SourceRootIdentity.ValidText(value)?Value.Label(value):throw new Gap("missing live source label: "+key);
        private Value FloatFact(string key)
        {
            if(facts.HelperTransaction is {} helpers)
            {
                int seat=facts.HelperSeat;string member=key;
                foreach(string prefix in new[]{"enemy(0),","enemynear(0),"})if(member.StartsWith(prefix,StringComparison.Ordinal))
                {seat=1-seat;member=member[prefix.Length..];break;}
                if(member.StartsWith("helper(",StringComparison.Ordinal)&&member.IndexOf("),",StringComparison.Ordinal) is int end&&end>7&&
                   int.TryParse(member.AsSpan(7,end-7),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int selector))
                {
                    var h=helpers.Subjects(seat).FirstOrDefault(a=>selector<=0||a.Id==selector);
                    string field=member[(end+2)..];
                    if(h is null)throw new Gap("missing helper "+selector);
                    if(field.StartsWith("fvar(",StringComparison.Ordinal)&&field.EndsWith(')')&&
                       int.TryParse(field.AsSpan(5,field.Length-6),out int slot)&&h.Floats is {} vars&&vars.TryGetValue(slot,out float v))
                        return Value.Float(v);
                    throw new Gap("missing helper float read: "+field);
                }
            }
            if(facts.VelocityTransaction?.Read(key) is float velocityFact)return Value.Float(velocityFact);
            if(facts.WidthTransaction?.Float(key) is float widthFact)return Value.Float(widthFact);
            return facts.Floats.TryGetValue(key,out var value)?Value.Float(value):throw new Gap("missing live float: "+key);
        }
        private static Value Boolean(bool b)=>Value.Int(b?1:0);
        private static int Compare(Value a,Value b)
        {
            if(a.Kind is 4 or 6||b.Kind is 4 or 6)throw new Gap("unproved undefined comparison");
            if(a.Kind>=2||b.Kind>=2)
            {
                if(a.Kind<2||b.Kind<2)throw new Gap("mixed source string comparison");
                if((a.Kind==3||b.Kind==3)&&(!SourceRootIdentity.ValidText(a.S)||!SourceRootIdentity.ValidText(b.S)||
                    a.Kind==2&&a.S is {Length:1} ax&&"SCALIHN".Contains(ax,StringComparison.Ordinal)||
                    b.Kind==2&&b.S is {Length:1} bx&&"SCALIHN".Contains(bx,StringComparison.Ordinal)))throw new Gap("unproved DEF identity literal");
                return StringComparer.OrdinalIgnoreCase.Compare(a.S,b.S);
            }
            return a.Kind==0&&b.Kind==0?a.I.CompareTo(b.I):a.Numeric().CompareTo(b.Numeric());
        }
        // Source loader preserves invalid UTF-8 bytes as Latin-1 text. A C1
        // character in a literal whose Latin-1 bytes are invalid UTF-8 cannot
        // equal a proved ASCII DEF label in native ToLower byte/string equality:
        // it remains non-ASCII if decoded as valid UTF-8, or becomes RuneError.
        // Do not widen identity admission to other encodings or Unicode folds.
        private static bool ProvablyDifferentLegacyLabel(Value label,Value literal)
        {
            if(label.Kind!=3||literal.Kind!=2||!SourceRootIdentity.ValidText(label.S)||
               literal.S is not {Length:>0 and <=128} text||!text.Any(c=>c is >= '\u0080' and <= '\u009f')||
               text.Any(c=>c<' '||c>'\u00ff'||c is '"' or ';' or '\\'))return false;
            try{_=new System.Text.UTF8Encoding(false,true).GetString(System.Text.Encoding.Latin1.GetBytes(text));return false;}
            catch(System.Text.DecoderFallbackException){return true;}
        }
        private static Value Relation(string op,Value a,Value b)
        {
            // Native p4name queries enemyNear(c,1,true). In a proved single-opponent
            // host this is Undefined; eq/ne against a real string are false/true.
            if(a.Kind==6||b.Kind==6)
            {
                if(op is "=" or "!="&&(a.Kind==6&&b.Kind==2||b.Kind==6&&a.Kind==2))return Boolean(op=="!=");
                throw new Gap("unproved missing enemy name comparison");
            }
            if(op is "=" or "!="&&(ProvablyDifferentLegacyLabel(a,b)||ProvablyDifferentLegacyLabel(b,a)))
                return Boolean(op=="!=");
            // Direct AnimElemTime returns native Undefined when its known AIR index is invalid.
            // The pinned native numeric comparison converts this exact undefined to zero;
            // legacy AnimElem uses the separate skip-comparison path.
            if(a.Kind==5&&b.Kind is 0 or 1 or 5)a=Value.Int(0);
            if(b.Kind==5&&a.Kind is 0 or 1)b=Value.Int(0);
            if(a.Kind==5||b.Kind==5)throw new Gap("unproved undefined string comparison");
            if((a.Kind>=2||b.Kind>=2)&&op is not ("=" or "!="))throw new Gap("unproved string ordering");
            int c=Compare(a,b);
            return Boolean(op switch{"="=>c==0,"!="=>c!=0,"<"=>c<0,"<="=>c<=0,">"=>c>0,">="=>c>=0,_=>throw new Gap("unknown comparison")});
        }
        public Value Read(JsonElement node)=>Read(ExprNode.Parse(node));
        public Value Read(ExprNode node)
        {
            var kind=node.Kind;var op=node.Op;
            var args=node.Args;
            switch(kind)
            {
                case "number" when args.Length==0:
                    return op.Contains('.')?Value.Float(float.Parse(op,CultureInfo.InvariantCulture)):Value.Int(int.Parse(op,CultureInfo.InvariantCulture));
                case "string" when args.Length==0:return Value.String(op);
                case "symbol" when args.Length==0:
                    if(op=="random" && random is not null)return Value.Int(random.Next());
                    if(op is "name" or "authorname" or "p2name")return Label(op);
                    if(op=="p4name"&&facts.ProvenSingleEnemyNames)return Value.MissingEnemyName();
                    if(IntegerSymbols.Contains(op))return Value.Int(IntegerFact(op));
                    if(FloatSymbols.Contains(op))return FloatFact(op);
                    if(StringSymbols.Contains(op))
                    {
                        if(!facts.Strings.TryGetValue(op,out string? axis)||axis is null)throw new Gap("missing live axis: "+op);
                        if(axis.Length!=1||!(op.Contains("statetype")?"SCAL":"IAH").Contains(axis,StringComparison.Ordinal))throw new Gap("unproved native axis");
                        return Value.String(axis);
                    }
                    throw new Gap("unsupported source symbol: "+op);
                case "legacy-animelem" when args.Length==2:
                    int legacyElement=Read(args[0]).Integer();
                    if(legacyElement<=0)throw new Gap("invalid legacy AnimElem index");
                    // Native old AnimElem skips its comparison when animElemTime is
                    // undefined (OC_jsf8). Known invalid current AIR elements differ from missing facts.
                    if(facts.KnownUndefinedLegacyAnimElem?.Invoke(legacyElement)==true)return Value.Undefined();
                    return Relation(op,Value.Int(IntegerFact($"animelemtime({legacyElement})")),Read(args[1]));
                case "call":
                    if(op=="ishelper"&&args.Length is 1 or 2)
                    {
                        var idArgs=args.Select(p=>Read(p).Integer()).ToArray();
                        // Char.isHelper first returns false for a root; legacy single
                        // ID compares the script ID, not the allocated native ID.
                        if(IntegerFact("ishelper")==0)return Boolean(false);
                        if(idArgs.Length!=1||facts.HelperScriptId is not int helperId)
                            throw new Gap("unproved helper index selection");
                        int id=idArgs[0];
                        return Boolean(id==int.MinValue||id>=0&&id==helperId);
                    }
                    if(op=="const"&&args.Length==1&&args[0].Kind=="symbol")
                    {
                        string? constant=args[0].Op;
                        if(constant is "data.life" or "data.power" or "data.attack" or "data.defence")return Value.Int(IntegerFact($"const({constant})"));
                        if(constant is "movement.yaccel" or "size.xscale" or "size.yscale" or "size.height")return FloatFact($"const({constant})");
                    }
                    if(op=="gethitvar"&&args.Length==1&&args[0].Kind=="symbol")
                    {
                        string? ownHitField=args[0].Op;
                        if(ownHitField is "damage" or "hittime" or "hitcount" or "hitshaketime" or "animtype" or "slidetime" or "guarded")return Value.Int(IntegerFact($"gethitvar({ownHitField})"));
                        if(ownHitField is "yaccel" or "xvel")return FloatFact($"gethitvar({ownHitField})");
                    }
                    if(args.Length==1)
                    {
                        var a=Read(args[0]);
                        if(op=="var")return Value.Int(Variable(a.Integer()));
                        if(op=="sysvar"&&a.Integer() is >=0 and <16)return Value.Int(IntegerFact($"sysvar({a.Integer()})"));
                        if(op=="fvar")return FloatVariable(a.Integer());
                        if(op=="animelemno"&&a.Integer()==0)
                        {
                            int elem=IntegerFact("animelemno(0)");
                            if(elem<=0)throw new Gap("Unproved current AIR element.");
                            return Value.Int(elem);
                        }
                        if(op=="animelemtime"&&facts.KnownUndefinedLegacyAnimElem?.Invoke(a.Integer())==true)return Value.DirectUndefined();
                        if(op is "animelemtime" or "numprojid" or "numhelper" or "numtarget" or "selfanimexist" or "numexplod" or "projcontacttime" or "projhittime" or "projguardedtime")return Value.Int(IntegerFact($"{op}({a.Integer()})"));
                        if(op=="abs")return a.Kind==0?Value.Int(Math.Abs(a.I)):Value.Float(MathF.Abs(a.Numeric()));
                        if(op is "floor" or "ceil")
                        {
                            var v=a.Numeric();return Value.Int(checked((int)(op=="floor"?MathF.Floor(v):MathF.Ceiling(v))));
                        }
                    }
                    if(op=="ifelse"&&args.Length==3)
                    {
                        var c=Read(args[0]);var a=Read(args[1]);var b=Read(args[2]);if(c.Kind==4)throw new Gap("unproved undefined ifelse condition");return c.Truth()?a:b;
                    }
                    throw new Gap("unsupported source function: "+op);
                case "redirect" when args.Length==2:
                    // Only caller-resolved live subject facts are accepted. A missing
                    // helper/enemy is not a zero-valued synthetic actor.
                    var subject=args[0];var member=args[1];
                    string subjectName=subject.Op;
                    var subjectArgs=subject.Args;
                    if(subjectName is not ("enemynear" or "enemy" or "helper" or "root" or "parent" or "target")||subjectArgs.Length>1||
                        subject.Kind is not ("symbol" or "call")||
                        (subjectName=="helper"&&subjectArgs.Length!=1)||(subjectName is "root" or "parent"&&(subjectArgs.Length!=0||facts.SubjectCommands==null)))throw new Gap("unsupported source redirect subject");
                    int selector=subjectArgs.Length==0?(subjectName=="target"?-1:0):Read(subjectArgs[0]).Integer();
                    if(selector<0&&!(subjectName=="target"&&subjectArgs.Length==0))throw new Gap("unproved redirect selector");
                    string prefix=$"{subjectName}({selector}),";
                    string field=member.Op;
                    var parameters=member.Args;
                    if(member.Kind=="symbol"&&parameters.Length==0)
                    {
                        if(field is "name" or "authorname" or "p2name")return Label(prefix+field);
                        if(IntegerSymbols.Contains(field))return Value.Int(IntegerFact(prefix+field));
                        if(FloatSymbols.Contains(field))return FloatFact(prefix+field);
                        if(StringSymbols.Contains(field)&&facts.Strings.TryGetValue(prefix+field,out var axis)&&axis is {Length:1}&&
                            (field.Contains("statetype")?"SCAL":"IAH").Contains(axis,StringComparison.Ordinal))return Value.String(axis);
                    }
                    if(member.Kind=="call"&&parameters.Length==1)
                    {
                        if(field=="const"&&parameters[0].Kind=="symbol")
                        {
                            string? constant=parameters[0].Op;
                            if(constant is "data.life" or "data.power" or "data.attack" or "data.defence")return Value.Int(IntegerFact(prefix+$"const({constant})"));
                            if(constant is "movement.yaccel" or "size.xscale" or "size.yscale" or "size.height")return FloatFact(prefix+$"const({constant})");
                        }
                        if(field=="gethitvar"&&parameters[0].Kind=="symbol")
                        {
                            string? hitField=parameters[0].Op;
                            if(hitField is "damage" or "hittime" or "hitcount" or "hitshaketime" or "animtype" or "slidetime" or "guarded")return Value.Int(IntegerFact(prefix+$"gethitvar({hitField})"));
                            if(hitField is "yaccel" or "xvel")return FloatFact(prefix+$"gethitvar({hitField})");
                        }
                        int n=Read(parameters[0]).Integer();
                        if(field=="var"&&n is >=0 and <60)return Value.Int(IntegerFact(prefix+$"var({n})"));
                        if(field=="fvar"&&n is >=0 and <40)return FloatFact(prefix+$"fvar({n})");
                        if(field is "animelemtime" or "numprojid" or "numhelper" or "numtarget" or "selfanimexist" or "numexplod" or "projcontacttime" or "projhittime" or "projguardedtime")return Value.Int(IntegerFact(prefix+$"{field}({n})"));
                    }
                    throw new Gap("unsupported source redirect member");
                case "assign" when op==":="&&args.Length==2:
                    var target=args[0];
                    string? family=target.Op;
                    var sub=target.Args;
                    if(target.Kind!="call"||family is not ("var" or "fvar")||
                       sub.Length!=1||sub[0].Kind!="number"||
                       !int.TryParse(sub[0].Op,NumberStyles.None,CultureInfo.InvariantCulture,out int slot)||
                       slot<0||slot>=(family=="var"?60:40))throw new Gap("unproved assignment register");
                    var assigned=Read(args[1]);
                    if(family=="var")
                    {
                        // Use the same checked numeric conversion as this candidate VarSet.
                        int v=assigned.Integer();writes[slot]=v;return Value.Int(v);
                    }
                    float fv=assigned.Numeric();floatWrites[slot]=fv;return Value.Float(fv);
                case "unary" when args.Length==1:
                    if(op=="-"&&args[0].Kind=="number"&&args[0].Op=="2147483648")return Value.Int(int.MinValue);
                    var u=Read(args[0]);
                    if(u.Kind==5&&op=="!")return u;
                    return op switch{"!"=>Boolean(!u.Truth()),"~"=>Value.Int(~u.Integer()),"+"=>u.Kind>=2?throw new Gap("numeric unary operand"):u,
                        "-"=>u.Kind==0?Value.Int(checked(-u.I)):Value.Float(-u.Numeric()),_=>throw new Gap("unsupported unary")};
                case "interval" when args.Length==3:
                    var x=Read(args[0]);var lo=Read(args[1]);var hi=Read(args[2]);
                    if(x.Kind==5||lo.Kind==5||hi.Kind==5)return Value.DirectUndefined();
                    if(op.Length<3||x.Kind>=2||lo.Kind>=2||hi.Kind>=2)throw new Gap("unproved interval");
                    bool inside=(op[^2]=='['?Compare(x,lo)>=0:Compare(x,lo)>0)&&(op[^1]==']'?Compare(x,hi)<=0:Compare(x,hi)<0);
                    return Boolean(op.StartsWith('=')?inside:!inside);
                case "binary" when args.Length==2:
                    if(args[1].Kind=="attr-mask")
                    {
                        string[] mask=args[1].Op.Split(',');
                        if(op is not ("=" or "!=")||mask.Length<2||mask[0].Length==0||mask[0].Any(ch=>!"SCA".Contains(ch))||
                           mask.Skip(1).Any(t=>t is not ("NA" or "NT" or "NP" or "SA" or "ST" or "SP" or "HA" or "HT" or "HP" or "AA" or "AT" or "AP" or "N" or "S" or "H" or "A")))
                            throw new Gap("unproved source HitDefAttr mask");
                        var operand=args[0];string key="movetype";
                        if(operand.Kind=="redirect")
                        {
                            var red=operand.Args;
                            if(red.Length!=2||red[1].Kind!="symbol"||red[1].Op!="hitdefattr")
                                throw new Gap("unproved HitDefAttr redirect");
                            string? targetName=red[0].Op;
                            var targetArgs=red[0].Args;
                            if(targetName is not ("enemy" or "enemynear")||targetArgs.Length>1)
                                throw new Gap("unproved HitDefAttr subject");
                            int hitSelector=targetArgs.Length==0?0:Read(targetArgs[0]).Integer();
                            if(hitSelector!=0)throw new Gap("unproved HitDefAttr selector");
                            key=$"{targetName}(0),movetype";
                        }
                        else if(operand.Kind!="symbol"||operand.Op!="hitdefattr")
                            throw new Gap("unproved HitDefAttr expression");
                        // Native Char.hitDefAttr first requires MT_A. Do not invent an active payload.
                        if(!facts.Strings.TryGetValue(key,out var move))throw new Gap("unproved live HitDefAttr actor");
                        if(move is "I" or "H")return Boolean(op=="!=");
                        if(move!="A"||facts.HitAttributes==null||!facts.HitAttributes.TryGetValue(key,out var attr))
                            throw new Gap("unproved active HitDefAttr");
                        if(attr.Length==0)return Boolean(op=="!=");
                        if(attr.Length!=4||attr[1]!=','||!"SCA".Contains(attr[0])||!"NSH".Contains(attr[2])||!"ATP".Contains(attr[3]))
                            throw new Gap("invalid active HitDefAttr receipt");
                        bool attackMatch=mask.Skip(1).Any(t=>t.Length==1?(t[0]==attr[2]||t=="A"&&attr[2]=='H'):
                            t==attr[2..]||(t[0]=='A'&&t[1]==attr[3]));
                        bool matched=mask[0].Contains(attr[0])&&attackMatch;
                        return Boolean(matched==(op=="="));
                    }
                    // CNS command trigger compiles to a named command boolean, not string equality.
                    if(args[0].Kind=="symbol"&&args[0].Op=="command")
                    {
                        var name=Read(args[1]);
                        if(name.Kind!=2||op is not ("=" or "!="))throw new Gap("unproved CMD predicate");
                        return Boolean(active.Contains(name.S!)==(op=="="));
                    }
                    if(args[0].Kind=="redirect")
                    {
                        var red=args[0].Args;
                        if(red.Length==2&&red[1].Kind=="symbol"&&red[1].Op=="command")
                        {
                            string? redirected=red[0].Op;
                            var indices=red[0].Args;
                            if(redirected is "enemy" or "enemynear")
                            {
                                if(indices.Length>1||indices.Length==1&&Read(indices[0]).Integer()!=0)
                                    throw new Gap("unproved redirected CMD selector");
                                redirected+="(0)";
                            }
                            else if(redirected is not ("root" or "parent")||indices.Length!=0)
                                throw new Gap("unproved redirected CMD subject");
                            if(facts.SubjectCommands==null||!facts.SubjectCommands.TryGetValue(redirected,out var names)||op is not ("=" or "!="))
                                throw new Gap("unproved redirected CMD predicate");
                            var name=Read(args[1]);
                            if(name.Kind!=2)throw new Gap("unproved redirected CMD name");
                            return Boolean(names.Contains(name.S!,StringComparer.Ordinal)==(op=="="));
                        }
                    }
                    // The legacy compiler emits a flagged TeamMode comparison.
                    // Require a real mode from this actor's match-side history.
                    string? teamKey=null;
                    if(args[0].Kind=="symbol"&&args[0].Op=="teammode")teamKey="teammode";
                    else if(args[0].Kind=="redirect")
                    {
                        var red=args[0].Args;
                        if(red.Length==2&&red[1].Kind=="symbol"&&red[1].Op=="teammode")
                        {
                            string? teamSubject=red[0].Op;
                            var indices=red[0].Args;
                            if(teamSubject is not ("enemy" or "enemynear")||indices.Length>1||indices.Length==1&&Read(indices[0]).Integer()!=0)
                                throw new Gap("unproved TeamMode redirect");
                            teamKey=teamSubject+"(0),teammode";
                        }
                    }
                    if(teamKey!=null)
                    {
                        string? mode=args[1].Op;
                        if(op is not ("=" or "!=")||args[1].Kind!="symbol"||
                            mode is not ("single" or "simul" or "turns" or "tag"))throw new Gap("unproved team mode predicate");
                        if(!facts.Strings.TryGetValue(teamKey,out string? actual)||actual is not ("single" or "simul" or "turns" or "tag"))
                            throw new Gap("missing live team mode");
                        return Boolean((mode==actual)==(op=="="));
                    }
                    // Native legacy ProjContactID = 1 is ProjContactTime(ID)==0,
                    // not an integer comparison against a status or the timer's age.
                    // =0 negates this default comparison; the ordered compiler lowers
                    // bounded literal comma variants to explicit guarded timer ASTs.
                    if(args[0].Kind=="symbol")
                    {
                        string key=args[0].Op;
                        foreach(string projectilePrefix in new[]{"projcontact","projguarded","projhit"})
                        {
                            if(!key.StartsWith(projectilePrefix,StringComparison.Ordinal))continue;
                            var suffix=key.AsSpan(projectilePrefix.Length);
                            int id=0;
                            if(suffix.Length!=0&&!int.TryParse(suffix,NumberStyles.None,CultureInfo.InvariantCulture,out id))break;
                            if(op!="="||args[1].Kind!="number"||args[1].Op is not ("0" or "1"))
                                throw new Gap("unproved legacy projectile comparison");
                            bool contact=IntegerFact($"{projectilePrefix}time({id})")==0;
                            return Boolean(contact==(args[1].Op=="1"));
                        }
                    }
                    // Inside a CNS controller expression &&/|| are eager in the pinned
                    // compiler. Only triggerall/numbered trigger lines short-circuit.
                    var lhs=Read(args[0]);var rhs=Read(args[1]);
                    if(op is "=" or "!=" or "<" or "<=" or ">" or ">=")return Relation(op,lhs,rhs);
                    if(op is "&&" or "||" or "^^")
                    {
                        bool l=lhs.Truth(),r=rhs.Truth();
                        return Boolean(op=="&&"?l&&r:op=="||"?l||r:l!=r);
                    }
                    if(op is "&" or "|" or "^" or "%")
                    {
                        int l=lhs.Integer(),r=rhs.Integer();
                        return Value.Int(op switch{"&"=>l&r,"|"=>l|r,"^"=>l^r,_=>l%r});
                    }
                    if(lhs.Kind==0&&rhs.Kind==0)return Value.Int(op switch
                    { "+"=>checked(lhs.I+rhs.I),"-"=>checked(lhs.I-rhs.I),"*"=>checked(lhs.I*rhs.I),"/"=>lhs.I/rhs.I,_=>throw new Gap("unsupported integer operator: "+op)});
                    float lf=lhs.Numeric(),rf=rhs.Numeric();
                    return Value.Float(op switch{"+"=>lf+rf,"-"=>lf-rf,"*"=>lf*rf,"/"=>lf/rf,_=>throw new Gap("unsupported float operator: "+op)});
                default:throw new Gap("unsupported source expression: "+kind+" "+op);
            }
        }
    }
}
