using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceRootThrowPair
{
    // Explicit local session only. Neither the roster loader nor normal
    // BattleSimulation construction can select the experimental route.
    public static BattleSession OpenLive(bool hidden, int leftLife=1500, int rightLife=1500,
        BattleState? restore=null)
    {
        if (!hidden || !RootThrowRound.Allowed(leftLife,rightLife))
            throw new ArgumentException("Expected the hidden mirror and a verified life profile.");
        return OpenPair(leftLife,rightLife,null,restore);
    }

    public static BattleSession OpenContract(bool hidden, RootThrowContract contract, BattleState? restore=null)
    {
        if (!hidden) throw new ArgumentException("Only hidden root fixtures are supported.");
        ArgumentNullException.ThrowIfNull(contract);
        contract.Validate();
        return OpenPair(contract.LeftLife,contract.RightLife,contract,restore);
    }

    private static BattleSession OpenPair(int leftLife,int rightLife,RootThrowContract? contract,BattleState? restore)
    {
        var route=RootThrowRoute.Mirror;
        FighterDefinition Fighter(string id) => new(id,
            [new("orbit", [CommandDirection.Down, CommandDirection.DownBack, CommandDirection.Back], InputBits.LightPunch)],
            [new("capture", "orbit", route.Startup, 1, 5, throws: [
                new("touch", contract==null ? 48 : route.Range, techable:false, targetStates:ThrowTargetStates.Standing)])],
            movement:new MovementDefinition(FixedPoint.FromFraction(789,256), FixedPoint.FromFraction(789,256),
                3, 6, 9, 1, 2));
        var roster = contract==null ? new FightRoster(Fighter("Cobalt"),Fighter("Ember")) :
            new FightRoster(Fighter("audit-"+contract.Left),Fighter("audit-"+contract.Right));
        var pair = new SourceRootThrowPair(roster,"capture",route.Hit,1,hidden:true);
        var state = restore ?? new BattleState(0, [
            FighterState.Create(0,1500,-70,Facing.Right) with { Health=leftLife },
            FighterState.Create(1,1500,70,Facing.Left) with { Health=rightLife }
        ], BattleState.CurrentStateVersion) {
            RootThrow=new(leftLife,rightLife,0,null,null) {
                Ledger=contract==null ? null : new(contract)
            },
            SourceGameTimeBase=contract?.FirstGameTime ?? SourceRootThrowExecution.ClockOrigin
        };
        if (state.RootThrow is not {} profile || profile.Ledger?.Contract!=contract || profile.LeftLife != leftLife || profile.RightLife != rightLife)
            throw new ArgumentException("Wrong profile for live restore.");
        profile.Validate(state);
        return new BattleSession(state, simulation:new BattleSimulation(roster,pair,leftLife,rightLife,contract));
    }
}

