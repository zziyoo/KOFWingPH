using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.O2;
using Xunit;
using static NewKOF.BattleCore.Tests.ContactGroupContractTests;

namespace NewKOF.BattleCore.Tests;

public sealed class ContactSegmentCheckpointTests
{
    private static JsonNode Segmented(int first = 1)
    {
        var doc = Document();
        var attacks = doc["moves"]![0]!["attacks"]!;
        attacks[0]!["contactSegment"] = first;
        attacks[1]!["contactSegment"] = 2;
        attacks[2]!["contactSegment"] = 3;
        return doc;
    }

    [Fact]
    public void DefaultCheckpointsRetainTheOriginalBytesAndNoNewField()
    {
        // Captured with the unmodified 2899adfc engine running the public example.
        var old = Play(Start(Document()), 0, blockFirst: true);
        var bytes = BattleCheckpoint.Write(old[6].State);
        Assert.Equal("C4A8054BA82D079F0F269835B17B6CA9681927035BEEEC141A76207320FD9CBE",
            Convert.ToHexString(SHA256.HashData(bytes)));
        Assert.Equal(bytes, BattleCheckpoint.Write(BattleCheckpoint.Read(bytes)));
        Assert.Null(old[6].State.Fighter(1).SettledContactSegments);

        var explicitZero = Play(Start(SegmentedZero()), 0, blockFirst: true);
        foreach (var (a, b) in old.Zip(explicitZero))
            Assert.Equal(BattleCheckpoint.Write(a.State), BattleCheckpoint.Write(b.State));

        static JsonNode SegmentedZero()
        {
            var doc = Document();
            foreach (var attack in doc["moves"]![0]!["attacks"]!.AsArray()) attack!["contactSegment"] = 0;
            return doc;
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RollbackPreservesSeparateBlockAndHitMasksThroughTheNextExecution(int seat)
    {
        var doc = Segmented();
        var fighter = FighterDataLoader.LoadDocument(doc.ToJsonString(), "segmented").Definition;
        var live = Play(Start(doc), seat, blockFirst: true, repeat: true);
        Assert.Equal(new[] { 2, 17, 11 }, Settled(live).Select(e => e.Amount));
        var blocked = live[6].State.Fighter(1 - seat);
        var hit = live[15].State.Fighter(1 - seat);
        Assert.Equal(1u, blocked.SettledContactSegments);
        Assert.Equal(0u, blocked.LastHitContactGroups);
        Assert.Equal(3u, hit.SettledContactSegments);
        Assert.Equal(0x80000000u, hit.LastHitContactGroups);
        Assert.Equal(1u, live[46].State.Fighter(1 - seat).SettledContactSegments);

        foreach (int frame in new[] { 6, 15 })
        {
            var bytes = BattleCheckpoint.Write(live[frame].State);
            var state = BattleCheckpoint.Read(bytes);
            Assert.Equal(bytes, BattleCheckpoint.Write(state));
            var fork = new BattleSimulation(new FightRoster(fighter, fighter));
            foreach (var original in live.Skip(frame + 1))
            {
                var replay = fork.Step(state, original.Input);
                Assert.Equal(original.Events, replay.Events);
                Assert.Equal(original.ContactBoxes, replay.ContactBoxes);
                Assert.Equal(BattleCheckpoint.Write(original.State), BattleCheckpoint.Write(replay.State));
                state = replay.State;
            }
        }
    }

    [Fact]
    public void SegmentIdentityIsHashedAndCannotBeSilentlyDropped()
    {
        var a = Play(Start(Segmented()), 0, blockFirst: true)[6];
        var b = Play(Start(Segmented(31)), 0, blockFirst: true)[6];
        Assert.Equal(a.Events, b.Events);
        var bytes = BattleCheckpoint.Write(a.State);
        var other = BattleCheckpoint.Write(b.State);
        Assert.NotEqual(SHA256.HashData(bytes), SHA256.HashData(other));
        Assert.Equal(1u << 30, BattleCheckpoint.Read(other).Fighter(1).SettledContactSegments);
        Assert.Throws<NotSupportedException>(() =>
            JsonSerializer.SerializeToUtf8Bytes(a.State.Fighter(1), ReplayV29.Fields));

        var wire = JsonNode.Parse(bytes)!;
        var target = wire["Fighters"]![1]!["State"]!.AsObject();
        Assert.True(target.Remove("SettledContactSegments"));
        Assert.Throws<JsonException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)));
        target["SettledContactSegments"] = 0;
        Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SwitchingSidesDoesNotResetTheTargetOrAnAlreadyConsumedSegment(bool blocked)
    {
        var doc = Segmented();
        doc["moves"]![0]!["attacks"]![1]!["contactSegment"] = 1;
        doc["moves"]![0]!["contactResetTicks"] = new JsonArray(6);
        var fighter = FighterDataLoader.LoadDocument(doc.ToJsonString(), "cross").Definition;
        var live = Play(Start(doc), 0, blockFirst: blocked);
        var before = live[10].State;
        // Mirror an already committed contact and continue the very same move.
        var swapped = new BattleState(before.Frame, before.Fighters.Select(f => f with
        {
            Facing = f.Facing == Facing.Left ? Facing.Right : Facing.Left,
            PositionX = -f.PositionX
        }).ToArray(), before.StateVersion);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        foreach (var original in live.Skip(11).Take(15))
        {
            var step = sim.Step(swapped, original.Input);
            Assert.Equal(original.Events, step.Events);
            if (step.FrameBefore == 15) Assert.Empty(step.ContactBoxes);
            if (step.FrameBefore == 22) Assert.Equal(blocked ? 1 : 0, step.ContactBoxes.Count);
            swapped = step.State;
        }
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, false, true)]
    [InlineData(true, false, true, true)]
    public void OnlyEligibleSegmentsCanClashAfterFirstContact(bool blocked, bool sameSegment,
        bool overlappingSpentBox, bool clash)
    {
        var doc = Segmented();
        var attacks = doc["moves"]![0]!["attacks"]!;
        attacks[0]!["offsetForward"]!["numerator"] = 100;
        if (sameSegment) attacks[1]!["contactSegment"] = 1;
        // The second window meets the defender's kick in the gap between hurtboxes.
        foreach (var box in new[] { attacks[1]!, doc["moves"]![1]!["attacks"]![0]! })
        {
            box["offsetForward"]!["numerator"] = 50;
            box["halfWidth"]!["numerator"] = 8;
        }
        if (overlappingSpentBox)
        {
            var spent = attacks[0]!.DeepClone();
            spent["firstActiveFrame"] = 7;
            spent["lastActiveFrame"] = 8;
            attacks.AsArray().Add(spent);
        }
        var match = Start(doc, 50);
        var inputs = Play(Start(doc, 50), 0, blockFirst: blocked);
        var input = inputs[13].Input;
        match.StepExact(15, t => t == 13 ? input with { Player2 = InputBits.LightKick } : inputs[t].Input);
        Assert.Equal("FollowUp", match.CurrentRound!.CurrentState.Fighter(1).MoveId);
        match.StepExact(1, t => inputs[t].Input);
        var last = match.CurrentRound.LastCommittedStep!;
        Assert.Equal(overlappingSpentBox ? 1 : 0, last.Contacts.Count);
        Assert.Equal(clash, last.Events.Any(e => e.Type == BattleEventType.StrikeClash));
    }

    [Fact]
    public void TradeStoresBothTargetsAndNextLegacyStrikeClearsOnlyItsOwnTarget()
    {
        var match = Start(Segmented());
        FrameInput Inputs(int frame) => frame switch
        {
            0 or 1 => new(frame, InputBits.Down, InputBits.Down),
            2 => new(frame, InputBits.Right, InputBits.Left),
            3 => new(frame, InputBits.Right | InputBits.LightPunch, InputBits.Left | InputBits.LightPunch),
            40 => new(frame, InputBits.LightKick, InputBits.None),
            _ => new(frame, InputBits.None, InputBits.None)
        };
        match.StepExact(7, Inputs);
        var trade = match.CurrentRound!.CurrentState;
        Assert.All(trade.Fighters, fighter => Assert.Equal(1u, fighter.SettledContactSegments));
        var bytes = BattleCheckpoint.Write(trade);
        Assert.Equal(bytes, BattleCheckpoint.Write(BattleCheckpoint.Read(bytes)));
        var wire = JsonNode.Parse(bytes)!;
        wire["Fighters"]![0]!["State"]!.AsObject().Remove("SettledContactSegments");
        Assert.Throws<JsonException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wire)));

        match.StepExact(36, Inputs);
        var legacy = match.CurrentRound.CurrentState;
        Assert.Equal(1u, legacy.Fighter(0).SettledContactSegments);
        Assert.Null(legacy.Fighter(1).SettledContactSegments);
        Assert.Equal(40, legacy.Fighter(1).LastHitAttackStartFrame);
        var after = BattleCheckpoint.Write(legacy);
        Assert.Equal(after, BattleCheckpoint.Write(BattleCheckpoint.Read(after)));
    }
}
