using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class E5R11FormationTests
{
    [Fact]
    public void GeyserFormation_UsesOneAnchorAndScaleAcrossSpawnTicks()
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "../../../../../data/characters/terry98-mvp-d-default/default.fighter.json"));
        var fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
        var move = fighter.Moves.Single(m => m.MoveId == "TerryMaxPowerGeyser3050");
        var stage = new StageDefinition(-200, 200, FixedPoint.Zero, 60);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter), stage);
        var state = new BattleState(0, new[] {
            FighterState.Create(0, 1000, 100, Facing.Right) with { Power = 3000 },
            FighterState.Create(1, 100000, 190, Facing.Left) }, BattleState.CurrentStateVersion);
        foreach (var bits in new[] { InputBits.Down, InputBits.Left,
                     InputBits.Right | InputBits.LightPunch | InputBits.HeavyPunch })
            state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;
        Assert.Equal(move.MoveId, state.Fighter(0).MoveId);
        var seen = new Dictionary<string, FixedPoint>();
        FixedPoint? anchor = null;
        for (int i = 0; i < 180; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            foreach (var projectile in state.Projectiles)
                seen.TryAdd(projectile.TypeId, projectile.PositionX);
            if (anchor is null && seen.Count > 0)
            {
                anchor = state.Fighter(0).PositionX;
                state = new BattleState(state.Frame,
                    new[] { state.Fighter(0) with { PositionX = anchor.Value - FixedPoint.FromInt(50) }, state.Fighter(1) },
                    state.StateVersion, state.Round, state.Projectiles, state.NextProjectileId);
            }
        }
        Assert.NotNull(anchor);
        Assert.Equal(move.Projectiles.Count, seen.Count);
        var max = move.Projectiles.Max(p => p.Hit.OffsetForward);
        foreach (var definition in move.Projectiles)
        {
            var expected = anchor.Value + definition.Hit.OffsetForward * (stage.MaxX-anchor.Value) / max;
            Assert.Equal(expected, seen[definition.ProjectileTypeId]);
        }
    }
}
