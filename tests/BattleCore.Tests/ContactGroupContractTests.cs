using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>Exercise the public authoring example through the match input and settlement paths.</summary>
public sealed class ContactGroupContractTests
{
    private const string Example = "docs/examples/ContactGroupExample.fighter.json";
    internal const string Imported = "tests/fixtures/combat-import/generated/owned-c/fighter.json";

    internal static JsonNode Document(string path = Example) => JsonNode.Parse(File.ReadAllText(
        Path.GetFullPath("../../../../../" + path, AppContext.BaseDirectory)))!;

    internal static JsonNode WithGroups(params int[] groups)
    {
        var doc = Document();
        var move = doc["moves"]![0]!;
        var attacks = move["attacks"]!.AsArray();
        for (int i = 0; i < groups.Length; ++i)
        {
            if (i >= attacks.Count)
            {
                var attack = attacks[1]!.DeepClone();
                attack["firstActiveFrame"] = i * 7;
                attack["lastActiveFrame"] = i * 7 + 1;
                attack["damage"] = 11 + i * 6;
                attacks.Add(attack);
                move["activeFrames"] = i * 7 + 2;
            }
            attacks[i]!["contactGroup"] = groups[i];
        }
        return doc;
    }

    internal static MatchSession Start(JsonNode doc, int halfDistance = 20, Action<PresentationFrame>? framePresented = null)
    {
        string json = doc.ToJsonString();
        var view = FighterAuthoring.Load(json);
        Assert.True(view.Ok, view.Diagnostic?.Reason);
        var fighter = FighterDataLoader.LoadDocument(json, "contact-test").Definition;
        Assert.Equal(fighter.Moves[0].Attacks.Select(a => a.ContactGroup),
            view.View!.Moves[0].Attacks.Select(a => a.ContactGroup));

        var match = new MatchSession(new MatchRules(enableTimeout: false), (_, _) => new FightRoster(fighter, fighter),
            _ => new BattleState(0, [
                FighterState.Create(0, 1000, -halfDistance, Facing.Right),
                FighterState.Create(1, 1000, halfDistance, Facing.Left)
            ], BattleState.CurrentStateVersion), framePresented: framePresented);
        match.SelectFighters(fighter.FighterId, fighter.FighterId);
        match.StartMatch();
        return match;
    }

    internal static BattleStepResult[] Play(MatchSession match, int seat, bool blockFirst = false,
        bool cancel = false, bool repeat = false, bool source = false, int guardFromFrame = int.MaxValue)
    {
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        var steps = new BattleStepResult[repeat ? 80 : 60];
        for (int i = 0; i < steps.Length; i++)
        {
            int tick = repeat ? i % 40 : i;
            var attacker = tick switch
            {
                0 when source => InputBits.LightPunch,
                _ when source => InputBits.None,
                0 or 1 => InputBits.Down,
                2 => forward,
                3 => forward | InputBits.LightPunch,
                11 when cancel => InputBits.LightKick,
                _ => InputBits.None
            };
            bool guarding = i >= guardFromFrame || (blockFirst && i == (source ? 2 : 6));
            var defender = guarding ? forward : InputBits.None;
            var input = seat == 0 ? new FrameInput(i, attacker, defender) : new FrameInput(i, defender, attacker);
            match.RoundInputBuffer.Sample(input.Player1, input.Player2);
            Assert.Equal(1, match.Advance(FixedStepScheduler.FixedStepSeconds));
            steps[i] = match.CurrentRound!.LastCommittedStep!;
            Assert.Equal(input, steps[i].Input);
        }
        Assert.Equal(steps.Select(step => step.Input), match.RoundInputBuffer.History);
        Assert.True(match.IsFrameSyncIntact);
        Assert.Equal(0, match.CurrentRound!.Scheduler.DroppedStepCount);
        return steps;
    }

    internal static BattleEvent[] Settled(BattleStepResult[] steps) =>
        steps.SelectMany(s => s.Events).Where(e => e.Type is BattleEventType.Hit or BattleEventType.Blocked).ToArray();

