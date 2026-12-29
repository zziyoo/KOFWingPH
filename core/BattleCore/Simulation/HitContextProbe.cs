using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

// Internal, opt-in contact instrument. Never attached by a loader, registry
// or match host. Source -2 #8 is unresolved, so no original move is installed.
internal sealed class HitContextProbe
{
    internal readonly int Seat;
    internal readonly int Palette;
    internal readonly FightRoster Roster;
    private readonly Dictionary<(int Action,int Element),FighterDefinition> _poses;
    internal const InputBits Recovery = InputBits.LightPunch | InputBits.LightKick;

    internal HitContextProbe(FightRoster roster, int seat, int palette,
        Dictionary<(int,int),FighterDefinition> poses)
    {
        if (seat is not (0 or 1) || palette is not (11 or 12) || roster.Fighter(seat).Moves.Count!=0 ||
            roster.Fighter(seat).Commands.Count!=0 || roster.UsePlayerRecoveryRules)
            throw new ArgumentException("Requires a passive human receiver.");
        var move=roster.Fighter(1-seat).Moves.Single();
        if (move.Attacks.Count!=23 || move.StartupFrames!=SourceHitContext.FirstActive ||
            move.ActiveFrames!=61 || move.Projectiles.Count!=0 || move.Throws.Count!=0 ||
            move.SourceProgram!=null || move.Reversals.Count!=0)
            throw new ArgumentException("Only the isolated contact rig is supported.");
        foreach (var (a,i) in move.Attacks.Select((a,i)=>(a,i)))
        {
            if (a.ContactGroup!=i+1 || a.FirstActiveFrame+move.StartupFrames!=SourceHitContext.Windows[i] || a.FirstActiveFrame!=a.LastActiveFrame ||
                a.HitstunFrames!=19 || a.Damage!=SourceHitContext.ScaledDamage(i) ||
                a.ResolveMeleeHitstop(false)!=new HitstopPair(0,1))
                throw new ArgumentException("Unexpected contact definition.");
        }
        Seat=seat;
        Palette=palette;
        Roster=roster;
        _poses=new(poses);
    }

    internal FighterDefinition CollisionPose(int seat,HitRoot pose)
    {
        if (seat!=Seat || _poses.Count==0) return Roster.Fighter(seat);
        // Local AIR before end-of-tick advancement. Positive source Y is down.
        var definition=_poses[(pose.Action,pose.Element)];
        if (pose.FallPosition==0) return definition;
        var drop=Numerics.FixedPoint.FromFraction(pose.FallPosition,100);
        var boxes=definition.GroundHurtboxes!.Standing.Select(b=>
            new FixedRect(b.MinX,b.MaxX,b.MinY-drop,b.MaxY-drop)).ToArray();
        return new FighterDefinition("receiver",[],[],groundHurtboxes:
            new GroundHurtboxes(boxes,boxes,hitstun:boxes,hitstunRecoveryFrames:19));
    }

    internal void RequireFrame(BattleState state,FrameInput input)
    {
        var f=state.Fighter(Seat);
        var previous=f.HitContext;
        if (state.Frame>SourceHitContext.LastObservation || state.StateVersion!=BattleState.CurrentStateVersion ||
            state.Round.IsFinished || state.RoundOutro.IsActive || state.ScriptedPause.IsActive ||
            state.SuperPause.IsActive || state.SourceOpening!=null || state.SourceObjects!=null ||
            state.ThrowLock!=null || state.PendingThrow!=null || state.RoundTimerRemainingFrames!=null ||
            state.Projectiles.Count!=0 || state.SourceRandom!=null || state.SourceGameTimeBase!=null ||
            state.Fighters.Any(x=>x.MaxHealth!=1000 || x.Health<=0 || x.HitstopRemainingFrames!=0 ||
                x.SourceLiteral!=null || x.SourceNeutral!=null || x.SourceAction!=null || x.MaxModeActive) ||
            state.Fighter(1-Seat).HitContext!=null ||
            input.ForPlayer(1-Seat)!=(state.Frame==0 ? InputBits.LightPunch : 0) ||
            input.ForPlayer(Seat) is not (InputBits.None or Recovery))
            throw new NotSupportedException("Unobserved contact host, freeze or input.");
        if (state.Frame==0)
        {
            SourceHitContext.Near(state);
            if (state.Fighters.Any(x=>x.HitContext!=null || x.Health!=1000 || x.Combo.IsActive ||
                x.LogicState!=FighterLogicState.Standing || x.MoveId!=null))
                throw new ArgumentException("A fresh contact probe cannot import history.");
            return;
        }
        SourceHitContext.Validate(state);
        if (previous==null || previous.Palette!=Palette || previous.Seat!=Seat ||
            previous.SourceBoxes!=(_poses.Count!=0) || state.Fighter(1-Seat).MoveId!=Roster.Fighter(1-Seat).Moves[0].MoveId)
            throw new ArgumentException("Wrong contact host.");
    }

    internal HitDecision Begin(BattleState state,FrameInput input)
    {
        var owner=state.Fighter(Seat);
        return HitDecision.Evaluate(owner.HitContext?.Root ?? HitRoot.Standing,Palette,
            owner.Health,input.ForPlayer(Seat)==Recovery);
    }

    internal void Commit(BattleState state,FighterState[] fighters,HitDecision tick,
        int damage,int shake,int group)
    {
        var owner=fighters[Seat];
        var prior=state.Fighter(Seat).HitContext ?? new SourceHitContext(Seat,Palette,0,null,_poses.Count!=0,HitRoot.Standing);
        if (damage!=0 && (group!=prior.Root.Hits+1 || owner.Combo.Count!=group ||
            owner.Combo.AttackerId!=1-Seat || owner.LastHitContactGroups!=(1u<<group)-1))
            throw new NotSupportedException("Cannot assume scaling after a missed or unrelated strike.");
        if ((damage!=0)!=(SourceHitContext.Near(state) && SourceHitContext.Windows.Contains(state.Frame)))
            throw new NotSupportedException("Observed collision differs from the supported source window.");
        var context=prior.Commit(state.Frame,tick,damage,shake);
        fighters[Seat]=owner with { HitContext=context };
    }
}
