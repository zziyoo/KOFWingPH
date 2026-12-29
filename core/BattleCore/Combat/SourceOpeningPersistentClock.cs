using System.Diagnostics.CodeAnalysis;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningOwnedCursor(int Id,int Seat,int State,int Time,int Anim,int Air,int AnimTime,bool Ctrl);
public sealed record SourceOpeningPersistentSnapshot(string Program,int Tick,int Intro,int CtrlTime,int InitialIntro,bool OwnedIntro,SourceOpeningOwnedCursor[] Roots,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? InitialSeed=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? Seed=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Walk=null,[property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Normal=null);
public sealed record SourceOpeningPersistentRoundInput(SourceOpeningRoundFacts Observed,bool PeerIntro);
public sealed record SourceOpeningPersistentFrameReceipt(SourceOrderedFrameReceipt Queue,SourceOpeningRoundReceipt Round,SourceOpeningOwnedCursor[] AfterAction,SourceOpeningOwnedCursor[] AfterAnimation,bool OwnedIntro);

/// <summary>Quiet source-owned round countdown and root state/AIR cursor.
/// The source result, not the next observation, drives state and clock.
/// The peer Intro assertion and screen gate remain explicit external inputs.
/// Other world/physics and global shared RNG domains are not claimed here.</summary>
public sealed class SourceOpeningPersistentClock
{
    private readonly SourceOpeningRootPositiveProgram _positive;
    private readonly SourceOpeningAuthoredStandingProgram _standing;
    private readonly SourceOpeningWalkProgram? _walk;
    private readonly SourceOpeningNormalProgram? _normal;
    private readonly SourceOpeningContactProgram? _payment;
    private readonly bool _freeze;
    private readonly bool _thaw;
    private readonly SourceOpeningRecoveryProgram? _recovery;
    private readonly HashSet<int> _frozen=new();
    private readonly int _ctrlTime,_initialIntro;
    private readonly Dictionary<int,SourceOpeningOwnedCursor> _roots;
    private readonly Dictionary<int,SourceOpeningOwnedCursor> _bodies=new();
    private SourceOpeningRoundReceipt? _round;
    private int _intro,_tick;
    private readonly int? _initialSeed;
    private int? _seed;
    private bool _ownedIntro,_nextOwnedIntro;
    private static void Need([DoesNotReturnIf(false)]bool ok,string why)=>SourceOrderedActorQueue.Require(ok,why);
    public const string ProgramFingerprint="opening-persistent-owned-clock-v1:"+SourceOpeningRootPositiveProgram.Fingerprint+":"+SourceOpeningAuthoredStandingProgram.Fingerprint;
    public SourceOpeningPersistentClock(SourceOpeningRootPositiveProgram positive,SourceOpeningAuthoredStandingProgram standing,SourceOrderedActorQueue queue,int initialIntro,int ctrlTime,int? sharedSeed=null,SourceOpeningWalkProgram? walk=null,SourceOpeningNormalProgram? normal=null,SourceOpeningContactProgram? payment=null,bool freeze=false,bool thaw=false,SourceOpeningRecoveryProgram? recovery=null)
    {
        ArgumentNullException.ThrowIfNull(positive);ArgumentNullException.ThrowIfNull(standing);
        Need(queue.Tick==0&&initialIntro>ctrlTime&&ctrlTime>0,"Unproved initial opening clock.");
        _positive=positive;_standing=standing;_walk=walk;_normal=normal;_payment=payment;_freeze=freeze;_thaw=thaw;_recovery=recovery;Need(recovery==null||thaw,"Missing source recovery binding.");Need(!thaw||freeze,"Missing source thaw receiver.");Need(!freeze||payment!=null,"Missing source freeze receiver.");_intro=_initialIntro=initialIntro;_ctrlTime=ctrlTime;
        _roots=queue.Actors.Where(a=>a.Slot==0&&queue.OwnsSource(a.Seat)).ToDictionary(a=>a.Id,a=>new SourceOpeningOwnedCursor(a.Id,a.Seat,5900,0,0,0,standing.AnimTime(0,0),false));
        Need(_roots.Count==1&&sharedSeed==null||_roots.Count==2&&sharedSeed is >0 and <int.MaxValue,"Unproved source-owned root/RNG configuration.");
        _initialSeed=_seed=sharedSeed;
    }
    bool IsStandingAir(int anim)=>anim is 0 or 1 or 5;
    int AnimTime(int anim,int air)=>_recovery?.OwnsHeldAir(anim)==true?_recovery.AnimTime(anim,air):_payment?.OwnsReceiverAir(anim)==true?_payment.ReceiverAnimTime(anim,air):_normal?.OwnsAir(anim)==true?_normal.AnimTimeFor(anim,air):_walk?.OwnsAir(anim)==true?_walk.AnimTime(anim,air):IsStandingAir(anim)?_standing.AnimTime(anim,air):_positive.AnimTime(anim,air);
    int AdvanceAir(int anim,int air)=>_recovery?.OwnsHeldAir(anim)==true?checked(air+1):_payment?.OwnsReceiverAir(anim)==true?checked(air+1):_normal?.OwnsAir(anim)==true?_normal.AdvanceAirFor(anim,air):_walk?.OwnsAir(anim)==true?_walk.AdvanceAir(anim,air):IsStandingAir(anim)?_standing.AdvanceAir(anim,air):_positive.AdvanceAir(anim,air);
    public IReadOnlyDictionary<int,int> Elements(SourceOpeningOwnedCursor c)
    {
        if(_recovery?.OwnsHeldAir(c.Anim)==true)return _recovery.Elements(c.Anim,c.Air);
        if(_freeze&&_payment?.OwnsReceiverAir(c.Anim)==true)return _payment.ReceiverElements(c.Anim,c.Air);
        int count=_normal?.OwnsAir(c.Anim)==true?_normal.CountFor(c.Anim):_walk?.OwnsAir(c.Anim)==true?_walk.Count(c.Anim):IsStandingAir(c.Anim)?_standing.ElementCount(c.Anim):_positive.ElementCount(c.Anim);
        return Enumerable.Range(1,count).ToDictionary(i=>i,i=>_normal?.OwnsAir(c.Anim)==true?_normal.ElemTimeFor(c.Anim,c.Air,i):_walk?.OwnsAir(c.Anim)==true?_walk.ElemTime(c.Anim,c.Air,i):IsStandingAir(c.Anim)?_standing.ElemTime(c.Anim,c.Air,i):_positive.ElemTime(c.Anim,c.Air,i));
    }
    public SourceOpeningOwnedCursor Current(int id)=>_roots.TryGetValue(id,out var c)?c:throw new ArgumentException("Foreign source-owned clock actor.");
    internal SourceOpeningWalkProgram? Walk=>_walk;
    internal SourceOpeningNormalProgram? Normal=>_normal;
    internal SourceOpeningStandingReceipt StandingForNormal(SourceOpeningStandingFacts f)=>_standing.Run(f,_walk,_normal,_recovery);
    internal void PrepareWalk(IReadOnlyDictionary<int,SourceOpeningPhysicalSample> levels){
        if(_walk==null)return;Need(Running&&Shared,"Unproved prepare walk phase.");
        foreach(var c in _roots.Values.ToArray()){var level=levels[c.Seat];if(_normal!=null&&(level.Held==NewKOF.BattleCore.Input.InputBits.LightPunch||_normal.KickLightLinked&&level.Held==NewKOF.BattleCore.Input.InputBits.LightKick||_normal.HeavyLinked&&level.Held==NewKOF.BattleCore.Input.InputBits.HeavyPunch||_normal.NearHeavyKickLinked&&level.Held==NewKOF.BattleCore.Input.InputBits.HeavyKick))level=level with{Held=NewKOF.BattleCore.Input.InputBits.None};_roots[c.Id]=_walk.Prepare(c,level);}
    }
    public bool Shared=>_initialSeed!=null;
    public int RequireSeed(int observed){if(Shared)Need(_seed==observed,"Observed source RNG differs from owned shared seed.");return _seed??observed;}
    public void CommitSeed(int seed){if(Shared){Need(seed>0&&seed<int.MaxValue,"Invalid shared source seed.");_seed=seed;}}
    public SourceOpeningOwnedCursor AtAction(int seat){var c=_roots.Values.Single(c=>c.Seat==seat);return _bodies.TryGetValue(c.Id,out var result)?result with {Time=checked(result.Time+(_frozen.Contains(c.Id)?0:1))}:c;}
    public SourceOpeningOwnedCursor Peer(int seat)=>AtAction(1-seat);
    public SourceOpeningRoundReceipt Begin(SourceOpeningPersistentRoundInput input)
    {
        Need(_round==null&&_bodies.Count==0,"Opening clock already running.");
        Need(!Shared||!input.PeerIntro,"Dual owned roots cannot accept external Intro.");
        var f=input.Observed;bool flag=_ownedIntro||input.PeerIntro;
        Need(f.Intro==_intro&&f.CtrlTime==_ctrlTime&&f.IntroAsserted==flag,"Observed host intro boundary differs from persistent clock.");
        var roots=f.Roots.Select(r=>{
            if(!_roots.TryGetValue(r.Id,out var c))return r;
            Need(r.Seat==c.Seat&&r.State==c.State&&r.Time==c.Time&&r.Anim==c.Anim&&r.Ctrl==c.Ctrl,"Observed root differs from owned clock before round.");
            return r with {State=c.State,Time=c.Time,Anim=c.Anim,Ctrl=c.Ctrl};
        }).ToArray();
        Need(_roots.Keys.All(id=>roots.Count(r=>r.Id==id)==1),"Missing owned round root.");
        var round=SourceOpeningRoundClock.Run(f with {Intro=_intro,CtrlTime=_ctrlTime,IntroAsserted=flag,Roots=roots});
        foreach(var r in round.Roots)if(_roots.TryGetValue(r.Id,out var c)){
            Need(r.State==c.State&&r.Time==c.Time&&r.Anim==c.Anim,"Unproved global root transition.");
            _roots[r.Id]=c with {Ctrl=r.Ctrl};
        }
        _round=round;_nextOwnedIntro=false;return round;
    }
    public void Complete(int id,int state,int time,int anim,int air,int animTime,bool ctrl,bool intro,bool frozen=false)
    {
        Need(_round!=null&&_roots.TryGetValue(id,out var current)&&!_bodies.ContainsKey(id),"Unproved or duplicate owned source result.");
        var c=_roots[id];
        Need(animTime==AnimTime(anim,air)&&time>=0&&(state is 0 or 190 or 191 or 192 or 193||_walk!=null&&state==20&&ctrl||_normal?.OwnsState(state)==true&&!ctrl||_payment!=null&&state==5000&&!ctrl||_recovery!=null&&state==5001&&!ctrl)&&(ctrl==c.Ctrl||_normal!=null&&(_normal.OwnsState(state)||_normal.OwnsState(c.State)&&state==0)||_recovery!=null&&c.State==5001&&state==0),"Unproved source body clock result.");
        if(frozen){Need(_payment!=null&&_normal?.OwnsState(state)==true&&c==new SourceOpeningOwnedCursor(id,c.Seat,state,time,anim,air,animTime,ctrl),"Unproved frozen root");_frozen.Add(id);}
        _bodies.Add(id,new(id,c.Seat,state,time,anim,air,animTime,ctrl));
        _nextOwnedIntro|=intro;
    }
    public SourceOpeningPersistentFrameReceipt Finish(SourceOrderedFrameReceipt queue)
    {
        Need(_round!=null&&_roots.Keys.ToHashSet().SetEquals(_bodies.Keys)&&queue.Tick==_tick,"Incomplete source-owned frame.");
        var action=_bodies.Values.OrderBy(x=>x.Id).Select(x=>x with {Time=checked(x.Time+(_frozen.Contains(x.Id)?0:1))}).ToArray();
        var advanced=action.Select(x=>{int air=_frozen.Contains(x.Id)?x.Air:AdvanceAir(x.Anim,x.Air);return x with {Air=air,AnimTime=AnimTime(x.Anim,air)};}).ToArray();
        foreach(var c in advanced)_roots[c.Id]=c;
        var round=_round!;_intro=round.Intro;_ownedIntro=_nextOwnedIntro;_tick++;
        _round=null;_bodies.Clear();_frozen.Clear();_nextOwnedIntro=false;
        return new(queue,round,action,advanced,_ownedIntro);
    }
    public bool Running=>_round!=null;
    public SourceOpeningPersistentSnapshot Capture(){
        Need(_round==null&&_bodies.Count==0,"Cannot capture running root clock.");
        return new(ProgramFingerprint,_tick,_intro,_ctrlTime,_initialIntro,_ownedIntro,_roots.Values.OrderBy(x=>x.Id).ToArray(),_initialSeed,_seed,_walk==null?null:SourceOpeningWalkProgram.Fingerprint,_normal==null?null:SourceOpeningNormalProgram.Fingerprint);
    }
    public void Validate(SourceOpeningPersistentSnapshot snap,SourceOrderedQueueSnapshot queue)
    {
        Need(snap!=null&&snap.Program==ProgramFingerprint&&snap.Walk==(_walk==null?null:SourceOpeningWalkProgram.Fingerprint)&&snap.Normal==(_normal==null?null:SourceOpeningNormalProgram.Fingerprint)&&snap.Tick==queue.Tick&&snap.CtrlTime==_ctrlTime&&snap.InitialIntro==_initialIntro&&snap.Intro is >=0&&snap.Intro<=_initialIntro&&snap.Roots!=null&&snap.Roots.Select(x=>x.Id).SequenceEqual(_roots.Keys.Order()),"Foreign persistent root checkpoint.");
        Need(snap.InitialSeed==_initialSeed&&(_initialSeed==null?snap.Seed==null:snap.Seed is >0 and <int.MaxValue)&& (snap.Tick!=0||snap.Seed==_initialSeed),"Unproved shared seed checkpoint.");
        foreach(var c in snap.Roots){
            var actor=queue.Actors.SingleOrDefault(x=>x.Id==c.Id);
            Need(actor!=null&&actor.Slot==0&&actor.Seat==c.Seat&&queue.SourceSeats.Contains(c.Seat)&&(c.State is 5900 or 190 or 191 or 192 or 193 or 0||_walk!=null&&c.State==20||_normal?.OwnsState(c.State)==true||_payment!=null&&c.State==5000||_recovery!=null&&c.State==5001)&&c.Time>=0&&c.Time<=snap.Tick&&c.Air>=0&&c.Air<=snap.Tick&&c.AnimTime==AnimTime(c.Anim,c.Air)&&(!c.Ctrl||(c.State==0||_walk!=null&&c.State==20)&&snap.Intro==0),"Unproved owned root cursor checkpoint.");
            if(snap.Tick==0)Need(c.State==5900&&c.Time==0&&c.Anim==0&&c.Air==0&&!c.Ctrl&&snap.Intro==_initialIntro&&!snap.OwnedIntro,"Invalid initial root clock.");
            else {
                Need((c.Time>0||_payment!=null&&c.State==5000)&&c.Air>0&&c.Ctrl==(snap.Intro==0&&_normal?.OwnsState(c.State)!=true&&c.State!=5000&&c.State!=5001)&&c.State!=5900,"Unproved committed source clock.");
                Need(c.State switch{190=>snap.Tick==1&&c.Time==1&&c.Anim==0,191 or 192 or 193=>snap.Tick>=2&&c.Anim==c.State&&!c.Ctrl,0=>c.Anim is 0 or 1,20=>_walk!=null&&c.Anim is 20 or 21&&c.Ctrl,200 or 205 or 235 or 230 or 210 or 245 or 240 or 215=>_normal?.OwnsState(c.State)==true&&c.Anim==c.State&&!c.Ctrl&&c.Time==c.Air,5000=>_payment!=null&&!c.Ctrl&&(c.Time==0&&(c.Anim is 0 or 1||_normal?.NearHeavyPunchFullLinked==true&&c.Anim==5002&&c.Air==1)||c.Time>=1&&c.Time<=(_thaw?13:_freeze?11:1)&&_payment.OwnsReceiverAir(c.Anim)&&c.Air==1),5001=>_recovery!=null&&!c.Ctrl&&c.Time>=1&&c.Time<=(c.Anim is 5002 or 5007?18:10)&&(_payment?.OwnsReceiverAir(c.Anim)==true?c.Air==c.Time&&c.Time<=(c.Anim==5002?3:5):_recovery.OwnsHeldAir(c.Anim)&&c.Air==c.Time-(c.Anim==5007?3:5)),_=>false},"Unproved committed source state/AIR identity.");
                _=AdvanceAir(c.Anim,c.Air); // finite AIR cursor range check, no mutation
            }
        }
    }
    internal void Restore(SourceOpeningPersistentSnapshot snap){
        _round=null;_bodies.Clear();_frozen.Clear();_nextOwnedIntro=false;_tick=snap.Tick;_intro=snap.Intro;_ownedIntro=snap.OwnedIntro;_seed=snap.Seed;
        foreach(var c in snap.Roots)_roots[c.Id]=c;
    }
}