public sealed record RootThrowRound(int LeftLife, int RightLife, int Captures, int? Issuer,
    SourceRootThrowExecution? Execution)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public RootThrowLedger? Ledger {get;init;}

    internal static bool Allowed(int left,int right) =>
        left==1500 && right is 1500 or 200 or 1 || right==1500 && left is 200 or 1;

    internal void Validate(BattleState s)
    {
        if (Ledger==null && (!Allowed(LeftLife,RightLife) || s.SourceGameTimeBase!=SourceRootThrowExecution.ClockOrigin) ||
            s.StateVersion!=BattleState.CurrentStateVersion || s.Frame>BattleEvent.MaxFrameForEventIds ||
            s.SourceOpening!=null || s.SourceRandom!=null || s.TargetAcquisitions!=null ||
            s.SourceObjects!=null || s.Projectiles.Count!=0 || s.NextProjectileId!=1 ||
            s.PendingThrow!=null || s.ThrowLock!=null || s.RoundTimerRemainingFrames!=null ||
            s.SuperPause.IsActive || s.ScriptedPause.IsActive || s.RoundOutro.IsActive ||
            s.Fighter(0).Id!=0 || s.Fighter(1).Id!=1 || s.Fighter(0).Facing!=Facing.Right ||
            s.Fighter(1).Facing!=Facing.Left || s.Fighters.Any(f=>f.MaxHealth!=1500) ||
            s.Fighters.Any(f=>f.RecognitionState.LastObservedFrame!=s.Frame-1) ||
            s.Fighter(0).PositionX < -295 || s.Fighter(1).PositionX > 295 ||
            s.Fighter(0).PositionX >= s.Fighter(1).PositionX ||
            Captures<0 || Ledger==null && Captures>2 || (Captures==0 ? Issuer!=null : Issuer is not (0 or 1)))
            throw new ArgumentException("Wrong live root domain.");

        SourceTargetRelations.Validate(s);
        int a=Issuer ?? 0, b=1-a;
        int prior;
        if (Ledger!=null)
            prior=Ledger.Validate(s,this);
        else
        {
            int starting = b==0 ? LeftLife : RightLife;
            if (Captures>0 && ((a==0 ? LeftLife : RightLife)!=1500 || Captures>1 && starting!=1500))
                throw new ArgumentException("Capture outside the measured life profile.");
            prior=starting;
            int completed=Captures-(Execution==null ? 0 : 1);
            for (int i=0; i<completed; i++)
            {
                prior -= RootLifePayment.Resolve(0,prior).Damage;
                if (prior==0) throw new ArgumentException("KO cannot resume.");
            }
            if (s.Fighter(a).Health!=(a==0 ? LeftLife : RightLife) ||
                s.Fighter(b).Health!=prior-(Execution?.Payment?.Damage ?? 0))
                throw new ArgumentException("Unaccounted life change.");
        }

        if (Execution is not { } e)
        {
            if (s.Round.IsFinished || s.SourceTargets!=null || s.SourceTargetedBy!=null ||
                s.SourceTargetRoundSerial!=null || s.SourceTargetSelection!=null ||
                s.Fighters.Any(f=>f.LogicState is FighterLogicState.Thrown or FighterLogicState.Knockdown
                    or FighterLogicState.Wakeup or FighterLogicState.AirHitstun))
                throw new ArgumentException("Missing live root execution.");
            return;
        }

        if (e.Grab is not {} g || Issuer!=g.Issuer || g.Life!=prior || s.SourceTargetRoundSerial!=1 ||
            s.SourceTargetSelection!=true || s.SourceTargets is not {} links || links.Count!=(e.Released ? 0 : 1) ||
            !e.Released && (links[0].HitId!=g.HitId || links[0].AcquiredFrame!=g.Frame ||
                links[0].AttackerSeat!=a || links[0].TargetSeat!=b) ||
            s.Fighter(b).LastThrowStartFrame!=g.Frame-RootThrowRoute.Mirror.Startup || g.Frame>=s.Frame || s.Frame-g.Frame>279 ||
            s.Round!=(e.StateNumber==5150 ? RoundState.ForOutcome(a==0 ? RoundOutcome.P1Win : RoundOutcome.P2Win) : RoundState.InProgress))
            throw new ArgumentException("Invalid acquisition, release or terminal round.");

        // Re-derive the bounded controller state for validation only. Restores
        // continue directly from both live fighters and the serialized phase.
        var expected=SourceRootThrowExecution.Start(g,Ledger?.Contract);
        for (int frame=g.Frame+1; frame<s.Frame; frame++) expected=expected.Tick(frame,Ledger?.Contract);
        if (e!=expected || e.StateNumber==0 || e.ProjectReceiver(s.Fighter(b))!=s.Fighter(b) ||
            e.ProjectIssuer(s.Fighter(a))!=s.Fighter(a))
            throw new ArgumentException("Inconsistent clocks, positions, library or payment.");
    }
}

public sealed partial class BattleSimulation
{
    private readonly SourceRootThrowPair? _livePair;
    private readonly int _leftLife, _rightLife;
    private readonly RootThrowContract? _contract;

    internal BattleSimulation(FightRoster roster, SourceRootThrowPair pair, int leftLife,int rightLife,RootThrowContract? contract)
        : this(roster,new StageDefinition(-295,295,0,30))
        => (_livePair,_leftLife,_rightLife,_contract)=(pair,leftLife,rightLife,contract);

