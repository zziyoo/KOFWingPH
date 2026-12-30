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
        var route=contract?.Route ?? RootThrowRoute.Mirror;
        var program=route.Source;
        int health=program?.Health ?? 1500;
        FighterDefinition Fighter(string id) => new(id,
            [program?.Command() ?? new("orbit", [CommandDirection.Down, CommandDirection.DownBack, CommandDirection.Back], InputBits.LightPunch)],
            [new("capture", "orbit", route.Startup, route.Active, contract==null ? 5 : route.Recovery, throws: [
                new("touch", contract==null ? 48 : route.Range, techable:false, targetStates:ThrowTargetStates.Standing)])],
            movement:new MovementDefinition(route.WalkStep, program?.WalkBack ?? route.WalkStep,
                3, 6, 9, 1, 2, advancedMovement:contract?.DashIssuer!=null ? RootDash.Movement : null));
        var roster = contract==null ? new FightRoster(Fighter("Cobalt"),Fighter("Ember")) :
            new FightRoster(Fighter("audit-"+contract.Left),Fighter("audit-"+contract.Right));
        var pair = new SourceRootThrowPair(roster,"capture",route.Hit,1,hidden:true);
        var state = restore ?? new BattleState(0, [
            FighterState.Create(0,health,-RootThrowRound.Spawn,Facing.Right) with { Health=leftLife },
            FighterState.Create(1,health, RootThrowRound.Spawn,Facing.Left) with { Health=rightLife }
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
    internal const int Spawn=70; // Fixed duel stage, not part of the character image.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public RootThrowLedger? Ledger {get;init;}

    internal static bool Allowed(int left,int right) =>
        left==1500 && right is 1500 or 200 or 1 || right==1500 && left is 200 or 1;

    internal void Validate(BattleState s)
    {
        var route=Ledger?.Contract.Route ?? RootThrowRoute.Mirror;
        int envelope=Ledger?.Contract?.Envelope ?? 295;
        if (route.Source!=null && s.Frame==0 &&
            (s.Fighter(0).PositionX!=-Spawn || s.Fighter(1).PositionX!=Spawn ||
            s.Fighters.Any(f=>f.PositionY!=0 || f.VelocityX!=0 || f.VelocityY!=0 ||
                f.LogicState!=FighterLogicState.Standing || f.MoveId!=null)))
            throw new ArgumentException("Invalid opening for the linked duel stage.");
        if (Ledger==null && (!Allowed(LeftLife,RightLife) || s.SourceGameTimeBase!=SourceRootThrowExecution.ClockOrigin) ||
            s.ImportedThrow!=null || s.StateVersion!=BattleState.CurrentStateVersion || s.Frame>BattleEvent.MaxFrameForEventIds ||
            s.SourceOpening!=null || s.SourceRandom!=null || s.TargetAcquisitions!=null ||
            s.SourceObjects!=null || s.Projectiles.Count!=0 || s.NextProjectileId!=1 ||
            s.PendingThrow!=null || s.ThrowLock!=null || s.RoundTimerRemainingFrames!=null ||
            s.SuperPause.IsActive || s.ScriptedPause.IsActive || s.RoundOutro.IsActive ||
            s.Fighter(0).Id!=0 || s.Fighter(1).Id!=1 || s.Fighter(0).Facing!=Facing.Right ||
            s.Fighter(1).Facing!=Facing.Left || s.Fighters.Any(f=>f.MaxHealth!=(route.Source?.Health ?? 1500)) ||
            s.Fighters.Any(f=>f.RecognitionState.LastObservedFrame!=s.Frame-1) ||
            s.Fighter(0).PositionX < -envelope || s.Fighter(1).PositionX > envelope ||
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
            s.Fighter(b).LastThrowStartFrame!=g.Frame-route.Startup-g.ActiveOffset || g.Frame>=s.Frame ||
            s.Frame-g.Frame>route.MaxFrames ||
            s.Round!=(e.StateNumber==route.RecoveryBody.Knockout ?
                RoundState.ForOutcome(a==0 ? RoundOutcome.P1Win : RoundOutcome.P2Win) : RoundState.InProgress))
            throw new ArgumentException("Invalid acquisition, release or terminal round.");

        // Re-derive the bounded controller state for validation only. Restores
        // continue directly from both live fighters and the serialized phase.
        var expected=SourceRootThrowExecution.Start(g,Ledger?.Contract);
        int travel=0;
        for (int frame=g.Frame+1; frame<s.Frame; frame++)
        {
            expected=expected.Tick(frame,Ledger);
            if (Ledger!=null && expected.IssuerState==route.Idle && !expected.Lethal)
            {
                if (e.Travel==null || travel>=e.Travel.Length) throw new ArgumentException("Missing free actor motion.");
                bool moved=e.Travel[travel++]=='1';
                if (Ledger.Contract.DashIssuer!=null && moved!=(Ledger.Dash?.Moves(frame)==true && Captures==1))
                    throw new ArgumentException("Unreachable pursuit travel.");
                expected=expected.Follow(moved,Ledger.Dash?.Running(frame)==true);
            }
        }
        var actor=s.Fighter(a);
        bool invalidActor=travel==0 ? e.ProjectIssuer(actor)!=actor :
            actor.PositionX!=expected.IssuerX || actor.PositionY!=0 || actor.VelocityY!=0 ||
            actor.LogicState is not (FighterLogicState.Standing or FighterLogicState.Crouching or
                FighterLogicState.Startup or FighterLogicState.Active or FighterLogicState.Recovery) &&
                !(Ledger?.Contract.DashIssuer==a && actor.LogicState.IsRunningState()) ||
            actor.MoveId!=(actor.IsInMove ? "capture" : null) ||
            actor.IsInMove && (actor.MoveStartedFrame<s.Frame-travel || actor.MoveStartedFrame>=s.Frame);
        if (e!=expected || e.StateNumber==e.Route.Idle || e.ProjectReceiver(s.Fighter(b))!=s.Fighter(b) || invalidActor)
            throw new ArgumentException("Inconsistent clocks, positions, library or payment.");
    }
}

public sealed partial class BattleSimulation
{
    private readonly SourceRootThrowPair? _livePair;
    private readonly int _leftLife, _rightLife;
    private readonly RootThrowContract? _contract;

    internal BattleSimulation(FightRoster roster, SourceRootThrowPair pair, int leftLife,int rightLife,RootThrowContract? contract)
        : this(roster,new StageDefinition(-(contract?.Envelope ?? 295),contract?.Envelope ?? 295,0,contract?.Route.Source?.Separation ?? 30))
        => (_livePair,_leftLife,_rightLife,_contract)=(pair,leftLife,rightLife,contract);

    private BattleStepResult StepLive(BattleState s, FrameInput input)
    {
        if (s.Frame!=input.Frame || s.Round.IsFinished || s.RootThrow is not {} round ||
            round.Ledger?.Contract!=_contract || round.LeftLife!=_leftLife || round.RightLife!=_rightLife)
            throw new ArgumentException("Wrong session, frame or finished round.");
        round.Validate(s);
        if (_contract?.DashIssuer is int runner)
            round=round with { Ledger=round.Ledger!.AdvanceDash(input,runner) };
        if (_contract?.Route.Source!=null)
        {
            const InputBits supported=InputBits.Down|InputBits.Left|InputBits.Right|InputBits.LightPunch;
            for (int seat=0;seat<2;seat++)
            {
                var keys=input.ForPlayer(seat);
                if ((keys & ~supported)!=0 || keys.HasFlag(InputBits.Left|InputBits.Right))
                    throw new NotSupportedException("Input outside the observed ground command domain.");
                var actor=s.Fighter(seat);
                if (round.Execution==null && round.Ledger!.SpansWakeup(actor) && input.ForPlayer(1-seat)!=0)
                    throw new NotSupportedException("Only a stationary receiver was verified across wake-up.");
                if (round.Execution==null && actor.IsInMove &&
                    s.Frame-actor.MoveStartedFrame>=_contract.Route.Startup &&
                    s.Frame-actor.MoveStartedFrame<_contract.Route.Startup+_contract.Route.Active &&
                    (input.ForPlayer(1-seat)!=0 || s.Fighter(1-seat).LogicState!=FighterLogicState.Standing))
                    throw new NotSupportedException("Unlinked target input during the source HitDef window.");
            }
        }
        if (round.Execution is {} current)
            return StepCaptured(s,input,round,current);

        // Actual command recognition, contact, immunity and ThrowHit all run
        // through the ordinary solver. Only a successful event can open a body.
        var step=_livePair!.Settle(StepOrdinary(s with { RootThrow=null, SourceGameTimeBase=null },input));
        var next=step.State;
        if (_contract?.DashIssuer!=null && next.SourceTargets==null)
        {
            var roots=next.Fighters.ToArray();
            UpdateScriptedStateClocks(s,roots);
            next=new BattleState(next.Frame,roots,next.StateVersion);
        }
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
        if (_contract?.View==RootThrowView.Standard && next.Fighter(1).PositionX-next.Fighter(0).PositionX>290)
            throw new NotSupportedException("Free movement outside the observed camera span.");
        if (round.Ledger!=null) round=round with { Ledger=round.Ledger.FrameCamera(next) };
        if (next.SourceTargets is { Count: 1 } targets)
        {
            int a=targets[0].AttackerSeat;
            int b=1-a;
            var source=next.Fighter(a);
            var target=next.Fighter(b);
            int late=s.Frame-source.MoveStartedFrame-(_contract?.Route ?? RootThrowRoute.Mirror).Startup;
            if (s.Fighter(b).LogicState!=FighterLogicState.Standing ||
                target.LogicState!=FighterLogicState.Knockdown || target.LastThrowStartFrame!=source.MoveStartedFrame ||
                late!=0 && round.Ledger?.AllowsLate(a,source.MoveStartedFrame,s.Frame)!=true ||
                _contract==null && (source.Health!=1500 || round.Captures>=2 || round.Issuer!=null && round.Issuer!=a ||
                round.Captures==1 && target.Health!=1279))
                throw new NotSupportedException("Unobserved receiver, issuer or repeated contact.");

            var e=SourceRootThrowExecution.Start(new(s.Frame,a,targets[0].HitId!.Value,(int)source.Facing,
                source.PositionX,target.PositionX,target.Health) {ActiveOffset=late},_contract);
            round=round with { Issuer=a, Captures=round.Captures+1, Execution=e, Ledger=round.Ledger?.Acquire(e.Grab) };
            next=Project(next.Frame,next.Fighters.ToArray(),next,round,e,next.Round);
        }
        next=next with { RootThrow=round, SourceGameTimeBase=s.SourceGameTimeBase };
        return new(s.Frame,next.Frame,input,next,step.Contacts,step.Events,step.EventAnchors,
            step.ContactBoxes,step.ObjectContacts,step.TargetAcquisitions, step.ProjectileRemovals);
    }

    private static BattleState Project(int frame,FighterState[] fighters,BattleState incoming,RootThrowRound round,
        SourceRootThrowExecution e, RoundState outcome)
    {
        int a=e.Grab.Issuer;
        if (e.Travel==null) fighters[a]=e.ProjectIssuer(fighters[a]);
        fighters[1-a]=e.ProjectReceiver(fighters[1-a]);
        bool done=e.StateNumber==e.Route.Idle;
        var state=new BattleState(frame,fighters,incoming.StateVersion,outcome) {
            RootThrow=round with { Execution=done ? null : e },
            SourceGameTimeBase=round.Ledger?.Contract.FirstGameTime ?? SourceRootThrowExecution.ClockOrigin,
            SourceTargets=done ? null : e.Released ? Array.Empty<SourceTargetRelation>() : incoming.SourceTargets,
            SourceTargetedBy=done ? null : e.Released ? Array.Empty<SourceTargetRelation>() : incoming.SourceTargetedBy,
            SourceTargetRoundSerial=done ? null : 1, SourceTargetSelection=done ? null : true
        };
        if (done && state.RootThrow.Ledger is {} ledger)
            state=state with { RootThrow=state.RootThrow with { Ledger=ledger.FrameCamera(state) } };
        return state;
    }

    private BattleStepResult StepCaptured(BattleState s,FrameInput input,RootThrowRound round,
        SourceRootThrowExecution old)
    {
        int a=old.Grab.Issuer, b=1-a;
        var e=old.Tick(s.Frame,round.Ledger,_roster);
        if (_contract!=null && !e.Lethal && e.IssuerState==e.Route.Idle)
            return StepDuringGetup(s,input,round,old,e);
        if (input.ForPlayer(a)!=0 || input.ForPlayer(b)!=0 &&
            input.ForPlayer(b)!=(a==0 ? InputBits.Right : InputBits.Left))
            throw new NotSupportedException("No proved active interruption in this window.");
        var events=new List<BattleEvent>();
        void Emit(BattleEventType type,int amount=0,int? target=null) =>
            events.Add(new BattleEvent(s.Frame,checked(s.Frame*BattleEvent.MaxEventsPerFrame+events.Count),
                type,a,target ?? b,"capture",amount) { ThrowId="touch" });
        if (e.Payment is {} paid && old.Payment==null) Emit(BattleEventType.ThrowDamage,paid.Damage);
        if (e.Released && !old.Released) Emit(BattleEventType.ThrowRelease);

        var outcome=s.Round;
        if (e.StateNumber==e.Route.RecoveryBody.Knockout)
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
                definition.Commands,definition.UseCommandPriority,globalPaused:e.Pause>0,actionInputLocked:true, sourceHistory: true);
            fighters[i]=f with { Recognition=recognition };
        }
        var next=Project(s.Frame+1,fighters,s,round,e,outcome);
        return new(s.Frame,next.Frame,input,next,events:events.AsReadOnly());
    }

    // The issuer can act on the very tick of SelfState. Its command buffer,
    // movement, whiff recovery and wall push are owned by the ordinary solver.
    // The receiver continues its own 5100 series, never the issuer's move.
    private BattleStepResult StepDuringGetup(BattleState s,FrameInput input,RootThrowRound round,
        SourceRootThrowExecution old,SourceRootThrowExecution e)
    {
        int a=e.Grab.Issuer, b=1-a;
        var keys=input.ForPlayer(a);
        var back=a==0 ? InputBits.Left : InputBits.Right;
        var forward=a==0 ? InputBits.Right : InputBits.Left;
        if (input.ForPlayer(b)!=0 || keys!=0 && keys!=forward && keys!=InputBits.Down &&
            keys!=(InputBits.Down|back) && keys!=InputBits.LightPunch &&
            !(keys==back && (s.Fighter(a).LogicState==FighterLogicState.Crouching ||
                _contract?.DashIssuer==a && s.Fighter(a).LogicState==FighterLogicState.RunStop)))
            throw new NotSupportedException("No proved interruption during own-state recovery.");
        var roots=s.Fighters.ToArray();
        if (old.IssuerState!=old.Route.Idle) roots[a]=e.ProjectIssuer(roots[a]);
        var body=e.ProjectReceiver(roots[b]);
        // Feed this tick's actual body position to ground separation. Account
        // for the solver's one stun tick; source motion has already run.
        roots[b]=body with { VelocityX=0, StunRemainingFrames=body.StunRemainingFrames+
            (body.LogicState==FighterLogicState.Standing ? 0 : 1) };
        var step=StepOrdinary(new BattleState(s.Frame,roots,s.StateVersion),input);
        var next=step.State.Fighters.ToArray();
        if (_contract?.DashIssuer!=null) UpdateScriptedStateClocks(s,next);
        if (_contract?.Route.Source!=null && next[a].IsInMove &&
            round.Ledger!.UnprovedOverlap(e.Grab.Frame,next[a],e.Travel))
            throw new NotSupportedException("Unproved cast across receiver wake-up protection.");
        if (keys==back) next[a]=next[a] with { PositionX=roots[a].PositionX };
        if (next[b].PositionX!=body.PositionX || step.Events.Any(x=>x.Type==BattleEventType.ThrowHit))
            throw new NotSupportedException("Unproved contact or displaced getup target.");
        e=e.Follow(next[a].PositionX!=roots[a].PositionX,next[a].LogicState==FighterLogicState.Running);
        if (e.IssuerX!=next[a].PositionX) throw new NotSupportedException("Unsupported pursuit geometry.");
        var events=step.Events.ToList();
        if (e.Released && !old.Released)
            events.Add(new BattleEvent(s.Frame,checked(s.Frame*BattleEvent.MaxEventsPerFrame+events.Count),
                BattleEventType.ThrowRelease,a,b,"capture",0) {ThrowId="touch"});
        var state=Project(s.Frame+1,next,s,round,e,s.Round);
        return new(s.Frame,state.Frame,input,state,step.Contacts,events.AsReadOnly(),step.EventAnchors,
            step.ContactBoxes,step.ObjectContacts,step.TargetAcquisitions, step.ProjectileRemovals);
    }
}
