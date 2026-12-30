using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private SourceActualNeutralProgram? _ownedBattle {get;init;}

    private SourceBirthPalette[]? _birthPalettes {get;init;}

    public static BattleSimulation ForOwnedBattle(SourceActualNeutralProgram source,StageDefinition stage) =>
        CreateOwnedBattle(source,stage,null);

    public static BattleSimulation ForOwnedBattle(SourceActualNeutralProgram source,StageDefinition stage,
        SourceOwnedRootBirth one,SourceOwnedRootBirth two)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.RequireBattleBirth(one);
        source.RequireBattleBirth(two);
        return CreateOwnedBattle(source,stage,[one.Palette,two.Palette]);
    }

    private static BattleSimulation CreateOwnedBattle(SourceActualNeutralProgram source,StageDefinition stage,
        SourceBirthPalette[]? palettes)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(stage);
        if(!source.HasBattle || source.Foreign!=null || stage.MaximumFighterSeparation!=null ||
            stage.MinimumFighterSeparation>FixedPoint.FromInt(56))
            throw new ArgumentException("Unproved first-round source or geometry.");
        var carrier=new FighterDefinition("HiddenSourceRound",[],
            [],groundBodyWidths:new GroundBodyWidths(source.SourceFront,source.SourceBack));
        return new BattleSimulation(new FightRoster(carrier,carrier),stage,manageSourceTargets:false){_ownedBattle=source,_birthPalettes=palettes};
    }

    private int? _foreignSeat {get;init;}
    public static BattleSimulation ForMixedOwnedBattle(SourceActualNeutralProgram source,int ownedSeat,StageDefinition stage)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(stage);
        if(source.HasMatch&&(stage.MinX!=FixedPoint.FromInt(-160)||stage.MaxX!=FixedPoint.FromInt(160))||
           !source.HasBattle||source.Foreign is not {} peer||ownedSeat is not(0 or 1)||
           stage.MaximumFighterSeparation!=null||stage.MinimumFighterSeparation>FixedPoint.FromInt(source.HasRoundSession?34:59))
            throw new ArgumentException("Unproved mixed first-round source or geometry.");
        FighterDefinition Carrier(int seat)
        {
            var p=seat==ownedSeat?source:peer;
            return new FighterDefinition("HiddenSourceRound"+seat,[],[],
                groundBodyWidths:new GroundBodyWidths(p.SourceFront,p.SourceBack));
        }
        return new BattleSimulation(new FightRoster(Carrier(0),Carrier(1)),stage,manageSourceTargets:false)
            {_ownedBattle=source,_foreignSeat=1-ownedSeat};
    }

    public BattleState CreateOwnedBattleStart(float p1X,float p2X,int seed)
    {
        var source=_ownedBattle??throw new ArgumentException("Missing first-round source.");
        int toward=source.HasRoundSession&&p1X>p2X?-1:1;
        SourceActualNeutralHostState Start(int id,int facing,float x)
        {
            var h=source.FirstRoundSeat(facing,x,_foreignSeat==id,id);
            return _birthPalettes==null?h:h with{OwnedRound=h.OwnedRound! with{BirthPalette=_birthPalettes[id]}};
        }
        return CommitOwned(Start(0,toward,p1X),Start(1,-toward,p2X),SourceRandomState.Begin(seed));
    }

    private BattleState CommitOwned(SourceActualNeutralHostState a,SourceActualNeutralHostState b,SourceRandomState random)
    {
        var source=_ownedBattle!;
        float left=BitConverter.UInt32BitsToSingle(SourceFloat32.FromFixed(_stage.MinX));
        float right=BitConverter.UInt32BitsToSingle(SourceFloat32.FromFixed(_stage.MaxX));
        float x=BitConverter.UInt32BitsToSingle(a.Root.PositionX),y=BitConverter.UInt32BitsToSingle(b.Root.PositionX);
        var (capture,wallSeat)=SourceOwnedRound.GrappleGeometry(a,b);
        bool lethal=a.OwnedRound?.Match?.Lethal!=null||b.OwnedRound?.Match?.Lethal!=null;
        int marginX=lethal||wallSeat==0?0:source.GroundInteriorMargin(a,b);
        int marginY=lethal||wallSeat==1?0:source.GroundInteriorMargin(b,a);
        int minimum=source.SourceFront+(source.Foreign??source).SourceFront+(source.HasRoundSession?1:26);
        bool suppressed=source.HasCrossing&&(a.OwnedRound!.Duel!.Crossing?.NoPush==true||b.OwnedRound!.Duel!.Crossing?.NoPush==true);
        float gap=source.HasRoundSession?Math.Abs(y-x):y-x;
        if(!float.IsFinite(x)||!float.IsFinite(y)||x<left+marginX||x>right-marginX||
            y<left+marginY||y>right-marginY||!suppressed&&!capture&&gap<minimum||
            Math.Abs(x)>600||Math.Abs(y)>600)
            throw new ArgumentException("Unproved near, wall or contact geometry.");
        if(a.OwnedRound!.BirthPalette!=_birthPalettes?[0] || b.OwnedRound!.BirthPalette!=_birthPalettes?[1])
            throw new ArgumentException("Changed root birth palette during round.");
        string digest=SourceOwnedRound.Digest(a,b,random);
        FighterState Seat(SourceActualNeutralHostState h,int id)=>
            (h with{OwnedRound=h.OwnedRound! with{PairDigest=digest}}).Project(id,id==_foreignSeat?source.Foreign!.SourceLife:source.SourceLife);
        source.ValidateMatch(a,b);
        var one=Seat(a,0);
        var two=Seat(b,1);
        var outcome=a.OwnedRound?.Match?.Clock.Over==true?
            RoundState.FromFinalHealth(RoundState.InProgress,one.Health,two.Health):RoundState.InProgress;
        var next=new BattleState(a.Frame,[one,two],BattleState.CurrentStateVersion,outcome){SourceRandom=random};
        next.ValidateActualNeutralHost();
        return next;
    }

    private BattleStepResult StepOwnedBattle(BattleState state,FrameInput input)
    {
        state.ValidateActualNeutralHost();
        if(state.Frame!=input.Frame||state.Frame>=_ownedBattle!.BattleFrameLimit||
           state.Fighter(0).SourceActualNeutralHost is not {OwnedRound:not null} a ||
           state.Fighter(1).SourceActualNeutralHost is not {OwnedRound:not null} b)
            throw new ArgumentException("Missing first-round pair, bad input frame or time bound.");
        void CheckOwner(SourceActualNeutralHostState h,int seat)
        {
            bool foreign=seat==_foreignSeat;
            if(h.OwnedRound!.BirthPalette!=_birthPalettes?[seat]||
                _ownedBattle!.HasMatch!=(h.OwnedRound.Match!=null)||_ownedBattle.HasRoundSession!=(h.OwnedRound.Duel!=null)||
                _ownedBattle.HasCrossing!=(h.OwnedRound.Duel?.RollOwner!=null)||h.OwnedRound.Foreign!=foreign||_foreignSeat.HasValue!=(h.OwnedRound.MixedOwner!=null)||
                h.Root.Owner!=(foreign?_ownedBattle!.Foreign!:_ownedBattle!).Owner)
                throw new ArgumentException("First-round snapshot belongs to another roster.");
        }
        CheckOwner(a,0);
        CheckOwner(b,1);
        var random=new SourceRandomFrame(state.SourceRandom!.Value);
        List<SourceActualRequest> requests=[];
        var (one,two)=_ownedBattle!.RunBattle(a,b,input,random,requests);
        var next=CommitOwned(one,two,random.State);
        var events=requests.Select((r,i)=>new BattleEvent(input.Frame,input.Frame*BattleEvent.MaxEventsPerFrame+i,
            r.Kind switch{"start"=>BattleEventType.MoveStarted,"hitdef"=>BattleEventType.AttackActive,
                "sound"=>BattleEventType.SourceActualSoundRequested,"aux"=>BattleEventType.SourceActualAuxRequested,
                "payment"=>BattleEventType.Hit,"block"=>BattleEventType.Blocked,_=>throw new ArgumentException("Unknown battle event.")},
            r.Seat,r.Kind is "payment" or "block"?1-r.Seat:r.Seat,"source-state-"+r.State,r.Kind is "payment" or "block"?r.Group:0)
            {ActualSound=r.Kind=="sound"?new ActualSourceSoundCue(r.Group,r.Sample,r.Channel,r.Site):null,
             ActualAux=r.Aux}).ToList();
        if(next.Round.WinnerFighterId is int winner)
        {
            int first=input.Frame*BattleEvent.MaxEventsPerFrame+events.Count;
            events.Add(new(input.Frame,first,BattleEventType.Knockout,winner,1-winner,null,0));
            events.Add(new(input.Frame,first+1,BattleEventType.RoundEnded,winner,-1,null,(int)next.Round.Outcome));
        }
        if(events.Count>BattleEvent.MaxEventsPerFrame)throw new ArgumentException("Source action request capacity.");
        return new(state.Frame,next.Frame,input,next,events:events);
    }
}
