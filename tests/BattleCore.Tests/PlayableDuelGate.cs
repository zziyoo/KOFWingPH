using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

internal static class PlayableDuelGate
{
    // Use the actual selectable entry. A similarly named hidden preview or test fighter
    // must not silently satisfy a player-facing gate.
    public static FighterDefinition Load(string mode, Action<JsonNode>? configure = null)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        var roster = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "data/roster.json")))!;
        string path = $"data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json";
        var entry = Assert.Single(roster["characters"]!.AsArray(),
            c => (string?)c!["fighterPath"] == "res://" + path && (bool?)c["hidden"] == false)!;
        string json = File.ReadAllText(Path.Combine(root, path));
        if (configure is not null)
        {
            var copy = JsonNode.Parse(json)!;
            configure(copy);
            json = copy.ToJsonString();
        }
        var fighter = FighterDataLoader.Load(json, path);
        Assert.Equal((string?)entry["fighterId"], fighter.FighterId);
        return fighter;
    }

    public static FrameInput Keys(int frame, int source, InputBits attack, InputBits response) =>
        source == 0 ? new(frame, attack, response) : new(frame, response, attack);

    public static BattleStepResult[] Run(FightRoster roster, BattleState initial, int length, Func<int, FrameInput> keys)
    {
        // The continuous session is the oracle. Restore from bytes at every boundary,
        // including frozen ticks, with no simulator state carried into the replay.
        Assert.Equal(60, BattleCoreInfo.LogicFrameRate);
        var session = new BattleSession(initial, simulation: new BattleSimulation(roster));
        var steps = new BattleStepResult[length];
        for (int i = 0; i < length; i++)
        {
            var checkpoint = BattleCheckpoint.Write(session.CurrentState);
            var input = keys(initial.Frame + i);
            Assert.Equal(1, session.Advance(1.0 / 60, _ => input));
            steps[i] = session.LastCommittedStep!;
            var replay = new BattleSimulation(roster).Step(BattleCheckpoint.Read(checkpoint), input);
            EqualFrame(steps[i], replay);
        }
        Assert.True(session.IsFrameSyncIntact);
        var events = steps.SelectMany(s => s.Events).ToArray();
        Assert.Equal(events.Length, events.Select(e => e.EventId).Distinct().Count());
        Assert.DoesNotContain(events, e => e.CounterHit &&
            e.Type is not (BattleEventType.Hit or BattleEventType.ProjectileHit));
        return steps;
    }

    public static void EqualFrame(BattleStepResult expected, BattleStepResult actual)
    {
        Assert.True(actual.AdvancedExactlyOneFrame);
        Assert.Equal(expected.FrameBefore, actual.FrameBefore);
        Assert.Equal(expected.Input, actual.Input);
        Assert.Equal(expected.Events, actual.Events);
        Assert.Equal(expected.EventAnchors, actual.EventAnchors);
        Assert.Equal(expected.Contacts, actual.Contacts);
        Assert.Equal(expected.ContactBoxes, actual.ContactBoxes);
        Assert.Equal(expected.ObjectContacts, actual.ObjectContacts);
        Assert.Equal(expected.TargetAcquisitions, actual.TargetAcquisitions);
        Assert.Equal(BattleCheckpoint.Write(expected.State), BattleCheckpoint.Write(actual.State));
    }
}
