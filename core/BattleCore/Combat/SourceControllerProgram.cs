using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Validated, bounded data instructions. This is not a source script interpreter.
/// Geometry and all combat settlement remain native MoveDefinition/AttackDefinition data.</summary>
public sealed class SourceControllerProgram
{
    public sealed record Controller(string Kind, JsonElement Condition, int Persistent,
        bool IgnoreHitPause, IReadOnlyDictionary<string,JsonElement> Values);
    private readonly JsonElement _document;
    public int State { get; }
    public int Animation { get; }
    public IReadOnlyList<int> FrameStarts { get; }
    public string InitialMoveType { get; }
    public string InitialStateType { get; }
    public IReadOnlyDictionary<string,int> InitialVariables { get; }
    public IReadOnlyList<int> AttackOwners { get; }
    public IReadOnlyList<Controller> Controllers { get; }
    public string ToJson() => _document.GetRawText();
    private static readonly Regex Variable = new(@"^(?:var\((?:[0-5]?\d)\)|fvar\((?:[0-3]?\d)\))$",RegexOptions.CultureInvariant);
    private static readonly HashSet<string> Symbols = new(StringComparer.Ordinal) {
        "time","animtime","anim","stateno","ctrl","movetype","statetype","movehit","moveguarded",
        "movecontact","movereversed","p2movetype","hitpausetime","random" };

    private SourceControllerProgram(JsonElement document, int attackCount, int totalFrames)
    {
        _totalFrames=totalFrames;
        _document=document.Clone();
        Only(_document,"format","state","animation","frameStarts","initialMoveType","initialStateType","initialVariables","attackOwners","controllers");
        if (_document.GetProperty("format").GetInt32()!=1) throw new ArgumentException("Unsupported source program format.");
        State=_document.GetProperty("state").GetInt32();Animation=_document.GetProperty("animation").GetInt32();
        InitialMoveType=_document.GetProperty("initialMoveType").GetString()!;
        InitialStateType=_document.GetProperty("initialStateType").GetString()!;
        if (InitialMoveType is not ("A" or "I") || InitialStateType is not ("S" or "C"))
            throw new ArgumentException("Unsupported source state properties.");
        var starts=_document.GetProperty("frameStarts").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        if (starts.Length is <1 or >512 || starts[0]!=0 || starts[^1]>=totalFrames ||
            starts.Zip(starts.Skip(1)).Any(p=>p.First>=p.Second)) throw new ArgumentException("Invalid source animation clocks.");
        FrameStarts=Array.AsReadOnly(starts);
        var variables=new Dictionary<string,int>(StringComparer.Ordinal);
        foreach(var p in _document.GetProperty("initialVariables").EnumerateObject()) {
            if (!Variable.IsMatch(p.Name) || !variables.TryAdd(p.Name,ExactVariable(p.Name,p.Value.GetInt32())))
                throw new ArgumentException("Invalid or duplicate source variable.");
        }
        InitialVariables=new ReadOnlyDictionary<string,int>(variables);
        var controllers=new List<Controller>();
        foreach(var c in _document.GetProperty("controllers").EnumerateArray()) {
            Only(c,"kind","condition","persistent","ignoreHitPause","values");
            string kind=c.GetProperty("kind").GetString()!;
            if (kind is not ("varset" or "varadd" or "hitdef" or "statetypeset" or "null" or "playsnd" or "movehitreset"))
                throw new ArgumentException("Unsupported source controller: "+kind);
            int persistent=c.GetProperty("persistent").GetInt32();
            if (persistent is not (0 or 1)) throw new ArgumentException("Unsupported source persistence.");
            JsonElement condition=c.GetProperty("condition");
            if(ValidateExpression(condition)!="int")throw new ArgumentException("Source condition must be numeric.");
            var values=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
            foreach(var p in c.GetProperty("values").EnumerateObject()) {
                bool allowed=kind is "varset" or "varadd" ? Variable.IsMatch(p.Name) && variables.ContainsKey(p.Name)
                    : kind=="hitdef" ? p.Name=="disable" : kind=="statetypeset" && p.Name is "movetype" or "statetype";
                if (!allowed || !values.TryAdd(p.Name,p.Value)) throw new ArgumentException("Unmapped source controller property.");
                string category=ValidateExpression(p.Value);
                if(kind=="statetypeset") {
                    if(category!="string" || p.Value.GetProperty("kind").GetString()!="string" ||
                        !(p.Name=="movetype" ? new[]{"A","I"} : new[]{"S","C"}).Contains(p.Value.GetProperty("value").GetString()))
                        throw new ArgumentException("Unsupported state type value.");
                } else if(category!="int")throw new ArgumentException("Source numeric controller value required.");            }
            if (kind is "varset" or "varadd" && values.Count!=1) throw new ArgumentException("One variable write is required.");
            controllers.Add(new(kind,condition,persistent,c.GetProperty("ignoreHitPause").GetBoolean(),new ReadOnlyDictionary<string,JsonElement>(values)));
            if (controllers.Count>128) throw new ArgumentException("Source controller budget exceeded.");
        }
        Controllers=controllers.AsReadOnly();
        var owners=_document.GetProperty("attackOwners").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        if (owners.Length!=attackCount || owners.Any(i=>i<0 || i>=controllers.Count || controllers[i].Kind!="hitdef"))
            throw new ArgumentException("Source attack/controller association is invalid.");
        AttackOwners=Array.AsReadOnly(owners);
    }

