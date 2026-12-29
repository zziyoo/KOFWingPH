using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using Profile = NewKOF.BattleCore.Combat.StrikeSequenceProfile;

namespace NewKOF.BattleCore.Data;

public static partial class FighterDataLoader
{
    /// <summary>
    /// Explicit local opt-in. The ordinary fighter schema cannot describe this envelope.
    /// Link once before the fight. All commands, hurtboxes, reactions and projectiles
    /// subsequently belong to the same immutable fighter definition.
    /// </summary>
    public static FighterDefinition LoadHiddenSequence(string json) => ReadHidden(json, true);

    internal static FighterDefinition LoadHiddenControl(string json) => ReadHidden(json, false);

    // Native E3 sensor probe only. Production documents cannot select this parser.
    internal static FighterDefinition LoadReflectionProbe(string json, string name)
    {
        var root = JsonNode.Parse(json)!;
        ProjectProbeDefaults(root);
        return LoadDocumentCore(root.ToJsonString(), name, null, reflectionProbe: true).Definition;
    }

    private static void SetGuardDefault(JsonNode hit) =>
        hit["blockKnockback"] ??= hit["groundKnockback"]!.DeepClone();

    private static void ProjectProbeDefaults(JsonNode fighter)
    {
        foreach (var move in fighter["moves"]!.AsArray())
            foreach (var shot in move!["projectiles"]!.AsArray())
                if (shot!["reflectionHelper"] != null)
                {
                    SetGuardDefault(shot["hit"]!);
                    foreach (var span in shot["timeline"]!["hitSpans"]!.AsArray())
                        SetGuardDefault(span!["hit"]!);
                }
        if (fighter["damageRules"] is not JsonObject rules) return;
        rules.Remove("hitDefRounding");
        rules.Remove("throwRounding");
    }

    private static FighterDefinition ReadHidden(string json, bool enabled)
    {
        const string source = "hidden-sequence";
        if (string.IsNullOrWhiteSpace(json))
            throw Fail(source, "<json>", "Missing hidden envelope.");
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.EnumerateObject().Count() != 7 || !root.GetProperty("hidden").GetBoolean() ||
                root.GetProperty("optIn").GetString() != "ground-reflection-v1")
                throw Fail(source, "optIn", "A hidden, explicitly enabled sequence is required.");

