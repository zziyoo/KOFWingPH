namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Transactional first-round helper composition. Root state before/after the
/// creator subset and peer facts belong to the caller. Source-owned banks,
/// positions, persistence, creation and deletion are executed here.
/// </summary>
public sealed class SourceOrderedOpeningBodySession
{
    private readonly SourceOrderedOpeningBodyProgram _program;
    private Dictionary<int,SourceOpeningBank> _roots;
    private Dictionary<int,SourceOpeningActorBody> _bodies=new();
    private readonly HashSet<int> _created=new(),_completed=new(),_ran=new(),_negative2=new();
    private bool _executing;
    public SourceOrderedActorQueue Queue {get;}
    private static void Require(bool ok,string why)=>SourceOrderedActorQueue.Require(ok,why);
    private static SourceOpeningBank Copy(SourceOpeningBank b)=>new((int[])b.Vars.Clone(),(float[])b.Floats.Clone());
    private static SourceOpeningActorBody Copy(SourceOpeningActorBody b)=>b with{
        Vars=(int[])b.Vars.Clone(),Floats=(float[])b.Floats.Clone(),Spent=(int[])b.Spent.Clone(),Effects=(SourceOpeningEffect[])b.Effects.Clone()};
    private static bool Valid(SourceOpeningBank b)=>b is not null&&b.Vars is {Length:60}&&b.Floats is {Length:40}&&b.Floats.All(float.IsFinite);
    public SourceOrderedOpeningBodySession(SourceOrderedOpeningBodyProgram program,SourceOrderedActorQueue queue)
    {
        ArgumentNullException.ThrowIfNull(program);ArgumentNullException.ThrowIfNull(queue);
        var state=queue.Capture();
        Require(state.Program==program.DetectorFingerprint&&state.Tick==0&&state.Actors.All(a=>a.Slot==0),"Fresh matching actor queue required.");
        _program=program;Queue=queue;
        _roots=state.SourceSeats.ToDictionary(seat=>seat,seat=>new SourceOpeningBank(new int[60],new float[40]));
    }
    private SourceOpeningBank RootInternal(int seat)
    {
        Require(_roots.ContainsKey(seat),"Unlinked source root.");
        var bank=_roots[seat];bank.Vars[59]=Queue.Root(seat).Var59;
        return bank;
    }
    public SourceOpeningBank RootBank(int seat)=>Copy(RootInternal(seat));
    private SourceOpeningActorBody ReadBody(int id)=>_bodies.TryGetValue(id,out var b)?b:throw new ArgumentException("Unlinked opening Helper body.");
    public SourceOpeningActorBody BodyState(int id)=>Copy(ReadBody(id));
    public IReadOnlyList<SourceOrderedActor> CreateFromRoot(int id,SourceOpeningRootBoundary facts)
    {
        Require(_executing,"Opening source is not executing.");
        var a=Queue.Current(id);
        var bank=new SourceOpeningBank(facts.Vars,facts.Floats);
        Require(a.Slot==0&&_roots.ContainsKey(a.Seat)&&!_created.Contains(a.Seat)&&!_completed.Contains(a.Seat)
            &&Valid(bank)&&bank.Vars[59]==a.Var59,"Invalid root creator boundary.");
        var next=Copy(bank);_roots[a.Seat]=next;
        var result=_program.Birth(Queue,a,next,facts,ReadBody,b=>{
            Require(!_bodies.ContainsKey(b.Id),"Duplicate source-owned body.");
            _bodies.Add(b.Id,b);
        });
        _created.Add(a.Seat);return result;
    }
    internal void RegisterWinObserver(SourceOrderedActor child,SourceOpeningRootBoundary boundary)
    {
        Require(_executing&&child.Source is 8100 or 7530&&_program.WinObserver!=null&&_created.Contains(child.Seat)&&!_completed.Contains(child.Seat),"Unproved win observer creator phase.");
        Require(_bodies.TryAdd(child.Id,SourceOpeningWinObserverProgram.Birth(child,boundary)),"Duplicate win observer.");
    }
    internal void ApplyNegative2(int id,SourceOpeningBank bank)
    {
        Require(_executing,"Opening source is not executing.");
        var a=Queue.Current(id);
        Require(a.Slot==0&&_created.Contains(a.Seat)&&!_completed.Contains(a.Seat)&&!_negative2.Contains(a.Seat)&&Valid(bank)
            &&bank.Vars[59]==a.Var59,"Invalid post -2 root boundary.");
        _roots[a.Seat]=Copy(bank);_negative2.Add(a.Seat);
    }
    internal void ApplyNegative1(int id,SourceOpeningBank bank)
    {
        Require(_executing&&_negative2.Contains(Queue.Current(id).Seat)&&!_completed.Contains(Queue.Current(id).Seat)
            &&Valid(bank)&&bank.Vars[59]==Queue.Current(id).Var59,"Invalid post -1 root boundary.");
        _roots[Queue.Current(id).Seat]=Copy(bank);
    }
    internal void CompleteRootPositive(int id,SourceOpeningBank bank)
    {
        Require(_executing&&_negative2.Contains(Queue.Current(id).Seat),"Missing source -2 pass before positive.");
        CompleteRoot(id,bank);
    }
    public void CompleteRoot(int id,SourceOpeningBank bank)
    {
        Require(_executing,"Opening source is not executing.");
        var a=Queue.Current(id);
        Require(a.Slot==0&&_created.Contains(a.Seat)&&!_completed.Contains(a.Seat)&&Valid(bank)
            &&bank.Vars[59]==a.Var59,"Invalid root completion boundary.");
        _roots[a.Seat]=Copy(bank);_completed.Add(a.Seat);
    }
    public SourceOpeningBodyReceipt RunBody(int id,SourceOpeningBodyFacts facts)
    {
        Require(_executing,"Opening source is not executing.");
        var a=Queue.Current(id);var b=ReadBody(id);
        Require(_completed.Contains(a.Seat)&&!_ran.Contains(id)&&a.Var59==b.Vars[59],"Invalid source-owned body order.");
        var r=_program.Run(Queue,a,RootInternal(a.Seat),Copy(b),facts,ReadBody);
        _bodies[id]=r.After;
        if(r.DestroyRequested)Queue.Mark(id);
        _ran.Add(id);return r with {After=Copy(r.After),RootAfter=Copy(r.RootAfter)};
    }
    public SourceOrderedFrameReceipt Execute(Action<SourceOrderedOpeningBodySession,SourceOrderedActor> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var before=Capture();_created.Clear();_completed.Clear();_ran.Clear();_negative2.Clear();_executing=true;
        try{
            var result=Queue.Execute((_,a)=>action(this,a));
            Require(_roots.Keys.All(s=>_created.Contains(s)&&_completed.Contains(s)),"Incomplete source root boundary.");
            Require(_bodies.Values.All(b=>b.Retired&&before.Bodies.Any(old=>old.Id==b.Id&&old.Retired)||_ran.Contains(b.Id)),
                "Missing source Helper body execution.");
            _executing=false;var after=Capture();Validate(after);return result;
        }catch{
            _executing=false;Restore(before);throw;
        }finally{_created.Clear();_completed.Clear();_ran.Clear();_negative2.Clear();}
    }
    internal void FinishWalkBindings(IReadOnlyDictionary<int,float> positions)
    {
        Require(!_executing&&_program.WinObserver!=null&&positions.Count==2&&positions.Values.All(float.IsFinite),"Unproved root binding world.");
        foreach(var body in _bodies.Values.Where(b=>b.Source==8100&&!b.Retired).ToArray()){
            Require(body.WinObserver is {LastBindTime:1} w&&w.LastBindRoot==Queue.Root(body.Seat).Id,"Unproved committed win observer binding.");
            _bodies[body.Id]=body with{X=positions[body.Seat]};
        }
    }
    public SourceOpeningSessionSnapshot Capture()
    {
        if(_executing)throw new InvalidOperationException("Only committed opening boundaries can be captured.");
        return new(_program.Fingerprint,Queue.Capture(),_roots.Keys.Order().ToDictionary(s=>s,s=>RootBank(s)),
            _bodies.Values.OrderBy(b=>b.Id).Select(Copy).ToArray(),_program.WinObserver);
    }
    private void Validate(SourceOpeningSessionSnapshot snap)
    {
        ArgumentNullException.ThrowIfNull(snap);
        Require(snap.Program==_program.Fingerprint&&snap.WinObserver==_program.WinObserver&&snap.Queue is not null&&snap.Roots is not null&&snap.Bodies is not null
            &&snap.Roots.Keys.ToHashSet().SetEquals(_roots.Keys),"Foreign opening checkpoint.");
        var q=snap.Queue!;
        Require(q.Actors is not null&&q.Roots is not null&&q.Tick>=0,"Invalid opening queue.");
        foreach(var (s,b) in snap.Roots!)
        {
            var root=q.Actors!.SingleOrDefault(a=>a.Seat==s&&a.Slot==0);
            Require(root is not null&&Valid(b)&&b.Vars[59]==root.Var59,"Invalid checkpoint root bank.");
        }
        var seen=new HashSet<int>();
        foreach(var b in snap.Bodies!)
        {
            Require(b is not null&&seen.Add(b.Id)&&b.Id>0&&b.Id<=q.LastId&&_roots.ContainsKey(b.Seat)&&_program.OwnsBody(b.Source)
                &&Valid(new(b.Vars,b.Floats))&&float.IsFinite(b.X)&&float.IsFinite(b.Y)&&b.Facing is -1 or 1
                &&b.Time>=1&&b.Time<=q.Tick&&b.Spent is not null&&b.Spent.SequenceEqual(b.Spent.Distinct().Order())
                &&b.Spent.All(x=>_program.IsPersistentOnce(b.Source,x))&&b.Effects is not null&&b.Effects.All(e=>e is not null&&e.Id>=0&&e.Animation>=0)&&_program.ValidEffects(b),
                "Invalid opening checkpoint body.");
            var a=q.Actors!.SingleOrDefault(a=>a.Id==b!.Id);
            Require(b!.Retired?(b.Source==7600||b.Source==7510&&b.Time>=3)&&a==null:a!=null&&a.Seat==b.Seat&&a.Source==b.Source&&a.Slot>0&&a.Var59==b.Vars[59],
                "Detached or unproved retired body.");
        }
        Require(q.Actors!.Where(a=>a.Slot>0&&_roots.ContainsKey(a.Seat)&&_program.OwnsBody(a.Source)).All(a=>seen.Contains(a.Id)),
            "Missing source-owned checkpoint body.");
    }
    public void Restore(SourceOpeningSessionSnapshot snap)
    {
        if(_executing)throw new InvalidOperationException("Cannot restore running opening.");
        Validate(snap);
        var roots=snap.Roots.ToDictionary(x=>x.Key,x=>Copy(x.Value));
        var bodies=snap.Bodies.ToDictionary(b=>b.Id,Copy);
        Queue.Restore(snap.Queue);
        _roots=roots;_bodies=bodies;
    }
}