    private BattleStepResult StepLive(BattleState s, FrameInput input)
    {
        if (s.Frame!=input.Frame || s.Round.IsFinished || s.RootThrow is not {} round ||
            round.Ledger?.Contract!=_contract || round.LeftLife!=_leftLife || round.RightLife!=_rightLife)
            throw new ArgumentException("Wrong session, frame or finished round.");
        round.Validate(s);
        if (round.Execution is {} current)
            return StepCaptured(s,input,round,current);

        // Actual command recognition, contact, immunity and ThrowHit all run
        // through the ordinary solver. Only a successful event can open a body.
        var step=_livePair!.Settle(StepOrdinary(s with { RootThrow=null, SourceGameTimeBase=null },input));
        var next=step.State;
        // Crouch release consumes the first back direction without walking.
        // The recognizer has already sampled the unmodified pad.
        for (int i=0;i<2;i++)
        {
            if (s.Fighter(i).LogicState!=FighterLogicState.Crouching ||
                input.ForPlayer(i)!=(i==0 ? InputBits.Left : InputBits.Right) ||
                next.Fighter(i).LogicState!=FighterLogicState.Standing) continue;
            var standing=next.Fighters.ToArray();
            standing[i]=standing[i] with { PositionX=s.Fighter(i).PositionX };
            next=new BattleState(next.Frame,standing,next.StateVersion);
        }
        if (next.SourceTargets is { Count: 1 } targets)
        {
            int a=targets[0].AttackerSeat;
            int b=1-a;
            var source=next.Fighter(a);
            var target=next.Fighter(b);
            if (s.Fighter(b).LogicState!=FighterLogicState.Standing ||
                target.LogicState!=FighterLogicState.Knockdown || target.LastThrowStartFrame!=s.Frame-RootThrowRoute.Mirror.Startup ||
                _contract==null && (source.Health!=1500 || round.Captures>=2 || round.Issuer!=null && round.Issuer!=a ||
                round.Captures==1 && target.Health!=1279))
                throw new NotSupportedException("Unobserved receiver, issuer or repeated contact.");

            var e=SourceRootThrowExecution.Start(new(s.Frame,a,targets[0].HitId!.Value,(int)source.Facing,
                source.PositionX,target.PositionX,target.Health),_contract);
            round=round with { Issuer=a, Captures=round.Captures+1, Execution=e, Ledger=round.Ledger?.Acquire(e.Grab) };
            next=Project(next.Frame,next.Fighters.ToArray(),next,round,e,next.Round);
        }
        next=next with { RootThrow=round, SourceGameTimeBase=s.SourceGameTimeBase };
        return new(s.Frame,next.Frame,input,next,step.Contacts,step.Events,step.EventAnchors,
            step.ContactBoxes,step.ObjectContacts,step.TargetAcquisitions);
    }

    private static BattleState Project(int frame,FighterState[] fighters,BattleState incoming,RootThrowRound round,
        SourceRootThrowExecution e, RoundState outcome)
    {
        int a=e.Grab.Issuer;
        fighters[a]=e.ProjectIssuer(fighters[a]);
        fighters[1-a]=e.ProjectReceiver(fighters[1-a]);
        bool done=e.StateNumber==0;
        return new BattleState(frame,fighters,incoming.StateVersion,outcome) {
            RootThrow=round with { Execution=done ? null : e },
            SourceGameTimeBase=round.Ledger?.Contract.FirstGameTime ?? SourceRootThrowExecution.ClockOrigin,
            SourceTargets=done ? null : e.Released ? Array.Empty<SourceTargetRelation>() : incoming.SourceTargets,
            SourceTargetedBy=done ? null : e.Released ? Array.Empty<SourceTargetRelation>() : incoming.SourceTargetedBy,
            SourceTargetRoundSerial=done ? null : 1, SourceTargetSelection=done ? null : true
        };
    }

    private BattleStepResult StepCaptured(BattleState s,FrameInput input,RootThrowRound round,
        SourceRootThrowExecution old)
    {
        int a=old.Grab.Issuer, b=1-a;
        if (input.ForPlayer(a)!=0 || input.ForPlayer(b)!=0 &&
            input.ForPlayer(b)!=(a==0 ? InputBits.Right : InputBits.Left))
            throw new NotSupportedException("No proved active interruption in this window.");
        var e=old.Tick(s.Frame,_contract);
        var events=new List<BattleEvent>();
        void Emit(BattleEventType type,int amount=0,int? target=null) =>
            events.Add(new BattleEvent(s.Frame,checked(s.Frame*BattleEvent.MaxEventsPerFrame+events.Count),
                type,a,target ?? b,"capture",amount) { ThrowId="touch" });
        if (e.Payment is {} paid && old.Payment==null) Emit(BattleEventType.ThrowDamage,paid.Damage);
        if (e.Released && !old.Released) Emit(BattleEventType.ThrowRelease);

        var outcome=s.Round;
        if (e.StateNumber==5150)
        {
            outcome=RoundState.ForOutcome(a==0 ? RoundOutcome.P1Win : RoundOutcome.P2Win);
            Emit(BattleEventType.Knockout);
            Emit(BattleEventType.RoundEnded,(int)outcome.Outcome,-1);
        }
        var fighters=s.Fighters.ToArray();
        for (int i=0;i<2;i++)
        {
            var f=fighters[i];
            var definition=_roster.Fighter(i);
            var recognition=f.RecognitionState.Advance(input.ForPlayer(i),f.Facing,s.Frame,i,
                definition.Commands,definition.UseCommandPriority,globalPaused:e.Pause>0,actionInputLocked:true);
            fighters[i]=f with { Recognition=recognition };
        }
        var next=Project(s.Frame+1,fighters,s,round,e,outcome);
        return new(s.Frame,next.Frame,input,next,events:events.AsReadOnly());
    }
}
