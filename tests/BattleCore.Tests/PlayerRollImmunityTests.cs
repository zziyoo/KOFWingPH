using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class PlayerRollImmunityTests
{
    public static IEnumerable<object[]> Rolls()
    {
        foreach (string profile in new[] { "default", "mode2" })
        foreach (string id in new[] { "TerryDodgeForward700N", "TerryDodgeForward700", "TerryDodgeBack710",
                                      "TerryGuardCancelForward700", "TerryGuardCancelBack710" })
            yield return new object[] { profile, id };
    }

    private static FighterDefinition Load(string profile)
    {
        string file = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "characters", $"terry98-mvp-d-{profile}", $"{profile}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(file), file);
    }

    [Theory, MemberData(nameof(Rolls))]
    public void PlayerAb_ActionClockProtectsFirst25TicksButNotRecognitionWaitOrRecovery(string profile, string id)
    {
        FighterDefinition f = Load(profile);
        MoveDefinition move = f.FindMoveById(id)!;
        var sim = new BattleSimulation(new FightRoster(f, f));
        bool gc = move.GuardCancel is not null;
        var player = FighterState.Create(0, 1000, -40, Facing.Right) with { Power = 2000 };
        if (gc) player = player with { LogicState = FighterLogicState.Blockstun,
            StunRemainingFrames = 20, LogicStateTicks = 2 };
        var state = new BattleState(0, new[] { player, FighterState.Create(1, 1000, 40, Facing.Left) },
            BattleState.CurrentStateVersion);
        InputBits dir = move.CommandId switch
        {
            "DodgeForward" => InputBits.Right, "DodgeBack" => InputBits.Left, _ => InputBits.None,
        };
        // Neutral AB waits for the four-tick ABC chord window before the move starts.
        int chordWait = move.CommandId == "DodgeNeutral" ? 4 : 0;
        for (int frame = 0; frame < chordWait + move.TotalFrames; frame++)
        {
            state = sim.Step(state, new FrameInput(frame,
                frame <= chordWait ? dir | InputBits.LightPunch | InputBits.LightKick : InputBits.None, InputBits.None)).State;
            var roll = state.Fighter(0);
            if (frame < chordWait)
            {
                Assert.Null(roll.MoveId);
                Assert.False(BattleSimulation.IsMoveInvulnerable(f, roll, HitImmunity.Strike));
                Assert.False(BattleSimulation.IsMoveInvulnerable(f, roll, HitImmunity.Projectile));
                continue;
            }
            int i = frame - chordWait;
            Assert.Equal(id, roll.MoveId);
            Assert.Equal(i, roll.MoveElapsedFrames);
            Assert.Equal(gc ? 1000 : 2000, roll.Power);
            bool active = i is >= 8 and <= 24;
            Assert.Equal(active, roll.LogicState == FighterLogicState.Active);
            Assert.Equal(i < 25, BattleSimulation.IsMoveInvulnerable(f, roll, HitImmunity.Strike));
            Assert.Equal(i < 25, BattleSimulation.IsMoveInvulnerable(f, roll, HitImmunity.Projectile));
            Assert.False(BattleSimulation.IsMoveInvulnerable(f, roll, HitImmunity.Throw));
            Assert.NotEmpty(FighterBoxes.GetHurtboxes(roll, f)); // Geometry survives the contact gate.
        }
        if (!gc && dir != InputBits.Left)
            Assert.True(state.Fighter(0).PositionX > state.Fighter(1).PositionX);
    }

    [Theory, MemberData(nameof(Rolls))]
    public void PlayerAb_StrikeAndWaveCannotHitDuringStartupOrActive_CanHitRecovery(string profile, string id)
    {
        var fighter = Load(profile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var roll = fighter.FindMoveById(id)!;
        var jab = fighter.FindMoveById("TerryStandLightPunch205")!;
        var wave = fighter.FindMoveById(profile == "default" ? "TerryPowerWave1000" : "TerryPowerWave1050")!;
        var projectile = Assert.Single(wave.Projectiles);
        foreach (int tick in Enumerable.Range(1, roll.TotalFrames-1))
        {
            var target = BeforeTick(roll, tick);
            bool immune = tick < 25;
            var owner = FighterState.Create(0, 1000, -17, Facing.Right);
            var punch = owner with { MoveId = jab.MoveId, LogicState = FighterLogicState.Startup,
                MoveElapsedFrames = jab.StartupFrames-1, MoveStartedFrame = 101-jab.StartupFrames,
                PhaseRemainingFrames = 1 };
            var hit = sim.Step(new BattleState(100, new[] { punch, target }, BattleState.CurrentStateVersion),
                FrameInput.Empty(100));
            Assert.Equal(immune, hit.State.Fighter(1).Health == 1000);
            var entity = new ProjectileState(1, 0, projectile.ProjectileTypeId, wave.MoveId,
                FixedPoint.FromInt(profile == "default" ? -17 : 32), FixedPoint.Zero,
                projectile.SpeedX, FixedPoint.Zero, projectile.LifetimeFrames, Facing.Right);
            var shot = sim.Step(new BattleState(100, new[] { owner, target }, BattleState.CurrentStateVersion,
                projectiles: new[] { entity }, nextProjectileId: 2), FrameInput.Empty(100));
            Assert.Equal(immune, shot.State.Fighter(1).Health == 1000);
            Assert.Equal(!immune, shot.Events.Any(e => e.Type == BattleEventType.ProjectileHit));
        }
    }

    [Theory, MemberData(nameof(Rolls))]
    public void PlayerAb_RealPunchAndKickThrowsStillCaptureFromFirstActionTick(string profile, string id)
    {
        var fighter = Load(profile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var roll = fighter.FindMoveById(id)!;
        foreach (string throwId in new[] { "TerryHeavyPunchThrow800", "TerryHeavyKickThrow805" })
        foreach (int tick in Enumerable.Range(0, 25))
        {
            var grab = fighter.FindMoveById(throwId)!;
            var (frame, defender, ab) = tick == 0 ? BeforeEntry(sim, roll)
                : (100, BeforeTick(roll, tick), InputBits.None);
            var owner = FighterState.Create(0, 1000, -17, Facing.Right) with
            {
                MoveId = throwId, LogicState = FighterLogicState.Startup,
                MoveStartedFrame = frame + 1 - grab.StartupFrames, MoveElapsedFrames = grab.StartupFrames - 1,
                PhaseRemainingFrames = 1,
            };
            var before = new BattleState(frame, new[] { owner, defender }, BattleState.CurrentStateVersion);
            var result = sim.Step(before, new FrameInput(frame, InputBits.None, ab));
            Assert.Equal(FighterLogicState.Thrown, result.State.Fighter(1).LogicState);
        }
    }

    [Theory, MemberData(nameof(Rolls))]
    public void PlayerAb_FirstActionTickAlreadyBlocksRealJab(string profile, string id)
    {
        var fighter = Load(profile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var roll = fighter.FindMoveById(id)!;
        var jab = fighter.FindMoveById("TerryStandLightPunch205")!;
        var (frame, defender, ab) = BeforeEntry(sim, roll);
        var owner = FighterState.Create(0, 1000, -17, Facing.Right) with
        {
            MoveId = jab.MoveId, LogicState = FighterLogicState.Startup,
            MoveStartedFrame = frame + 1 - jab.StartupFrames, MoveElapsedFrames = jab.StartupFrames - 1,
            PhaseRemainingFrames = 1,
        };
        var before = new BattleState(frame, new[] { owner, defender }, BattleState.CurrentStateVersion);
        var after = sim.Step(before, new FrameInput(frame, InputBits.None, ab)).State.Fighter(1);
        Assert.Equal(1000, after.Health);
        Assert.Equal(id, after.MoveId);
        Assert.Equal(0, after.MoveElapsedFrames);
    }

    [Theory, MemberData(nameof(Rolls))]
    public void PlayerAb_FirstActionTickAlreadyBlocksRealWave(string profile, string id)
    {
        var fighter = Load(profile);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var roll = fighter.FindMoveById(id)!;
        var wave = fighter.FindMoveById(profile == "default" ? "TerryPowerWave1000" : "TerryPowerWave1050")!;
        var projectile = Assert.Single(wave.Projectiles);
        var (frame, defender, ab) = BeforeEntry(sim, roll);
        var owner = FighterState.Create(0, 1000, -17, Facing.Right);
        var entity = new ProjectileState(1, 0, projectile.ProjectileTypeId, wave.MoveId,
            FixedPoint.FromInt(profile == "default" ? -17 : 32), FixedPoint.Zero,
            projectile.SpeedX, FixedPoint.Zero, projectile.LifetimeFrames, Facing.Right);
        var before = new BattleState(frame, new[] { owner, defender }, BattleState.CurrentStateVersion,
            projectiles: new[] { entity }, nextProjectileId: 2);
        var after = sim.Step(before, new FrameInput(frame, InputBits.None, ab));
        Assert.Equal(1000, after.State.Fighter(1).Health);
        Assert.DoesNotContain(after.Events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal(id, after.State.Fighter(1).MoveId);
        Assert.Equal(0, after.State.Fighter(1).MoveElapsedFrames);
    }

    private static (int Frame, FighterState Defender, InputBits Input) BeforeEntry(
        BattleSimulation sim, MoveDefinition roll)
    {
        var defender = FighterState.Create(1, 1000, 17, Facing.Left) with { Power = 2000 };
        if (roll.GuardCancel is not null)
            defender = defender with { LogicState = FighterLogicState.Blockstun, StunRemainingFrames = 20, LogicStateTicks = 2 };
        InputBits ab = InputBits.LightPunch | InputBits.LightKick;
        if (roll.CommandId == "DodgeForward") ab |= InputBits.Left;
        if (roll.CommandId == "DodgeBack") ab |= InputBits.Right;

        // Leave neutral AB's normal four-frame ABC recognition wait intact.
        const int start = 100;
        if (roll.CommandId != "DodgeNeutral")
            return (start, defender, ab);

        var before = new BattleState(start,
            new[] { FighterState.Create(0, 1000, -17, Facing.Right), defender }, BattleState.CurrentStateVersion);
        for (int i = 0; i < 4; i++)
        {
            before = sim.Step(before, new FrameInput(before.Frame, InputBits.None, ab)).State;
            Assert.Null(before.Fighter(1).MoveId);
        }
        return (before.Frame, before.Fighter(1), ab);
    }

    private static FighterState BeforeTick(MoveDefinition move, int tick)
    {
        int prev = tick - 1, activeEnd = move.StartupFrames + move.ActiveFrames;
        var (phase, end) = prev < move.StartupFrames ? (FighterLogicState.Startup, move.StartupFrames)
            : prev < activeEnd ? (FighterLogicState.Active, activeEnd)
            : (FighterLogicState.Recovery, move.TotalFrames);
        return FighterState.Create(1, 1000, 17, Facing.Left) with
        {
            MoveId = move.MoveId, MoveStartedFrame = 100-prev, MoveElapsedFrames = prev,
            LogicState = phase, PhaseRemainingFrames = end-prev,
        };
    }
}
