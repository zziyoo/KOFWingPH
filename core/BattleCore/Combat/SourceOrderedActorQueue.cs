namespace NewKOF.BattleCore.Combat;

/// <summary>One source-owned native actor. Logical identity, helper ID and
/// physical helper slot are deliberately distinct. Records are immutable.</summary>
public sealed record SourceOrderedActor(int Id,int Seat,int Slot,int Source,int Parent,int Move,bool Key0,
    int Var59=0,bool Marked=false,bool First=false,bool Last=false);
public sealed record SourceOrderedPrune(int Id,int Seat,int Slot,int Source);
public sealed record SourceOrderedFrameReceipt(int Tick,int[] InvocationOrder,SourceOrderedActor[] BeforePrune,IReadOnlyList<SourceOrderedPrune> Prunes);
public sealed record SourceOrderedQueueSnapshot(string Program,int Limit,int[] SourceSeats,
    Dictionary<int,int> Roots,int Tick,int LastId,int[] Order,SourceOrderedActor[] Actors);
public sealed record SourceDetectorBankWrite(int Before,int After);
public sealed record SourceOrderedNegativeResult(IReadOnlyList<int> Counts,SourceOrderedActor? Created,SourceDetectorBankWrite? Write);
public sealed record SourceDetectorRequest(int Site,string Kind,IReadOnlyDictionary<string,string> Parameters);
public sealed record SourceOrderedDetectorResult(int Var59,bool DestroyRequested,IReadOnlyList<bool> Visited,
    IReadOnlyList<SourceDetectorRequest> Requests);

