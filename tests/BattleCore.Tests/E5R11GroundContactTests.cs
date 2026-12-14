using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class E5R11GroundContactTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (string mode in new[] { "default", "mode2" })
        foreach (int seat in new[] { 0, 1 })
        foreach (int distance in new[] { 30, 70 })
        foreach (string target in new[] { "down", "bounce", "fall" })
            yield return new object[] { mode, seat, distance, target };
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Player5C_RejectsSourceLyingStatesButAllowsAirFall(string mode, int seat, int distance, string target)
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            $"../../../../../data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json"));
        var fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var fighters = new[] { FighterState.Create(0, 1000, 0, Facing.Right),
            FighterState.Create(1, 1000, distance, Facing.Left) };
        var reaction = new LaunchReactionProfile(4, FixedPoint.FromFraction(3, 4),
            FixedPoint.FromFraction(7, 2), FixedPoint.FromFraction(1, 2), 13, 25, 8, 3, 2);
        fighters[1-seat] = fighters[1-seat] with
        {
            LogicState = target == "down" ? FighterLogicState.Knockdown : FighterLogicState.AirHitstun,
            StunRemainingFrames = target == "down" ? 80 : 0,
            PositionY = FixedPoint.FromInt(target == "fall" ? 35 : 0),
            VelocityY = target == "fall" ? FixedPoint.FromInt(3) : target == "bounce" ? FixedPoint.FromInt(3) : FixedPoint.Zero,
            LandingKnockdownFrames = target == "fall" ? 20 : 0,
            LandingWakeupFrames = target == "fall" ? 25 : 0,
            LaunchReaction = target == "bounce" ? new LaunchReactionState(reaction, LaunchReactionPhase.Bounce, 1) : null,
        };
        var state = new BattleState(0, fighters, BattleState.CurrentStateVersion);
        var seen = new HashSet<string>();
        for (int tick = 0; tick < 40; tick++)
        {
            InputBits press = tick < 2 ? InputBits.HeavyPunch : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame, seat == 0 ? press : InputBits.None,
                seat == 1 ? press : InputBits.None)).State;
            if (state.Fighter(seat).MoveId is { } move) seen.Add(move);
        }
        Assert.Contains(seen, id => id.StartsWith("TerryStandHeavyPunch"));
        if (target == "fall") Assert.True(state.Fighter(1-seat).Health < 1000, "Legal air-fall follow-up must actually connect.");
        else Assert.Equal(1000, state.Fighter(1-seat).Health);
    }
}
