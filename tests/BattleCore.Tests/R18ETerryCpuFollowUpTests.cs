using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R18ETerryCpuFollowUpTests
{
    private static FighterDefinition Load(string mode)
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data/characters",
            $"terry98-mvp-d-{mode}", $"{mode}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    [Theory]
    [InlineData(0, false)] [InlineData(0, true)] [InlineData(1, false)] [InlineData(1, true)]
    public void CpuMowConfirmsBothLinksWithoutScriptedHumanInputs(int seat, bool strong)
    {
        var h = new R18CMowTests.Harness(seat, strong, 44, wall: true);
        var def = Load("mode2");
        var roster = new FightRoster(def, def, usePlayerRecoveryRules: true);
        var ai = new AiController(AiDifficultyProfile.For(AiDifficulty.Normal));
        h.Launch(); // Isolate execution after both real commands have entered the shared move.
        var policy = new AiPolicyState(h.State.Frame, 0x718u, def.FighterId);
        var snapshots = new List<string>();
        for (int i = 0; i < 130 && h.Action != 0; i++)
        {
            var now = new AiObservation(h.State, roster, seat);
            var action = ai.Decide(now, policy);
            var retry = ai.Decide(now, policy);
            Assert.Equal(action.Bits, retry.Bits);
            Assert.True(action.State.ContentEquals(retry.State));
            if(h.Actor.HitstopRemainingFrames is 0 or 1 || action.Bits != InputBits.None)
                snapshots.Add($"{h.Action}:{h.Actor.MoveElapsedFrames} HS={h.Actor.HitstopRemainingFrames} H={h.Actor.HitConfirmFrame} x={h.Actor.PositionX},{now.Opponent.PositionX} target={now.Opponent.LogicState} input={action.Bits}");
            h.Step(action.Bits);
            policy = action.State;
            if (h.Action == 1552) break;
        }
        Assert.True(h.States.SequenceEqual(new[] { strong ? 1560 : 1550, strong ? 1561 : 1551, 1552 }), string.Join("\n",snapshots));
        Assert.Contains(h.Events, e => e.Type == BattleEventType.Hit && e.MoveId == $"TerryMowCharge{(strong ? 1560 : 1550)}");
        Assert.Contains(h.Events, e => e.Type == BattleEventType.Hit && e.MoveId == $"TerryMowCharge{(strong ? 1561 : 1551)}");
        for(int i=0;i<50;i++)h.Step();
        Assert.Contains(h.Events, e => e.Type == BattleEventType.Hit && e.MoveId == "TerryMowCharge1552");
    }

    [Theory]
    [InlineData(0, false, true)] [InlineData(1, true, true)]
    [InlineData(0, false, false)] [InlineData(1, true, false)]
    public void CpuMowDoesNotDeriveOnRootGuardOrWhiff(int seat, bool strong, bool guard)
    {
        var h = new R18CMowTests.Harness(seat, strong, guard ? 38 : 420, wall: guard);
        h.HoldingGuard = guard;
        var def = Load("mode2");
        var roster = new FightRoster(def, def, usePlayerRecoveryRules: true);
        var ai = new AiController(AiDifficultyProfile.For(AiDifficulty.Normal));
        h.Launch();
        var policy = new AiPolicyState(h.State.Frame, 0x718u, def.FighterId);
        for (int i = 0; i < 100 && h.Action != 0; i++)
        {
            var action = ai.Decide(new AiObservation(h.State, roster, seat), policy);
            h.Step(action.Bits); policy = action.State;
        }
        Assert.Equal(new[] { strong ? 1560 : 1550 }, h.States);
        Assert.Equal(guard, h.Events.Any(e => e.Type == BattleEventType.Blocked));
        Assert.DoesNotContain(h.Events, e => e.Type == BattleEventType.Hit);
    }

    [Theory]
    [InlineData("mode2", 0, false, true)] [InlineData("mode2", 1, false, true)]
    [InlineData("mode2", 0, true, false)] [InlineData("default", 1, false, false)]
    public void CpuBrakesOnlyMode2WeakDunkWhileHumanNeutralStillDives(string mode, int seat, bool strong, bool brakes)
    {
        var f = Load(mode);
        var roster = new FightRoster(f, f, usePlayerRecoveryRules: true);
        var sim = new BattleSimulation(roster, new StageDefinition(-1000,1000,0,32));
        var start = new BattleState(0, [FighterState.Create(0,1000,-320,Facing.Right), FighterState.Create(1,1000,320,Facing.Left)],
            BattleState.CurrentStateVersion);
        InputBits forward = seat == 0 ? InputBits.Right : InputBits.Left;
        var root = start;
        foreach (var bits in new [] { forward, InputBits.Down, InputBits.Down | forward | (strong ? InputBits.HeavyKick : InputBits.LightKick) })
            root = Step(root, bits);
        Assert.Equal("TerryPowerDunk" + (mode=="default" ? (strong?1410:1400) : (strong?1460:1450)), root.Fighter(seat).MoveId);
        var ai = new AiController(AiDifficultyProfile.For(AiDifficulty.Normal));
        var policy = new AiPolicyState(root.Frame, 0x718u, f.FighterId);
        var cpu = root; var human = root;
        var aiBrakes = false; var humanAir = false;
        var brakeAt = -1;
        for (int t=1;t<=13;t++)
        {
            var action = ai.Decide(new AiObservation(cpu, roster, seat), policy);
            cpu=Step(cpu,action.Bits); policy=action.State;
            human=Step(human,InputBits.None);
            humanAir|=human.Fighter(seat).AuthoredAirMotion;
            if(cpu.Fighter(seat).MoveId=="TerryPowerDunk1455" && !aiBrakes) { aiBrakes=true; brakeAt=t; }
            Assert.NotEqual("TerryPowerDunk1455",human.Fighter(seat).MoveId);
        }
        Assert.True(humanAir);
        Assert.Equal(brakes,aiBrakes);
        Assert.Equal(brakes ? 7 : -1,brakeAt);

        BattleState Step(BattleState s,InputBits b) =>
            sim.Step(s,new FrameInput(s.Frame,seat==0?b:InputBits.None,seat==1?b:InputBits.None)).State;
    }
}
