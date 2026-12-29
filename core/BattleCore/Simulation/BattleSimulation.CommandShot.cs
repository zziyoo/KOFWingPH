using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private static BattleStepResult AdvanceCommandStop(RootReversalPlan plan, BattleState state,
        FrameInput input, BattleStepResult result)
    {
        for (int seat = 0; seat < 2; seat++)
        {
            if (plan.Bank(seat).SourceBirth is not { Launch: not null } birth) continue;
            if (input.ForPlayer(0) != 0 || input.ForPlayer(1) != 0 || result.Events.Count != 0)
                throw new NotSupportedException("Only empty input on a suspended launch is proved.");
            var next = result.State;
            var fighters = next.Fighters.ToArray();
            var f = fighters[seat];
            var root = f.RootReversal!;
            var cmd = root.SourceCommands!;
            bool super = state.SuperPause.IsActive;
            var reason = super ? SourceObjectPause.Super : SourceObjectPause.Scripted;
            var writes = new List<RootParentWrite>();
            var children = birth.Execute(cmd, seat, state.Frame, root.Ctrl, false, writes, reason);
            if (writes.Count != 0) throw new NotSupportedException("Parent write during unproved stop.");
            var hold = new CommandLaunchHold(super, (cmd.LaunchHold?.Spent ?? 0) + 1);
            fighters[seat] = f with { RootReversal = root with { SourceCommands = children with {
                LaunchHold = hold,
                Impact = children.Impact is {} live ? live with { Passive = 0 } : null
            } } };
            var frozen = new BattleState(next.Frame, fighters, next.StateVersion, next.Round, next.Projectiles,
                next.NextProjectileId, next.RoundTimerRemainingFrames, scriptedPause: next.ScriptedPause,
                superPause: next.SuperPause);
            return new BattleStepResult(state.Frame, next.Frame, input, frozen);
        }
        return result;
    }
}