/// <summary>
/// Opt-in ordered actor execution domain. The enclosing source host owns
/// input, negative/body dispatch and physical world effects of other actors.
/// No old BattleSimulation or checkpoint path implicitly creates this queue.
/// </summary>
public sealed class SourceOrderedActorQueue
{
    public const int Idle=32768, Hurt=65536, Attack=131072;
    private readonly SourceOrderedDetectorProgram _program;
    private readonly Dictionary<int,int> _roots;
    private readonly int[] _sourceSeats;
    private readonly int _limit;
    private Dictionary<int,SourceOrderedActor> _actors;
    private List<int> _order;
    private int _lastId,_tick;
    private int? _cursor,_current;
    private readonly HashSet<int> _negativeVisited=new(),_bodyVisited=new();
    public int Tick=>_tick;
    public IReadOnlyList<int> Order=>_order.AsReadOnly();
    public IReadOnlyList<SourceOrderedActor> Actors=>_order.Select(Actor).ToArray();
    public bool OwnsSource(int seat)=>Array.BinarySearch(_sourceSeats,seat)>=0;
    public SourceOrderedActorQueue(SourceOrderedDetectorProgram program,int limit,
        IReadOnlyDictionary<int,int> roots,IEnumerable<int> sourceSeats)
    {
        ArgumentNullException.ThrowIfNull(program);ArgumentNullException.ThrowIfNull(roots);ArgumentNullException.ThrowIfNull(sourceSeats);
        _sourceSeats=sourceSeats.Order().ToArray();
        Require(limit is >=1 and <=56 && roots.Count==2 && roots.ContainsKey(0)&&roots.ContainsKey(1)
            && roots.Values.All(x=>x>0)&&roots.Values.Distinct().Count()==2
            && _sourceSeats.Length is >=1 and <=2 && _sourceSeats.All(s=>s is 0 or 1)&&_sourceSeats.Distinct().Count()==_sourceSeats.Length,
            "Unproved actor queue topology.");
        _program=program;_limit=limit;_roots=roots.OrderBy(k=>k.Key).ToDictionary();
        // The native initial queue is creation-ordered. The first real sort
        // still occurs at Begin, not on each append.
        _actors=_roots.Select(r=>new SourceOrderedActor(r.Value,r.Key,0,0,-1,Idle,true)).ToDictionary(a=>a.Id);
        _order=_actors.Keys.Order().ToList();_lastId=_order.Max();
    }
    internal static void Require(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    private static bool IsMove(int v)=>v is Idle or Hurt or Attack;
    public SourceOrderedActor Actor(int id)=>_actors.TryGetValue(id,out var a)?a:throw new ArgumentException("Unknown actor identity.");
    public SourceOrderedActor Root(int seat)=>_roots.TryGetValue(seat,out int r)?Actor(r):throw new ArgumentException("Unknown source seat.");
    internal SourceOrderedActor[] LiveHelpers(int seat,int source)
    {
        _=Root(seat);
        return _actors.Values.Where(a=>a.Seat==seat&&a.Slot>0&&!a.Marked&&(source<=0||a.Source==source)).OrderBy(a=>a.Slot).ToArray();
    }
    public int Count(int seat,int source)=>LiveHelpers(seat,source).Length;
    public static int Priority(SourceOrderedActor a)=>a.First&&!a.Last?100:a.Last&&!a.First?-100:
        a.Move==Attack?5:a.Slot==0?(a.Move==Idle?4:3):a.Move==Idle?2:1;

    /// <summary>External already-owned actor state boundary, never an input for
    /// detector state. It may change MoveType or native priority flags.</summary>
    public void SetExternalSchedule(int id,int move,bool first=false,bool last=false)
    {
        var a=Actor(id);
        Require(a.Source!=30000&&IsMove(move)&&!a.Marked,"Detector scheduler state must come from its source program.");
        if(_cursor.HasValue)Require(_current==id,"External body may only update its current schedule.");
        _actors[id]=a with {Move=move,First=first,Last=last};
    }
    public void Begin()
    {
        if(_cursor.HasValue)throw new InvalidOperationException("Actor tick already running.");
        _order.Sort((i,j)=>{int p=Priority(Actor(j)).CompareTo(Priority(Actor(i)));return p!=0?p:i.CompareTo(j);});
        foreach(int i in _order){var a=Actor(i);_actors[i]=a with {First=false,Last=false};}
        _cursor=0;_current=null;_negativeVisited.Clear();_bodyVisited.Clear();
    }
    public SourceOrderedActor? Next()
    {
        if(!_cursor.HasValue)throw new InvalidOperationException("Actor tick not running.");
        if(_cursor.Value==_order.Count){_current=null;return null;}
        int i=_order[_cursor.Value];_cursor++;_current=i;return Actor(i);
    }
    internal SourceOrderedActor Current(int id)
    {
        Require(_cursor.HasValue&&_current==id,"Actor is not current in native execution order.");
        return Actor(id);
    }
    public SourceOrderedActor? Spawn(int parent,int source,int move,bool key0)
    {
        Require(source!=30000,"Detector birth requires its actual source controller.");
        return SpawnOwned(parent,source,move,key0);
    }
    internal SourceOrderedActor? SpawnOwned(int parent,int source,int move,bool key0)
    {
        var p=Current(parent);
        Require(!p.Marked&&source>0&&IsMove(move),"Unproved helper creation.");
        var used=_actors.Values.Where(a=>a.Seat==p.Seat).Select(a=>a.Slot).ToHashSet();
        int slot=Enumerable.Range(1,_limit).FirstOrDefault(s=>!used.Contains(s));
        if(slot==0)return null;
        int id=checked(++_lastId);
        var a=new SourceOrderedActor(id,p.Seat,slot,source,p.Id,move,key0);
        _actors.Add(id,a);_order.Add(id);return a;
    }
    public void Mark(int id)
    {
        var a=Actor(id);
        Require(_cursor.HasValue&&_current==id&&a.Slot>0&&a.Source!=30000,"External actor may not mark root or source-owned detector.");
        _actors[id]=a with {Marked=true};
    }
    internal void MarkDetector(int id)
    {
        var a=Current(id);
        Require(a.Source==30000&&a.Slot>0&&OwnsSource(a.Seat),"Unproved detector mark.");
        _actors[id]=a with {Marked=true};
    }
    internal void SetVar59(int id,int value)
    {
        var a=Current(id);
        Require(OwnsSource(a.Seat)&&value is >=-1 and <=1,"Unproved source bank write.");
        _actors[id]=a with {Var59=value};
    }
    internal void CommitDetectorHeader(int id)
    {
        var a=Current(id);
        Require(a.Source==30000&&OwnsSource(a.Seat)&&a.Move is Idle or Attack&&!a.Marked,"Unproved detector header commit.");
        _actors[id]=a with {Move=Attack};
    }
    public SourceOrderedNegativeResult Negative(int id,bool hitpause=false,int? earlyTransfer=null)
    {
        var a=Current(id);
        Require(!_negativeVisited.Contains(id)&&!_bodyVisited.Contains(id),"Duplicate source negative phase.");
        var r=_program.RunNegative(this,a,hitpause,earlyTransfer);_negativeVisited.Add(id);return r;
    }
    internal SourceOrderedNegativeResult NegativeSelectedLight(int id,int state,bool near,bool kick=false,bool farKick=false,bool heavy=false,bool nearHeavyKick=false,bool farHeavyKick=false,bool nearHeavyPunchFirst=false)
    {
        var a=Current(id);
        Require(!_negativeVisited.Contains(id)&&!_bodyVisited.Contains(id)&&SourceOpeningNormalProgram.IsLightState(state,near,kick,farKick,heavy,nearHeavyKick,farHeavyKick,nearHeavyPunchFirst),"Unproved source-selected normal phase.");
        var result=_program.RunNegative(this,a,false,state,nearLight:near,kickLight:kick,farKick:farKick,heavy:heavy,nearHeavyKick:nearHeavyKick,farHeavyKick:farHeavyKick,nearHeavyPunchFirst:nearHeavyPunchFirst);_negativeVisited.Add(id);return result;
    }
    internal SourceOrderedNegativeResult NegativeOrdered(int id,Action<SourceOrderedActor?> between,bool hitpause=false)
    {
        var a=Current(id);
        Require(a.Slot==0&&!_negativeVisited.Contains(id)&&!_bodyVisited.Contains(id),"Duplicate or foreign ordered root negative phase.");
        var r=_program.RunNegative(this,a,hitpause,null,between);_negativeVisited.Add(id);return r;
    }
    public SourceOrderedDetectorResult DetectorBody(int id,int phase,IEnumerable<string> commands)
    {
        var a=Current(id);
        Require(_negativeVisited.Contains(id)&&!_bodyVisited.Contains(id),"Detector requires one preceding source negative pass.");
        var r=_program.RunBody(this,a,phase,commands);_bodyVisited.Add(id);return r;
    }
    public SourceOrderedDetectorResult DetectorBodyFromInput(int id,int phase,SourceOrderedDetectorCommandClock clock,SourceOrderedDetectorInputState input)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(input);
        Require(clock.ProgramFingerprint==_program.Fingerprint&&input.OwnerSeat==Current(id).Seat&&input.Samples==checked(Tick+1),
            "Foreign or stale detector physical command authority.");
        return DetectorBody(id,phase,clock.Active(input));
    }
    /// <summary>Opt-in transactional callback host. Native-style action
    /// invocation order is calculated internally. Callers only provide the
    /// already linked body for that actual actor; new helpers append and run.
    /// A failed body rolls back this domain, not the caller's other domains.</summary>
    public SourceOrderedFrameReceipt Execute(Action<SourceOrderedActorQueue,SourceOrderedActor> action)
    {
        ArgumentNullException.ThrowIfNull(action);var before=Capture();var invoked=new List<int>();
        try{
            Begin();
            while(Next() is {} actor){invoked.Add(actor.Id);if(!actor.Marked)action(this,actor);}
            var ordered=Actors.ToArray();var prunes=Finish();
            return new(before.Tick,invoked.ToArray(),ordered,prunes);
        }catch{
            _cursor=null;_current=null;_negativeVisited.Clear();_bodyVisited.Clear();Restore(before);throw;
        }
    }
    public IReadOnlyList<SourceOrderedPrune> Finish()
    {
        if(_cursor!=_order.Count||_current.HasValue)throw new InvalidOperationException("Incomplete native action list.");
        Require(_actors.Values.Where(a=>a.Source==30000).All(a=>_bodyVisited.Contains(a.Id)),"Detector body was not executed in the proved tick domain.");
        var prunes=new List<SourceOrderedPrune>();
        for(int j=_order.Count-1;j>=0;j--)
        {
            int id=_order[j];var a=Actor(id);if(!a.Marked)continue;
            Require(a.Slot>0,"Root cannot be physically pruned.");
            foreach(var child in _actors.Values.Where(c=>c.Parent==id).ToArray())_actors[child.Id]=child with {Parent=-1};
            prunes.Add(new(a.Id,a.Seat,a.Slot,a.Source));
            _actors.Remove(id);_order.RemoveAt(j);
        }
        _cursor=null;_current=null;_tick=checked(_tick+1);
        return prunes.AsReadOnly();
    }
    public SourceOrderedQueueSnapshot Capture()
    {
        if(_cursor.HasValue)throw new InvalidOperationException("Only committed actor tick boundaries are checkpointable.");
        return new(_program.Fingerprint,_limit,(int[])_sourceSeats.Clone(),new(_roots),_tick,_lastId,_order.ToArray(),
            _actors.Values.OrderBy(a=>a.Id).ToArray());
    }
    public void Restore(SourceOrderedQueueSnapshot d)
    {
        if(_cursor.HasValue)throw new InvalidOperationException("Cannot replace a running actor list.");
        ArgumentNullException.ThrowIfNull(d);
        Require(d.Program==_program.Fingerprint&&d.Limit==_limit&&d.SourceSeats is not null&&d.SourceSeats.SequenceEqual(_sourceSeats)
            &&d.Roots is not null&&d.Roots.Count==_roots.Count&&_roots.All(r=>d.Roots.TryGetValue(r.Key,out int i)&&r.Value==i)
            &&d.Tick>=0&&d.LastId>0&&d.Order is not null&&d.Actors is not null,"Foreign actor checkpoint or clock.");
        var map=new Dictionary<int,SourceOrderedActor>();var slots=new HashSet<(int,int)>();
        foreach(var a in d.Actors!)
        {
            Require(a is not null&&a.Id>0&&a.Id<=d.LastId&&a.Seat is 0 or 1&&a.Slot>=0&&a.Slot<=_limit
                &&IsMove(a.Move)&&!a.Marked&&a.Var59 is >=-1 and <=1&&map.TryAdd(a.Id,a)&&slots.Add((a.Seat,a.Slot)),
                "Unproved actor checkpoint record.");
            if(a!.Slot==0)Require(_roots[a.Seat]==a.Id&&a.Source==0&&a.Parent==-1&&a.Key0,"Foreign root record.");
            else Require(!_roots.ContainsValue(a.Id)&&a.Source>0&&(a.Parent==-1||a.Parent>0&&a.Parent<a.Id)
                &&(a.Source!=30000||OwnsSource(a.Seat)&&a.Move==Attack&&a.Key0),"Foreign helper record.");
            if(!OwnsSource(a.Seat))Require(a.Var59==0,"Foreign source bank state.");
        }
        Require(_roots.Values.All(map.ContainsKey)&&d.Order!.Length==map.Count&&d.Order.Distinct().Count()==map.Count
            &&d.Order.All(map.ContainsKey),"Unproved actor checkpoint order.");
        foreach(var a in map.Values)
            if(a.Parent!=-1)Require(map.TryGetValue(a.Parent,out var p)&&p.Seat==a.Seat,"Foreign actor parent.");
        // All validation precedes mutation, including duplicate IDs/slots.
        _actors=map;_order=d.Order!.ToList();_lastId=d.LastId;_tick=d.Tick;
    }
}
