using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>F44 RED specifications. No target records are supplied by this fixture.
/// SourceTargets is a proposed checkpoint observation surface, not an implemented API.
/// These tests must stay red until authoritative registration and its lifetime are proved.</summary>
public sealed class R19F44TargetRegistrationTests
{
    static BattleSimulation Game()
    {
        var strike = new MoveDefinition("strike", "strike", 1, 5, 12,
            attacks: [new(28, 28, 26, 26, damage: 11, guardDamage: 0,
                hitstunFrames: 8, blockstunFrames: 8, hitstopFrames: 2, contactGroup: 1)]);
        var immune = new MoveDefinition("immune", "immune", 1, 15, 2, invulnerableFrames: 16);
        var fighter = new FighterDefinition("f44-owned", [
            new("strike", [], InputBits.LightPunch), new("immune", [], InputBits.HeavyPunch)],
            [strike, immune], allowStrikeClash: false);
        return new(new FightRoster(fighter, fighter), new StageDefinition(-640, 640, 0, 1));
    }

    static BattleState Start(int seat, bool far)
    {
        int sign = seat == 0 ? 1 : -1;
        var fighters = new FighterState[2];
        fighters[seat] = FighterState.Create(seat, 1000, 0, sign > 0 ? Facing.Right : Facing.Left);
        fighters[1-seat] = FighterState.Create(1-seat, 1000, (far ? 400 : 42)*sign,
            sign > 0 ? Facing.Left : Facing.Right);
        return new(0, fighters, BattleState.CurrentStateVersion);
    }

    static JsonElement Targets(BattleState state)
    {
        using var doc = JsonDocument.Parse(BattleCheckpoint.Write(state));
        Assert.True(doc.RootElement.TryGetProperty("SourceTargets", out var targets),
            "F44 RED: the actual BattleCore checkpoint has no authoritative SourceTargets domain; contact receipts cannot substitute for targets.");
        return targets.Clone();
    }

    [Theory]
    [InlineData(0, "hit")] [InlineData(1, "hit")]
    [InlineData(0, "zero-guard")] [InlineData(1, "zero-guard")]
    [InlineData(0, "whiff")] [InlineData(1, "whiff")]
    [InlineData(0, "immune")] [InlineData(1, "immune")]
    public void ActualSettlementDeterminesTargetRegistration(int seat, string scenario)
    {
        var sim = Game(); var clone = Game(); var state = Start(seat, scenario == "whiff");
        var fork = BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        BattleState? firstContact = null;
        int contactCount = 0, settlementCount = 0;
        for (int tick = 0; tick < 40; tick++)
        {
            fork = BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            InputBits own = tick == 0 ? InputBits.LightPunch : 0;
            InputBits other = scenario == "zero-guard" ? (seat == 0 ? InputBits.Right : InputBits.Left)
                : scenario == "immune" && tick == 0 ? InputBits.HeavyPunch : 0;
            var input = new FrameInput(state.Frame, seat == 0 ? own : other, seat == 1 ? own : other);
            var a = sim.Step(state, input); var b = clone.Step(fork, input);
            state = a.State; fork = b.State;
            Assert.Equal(a.Contacts.ToArray(), b.Contacts.ToArray());
            Assert.Equal(a.ObjectContacts.ToArray(), b.ObjectContacts.ToArray());
            Assert.Equal(a.Events.ToArray(), b.Events.ToArray());
            Assert.Equal(BattleCheckpoint.Write(state), BattleCheckpoint.Write(fork));
            contactCount += a.Contacts.Count;
            settlementCount += a.Events.Count(e => e.Type is BattleEventType.Hit or BattleEventType.Blocked);
            if (a.Contacts.Count > 0) firstContact ??= state;
        }
        bool accepted = scenario is "hit" or "zero-guard";
        Assert.Equal(accepted ? 1 : 0, settlementCount);
        Assert.Equal(accepted ? 7 : 0, contactCount); // raw overlap candidates include hitstop; settlement is distinct
        Assert.Equal(scenario == "hit" ? 989 : 1000, state.Fighter(1-seat).Health);
        if (accepted)
        {
            Assert.NotNull(firstContact);
            Assert.Equal(scenario == "hit" ? FighterLogicState.Hitstun : FighterLogicState.Blockstun,
                firstContact.Fighter(1-seat).LogicState);
        }
        // The whole real fight and checkpoint replay above run before the RED assertion.
        // An absent domain must also fail the negative cases, never count as an empty target set.
        var targets = Targets(firstContact ?? state);
        Assert.Equal(accepted ? 1 : 0, targets.GetArrayLength());
        if (accepted)
        {
            var entry = targets[0];
            Assert.Equal(seat, entry.GetProperty("AttackerSeat").GetInt32());
            Assert.Equal(0, entry.GetProperty("AttackerInstanceId").GetInt32());
            Assert.Equal(1-seat, entry.GetProperty("TargetSeat").GetInt32());
            Assert.Equal(0, entry.GetProperty("TargetInstanceId").GetInt32());
        }
        Assert.Equal(0, Targets(state).GetArrayLength());
    }
}
