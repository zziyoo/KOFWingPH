using System.Diagnostics.CodeAnalysis;
namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningActorClock(int ActorId,int FirstSampleTick,int Facing,SourceOpeningPhysicalState State);
public sealed record SourceOpeningInputSnapshot(string Program,SourceOpeningSessionSnapshot Session,SourceOpeningActorClock[] Inputs);

/// <summary>One physical level sample per owned root, independently processed
/// by each existing linked keyctrl actor before the queue runs. A child born
/// during the pass has a fresh reset command list and first samples next tick,
/// matching the native CopyList/BufReset and commandUpdate ordering.</summary>
public sealed class SourceOrderedOpeningInputSession
{
    private readonly SourceOrderedOpeningBodySession _body;
    private readonly SourceOrderedOpeningBodyProgram _opening;
    private readonly SourceOpeningPhysicalCommandClock _clock;
    private Dictionary<int,SourceOpeningActorClock> _inputs;
    private IReadOnlyDictionary<int,SourceOpeningPhysicalSample>? _levels;
    private readonly HashSet<int> _detectors=new();
    private readonly Dictionary<int,SourceOpeningNegativeThreeReceipt> _negative3=new();
    private readonly HashSet<int> _negative3Consumed=new();
    private readonly Dictionary<int,SourceOpeningNegativeOneReceipt> _negative1=new();
    private readonly HashSet<int> _negative1Consumed=new();
    private bool _executing;
    public SourceOrderedActorQueue Queue=>_body.Queue;
    private static void Need([DoesNotReturnIf(false)]bool ok,string why)=>SourceOrderedActorQueue.Require(ok,why);
    private static bool Linked(SourceOrderedActor a)=>a.Key0&&(a.Slot==0||a.Source is 7600 or 99999 or 30000);
    private static SourceOpeningActorClock Copy(SourceOpeningActorClock a)=>a with {State=a.State with{
        Ages=(int[])a.State.Ages.Clone(),Cursors=a.State.Cursors.Select(c=>c with {Completed=(bool[])c.Completed.Clone(),Timers=(int[])c.Timers.Clone()}).ToArray()}};
    public SourceOrderedOpeningInputSession(SourceOrderedOpeningBodyProgram opening,SourceOrderedActorQueue queue,SourceOpeningPhysicalCommandClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        Need(clock.OpeningFingerprint==opening.Fingerprint,"Unlinked opening clock.");
        _opening=opening;_clock=clock;_body=new(opening,queue);
        _inputs=queue.Actors.Where(a=>queue.OwnsSource(a.Seat)&&Linked(a)).ToDictionary(a=>a.Id,a=>new SourceOpeningActorClock(a.Id,0,0,clock.Empty(a.Seat)));
    }
    public SourceOpeningBank RootBank(int seat)=>_body.RootBank(seat);
    public SourceOpeningActorBody BodyState(int id)=>_body.BodyState(id);
    public IReadOnlyList<SourceOrderedActor> CreateFromRoot(int id,SourceOpeningRootBoundary facts)=>_body.CreateFromRoot(id,facts);
    public void CompleteRoot(int id,SourceOpeningBank bank)
    {
        if(_negative1.TryGetValue(id,out var prior)){
            Need(prior.State==0&&_negative1Consumed.Add(id)&&bank.Vars.SequenceEqual(prior.Bank.Vars)&&bank.Floats.SequenceEqual(prior.Bank.Floats),"Unproved external public standing body bank.");
            bank=prior.Bank;
        }
        _body.CompleteRoot(id,bank);
    }
    public SourceOpeningNegativeOneReceipt RunNegative1(int id,SourceOpeningRootNegativeOneProgram program,SourceOpeningNegativeOneFacts facts)
    {
        Need(_executing&&!_negative1.ContainsKey(id)&&SourceOpeningRootNegativeOneProgram.OpeningFingerprint==_opening.Fingerprint,"Foreign or duplicate root -1 program.");
        var r=program.Run(this,id,facts);
        _body.ApplyNegative1(id,r.Bank);
        _negative1.Add(id,r with {Bank=new((int[])r.Bank.Vars.Clone(),(float[])r.Bank.Floats.Clone())});
        return r;
    }
    private SourceOpeningPositiveReceipt EvaluatePositive(int id,SourceOpeningRootPositiveProgram program,SourceOpeningPositiveFacts facts)
    {
        Need(_executing&&SourceOpeningRootPositiveProgram.OpeningFingerprint==_opening.Fingerprint,"Foreign root positive program.");
        var actor=Queue.Current(id);
        Need(actor.Slot==0&&Queue.OwnsSource(actor.Seat)&&facts.Bank.Vars[59]==actor.Var59,"Invalid root post -1 boundary.");
        if(_negative1.TryGetValue(id,out var prior)){
            Need(_negative1Consumed.Add(id)&&facts.Bank.Vars.SequenceEqual(prior.Bank.Vars)&&facts.Bank.Floats.SequenceEqual(prior.Bank.Floats)
                &&facts.State==prior.State&&facts.Time==prior.Time&&facts.Anim==prior.Anim&&facts.Ctrl==prior.Ctrl&&facts.Seed==prior.Seed,
                "External post -1 observation differs from computed source boundary.");
            facts=facts with {Bank=prior.Bank,Seed=prior.Seed};
        }
        var result=program.Run(facts);
        return result;
    }
    public SourceOpeningPositiveReceipt RunPositive(int id,SourceOpeningRootPositiveProgram program,SourceOpeningPositiveFacts facts)
    {
        var result=EvaluatePositive(id,program,facts);
        _body.CompleteRootPositive(id,result.After.Bank);return result;
    }
    private static bool SameBank(SourceOpeningBank a,SourceOpeningBank b)=>a.Vars.SequenceEqual(b.Vars)&&a.Floats.SequenceEqual(b.Floats);
    public SourceOpeningStandingReceipt RunStanding(int id,SourceOpeningAuthoredStandingProgram program,SourceOpeningStandingFacts facts)
    {
        Need(_executing&&_negative1.TryGetValue(id,out var prior)&&prior.State==0&&_negative1Consumed.Add(id),"Missing computed root -1 standing phase.");
        prior=_negative1[id];
        Need(facts.Id==id&&facts.Seat==Queue.Current(id).Seat&&SameBank(facts.Bank,prior.Bank)&&facts.State==prior.State&&facts.Time==prior.Time&&facts.Anim==prior.Anim&&facts.Air==prior.Air&&facts.AnimTime==prior.AnimTime&&facts.Ctrl==prior.Ctrl&&facts.Seed==prior.Seed,
            "Unproved direct standing source boundary.");
        var result=program.Run(facts with {Bank=prior.Bank,Air=prior.Air,AnimTime=prior.AnimTime,Seed=prior.Seed});
        _body.CompleteRootPositive(id,result.Bank);return result;
    }
    public SourceOpeningStandingTransferReceipt RunPositiveThenStanding(int id,SourceOpeningRootPositiveProgram positive,SourceOpeningPositiveFacts positiveFacts,SourceOpeningAuthoredStandingProgram stand,SourceOpeningStandingFacts facts)
    {
        var pos=EvaluatePositive(id,positive,positiveFacts);var prior=pos.After;
        Need(pos.PublicStateBoundary&&prior.State==0&&facts.Id==id&&facts.Seat==Queue.Current(id).Seat&&SameBank(facts.Bank,prior.Bank)&&facts.State==prior.State&&facts.Time==prior.Time&&facts.Anim==prior.Anim&&facts.Air==prior.Air&&facts.AnimTime==positive.AnimTime(prior.Anim,prior.Air)&&facts.Ctrl==prior.Ctrl&&facts.Seed==prior.Seed&&facts.Vx==prior.Vx&&facts.Vy==prior.Vy,
            "Unproved same-pass authored standing transfer.");
        var result=stand.Run(facts with {Bank=prior.Bank,Air=prior.Air,AnimTime=positive.AnimTime(prior.Anim,prior.Air),Seed=prior.Seed});
        _body.CompleteRootPositive(id,result.Bank);return new(pos,result);
    }
    public SourceOpeningNegativeThreeReceipt RunNegative3(int id,SourceOpeningRootNegativeThreeProgram program,SourceOpeningNegativeThreeFacts facts)
    {
        Need(_executing&&SourceOpeningRootNegativeThreeProgram.OpeningFingerprint==_opening.Fingerprint,"Foreign root -3 program.");
        var actor=Queue.Current(id);
        Need(actor.Slot==0&&Queue.OwnsSource(actor.Seat)&&facts.Id==id&&facts.Seat==actor.Seat&&facts.Bank.Vars[59]==actor.Var59&&!_negative3.ContainsKey(id),"Invalid or duplicate root -3 pass.");
        var result=program.Run(facts);
        var internalResult=result with {Bank=new((int[])result.Bank.Vars.Clone(),(float[])result.Bank.Floats.Clone())};
        _negative3.Add(id,internalResult);
        return result;
    }
    public SourceOpeningNegativeReceipt RunNegative2(int id,SourceOpeningRootNegativeProgram program,SourceOpeningNegativeFacts facts)
    {
        Need(_executing&&program.OpeningFingerprint==_opening.Fingerprint,"Foreign root -2 program.");
        if(_negative3.TryGetValue(id,out var prior)){
            Need(_negative3Consumed.Add(id),"Duplicate source -3 handoff.");
            Need(facts.Boundary.Vars.SequenceEqual(prior.Bank.Vars)&&facts.Boundary.Floats.SequenceEqual(prior.Bank.Floats)
                &&facts.State==prior.State&&facts.Time==prior.Time&&facts.Anim==prior.Anim&&facts.Ctrl==prior.Ctrl&&facts.Seed==prior.Seed,
                "External post -3 observation differs from computed source boundary.");
            facts=facts with {Boundary=facts.Boundary with {Vars=prior.Bank.Vars,Floats=prior.Bank.Floats},Seed=prior.Seed};
        }
        var result=program.Run(this,id,facts);
        _body.ApplyNegative2(id,result.Bank);
        return result;
    }
    public IReadOnlyList<string> NamedForCurrent(int id)
    {
        Need(_executing,"Physical command snapshot is committed outside the actor pass.");
        var a=Queue.Current(id);Need(Queue.OwnsSource(a.Seat),"Foreign physical input owner.");
        if(!a.Key0)return Array.Empty<string>();
        Need(Linked(a),"Unproved keyctrl actor command ownership.");
        if(!_inputs.TryGetValue(id,out var actor)){
            Need(a.Slot>0,"Missing root command list.");
            int facing=a.Source==30000?_levels![a.Seat].Facing:_body.BodyState(id).Facing;
            actor=new(id,checked(Queue.Tick+1),facing,_clock.Empty(a.Seat));
            _inputs.Add(id,actor);
        }
        Need(actor.State.Seat==a.Seat&&actor.State.Samples==checked(Queue.Tick+1-actor.FirstSampleTick),"Stale or foreign actor input clock.");
        return _clock.Active(actor.State);
    }
    public SourceOpeningBodyReceipt RunBody(int id,SourceOpeningBodyFacts facts)
    {
        Need(facts.Commands.Count==0,"Caller cannot inject source command truths.");
        var actor=Queue.Current(id);var names=_opening.NamedCommands(actor.Source);
        return _body.RunBody(id,facts with {Commands=NamedForCurrent(id).Where(names.Contains).ToArray()});
    }
    public SourceOrderedDetectorResult DetectorBody(int id,int phase)
    {
        var a=Queue.Current(id);
        Need(a.Source==30000&&!_detectors.Contains(id),"Foreign or duplicate physical detector.");
        var names=NamedForCurrent(id).Where(n=>n is "a" or "b" or "c" or "x" or "y" or "z" or "start" or "AI" or "/command").ToArray();
        var result=Queue.DetectorBody(id,phase,names);
        _detectors.Add(id);return result;
    }
    public SourceOrderedFrameReceipt Execute(IReadOnlyDictionary<int,SourceOpeningPhysicalSample> levels,Action<SourceOrderedOpeningInputSession,SourceOrderedActor> action)
    {
        ArgumentNullException.ThrowIfNull(action);ArgumentNullException.ThrowIfNull(levels);
        Need(!_executing&&levels.Keys.ToHashSet().SetEquals(Queue.Capture().SourceSeats),"Missing or foreign physical owner.");
        var before=Capture();
        try{
            _executing=true;_levels=levels.ToDictionary(x=>x.Key,x=>x.Value);_detectors.Clear();_negative3.Clear();_negative3Consumed.Clear();_negative1.Clear();_negative1Consumed.Clear();
            foreach(var (id,actor) in _inputs.ToArray()){
                var a=Queue.Actor(id);var owner=_levels[a.Seat];
                int facing=a.Slot==0?owner.Facing:a.Source==30000?actor.Facing:_body.BodyState(id).Facing;
                _inputs[id]=actor with {Facing=facing,State=_clock.Sample(actor.State,owner with {Facing=facing})};
            }
            var r=_body.Execute((_,a)=>action(this,a));
            Need(r.BeforePrune.Where(a=>a.Source==30000&&Queue.OwnsSource(a.Seat)).All(a=>_detectors.Contains(a.Id)),
                "Detector was not dispatched with its owned physical clock.");
            Need(_negative3.Keys.ToHashSet().SetEquals(_negative3Consumed),"Unconsumed source -3 result.");
            Need(_negative1.Keys.ToHashSet().SetEquals(_negative1Consumed),"Unconsumed source -1 result.");
            var live=Queue.Actors.Where(a=>Queue.OwnsSource(a.Seat)&&Linked(a)).Select(a=>a.Id).ToHashSet();
            foreach(int id in _inputs.Keys.Where(i=>!live.Contains(i)).ToArray())_inputs.Remove(id);
            Need(_inputs.Keys.ToHashSet().SetEquals(live),"Linked keyctrl actor skipped physical command dispatch.");
            _executing=false;
            return r;
        }catch{
            _executing=false;Restore(before);throw;
        }finally{_detectors.Clear();_negative3.Clear();_negative3Consumed.Clear();_negative1.Clear();_negative1Consumed.Clear();_levels=null;}
    }
    public SourceOpeningInputSnapshot Capture()
    {
        if(_executing)throw new InvalidOperationException("Cannot capture a running physical session.");
        return new(_clock.Fingerprint,_body.Capture(),_inputs.Values.OrderBy(s=>s.ActorId).Select(Copy).ToArray());
    }
    public void Restore(SourceOpeningInputSnapshot snap)
    {
        if(_executing)throw new InvalidOperationException("Cannot restore a running physical session.");
        ArgumentNullException.ThrowIfNull(snap);
        Need(snap.Session is not null&&snap.Inputs is not null&&snap.Inputs.All(x=>x is not null&&x.State is not null),"Malformed physical session checkpoint.");
        var q=snap.Session!.Queue;
        var live=q.Actors.Where(a=>q.SourceSeats.Contains(a.Seat)&&Linked(a)).ToDictionary(a=>a.Id);
        Need(snap.Program==_clock.Fingerprint&&snap.Inputs!.Select(s=>s.ActorId).SequenceEqual(live.Keys.Order())&&
            snap.Inputs.All(s=>s.FirstSampleTick>=0&&s.FirstSampleTick<=q.Tick&&s.State.Samples==q.Tick-s.FirstSampleTick&&
                s.State.Seat==live[s.ActorId].Seat&&(s.Facing is 1 or -1||q.Tick==0&&live[s.ActorId].Slot==0&&s.Facing==0)&&
                (live[s.ActorId].Slot!=0?s.FirstSampleTick>0:s.FirstSampleTick==0)&&
                (live[s.ActorId].Source is not(7600 or 99999)||snap.Session.Bodies.Any(b=>b.Id==s.ActorId&&b.Time==s.State.Samples+1))),"Foreign or stale physical actor checkpoint.");
        foreach(var s in snap.Inputs)_clock.Validate(s.State);
        var next=snap.Inputs.ToDictionary(s=>s.ActorId,Copy);
        _body.Restore(snap.Session);_inputs=next;
    }
}
