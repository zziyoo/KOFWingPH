using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Validated, bounded data instructions. This is not a source script interpreter.
/// Geometry and all combat settlement remain native MoveDefinition/AttackDefinition data.</summary>
public sealed class SourceControllerProgram
{
    public sealed record Controller(string Kind, JsonElement Condition, int Persistent,
        bool IgnoreHitPause, IReadOnlyDictionary<string,JsonElement> Values) { internal SourceScreenLeftTop? Screen {get;init;} }
    /// <summary>Motion instruction (source velocity / position) in the same ordered program as other instructions.</summary>
    public sealed record MotionController(string Kind, JsonElement Condition, int Persistent,
        bool IgnoreHitPause, IReadOnlyDictionary<string,JsonElement> Values);
    // Its ordinary controller's last firing already belongs to the actor's
    // checkpoint. No second visual clock is needed in this single-state scope.
    internal readonly record struct OwnOrdinaryAssertion(int Controller,int? LocalTick)
    {
        public int ExpectedFiring(int completed) =>
            LocalTick is {} at ? (completed>at?at:-1) : completed-1;
    }
    internal OwnOrdinaryAssertion? OwnProjection {get;private set;}
    // An exact Invisible-only assertion belongs to the already nonpresentation
    // native input actor. Do not synthesize NoShadow or an ordinary visible body.
    internal int? NativeInvisibleController {get;private set;}
    internal bool HidesOwnBody(SourceObjectInstance item) => item.StateTicks>0 && OwnProjection is {} proof &&
        item.Execution.FiredTicks[proof.Controller]==item.StateTicks-1;
    internal readonly record struct OwnHitFilterAssertion(OwnOrdinaryAssertion Schedule,SourceOwnHitMask Mask,bool RefreshThrough)
    {
        internal int ExpectedFiring(int completed) => RefreshThrough && Schedule.LocalTick is int until
            ? Math.Min(completed-1,until) : Schedule.ExpectedFiring(completed);
    }
    internal OwnHitFilterAssertion? OwnHitFilter {get;private set;}
    internal SourceOwnHitMask? OwnHitFilterAt(SourceActionState execution,int tick) =>
        tick>=0 && OwnHitFilter is {} own && execution.FiredTicks[own.Schedule.Controller]==tick ? own.Mask : null;
    internal SourceOwnHitMask? ActiveOwnHitFilter(SourceObjectInstance item) => OwnHitFilterAt(item.Execution,item.StateTicks-1);
    // A single zero-front-distance write persists for this root state instance.
    // It uses the ordinary controller's actual firing record, not an inferred animation cutoff.
    internal int? ZeroAttackDistanceController {get;private set;}
    private int? _zeroAttackDistanceTick;
    internal bool SuppressesForwardGuard(FighterState actor)
    {
        if(ZeroAttackDistanceController is not int site || actor.SourceAction is not {} action ||
           action.MoveId!=actor.MoveId || action.StartedFrame!=actor.MoveStartedFrame ||
           action.FiredTicks.Count!=Controllers.Count)return false;
        int fired=action.FiredTicks[site];
        return action.MoveType!="A" || fired>=0 && fired<=actor.MoveElapsedFrames &&
            (!_zeroAttackDistanceTick.HasValue || fired==_zeroAttackDistanceTick.Value);
    }
    private readonly JsonElement _document;
    public int State { get; }
    internal bool UsesTargetConsumers {get;private set;}
    internal bool UsesTargetBindingStatus {get;private set;}
    internal bool HasTargetSelectionId=>Controllers.Any(c=>c.Kind=="hitdef" && c.Values.ContainsKey("id"));
    internal int TargetSelectionId(SourceActionState? action)=>action is {ActiveHitDef:>=0} && action.ActiveHitDef<Controllers.Count &&
        Controllers[action.ActiveHitDef].Values.TryGetValue("id",out var id)?Number(id):0;
    private static bool TryBarGuard(JsonElement condition,out string? slot) {
        slot=null;
        if(SourcePaletteBootstrap.Kind(condition)!="binary" || SourcePaletteBootstrap.Op(condition)!="=" ||
           SourcePaletteBootstrap.Args(condition) is not [var lhs,var rhs] || !SourcePaletteBootstrap.Literal(rhs,1) ||
           SourcePaletteBootstrap.Kind(lhs)!="rootvar" || SourcePaletteBootstrap.Op(lhs)!="var" ||
           SourcePaletteBootstrap.Args(lhs) is not [var n,var lo,var hi] || !Literal(n,out int index) || index is <0 or >=60 ||
           !SourcePaletteBootstrap.Literal(lo,0) || !SourcePaletteBootstrap.Literal(hi,1))return false;
        slot=SourceRootIntegerBank.Key(index);return true;
    }
    internal string? BarRootSlot {get;}
    internal int? BarController {get;}
    public int Animation { get; }
    internal int? RootNeutralReturn {get;}
    internal bool HasUnprovedNeutralReturnVelocity => InitialVelocityX!=FixedPoint.Zero || InitialVelocityY!=FixedPoint.Zero ||
        MotionControllers.Any(c=>c.Kind is "veladd" or "velmul" || c.Kind=="velset" && c.Values.Values.Any(v=>MotionValue(v)!=FixedPoint.Zero));

    public IReadOnlyList<int> FrameStarts { get; }
    public string InitialMoveType { get; }
    public string InitialStateType { get; }
    /// <summary>Source physics of the compiled state: S/C/N or A with a native landing adapter.</summary>
    public string InitialPhysics { get; } = "N";
    public int? LandingState { get; }
    public bool UsesAirPhysics => InitialPhysics == "A";
    public FixedPoint? StandingRetention { get; }
    public FixedPoint StandingStopBelow { get; }
    /// <summary>Header velocity applied when the state is entered; absent means "inherit".</summary>
    public FixedPoint InitialVelocityX { get; }
    public FixedPoint InitialVelocityY { get; }
    public bool InitialVelocitySet { get; }
    internal bool SourceFloatMotion {get;}
    private readonly (uint X,uint Y)? _initialSourceVelocity;
    public IReadOnlyDictionary<string,int> InitialVariables { get; }
    internal bool NeedsTeamRangeAge {get;}
    /// <summary>Format 1 payloads and sound bindings use ordinary-controller slots, not motion slots.</summary>
    public IReadOnlyList<int> AttackOwners { get; }
    public IReadOnlyList<Controller> Controllers { get; }
    /// <summary>Motion slots in the persistence snapshot; their ordering relative to other instructions is kept by the schedule.</summary>
    public IReadOnlyList<MotionController> MotionControllers { get; } = Array.Empty<MotionController>();
    public bool HasMotion => MotionControllers.Count != 0 || InitialVelocitySet || UsesAirPhysics;
    // The two serialized persistence arrays keep their historical indices; this schedule
    // interleaves them in source order (negative entries are complemented motion slots).
    private readonly int[] _schedule;
    internal JsonElement Document=>_document;
    internal bool UsesRandom {get;private set;}
    internal bool UsesObjectWinKO { get; private set; }
    public string ToJson() => _document.GetRawText();
    private static readonly Regex Variable = new(@"^(?:var\((?:[0-5]?\d)\)|fvar\((?:[0-3]?\d)\))$",RegexOptions.CultureInvariant);
    private static readonly Regex ExecutionVariable = new(@"^(?:f?var)\((?:[0-9]|[1-5][0-9])\)$",RegexOptions.CultureInvariant);
    internal static bool IsExecutionVariable(string key) => IsSourceVariable(key) || key is not null && ExecutionVariable.IsMatch(key);
    internal static bool IsSourceVariable(string key) => key is not null && Variable.IsMatch(key);
    private static readonly HashSet<string> Symbols = new(StringComparer.Ordinal) {
        "time","animtime","anim","stateno","ctrl","movetype","statetype","movehit","moveguarded",
        "movecontact","movereversed","p2movetype","hitpausetime","random" };

    internal static readonly HashSet<string> ExplodFields = new(StringComparer.Ordinal) {"id","anim","length","loopstart","x","y","facing","target","bindtime","removetime","pausemovetime","supermovetime","ignorehitpause"};

    private static readonly HashSet<string> MotionKinds = new(StringComparer.Ordinal) {
        "velset","veladd","velmul","posadd","posset" };

