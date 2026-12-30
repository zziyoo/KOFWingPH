using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.AiExchange;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.Game;

namespace NewKOF.AiPolicies;

internal sealed partial class RecordingProfile
{
    private const string PriorityArena = "compat-arena";
    internal bool UsesPriority => Header.Stage == PriorityArena;

    // Only these three public projectile_match_ui.py setups. A and B are reused
    // by other fixtures. Never resolve them by name alone or load a sidecar.
    private static (string, string, FightRoster) PriorityPair(LocalMatchHeader h)
    {
        if (h is not { Player1: "ContactGroupExampleA", Player2: "ContactGroupExampleB",
            DamageSeed: 1337, Wins: 2, MaxRounds: 5, Seconds: 99, ActionBuffer: null })
            throw new InvalidDataException("Unsupported priority rules.");
        var (left, right) = h.Configuration switch
        {
            "339AF3295A3FA53296F8999288B22FFF0782F88128CC3BAA27D5DB8157E28C7E" => (3, 1),
            "D342B564D848D80B2FCA401625D09696364E4A33AA317766365D8C14EE2C2B16" => (1, 3),
            "563A5E6EB68CF306833A1E57094F60D7AE85FD65FA1B9C9CD8AC782675EC3BAD" => (1, 1),
            _ => throw new InvalidDataException("Unrecognized priority setup.")
        };
        string a = PriorityJson(h.Player1, left), b = PriorityJson(h.Player2, right);
        return (Wire.Hash(Encoding.UTF8.GetBytes(a)), Wire.Hash(Encoding.UTF8.GetBytes(b)),
            new(FighterDataLoader.Load(a), FighterDataLoader.Load(b), h.ActionBuffer, usePlayerRecoveryRules: true));
    }

    private static string PriorityJson(string id, int points)
    {
        var fighter = JsonNode.Parse(Resource(typeof(RecordingProfile), "audit.SegmentedStrike.fighter.json"))!;
        var extra = JsonNode.Parse(Resource(typeof(RecordingProfile), "audit.priority.json"))!;
        fighter["fighterId"] = id;
        var orb = extra["moves"]![0]!["projectiles"]![0]!;
        orb["sourcePriorityPoints"] = points;
        var box = orb["interaction"]!["clashHitbox"]!;
        var span = orb["timeline"]!["hitSpans"]![0]!;
        if (points == 3)
        {
            orb["speedX"]!["numerator"] = 0;
            orb["hit"]!["offsetForward"]!["numerator"] = 10;
            box["maxX"]!["numerator"] = 34;
            span["localHitbox"]!["minY"]!["numerator"] = 80;
            span["localHitbox"]!["maxY"]!["numerator"] = 90;
        }
        span["clashHitbox"] = box.DeepClone();
        foreach (string key in new[] { "commands", "moves" })
            foreach (var item in extra[key]!.AsArray())
                fighter[key]!.AsArray().Add(item!.DeepClone());

        // NKMR binds the exact bytes of these ASCII fixtures, including
        // json.dumps separators. Any drift fails the header.Bind check.
        static string Render(JsonNode? node) => node switch
        {
            null => "null",
            JsonObject o => "{" + string.Join(", ", o.Select(x => JsonSerializer.Serialize(x.Key) + ": " + Render(x.Value))) + "}",
            JsonArray a => "[" + string.Join(", ", a.Select(Render)) + "]",
            _ => node.ToJsonString()
        };
        return Render(fighter);
    }
}