    private static void Only(JsonElement row,params string[] names) {
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var p in row.EnumerateObject()) if (!names.Contains(p.Name) || !seen.Add(p.Name))
            throw new ArgumentException("Unknown or duplicate source program field: "+p.Name);
    }
    private string ValidateExpression(JsonElement root) {
        int count=0;
        void Visit(JsonElement n,int depth) {
            if (++count>256 || depth>32) throw new ArgumentException("Source expression budget exceeded.");
            Only(n,"kind","value","args");
            string kind=n.GetProperty("kind").GetString()!,value=n.GetProperty("value").GetString()!;
            var args=n.GetProperty("args").EnumerateArray().ToArray();
            bool valid=kind switch {
                "number" => args.Length==0 && int.TryParse(value,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out _),
                "string" => args.Length==0 && value is "S" or "C" or "A" or "I" or "H",
                "symbol" => args.Length==0 && (Symbols.Contains(value) || InitialVariables.ContainsKey(value) ||
                    Regex.IsMatch(value,@"^animelemtime\([1-9]\d*\)$",RegexOptions.CultureInvariant) &&
                    int.TryParse(value[13..^1],out int index) && index<=FrameStarts.Count),
                "unary" => args.Length==1 && value is "!" or "+" or "-" or "~",
                "binary" => args.Length==2 && value is "+" or "-" or "*" or "/" or "%" or "=" or "!=" or "<" or ">" or "<=" or ">=" or "&&" or "||" or "^^" or "&" or "|" or "^",
                "group" => args.Length==2 && value is "&&" or "||",
                "call" => args.Length==3 && value is "ifelse" or "cond" || args.Length==1 && value=="abs",
                "assign" => args.Length==2 && args[0].GetProperty("kind").GetString()=="symbol" && InitialVariables.ContainsKey(args[0].GetProperty("value").GetString()!),
                _ => false };
            if (!valid) throw new ArgumentException("Unsupported lowered source expression: "+kind+"/"+value);
            foreach(var a in args)Visit(a,depth+1);
        }
        Visit(root,0);
        string Category(JsonElement n) {
            string kind=n.GetProperty("kind").GetString()!,op=n.GetProperty("value").GetString()!;
            if(kind=="string")return "string";
            if(kind=="number")return "int";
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
            if(types.Any(t=>t!="int"))throw new ArgumentException("Numeric source operands required.");
            if(kind=="binary" && op is "/" or "%" && (args[1].GetProperty("kind").GetString()!="number" ||
                int.Parse(args[1].GetProperty("value").GetString()!,CultureInfo.InvariantCulture) is 0 or -1))
                throw new ArgumentException("Dynamic or unsafe divisor requires a proved domain.");
            return "int";
        }
        var category=Category(root);
        (long Min,long Max) Range(JsonElement n) {
            string kind=n.GetProperty("kind").GetString()!,op=n.GetProperty("value").GetString()!;
            if(kind=="number"){long value=int.Parse(op,CultureInfo.InvariantCulture);return(value,value);}
            if(kind=="string")return(0,0);
            if(kind=="symbol")return op switch {
                "time"=>(0,_totalFrames),"animtime"=>(-_totalFrames,0),"anim"=>(Animation,Animation),"stateno"=>(State,State),
                "ctrl"=>(0,0),"random"=>(0,999),"movehit" or "moveguarded" or "movecontact" or "movereversed"=>(0,_totalFrames+1),
                "hitpausetime"=>(0,AttackDefinition.MaxHitstopFrames),
                _ when op.StartsWith("animelemtime(",StringComparison.Ordinal)=>(-_totalFrames,_totalFrames),
                _=>(int.MinValue,int.MaxValue) };
            var a=n.GetProperty("args").EnumerateArray().Select(Range).ToArray();
            (long Min,long Max) valueRange;
            if(kind=="assign")valueRange=a[1];
            else if(kind=="group" || kind=="binary" && op is "=" or "!=" or "<" or ">" or "<=" or ">=" or "&&" or "||" or "^^")valueRange=(0,1);
            else if(kind=="unary")valueRange=op switch {"!"=>(0,1),"-"=>(-a[0].Max,-a[0].Min),"~"=>(~a[0].Max,~a[0].Min),_=>(a[0].Min,a[0].Max)};
            else if(kind=="call")valueRange=op=="abs"?(0,Math.Max(Math.Abs(a[0].Min),Math.Abs(a[0].Max))):(Math.Min(a[1].Min,a[2].Min),Math.Max(a[1].Max,a[2].Max));
            else {
                long lo=a[0].Min,hi=a[0].Max,right=a[1].Min,end=a[1].Max;
                if(op=="+")valueRange=(lo+right,hi+end);
                else if(op=="-")valueRange=(lo-end,hi-right);
                else if(op=="*"){long[] products=[lo*right,lo*end,hi*right,hi*end];valueRange=(products.Min(),products.Max());}
                else if(op=="/")valueRange=(Math.Min(lo/right,hi/right),Math.Max(lo/right,hi/right));
                else if(op=="%")valueRange=(-Math.Abs(right)+1,Math.Abs(right)-1);
                else valueRange=(int.MinValue,int.MaxValue);
            }
            if(valueRange.Min<int.MinValue || valueRange.Max>int.MaxValue)throw new ArgumentException("Source arithmetic range cannot be proved safe in int32.");
            return valueRange;
        }
        Range(root);return category;
    }
    private readonly record struct Value(int Number,string? Text=null) {
        public int Integer => Text is null ? Number : throw new InvalidOperationException("Source numeric value required.");
        public bool Truth => Integer!=0;
    }
    private static int ExactVariable(string key,int value) => key.StartsWith("fvar(",StringComparison.Ordinal) && Math.Abs((long)value)>16_777_216
        ? throw new InvalidOperationException("Dynamic non-exact source float requires another lowering.") : value;

    public FighterState Advance(FighterState fighter,FighterState target,bool frozen)
    {
        var previous=fighter.SourceAction;
        bool entered=previous is null || previous.MoveId!=fighter.MoveId || previous.StartedFrame!=fighter.MoveStartedFrame;
        previous?.Validate();
        if(!entered && (previous!.FiredTicks.Count!=Controllers.Count || InitialVariables.Keys.Any(k=>!previous.Variables.ContainsKey(k))))
            throw new ArgumentException("Source snapshot does not match its controller program.");
        var vars=new Dictionary<string,int>(previous?.Variables ?? InitialVariables,StringComparer.Ordinal);
        foreach(var p in InitialVariables)vars.TryAdd(p.Key,p.Value);
        var fired=entered?Enumerable.Repeat(-1,Controllers.Count).ToArray():previous!.FiredTicks.ToArray();
        int active=entered?-1:previous!.ActiveHitDef;
        int epoch=entered?0:previous!.ContactEpoch;
        string moveType=entered?InitialMoveType:previous!.MoveType,stateType=entered?InitialStateType:previous!.StateType;
        int tick=fighter.MoveElapsedFrames;
        int Contact(bool hit) => moveType=="A" && (hit?fighter.HitConfirmFrame:fighter.BlockConfirmFrame)>=fighter.MoveStartedFrame
            && fighter.LastContactMoveTick is int at ? Math.Max(1,tick-at+1) : 0;
        Value Symbol(string key) {
            if(vars.TryGetValue(key,out int v))return new(v);
            if(key.StartsWith("animelemtime(",StringComparison.Ordinal))return new(tick-FrameStarts[int.Parse(key[13..^1],CultureInfo.InvariantCulture)-1]);
            return key switch {
                "time"=>new(tick),"animtime"=>new(tick-_totalFrames),"anim"=>new(Animation),"stateno"=>new(State),
                "ctrl"=>new(0),"movetype"=>new(0,moveType),"statetype"=>new(0,stateType),
                "movehit"=>new(Contact(true)),"moveguarded"=>new(Contact(false)),"movecontact"=>new(Math.Max(Contact(true),Contact(false))),
                "movereversed"=>new(moveType=="A" && fighter.ReversedStrike is not null?1:0),
                "p2movetype"=>new(0,target.LogicState is FighterLogicState.Hitstun or FighterLogicState.Blockstun or FighterLogicState.AirHitstun ? "H" :
                    target.SourceAction is {} targetSource && targetSource.MoveId==target.MoveId && targetSource.StartedFrame==target.MoveStartedFrame
                        ? targetSource.MoveType : (target.LogicState is FighterLogicState.Startup or FighterLogicState.Active or FighterLogicState.AirAttack?"A":"I")),
                "hitpausetime"=>new(fighter.HitstopRemainingFrames),
                "random"=>new((int)(((uint)fighter.MoveStartedFrame*1664525u+(uint)fighter.Id*1013904223u+(uint)tick*22695477u)%1000)),
                _=>throw new InvalidOperationException("Unresolved lowered source symbol.") };
        }
        Value Eval(JsonElement n) {
            string k=n.GetProperty("kind").GetString()!,op=n.GetProperty("value").GetString()!;
            var a=n.GetProperty("args");
            if(k=="number")return new(int.Parse(op,CultureInfo.InvariantCulture));
            if(k=="string")return new(0,op);
            if(k=="symbol")return Symbol(op);
            var x=Eval(a[0]);
            if(k=="assign") {int value=ExactVariable(a[0].GetProperty("value").GetString()!,Eval(a[1]).Integer);vars[a[0].GetProperty("value").GetString()!]=value;return new(value);}
            if(k=="unary")return new(op switch {"!"=>x.Truth?0:1,"+"=>x.Integer,"-"=>checked(-x.Integer),"~"=>~x.Integer,_=>throw new InvalidOperationException()});
            if(k=="group")return new(op=="&&" ? x.Truth && Eval(a[1]).Truth?1:0 : x.Truth || Eval(a[1]).Truth?1:0);
            if(k=="call") {
                if(op=="abs")return new(Math.Abs(x.Integer));
                if(op=="cond")return Eval(a[x.Truth?1:2]);
                var yes=Eval(a[1]);var no=Eval(a[2]);return x.Truth?yes:no;
            }
            var y=Eval(a[1]);
            if(op is "=" or "!=")return new((x==y)==(op=="=")?1:0);
            int l=x.Integer,r=y.Integer;
            return new(op switch {
                "+"=>checked(l+r),"-"=>checked(l-r),"*"=>checked(l*r),"/"=>checked(l/r),"%"=>l%r,
                "<"=>l<r?1:0,">"=>l>r?1:0,"<="=>l<=r?1:0,">="=>l>=r?1:0,
                "&&"=>l!=0 && r!=0?1:0,"||"=>l!=0 || r!=0?1:0,"^^"=>(l!=0)!=(r!=0)?1:0,
                "&"=>l&r,"|"=>l|r,"^"=>l^r,_=>throw new InvalidOperationException("Invalid lowered operator.") });
        }
        for(int i=0;i<Controllers.Count;i++) {
            var c=Controllers[i];
            if(frozen && !c.IgnoreHitPause || c.Persistent==0 && fired[i]>=0 || !Eval(c.Condition).Truth)continue;
            fired[i]=tick;
            if(c.Kind=="hitdef")active=c.Values.TryGetValue("disable",out var off) && Eval(off).Truth?-1:i;
            else if(c.Kind=="movehitreset")epoch++;
            else if(c.Kind is "varset" or "varadd") {
                var p=c.Values.Single();int value=ExactVariable(p.Key,Eval(p.Value).Integer);
                vars[p.Key]=ExactVariable(p.Key,c.Kind=="varset"?value:checked(vars[p.Key]+value));
            } else if(c.Kind=="statetypeset") {
                foreach(var p in c.Values) {
                    string value=Eval(p.Value).Text ?? throw new InvalidOperationException("State type must be a literal.");
                    if(p.Key=="movetype" && value is "A" or "I")moveType=value;
                    else if(p.Key=="statetype" && value is "S" or "C")stateType=value;
                    else throw new InvalidOperationException("Unsupported dynamic state property.");
                }
            }
        }
        var advanced=fighter with { SourceAction=new SourceActionState(fighter.MoveId,fighter.MoveStartedFrame,
            new ReadOnlyDictionary<string,int>(vars),Array.AsReadOnly(fired),active,moveType,stateType,epoch) };
        // MoveHitReset：源语义同时清空「本实例已命中/已防御」的确认记录，
        // 使 movehit / moveguarded 归零并允许下一次接触重新结算。
        return epoch!=previous?.ContactEpoch
            ? advanced with { HitConfirmFrame=-1, BlockConfirmFrame=-1, LastContactMoveTick=null }
            : advanced;
    }
    private readonly int _totalFrames;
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
    public int ActiveHitDef { get; init; }
    public string MoveType { get; init; }
    public string StateType { get; }
    /// <summary>
    /// 接触纪元（epoch）：同一攻击实例内，源 <c>MoveHitReset</c> 每生效一次即 +1。
    /// 被击者记录的「已结算接触组」只在<b>同一纪元</b>内有效；纪元变化即代表一次
    /// 明确的重新发动，接触记录随之失效（等价于原引擎的「重置命中标志」）。
    /// </summary>
    public int ContactEpoch { get; init; }
    public SourceActionState(string? moveId,int startedFrame,IReadOnlyDictionary<string,int> variables,
        IReadOnlyList<int> firedTicks,int activeHitDef,string moveType,string stateType,int contactEpoch=0)
    {
        MoveId=moveId;StartedFrame=startedFrame;ActiveHitDef=activeHitDef;MoveType=moveType;StateType=stateType;
        ContactEpoch=contactEpoch;
        Variables=new ReadOnlyDictionary<string,int>(new Dictionary<string,int>(variables,StringComparer.Ordinal));
        FiredTicks=Array.AsReadOnly(firedTicks.ToArray());
    }
    public bool Equals(SourceActionState? other) => other is not null && MoveId==other.MoveId &&
        StartedFrame==other.StartedFrame && ActiveHitDef==other.ActiveHitDef && MoveType==other.MoveType && StateType==other.StateType &&
        ContactEpoch==other.ContactEpoch &&
        Variables.OrderBy(p=>p.Key,StringComparer.Ordinal).SequenceEqual(other.Variables.OrderBy(p=>p.Key,StringComparer.Ordinal)) && FiredTicks.SequenceEqual(other.FiredTicks);
    public override int GetHashCode() {
        var hash=new HashCode();hash.Add(MoveId);hash.Add(StartedFrame);hash.Add(ActiveHitDef);hash.Add(MoveType);hash.Add(StateType);
        hash.Add(ContactEpoch);
        foreach(var p in Variables.OrderBy(p=>p.Key,StringComparer.Ordinal)){hash.Add(p.Key);hash.Add(p.Value);}
        foreach(int tick in FiredTicks)hash.Add(tick);return hash.ToHashCode();
    }
    public void Validate() {
        if(StartedFrame<0 || FiredTicks.Count>128 || FiredTicks.Any(t=>t is < -1 or >3600) ||
            ActiveHitDef< -1 || ActiveHitDef>=FiredTicks.Count || MoveType is not ("A" or "I") ||
            StateType is not ("S" or "C") || MoveId is null && (ActiveHitDef!=-1 || MoveType!="I") ||
            ContactEpoch<0 || ContactEpoch>3600 ||
            Variables.Count>100 || Variables.Any(p=>!Regex.IsMatch(p.Key,@"^(var\(([0-5]?\d)\)|fvar\(([0-3]?\d)\))$",RegexOptions.CultureInvariant) ||
                p.Key.StartsWith("fvar(",StringComparison.Ordinal) && Math.Abs((long)p.Value)>16_777_216))
            throw new ArgumentException("Invalid source controller snapshot.");
    }
}