    internal const int MaxEvaluatedDamage=100_000;
    private readonly bool[] _activationCapture;
    private static readonly HashSet<string> CaptureFields=new(StringComparer.Ordinal) {
        "damage","guarddamage","hitpauseattacker","hitpausedefender","guardpauseattacker","guardpausedefender" };
    private readonly bool _objectProgram;
    private readonly HashSet<string> _parentReads=new(StringComparer.Ordinal);
    internal IReadOnlyCollection<string> ParentReads=>_parentReads;
    private readonly HashSet<string> _nativePriorityRootReads=new(StringComparer.Ordinal);
    internal IReadOnlyCollection<string> NativePriorityRootReads=>_nativePriorityRootReads;
    internal bool UsesNativePriorityRoundState {get;private set;}
    internal bool UsesNativePriorityHelperIdentity {get;private set;}
    internal bool RequiresObjectSpace {get;private set;}
    internal bool UsesCurrentHelperRead {get;private set;}
    internal bool UsesOpeningStart {get;private set;}
    internal int? ObjectLoopTick {get;}
    private readonly int? _animationLoopStart,_animationLength;
    private static bool SpaceSymbol(string? name)=>name is "p2behind" or "p2behindlegacy" or "facing" or "posy" or "posysign" or "velysign";
    private static bool CopiesRootX(JsonElement value)=>value.ValueKind==JsonValueKind.Object && value.TryGetProperty("kind",out var k) &&
        k.GetString()=="rootpos" && value.GetProperty("value").GetString()=="x" && value.GetProperty("args").GetArrayLength()==0;
    private SourceControllerProgram(JsonElement document, int attackCount, int totalFrames,bool objectProgram=false,bool neutralProgram=false,bool finiteNeutralClock=false,bool linkedObjectMember=false,bool nativeOpeningOwnRandom=false)
    {
        _totalFrames=totalFrames;_objectProgram=objectProgram;
        _document=document.Clone();
        Only(_document,"format","state","animation","frameStarts","initialMoveType","initialStateType","initialVariables","attackOwners","controllers",
            "initialPhysics","initialVelocity","landingState","standingFriction","objectLoopTick","animationLoop","sourceFloatMotion","initialSourceVelocity","rootNeutralReturn");
        if (_document.GetProperty("format").GetInt32()!=1) throw new ArgumentException("Unsupported source program format.");
        State=_document.GetProperty("state").GetInt32();Animation=_document.GetProperty("animation").GetInt32();
        InitialMoveType=_document.GetProperty("initialMoveType").GetString()!;
        InitialStateType=_document.GetProperty("initialStateType").GetString()!;
        if (_document.TryGetProperty("initialPhysics",out var physics))
        {
            InitialPhysics=physics.GetString()!;
            if(InitialPhysics is not ("S" or "C" or "N" or "A")) throw new ArgumentException("Unsupported source physics.");
        }
        if(_document.TryGetProperty("rootNeutralReturn",out var rootReturn)) {
            int n=rootReturn.GetInt32();
            if(_objectProgram || neutralProgram || n is <0 or >9_999_999 || n==State || !(InitialStateType=="S" && InitialPhysics is "S" or "N" || InitialStateType=="C" && InitialPhysics=="N" && n is 0 or 11))
                throw new ArgumentException("Unproved source-neutral return state.");
            RootNeutralReturn=n;
        }
        if (_document.TryGetProperty("landingState",out var landing))
            LandingState=landing.GetInt32();
        if ((!_objectProgram && UsesAirPhysics != (InitialStateType=="A")) || UsesAirPhysics != LandingState.HasValue || LandingState<0)
            throw new ArgumentException("Air source physics requires an explicit native landing adapter.");
        if (_document.TryGetProperty("standingFriction",out var standing))
        {
            Only(standing,"retention","stopBelow");
            StandingRetention=FixedPoint.FromRaw(standing.GetProperty("retention").GetInt64());
            StandingStopBelow=FixedPoint.FromRaw(standing.GetProperty("stopBelow").GetInt64());
            if (InitialPhysics!="S" || StandingRetention<FixedPoint.Zero || StandingRetention>FixedPoint.One ||
                StandingStopBelow<FixedPoint.Zero || StandingStopBelow>FixedPoint.FromInt(32768))
                throw new ArgumentException("Invalid standing source friction.");
        }
        if(_document.TryGetProperty("sourceFloatMotion",out var numeric)) {
            if(!_objectProgram || !numeric.GetBoolean())throw new ArgumentException("Source binary32 is an object-only numeric model.");
            SourceFloatMotion=true;RequiresObjectSpace=true;
        }
        if(_document.TryGetProperty("initialSourceVelocity",out var initialSource)) {
            Only(initialSource,"x","y");
            if(!SourceFloatMotion || _document.TryGetProperty("initialVelocity",out _))throw new ArgumentException("Conflicting source velocity representations.");
            uint x=initialSource.GetProperty("x").GetUInt32(),y=initialSource.GetProperty("y").GetUInt32();
            SourceFloat32.Bound(x,0x43800000);SourceFloat32.Bound(y,0x43800000);
            _initialSourceVelocity=(x,y);InitialVelocitySet=true;
        }
        if (_document.TryGetProperty("initialVelocity",out var velocity))
        {
            Only(velocity,"x","y");
            if(_objectProgram && (!velocity.TryGetProperty("x",out _) || !velocity.TryGetProperty("y",out _)))
                throw new ArgumentException("Incomplete source helper velocity header; do not clear an omitted axis.");
            InitialVelocityX=velocity.TryGetProperty("x",out var vx)?FixedPoint.FromRaw(vx.GetInt64()):FixedPoint.Zero;
            InitialVelocityY=velocity.TryGetProperty("y",out var vy)?FixedPoint.FromRaw(vy.GetInt64()):FixedPoint.Zero;
            InitialVelocitySet=true;
            if(_objectProgram)RequiresObjectSpace=true;
        }
        if (InitialMoveType is not ("A" or "I") && !(_objectProgram && InitialMoveType=="H") || InitialStateType is not ("S" or "C" or "A"))
            throw new ArgumentException("Unsupported source state properties.");
        var starts=_document.GetProperty("frameStarts").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        if (starts.Length is <1 or >512 || starts[0]!=0 || starts[^1]>=totalFrames ||
            starts.Zip(starts.Skip(1)).Any(p=>p.First>=p.Second)) throw new ArgumentException("Invalid source animation clocks.");
        FrameStarts=Array.AsReadOnly(starts);
        if(_document.TryGetProperty("animationLoop",out var animationLoop)) {
            Only(animationLoop,"firstTick","length");
            int first=animationLoop.GetProperty("firstTick").GetInt32(),length=animationLoop.GetProperty("length").GetInt32();
            if(_objectProgram || !starts.Contains(first) || length<=starts[^1] || length>totalFrames)throw new ArgumentException("Invalid source animation loop.");
            _animationLoopStart=first;_animationLength=length;
        }
        if (_document.TryGetProperty("objectLoopTick", out var loop)) {
            if (!_objectProgram || !loop.TryGetInt32(out var tick) || !starts.Contains(tick))
                throw new ArgumentException("Object AIR loop must start on an authored element.");
            ObjectLoopTick=tick;
        }
        if (_objectProgram && InitialVelocitySet && (InitialVelocityX!=FixedPoint.Zero || InitialVelocityY!=FixedPoint.Zero)) {
            if (InitialVelocityX.RawValue is < -16777216 or > 16777216 || InitialVelocityY.RawValue is < -16777216 or > 16777216)
                throw new ArgumentException("Object entry velocity exceeds the motion domain.");
        }
        var variables=new Dictionary<string,int>(StringComparer.Ordinal);
        foreach(var p in _document.GetProperty("initialVariables").EnumerateObject()) {
            if (!IsExecutionVariable(p.Name) || !variables.TryAdd(p.Name,ExactVariable(p.Name,p.Value.GetInt32())))
                throw new ArgumentException("Invalid or duplicate source variable.");
        }
        InitialVariables=new ReadOnlyDictionary<string,int>(variables);
        var controllers=new List<Controller>();
        var motion=new List<MotionController>();
        var schedule=new List<int>();
        foreach(var c in _document.GetProperty("controllers").EnumerateArray()) {
            Only(c,"kind","condition","persistent","ignoreHitPause","values");
            string kind=c.GetProperty("kind").GetString()!;
            if(neutralProgram && kind is not ("changeanim" or "velset" or "null") && !(nativeOpeningOwnRandom&&kind=="varset"))
                throw new ArgumentException("Unsupported root-neutral controller: "+kind);
            if (!neutralProgram && kind is not ("varrangeset" or "varset" or "varadd" or "hitdef" or "statetypeset" or "null" or "playsnd" or "movehitreset" or "velset" or "veladd" or "velmul" or "posadd" or "posset" or "assertspecial" or "terminal" or "helper" or "explod" or "removeexplod" or "targetdrop" or "targetstate" or "targetbind" or "attackdist"))
                if(!(_objectProgram && kind is "parentvarset" or "parentvaradd" or "selfstate" or "changestate" or "turn" or "bindtoroot" or "nothitby" or "hitby"))
                    throw new ArgumentException("Unsupported source controller: "+kind);
            if(kind is "targetdrop" or "targetstate" or "targetbind")UsesTargetConsumers=true;
            bool spatial=_objectProgram && kind is "posset" or "posadd" or "turn" or "velset" or "veladd" or "velmul";
            if(spatial || _objectProgram && kind is "explod" or "bindtoroot")RequiresObjectSpace=true;
            int persistent=c.GetProperty("persistent").GetInt32();
            if (persistent is not (0 or 1) && !(kind=="helper" && persistent is >=2 and <=128)) throw new ArgumentException("Unsupported source persistence.");
            JsonElement condition=c.GetProperty("condition");
            bool ownTeamRange=!_objectProgram && !neutralProgram && kind=="varrangeset" && NeutralComparison(condition,"roundsexisted","=","0");
            if(ownTeamRange)NeedsTeamRangeAge=true;
            if(ValidateExpression(condition,global:ownTeamRange,objectHelperIdentity:_objectProgram && kind is ("selfstate" or "terminal"))!="int")throw new ArgumentException("Source condition must be numeric.");
            var values=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
            if(neutralProgram) {
                foreach(var p in c.GetProperty("values").EnumerateObject()) {
                    bool sourceSelector=kind=="changeanim" && p.Name=="animation" && finiteNeutralClock &&
                        NeutralSelector(p.Value) && ValidateExpression(p.Value)=="int";
                    bool openingRandom=nativeOpeningOwnRandom&&kind=="varset"&&p.Name.StartsWith("var(",StringComparison.Ordinal)&&Variable.IsMatch(p.Name)&&
                        p.Value.GetProperty("kind").GetString()=="randomrange"&&ValidateExpression(p.Value)=="int";
                    if(!sourceSelector && !openingRandom && !Literal(p.Value,out _) || !values.TryAdd(p.Name,p.Value))
                        throw new ArgumentException("Root-neutral operands must be unique proved values.");
                }
                if(persistent!=1 || c.GetProperty("ignoreHitPause").GetBoolean() || !NeutralPredicate(condition,finiteNeutralClock) ||
                    (kind=="changeanim" && (values.Count!=1 || !values.TryGetValue("animation",out var n) ||
                        (Literal(n,out var animation)?animation is <0 or >9_999_999:!finiteNeutralClock || !NeutralSelector(n)))) ||
                    (kind=="null" && values.Count!=0) ||
                    (kind=="varset" && (!nativeOpeningOwnRandom || values.Count!=1 || !NeutralComparison(condition,"time","=","0") ||
                        values.Any(p=>!p.Key.StartsWith("var(",StringComparison.Ordinal)||!Variable.IsMatch(p.Key)||
                            p.Value.GetProperty("kind").GetString()!="randomrange"))) ||
                    (kind=="velset" && (values.Count!=2 || !values.TryGetValue("x",out var x) || Number(x)!=0 ||
                        !values.TryGetValue("y",out var y) || Number(y)!=0 || !NeutralComparison(condition,"time","=","0"))))
                    throw new ArgumentException("Unproved root-neutral motion, pause or animation semantics.");
                if(controllers.Count>=64)throw new ArgumentException("Root-neutral controller budget exceeded.");
                schedule.Add(controllers.Count);
                controllers.Add(new(kind,condition,persistent,false,new ReadOnlyDictionary<string,JsonElement>(values)));
                continue;
            }
            foreach(var p in c.GetProperty("values").EnumerateObject()) {
                if(spatial) {
                    if(p.Name is not ("x" or "y") || kind=="turn")throw new ArgumentException("Unsupported source helper spatial field.");
                    if(kind=="posset" && p.Name=="x"){
                        if(!CopiesRootX(p.Value))throw new ArgumentException("PosSet X requires the exact same-camera root.pos X copy.");
                        Only(p.Value,"kind","value","args");
                    } else if (kind is "velset" or "veladd" or "velmul" && SourceFloatMotion) {
                        Only(p.Value,"kind","value","args");
                        if(p.Value.GetProperty("kind").GetString()!="float32" || p.Value.GetProperty("args").GetArrayLength()!=0 ||
                            !uint.TryParse(p.Value.GetProperty("value").GetString(),out uint bits))throw new ArgumentException("Source velocity requires a binary32 operand.");
                        SourceFloat32.Bound(bits,0x43800000);
                    } else if (kind is "velset" or "veladd" && p.Value.GetProperty("kind").GetString()=="fixed") {
                        Only(p.Value,"kind","value","args");
                        if(p.Value.GetProperty("args").GetArrayLength()!=0 ||
                           !long.TryParse(p.Value.GetProperty("value").GetString(),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out long raw) ||
                           raw is < -16777216 or > 16777216)
                            throw new ArgumentException("Invalid authored helper velocity axis.");
                    } else if(ValidateExpression(p.Value)!="int") throw new ArgumentException("Source helper coordinate must be a proved integer.");
                    if(!values.TryAdd(p.Name,p.Value))throw new ArgumentException("Duplicate source helper axis.");
                    continue;
                }
                if(MotionKinds.Contains(kind)) {
                    // Motion values are exact fixed-point raw numbers (world units per tick).
                    if(p.Name is not ("x" or "y")) throw new ArgumentException("Unmapped source motion property.");
                    if(p.Value.GetProperty("kind").GetString()!="number") throw new ArgumentException("Source motion value must be a constant.");
                    var value=MotionValue(p.Value);
                    if(kind=="posset" && (p.Name!="y" || value>FixedPoint.Zero || (!UsesAirPhysics && value!=FixedPoint.Zero)))
                        throw new ArgumentException("Unsupported source PosSet axis or floor position.");
                    values.Add(p.Name,p.Value);
                    continue;
                }
                bool allowed=kind=="targetbind"? !_objectProgram && p.Name is "id" or "index" or "time" or "x" or "y" : kind=="targetstate"? !_objectProgram && p.Name is "value" or "id" or "index" : kind=="targetdrop" ? p.Name is "excludeid" or "keepone" : _objectProgram && kind=="bindtoroot" ? p.Name is "time" or "x" or "y" or "facing" : _objectProgram && kind=="playsnd" ? p.Name is "group" or "number" or "channel" : kind=="explod" ? ExplodFields.Contains(p.Name) || p.Name=="terminalhold" || SourceScreenLeftTop.Fields.Contains(p.Name) : kind=="removeexplod" ? p.Name=="id" : kind=="helper" ? !_objectProgram && p.Name is "site" or "x" or "y" or "facing"
                    : kind=="varrangeset" ? p.Name is "first" or "last" or "value" or "fvalue"
                    : kind is "varset" or "varadd" ? Variable.IsMatch(p.Name) && variables.ContainsKey(p.Name)
                    : kind is "parentvarset" or "parentvaradd" ? Variable.IsMatch(p.Name)
                    : kind is "selfstate" or "changestate" ? p.Name=="target" && Nonnegative(p.Value)
                    : kind=="attackdist" ? !_objectProgram && p.Name=="value"
                    : kind=="hitdef" ? p.Name is "disable" or "keepstate" or "id" || CaptureFields.Contains(p.Name) : kind=="assertspecial" ? p.Name=="noautoturn" || _objectProgram && p.Name is "roundnotover" or "roundnotskip" or "invisible" or "noshadow" or "nobardisplay"
                    : kind is "nothitby" or "hitby" ? _objectProgram && p.Name is "slot" or "duration" or "stateMask" or "classMask"
                    : kind=="statetypeset" && p.Name is "movetype" or "statetype";
                if (!allowed || !values.TryAdd(p.Name,p.Value)) throw new ArgumentException("Unmapped source controller property.");
                if(kind=="targetbind" && !Literal(p.Value,out _))throw new ArgumentException("TargetBind requires literal fields.");
                if(kind=="targetstate" && (!Literal(p.Value,out int dest) || dest<0))throw new ArgumentException("TargetState requires bounded literal fields.");
                if(kind=="targetdrop" && (!Literal(p.Value,out int parameter) || p.Name=="keepone" && parameter is not (0 or 1)))throw new ArgumentException("TargetDrop requires literal excludeid/keepone.");
                if(kind=="hitdef" && p.Name=="id" && !Nonnegative(p.Value))throw new ArgumentException("HitDef target selection ID requires a nonnegative literal.");
                if(kind=="hitdef" && p.Name=="keepstate" && (!Literal(p.Value,out int keep) || keep is not (0 or 1)))
                    throw new ArgumentException("KeepState requires an explicitly proved literal zero or one.");
                string category=ValidateExpression(p.Value);
                if(kind=="statetypeset") {
                    if(category!="string" || p.Value.GetProperty("kind").GetString()!="string" ||
                        !(p.Name=="movetype" ? new[]{"A","I"} : UsesAirPhysics ? new[]{"A"} : new[]{"S","C"}).Contains(p.Value.GetProperty("value").GetString()))
                        throw new ArgumentException("Unsupported state type value.");
                } else if(category!="int")throw new ArgumentException("Source numeric controller value required.");
            }
            if(kind=="varrangeset") {
                if(values.Count!=3 || !values.TryGetValue("first",out var low) || !values.TryGetValue("last",out var high) ||
                   !Literal(low,out int first) || !Literal(high,out int last) || !values.TryGetValue("value",out var raw) && !values.TryGetValue("fvalue",out raw) ||
                   !Literal(raw,out int scalar) || first>=0 && first<=last && last>=60 ||
                   values.ContainsKey("fvalue") && Math.Abs((long)scalar)>16_777_216)
                    throw new ArgumentException("Unsupported source VarRangeSet operands or range.");
                foreach(var slotName in RangeSlots(values))if(!variables.ContainsKey(slotName))
                    throw new ArgumentException("Missing owned VarRangeSet slot "+slotName);
            }
            if(kind=="targetbind" && (values.Count!=5 || _objectProgram || c.GetProperty("ignoreHitPause").GetBoolean() ||
                Number(values["id"])<0 || Number(values["index"]) is <0 or >127 || Number(values["time"]) is <1 or >60 ||
                Number(values["x"]) is <-256 or >256 || Number(values["y"]) is <-256 or >0 ||
                !GuardedHelperTransfer(condition,Number(values["id"]),Number(values["index"]))))
                throw new ArgumentException("Missing TargetBind literal contract or unproved action phase.");
            if(kind=="targetstate" && (values.Count!=3 || _objectProgram || c.GetProperty("ignoreHitPause").GetBoolean() || !GuardedHelperTransfer(condition,Number(values["id"]),Number(values["index"]))))throw new ArgumentException("Missing TargetState contract or unproven action phase.");
            if(kind=="targetdrop" && (values.TryGetValue("excludeid",out var excluded)?Number(excluded):-1)>=0 &&
                (!values.TryGetValue("keepone",out var keepOne) || Number(keepOne)==1))throw new ArgumentException("TargetDrop random keepone selection is not admitted.");
            if(kind=="explod" && (!ExplodFields.IsSubsetOf(values.Keys) || values.Any(v=>!Literal(v.Value,out _))))
                throw new ArgumentException("Explod requires all compiled literal operands and AIR metadata.");
            if(kind=="bindtoroot" && (values.Count!=4 || values.Values.Any(v=>!Literal(v,out _)) || Number(values["time"]) < -1 ||
                Number(values["facing"]) is < -1 or >1 || Math.Abs((long)Number(values["x"]))>1000000 || Math.Abs((long)Number(values["y"]))>1000000))
                throw new ArgumentException("BindToRoot needs proved time, facing and source offsets.");
            if(_objectProgram && kind=="playsnd" && (values.Count!=3 || values.Values.Any(v=>!Literal(v,out _)) || Number(values["group"])<0 || Number(values["number"])<0 || Number(values["channel"]) is < -1 or >31))
                throw new ArgumentException("Object PlaySnd requires a bounded literal owned sound and channel.");
            SourceScreenLeftTop? screen=null;
            if(kind=="explod"){
                var operands=values.ToDictionary(p=>p.Key,p=>Number(p.Value));SourceExplodFrame.ValidateOperands(operands);
                if(operands["target"]==3){
                    if(c.GetProperty("ignoreHitPause").GetBoolean() && operands["ignorehitpause"]==0)
                        throw new ArgumentException("Screen Explod cannot separate explicit controller and effect ignorehitpause.");
                    screen=SourceScreenLeftTop.From(operands);
                }
            }
            if(kind=="removeexplod" && (!values.TryGetValue("id",out var removeId) || !Literal(removeId,out int rid) || rid < -1))
                throw new ArgumentException("RemoveExplod requires a literal ID or wildcard -1.");
            if(kind=="helper" && (!values.ContainsKey("site") || !values.ContainsKey("x") || !values.ContainsKey("y") || !values.ContainsKey("facing") ||
                !Literal(values["site"],out int site) || site is <0 or >127 || !Literal(values["facing"],out int face) || face is not (-1 or 1)))
                throw new ArgumentException("Action Helper requires a literal creation site, facing and bounded offsets.");
            if(kind is "selfstate" or "changestate" && !values.ContainsKey("target")) throw new ArgumentException("Object state target requires a nonnegative literal.");
            if(kind=="assertspecial" && (values.Count==0 || values.Values.Any(flag=>flag.GetProperty("kind").GetString()!="number" || flag.GetProperty("value").GetString()!="1")))
                throw new ArgumentException("Invalid supported AssertSpecial flag.");
            if(kind=="assertspecial" && values.ContainsKey("nobardisplay")) {
                if(BarController.HasValue || values.Count!=1 || persistent!=1 ||
                   !TryBarGuard(condition,out string? key))
                    throw new ArgumentException("NoBarDisplay requires one positive repeating same-root integer equality controller.");
                BarController=controllers.Count;BarRootSlot=key;
            }
            if(kind=="assertspecial" && (values.ContainsKey("invisible") || values.ContainsKey("noshadow"))) {
                if(OwnProjection is not null || NativeInvisibleController.HasValue || !_objectProgram ||
                   persistent!=1 || c.GetProperty("ignoreHitPause").GetBoolean() || !TryOwnOrdinaryTime(condition,out int? assertionTick))
                    throw new ArgumentException("Own presentation needs one ordinary, eligible invisible/noshadow pair.");
                if(values.Count==1 && values.ContainsKey("invisible") && assertionTick is null)
                    NativeInvisibleController=controllers.Count;
                else if(values.Count==2 && values.ContainsKey("invisible") && values.ContainsKey("noshadow"))
                    OwnProjection=new(controllers.Count,assertionTick);
                else
                    throw new ArgumentException("Own presentation needs one ordinary, eligible invisible/noshadow pair.");
            }
            if(kind=="attackdist"){
                if(_objectProgram || neutralProgram || InitialMoveType!="A" || UsesAirPhysics ||
                   _animationLoopStart.HasValue || ZeroAttackDistanceController.HasValue ||
                   c.GetProperty("ignoreHitPause").GetBoolean() || values.Count!=1 ||
                   !OwnHitOperand(values,"value",out int distance) || distance!=0 ||
                   !TryZeroAttackDistanceTime(condition,out _zeroAttackDistanceTick))
                    throw new ArgumentException("AttackDist requires a single ordinary root zero-front write on a proved finite clock.");
                ZeroAttackDistanceController=controllers.Count;
            }
            if(kind is "nothitby" or "hitby") {
                bool emptyPositive=kind=="hitby";
                if(OwnHitFilter is not null || !_objectProgram || values.Count!=4 || persistent!=1 ||
                   c.GetProperty("ignoreHitPause").GetBoolean() ||
                   !TryOwnHitTime(condition,totalFrames,out int? hitTick,out bool refreshThrough) ||
                   !OwnHitOperand(values,"slot",out int slot) || slot!=0 ||
                   !OwnHitOperand(values,"duration",out int duration) || duration!=1 ||
                   !OwnHitOperand(values,"stateMask",out int stateMask) ||
                   !OwnHitOperand(values,"classMask",out int classMask) ||
                   (emptyPositive ? stateMask!=0 || classMask!=0 || hitTick.HasValue&&!refreshThrough
                                  : stateMask is <1 or >7 || classMask is <0 or >511))
                    throw new ArgumentException("Own NotHitBy/empty HitBy needs the ordinary single slot zero, duration one and proved literal masks.");
                OwnHitFilter=new(new(controllers.Count,hitTick),new(stateMask,classMask,emptyPositive),refreshThrough);
            }
            if(UsesAirPhysics && (kind=="terminal" || (MotionKinds.Contains(kind) && c.GetProperty("ignoreHitPause").GetBoolean())))
                throw new ArgumentException("Air source physics exits at native landing and does not move during hitstop.");
            if (kind is "varset" or "varadd" or "parentvarset" or "parentvaradd" && values.Count!=1) throw new ArgumentException("One variable write is required.");
            if(spatial && kind!="turn" && values.Count==0)throw new ArgumentException("Source helper spatial control requires an authored axis.");
            if(!spatial && MotionKinds.Contains(kind)) {
                if(values.Count==0) throw new ArgumentException("A motion instruction needs at least one component.");
                schedule.Add(~motion.Count);
                motion.Add(new(kind,condition,persistent,c.GetProperty("ignoreHitPause").GetBoolean(),new ReadOnlyDictionary<string,JsonElement>(values)));
                if(motion.Count>16) throw new ArgumentException("Source motion budget exceeded.");
                continue;
            }
            schedule.Add(controllers.Count);
            controllers.Add(new(kind,condition,persistent,c.GetProperty("ignoreHitPause").GetBoolean(),new ReadOnlyDictionary<string,JsonElement>(values)){Screen=screen});
            if (controllers.Count>128) throw new ArgumentException("Source controller budget exceeded.");
        }
        _schedule=schedule.ToArray();
        var rangeSlots=controllers.Where(c=>c.Kind=="varrangeset").SelectMany(c=>RangeSlots(c.Values)).ToHashSet(StringComparer.Ordinal);
        if(rangeSlots.Count!=0 && variables.Keys.Any(k=>k!=NormalizedRangeSlot(k) && rangeSlots.Contains(NormalizedRangeSlot(k))))
            throw new ArgumentException("Ambiguous padded source variable alias in a range program.");
        if(!linkedObjectMember && variables.Keys.Any(k=>!IsSourceVariable(k) && !rangeSlots.Contains(k)))
            throw new ArgumentException("Extended own float slots require a proved source range writer.");
        Controllers=controllers.AsReadOnly();
        MotionControllers=motion.AsReadOnly();
        var owners=_document.GetProperty("attackOwners").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        if (owners.Length!=attackCount || owners.Any(i=>i<0 || i>=controllers.Count || controllers[i].Kind!="hitdef"))
            throw new ArgumentException("Source attack/controller association is invalid.");
        AttackOwners=Array.AsReadOnly(owners);
        _activationCapture=Controllers.Select(c=>c.Kind=="hitdef" && c.Values.Keys.Any(CaptureFields.Contains)).ToArray();
    }

