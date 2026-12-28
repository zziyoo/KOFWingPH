using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private SourceRugalOwnedSession? _rugalOwned {get;init;}
    private SourceReactionGeometry? _rugalReactionGeometry {get;init;}
    public static BattleSimulation ForRugalOwned(SourceRugalOwnedSession source,StageDefinition stage)
        =>ForRugalOwned(source,stage,null);
    public static BattleSimulation ForRugalOwned(SourceRugalOwnedSession source,StageDefinition stage,SourceReactionGeometry? reactionGeometry)
    {
        ArgumentNullException.ThrowIfNull(source);ArgumentNullException.ThrowIfNull(stage);
        if(reactionGeometry!=null&&!source.CanObserveWideReaction)throw new ArgumentException("Unproved reaction host authority.");
        if(stage.MinimumFighterSeparation>FixedPoint.FromInt(80)||stage.MaximumFighterSeparation is not null)
            throw new ArgumentException("Unproved quiet stage.");
        var carrier=new FighterDefinition("HiddenRugalOwnedCarrier",[],[]);
        return new BattleSimulation(new FightRoster(carrier,carrier),stage,manageSourceTargets:false){_rugalOwned=source,_rugalReactionGeometry=reactionGeometry};
    }
    public BattleState CreateRugalOwnedStart(int seat,float actorX,float peerX,bool mirror,int seed,int palette,int gameTimeOrigin=1)
    {
        if(_rugalOwned is not {} source)throw new ArgumentException("No explicit Rugal source host.");
        var f=source.Start(seat,actorX,peerX,mirror,seed,palette,gameTimeOrigin);
        return RugalState(f);
    }
    public BattleState CreateRugalOwnedFromOpening(int seat,int seed,int palette,int waitPhase1,int gameTimeOrigin=0)
    {
        if(_rugalOwned is not {} source)throw new ArgumentException("No explicit Rugal source host.");
        return RugalState(source.StartFromOpening(seat,seed,palette,waitPhase1,gameTimeOrigin));
    }
    public BattleState CreateRugalOpeningStart(int seat,int seed,int palette,int waitPhase1,int gameTimeOrigin=0)
    {
        if(_rugalOwned is not {} source)throw new ArgumentException("No explicit Rugal source host.");
        return RugalState(source.StartOpeningHost(seat,seed,palette,waitPhase1,gameTimeOrigin));
    }
    public BattleState CreateRugalSpecialOpeningStart(int seat,int seed,int palette,int waitPhase1,int gameTimeOrigin=0)
    {
        if(_rugalOwned is not {} source)throw new ArgumentException("No explicit Rugal source host.");
        return RugalState(source.StartSpecialOpeningHost(seat,seed,palette,waitPhase1,gameTimeOrigin));
    }
    public BattleState CreateRugalOwnedFromSpecialOpening(int seat,int seed,int palette,int waitPhase1,int gameTimeOrigin=0)
    {
        if(_rugalOwned is not {} source)throw new ArgumentException("No explicit Rugal source host.");
        return RugalState(source.StartFromSpecialOpening(seat,seed,palette,waitPhase1,gameTimeOrigin));
    }
    private static FighterState[] RugalProjection(SourceRugalOwnedFrame f)
    {
        int seat=f.Global.Command.Seat;
        if(seat is not(0 or 1))throw new ArgumentException("Invalid owning seat.");
        int peerLife=(f.Global.Command.EnemyName,f.Global.Command.EnemyAuthor) switch
        {
            ("RUGAL","fxm508")=>1000,("Krizalid","Nyankoro")=>1200,
            _=>throw new ArgumentException("Foreign quiet peer.")
        };
        var a=new FighterState[2];
        int facing=seat==0?1:-1;
        a[seat]=new FighterState(seat,1000,1000,SourceFloat32.Project(f.Motion.PositionX),FixedPoint.Zero,
            (Facing)facing,LogicState:f.Motion.State is 10 or 11 or 400 or 410 or 420 or 430?FighterLogicState.Crouching:FighterLogicState.Standing,LogicStateTicks:f.Motion.Time,HitstopRemainingFrames:f.WideNormalSet?.Trip?.AttackerFreeze??f.WideNormalSet?.Second?.AttackerFreeze??f.Receiver?.AttackerFreeze??f.PendingContact?.AttackerFreeze??f.FarNormalSet?.Receiver?.AttackerFreeze??f.FarNormalSet?.Pending?.AttackerFreeze??f.WideNormalSet?.Receiver?.AttackerFreeze??f.WideNormalSet?.Pending?.AttackerFreeze??0,Power:f.WideNormalSet?.Trip?.AttackerPower??f.WideNormalSet?.Second?.AttackerPower??f.Receiver?.AttackerPower??f.PriorReceiver?.AttackerPower??f.FarNormalSet?.Receiver?.AttackerPower??f.WideNormalSet?.Receiver?.AttackerPower??0){SourceRugalOwnedHost=f};
        a[1-seat]=new FighterState(1-seat,peerLife,f.WideNormalSet?.Second?.Life??f.Receiver?.Life??f.PriorReceiver?.Life??f.FarNormalSet?.Receiver?.Life??f.WideNormalSet?.Receiver?.Life??peerLife,SourceFloat32.Project(f.PeerX),FixedPoint.Zero,(Facing)(-facing),
            LogicState:f.WideNormalSet?.Second is {} second?(second.Clock.Reaction.TerminalRequested?FighterLogicState.Standing:FighterLogicState.Hitstun):f.WideNormalSet?.Pending?.InitialClock!=null?(f.WideNormalSet?.Receiver?.Clock.Reaction.TerminalRequested==true?FighterLogicState.Standing:FighterLogicState.Hitstun):f.FarNormalSet?.Pending!=null?(f.FarNormalSet.Receiver?.Clock.Reaction.TerminalRequested==true?FighterLogicState.Standing:FighterLogicState.Hitstun):f.PendingContact==null||f.Receiver?.Clock.Reaction.TerminalRequested==true?FighterLogicState.Standing:FighterLogicState.Hitstun,
            StunRemainingFrames:f.WideNormalSet?.Second is {} sr?(sr.Clock.Reaction.TerminalRequested?0:2+sr.Clock.Shake+Math.Max(0,sr.Clock.Hit)):f.Receiver is {} rx?(rx.Clock.Reaction.TerminalRequested?0:2+rx.Clock.Shake+Math.Max(0,rx.Clock.Hit)):f.PendingContact is {} contact?2+contact.InitialClock.Shake+contact.InitialClock.Hit:f.FarNormalSet?.Receiver is {} farReceiver?(farReceiver.Clock.Reaction.TerminalRequested?0:2+farReceiver.Clock.Shake+Math.Max(0,farReceiver.Clock.Hit)):f.FarNormalSet?.Pending is {} normalContact?2+normalContact.InitialClock.Shake+normalContact.InitialClock.Hit:f.WideNormalSet?.Receiver is {} wideRx?(wideRx.Clock.Reaction.TerminalRequested?0:2+wideRx.Clock.Shake+Math.Max(0,wideRx.Clock.Hit)):f.WideNormalSet?.Pending?.InitialClock is {} wideClock?2+wideClock.Shake+wideClock.Hit:0,Power:f.WideNormalSet?.Second?.ReceiverPower??f.Receiver?.ReceiverPower??f.PriorReceiver?.ReceiverPower??f.FarNormalSet?.Receiver?.ReceiverPower??f.WideNormalSet?.Receiver?.ReceiverPower??0,LogicStateTicks:f.WideNormalSet?.Second?.Idle?.Time??f.PeerIdle?.Time??f.FarNormalSet?.Idle?.Time??f.WideNormalSet?.Idle?.Time??0);
        if(f.WideNormalSet?.Trip is {} trip)
        {
            var c=trip.Cursor;
            var logic=c.State switch{5070=>FighterLogicState.Hitstun,5071=>FighterLogicState.AirHitstun,5110=>FighterLogicState.Knockdown,5120=>FighterLogicState.Wakeup,0=>FighterLogicState.Standing,_=>throw new ArgumentException("Unproved source Trip projection.")};
            // Source Y grows downward and may cross its native 15-unit floor.
            // Public BattleState's ground projection is clamped; source bits
            // remain in the authoritative Trip cursor for replay/physics.
            a[1-seat]=a[1-seat] with{Health=trip.Life,Power=trip.ReceiverPower,LogicState=logic,LogicStateTicks=c.TerminalRequested?1:c.Time,
                PositionY=c.State==5071?(SourceFloat32.Compare(c.PositionY,0u)>0?FixedPoint.Zero:SourceFloat32.Project(SourceFloat32.Negate(c.PositionY))):FixedPoint.Zero,
                VelocityX=c.State==5071?SourceFloat32.Project(c.Facing==1?c.VelocityX:SourceFloat32.Negate(c.VelocityX)):FixedPoint.Zero,
                VelocityY=c.State==5071?SourceFloat32.Project(SourceFloat32.Negate(c.VelocityY)):FixedPoint.Zero,
                StunRemainingFrames=c.State switch{5070=>c.Shake+1,5110=>Math.Max(1,c.Down),5120=>Math.Max(1,18-c.AirTime),_=>0}};
        }
        if(f.WideNormalSet?.Tail is {} tail)a[1-seat]=a[1-seat] with{LogicState=FighterLogicState.Standing,LogicStateTicks=tail.Peer.Time};
        if(f.WideNormalSet?.Repeat is {} repeat)
        {
            a[seat]=a[seat] with{Power=repeat.AttackerPower,HitstopRemainingFrames=repeat.AttackerFreeze};
            var clock=repeat.Clock;
            bool standing=clock==null||clock.Value.Reaction.TerminalRequested;
            a[1-seat]=a[1-seat] with{Health=repeat.Life,Power=repeat.ReceiverPower,
                LogicState=standing?FighterLogicState.Standing:FighterLogicState.Hitstun,
                LogicStateTicks=repeat.Idle?.Time??(clock==null?repeat.Peer.Time:0),
                StunRemainingFrames=clock is {} cr&&!cr.Reaction.TerminalRequested?2+cr.Shake+Math.Max(0,cr.Hit):0};
        }
        return a;
    }
    internal static void ValidateRugalOwnedHost(BattleState s)
    {
        var owned=s.Fighters.Where(x=>x.SourceRugalOwnedHost is not null).ToArray();
        if(owned.Length==0)return;
        if(owned.Length!=1||owned[0].SourceRugalOwnedHost is not {} f||f.Global.Command.Frame!=s.Frame||
           s.StateVersion!=BattleState.CurrentStateVersion||s.Round.IsFinished||s.RoundOutro.IsActive||s.ScriptedPause.IsActive||
           s.SuperPause.IsActive||s.SourceObjects is not null||s.Projectiles.Count!=0||s.NextProjectileId!=1||
           s.PendingThrow is not null||s.ThrowLock is not null||s.RootThrow is not null||s.ImportedThrow is not null||s.NormalThrow is not null||
           s.TargetAcquisitions is not null||s.SourceTargets is not null||s.SourceTargetedBy is not null||s.SourceTargetRoundSerial is not null||
           s.SourceTargetSelection is not null||s.SourceOpening is not null||s.SourceGameTimeBase is not null||s.RoundTimerRemainingFrames is not null||
           s.SourceRandom!=f.Global.Random)
            throw new ArgumentException("Ambiguous or invalid Rugal root frame.");
        SourceRugalOwnedSession.ValidateFrame(f);
        var expected=RugalProjection(f);
        for(int i=0;i<2;i++)
            if(s.Fighter(i)!=expected[i])throw new ArgumentException("Unproved Rugal fighter projection.");
    }
    private BattleState RugalState(SourceRugalOwnedFrame f)
    {
        var fighters=RugalProjection(f);
        foreach(var actor in fighters)
            if(actor.PositionX<_stage.MinX+FixedPoint.FromInt(40)||actor.PositionX>_stage.MaxX-FixedPoint.FromInt(40))
                throw new ArgumentException("Unproved wall interaction.");
        var s=new BattleState(f.Global.Command.Frame,fighters,BattleState.CurrentStateVersion){SourceRandom=f.Global.Random};
        ValidateRugalOwnedHost(s);return s;
    }
    private BattleStepResult StepRugalOwned(BattleState state,FrameInput input)
    {
        ValidateRugalOwnedHost(state);
        if(input.Frame!=state.Frame||state.Fighters.SingleOrDefault(x=>x.SourceRugalOwnedHost is not null).SourceRugalOwnedHost is not {} f)
            throw new ArgumentException("Unproved owned source entry.");
        int seat=f.Global.Command.Seat;
        if(input.ForPlayer(1-seat)!=InputBits.None||state.Fighters.Any(x=>x.PositionX<_stage.MinX+FixedPoint.FromInt(40)||x.PositionX>_stage.MaxX-FixedPoint.FromInt(40)))
            throw new ArgumentException("Unproved quiet peer input or wall.");
        if(f.OpeningCursor!=null)
        {
            var opening=_rugalOwned!.StepOpeningHost(f,input.ForPlayer(seat));
            return new(state.Frame,opening.After.Global.Command.Frame,input,RugalState(opening.After)){RugalOpeningSchedule=opening.Schedule};
        }
        var step=_rugalOwned!.Step(f,input.ForPlayer(seat));
        var next=RugalState(step.After);
        var events=f.WideNormalSet?.Repeat is {Elapsed:0}&&step.After.WideNormalSet?.Repeat is {Elapsed:1,Contact:not null} rep?
            new[]{new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame),BattleEventType.Hit,seat,1-seat,$"source-state-{rep.Cursor.OriginalState}",rep.Contact.Latch.Hit.Damage)}:
            f.Receiver==null&&step.After.Receiver is {Paid:true} rx?
            new[]{new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame),BattleEventType.Hit,seat,1-seat,"source-state-200",rx.Contact.Hit.Damage)}:
            f.FarNormalSet?.Receiver==null&&step.After.FarNormalSet?.Receiver is {Elapsed:1} paid?
            new[]{new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame),BattleEventType.Hit,seat,1-seat,
                $"source-state-{paid.Origin.FarNormalSet!.Pending!.State}",paid.Origin.FarNormalSet!.Pending!.Latch.Hit.Damage)}:
            f.WideNormalSet?.Receiver==null&&step.After.WideNormalSet?.Receiver is {Elapsed:1} widePaid?
            new[]{new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame),BattleEventType.Hit,seat,1-seat,
                $"source-state-{widePaid.Origin.WideNormalSet!.Pending!.State}",widePaid.Origin.WideNormalSet!.Pending!.Latch.Hit.Damage)}:
            f.WideNormalSet?.Second is {Elapsed:0}&&step.After.WideNormalSet?.Second is {Elapsed:1} secondPaid?
            new[]{new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame),BattleEventType.Hit,seat,1-seat, $"source-state-{secondPaid.Latch.Before.OriginalState}",secondPaid.Latch.Hit.Damage)}:
            f.WideNormalSet?.Trip==null&&step.After.WideNormalSet?.Trip is {Elapsed:1} tripPaid?
            new[]{new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame),BattleEventType.Hit,seat,1-seat,"source-state-430",tripPaid.Damage)}:
            Array.Empty<BattleEvent>();
        return new(state.Frame,next.Frame,input,next,events:events){RugalOwnedSchedule=step,RugalReactionGeometry=_rugalReactionGeometry is {} geometry?_rugalOwned.ObserveWideReaction(step.After,geometry):null};
    }
}
