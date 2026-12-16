using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class PlayerContinuousGuardTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (string profile in new[] { "default", "mode2" })
        foreach (bool mirrored in new[] { false, true })
        foreach ((string attack, string defense, bool blocks) in new[]
        {
            ("jab", "stand", true), ("jab", "crouch", true),
            ("jab", "release", false), ("jab", "toward", false), ("jab", "hitstun", false),
            ("wave", "stand", true), ("wave", "crouch", true), ("wave", "release", false), ("wave", "toward", false),
            ("sweep", "stand", false), ("sweep", "crouch", true),
        })
        {
            // Default profile's shipped timeline-wave guard retention intentionally
            // persists on released/forward input until the blockstun continuation ends.
            bool retainedWave = profile == "default" && attack == "wave" && defense is "release" or "toward";
            yield return new object[] { profile, mirrored, attack, defense, blocks || retainedWave };
        }
    }

    [Theory, MemberData(nameof(Cases))]
    public void NextIndependentContactRespectsCurrentBackAndHeightWhileAlreadyBlocking(
        string profile, bool mirrored, string attack, string defense, bool blocks)
    {
        string file = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "characters", $"terry98-mvp-d-{profile}", $"{profile}.fighter.json"));
        FighterDefinition f = FighterDataLoader.Load(File.ReadAllText(file), file);
        var sim = new BattleSimulation(new FightRoster(f, f));
        Facing facing = mirrored ? Facing.Left : Facing.Right;
        Facing defenderFacing = mirrored ? Facing.Right : Facing.Left;
        int x = mirrored ? 17 : -17;
        var attacker = FighterState.Create(0, 1000, x, facing);
        var defender = FighterState.Create(1, 1000, -x, defenderFacing) with
        {
            LogicState = defense == "hitstun" ? FighterLogicState.Hitstun : FighterLogicState.Blockstun,
            StunRemainingFrames = 8,
            GroundGuardCrouching = defense == "hitstun" ? null : defense != "crouch",
            LastHitAttackStartFrame = 85,
        };
        InputBits back = mirrored ? InputBits.Left : InputBits.Right;
        InputBits held = defense switch
        {
            "release" => InputBits.None,
            "toward" => mirrored ? InputBits.Right : InputBits.Left,
            "crouch" => back | InputBits.Down,
            _ => back,
        };
        ProjectileState[] entities = [];
        if (attack == "wave")
        {
            var move = f.FindMoveById(profile == "default" ? "TerryPowerWave1000" : "TerryPowerWave1050")!;
            var wave = Assert.Single(move.Projectiles);
            int spawn = (profile == "default" ? -17 : 32) * (mirrored ? -1 : 1);
            entities = [new ProjectileState(1, 0, wave.ProjectileTypeId, move.MoveId,
                FixedPoint.FromInt(spawn), FixedPoint.Zero, mirrored ? -wave.SpeedX : wave.SpeedX,
                FixedPoint.Zero, wave.LifetimeFrames, facing)];
        }
        else
        {
            var move = f.FindMoveById(attack == "sweep" ? "TerryCrouchHeavyKick440" : "TerryStandLightPunch205")!;
            attacker = attacker with
            {
                MoveId = move.MoveId, LogicState = FighterLogicState.Startup,
                MoveStartedFrame = 101 - move.StartupFrames, MoveElapsedFrames = move.StartupFrames - 1,
                PhaseRemainingFrames = 1,
            };
        }
        var before = new BattleState(100, [attacker, defender], BattleState.CurrentStateVersion,
            projectiles: entities, nextProjectileId: entities.Length+1);
        var result = sim.Step(before, new FrameInput(100, InputBits.None, held));
        BattleEventType expected = (attack, blocks) switch
        {
            ("wave", true) => BattleEventType.ProjectileBlocked,
            ("wave", false) => BattleEventType.ProjectileHit,
            (_, true) => BattleEventType.Blocked,
            _ => BattleEventType.Hit,
        };
        Assert.Contains(result.Events, e => e.Type == expected && e.TargetFighterId == 1);
        if (blocks)
        {
            Assert.Equal(FighterLogicState.Blockstun, result.State.Fighter(1).LogicState);
            Assert.Equal(defense != "stand", result.State.Fighter(1).GroundGuardCrouching);

        }
    }
}