    internal bool CapturesHitDef(int controller) => _activationCapture[controller];
    internal bool HitDefKeepsReceiverState(int site)=>site>=0 && site<Controllers.Count &&
        Controllers[site].Values.TryGetValue("keepstate",out var value) && Number(value)==1;
    internal bool KeepsReceiverState(SourceActionState? active)=>active is not null && HitDefKeepsReceiverState(active.ActiveHitDef);
    internal IReadOnlyList<string> ParentVariableSlots => Controllers.Where(c=>c.Kind is "parentvarset" or "parentvaradd")
        .SelectMany(c=>c.Values.Keys).Distinct(StringComparer.Ordinal).ToArray();
    internal bool IsSourceAttackLive(SourceActionState? active,int index)
    {
        int owner=AttackOwners[index];
        return active?.MoveType=="A" && active.ActiveHitDef==owner &&
            active.EvaluatedHitDef is not {Fault:not SourceHitDefFault.None} &&
            (!CapturesHitDef(owner) || active.EvaluatedHitDef is {Fault:SourceHitDefFault.None});
    }

    internal void ValidateCapture(SourceActionState source,int elapsed)
    {
        if(ZeroAttackDistanceController is int guardSite &&
           (source.FiredTicks.Count!=Controllers.Count ||
            source.FiredTicks[guardSite]>elapsed ||
            source.FiredTicks[guardSite]>=0 && _zeroAttackDistanceTick is int tick && source.FiredTicks[guardSite]!=tick))
            throw new ArgumentException("AttackDist checkpoint does not match its ordinary source clock.");
        if(source.ActiveHitDef<0)return;
        if(source.ActiveHitDef>=Controllers.Count)throw new ArgumentException("Unknown source HitDef in checkpoint.");
        var controller=Controllers[source.ActiveHitDef];
        if(source.EvaluatedHitDef is not { } capture) {
            if(CapturesHitDef(source.ActiveHitDef))
                throw new ArgumentException("Source HitDef checkpoint is missing its activation capture.");
            return;
        }
        if(controller.Kind!="hitdef" || capture.Tick>elapsed)
            throw new ArgumentException("Source HitDef capture cannot belong to this state or tick.");
        if(capture.Fault!=SourceHitDefFault.None)return;
        if(controller.Values.ContainsKey("damage")!=capture.Damage.HasValue ||
            controller.Values.ContainsKey("guarddamage")!=capture.GuardDamage.HasValue ||
            controller.Values.ContainsKey("hitpauseattacker")!=capture.HitPauseAttacker.HasValue ||
            controller.Values.ContainsKey("hitpausedefender")!=capture.HitPauseDefender.HasValue ||
            controller.Values.ContainsKey("guardpauseattacker")!=capture.GuardPauseAttacker.HasValue ||
            controller.Values.ContainsKey("guardpausedefender")!=capture.GuardPauseDefender.HasValue)
            throw new ArgumentException("Source HitDef checkpoint does not contain exactly the authored dynamic fields.");
    }

    // Untrusted sidecars must prove the same ordered, bounded selector as the source compiler.
    // A sibling OR or a guard for a different slot cannot make a missing/root receiver a helper.
    private static bool GuardedHelperTransfer(JsonElement condition,int id,int index)
    {
        static IEnumerable<JsonElement> Terms(JsonElement n) {
            if(n.GetProperty("kind").GetString() is "group" or "binary" && n.GetProperty("value").GetString()=="&&"){
                foreach(var a in n.GetProperty("args").EnumerateArray())foreach(var x in Terms(a))yield return x;
            }else yield return n;
        }
        static bool N(JsonElement x,int n)=>Literal(x,out int i)&&i==n;
        bool count=false;
        foreach(var n in Terms(condition)) {
            if(n.GetProperty("kind").GetString()!="binary")continue;
            var a=n.GetProperty("args");var lhs=a[0];var args=lhs.GetProperty("args");
            if(n.GetProperty("value").GetString()==">" && lhs.GetProperty("kind").GetString()=="numtarget" && N(args[0],id) && N(a[1],index))count=true;
            if(count && n.GetProperty("value").GetString()=="=" && lhs.GetProperty("kind").GetString()=="targetread" &&
               lhs.GetProperty("value").GetString()=="ishelper" && N(args[0],id)&&N(args[1],index)&&N(a[1],1))return true;
        }
        return false;
    }

    internal void ValidateBoundTargetStateReads()
    {
        foreach(var c in Controllers) {
            if(StateReads(c.Condition).Any())throw new ArgumentException("TargetBind StateNo in a condition needs a short-circuit proof.");
            foreach(var expr in c.Values.Values)foreach(var n in StateReads(expr)) {
                var args=n.GetProperty("args");
                int id=Number(args[0]), index=Number(args[1]);
                if(id<0 || index is <0 or >127 || !GuardedHelperTransfer(c.Condition,id,index))
                    throw new ArgumentException("TargetBind StateNo requires the live count and exact IsHelper guard before a value read.");
            }
        }
        if(MotionControllers.Any(c=>StateReads(c.Condition).Any()))
            throw new ArgumentException("TargetBind StateNo in a motion condition needs a short-circuit proof.");
        static IEnumerable<JsonElement> StateReads(JsonElement n) {
            if(n.GetProperty("kind").GetString()=="targetread" && n.GetProperty("value").GetString()=="stateno")yield return n;
            foreach(var a in n.GetProperty("args").EnumerateArray())foreach(var x in StateReads(a))yield return x;
        }
    }

    private static bool Literal(JsonElement x,out int value)
    {
        value=0;
        return x.GetProperty("kind").GetString()=="number" &&
            int.TryParse(x.GetProperty("value").GetString(),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value);
    }
    private static int Number(JsonElement x) => int.Parse(x.GetProperty("value").GetString()!,CultureInfo.InvariantCulture);
    private static bool Nonnegative(JsonElement x)=>Literal(x,out int n)&&n>=0;
    private static bool Limits(JsonElement min,JsonElement max)=>Literal(min,out int lo)&&Literal(max,out int hi)&&lo<=hi;