    [Theory]
    [InlineData(-1, -1, -1)]
    [InlineData(32, 32, 32)]
    [InlineData(0, 1, 0)]
    public void IllegalOrMixedGroupsFailAtBothAuthoringEntrances(int a, int b, int c)
    {
        var json = WithGroups(a, b, c).ToJsonString();
        var error = Assert.Throws<FighterDataException>(() => FighterDataLoader.LoadDocument(json, Example));
        var result = FighterAuthoring.Load(json, Example);
        Assert.False(result.Ok);
        Assert.Equal(error.FieldPath, result.Diagnostic!.FieldPath);
        Assert.Contains("moves[0]", error.FieldPath);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void FirstContactConsumesTheMoveEvenAfterRecoveryAndGuardRelease(int seat, bool block)
    {
        var steps = Play(Start(Document()), seat, blockFirst: block);
        var first = Assert.Single(Settled(steps));
        Assert.Equal((6, seat, 1 - seat), (first.Frame, first.SourceFighterId, first.TargetFighterId));
        Assert.Equal(block ? BattleEventType.Blocked : BattleEventType.Hit, first.Type);
        Assert.Equal(block ? 2 : 11, first.Amount);
        Assert.Equal(block, Assert.Single(steps.SelectMany(s => s.ContactBoxes)).Blocked);
        foreach (var (frame, index) in new[] { (15, 1), (22, 2) })
        {
            var step = steps[frame];
            Assert.Equal(index, Assert.Single(step.Contacts).AttackIndex);
            var target = step.State.Fighter(1 - seat);
            Assert.Equal(FighterLogicState.Standing, target.LogicState);
            Assert.Equal(0, target.StunRemainingFrames);
            Assert.Equal(3, target.LastHitAttackStartFrame);
            Assert.Equal(1000 - first.Amount, target.Health);
        }
    }

    [Fact]
    public void AZeroChipBlockConsumesTheWholeMove()
    {
        var doc = Document();
        doc["moves"]![0]!["attacks"]![0]!["guardDamage"] = 0;
        var steps = Play(Start(doc), 0, blockFirst: true);
        var blocked = Assert.Single(Settled(steps));
        Assert.Equal((BattleEventType.Blocked, 0), (blocked.Type, blocked.Amount));
        Assert.Equal(1000, steps[^1].State.Fighter(1).Health);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void WhiffDoesNotConsumeImplicitOrExplicitZeroGroup(int seat, bool omit)
    {
        var doc = Document();
        if (omit)
            foreach (var attack in doc["moves"]![0]!["attacks"]!.AsArray())
                attack!.AsObject().Remove("contactGroup");
        var steps = Play(Start(doc, 50), seat);
        Assert.Contains(steps[6].Events, e => e.Type == BattleEventType.AttackActive);
        Assert.Empty(steps[6].Contacts);
        Assert.Empty(steps[7].Contacts);
        Assert.Equal(-1, steps[7].State.Fighter(1 - seat).LastHitAttackStartFrame);
        var first = Assert.Single(Settled(steps));
        Assert.Equal((13, 17), (first.Frame, first.Amount));
        Assert.Equal(1, Assert.Single(steps[13].Contacts).AttackIndex);
        Assert.Equal(2, Assert.Single(steps[22].Contacts).AttackIndex);
        Assert.Equal(983, steps[^1].State.Fighter(1 - seat).Health);
    }

    [Theory]
    [InlineData(7, 7, 7, 20, false, 11)]
    [InlineData(1, 2, 1, 20, false, 11, 17)]
    [InlineData(1, 2, 1, 20, true, 2, 17)]
    [InlineData(1, 2, 1, 50, false, 17, 23)]
    [InlineData(1, 2, 31, 20, false, 11, 17, 23)]
    public void SameLabelSharesConsumptionEvenAcrossOtherLabels(int a, int b, int c, int distance,
        bool guard, params int[] expected)
    {
        var steps = Play(Start(WithGroups(a, b, c), distance), 0, blockFirst: guard);
        Assert.Equal(expected, Settled(steps).Select(e => e.Amount));
        Assert.Equal(1000 - expected.Sum(), steps[^1].State.Fighter(1).Health);
        Assert.Contains(steps.SelectMany(s => s.Contacts), hit => hit.AttackIndex == 2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SparseNonMonotonicGroupsAreEquivalentToFirstUseNumbering(int seat)
    {
        var sparse = Play(Start(WithGroups(2, 1, 2, 9, 8, 9)), seat);
        var compact = Play(Start(WithGroups(1, 2, 1, 3, 4, 3)), seat);
        Assert.Equal(Enumerable.Range(0, 6), sparse.SelectMany(s => s.Contacts).Select(c => c.AttackIndex).Distinct());
        Assert.Equal(new[] { 11, 17, 29, 35 }, Settled(sparse).Select(e => e.Amount));
        Assert.Equal(908, sparse[^1].State.Fighter(1 - seat).Health);
        Assert.Equal(0x183u, sparse[^1].State.Fighter(1 - seat).LastHitContactGroups);
        Assert.Equal(0x00fu, compact[^1].State.Fighter(1 - seat).LastHitContactGroups);
        foreach (var (a, b) in sparse.Zip(compact))
        {
            Assert.Equal(a.Events, b.Events);
            Assert.Equal(a.Contacts, b.Contacts);
            Assert.Equal(a.ContactBoxes, b.ContactBoxes);
            for (int id = 0; id < 2; id++)
            {
                var x = a.State.Fighter(id);
                var y = b.State.Fighter(id);
                Assert.Equal((x.Health, x.Power, x.LogicState, x.StunRemainingFrames, x.HitstopRemainingFrames),
                    (y.Health, y.Power, y.LogicState, y.StunRemainingFrames, y.HitstopRemainingFrames));
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ConfirmedCancelStartsAFreshInstanceButANativeConfirmResetDoesNot(int seat)
    {
        var cancelled = Play(Start(Document()), seat, cancel: true);
        Assert.Equal(new[] { ("WindowStrike", 11), ("FollowUp", 29) },
            Settled(cancelled).Select(e => (e.MoveId!, e.Amount)));
        Assert.Equal("FollowUp", cancelled[11].State.Fighter(seat).MoveId);
        Assert.Equal(11, cancelled[13].State.Fighter(1 - seat).LastHitAttackStartFrame);

        var doc = Document();
        doc["moves"]![0]!["contactResetTicks"] = new JsonArray(6);
        var reset = Play(Start(doc), seat);
        Assert.Equal(6, reset[6].State.Fighter(seat).HitConfirmFrame);
        Assert.Equal(-1, reset[15].State.Fighter(seat).HitConfirmFrame);
        Assert.Null(reset[15].State.Fighter(seat).LastContactMoveTick);
        Assert.Equal(1, Assert.Single(reset[15].Contacts).AttackIndex);
        Assert.Equal(11, Assert.Single(Settled(reset)).Amount);
    }

    [Theory]
    [InlineData(0, false, 2, false, 11)]
    [InlineData(1, false, 2, true, 1)]
    [InlineData(0, true, 1, false, 11)]
    [InlineData(1, true, 0, false, 11)]
    [InlineData(0, true, 2, false, 11, 13)]
    [InlineData(1, true, 2, true, 1, 1)]
    public void SourceNeedsBothAFreshPayloadAndAnOpenEpoch(int seat, bool reset, int secondGroup,
        bool guard, params int[] expected)
    {
        var doc = Document(Imported);
        var move = doc["moves"]![0]!;
        // Keep owner indices stable, including the reset controller's slot.
        if (!reset)
            move["sourceProgram"]!["controllers"]![2]!["condition"] =
                JsonNode.Parse("""{"kind":"number","value":"0","args":[]}""");
        for (int i = 0; i < 6; i++)
            move["attacks"]![i]!["contactGroup"] = i < 3 && secondGroup != 0 ? 1 : secondGroup;
        var steps = Play(Start(doc, 30), seat, blockFirst: guard, source: true);
        // The imported block pause is one tick shorter, and the second window
        // is still within blockstun, even when back has been released.
        Assert.Equal(3, Assert.Single(steps[guard ? 8 : 9].Contacts).AttackIndex);
        Assert.Equal(reset ? 2 : 0, steps[9].State.Fighter(seat).SourceAction!.ContactEpoch);
        Assert.Equal(expected, Settled(steps).Select(e => e.Amount));
        Assert.Equal(1000 - expected.Sum(), steps[^1].State.Fighter(1 - seat).Health);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void RepeatThenRestartAndReplayFromInputsAndMidHitstopSnapshot(int seat, bool source)
    {
        var doc = Document(source ? Imported : Example);
        var match = Start(doc);
        var live = Play(match, seat, repeat: true, source: source);
        int first = source ? 2 : 6;
        Assert.Equal(source ? new[] { 11, 13, 11, 13 } : new[] { 11, 11 }, Settled(live).Select(e => e.Amount));
        Assert.True(live[first].State.Fighter(seat).HitstopRemainingFrames > 0);
        int started = live[first].State.Fighter(1 - seat).LastHitAttackStartFrame;
        Assert.Equal(started + 40, live[first + 40].State.Fighter(1 - seat).LastHitAttackStartFrame);

        var inputs = match.RoundInputBuffer.History.ToArray();
        match.RestartMatch();
        Assert.Empty(match.RoundInputBuffer.History);
        Assert.Equal(-1, match.CurrentRound!.CurrentState.Fighter(1 - seat).LastHitAttackStartFrame);

        // Restart increments SourceTargetRoundSerial. Compare gameplay on restart,
        // and replay byte-for-byte in an independent match with the original serial.
        var fresh = Start(doc);
        var fighter = FighterDataLoader.LoadDocument(doc.ToJsonString(), "snapshot").Definition;
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(live[first].State));
        foreach (var step in live)
        {
            match.StepExact(1, frame => inputs[frame]);
            Assert.Equal(step.Events, match.CurrentRound.LastCommittedStep!.Events);
            fresh.StepExact(1, frame => inputs[frame]);
            var expected = JsonSerializer.SerializeToUtf8Bytes(step);
            Assert.Equal(expected, JsonSerializer.SerializeToUtf8Bytes(fresh.CurrentRound!.LastCommittedStep));
            if (step.FrameBefore <= first) continue;
            var replay = sim.Step(restored, inputs[step.FrameBefore]);
            Assert.Equal(expected, JsonSerializer.SerializeToUtf8Bytes(replay));
            restored = replay.State;
        }
    }
}
