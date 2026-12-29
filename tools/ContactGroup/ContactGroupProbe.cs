using System.Text.Json.Nodes;
using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF;

// Opt in from a source checkout with -p:CustomAfterMicrosoftCommonTargets=$PWD/tools/ContactGroup/Probe.targets.
public partial class ContactGroupProbe : Node
{
    private const string Example = "res://docs/examples/ContactGroupExample.fighter.json";
    private const string SegmentedExample = "res://docs/examples/SegmentedStrike.fighter.json";

    public override void _Ready()
    {
        try
        {
            string original = Godot.FileAccess.GetFileAsString(Example);
            var doc = JsonNode.Parse(original)!;
            Require(doc["schemaVersion"]!.GetValue<int>() == 2, "Expected the original v2 example");
            Run(original, Example, "v2-default", segmented: false);

            var attacks = doc["moves"]![0]!["attacks"]!.AsArray();
            Require(attacks.Count == 3, "Expected three WindowStrike attacks");
            for (int i = 0; i < attacks.Count; i++)
            {
                var attack = attacks[i]!.AsObject();
                Require(attack["contactGroup"]!.GetValue<int>() == 0 && !attack.ContainsKey("contactSegment"),
                    $"Unexpected contact settings on attack {i}");
                attack["contactSegment"] = i + 1;
            }
            Run(doc.ToJsonString(), Example, "v2-segments", segmented: true);

            string v3 = Godot.FileAccess.GetFileAsString(SegmentedExample);
            var sample = JsonNode.Parse(v3)!;
            Require(sample["schemaVersion"]!.GetValue<int>() == 3 &&
                    !sample["moves"]![0]!.AsObject().ContainsKey("contactLock"),
                "Expected the v3 example to exercise the default contact lock");
            Run(v3, SegmentedExample, "v3-default", segmented: true);

            // HitOrBlock takes the original boxes, without the in-memory v2 segment numbers.
            var legacy = JsonNode.Parse(original)!;
            legacy["schemaVersion"] = 3;
            legacy["moves"]![0]!["contactLock"] = "HitOrBlock";
            Run(legacy.ToJsonString(), Example, "v3-HitOrBlock", segmented: false);
            GD.Print("CONTACT_GROUP_PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError("CONTACT_GROUP_FAIL " + error);
            GetTree().Quit(1);
        }
    }

    private static void Run(string json, string source, string scenario, bool segmented)
    {
        var fighter = FighterDataLoader.LoadDocument(json, source).Definition;
        var roster = new FightRoster(fighter, fighter);
        bool audit = OS.GetCmdlineUserArgs().Contains("--move-audit");
        var match = new MatchSession(new MatchRules(enableTimeout: false), (_, _) => roster,
            _ => new BattleState(0, [
                FighterState.Create(0, 1000, -20, Facing.Right),
                FighterState.Create(1, 1000, 20, Facing.Left)
            ], BattleState.CurrentStateVersion),
            framePresented: frame => { if (audit) BattleScene.PrintMoveAudit(frame, roster); });
        match.SelectFighters(fighter.FighterId, fighter.FighterId);
        match.StartMatch();

        var steps = new BattleStepResult[60];
        for (int frame = 0; frame < steps.Length; frame++)
        {
            var p1 = frame switch
            {
                0 or 1 => InputBits.Down,
                2 => InputBits.Right,
                3 => InputBits.Right | InputBits.LightPunch,
                _ => InputBits.None
            };
            var p2 = frame == 6 ? InputBits.Right : InputBits.None;
            match.RoundInputBuffer.Sample(p1, p2);
            Require(match.Advance(FixedStepScheduler.FixedStepSeconds) == 1, $"Step count at {frame}");
            steps[frame] = match.CurrentRound!.LastCommittedStep!;
            Require(steps[frame].Input == new FrameInput(frame, p1, p2), $"Committed input at {frame}");
        }
        Require(match.IsFrameSyncIntact && match.CurrentRound!.Scheduler.DroppedStepCount == 0, "Frame sync");

        var contacts = steps.SelectMany(s => s.Events)
            .Where(e => e.Type is BattleEventType.Blocked or BattleEventType.Hit).ToArray();
        var expected = new List<(int Frame, BattleEventType Type, int Amount)> { (6, BattleEventType.Blocked, 2) };
        if (segmented) expected.Add((15, BattleEventType.Hit, 17));
        int health = steps[^1].State.Fighter(1).Health;
        string events = string.Join(",", contacts.Select(e => $"{e.Type}@{e.Frame}/{e.Amount}"));
        GD.Print($"CONTACT_GROUP segmented={segmented} events={events} hp={health} case={scenario}");
        Require(contacts.Select(e => (e.Frame, e.Type, e.Amount)).SequenceEqual(expected), "Unexpected settlements");
        Require(contacts.All(e => e.SourceFighterId == 0 && e.TargetFighterId == 1 && e.MoveId == "WindowStrike"),
            "Unexpected contact source or target");
        Require(health == (segmented ? 981 : 998), "Unexpected final health");
        Require(steps.SelectMany(s => s.ContactBoxes.Select(b => (s.FrameBefore, b.Blocked)))
            .SequenceEqual(expected.Select(e => (e.Frame, e.Type == BattleEventType.Blocked))), "Contact box mismatch");

        // The third box must actually overlap a recovered defender to exercise the lock.
        int lastWindow = segmented ? 24 : 22;
        Require(steps[15].Contacts.Any(c => c.AttackIndex == 1) &&
                steps[lastWindow].Contacts.Any(c => c.AttackIndex == 2) &&
                steps[lastWindow].State.Fighter(1).LogicState == FighterLogicState.Standing,
            $"Missing later attack overlap or defender recovery at {lastWindow}");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