    private static void Only(JsonElement row,params string[] names) {
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var p in row.EnumerateObject()) if (!names.Contains(p.Name) || !seen.Add(p.Name))
            throw new ArgumentException("Unknown or duplicate source program field: "+p.Name);
    }
    private string ValidateExpression(JsonElement root,bool global=false,bool ownedRootRead=false,bool entryIdentity=false,bool nativePalette=false,bool objectHelperIdentity=false) {
        int count=0;
        void Visit(JsonElement n,int depth) {
            if (++count>256 || depth>32) throw new ArgumentException("Source expression budget exceeded.");
            Only(n,"kind","value","args");
            string kind=n.GetProperty("kind").GetString()!,value=n.GetProperty("value").GetString()!;
            var args=n.GetProperty("args").EnumerateArray().ToArray();
            // Identity literals are not general source strings. Validate their
            // exact AST only inside the bounded, root-global predicate.
            if(kind=="identityeq"){
                if(!global || args.Length!=1 || !(SourceRootIdentity.ValidSelector(value) || entryIdentity && value=="p2.name"))
                    throw new ArgumentException("Unsupported source identity selector or context.");
                var literal=args[0];Only(literal,"kind","value","args");
                if(literal.GetProperty("kind").GetString()!="identityliteral" ||
                   literal.GetProperty("args").GetArrayLength()!=0 ||
                   !SourceRootIdentity.ValidText(literal.GetProperty("value").GetString()))
                    throw new ArgumentException("Unproved source identity literal.");
                return;
            }
            if(_objectProgram && !global && kind=="symbol") {
                if(SpaceSymbol(value))RequiresObjectSpace=true;
                if(value=="winko")UsesObjectWinKO=true;
            }
            if(kind is "numtarget" or "targetread")UsesTargetConsumers=true;
            if(kind=="gethitvar" && value=="isbound")UsesTargetBindingStatus=true;
            bool valid=kind switch {
                "numtarget" => !global && args.Length==1 && value=="" && Literal(args[0],out _),
                "targetread" => !global && args.Length==2 && Literal(args[0],out _) && Nonnegative(args[1]) && value is ("stateno" or "movetype" or "statetype" or "life" or "posx" or "posy" or "ishelper"),
                "gethitvar" => _objectProgram && !global && args.Length==0 && value is ("hittime" or "guarded" or "hitshaketime" or "isbound"),
                "rootteammode" => global && nativePalette && args.Length==0 && value is ("single" or "simul" or "turns" or "tag"),
                "number" => args.Length==0 && int.TryParse(value,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out _),
                "string" => args.Length==0 && value is "S" or "C" or "A" or "I" or "H",
                "symbol" => args.Length==0 && (Symbols.Contains(value) || _objectProgram && !global && (SpaceSymbol(value) || value is "winko" or "wintime" or "roundstate" or "matchover" or "alive" or "palno" || objectHelperIdentity && value=="ishelper") || global && (value is ("alive" or "ishelper" or "gametime" or "sourcegametime" or "roundstate" or "roundsexisted") || entryIdentity && value is ("entrytime" or "entrylife") || nativePalette && value=="sourceenemycount") || InitialVariables.ContainsKey(value) ||
                    Regex.IsMatch(value,@"^animelemtime\([1-9]\d*\)$",RegexOptions.CultureInvariant) &&
                    int.TryParse(value[13..^1],out int index) && index<=FrameStarts.Count),
                "unary" => args.Length==1 && value is "!" or "+" or "-" or "~",
                "binary" => args.Length==2 && value is "+" or "-" or "*" or "**" or "/" or "%" or "=" or "!=" or "<" or ">" or "<=" or ">=" or "&&" or "||" or "^^" or "&" or "|" or "^",
                "group" => args.Length==2 && value is "&&" or "||",
                "call" => args.Length==3 && value is "ifelse" or "cond" || args.Length==1 && value=="abs",
                "helpercommand" => _objectProgram && !global && args.Length==0 && SourceObjectDefinition.ValidId(value),
                "command" => args.Length==0 && (value is "holdfwd" or "holdback" or "holdup" or "holddown" || _objectProgram && value is "press" or "pressA" or "pressB" or "pressC" or "pressD" or "pressStart" or "holdA" or "holdB" or "holdC" or "holdD"),
                "rootclockedge" => global && args.Length==3 && Literal(args[0],out int span) && span is >=1 and <=7 &&
                    Literal(args[1],out int flags) && flags is >=1 and <=3 && Literal(args[2],out int gate) && gate is (0 or 1) && value is ("A" or "B" or "C" or "D"),
                "rootedge" => global && args.Length==1 && Literal(args[0],out int window) && window is >=1 and <=7 && value is ("A" or "B" or "C" or "D"),
                "rootheld" => global && args.Length==0 && value is ("A" or "B" or "C" or "D"),
                "rootvar" or "parentvar" => (kind!="parentvar" || _objectProgram && !global) && args.Length==3 && (value is "var" or "fvar") && Literal(args[0],out int rootSlot) && rootSlot>=0 && rootSlot<(value=="var" || kind=="rootvar" && global && ownedRootRead?60:40) && Limits(args[1],args[2]),
                "objectvar" => args.Length==4 && (value is "var" or "fvar") && Nonnegative(args[0]) &&
                    Literal(args[1],out int slot) && slot>=0 && slot<(value=="var"?60:40) && Limits(args[2],args[3]),
                "currenthelpervar" => _objectProgram && !global && args.Length==4 && value=="var" &&
                    Literal(args[0],out int configId) && configId>0 && Literal(args[1],out int configSlot) &&
                    configSlot is >=0 and <60 && Limits(args[2],args[3]),
                "objectstate" => args.Length==3 && value=="" && Nonnegative(args[0]) && Limits(args[1],args[2]),
                "numexplod" => args.Length==1 && value=="" && Literal(args[0],out int eid) && eid>=-1,
                "numhelper" => args.Length==1 && value=="" && Nonnegative(args[0]),
                "bounded" => args.Length==3 && value=="" && Limits(args[1],args[2]),
                "randomrange" => args.Length==2 && value=="" && Literal(args[0],out _) && Literal(args[1],out _),
                "assign" => args.Length==2 && args[0].GetProperty("kind").GetString()=="symbol" && InitialVariables.ContainsKey(args[0].GetProperty("value").GetString()!),
                _ => false };
            if (!valid) throw new ArgumentException("Unsupported lowered source expression: "+kind+"/"+value);
            if(kind=="randomrange" || kind=="symbol" && value=="random")UsesRandom=true;
            if(kind=="currenthelpervar")UsesCurrentHelperRead=true;
            if(kind=="command" && value=="pressStart")UsesOpeningStart=true;
            if(kind=="parentvar")_parentReads.Add(value+"("+Number(args[0]).ToString(CultureInfo.InvariantCulture)+")");
            foreach(var a in args)Visit(a,depth+1);
        }
        Visit(root,0);
        string Category(JsonElement n) {
            string kind=n.GetProperty("kind").GetString()!,op=n.GetProperty("value").GetString()!;
            if(kind=="targetread")return op is "movetype" or "statetype"?"string":"int";
            if(kind is "identityeq" or "rootteammode")return "int";
            if(kind=="string")return "string";
            if(kind is "number" or "gethitvar")return "int";
            if(kind is "rootvar" or "objectvar" or "currenthelpervar" or "objectstate" or "numhelper" or "numexplod")return "int";
            if(kind=="symbol")return op is "movetype" or "statetype" or "p2movetype"?"string":"int";
            var args=n.GetProperty("args").EnumerateArray().ToArray();var types=args.Select(Category).ToArray();
            if(kind=="call" && op is "ifelse" or "cond") {
                if(types[0]!="int" || types[1]!=types[2])throw new ArgumentException("Invalid conditional operand types.");
                return types[1];
            }
            if(kind=="binary" && op is "=" or "!=") {
                if(types[0]!=types[1])throw new ArgumentException("Invalid source comparison types.");
                return "int";
            }
            if(kind is "command" or "helpercommand")return "int";
            if(types.Any(t=>t!="int"))throw new ArgumentException("Numeric source operands required.");
            if((!_objectProgram || global) && kind=="binary" && op is "/" or "%" &&
                (!Literal(args[1],out int divisor) || divisor is 0 or -1))
                throw new ArgumentException("Dynamic or unsafe divisor requires a proved domain.");
            return "int";
        }
        var category=Category(root);
        (long Min,long Max) Range(JsonElement n) {
            string kind=n.GetProperty("kind").GetString()!,op=n.GetProperty("value").GetString()!;
            if(kind=="number"){long value=int.Parse(op,CultureInfo.InvariantCulture);return(value,value);}
            if(kind=="targetread")return op is "movetype" or "statetype"?(0,0):op=="life"?(0,int.MaxValue):(int.MinValue,int.MaxValue);
            if(kind=="numtarget")return(0,SourceObjectsState.MaxSupportedInstances+2);
            if(kind is "identityeq" or "rootteammode")return(0,1);
            if(kind=="string")return(0,0);
            if(kind=="gethitvar")return(op=="hittime"?-1:0,op=="hittime"?3600:op=="hitshaketime"?60:1);
            var operands=n.GetProperty("args");
            if(kind=="randomrange")return(Math.Min(Number(operands[0]),Number(operands[1])),Math.Max(Number(operands[0]),Number(operands[1])));
            if(kind is "objectvar" or "currenthelpervar")return(Number(operands[2]),Number(operands[3]));
            if(kind is "rootvar" or "parentvar" or "objectstate" or "bounded")return(Number(operands[1]),Number(operands[2]));
            if(kind is "numhelper" or "numexplod")return(0,SourceObjectsState.MaxSupportedInstances);
            if(kind=="symbol")return op switch {
                "time"=>(0,_totalFrames),"animtime"=>(-_totalFrames,0),"anim"=>(Animation,Animation),"stateno"=>(State,State),
                "sourceenemycount"=>(0,1),"roundstate"=>(0,4),"p2behind" or "p2behindlegacy" or "winko" or "wintime" or "matchover"=>(0,1),"facing"=>(-1,1),"ctrl"=>(0,0),"random"=>(0,999),"movehit" or "moveguarded" or "movecontact" or "movereversed"=>(0,_totalFrames+1),
                "hitpausetime"=>(0,AttackDefinition.MaxHitstopFrames),
                _ when op.StartsWith("animelemtime(",StringComparison.Ordinal)=>(-_totalFrames,_totalFrames),
                _=>(int.MinValue,int.MaxValue) };
            var a=n.GetProperty("args").EnumerateArray().Select(Range).ToArray();
            (long Min,long Max) valueRange;
            if(kind=="assign")valueRange=a[1];
            else if(kind=="group" || kind=="binary" && op is "=" or "!=" or "<" or ">" or "<=" or ">=" or "&&" or "||" or "^^")valueRange=(0,1);
            else if(kind=="unary")valueRange=op switch {"!"=>(0,1),"-"=>(-a[0].Max,-a[0].Min),"~"=>(~a[0].Max,~a[0].Min),_=>(a[0].Min,a[0].Max)};
            else if(kind=="call")valueRange=op=="abs"?(0,Math.Max(Math.Abs(a[0].Min),Math.Abs(a[0].Max))):(Math.Min(a[1].Min,a[2].Min),Math.Max(a[1].Max,a[2].Max));
            else if(kind is "command" or "helpercommand" or "rootheld" or "rootedge" or "rootclockedge")valueRange=(0,1);
            else {
                long lo=a[0].Min,hi=a[0].Max,right=a[1].Min,end=a[1].Max;
                if(op=="+")valueRange=(lo+right,hi+end);
                else if(op=="-")valueRange=(lo-end,hi-right);
                else if(op=="*"){long[] products=[lo*right,lo*end,hi*right,hi*end];valueRange=(products.Min(),products.Max());}
                else if(op=="**"){
                    if(!Literal(operands[1],out int e) || e is <0 or >30)throw new ArgumentException("Unproved integer exponent.");
                    var x=System.Numerics.BigInteger.Pow(lo,e);var y=System.Numerics.BigInteger.Pow(hi,e);
                    var min=System.Numerics.BigInteger.Min(x,y);var max=System.Numerics.BigInteger.Max(x,y);
                    if(e!=0 && e%2==0 && lo<=0 && hi>=0)min=0;
                    if(min<int.MinValue || max>int.MaxValue)throw new ArgumentException("Power outside int32.");
                    valueRange=((long)min,(long)max);
                }
                else if(op is "/" or "%") {
                    if(right<=0 && end>=0 || lo==int.MinValue && right<=-1 && end>=-1)
                        throw new ArgumentException("Divisor may be zero or overflow int32.");
                    if(op=="/") {
                        long[] quotients=[lo/right,lo/end,hi/right,hi/end];
                        valueRange=(quotients.Min(),quotients.Max());
                    } else {
                        long limit=Math.Max(Math.Abs(right),Math.Abs(end))-1;
                        valueRange=(Math.Max(-limit,Math.Min(lo,0)),Math.Min(limit,Math.Max(hi,0)));
                    }
                }
                else valueRange=(int.MinValue,int.MaxValue);
            }
            if(valueRange.Min<int.MinValue || valueRange.Max>int.MaxValue)throw new ArgumentException("Source arithmetic range cannot be proved safe in int32.");
            return valueRange;
        }
        Range(root);return category;
    }
    private static int Pow(int n,int exponent) {
        if(exponent is <0 or >30)throw new InvalidOperationException("Unvalidated exponent.");
        int result=1;while(exponent-->0)result=checked(result*n);return result;
    }
    private static bool OwnHitOperand(IReadOnlyDictionary<string,JsonElement> values,string name,out int n)
    {
        n=0;
        return values.TryGetValue(name,out var value) && Literal(value,out n);
    }

    private static bool TryOwnHitTime(JsonElement expression,int total,out int? tick,out bool refreshThrough)
    {
        refreshThrough=false;
        if(TryOwnOrdinaryTime(expression,out tick))return true;
        if(expression.GetProperty("kind").GetString()!="binary" || expression.GetProperty("value").GetString()!="<=" ||
           expression.GetProperty("args").EnumerateArray().ToArray() is not [var subject,var threshold] ||
           subject.GetProperty("kind").GetString()!="symbol" || subject.GetProperty("value").GetString()!="time" ||
           !Literal(threshold,out int bound) || bound<0 || bound>=total)return false;
        tick=bound;refreshThrough=true;return true;
    }

    private static bool TryOwnOrdinaryTime(JsonElement expression,out int? tick)
    {
        tick=null;
        if(Literal(expression,out int always) && always==1)return true;
        var terms=expression.GetProperty("args").EnumerateArray().ToArray();
        if(expression.GetProperty("kind").GetString()!="binary" || expression.GetProperty("value").GetString()!="=" ||
           terms is not [var left,var right] || left.GetProperty("kind").GetString()!="symbol" ||
           left.GetProperty("value").GetString()!="time" || !Literal(right,out int at) || at is <0 or >3600)
            return false;
        tick=at;
        return true;
    }
    private bool TryZeroAttackDistanceTime(JsonElement expression,out int? tick)
    {
        if(TryOwnOrdinaryTime(expression,out tick))
            return !tick.HasValue || tick.Value<_totalFrames;
        var terms=expression.GetProperty("args").EnumerateArray().ToArray();
        if(expression.GetProperty("kind").GetString()!="binary" || expression.GetProperty("value").GetString()!="=" ||
           terms is not [var left,var right] || left.GetProperty("kind").GetString()!="symbol" ||
           !Literal(right,out int at) || at!=0)return false;
        var m=Regex.Match(left.GetProperty("value").GetString()??"",@"^animelemtime\(([1-9]\d*)\)$",RegexOptions.CultureInvariant);
        if(!m.Success || !int.TryParse(m.Groups[1].Value,out int index) || index>FrameStarts.Count)return false;
        tick=FrameStarts[index-1];return true;
    }
    internal static bool TryCheckedSourcePower(int n,int exponent,out int result) {
        result=0;
        if(exponent is <0 or >30)return false;
        try { result=Pow(n,exponent);return true; }
        catch(OverflowException) {return false;}
    }
    private readonly record struct Value(int Number,string? Text=null) {
        public int Integer => Text is null ? Number : throw new InvalidOperationException("Source numeric value required.");
        public bool Truth => Integer!=0;
    }
    internal static int ExactVariable(string key,int value) => key.StartsWith("fvar(",StringComparison.Ordinal) && Math.Abs((long)value)>16_777_216
        ? throw new InvalidOperationException("Dynamic non-exact source float requires another lowering.") : value;

    /// <summary>Runtime evaluation context for one source tick; shared by the motion and combat phases.</summary>
    private sealed class ProgramContext
    {
        private readonly SourceControllerProgram _program;
        private readonly FighterState _fighter;
        private readonly FighterState _target;
        private readonly int _tick;
        private readonly RelativeInput? _objectInput;
        private readonly SourceObjectsState? _objects;
        private readonly int _seat;
        private readonly bool _objectLogic;
        private readonly InputBits _physicalPressed;
        internal SourceRandomFrame? Random {get;init;}
        internal SourceTargetFrame? Targets {get;init;}
        internal SourceTargetIdentity? TargetOwner {get;init;}
        internal ObjectSpaceContext? Space {get;init;}
        internal SourceObjectInstance? HitReceiver {get;init;}
        internal SourceNativeButtonCommands? NativeCommands {get;init;}
        public Func<int,int>? GlobalCount { get; init; }
        internal bool KnockoutWon { get; init; }
        internal bool TimeWon {get;init;}
        internal bool MatchOver {get;init;}
        internal int MatchPhase {get;init;}=2;
        internal int? RoundsExisted {get;init;}
        internal int? SourcePalette {get;init;}
        internal SourceExplodFrame? Effects {get;init;}
        internal SourceExplodOwner EffectOwner {get;init;}
        public IReadOnlyDictionary<string,int>? Bank {get;init;}
        internal Func<string,int>? ReadParent {get;init;}
        internal Func<int,string,int>? ReadCurrentHelper {get;init;}
        internal Func<string,string,bool>? IdentityMatch {get;init;}
        internal int? CurrentEntryLife {get;init;}
        internal int? ExactGameTime {get;init;}
        internal (string Mode,int EnemyCount)? RootTopology {get;init;}
        public readonly Dictionary<string,int> Vars;
        public int? CurrentAnimation {get;set;}
        public int? CurrentNeutralAnimTime {get;set;}
        public string MoveType { get; set; }
        public string StateType { get; set; }
        public ProgramContext(SourceControllerProgram program,FighterState fighter,FighterState target,int tick,
            Dictionary<string,int> vars,string moveType,string stateType,SourceObjectsState? objects,int seat)
        {
            _program=program;_fighter=fighter;_target=target;_tick=tick;_objects=objects;_seat=seat;
            Vars=vars;MoveType=moveType;StateType=stateType;
        }
        // Neutral object programs share the exact expression evaluator. Their constructor
        // validates a narrower symbol domain (there is no ambient fighter or inherited input).
        public ProgramContext(SourceControllerProgram program,int tick,Dictionary<string,int> vars,string stateType,RelativeInput? objectInput,InputBits physicalPressed,
            SourceObjectsState? objects,int seat)
        {
            _program=program;_tick=tick;_objects=objects;_seat=seat;Vars=vars;MoveType="I";StateType=stateType;
            _objectLogic=true;_objectInput=objectInput;_physicalPressed=physicalPressed;
        }
        public InputBits? GlobalHeld { get; init; }
        public bool ContactCleared { get; set; }
        private int Contact(bool hit) => !ContactCleared && MoveType=="A" && (hit?_fighter.HitConfirmFrame:_fighter.BlockConfirmFrame)>=_fighter.MoveStartedFrame
            && _fighter.LastContactMoveTick is int at ? Math.Max(1,_tick-at+1) : 0;
        /// <summary>
        /// Held-direction command reference. Only the current relative direction is observed, so
        /// a diagonal satisfies both its horizontal and vertical hold. A side switch is
        /// reflected when the recognizer next samples the same physical direction.
        /// </summary>
        private bool CommandSatisfied(string name) {
            if(_objectLogic)return _objectInput is { } sampled && name switch {
                "press"=>_physicalPressed!=InputBits.None,
                "pressA"=>(_physicalPressed&InputBits.LightPunch)!=0,"pressB"=>(_physicalPressed&InputBits.LightKick)!=0,
                "pressC"=>(_physicalPressed&InputBits.HeavyPunch)!=0,"pressD"=>(_physicalPressed&InputBits.HeavyKick)!=0,
                "pressStart"=>(_physicalPressed&InputBits.Start)!=0,
                "holdA"=>(sampled.Attacks&InputBits.LightPunch)!=0,"holdB"=>(sampled.Attacks&InputBits.LightKick)!=0,
                "holdC"=>(sampled.Attacks&InputBits.HeavyPunch)!=0,"holdD"=>(sampled.Attacks&InputBits.HeavyKick)!=0,
                "holdfwd"=>sampled.Forward,"holdback"=>sampled.Back,
                "holdup"=>sampled.Up,"holddown"=>sampled.Down,
                _=>throw new InvalidOperationException("Unsupported object command reference: "+name) };
            var directions=_fighter.RecognitionState.Directions;
            if(directions.Count==0)return false;
            var d=directions[^1].Direction;
            return name switch {
                "holdfwd"=>d is Commands.CommandDirection.Forward or Commands.CommandDirection.UpForward or Commands.CommandDirection.DownForward,
                "holdback"=>d is Commands.CommandDirection.Back or Commands.CommandDirection.UpBack or Commands.CommandDirection.DownBack,
                "holdup"=>d is Commands.CommandDirection.Up or Commands.CommandDirection.UpForward or Commands.CommandDirection.UpBack,
                "holddown"=>d is Commands.CommandDirection.Down or Commands.CommandDirection.DownForward or Commands.CommandDirection.DownBack,
                _=>throw new InvalidOperationException("Unsupported source command reference: "+name) };
        }
        public Value Symbol(string key) {
            if(Vars.TryGetValue(key,out int v))return new(v);
            if(key.StartsWith("animelemtime(",StringComparison.Ordinal))return new(_program.ElementClock(_tick)-_program.FrameStarts[int.Parse(key[13..^1],CultureInfo.InvariantCulture)-1]);
            return key switch {
                "p2behind" or "p2behindlegacy"=>new(Space!.OpponentBehind(key=="p2behindlegacy")?1:0),"facing"=>new(Space!.Sign),"posy"=>new(Space!.SourceY()),
                "posysign"=>new(Space!.SourceYSign()),"velysign"=>new(Space!.SourceVelocityYSign()),
                "palno"=>new(SourcePalette??throw new InvalidOperationException("The exact opening ACT provider is unavailable.")),
                "matchover"=>new(MatchOver?1:0),"roundstate"=>new(MatchPhase),
                "roundsexisted"=>new(RoundsExisted??throw new InvalidOperationException("Missing authoritative team-side RoundsExisted.")),
                "entrytime"=>new(CurrentEntryLife.HasValue?0:throw new InvalidOperationException("Missing native entry state clock.")),
                "sourceenemycount"=>new((RootTopology??throw new InvalidOperationException("Missing authoritative root topology.")).EnemyCount),
                "entrylife"=>new(CurrentEntryLife??throw new InvalidOperationException("Missing native entry life.")),"wintime"=>new(TimeWon?1:0),"winko"=>new(KnockoutWon?1:0),"alive"=>new((HitReceiver?.Combat?.Health??_fighter.Health)>0?1:0),"ishelper"=>new(_objectLogic?1:0),"gametime"=>new(_tick),"sourcegametime"=>new(ExactGameTime??throw new InvalidOperationException("Missing authoritative source GameTime host.")),
                "time"=>new(_tick),"animtime"=>new(CurrentNeutralAnimTime??_program.AnimationTime(_tick)),"anim"=>new(CurrentAnimation??_program.Animation),"stateno"=>new(_program.State),
                "ctrl"=>new(0),"movetype"=>new(0,MoveType),"statetype"=>new(0,StateType),
                "movehit"=>new(Contact(true)),"moveguarded"=>new(Contact(false)),"movecontact"=>new(Math.Max(Contact(true),Contact(false))),
                "movereversed"=>new(MoveType=="A" && _fighter.ReversedStrike is not null?1:0),
                "p2movetype"=>new(0,_target.LogicState is FighterLogicState.Hitstun or FighterLogicState.Blockstun or FighterLogicState.AirHitstun ? "H" :
                    _target.SourceAction is {} targetSource && targetSource.MoveId==_target.MoveId && targetSource.StartedFrame==_target.MoveStartedFrame
                        ? targetSource.MoveType : (_target.LogicState is FighterLogicState.Startup or FighterLogicState.Active or FighterLogicState.AirAttack?"A":"I")),
                "hitpausetime"=>new(_fighter.HitstopRemainingFrames),
                "random"=>new((Random??throw new InvalidOperationException("Source Random requires the current shared match stream.")).Next()),
                _=>throw new InvalidOperationException("Unresolved lowered source symbol.") };
        }
        public Value Eval(JsonElement n) {
            string k=n.GetProperty("kind").GetString()!,op=n.GetProperty("value").GetString()!;
            var a=n.GetProperty("args");
            if(k=="identityeq")return new((IdentityMatch??throw new InvalidOperationException("Missing bound source identity provider."))
                (op,a[0].GetProperty("value").GetString()!)?1:0);
            if(k=="rootteammode")return new((RootTopology??throw new InvalidOperationException("Missing authoritative root topology.")).Mode==op?1:0);
            if(k=="randomrange")return new((Random??throw new InvalidOperationException("VarRandom requires the current shared match stream.")).NextRange(Number(a[0]),Number(a[1])));
            if(k is "numtarget" or "targetread") {
                var frame=Targets??throw new SourceTargetReadException(SourceTargetFault.DomainUnavailable,"source controller phase has no complete Target domain");
                var owner=TargetOwner??throw new SourceTargetReadException(SourceTargetFault.DomainUnavailable,"source instance owner is not bound");
                if(k=="numtarget")return new(frame.Count(owner,Number(a[0])));
                var result=frame.Read(owner,Number(a[0]),Number(a[1]),op);return new(result.Number,result.Text);
            }
            if(k=="gethitvar") {
                var receiver=HitReceiver??throw new InvalidOperationException("GetHitVar requires an explicitly bound receiver corpus.");
                return new(op switch {"hittime"=>receiver.GetHit?.HitTime??0,"guarded"=>receiver.GetHit?.Guarded==true?1:0,"hitshaketime"=>receiver.GetHit?.ShakeTime??0,"isbound"=>receiver.TargetBinding is not null?1:0,_=>throw new InvalidOperationException("Unsupported GetHitVar.")});
            }
            if(k=="parentvar"){
                var key=op+"("+Number(a[0]).ToString(CultureInfo.InvariantCulture)+")";
                return new(CheckBounds((ReadParent??throw new SourceObjectReadException(SourceHitDefFault.MissingObject))(key),Number(a[1]),Number(a[2])));
            }
            if(k=="rootvar"){
                var slots=Bank??_objects?.RootVariables?[_seat];
                string key=op+"("+Number(a[0]).ToString(CultureInfo.InvariantCulture)+")";
                if(slots is null || !slots.TryGetValue(key,out int v))throw new SourceObjectReadException(SourceHitDefFault.UninitializedSlot);
                return new(CheckBounds(v,Number(a[1]),Number(a[2])));
            }
            if(k=="number")return new(int.Parse(op,CultureInfo.InvariantCulture));
            if(k=="string")return new(0,op);
            if(k=="symbol")return Symbol(op);
            if(k is "rootheld" or "rootedge" or "rootclockedge") {
                var mask=op switch{"A"=>InputBits.LightPunch,"B"=>InputBits.LightKick,"C"=>InputBits.HeavyPunch,"D"=>InputBits.HeavyKick,_=>throw new InvalidOperationException("Unknown root hold.")};
                if(GlobalHeld is not {} held)throw new InvalidOperationException("Missing live global input.");
                if(k=="rootheld")return new((held&mask)!=0?1:0);
                if(k=="rootclockedge")return new((_fighter.SourceCommandClock??throw new InvalidOperationException("Missing source command clock.")).Query(System.Numerics.BitOperations.TrailingZeroCount((uint)mask>>4),Number(a[0]),Number(a[1]),Number(a[2])));
                var samples=_fighter.SourceAttackSamples??throw new InvalidOperationException("Missing source edge clock.");
                uint button=(uint)mask >> 4;
                // Each bit is a press in that sample if the preceding sample lacked it.
                uint edges=samples & ~(samples >> 4);
                for(int i=0,width=Number(a[0]);i<width;i++)
                    if((edges & (button << (4*i)))!=0)return new(1);
                return new(0);
            }
            if(k=="command")return new(CommandSatisfied(op)?1:0);
            if(k=="helpercommand")return new((NativeCommands??throw new InvalidOperationException("Missing helper command profile."))
                .IsActive(HitReceiver?.Input?.NativeClock??throw new InvalidOperationException("Missing helper command clock."),op)?1:0);
            if(k=="numexplod")return new(Effects?.Count(EffectOwner,Number(a[0]))??_objects?.Explods?.Count(EffectOwner,Number(a[0]))??0);
            if(k=="numhelper")return new(GlobalCount?.Invoke(Number(a[0]))??_objects?.CountOwned(_seat,Number(a[0]))??0);
            if(k=="currenthelpervar") {
                string slot="var("+Number(a[1]).ToString(CultureInfo.InvariantCulture)+")";
                var reader=ReadCurrentHelper??throw new SourceObjectReadException(SourceHitDefFault.MissingObject);
                return new(CheckBounds(reader(Number(a[0]),slot),Number(a[2]),Number(a[3])));
            }
            if(k is "objectvar" or "objectstate") {
                SourceObjectInstance? instance=null;
                var lookup=_objects?.FindUnique(_seat,Number(a[0]),out instance)??SourceObjectReadKind.Missing;
                if(instance is null)throw new SourceObjectReadException(lookup switch {
                    SourceObjectReadKind.Foreign=>SourceHitDefFault.ForeignObject,
                    SourceObjectReadKind.Ambiguous=>SourceHitDefFault.AmbiguousObject,
                    _=>SourceHitDefFault.MissingObject });
                if(k=="objectstate")return new(CheckBounds((Targets?.WithRequest(instance)??instance).StateNumberForController(useCombatPhase:true),Number(a[1]),Number(a[2])));
                string variable=$"{op}({Number(a[1]).ToString(CultureInfo.InvariantCulture)})";
                if(!instance.Execution.Variables.TryGetValue(variable,out int v))
                    throw new SourceObjectReadException(SourceHitDefFault.UninitializedSlot);
                return new(CheckBounds(v,Number(a[2]),Number(a[3])));
            }
            if(k=="bounded")return new(CheckBounds(Eval(a[0]).Integer,Number(a[1]),Number(a[2])));
            var x=Eval(a[0]);
            if(k=="assign") {int value=ExactVariable(a[0].GetProperty("value").GetString()!,Eval(a[1]).Integer);Vars[a[0].GetProperty("value").GetString()!]=value;return new(value);}
            if(k=="unary")return new(op switch {"!"=>x.Truth?0:1,"+"=>x.Integer,"-"=>checked(-x.Integer),"~"=>~x.Integer,_=>throw new InvalidOperationException()});
            if(k=="group")return new(op=="&&" ? x.Truth && Eval(a[1]).Truth?1:0 : x.Truth || Eval(a[1]).Truth?1:0);
            if(k=="call") {
                if(op=="abs")return new(Math.Abs(x.Integer));
                if(op=="cond")return Eval(a[x.Truth?1:2]);
                var yes=Eval(a[1]);var no=Eval(a[2]);return x.Truth?yes:no;
            }
            var y=Eval(a[1]);
            if(op is "=" or "!=")return new((x==y)==(op=="=")?1:0);
            return new(IntegerOperation(op,x.Integer,y.Integer));
        }
    }

    internal static int IntegerOperation(string op,int l,int r) => op switch {
        "+"=>checked(l+r),"-"=>checked(l-r),"*"=>checked(l*r),"**"=>Pow(l,r),"/"=>checked(l/r),"%"=>l%r,
        "<"=>l<r?1:0,">"=>l>r?1:0,"<="=>l<=r?1:0,">="=>l>=r?1:0,
        "&&"=>l!=0 && r!=0?1:0,"||"=>l!=0 || r!=0?1:0,"^^"=>(l!=0)!=(r!=0)?1:0,
        "&"=>l&r,"|"=>l|r,"^"=>l^r,_=>throw new InvalidOperationException("Invalid lowered operator.") };

    // Global controller guards reuse the same checked AST; action-local time, variables,
    // random, and side-effecting assignments cannot be smuggled into this context.
    internal void ValidateGlobalGuard(JsonElement e,bool liveRootHold=false,bool teamPreIntro=false,bool ownedRootRead=false,bool entryIdentity=false,bool nativePalette=false)
    {
        if(ValidateExpression(e,global:true,ownedRootRead:ownedRootRead,entryIdentity:entryIdentity,nativePalette:nativePalette)!="int")throw new ArgumentException("Global guard must be numeric.");
        Check(e);
        void Check(JsonElement n) {
            var kind=n.GetProperty("kind").GetString(); var op=n.GetProperty("value").GetString();
            if(kind=="identityeq")return; // validated exact local literal above
            // Native-entry identity is a separate numeric condition domain.
            // No live objects, arithmetic, dynamic commands or peer banks are licensed.
            if(entryIdentity){
                bool admitted=kind switch {
                    "number"=>true,"rootvar"=>op=="var",
                    "symbol"=>op is "entrytime" or "entrylife" or "roundsexisted",
                    "group"=>op is "&&" or "||","unary"=>op=="!",
                    "binary"=>op is "=" or "!=" or "<" or "<=" or ">" or ">=" or "&&" or "||",
                    _=>false};
                if(!admitted)throw new ArgumentException("Unsupported native entry identity condition: "+kind+"/"+op);
                foreach(var a in n.GetProperty("args").EnumerateArray())Check(a);
                return;
            }
            bool ok=kind switch {
                "rootteammode"=>nativePalette,
                "rootheld" or "rootedge" or "rootclockedge"=>liveRootHold,
                "number" or "rootvar" or "objectvar" or "objectstate" or "numhelper" or "numexplod" or "bounded"=>true,
                "symbol"=>op is "alive" or "ishelper" or "gametime" or "sourcegametime" or "roundstate" || teamPreIntro && op=="roundsexisted" || nativePalette && op=="sourceenemycount",
                "group"=>true,"unary"=>op is "!" or "+" or "-",
                "binary"=>op is "=" or "!=" or "<" or "<=" or ">" or ">=" or "&&" or "||" or "+" or "-" or "*" or "**",
                _=>false };
            if(!ok)throw new ArgumentException("Unsupported continuous root guard: "+kind+"/"+op);
            foreach(var a in n.GetProperty("args").EnumerateArray())Check(a);
        }
    }
    internal bool GlobalGuard(JsonElement e,BattleState state,int seat,Func<int,int> count)
    {
        return GlobalValue(e,state,seat,count,null)!=0;
    }
    internal int GlobalValue(JsonElement e,BattleState state,int seat,Func<int,int> count,IReadOnlyDictionary<string,int>? bank,InputBits? held=null,int matchPhase=2,int? roundsExisted=null,
        Func<string,string,bool>? identityMatch=null,int? entryLife=null,bool ordinaryRootTopology=false,SourceObjectsState? objectView=null)
    {
        var ctx=new ProgramContext(this,state.Fighter(seat),state.Fighter(1-seat),state.Frame,
            new(), "I","S",objectView??state.SourceObjects,seat){GlobalCount=count,Bank=bank,GlobalHeld=held,MatchPhase=matchPhase,RoundsExisted=roundsExisted,IdentityMatch=identityMatch,CurrentEntryLife=entryLife,RootTopology=ordinaryRootTopology?("single",state.Fighters.Count-1):null,ExactGameTime=state.SourceGameTimeBase is int origin?checked(origin+state.Frame):null,EffectOwner=new(seat,state.Fighter(seat).Id)};
        return ctx.Eval(e).Integer;
    }
    private int ElementClock(int tick)=>_animationLength is int length && tick>=length
        ? _animationLoopStart!.Value+(tick-length)%(length-_animationLoopStart.Value):tick;
    internal int AnimationTime(int stateTick)
    {
        if(_animationLength is int length)return ElementClock(stateTick)-length;
        if (ObjectLoopTick is not int first || stateTick<=_totalFrames) return stateTick-_totalFrames;
        int span=_totalFrames-first;
        return (stateTick-_totalFrames-1)%span+1-span;
    }

    internal void ValidatePersistentTimeline()
    {
        // A persistent neutral object's animation length is not a proof of an upper
        // bound on its execution clock. Do not admit arithmetic on that basis.
        void Check(JsonElement e,bool compare=false) {
            var kind=e.GetProperty("kind").GetString();var op=e.GetProperty("value").GetString()!;
            if(kind=="symbol" && (op=="animtime" && ObjectLoopTick is null || op.StartsWith("animelemtime(",StringComparison.Ordinal) ||
                op=="time" && !compare))throw new ArgumentException("Persistent object requires a proved clock comparison.");
            bool comparison=kind=="binary" && op is "=" or "!=" or ">" or "<" or ">=" or "<=";
            foreach(var a in e.GetProperty("args").EnumerateArray())Check(a,comparison);
        }
        foreach(var c in Controllers){Check(c.Condition);foreach(var v in c.Values.Values)Check(v);}
    }
    private static int CheckBounds(int value,int min,int max) => value>=min && value<=max
        ? value : throw new SourceObjectReadException(SourceHitDefFault.OutOfBounds);

    private static FixedPoint MotionValue(JsonElement element) =>
        FixedPoint.FromRaw(long.Parse(element.GetProperty("value").GetString()!,CultureInfo.InvariantCulture));

    public FighterState Advance(FighterState fighter,FighterState target,bool frozen) => Advance(fighter,target,frozen,out _,out _);

    /// <summary>Evaluate one committed instance tick in source order. Source axes are forward/down;
    /// wall bounds and pushboxes consume the resulting displacement, before contact settlement.</summary>
    public FighterState Advance(FighterState fighter,FighterState target,bool frozen,out FixedPoint dx,out FixedPoint dy) =>
        Advance(fighter,target,frozen,out dx,out dy,out _);

    public FighterState Advance(FighterState fighter,FighterState target,bool frozen,out FixedPoint dx,out FixedPoint dy,
        out bool noAutoTurn,SourceObjectsState? objects=null,int ownerSeat=0,Action<SourceActionCreation>? create=null,SourceExplodFrame? effects=null,int frame=-1,SourceTargetFrame? targets=null,SourceRandomFrame? random=null,int? sourceTeamAge=null)
    {
        var previous=fighter.SourceAction;
        bool entered=previous is null || previous.MoveId!=fighter.MoveId || previous.StartedFrame!=fighter.MoveStartedFrame;
        previous?.Validate();
        if(NeedsTeamRangeAge && (sourceTeamAge is null or <0 or >=15 || !entered && previous!.RangeTeamAge!=sourceTeamAge))
            throw new ArgumentException("Source VarRangeSet requires its authoritative round/seat context at resume.");
        if(!entered && (previous!.FiredTicks.Count!=Controllers.Count || previous.MotionFiredTicks.Count!=MotionControllers.Count ||
            InitialVariables.Keys.Any(k=>!previous.Variables.ContainsKey(k))))
            throw new ArgumentException("Source snapshot does not match its controller program.");
        var vars=new Dictionary<string,int>(previous?.Variables ?? InitialVariables,StringComparer.Ordinal);
        foreach(var p in InitialVariables)vars.TryAdd(p.Key,p.Value);
        var fired=entered?Enumerable.Repeat(-1,Controllers.Count).ToArray():previous!.FiredTicks.ToArray();
        var repeats=Controllers.Any(c=>c.Persistent>1)?(entered?new int[Controllers.Count]:previous!.RepeatCounters?.ToArray()??throw new ArgumentException("Missing action repeat counters.")):null;
        if(repeats is not null && repeats.Length!=Controllers.Count)throw new ArgumentException("Repeat counter shape mismatch.");
        var motionFired=entered?Enumerable.Repeat(-1,MotionControllers.Count).ToArray():previous!.MotionFiredTicks.ToArray();
        bool setHeader=entered && InitialVelocitySet;
        FixedPoint vx=setHeader?InitialVelocityX:fighter.SourceVelocityX,vy=setHeader?InitialVelocityY:fighter.SourceVelocityY;
        bool vset=setHeader || fighter.SourceVelocitySet;
        if (entered && UsesAirPhysics && !setHeader)
        {
            // Native velocity is world-relative; source X is facing-relative and Y grows down.
            vx=fighter.Facing==Facing.Right ? fighter.VelocityX : -fighter.VelocityX;
            vy=-fighter.VelocityY;
            vset=true;
        }
        dx=dy=FixedPoint.Zero;
        noAutoTurn=false;
        int active=entered?-1:previous!.ActiveHitDef,epoch=entered?0:previous!.ContactEpoch;
        bool terminal=false;
        EvaluatedSourceHitDef? capture=entered?null:previous!.EvaluatedHitDef;
        int tick=fighter.MoveElapsedFrames;
        var ctx=new ProgramContext(this,fighter,target,tick,vars,entered?InitialMoveType:previous!.MoveType,
            entered?InitialStateType:previous!.StateType,objects,ownerSeat) {RoundsExisted=sourceTeamAge,Random=random,Targets=targets,TargetOwner=targets?.Owner(ownerSeat),Effects=effects,EffectOwner=new(ownerSeat,fighter.Id)};
        foreach(int slot in _schedule) {
            if(slot<0) {
                int m=~slot;var instr=MotionControllers[m];
                if(frozen && !instr.IgnoreHitPause || instr.Persistent==0 && motionFired[m]>=0 || !ctx.Eval(instr.Condition).Truth)continue;
                motionFired[m]=tick;
                FixedPoint X()=>instr.Values.TryGetValue("x",out var xv)?MotionValue(xv):FixedPoint.Zero;
                FixedPoint Y()=>instr.Values.TryGetValue("y",out var yv)?MotionValue(yv):FixedPoint.Zero;
                switch(instr.Kind) {
                    case "velset":
                        if(instr.Values.ContainsKey("x"))vx=X();
                        if(instr.Values.ContainsKey("y"))vy=Y();
                        vset=true;
                        break;
                    case "veladd":
                        if(instr.Values.ContainsKey("x"))vx+=X();
                        if(instr.Values.ContainsKey("y"))vy+=Y();
                        vset=true;
                        break;
                    case "velmul":
                        if(instr.Values.ContainsKey("x"))vx*=X();
                        if(instr.Values.ContainsKey("y"))vy*=Y();
                        break;
                    case "posadd":
                        if(instr.Values.ContainsKey("x"))dx+=X();
                        if(instr.Values.ContainsKey("y"))dy+=Y();
                        break;
                    case "posset":
                        // Cancel the prior axis displacement, not the current velocity.
                        dy=fighter.PositionY+Y();
                        break;
                }
                continue;
            }
            int i=slot;var c=Controllers[i];
            if(c.Kind=="hitdef") {
                try {
                    if(!ShouldRun(c,ctx,fired[i],frozen))continue;
                    fired[i]=tick;
                    active=c.Values.TryGetValue("disable",out var off) && ctx.Eval(off).Truth?-1:i;
                    capture=active==i && CapturesHitDef(i)?Capture(c,ctx,i,tick,epoch):null;
                } catch(SourceObjectReadException error) {
                    // An attempted activation with unresolved source operands is not an attack.
                    // Retain the exact diagnostic and never reuse a previously valid payload.
                    fired[i]=tick;active=i;capture=new(i,tick,epoch,error.Fault);
                }
                continue;
            }
            if(repeats is not null && c.Persistent>1) {
                if(frozen && !c.IgnoreHitPause)continue;
                if(repeats[i]>0 && --repeats[i]>0)continue;
                if(!ctx.Eval(c.Condition).Truth)continue;
                repeats[i]=c.Persistent;
            } else if(!ShouldRun(c,ctx,fired[i],frozen))continue;
            fired[i]=tick;
            if(c.Kind is "explod" or "removeexplod") {
                ExecuteEffect(c,ctx,effects,new(ownerSeat,fighter.Id),null,i,frame,new(fighter.PositionX,fighter.PositionY,0,0),fighter.Facing);
            }
            else if(c.Kind=="helper") {
                if(create is null)throw new InvalidOperationException("Action creation requires its linked source object plan.");
                int x=CheckBounds(ctx.Eval(c.Values["x"]).Integer,-1_000_000,1_000_000),y=CheckBounds(ctx.Eval(c.Values["y"]).Integer,-1_000_000,1_000_000);
                create(SourceActionCreation.AtSite(ownerSeat, fighter.MoveId!, Number(c.Values["site"]),
                    fighter, dx, dy, new(State, Animation, tick, x, y, Number(c.Values["facing"]))));
            }
            else if(c.Kind=="targetbind") {
                var targetFrame=ctx.Targets??throw new SourceTargetReadException(SourceTargetFault.DomainUnavailable,"TargetBind phase missing");
                var issuer=ctx.TargetOwner??throw new SourceTargetReadException(SourceTargetFault.DomainUnavailable,"TargetBind issuer missing");
                targetFrame.Bind(issuer,Number(c.Values["id"]),Number(c.Values["index"]),Number(c.Values["time"]),Number(c.Values["x"]),Number(c.Values["y"]));
            }
            else if(c.Kind=="targetstate") {
                var targetFrame=ctx.Targets??throw new SourceTargetReadException(SourceTargetFault.DomainUnavailable,"TargetState phase missing");
                var issuer=ctx.TargetOwner??throw new SourceTargetReadException(SourceTargetFault.DomainUnavailable,"TargetState issuer missing");
                targetFrame.Transfer(issuer,Number(c.Values["id"]),Number(c.Values["index"]),Number(c.Values["value"]));
            }
            else if(c.Kind=="targetdrop")ExecuteTargetDrop(c,ctx);
            else if(c.Kind=="movehitreset") { epoch++;ctx.ContactCleared=true; }
            else if(c.Kind=="assertspecial")noAutoTurn=true;
            else if(c.Kind=="terminal") { terminal=true;break; }
            else if(c.Kind=="varrangeset")WriteRange(c,ctx);
            else if(c.Kind is "varset" or "varadd") {
                WriteVariable(c,ctx);
            } else if(c.Kind=="statetypeset") {
                foreach(var p in c.Values) {
                    string value=ctx.Eval(p.Value).Text ?? throw new InvalidOperationException("State type must be a literal.");
                    if(p.Key=="movetype" && value is "A" or "I")ctx.MoveType=value;
                    else if(p.Key=="statetype" && value is "S" or "C" or "A")ctx.StateType=value;
                    else throw new InvalidOperationException("Unsupported dynamic state property.");
                }
            }
        }
        if(frozen)dx=dy=FixedPoint.Zero;
        else if(InitialPhysics is "S" or "C")
        {
            dx+=vx; // move first, then retain horizontal velocity for next tick
            if(StandingRetention is { } retention)
            {
                vx*=retention;
                if(vx>-StandingStopBelow && vx<StandingStopBelow)vx=FixedPoint.Zero;
            }
        }
        var advanced=fighter with {
            SourceVelocityX=vx,SourceVelocityY=vy,SourceVelocitySet=vset,
            SourceAction=new SourceActionState(fighter.MoveId,fighter.MoveStartedFrame,vars,fired,
                active,ctx.MoveType,ctx.StateType,epoch,motionFired) { TerminalRequested=terminal,EvaluatedHitDef=capture,RangeTeamAge=NeedsTeamRangeAge?sourceTeamAge:null,RepeatCounters=repeats is null?null:Array.AsReadOnly(repeats) } };
        return ctx.ContactCleared
            ? advanced with { HitConfirmFrame=-1, BlockConfirmFrame=-1, LastContactMoveTick=null }
            : advanced;
    }
    private static EvaluatedSourceHitDef Capture(Controller c,ProgramContext ctx,int controller,int tick,int epoch) =>
        Capture(c.Values, value=>ctx.Eval(value).Integer, controller,tick,epoch);

    internal static EvaluatedSourceHitDef Capture<T>(IReadOnlyDictionary<string,T> values,Func<T,int> evaluate,
        int controller,int tick,int epoch)
    {
        int? damage=null, guardDamage=null, attacker=null, defender=null, guardAttacker=null, guardDefender=null;
        // Fields are evaluated in source declaration order, alongside other controllers.
        foreach(var field in values) switch(field.Key) {
            case "damage":damage=CheckBounds(evaluate(field.Value),0,MaxEvaluatedDamage);break;
            case "guarddamage":guardDamage=CheckBounds(evaluate(field.Value),0,MaxEvaluatedDamage);break;
            case "hitpauseattacker":attacker=CheckBounds(evaluate(field.Value),0,AttackDefinition.MaxHitstopFrames);break;
            case "hitpausedefender":defender=CheckBounds(evaluate(field.Value),0,AttackDefinition.MaxHitstopFrames);break;
            case "guardpauseattacker":guardAttacker=CheckBounds(evaluate(field.Value),0,AttackDefinition.MaxHitstopFrames);break;
            case "guardpausedefender":guardDefender=CheckBounds(evaluate(field.Value),0,AttackDefinition.MaxHitstopFrames);break;
        }
        return new(controller,tick,epoch,SourceHitDefFault.None,damage,guardDamage,attacker,defender,guardAttacker,guardDefender);
    }

    private static void ExecuteTargetDrop(Controller c,ProgramContext ctx)
    {
        var frame=ctx.Targets??throw new SourceTargetReadException(SourceTargetFault.DomainUnavailable,"TargetDrop phase is unbound");
        var owner=ctx.TargetOwner??throw new SourceTargetReadException(SourceTargetFault.DomainUnavailable,"TargetDrop owner is unbound");
        frame.Drop(owner,c.Values.TryGetValue("excludeid",out var id)?Number(id):-1,
            !c.Values.TryGetValue("keepone",out var keep) || Number(keep)==1);
    }
    private static bool ShouldRun(Controller c,ProgramContext ctx,int fired,bool frozen) =>
        Eligible(c,fired,frozen) && ctx.Eval(c.Condition).Truth;

    internal static bool Eligible(Controller c,int fired,bool frozen) =>
        (!frozen || c.IgnoreHitPause) && (c.Persistent!=0 || fired<0);

    internal IEnumerable<string> OwnedRangeSlots=>Controllers.Where(c=>c.Kind=="varrangeset").SelectMany(c=>RangeSlots(c.Values));
    internal static string NormalizedRangeSlot(string key)=>Regex.Replace(key,@"\(0([0-9])\)","($1)",RegexOptions.CultureInvariant);
    private static IEnumerable<string> RangeSlots(IReadOnlyDictionary<string,JsonElement> values) {
        int first=Number(values["first"]),last=Number(values["last"]);
        if(first<0 || first>last) yield break;
        string family=values.ContainsKey("value")?"var":"fvar";
        for(int index=first;index<=last;index++)yield return $"{family}({index})";
    }
    private static void WriteRange(Controller c,ProgramContext ctx)
    {
        // Admitted bounds are literals. Evaluate the scalar once even for an empty range.
        int value=ctx.Eval(c.Values.TryGetValue("value",out var v)?v:c.Values["fvalue"]).Integer;
        foreach(var slot in RangeSlots(c.Values))ctx.Vars[slot]=value;
    }
    private static void WriteVariable(Controller c,ProgramContext ctx)
    {
        var p=c.Values.Single();int value=ExactVariable(p.Key,ctx.Eval(p.Value).Integer);
        WriteVariable(ctx.Vars,p.Key,value,c.Kind=="varadd");
    }

    internal static void WriteVariable(Dictionary<string,int> variables,string key,int value,bool add) =>
        variables[key]=ExactVariable(key,add?checked(variables[key]+value):value);

    internal int TotalFrames => _totalFrames;

    internal IEnumerable<int> ObjectTargets()=>Controllers.Where(c=>c.Kind is "selfstate" or "changestate").Select(c=>Number(c.Values["target"]));

    internal void ValidateOwnMeleePass()
    {
        foreach(var c in Controllers) {
            if(c.Kind is not ("null" or "varset" or "varadd" or "hitdef" or "terminal" or "nothitby" or "hitby") || c.IgnoreHitPause)
                throw new ArgumentException("Own pre-contact NotHitBy requires a pure local controller pass.");
            Check(c.Condition,false);
            foreach(var value in c.Values.Values)Check(value,c.Kind=="hitdef");
        }
        void Check(JsonElement e,bool capture) {
            string kind=e.GetProperty("kind").GetString()!,value=e.GetProperty("value").GetString()!;
            if(kind is not ("number" or "symbol" or "bounded" or "binary" or "unary" or "group") &&
               !(capture && kind=="rootvar") || kind=="symbol" && value!="time" && !InitialVariables.ContainsKey(value))
                throw new ArgumentException("Own pre-contact NotHitBy uses unproved nonlocal controller values.");
            foreach(var arg in e.GetProperty("args").EnumerateArray())Check(arg,capture);
        }
    }

    internal void ValidateObjectLogic(SourceObjectInputProfile? input=null,bool machine=false,SourceObjectCombatPhase? actor=null,bool hitCapable=false)
    {
        bool nativePriority=InitialMoveType=="A" && input?.NativeCommands is not null && !machine && actor is null && !hitCapable;
        if(NativeInvisibleController.HasValue && !nativePriority)
            throw new ArgumentException("Invisible-only assertion requires the nonpresentation native A input actor.");
        if(State<0 || InitialMoveType!="I" && !nativePriority && !(hitCapable && InitialMoveType=="H") &&
            !(machine && hitCapable && InitialMoveType=="A" && actor?.SourceHitDefController is not null) || InitialStateType is not ("S" or "C") && !(machine && InitialStateType=="A") ||
            InitialPhysics!="N" || HasMotion && !(_objectProgram && MotionControllers.Count==0 && InitialVelocitySet &&
                (machine || InitialVelocityX==FixedPoint.Zero && InitialVelocityY==FixedPoint.Zero)) || AttackOwners.Count!=0 || _totalFrames is <1 or >3600)
            throw new ArgumentException("Unsupported neutral object header, physics, or lifetime.");
        if(input?.NativeCommands is not null && (machine || actor is not null || hitCapable))
            throw new ArgumentException("Native helper command clock currently requires a noncombat single state.");
        // No-argument IsHelper is the identity of the currently executing actor.
        // The only admitted escape has a false predicate for a direct Helper;
        // a true SelfState is still a closed-corpus transfer, never a no-op.
        static bool HelperIdentity(JsonElement e)=>e.GetProperty("kind").GetString()=="symbol" &&
            e.GetProperty("value").GetString()=="ishelper" && e.GetProperty("args").GetArrayLength()==0;
        bool RootOnlyEscape(Controller c)=>c.Kind=="selfstate" && ReferenceEquals(c,Controllers[0]) &&
            c.Persistent==1 && !c.IgnoreHitPause && c.Values.Count==1 &&
            c.Values.TryGetValue("target",out var target) && Literal(target,out int state) && state==0 &&
            c.Condition.GetProperty("kind").GetString()=="unary" && c.Condition.GetProperty("value").GetString()=="!" &&
            c.Condition.GetProperty("args").EnumerateArray().ToArray() is [var subject] && HelperIdentity(subject);
        static bool HelperExit(Controller c)=>c.Kind=="terminal" && c.Persistent==1 && !c.IgnoreHitPause &&
            c.Condition.GetProperty("kind").GetString()=="group" && c.Condition.GetProperty("value").GetString()=="&&" &&
            c.Condition.GetProperty("args").EnumerateArray().ToArray() is [var owner,var root] && HelperIdentity(owner) &&
            root.GetProperty("kind").GetString()=="rootvar" && root.GetProperty("value").GetString()=="var";
        bool NativeIdentity(Controller c)=>nativePriority && (RootOnlyEscape(c) || HelperExit(c));
        if(nativePriority) {
            if(input!.FaceOpponent || InitialStateType!="S" || InitialPhysics!="N" || HasMotion || RequiresObjectSpace ||
                Controllers.Any(c=>c.Kind is not ("null" or "varset" or "varadd" or "terminal") && !RootOnlyEscape(c) &&
                    !(NativeInvisibleController is int site && ReferenceEquals(c,Controllers[site]))))
                throw new ArgumentException("Early native A helper requires local non-contact logic and stable independent facing.");
            void Local(JsonElement e,bool helperIdentity=false){
                string k=e.GetProperty("kind").GetString()!,v=e.GetProperty("value").GetString()!;
                if(helperIdentity && HelperIdentity(e))return;
                if(k=="binary" && v=="="){
                    var args=e.GetProperty("args");
                    static bool PhaseIs(JsonElement symbol,JsonElement number)=>
                        symbol.GetProperty("kind").GetString()=="symbol" &&
                        symbol.GetProperty("value").GetString()=="roundstate" &&
                        Literal(number,out int phase) && phase is >=0 and <=2;
                    if(PhaseIs(args[0],args[1]) || PhaseIs(args[1],args[0])){
                        // Only exact source 0/1/2 comparisons. The plan binds this
                        // feature to a real live-only host until opening is proved.
                        UsesNativePriorityRoundState=true;
                        return;
                    }
                }
                if(k=="rootvar" && v=="var"){
                    // ValidateExpression already proved a literal integer cell and
                    // bounds. The owning plan must bind every read to its sole
                    // M2c4 root sync bank; syntax alone grants no root access.
                    _nativePriorityRootReads.Add(SourceRootIntegerBank.Key(Number(e.GetProperty("args")[0])));
                    return;
                }
                if(k is not ("number" or "string" or "symbol" or "binary" or "unary" or "group" or "bounded" or "call" or "helpercommand") ||
                    k=="symbol" && v is not ("time" or "movetype" or "statetype" or "ctrl") && !InitialVariables.ContainsKey(v))
                    throw new ArgumentException("Native A helper priority excludes nonlocal and random operands.");
                foreach(var a in e.GetProperty("args").EnumerateArray())Local(a,helperIdentity);
            }
            foreach(var c in Controllers){
                bool helperIdentity=NativeIdentity(c);
                if(helperIdentity)UsesNativePriorityHelperIdentity=true;
                Local(c.Condition,helperIdentity);
                foreach(var v in c.Values.Values)Local(v);
            }
        }
        if(input?.FaceOpponent==true && Controllers.Any(c=>c.Kind=="assertspecial"))
            throw new ArgumentException("An explicit NoAutoTurn requires the object's independent facing model.");
        if(input is not null)foreach(var binding in input.ActiveChannels){
            if(Controllers.Any(c=>c.Kind=="varrangeset" && RangeSlots(c.Values).Contains(binding.Slot)))
                throw new ArgumentException("VarRangeSet must not overwrite a physical input latch.");
            var sets=Controllers.Where(c=>c.Kind=="varset" && c.Values.ContainsKey(binding.Slot)).ToArray();
            var edge=input.Channels is null?"press":binding.Edge;
            if(!_objectProgram || !InitialVariables.TryGetValue(binding.Slot,out int initial) || initial!=0 ||
                (!machine && sets.Length!=1) || sets.Length>1 || sets.Any(c=>!ConjunctiveFreshEdge(c.Condition,edge)))
                throw new ArgumentException("Object latch needs a zero-initialized slot and one matching edge-conditioned setter per state.");
        }
        if(actor?.SourceHitDefController is int site) {
            if(input is not null || site<0 || site>=Controllers.Count || !CapturesHitDef(site) ||
                Controllers.Count(c=>c.Kind=="hitdef")!=1 || actor.Attacks.Count==0 ||
                Controllers.Any(c=>c.Kind is not ("null" or "varset" or "varadd" or "hitdef" or "terminal" or "targetdrop" or "nothitby" or "hitby") &&
                    !(machine && c.Kind is "changestate" or "selfstate") || c.IgnoreHitPause) ||
                Controllers[site].Values.ContainsKey("disable") || !AtTime(Controllers[site].Condition,actor.Attacks.Min(a=>a.FirstActiveFrame)) ||
                machine && (Controllers.Count(c=>c.Kind is "terminal" or "changestate" or "selfstate")!=1 ||
                    Controllers[^1].Kind is not ("terminal" or "changestate" or "selfstate") || !AtTime(Controllers[^1].Condition,_totalFrames-1) ||
                    Controllers.Any(c=>c.Kind=="targetdrop") || Controllers[site].Values.Values.Any(v=>!Literal(v,out _))))
                throw new ArgumentException("Unclosed independent HitDef activation/active shape association.");
            foreach(var c in Controllers) {
                ActorExpr(c.Condition,false);
                foreach(var e in c.Values.Values)ActorExpr(e,c.Kind=="hitdef");
            }
        }
        static bool AtTime(JsonElement e,int tick) {
            var a=e.GetProperty("args");
            return e.GetProperty("kind").GetString()=="binary" && e.GetProperty("value").GetString()=="=" &&
                a[0].GetProperty("kind").GetString()=="symbol" && a[0].GetProperty("value").GetString()=="time" &&
                Literal(a[1],out int n) && n==tick;
        }
        void ActorExpr(JsonElement e,bool capture) {
            string k=e.GetProperty("kind").GetString()!,v=e.GetProperty("value").GetString()!;
            if(k=="symbol" && v is not ("time" or "random") && !InitialVariables.ContainsKey(v) ||
                k is not ("number" or "symbol" or "bounded" or "call" or "binary" or "unary" or "group" or "numtarget" or "targetread" or "randomrange")
                    && !(capture && k=="rootvar"))
                throw new ArgumentException("Unproved independent attack-actor expression: "+k+"/"+v);
            foreach(var a in e.GetProperty("args").EnumerateArray())ActorExpr(a,capture);
        }
        foreach(var c in Controllers) {
            if(c.Kind is not ("null" or "varrangeset" or "varset" or "varadd" or "parentvarset" or "parentvaradd" or "terminal" or "posadd" or "posset" or "turn" or "velset" or "veladd" or "velmul" or "assertspecial" or "nothitby" or "hitby" or "explod" or "removeexplod" or "bindtoroot" or "playsnd" or "targetdrop") && !(actor?.SourceHitDefController is not null && c.Kind=="hitdef") && !(machine && c.Kind is "selfstate" or "changestate") && !(nativePriority && RootOnlyEscape(c)) || c.IgnoreHitPause && c.Kind is not ("posset" or "posadd" or "turn") && !(c.Kind=="assertspecial" && c.Values.ContainsKey("nobardisplay")))
                throw new ArgumentException("Object controller or pause rule is outside F2: "+c.Kind);
            Check(c.Condition,NativeIdentity(c));
            foreach(var e in c.Values.Values)if(!CopiesRootX(e) && e.GetProperty("kind").GetString() is not ("fixed" or "float32"))Check(e);
        }
        void Check(JsonElement e,bool helperIdentity=false)
        {
            string kind=e.GetProperty("kind").GetString()!, value=e.GetProperty("value").GetString()!;
            if(helperIdentity && HelperIdentity(e))return;
            if((kind=="gethitvar" || kind=="symbol" && value=="alive") && !hitCapable || kind=="assign" || kind=="command" && (input is null || input.NativeCommands is not null) ||
                kind=="helpercommand" && input?.NativeCommands?.HasCommand(value)!=true || kind=="symbol" &&
                value is not ("winko" or "wintime" or "roundstate" or "matchover" or "alive" or "time" or "animtime" or "anim" or "palno" or "stateno" or "statetype" or "movetype" or "ctrl" or "random") &&
                !SpaceSymbol(value) && !InitialVariables.ContainsKey(value) && !value.StartsWith("animelemtime(",StringComparison.Ordinal))
                throw new ArgumentException("Unresolved neutral object expression: "+value);
            foreach(var a in e.GetProperty("args").EnumerateArray())Check(a,helperIdentity);
        }
    }

    private static bool ConjunctiveFreshEdge(JsonElement e,string edge)
    {
        var kind=e.GetProperty("kind").GetString();var value=e.GetProperty("value").GetString();
        if(kind=="command")return value==edge;
        if(kind is not ("group" or "binary") || value!="&&")return false;
        var args=e.GetProperty("args");
        return ConjunctiveFreshEdge(args[0],edge)||ConjunctiveFreshEdge(args[1],edge);
    }

    internal SourceActionState AdvanceObjectLogic(SourceObjectInstance instance,RelativeInput? sampled,
        InputBits physicalPressed,SourceObjectInputProfile? input,SourceObjectsState? objects,
        Action<string,int,bool> writeParent,HashSet<string>? latched,Action<bool,int>? transfer=null,ObjectSpaceContext? space=null,IReadOnlyDictionary<string,int>? rootBank=null,Func<string,int>? readParent=null,bool knockoutWon=false,SourceExplodFrame? effects=null,int frame=-1,Func<int,int>? helperCount=null,Action<int,int,int,int,int>? signal=null,int matchPhase=2,bool timeWon=false,Action<string>? assert=null,bool matchOver=false,SourceTargetFrame? targets=null,int? sourcePalette=null,Func<int,string,int>? readCurrentHelper=null,SourceRandomFrame? random=null)
    {
        var previous=instance.Execution;
        if(instance.StateTicks==0 && _initialSourceVelocity is {} sourceVelocity)space!.WriteSourceVelocity(sourceVelocity.X,sourceVelocity.Y,"velset");
        else if(instance.StateTicks==0 && InitialVelocitySet)space?.WriteVelocity(InitialVelocityX,InitialVelocityY,add:false);
        var vars=new Dictionary<string,int>(previous.Variables,StringComparer.Ordinal);
        var fired=previous.FiredTicks.ToArray();
        var ctx=new ProgramContext(this,instance.StateTicks,vars,previous.StateType,sampled,physicalPressed,objects,instance.OwnerSeat){Random=random,Targets=targets,TargetOwner=targets?.Owner(instance),HitReceiver=instance,NativeCommands=input?.NativeCommands,MoveType=previous.MoveType,Space=space,Bank=rootBank,ReadParent=readParent,ReadCurrentHelper=readCurrentHelper,KnockoutWon=knockoutWon,TimeWon=timeWon,MatchOver=matchOver,MatchPhase=matchPhase,SourcePalette=sourcePalette,GlobalCount=helperCount,Effects=effects,EffectOwner=new(instance.OwnerSeat,instance.RootFighterId,instance.InstanceId)};
        int active=previous.ActiveHitDef;
        var capture=previous.EvaluatedHitDef;
        bool terminal=false;
        // Spatial controllers share the ordinary source-order list.
        for(int i=0;i<Controllers.Count;i++) {
            var c=Controllers[i];
            if(c.Kind=="hitdef") {
                if(!ShouldRun(c,ctx,fired[i],false))continue;
                fired[i]=instance.StateTicks;active=i;
                try { capture=Capture(c,ctx,i,instance.StateTicks,0); }
                catch(SourceObjectReadException fault) { capture=new(i,instance.StateTicks,0,fault.Fault); }
                continue;
            }
            if(!ShouldRun(c,ctx,fired[i],false))continue;
            fired[i]=instance.StateTicks;
            // Own visibility and a proved one-tick hit slot read this per-actor firing.
            // They do not send a state or assertion to any other actor.
            if(c.Kind=="assertspecial")foreach(var flag in c.Values.Keys.Where(k=>k is "roundnotover" or "roundnotskip" or "nobardisplay")) {
                if(assert is null)throw new InvalidOperationException("Global assertion needs its per-tick execution sink.");assert(flag);
            }
            if(c.Kind=="bindtoroot") {
                if(space is null)throw new InvalidOperationException("BindToRoot needs independent helper coordinates.");
                space.BindRoot(Number(c.Values["time"]),Number(c.Values["x"]),Number(c.Values["y"]),Number(c.Values["facing"]));
            }
            if(c.Kind=="playsnd") {
                if(signal is null)throw new InvalidOperationException("Object sound requires a committed presentation event sink.");
                signal(State,i,Number(c.Values["group"]),Number(c.Values["number"]),Number(c.Values["channel"]));
            }
            if(c.Kind is "explod" or "removeexplod")
                ExecuteEffect(c,ctx,effects,new(instance.OwnerSeat,instance.RootFighterId,instance.InstanceId),instance.DefinitionId,i,frame,space?.Pose??(c.Kind=="removeexplod"?default:throw new InvalidOperationException("Explod creator needs independent space.")),space?.Facing??instance.Facing);
            if(c.Kind=="targetdrop")ExecuteTargetDrop(c,ctx);
            if(c.Kind=="terminal"){terminal=true;break;}
            if(c.Kind is "selfstate" or "changestate"){
                if(transfer is null)throw new InvalidOperationException("Object state transfer needs a closed state corpus.");
                transfer(c.Kind=="selfstate",Number(c.Values["target"]));break;
            }
            if(c.Kind is "posset" or "posadd" or "turn" or "velset" or "veladd" or "velmul"){
                if(space is null)throw new InvalidOperationException("Source helper requires an independent position.");
                int? Axis(string key)=>c.Values.TryGetValue(key,out var expr)?ctx.Eval(expr).Integer:null;
                if(c.Kind=="turn")space.Turn();else if(c.Kind=="posset")space.Set(c.Values.ContainsKey("x"),Axis("y"));
                else if(c.Kind is "velset" or "veladd" or "velmul" && SourceFloatMotion) {
                    uint? Bits(string key)=>c.Values.TryGetValue(key,out var e)?uint.Parse(e.GetProperty("value").GetString()!,CultureInfo.InvariantCulture):null;
                    space.WriteSourceVelocity(Bits("x"),Bits("y"),c.Kind);
                }
                else if(c.Kind is "velset" or "veladd") {
                    FixedPoint? Velocity(string key) => c.Values.TryGetValue(key,out var expr)
                        ? expr.GetProperty("kind").GetString()=="fixed" ? MotionValue(expr) : FixedPoint.FromInt(ctx.Eval(expr).Integer)
                        : null;
                    space.WriteVelocity(Velocity("x"),Velocity("y"),c.Kind=="veladd");
                }
                else space.Add(Axis("x"),Axis("y"));
            }
            if(c.Kind=="varrangeset")WriteRange(c,ctx);
            if(c.Kind is "parentvarset" or "parentvaradd") {
                var p=c.Values.Single();
                writeParent(p.Key,ctx.Eval(p.Value).Integer,c.Kind=="parentvaradd");
            }
            if(c.Kind is "varset" or "varadd") {
                WriteVariable(c,ctx);
                if(c.Kind=="varset" && input is not null){
                    string slot=c.Values.Keys.Single();
                    if(input.Tracks(slot) && ctx.Vars[slot]>0)latched?.Add(slot);
                }
            }
        }
        return new SourceActionState(active<0?null:instance.DefinitionId,previous.StartedFrame,vars,fired,active,active<0?previous.MoveType:"A",previous.StateType)
            {TerminalRequested=terminal,EvaluatedHitDef=capture};
    }

    private void ExecuteEffect(Controller c,ProgramContext ctx,SourceExplodFrame? effects,SourceExplodOwner owner,
        string? definition,int site,int frame,SourceObjectSpace pose,Facing facing)
    {
        if(effects is null || frame<0)throw new InvalidOperationException("Source effect requires its linked frame transaction.");
        if(c.Kind=="removeexplod")effects.Remove(owner,ctx.Eval(c.Values["id"]).Integer);
        else effects.Create(owner,definition,State,site,frame,c.Values.ToDictionary(p=>p.Key,p=>ctx.Eval(p.Value).Integer),pose,facing,c.Screen);
    }

    private readonly int _totalFrames;
    internal static SourceControllerProgram ParseNeutral(JsonElement document,bool finiteClock,bool nativeOpeningOwnRandom=false) {
        var p=new SourceControllerProgram(document,0,1,neutralProgram:true,finiteNeutralClock:finiteClock,nativeOpeningOwnRandom:nativeOpeningOwnRandom);
        if(p.Controllers.Count>64 || p.Controllers.Count(c=>c.Kind=="velset")!=1)
            throw new ArgumentException("Too many root-neutral controllers.");
        return p;
    }
    private static bool NeutralComparison(JsonElement n,string symbol,string op,string? literal=null) {
        var a=n.GetProperty("args");
        return n.GetProperty("kind").GetString()=="binary" && n.GetProperty("value").GetString()==op &&
            a.GetArrayLength()==2 && a[0].GetProperty("kind").GetString()=="symbol" &&
            a[0].GetProperty("value").GetString()==symbol && Literal(a[1],out int i) && i is >=0 and <=9_999_999 &&
            (literal is null || a[1].GetProperty("value").GetString()==literal);
    }
    private static bool NeutralPredicate(JsonElement n,bool finiteClock) {
        string? k=n.GetProperty("kind").GetString(),v=n.GetProperty("value").GetString();
        var a=n.GetProperty("args");
        if(k=="number")return v is "0" or "1";
        if(k is "group" or "binary" && v is "&&" or "||" || k=="group" && a.GetArrayLength()==1)
            return a.GetArrayLength()>0 && a.EnumerateArray().All(child=>NeutralPredicate(child,finiteClock));
        if(k!="binary" || v is not ("=" or "!=" or "<" or "<=" or ">" or ">="))return false;
        if(NeutralComparison(n,"time",v)||NeutralComparison(n,"anim",v))return true;
        return finiteClock && Literal(a[1],out int b) && b is >=-9_999_999 and <=9_999_999 &&
            (a[0].GetProperty("kind").GetString()=="symbol" && a[0].GetProperty("value").GetString()=="animtime" ||
             a[0].GetProperty("kind").GetString()=="rootvar" && a[0].GetProperty("value").GetString()=="var");
    }
    private static bool NeutralSelector(JsonElement n) {
        Only(n,"kind","value","args");
        var a=n.GetProperty("args");
        return n.GetProperty("kind").GetString()=="call" && n.GetProperty("value").GetString()=="ifelse" &&
            a.ValueKind==JsonValueKind.Array && a.GetArrayLength()==3 && NeutralPredicate(a[0],true) &&
            NeutralNodes(a[0]).Any(NeutralClockOperand) &&
            Literal(a[1],out int yes) && yes is >=0 and <=9_999_999 &&
            Literal(a[2],out int no) && no is >=0 and <=9_999_999;
    }
    private static bool NeutralClockOperand(JsonElement n)=>
        n.GetProperty("kind").GetString()=="rootvar" ||
        n.GetProperty("kind").GetString()=="symbol" && n.GetProperty("value").GetString()=="animtime";
    private static IEnumerable<JsonElement> NeutralNodes(JsonElement expression) {
        yield return expression;
        foreach(var node in expression.GetProperty("args").EnumerateArray())
            foreach(var descendant in NeutralNodes(node))yield return descendant;
    }
    private static bool OpeningBranchPredicate(JsonElement n,bool allowIdentity){
        string? k=n.GetProperty("kind").GetString(),v=n.GetProperty("value").GetString();
        var a=n.GetProperty("args");
        if(k=="identityeq")return allowIdentity;
        if(k=="unary"&&v=="!")return allowIdentity&&a.GetArrayLength()==1&&a[0].GetProperty("kind").GetString()=="identityeq";
        if(k is "group" or "binary"&&v is "&&" or "||")
            return a.GetArrayLength()==2&&a.EnumerateArray().All(child=>OpeningBranchPredicate(child,allowIdentity));
        return NeutralPredicate(n,true);
    }
    internal static bool HasNativeOpeningBranchIdentity(JsonElement condition)=>NeutralNodes(condition)
        .Any(n=>n.GetProperty("kind").GetString()=="identityeq");
    internal IEnumerable<string> ValidateNativeOpeningBranch(JsonElement condition,int tick,bool allowIdentity=false){
        bool MandatoryTime(JsonElement n){
            if(NeutralComparison(n,"time","=",tick.ToString(CultureInfo.InvariantCulture)))return true;
            string? kind=n.GetProperty("kind").GetString(),value=n.GetProperty("value").GetString();
            var a=n.GetProperty("args");
            return (kind is "binary" or "group"&&value=="&&" || kind=="group"&&a.GetArrayLength()==1)&&
                a.EnumerateArray().Any(MandatoryTime);
        }
        if(!OpeningBranchPredicate(condition,allowIdentity)||!MandatoryTime(condition)||
           NeutralNodes(condition).Any(n=>n.GetProperty("kind").GetString()=="symbol"&&n.GetProperty("value").GetString()!="time")||
           ValidateExpression(condition,global:allowIdentity,entryIdentity:allowIdentity)!="int")
            throw new ArgumentException("Unproved same-Time own native opening branch condition.");
        return NeutralNodes(condition).Where(n=>n.GetProperty("kind").GetString()=="rootvar")
            .Select(n=>SourceRootIntegerBank.Key(Number(n.GetProperty("args")[0]))).Distinct(StringComparer.Ordinal);
    }
    internal bool EvaluateNativeOpeningBranch(JsonElement condition,int tick,IReadOnlyDictionary<string,int> bank,Func<string,string,bool>? identityMatch=null){
        // The same typed evaluator without RNG or mutable external actors;
        // optional identities belong to the authoritative paired entry host.
        var ctx=new ProgramContext(this,default,default,tick,new(StringComparer.Ordinal),"I","S",null,0){Bank=bank,IdentityMatch=identityMatch};
        return ctx.Eval(condition).Truth;
    }

    internal bool NeutralReadsAirClock=>NeutralExpressions.SelectMany(NeutralNodes).Any(n=>
        n.GetProperty("kind").GetString()=="symbol" && n.GetProperty("value").GetString()=="animtime");
    internal IEnumerable<string> NeutralModeSlots=>NeutralExpressions.SelectMany(NeutralNodes).
        Where(n=>n.GetProperty("kind").GetString()=="rootvar").
        Select(n=>"var("+Number(n.GetProperty("args")[0]).ToString(CultureInfo.InvariantCulture)+")").
        Distinct(StringComparer.Ordinal);
    internal IEnumerable<string> NeutralRandomSlots=>Controllers.Where(c=>c.Kind=="varset").SelectMany(c=>c.Values.Keys).Distinct(StringComparer.Ordinal);
    internal IEnumerable<JsonElement> NeutralExpressions=>Controllers.Select(c=>c.Condition).Concat(
        Controllers.Where(c=>c.Kind=="changeanim").Select(c=>c.Values["animation"]));
    internal IEnumerable<int> NeutralAnimations => Controllers.Where(c=>c.Kind=="changeanim").SelectMany(c=>{
        var n=c.Values["animation"];
        return Literal(n,out int i)?new[]{i}:new[]{Number(n.GetProperty("args")[1]),Number(n.GetProperty("args")[2])};
    });
    internal (int Animation,bool Changed,bool StopVelocity) AdvanceNeutral(int time,int animation,
        IReadOnlyDictionary<string,int>? bank=null,Func<int,int>? airDuration=null,int currentAirTick=0,
        SourceRandomFrame? random=null,Action<string,int>? writeRoot=null)
    {
        var ctx=new ProgramContext(this,default,default,time,new(StringComparer.Ordinal),"I","S",null,0) {
            CurrentAnimation=animation,Bank=bank,Random=random,CurrentNeutralAnimTime=airDuration is null?null:currentAirTick-airDuration(animation)
        };
        bool changed=false,stop=false;
        foreach(var c in Controllers)if(ctx.Eval(c.Condition).Truth) {
            if(c.Kind=="changeanim") {
                int next=ctx.Eval(c.Values["animation"]).Integer;
                ctx.CurrentAnimation=next;changed=true;
                if(airDuration is not null)ctx.CurrentNeutralAnimTime=-airDuration(next);
            }
            else if(c.Kind=="velset")stop=true;
            else if(c.Kind=="varset"){
                if(writeRoot is null || random is null)throw new ArgumentException("Native opening VarRandom needs its actual shared stream and own bank write transaction.");
                var operand=c.Values.Single();writeRoot(operand.Key,ctx.Eval(operand.Value).Integer);
            }
        }
        return (ctx.CurrentAnimation!.Value,changed,stop);
    }

    // This temporary member must be checked at the same owner machine's construction boundary.
    internal static SourceControllerProgram ParseLinkedObjectMember(JsonElement document,int total) =>
        new(document,0,total,objectProgram:true,linkedObjectMember:true);
    public static SourceControllerProgram ParseObject(JsonElement document,int total) =>
        new(document,0,total,objectProgram:true);
    internal bool IsObjectProgram => _objectProgram;
    public static SourceControllerProgram Parse(JsonElement document,int attacks,int total) {
        return new SourceControllerProgram(document,attacks,total);
    }
}

