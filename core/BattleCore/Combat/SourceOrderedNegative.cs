using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

public sealed record SourceNegativeChoice(SourceRouteStatus Status,IReadOnlyDictionary<int,int> VariableWrites,
    IReadOnlyList<int> CompletedPhases,int? RefusedPhase,int? RefusedLine,string? Reason,SourceRandomState? Random,
    IReadOnlyDictionary<int,IReadOnlyDictionary<int,int>> PhaseWrites)
{
    public IReadOnlyDictionary<int,float> FloatWrites {get;init;}=new Dictionary<int,float>();
    public IReadOnlyDictionary<int,IReadOnlyDictionary<int,float>> PhaseFloatWrites {get;init;}=new Dictionary<int,IReadOnlyDictionary<int,float>>();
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

// Authored legacy root negative phases. This transaction is limited to local
// integer and float writes and deliberately rejects reached nonlocal effects or state
// transitions. The caller remains responsible for binding live root facts and
// committing before the distinct -1 phase; foreign state ownership is allowed
// for -2, while native root -3 is restricted to the current owner's library.
public sealed class SourceOrderedNegative
{
    private readonly string _archive,_bank;
    private readonly JsonElement[][] _rows;
    internal bool HasUncompiledRootPowerWrites=>_rows.Any(rows=>rows.Any(SourceOrderedSelection.UncompiledRootPowerWrite));
    private static bool Hex(string? s)=>s is {Length:64}&&s.All(Uri.IsHexDigit);
    private static void Need(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    private SourceOrderedNegative(JsonElement root,SourceCommandBank bank)
    {
        _archive=root.GetProperty("archive").GetString()!;_bank=root.GetProperty("commandBank").GetString()!;
        Need(root.GetProperty("schema").GetString()=="source-ordered-negative-v1"&&
             root.GetProperty("engine").GetString()=="5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"&&
             _archive==bank.Archive&&string.Equals(_bank,bank.Identity,StringComparison.OrdinalIgnoreCase)&&
             string.Equals(root.GetProperty("commandSource").GetString(),bank.CommandSource,StringComparison.OrdinalIgnoreCase),"Wrong negative source bank.");
        var common=root.GetProperty("commonSource");
        Need(common.ValueKind==JsonValueKind.Null||common.GetString()=="d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0","Unproved external common source.");
        var members=new Dictionary<string,string>();
        foreach(var m in root.GetProperty("executableMembers").EnumerateArray())
        {
            string name=m.GetProperty("member").GetString()!,sha=m.GetProperty("source").GetString()!;
            Need(!string.IsNullOrWhiteSpace(name)&&!name.EndsWith(".zss",StringComparison.OrdinalIgnoreCase)&&Hex(sha)&&members.TryAdd(name,sha),"Invalid negative source inventory.");
        }
        Need(members.Count is >0 and <=256,"Invalid negative member count.");
        var phases=root.GetProperty("phases").EnumerateArray().ToArray();
        Need(phases.Length==2&&phases[0].GetProperty("state").GetInt32()==-3&&phases[1].GetProperty("state").GetInt32()==-2,"Wrong negative execution order.");
        _rows=new JsonElement[2][];
        for(int i=0;i<2;i++)
        {
            var p=phases[i];var member=p.GetProperty("member").GetString();var source=p.GetProperty("source").GetString();
            var rows=_rows[i]=p.GetProperty("controllers").EnumerateArray().Select(r=>r.Clone()).ToArray();
            if(member is null)Need(source is null&&p.GetProperty("line").ValueKind==JsonValueKind.Null&&rows.Length==0,"Unproved absent negative phase.");
            else
            {
                int line=p.GetProperty("line").GetInt32();
                Need(members.TryGetValue(member,out var expected)&&string.Equals(source,expected,StringComparison.OrdinalIgnoreCase)&&line>0&&
                     rows.All(r=>r.GetProperty("line").GetInt32()>line),"Unproved negative phase owner.");
            }
            SourceOrderedSelection.ValidateRows(rows);
        }
    }
    public static SourceOrderedNegative Parse(byte[] wire,string digest,SourceCommandBank bank)
    {
        Need(Hex(digest)&&wire.Length is >0 and <=32*1024*1024&&Convert.ToHexString(SHA256.HashData(wire)).Equals(digest,StringComparison.OrdinalIgnoreCase),"Negative source digest mismatch.");
        try{using var doc=JsonDocument.Parse(wire,new JsonDocumentOptions{MaxDepth=128});return new(doc.RootElement,bank);}
        catch(Exception e)when(e is JsonException or InvalidOperationException or KeyNotFoundException or NullReferenceException or FormatException or OverflowException)
        {throw new ArgumentException("Invalid negative source bank.",e);}
    }
    internal bool OwnsPause(SourceScriptPauseRequest request)=>request.Valid&&_rows[request.Phase+3].Any(r=>
        r.GetProperty("line").GetInt32()==request.SourceLine&&r.GetProperty("effect").GetProperty("kind").GetString()=="pause-root");
    public SourceNegativeChoice Run(SourceCommandBank bank,SourceCommandBankCursor cursor,SourceRouteFacts facts,SourceRandomState? random=null)
    {
        Need(_archive==bank.Archive&&string.Equals(_bank,bank.Identity,StringComparison.OrdinalIgnoreCase),"Wrong command bank for negative source.");
        var active=bank.ActiveNames(cursor).ToHashSet(StringComparer.Ordinal);
        var draws=random is {} start?new SourceRandomFrame(start):null;
        var complete=new List<int>();var writes=new Dictionary<int,int>();
        var byPhase=new Dictionary<int,IReadOnlyDictionary<int,int>>();
        var floatWrites=new Dictionary<int,float>();
        var floatsByPhase=new Dictionary<int,IReadOnlyDictionary<int,float>>();
        var diagnostics=new List<SourceRouteDiagnostic>();
        var soundStops=new List<SourceRouteSoundStop>();
        var soundPlays=new List<SourceRouteSoundPlay>();
        var assertions=SourceRootAssertions.None;
        var hitBy=new List<SourceActionEffect>();var visuals=new List<SourceActionEffect>();
        SourceRootDefense? defense=null;
        SourceRootAttack? attack=null;
        SourceScriptPauseRequest? pause=null;
        int? powerWrite=null;
        SourceNegativeChoice Result(SourceRouteStatus status,int? phase=null,int? line=null,string? reason=null)=>
            new(status,status==SourceRouteStatus.Refused?new Dictionary<int,int>():new Dictionary<int,int>(writes),complete.ToArray(),phase,line,reason,status==SourceRouteStatus.Refused?random:draws?.State,
                status==SourceRouteStatus.Refused?new Dictionary<int,IReadOnlyDictionary<int,int>>():new Dictionary<int,IReadOnlyDictionary<int,int>>(byPhase))
            {PowerWrite=status==SourceRouteStatus.Refused?null:powerWrite,FloatWrites=status==SourceRouteStatus.Refused?new Dictionary<int,float>():new Dictionary<int,float>(floatWrites),
             PhaseFloatWrites=status==SourceRouteStatus.Refused?new Dictionary<int,IReadOnlyDictionary<int,float>>():new Dictionary<int,IReadOnlyDictionary<int,float>>(floatsByPhase),Diagnostics=status==SourceRouteStatus.Refused?Array.Empty<SourceRouteDiagnostic>():diagnostics.ToArray(),Assertions=status==SourceRouteStatus.Refused?SourceRootAssertions.None:assertions,DefenseWrite=status==SourceRouteStatus.Refused?null:defense,AttackWrite=status==SourceRouteStatus.Refused?null:attack,Pause=status==SourceRouteStatus.Refused?null:pause,SoundStops=status==SourceRouteStatus.Refused?Array.Empty<SourceRouteSoundStop>():soundStops.ToArray(),SoundPlays=status==SourceRouteStatus.Refused?Array.Empty<SourceRouteSoundPlay>():soundPlays.ToArray(),HitByWrites=status==SourceRouteStatus.Refused||hitBy.Count==0?null:hitBy.ToArray(),ReactionVisuals=status==SourceRouteStatus.Refused||visuals.Count==0?null:visuals.ToArray()};
        if(facts.GlobalPaused)return Result(SourceRouteStatus.Suppressed);
        var ints=new Dictionary<string,int>(facts.Integers,StringComparer.Ordinal);
        var floats=new Dictionary<string,float>(facts.Floats,StringComparer.Ordinal);
        foreach(int phase in SourceRootNegativeSchedule.Phases(()=>facts.OwnState,()=>facts.KeyControl,facts.GlobalPaused,false))
        {
            var r=SourceOrderedSelection.EvaluateRows(_rows[phase+3],active,facts with{Integers=ints,Floats=floats},false,phase,draws);
            if(r.Status==SourceRouteStatus.Refused)return Result(r.Status,phase,r.SourceLine,r.Reason);
            Need(r.Status==SourceRouteStatus.None,"Unsupported negative transition result.");
            if(r.PowerWrite is int power){powerWrite=power;ints["power"]=power;}
            foreach(var v in r.VariableWrites){writes[v.Key]=v.Value;ints[$"var({v.Key})"]=v.Value;}
            foreach(var v in r.FloatWrites){floatWrites[v.Key]=v.Value;floats[$"fvar({v.Key})"]=v.Value;}
            diagnostics.AddRange(r.Diagnostics);soundStops.AddRange(r.SoundStops);soundPlays.AddRange(r.SoundPlays);assertions|=r.Assertions;defense=r.DefenseWrite??defense;attack=r.AttackWrite??attack;
            if(r.Pause is {} request)
            {
                if(pause!=null)return Result(SourceRouteStatus.Refused,phase,request.SourceLine,"Unlinked repeated same-frame scripted Pause.");
                pause=request;
            }
            if(r.HitByWrites is {} maskWrites)hitBy.AddRange(maskWrites);
            if(r.ReactionVisuals is {} visualWrites)visuals.AddRange(visualWrites);
            byPhase[phase]=r.VariableWrites;floatsByPhase[phase]=r.FloatWrites;
            complete.Add(phase);
        }
        return Result(SourceRouteStatus.None);
    }
}
