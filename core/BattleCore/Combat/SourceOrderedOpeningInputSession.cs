using System.Diagnostics.CodeAnalysis;
namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningActorClock(int ActorId,int FirstSampleTick,int Facing,SourceOpeningPhysicalState State);
public sealed record SourceOpeningInputSnapshot(string Program,SourceOpeningSessionSnapshot Session,SourceOpeningActorClock[] Inputs,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] SourceOpeningPersistentSnapshot? Persistent=null);

/// <summary>One physical level sample per owned root, independently processed
/// by each existing linked keyctrl actor before the queue runs. A child born
/// during the pass has a fresh reset command list and first samples next tick,
/// matching the native CopyList/BufReset and commandUpdate ordering.</summary>
public sealed class SourceOrderedOpeningInputSession
{
    private readonly SourceOrderedOpeningBodySession _body;
    private readonly SourceOrderedOpeningBodyProgram _opening;
    private readonly SourceOpeningPhysicalCommandClock _clock;
    private SourceOpeningPersistentClock? _persistent;
    private SourceOpeningContactProgram? _payment;
    internal bool PaymentLinked=>_payment!=null;
    internal bool FreezeLinked=>_opening.FreezeReserveLinked;
    internal bool ThawLinked=>_opening.ThawReserveLinked;
    internal bool RecoveryLinked=>_opening.RecoveryReserveLinked;
    internal bool ContinuationLinked=>_opening.ContinuationLinked;
    private SourceOpeningRecoveryProgram? _recovery;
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
    private bool Linked(SourceOrderedActor a)=>a.Key0&&(a.Slot==0||a.Source is 7600 or 99999 or 30000||a.Source==8100&&_opening.WinObserver!=null);
    private static SourceOpeningActorClock Copy(SourceOpeningActorClock a)=>a with {State=a.State with{
        Ages=(int[])a.State.Ages.Clone(),Cursors=a.State.Cursors.Select(c=>c with {Completed=(bool[])c.Completed.Clone(),Timers=(int[])c.Timers.Clone()}).ToArray()}};
    public SourceOrderedOpeningInputSession(SourceOrderedOpeningBodyProgram opening,SourceOrderedActorQueue queue,SourceOpeningPhysicalCommandClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        Need(clock.OpeningFingerprint==opening.Fingerprint,"Unlinked opening clock.");
        _opening=opening;_clock=clock;_body=new(opening,queue);
        _inputs=queue.Actors.Where(a=>queue.OwnsSource(a.Seat)&&Linked(a)).ToDictionary(a=>a.Id,a=>new SourceOpeningActorClock(a.Id,0,0,clock.Empty(a.Seat)));
    }
    public void EnablePersistentClock(SourceOpeningRootPositiveProgram positive,SourceOpeningAuthoredStandingProgram standing,int initialIntro,int ctrlTime,int? sharedSeed=null,SourceOpeningWalkProgram? walk=null,SourceOpeningNormalProgram? normal=null,SourceOpeningContactProgram? payment=null,SourceOpeningRecoveryProgram? recovery=null)
    {
        Need(!_executing&&_persistent==null&&Queue.Tick==0,"Cannot replace active root clock.");
        _payment=payment;_recovery=recovery;Need(RecoveryLinked==(recovery!=null),"Foreign recovery link");_persistent=new(positive,standing,Queue,initialIntro,ctrlTime,sharedSeed,walk,normal,payment,FreezeLinked,ThawLinked,recovery);
    }
    private SourceOpeningOwnedCursor? PersistentInput(int id,int state,int time,int anim,bool ctrl)
    {
        if(_persistent==null)return null;
        Need(_persistent.Running,"Source root clock is not running.");
        var c=_persistent.Current(id);
        Need(c.State==state&&c.Time==time&&c.Anim==anim&&c.Ctrl==ctrl,"Observed source phase differs from persisted owned root clock.");
        return c;
    }
    private static bool SameElements(IReadOnlyDictionary<int,int> a,IReadOnlyDictionary<int,int> b)=>a.Count==b.Count&&a.All(p=>b.TryGetValue(p.Key,out var v)&&v==p.Value);
    private static bool Intro(SourceOpeningPositiveReceipt r)=>r.Requests.Any(x=>x.Kind=="assertspecial"&&x.Value==1);
    internal SourceOpeningOwnedCursor OwnedAtAction(int seat)=>_persistent is {Running:true,Shared:true}?_persistent.AtAction(seat):throw new ArgumentException("Missing dual source action clock.");
    internal IReadOnlyDictionary<int,int> OwnedElements(SourceOpeningOwnedCursor c)=>_persistent!.Elements(c);
    internal bool WalkLinked=>_persistent?.Walk!=null;
    internal bool NormalLinked=>_persistent?.Normal!=null;
    internal bool NearNormalLinked=>_persistent?.Normal?.NearLightLinked==true;
    internal bool KickNormalLinked=>_persistent?.Normal?.KickLightLinked==true;
    internal bool FarKickLinked=>_persistent?.Normal?.FarKickLinked==true;
    internal bool NearHeavyPunchFirstLinked=>_persistent?.Normal?.NearHeavyPunchFirstLinked==true;
    internal bool FarHeavyKickLinked=>_persistent?.Normal?.FarHeavyKickLinked==true;
    internal bool NearHeavyKickLinked=>_persistent?.Normal?.NearHeavyKickLinked==true;
    internal bool HeavyLinked=>_persistent?.Normal?.HeavyLinked==true;
    internal bool OwnsNormal(int state)=>_persistent?.Normal?.OwnsState(state)==true;
    private bool Shared=>_persistent?.Shared==true;
    private int Seed(int observed)=>_persistent?.RequireSeed(observed)??observed;
    private SourceOpeningOwnedCursor Peer(int seat)=>_persistent!.Peer(seat);
    private SourceOpeningBank PeerBank(int seat)=>RootBank(1-seat);
    public SourceOpeningBank RootBank(int seat)=>_body.RootBank(seat);
    public SourceOpeningActorBody BodyState(int id)=>_body.BodyState(id);
    public IReadOnlyList<SourceOrderedActor> CreateFromRoot(int id,SourceOpeningRootBoundary facts){Need(!facts.Hitpause||PaymentLinked,"Unproved paused creator program.");return _body.CreateFromRoot(id,facts);}
    public void CompleteRoot(int id,SourceOpeningBank bank)
    {
        Need(_persistent==null,"External standing output is forbidden in persistent source session.");
        if(_negative1.TryGetValue(id,out var prior)){
            Need(prior.State==0&&_negative1Consumed.Add(id)&&bank.Vars.SequenceEqual(prior.Bank.Vars)&&bank.Floats.SequenceEqual(prior.Bank.Floats),"Unproved external public standing body bank.");
            bank=prior.Bank;
        }
        _body.CompleteRoot(id,bank);
    }
    public SourceOpeningNegativeOneReceipt RunNegative1(int id,SourceOpeningRootNegativeOneProgram program,SourceOpeningNegativeOneFacts facts)
    {
        Need(_executing&&!_negative1.ContainsKey(id)&&SourceOpeningRootNegativeOneProgram.OpeningFingerprint==_opening.Fingerprint,"Foreign or duplicate root -1 program.");
        if(PersistentInput(id,facts.State,facts.Time,facts.Anim,facts.Ctrl) is {} cursor){
            var elem=_persistent!.Elements(cursor);
            Need(facts.AnimTime==cursor.AnimTime&&SameElements(facts.Elem,elem),"Observed -1 AIR differs from persistent cursor.");
            facts=facts with {State=cursor.State,Time=cursor.Time,Anim=cursor.Anim,AnimTime=cursor.AnimTime,Elem=elem,Ctrl=cursor.Ctrl};
        }
        if(Shared){var peer=Peer(facts.Seat);var bank=PeerBank(facts.Seat);Need(facts.Peer.State==peer.State&&facts.Peer.Time==peer.Time&&facts.Peer.Var24==bank.Vars[24]&&facts.Peer.Author=="ikaruga","Observed -1 peer differs from owned mirror.");facts=facts with {Seed=Seed(facts.Seed),Peer=facts.Peer with {State=peer.State,Time=peer.Time,Var24=bank.Vars[24]}};}
        var r=program.Run(this,id,facts);
        _persistent?.CommitSeed(r.Seed);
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
        if(PersistentInput(id,facts.State,facts.Time,facts.Anim,facts.Ctrl) is {} cursor){
            Need(facts.Air==cursor.Air,"Observed positive AIR differs from persistent cursor.");
            facts=facts with {State=cursor.State,Time=cursor.Time,Anim=cursor.Anim,Air=cursor.Air,Ctrl=cursor.Ctrl};
        }
        Need(Shared||facts.PeerName=="Zero"&&facts.PeerAuthor=="TightRiam","Unproved external peer positive domain.");
        if(Shared){var bank=PeerBank(actor.Seat);Need(facts.PeerName=="Terry Bogard"&&facts.PeerAuthor=="ikaruga"&&facts.Peer24==bank.Vars[24],"Observed positive peer differs from owned mirror.");facts=facts with {Seed=Seed(facts.Seed),Peer24=bank.Vars[24]};}
        var result=program.Run(facts);
        _persistent?.CommitSeed(result.After.Seed);
        return result;
    }
    public SourceOpeningPositiveReceipt RunPositive(int id,SourceOpeningRootPositiveProgram program,SourceOpeningPositiveFacts facts)
    {
        var result=EvaluatePositive(id,program,facts);
        if(_persistent!=null){
            Need(!result.PublicStateBoundary,"Persistent root transfer must execute authored standing.");
            var a=result.After;_persistent.Complete(id,a.State,a.Time,a.Anim,a.Air,program.AnimTime(a.Anim,a.Air),a.Ctrl,Intro(result));
        }
        _body.CompleteRootPositive(id,result.After.Bank);return result;
    }
    private static bool SameBank(SourceOpeningBank a,SourceOpeningBank b)=>a.Vars.SequenceEqual(b.Vars)&&a.Floats.SequenceEqual(b.Floats);
    public SourceOpeningStandingReceipt RunStanding(int id,SourceOpeningAuthoredStandingProgram program,SourceOpeningStandingFacts facts)
    {
        Need(_executing&&_negative1.TryGetValue(id,out var prior)&&prior.State==0&&_negative1Consumed.Add(id),"Missing computed root -1 standing phase.");
        prior=_negative1[id];
        Need(facts.Id==id&&facts.Seat==Queue.Current(id).Seat&&SameBank(facts.Bank,prior.Bank)&&facts.State==prior.State&&facts.Time==prior.Time&&facts.Anim==prior.Anim&&facts.Air==prior.Air&&facts.AnimTime==prior.AnimTime&&facts.Ctrl==prior.Ctrl&&facts.Seed==prior.Seed,
            "Unproved direct standing source boundary.");
        var result=program.Run(facts with {Bank=prior.Bank,Air=prior.Air,AnimTime=prior.AnimTime,Seed=prior.Seed},_persistent?.Walk);
        _persistent?.Complete(id,result.State,result.Time,result.Anim,result.Air,result.AnimTime,result.Ctrl,false);
        _body.CompleteRootPositive(id,result.Bank);return result;
    }
    public SourceOpeningStandingTransferReceipt RunPositiveThenStanding(int id,SourceOpeningRootPositiveProgram positive,SourceOpeningPositiveFacts positiveFacts,SourceOpeningAuthoredStandingProgram stand,SourceOpeningStandingFacts facts)
    {
        var pos=EvaluatePositive(id,positive,positiveFacts);var prior=pos.After;
        Need(pos.PublicStateBoundary&&prior.State==0&&facts.Id==id&&facts.Seat==Queue.Current(id).Seat&&SameBank(facts.Bank,prior.Bank)&&facts.State==prior.State&&facts.Time==prior.Time&&facts.Anim==prior.Anim&&facts.Air==prior.Air&&facts.AnimTime==positive.AnimTime(prior.Anim,prior.Air)&&facts.Ctrl==prior.Ctrl&&facts.Seed==prior.Seed&&facts.Vx==prior.Vx&&facts.Vy==prior.Vy,
            "Unproved same-pass authored standing transfer.");
        var result=stand.Run(facts with {Bank=prior.Bank,Air=prior.Air,AnimTime=positive.AnimTime(prior.Anim,prior.Air),Seed=prior.Seed});
        _persistent?.Complete(id,result.State,result.Time,result.Anim,result.Air,result.AnimTime,result.Ctrl,Intro(pos));
        _body.CompleteRootPositive(id,result.Bank);return new(pos,result);
    }
    // The bounded real graph host builds the authored standing operands from
    // the one computed transfer. No preview or second source RNG evaluation.
    internal (SourceOpeningPositiveReceipt Positive,SourceOpeningStandingReceipt? Standing) RunPositiveGraph(
        int id,SourceOpeningRootPositiveProgram positive,SourceOpeningPositiveFacts facts,SourceOpeningAuthoredStandingProgram stand,
        Func<SourceOpeningPositiveTransfer,SourceOpeningStandingFacts> standingFacts)
    {
        Need(Shared&&_persistent!.Running,"Only the owned mirror graph can select a computed standing transfer.");
        var pos=EvaluatePositive(id,positive,facts);var a=pos.After;
        SourceOpeningStandingReceipt? result=null;
        if(pos.PublicStateBoundary){
            var f=standingFacts(a);
            Need(a.State==0&&f.Id==id&&f.Seat==Queue.Current(id).Seat&&SameBank(f.Bank,a.Bank)&&f.State==a.State&&f.Time==a.Time&&f.Anim==a.Anim&&f.Air==a.Air&&f.AnimTime==positive.AnimTime(a.Anim,a.Air)&&f.Ctrl==a.Ctrl&&f.Seed==a.Seed&&f.Vx==a.Vx&&f.Vy==a.Vy,"Unproved graph standing transfer.");
            result=stand.Run(f);
            _persistent!.Complete(id,result.State,result.Time,result.Anim,result.Air,result.AnimTime,result.Ctrl,Intro(pos));
            _body.CompleteRootPositive(id,result.Bank);
        }else{
            _persistent!.Complete(id,a.State,a.Time,a.Anim,a.Air,positive.AnimTime(a.Anim,a.Air),a.Ctrl,Intro(pos));
            _body.CompleteRootPositive(id,a.Bank);
        }
        return (pos,result);
    }
    internal SourceOpeningWalkReceipt RunWalk(int id,SourceOpeningGroundMotion motion,int facing,int phase)
    {
        Need(_executing&&WalkLinked&&_negative1.TryGetValue(id,out var prior)&&prior.State==20&&_negative1Consumed.Add(id),"Unproved owned walk source boundary.");
        var c=_persistent!.Current(id);var body=_persistent.Walk!.Run(c,_negative1[id].Bank,NamedForCurrent(id),motion,facing,phase);
        var b=body.Body;_persistent.Complete(id,b.State,b.Time,b.Anim,b.Air,b.AnimTime,b.Ctrl,false);
        _body.CompleteRootPositive(id,_negative1[id].Bank);return body;
    }
    internal (SourceOpeningNormalReceipt Normal,SourceOpeningStandingReceipt? Standing) RunNormal(int id,SourceOpeningNormalState state,string peerMove,float distance,
        Func<SourceOpeningBank,SourceOpeningOwnedCursor,int,SourceOpeningStandingFacts> standFacts,SourceOpeningContactProgram? contact=null,bool hitpause=false,bool alreadyPaid=false,int moveContact=0,int facing=1)
    {
        Need(_executing&&NormalLinked&&(!alreadyPaid||FreezeLinked&&(hitpause||ThawLinked))&&_negative1.TryGetValue(id,out var prior)&&OwnsNormal(prior.State)&&_negative1Consumed.Add(id),"Unproved owned normal source boundary.");
        var a=Queue.Current(id);var c=_persistent!.Current(id);var configs=Queue.LiveHelpers(a.Seat,40000);Need(configs.Length==1,"Unproved normal config authority.");
        int config0=BodyState(configs[0].Id).Vars[0];string move=a.Move==SourceOrderedActorQueue.Attack?"A":"I";
        var n=_persistent.Normal!.Run(c,_negative1[id],state,config0,peerMove,distance,move,contact,hitpause,alreadyPaid,moveContact,RecoveryLinked,ContinuationLinked,facing);
        _persistent.CommitSeed(n.Seed);SourceOpeningStandingReceipt? st=null;var b=n.Body;
        Queue.SetExternalSchedule(id,n.Move=="A"?SourceOrderedActorQueue.Attack:SourceOrderedActorQueue.Idle);
        if(n.Returned){st=_persistent.StandingForNormal(standFacts(n.Bank,b,n.Seed));_persistent.Complete(id,st.State,st.Time,st.Anim,st.Air,st.AnimTime,st.Ctrl,false);_body.CompleteRootPositive(id,st.Bank);}
        else{_persistent.Complete(id,b.State,b.Time,b.Anim,b.Air,b.AnimTime,b.Ctrl,false,hitpause);_body.CompleteRootPositive(id,n.Bank);}
        return (n,st);
    }
    internal void RunReceiver(int id,SourceOpeningContactPending hit,int facing,int peerFacing)
    {
        Need(_executing&&_payment!=null&&(!hit.Paid||FreezeLinked)&&_negative1.TryGetValue(id,out var prior)&&prior.State==5000&&_negative1Consumed.Add(id),"Unproved receiver action");
        var b=_payment!.RunReceiver(_persistent!.Current(id),_negative1[id],hit,facing,peerFacing,ThawLinked);
        _persistent.Complete(id,b.State,b.Time,b.Anim,b.Air,b.AnimTime,b.Ctrl,false);_body.CompleteRootPositive(id,_negative1[id].Bank);
    }
    internal (SourceOpeningRecoveryReceipt Recovery,SourceOpeningStandingReceipt? Standing) RunGroundRecovery(int id,SourceOpeningContactPending hit,SourceOpeningGroundMotion motion,int facing,int? dust,
        Func<SourceOpeningBank,SourceOpeningOwnedCursor,int,SourceOpeningStandingFacts> standFacts)
    {
        Need(_executing&&RecoveryLinked&&_recovery!=null&&_payment!=null&&_negative1.TryGetValue(id,out var prior)&&prior.State is 5000 or 5001&&_negative1Consumed.Add(id),"Unproved receiver recovery action");
        var n=_negative1[id];var c=_persistent!.Current(id);
        if(c.State==5000)c=_payment!.BeginGroundRecovery(c,n.Bank,hit,facing,-facing);
        var result=_recovery!.Run(c,motion,hit,facing,5000,dust,n.Seed);
        _persistent.CommitSeed(result.Seed);
        if(result.Returned){
            var st=_persistent.StandingForNormal(standFacts(n.Bank,result.Body,result.Seed));
            Queue.SetExternalSchedule(id,SourceOrderedActorQueue.Idle);
            _persistent.Complete(id,st.State,st.Time,st.Anim,st.Air,st.AnimTime,st.Ctrl,false);
            _body.CompleteRootPositive(id,st.Bank);return(result,st);
        }
        var b=result.Body;_persistent.Complete(id,b.State,b.Time,b.Anim,b.Air,b.AnimTime,b.Ctrl,false);
        _body.CompleteRootPositive(id,n.Bank);return(result,null);
    }
    internal void FinishWalkBindings(IReadOnlyDictionary<int,float> positions)
    {
        Need(!_executing&&WalkLinked,"Unproved binding commit phase.");
        _body.FinishWalkBindings(positions);
    }
    public SourceOpeningNegativeThreeReceipt RunNegative3(int id,SourceOpeningRootNegativeThreeProgram program,SourceOpeningNegativeThreeFacts facts)
    {
        Need(_executing&&SourceOpeningRootNegativeThreeProgram.OpeningFingerprint==_opening.Fingerprint,"Foreign root -3 program.");
        var actor=Queue.Current(id);
        Need(actor.Slot==0&&Queue.OwnsSource(actor.Seat)&&facts.Id==id&&facts.Seat==actor.Seat&&facts.Bank.Vars[59]==actor.Var59&&!_negative3.ContainsKey(id),"Invalid or duplicate root -3 pass.");
        if(PersistentInput(id,facts.State,facts.Time,facts.Anim,facts.Ctrl) is {} cursor){
            var bank=RootBank(actor.Seat);
            Need(SameBank(facts.Bank,bank),"Observed pre -3 root bank differs from prior committed source/helper result.");
            facts=facts with {Bank=bank,State=cursor.State,Time=cursor.Time,Anim=cursor.Anim,Ctrl=cursor.Ctrl};
        }
        Need(Shared||facts.PeerAuthor=="TightRiam"&&facts.PeerMarker78441==null,"Unproved external peer -3 domain.");
        if(Shared){var peer=Peer(facts.Seat);Need(facts.PeerAuthor=="ikaruga"&&facts.PeerState==peer.State&&facts.P2State==peer.State,"Observed -3 peer differs from owned mirror.");facts=facts with {Seed=Seed(facts.Seed),PeerState=peer.State,P2State=peer.State};}
        var result=program.Run(facts,WalkLinked,NormalLinked,PaymentLinked,ThawLinked,RecoveryLinked,NearNormalLinked,KickNormalLinked,FarKickLinked,HeavyLinked,NearHeavyKickLinked,FarHeavyKickLinked,NearHeavyPunchFirstLinked);
        _persistent?.CommitSeed(result.Seed);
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
        if(PersistentInput(id,facts.State,facts.Time,facts.Anim,facts.Ctrl) is {} cursor){
            var elem=_persistent!.Elements(cursor);
            Need(facts.AnimTime==cursor.AnimTime&&SameElements(facts.Elem,elem),"Observed -2 AIR differs from persistent cursor.");
            facts=facts with {State=cursor.State,Time=cursor.Time,Anim=cursor.Anim,AnimTime=cursor.AnimTime,Elem=elem,Ctrl=cursor.Ctrl};
        }
        Need(Shared||facts.Peer.Name=="Zero"&&facts.Peer.Author=="TightRiam"&&facts.Peer.OwnedBank==null,"Unproved external peer -2 domain.");
        if(Shared){var peer=Peer(facts.Boundary.Seat);var bank=PeerBank(facts.Boundary.Seat);var p=facts.Peer;
            Need(p.Name=="Terry Bogard"&&p.Author=="ikaruga"&&p.State==peer.State&&p.Time==peer.Time&&p.Ctrl==peer.Ctrl&&p.Var24==bank.Vars[24]&&p.Hide==bank.Vars[37]&&p.Var43==bank.Vars[43]&&p.Float21==bank.Floats[21]&&p.Float35==bank.Floats[35]&&p.OwnedBank!=null&&SameBank(p.OwnedBank,bank),"Observed -2 peer differs from owned mirror.");
            facts=facts with {Seed=Seed(facts.Seed),Peer=p with {State=peer.State,Time=peer.Time,Ctrl=peer.Ctrl,Var24=bank.Vars[24],Hide=bank.Vars[37],Var43=bank.Vars[43],Float21=bank.Floats[21],Float35=bank.Floats[35],OwnedBank=bank}};
        }
        var result=program.Run(this,id,facts);
        if(_opening.WinObserver!=null)foreach(var child in result.Created.Where(x=>x.Source is 8100 or 7530))_body.RegisterWinObserver(child,facts.Boundary);
        _persistent?.CommitSeed(result.Seed);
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
        if(Shared){var root=_persistent!.AtAction(actor.Seat);var peer=Peer(actor.Seat);Need(facts.RootState==root.State&&facts.PeerState==peer.State&&facts.PeerTime==peer.Time,"Observed linked helper root/peer differs from owned mirror.");facts=facts with {RootState=root.State,PeerState=peer.State,PeerTime=peer.Time};}
        return _body.RunBody(id,facts with {Commands=NamedForCurrent(id).Where(names.Contains).ToArray()});
    }
    public SourceOrderedDetectorResult DetectorBody(int id,int phase)
    {
        var a=Queue.Current(id);
        Need(a.Source==30000&&!_detectors.Contains(id),"Foreign or duplicate physical detector.");
        var names=NamedForCurrent(id).Where(n=>n is "a" or "b" or "c" or "x" or "y" or "z" or "start" or "AI" or "/command" or "F" or "B" or "U" or "D").ToArray();
        var result=Queue.DetectorBody(id,phase,names);
        _detectors.Add(id);return result;
    }
    public SourceOrderedFrameReceipt Execute(IReadOnlyDictionary<int,SourceOpeningPhysicalSample> levels,Action<SourceOrderedOpeningInputSession,SourceOrderedActor> action)
        =>ExecuteCore(levels,action,null).Queue;
    public SourceOpeningPersistentFrameReceipt ExecutePersistent(IReadOnlyDictionary<int,SourceOpeningPhysicalSample> levels,SourceOpeningPersistentRoundInput round,Action<SourceOrderedOpeningInputSession,SourceOrderedActor> action)
        =>ExecuteCore(levels,action,round).Clock??throw new ArgumentException("Missing owned persistent clock result.");
    private (SourceOrderedFrameReceipt Queue,SourceOpeningPersistentFrameReceipt? Clock) ExecuteCore(IReadOnlyDictionary<int,SourceOpeningPhysicalSample> levels,Action<SourceOrderedOpeningInputSession,SourceOrderedActor> action,SourceOpeningPersistentRoundInput? round)
    {
        Need((_persistent==null)==(round==null),"Persistent session requires its round input.");
        ArgumentNullException.ThrowIfNull(action);ArgumentNullException.ThrowIfNull(levels);
        Need(!_executing&&levels.Keys.ToHashSet().SetEquals(Queue.Capture().SourceSeats),"Missing or foreign physical owner.");
        var before=Capture();
        try{
            _executing=true;_levels=levels.ToDictionary(x=>x.Key,x=>x.Value);_detectors.Clear();_negative3.Clear();_negative3Consumed.Clear();_negative1.Clear();_negative1Consumed.Clear();
            if(round!=null)_persistent!.Begin(round);
            foreach(var (id,actor) in _inputs.ToArray()){
                var a=Queue.Actor(id);var owner=_levels[a.Seat];
                int facing=a.Slot==0?owner.Facing:a.Source==30000?actor.Facing:_body.BodyState(id).Facing;
                _inputs[id]=actor with {Facing=facing,State=_clock.Sample(actor.State,owner with {Facing=facing})};
            }
            _persistent?.PrepareWalk(_levels!);
            var r=_body.Execute((_,a)=>action(this,a));
            Need(r.BeforePrune.Where(a=>a.Source==30000&&Queue.OwnsSource(a.Seat)).All(a=>_detectors.Contains(a.Id)),
                "Detector was not dispatched with its owned physical clock.");
            Need(_negative3.Keys.ToHashSet().SetEquals(_negative3Consumed),"Unconsumed source -3 result.");
            Need(_negative1.Keys.ToHashSet().SetEquals(_negative1Consumed),"Unconsumed source -1 result.");
            var live=Queue.Actors.Where(a=>Queue.OwnsSource(a.Seat)&&Linked(a)).Select(a=>a.Id).ToHashSet();
            foreach(int id in _inputs.Keys.Where(i=>!live.Contains(i)).ToArray())_inputs.Remove(id);
            Need(_inputs.Keys.ToHashSet().SetEquals(live),"Linked keyctrl actor skipped physical command dispatch.");
            var clock=_persistent?.Finish(r);
            _executing=false;
            return (r,clock);
        }catch{
            _executing=false;Restore(before);throw;
        }finally{_detectors.Clear();_negative3.Clear();_negative3Consumed.Clear();_negative1.Clear();_negative1Consumed.Clear();_levels=null;}
    }
    public SourceOpeningInputSnapshot Capture()
    {
        if(_executing)throw new InvalidOperationException("Cannot capture a running physical session.");
        return new(_clock.Fingerprint,_body.Capture(),_inputs.Values.OrderBy(s=>s.ActorId).Select(Copy).ToArray(),_persistent?.Capture());
    }
    public void Restore(SourceOpeningInputSnapshot snap)
    {
        if(_executing)throw new InvalidOperationException("Cannot restore a running physical session.");
        ArgumentNullException.ThrowIfNull(snap);
        Need(snap.Session is not null&&snap.Inputs is not null&&snap.Inputs.All(x=>x is not null&&x.State is not null),"Malformed physical session checkpoint.");
        var q=snap.Session!.Queue;
        Need((_persistent==null)==(snap.Persistent==null),"Foreign persistent session checkpoint.");
        if(snap.Persistent!=null)_persistent!.Validate(snap.Persistent,q);
        var live=q.Actors.Where(a=>q.SourceSeats.Contains(a.Seat)&&Linked(a)).ToDictionary(a=>a.Id);
        Need(snap.Program==_clock.Fingerprint&&snap.Inputs!.Select(s=>s.ActorId).SequenceEqual(live.Keys.Order())&&
            snap.Inputs.All(s=>s.FirstSampleTick>=0&&s.FirstSampleTick<=q.Tick&&s.State.Samples==q.Tick-s.FirstSampleTick&&
                s.State.Seat==live[s.ActorId].Seat&&(s.Facing is 1 or -1||q.Tick==0&&live[s.ActorId].Slot==0&&s.Facing==0)&&
                (live[s.ActorId].Slot!=0?s.FirstSampleTick>0:s.FirstSampleTick==0)&&
                (live[s.ActorId].Source is not(7600 or 99999 or 8100)||snap.Session.Bodies.Any(b=>b.Id==s.ActorId&&b.Time==s.State.Samples+1))),"Foreign or stale physical actor checkpoint.");
        foreach(var s in snap.Inputs)_clock.Validate(s.State);
        var next=snap.Inputs.ToDictionary(s=>s.ActorId,Copy);
        _body.Restore(snap.Session);_inputs=next;
        if(snap.Persistent!=null)_persistent!.Restore(snap.Persistent);
    }
}