            // Only these source artifacts have dual-seat evidence. Bind every field
            // including the unused branches before reading the limited runtime subset.
            var options = new JsonSerializerOptions { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };
            JsonElement Verified(string name, string expected)
            {
                JsonElement value = root.GetProperty(name);
                byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value, options);
                if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(expected, StringComparison.OrdinalIgnoreCase))
                    throw Fail(source, name, "Unverified hidden sequence input.");
                return value;
            }
            var fighter = Verified("fighter", "d3888bedfafecd0fedef11b786609af13b033a5dcf7e74cef59a9f37beb7c87e");
            var reflection = Verified("reflection", "aee81e1d59d496b240d8baeaac929a2a6d053299d93d7a7c3727c34044411efb");
            var route = Verified("route", "1a3930fab6c9d88b88017f09b7bc10935d05492692501adf24690c048fb225c2");
            var rules = Verified("settlement", "abfe617d746d9cd996445c97b1bb7669638d2644703693843ea3787cb5b3491c");
            var box = Verified("strikeBox", "92cd100454850e477185cab7a66cf33d6fd19dccb2517ae73b679058471eeb03");
            var profile = ReadProfile(route.GetProperty("move").GetProperty("moveId").GetString()!, rules, box);
            var linked = JsonNode.Parse(fighter.GetRawText())!;
            if (enabled)
                LinkHiddenAction(linked, JsonNode.Parse(reflection.GetRawText())!, JsonNode.Parse(route.GetRawText())!);
            SelectGroundRoutes(linked);
            return LoadDocumentCore(linked.ToJsonString(), source, null, enabled ? profile : null,
                enabled ? Profile.Landing : null, reflectionProbe: !enabled).Definition;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new FighterDataException(source, "<json>", "Invalid hidden sequence envelope.", ex);
        }
    }

    // The donor also has unrelated throws, dodges and aerial controllers. Keep
    // only measured entries and their input controls. Guard downstream execution
    // at the last measured tick in BattleSimulation.
    private static void SelectGroundRoutes(JsonNode root)
    {
        var fighter = root.AsObject();
        fighter.Remove("legacyAutoTurn");
        fighter.Remove("allowWallPushOvershoot");
        fighter.Remove("var9Rule");
        ProjectProbeDefaults(root);
        var moves = fighter["moves"]!.AsArray();
        string[] entries = ["200", "205", "210", "215", "220", "225", "230", "235", "250", "260", "265", "400", "400From23A", "1000"];
        foreach (var move in moves.ToArray())
        {
            string id = (string)move!["moveId"]!;
            if (!entries.Any(s => id.EndsWith(s, StringComparison.Ordinal)))
            {
                moves.Remove(move);
                continue;
            }
            var m = move.AsObject();
            if (m.Remove("cancelOnly")) m["isFollowUp"] = true;
            var cancels = m["cancels"]!.AsArray();
            foreach (var cancel in cancels.ToArray())
            {
                string target = (string)cancel!["targetMoveId"]!;
                if (!(id.EndsWith("215") && (target.EndsWith("265") || target.EndsWith("1000")) ||
                      (id.EndsWith("210") || id.EndsWith("250")) && target.EndsWith("1000")))
                    cancels.Remove(cancel);
                else
                    cancel.AsObject().Remove("minimumContactAge"); // Q5 requires at least one effective tick.
            }
            foreach (var hit in m["attacks"]!.AsArray())
            {
                var attack = hit!.AsObject();
                attack.Remove("requiresVar9Clear");
                attack.Remove("sourceHitDefId");
                attack.Remove("airLaunchVelocityX");
                SetGuardDefault(attack);
                attack.Remove("guardVelocityDefaultsToGround");
                attack.Remove("launchReaction");
                attack["retainedHitDef"]?.AsObject().Remove("counterUsesPreviousState");
            }
        }
        var commands = fighter["commands"]!.AsArray();
        foreach (var cmd in commands.ToArray())
            if (!moves.Any(m => (string?)m!["commandId"] == (string?)cmd!["commandId"]))
                commands.Remove(cmd);
    }

    private static Profile ReadProfile(string id, JsonElement rules, JsonElement box)
    {
        static IReadOnlyList<int> Ints(JsonElement value) => Array.AsReadOnly(value.Deserialize<int[]>()!);
        var r = rules.GetProperty("redirect");
        var s = rules.GetProperty("damage");
        var c = rules.GetProperty("common");
        var segments = rules.GetProperty("segments").EnumerateArray().Select(x => new Profile.Segment(
            x.GetProperty("id").GetInt32(), x.GetProperty("element").GetInt32(),
            x.GetProperty("offset").GetInt32(), x.GetProperty("increment").GetBoolean()));
        var landing = rules.GetProperty("observed").GetProperty("landingReaction").EnumerateArray().Select(Ints);
        var bounds = Ints(box);
        return new Profile(id, new FixedRect(bounds[0], bounds[1], bounds[2], bounds[3]),
            new(Ints(rules.GetProperty("action").GetProperty("durations"))), Array.AsReadOnly(segments.ToArray()),
            new(Ints(c.GetProperty("get")), Ints(c.GetProperty("give"))),
            new(s.GetProperty("base").GetInt32(), s.GetProperty("minimum").GetInt32(),
                Ints(s.GetProperty("numerators")), s.GetProperty("denominator").GetInt32()),
            new(r.GetProperty("targetId").GetInt32(), r.GetProperty("hit").GetInt32(),
                new ReadOnlyDictionary<string,int>(r.GetProperty("guard").Deserialize<Dictionary<string,int>>()!),
                r.GetProperty("hitLaunchTime").GetInt32(), Array.AsReadOnly(r.GetProperty("hitVelocity").Deserialize<decimal[]>()!),
                r.GetProperty("gravity").GetDecimal(), Ints(r.GetProperty("guardDurations")), r.GetProperty("guardVelocity").GetDecimal()),
            new(Array.AsReadOnly(landing.ToArray())));
    }

    private static JsonNode LinkHiddenAction(JsonNode fighter, JsonNode reflection, JsonNode route)
    {
        var commands = fighter["commands"]!.AsArray();
        var moves = fighter["moves"]!.AsArray();
        JsonNode Source(string state) => moves.Single(m =>
            ((string)m!["moveId"]!).EndsWith(state, StringComparison.Ordinal))!;
        var identity = route["move"]!;
        var action = reflection["moves"]![0]!.DeepClone();
        // Keep the converted AIR clock, parent protection and Helper sensor intact.
        foreach (var field in new[] { "moveId", "commandId", "allowedFrom", "requiresNoActiveProjectiles" })
            action[field] = identity[field]!.DeepClone();
        commands.Add(route["command"]!.DeepClone());
        moves.Add(action);
        foreach (var (state, values) in route["cancelWindows"]!.AsObject())
        {
            var origin = Source(state);
            var cancels = origin["cancels"]!.AsArray();
            int[] window = values!.Deserialize<int[]>()!;
            string targetMoveId = (string)action["moveId"]!;
            int duration = (int)origin["startupFrames"]! + (int)origin["activeFrames"]! + (int)origin["recoveryFrames"]!;
            cancels.Add(JsonSerializer.SerializeToNode(new {
                targetMoveId, windowFirstFrame = 0, windowLastFrame = duration - 1,
                phases = "Active,Recovery", allowWhiff = false, requiresHitConfirm = true,
                requiresBlockConfirm = true, minimumContactAge = 1, maximumContactAge = window[0]
            }));
            cancels.Add(JsonSerializer.SerializeToNode(new {
                targetMoveId, windowFirstFrame = window[1], windowLastFrame = window[2],
                phases = "Startup,Active,Recovery", allowWhiff = false, requiresWhiff = true,
                requiresHitConfirm = false, requiresBlockConfirm = false
            }));
        }

        // The contact tick already consumed one tick of the close puncher's stop.
        var closePunch = moves.Single(m => (string?)m!["commandId"] == "5C" && m["maximumStartBodyDistance"] is not null)!;
        foreach (var hit in closePunch["attacks"]!.AsArray())
            foreach (string kind in new[] { "hit", "block" })
            {
                var outcome = hit!["hitstopByOutcome"]![kind]!;
                outcome["attackerFrames"] = (int)outcome["attackerFrames"]! - 1;
            }

        // Only the measured neutral -> 23A sequence. The 623A suffix cannot match.
        var diagonal = commands.Single(c => (string?)c!["commandId"] == "2A")!.DeepClone();
        diagonal["commandId"] = "23A";
        diagonal["matchHeldDirection"] = false;
        diagonal["directions"] = new JsonArray("Neutral", "Down", "DownForward");
        diagonal["buttonToleranceFrames"] = 0;
        diagonal["exactButtons"] = true;
        diagonal["maxSequenceFrames"] = 12;
        commands.Add(diagonal);
        var low = moves.Single(m => (string?)m!["commandId"] == "2A")!.DeepClone();
        low["moveId"] = (string)low["moveId"]! + "From23A";
        low["commandId"] = "23A";
        moves.Add(low);
        return fighter;
    }
}
