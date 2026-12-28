using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private SourceOpeningGraphHost? _openingGraph {get;init;}
    public static BattleSimulation ForSourceOpeningGraph(SourceOpeningGraphHost graph,StageDefinition stage)
    {
        ArgumentNullException.ThrowIfNull(graph);ArgumentNullException.ThrowIfNull(stage);
        // Exact native quiet fixture arena, not a generic stage alias.
        if(stage.MinX!=FixedPoint.FromInt(-SourceOpeningGraphHost.ArenaEdge)||stage.MaxX!=FixedPoint.FromInt(SourceOpeningGraphHost.ArenaEdge)||
            stage.GroundY!=FixedPoint.Zero||stage.MinimumFighterSeparation>FixedPoint.FromInt(80)||stage.MaximumFighterSeparation!=null)
            throw new ArgumentException("Unproved source opening mirror arena.");
        var carrier=new FighterDefinition("HiddenSourceOpeningGraphCarrier",[],[]);
        return new BattleSimulation(new FightRoster(carrier,carrier),stage,manageSourceTargets:false){_openingGraph=graph};
    }
    private static FighterState[] OpeningGraphProjection(SourceOpeningGraphState g)=>
        g.Roots.Select(r=>new FighterState(r.Seat,1000,r.Life,r.Motion is {} motion?SourceFloat32.Project(BitConverter.SingleToUInt32Bits(motion.X)):FixedPoint.FromInt(r.Seat==0?-SourceOpeningGraphHost.StartOffset:SourceOpeningGraphHost.StartOffset),FixedPoint.Zero,
            r.Seat==0?Facing.Right:Facing.Left,LogicState:FighterLogicState.Standing,
            // Ground carrier has no horizontal velocity; native velocity stays in the exclusive source graph.
            VelocityX:FixedPoint.Zero,LogicStateTicks:g.Session.Persistent!.Roots.Single(c=>c.Seat==r.Seat).Time,Power:r.Power)).ToArray();
    internal static void ValidateOpeningGraphHost(BattleState state)
    {
        if(state.SourceOpeningGraph is not {} g)return;
        SourceOpeningGraphHost.ValidateEnvelope(g,state.Frame);
        if(state.StateVersion!=BattleState.CurrentStateVersion||state.Round!=RoundState.InProgress||state.RoundOutro.IsActive||
            state.ScriptedPause.IsActive||state.SuperPause.IsActive||state.SourceObjects!=null||
            state.Projectiles.Count!=0||state.NextProjectileId!=1||state.PendingThrow!=null||state.ThrowLock!=null||
            state.RootThrow!=null||state.ImportedThrow!=null||state.NormalThrow!=null||
            state.TargetAcquisitions!=null||state.SourceTargets!=null||state.SourceTargetedBy!=null||
            state.SourceTargetRoundSerial!=null||state.SourceTargetSelection!=null||state.SourceOpening!=null||
            state.SourceGameTimeBase!=null||state.RoundTimerRemainingFrames!=null||state.SourceRandom!=g.Random||
            !state.Fighters.SequenceEqual(OpeningGraphProjection(g)))
            throw new ArgumentException("Source graph requires its exclusive quiet fighter projection.");
    }
    private static BattleState OpeningGraphState(SourceOpeningGraphState g)
    {
        var state=new BattleState(g.Session.Persistent!.Tick,OpeningGraphProjection(g),BattleState.CurrentStateVersion)
            {SourceRandom=g.Random,SourceOpeningGraph=g};
        ValidateOpeningGraphHost(state);return state;
    }
    public BattleState CreateSourceOpeningGraphStart(int seed,int palette0,int palette1)=>
        OpeningGraphState((_openingGraph??throw new ArgumentException("No source opening graph host.")).Start(seed,palette0,palette1));
    private BattleStepResult StepOpeningGraph(BattleState state,FrameInput input)
    {
        ValidateOpeningGraphHost(state);
        if(input.Frame!=state.Frame||state.SourceOpeningGraph is not {} g)
            throw new ArgumentException("Foreign source opening graph state or frame.");
        var step=_openingGraph!.Step(g,input);var next=OpeningGraphState(step.After);
        return new(state.Frame,next.Frame,input,next){OpeningGraphSchedule=step};
    }
}