public sealed record SourceActionState
{
    public string? MoveId { get; init; }
    public int StartedFrame { get; }
    public IReadOnlyDictionary<string,int> Variables { get; }
    public IReadOnlyList<int> FiredTicks { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? RangeTeamAge {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<int>? RepeatCounters {get;init;}
    public int ActiveHitDef { get; init; }
    public string MoveType { get; init; }
    public string StateType { get; }
    /// <summary>
    /// 接触纪元（epoch）：同一攻击实例内，源 <c>MoveHitReset</c> 每生效一次即 +1。
    /// 重置的是当前动作的命中标志，不是已经消耗的接触组；后续新载荷可在新纪元接触。
    /// </summary>
    public int ContactEpoch { get; init; }
    /// <summary>Per-motion-instruction execution ticks (persistence bookkeeping).</summary>
    public IReadOnlyList<int> MotionFiredTicks { get; }
    /// <summary>The source asked to leave the state (terminal transition); the runtime returns control.</summary>
    public bool TerminalRequested { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public EvaluatedSourceHitDef? EvaluatedHitDef { get; init; }
    public SourceActionState(string? moveId,int startedFrame,IReadOnlyDictionary<string,int> variables,
        IReadOnlyList<int> firedTicks,int activeHitDef,string moveType,string stateType,int contactEpoch=0,
        IReadOnlyList<int>? motionFiredTicks=null)
    {
        MoveId=moveId;StartedFrame=startedFrame;ActiveHitDef=activeHitDef;MoveType=moveType;StateType=stateType;
        ContactEpoch=contactEpoch;
        Variables=new ReadOnlyDictionary<string,int>(new Dictionary<string,int>(variables,StringComparer.Ordinal));
        FiredTicks=Array.AsReadOnly(firedTicks.ToArray());
        MotionFiredTicks=Array.AsReadOnly((motionFiredTicks??Array.Empty<int>()).ToArray());
    }
    public bool Equals(SourceActionState? other) => other is not null && MoveId==other.MoveId &&
        RangeTeamAge==other.RangeTeamAge && StartedFrame==other.StartedFrame && ActiveHitDef==other.ActiveHitDef && MoveType==other.MoveType && StateType==other.StateType &&
        (RepeatCounters is null ? other.RepeatCounters is null : other.RepeatCounters is not null && RepeatCounters.SequenceEqual(other.RepeatCounters)) &&
        ContactEpoch==other.ContactEpoch && TerminalRequested==other.TerminalRequested && EvaluatedHitDef==other.EvaluatedHitDef && MotionFiredTicks.SequenceEqual(other.MotionFiredTicks) &&
        Variables.OrderBy(p=>p.Key,StringComparer.Ordinal).SequenceEqual(other.Variables.OrderBy(p=>p.Key,StringComparer.Ordinal)) && FiredTicks.SequenceEqual(other.FiredTicks);
    public override int GetHashCode() {
        var hash=new HashCode();hash.Add(MoveId);hash.Add(StartedFrame);hash.Add(ActiveHitDef);hash.Add(MoveType);hash.Add(StateType);
        hash.Add(RangeTeamAge);hash.Add(ContactEpoch);hash.Add(TerminalRequested);hash.Add(EvaluatedHitDef);
        foreach(var p in Variables.OrderBy(p=>p.Key,StringComparer.Ordinal)){hash.Add(p.Key);hash.Add(p.Value);}
        if(RepeatCounters is not null)foreach(int counter in RepeatCounters)hash.Add(counter);
        foreach(int tick in FiredTicks)hash.Add(tick);
        foreach(int tick in MotionFiredTicks)hash.Add(tick);
        return hash.ToHashCode();
    }
    public void Validate(bool persistentObject=false,bool unarmedActor=false) =>
        ValidateExecution(persistentObject,unarmedActor,3600);

    // A positive root may idle for longer than a bounded move. The bank checks
    // its own elapsed clock and body ownership before calling this path.
    internal void ValidatePositive(int elapsed,bool groundReaction=false) => ValidateExecution(false,false,elapsed,groundReaction,true);

    private void ValidateExecution(bool persistentObject,bool unarmedActor,int tickLimit,bool groundReaction=false,bool positive=false) {
        if(RangeTeamAge is <0 or >=15)throw new ArgumentException("Invalid source range team age.");
        if(RepeatCounters is not null && (RepeatCounters.Count!=FiredTicks.Count || RepeatCounters.Any(c=>c is <0 or >128)))throw new ArgumentException("Invalid source repeat counters.");
        if(StartedFrame<0 || FiredTicks.Count>128 || FiredTicks.Any(t=>t< -1 || !persistentObject && t>tickLimit) ||
            MotionFiredTicks.Count>16 || MotionFiredTicks.Any(t=>t< -1 || t>tickLimit) ||
            ActiveHitDef< -1 || ActiveHitDef>=FiredTicks.Count || MoveType is not ("A" or "I") && !((persistentObject||groundReaction) && MoveType=="H") ||
            StateType is not ("S" or "C" or "A")&&!(groundReaction&&StateType=="L") || MoveId is null && (ActiveHitDef!=-1 || MoveType!="I" && !(persistentObject && MoveType=="H" || unarmedActor && MoveType=="A")) ||
            ContactEpoch<0 || ContactEpoch>3600 ||
            Variables.Count>120 || Variables.Any(p=>!(SourceControllerProgram.IsExecutionVariable(p.Key)||positive&&Regex.IsMatch(p.Key,@"^sysvar\((?:[0-9]|1[0-5])\)$",RegexOptions.CultureInvariant)) ||
                p.Key.StartsWith("fvar(",StringComparison.Ordinal) && Math.Abs((long)p.Value)>16_777_216))
            throw new ArgumentException("Invalid source controller snapshot.");
        EvaluatedHitDef?.Validate(this);
    }
}
