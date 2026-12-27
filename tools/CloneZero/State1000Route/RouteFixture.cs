using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;

namespace CloneZero.Audit;

// Test assembly only. No HitDef, Helper, or borrowed-state implementation.
internal static class RouteFixture
{
    internal const string Special = "CloneZero2000Special1000";
    internal static string Source(int state) =>
        "CloneZero2000" + (state == 265 ? "Special" : "Normal") + state;

    internal static JsonNode Read(string file) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)))!;

    internal static FighterDefinition Load(bool enabled = false) =>
        FighterDataLoader.Load(Document(enabled).ToJsonString());

    internal static JsonNode Document(bool enabled)
    {
        var fighter = Read("CloneZero2000.json");
        if (enabled)
        {
            var config = Read("route.json");
            fighter["commands"]!.AsArray().Add(config["command"]!.DeepClone());
            var moves = fighter["moves"]!.AsArray();
            moves.Add(config["move"]!.DeepClone());
            foreach (var (key, values) in config["cancelWindows"]!.AsObject())
            {
                int[] window = values!.Deserialize<int[]>()!;
                var source = moves.Single(m => (string?)m!["moveId"] == Source(int.Parse(key)))!;
                var cancels = source["cancels"]!.AsArray();
                int duration = (int)source["startupFrames"]! + (int)source["activeFrames"]! + (int)source["recoveryFrames"]!;
                cancels.Add(JsonSerializer.SerializeToNode(new {
                    targetMoveId = Special, windowFirstFrame = 0, windowLastFrame = duration - 1,
                    phases = "Active,Recovery", allowWhiff = false, requiresHitConfirm = true,
                    requiresBlockConfirm = true, minimumContactAge = 1, maximumContactAge = window[0]
                }));
                cancels.Add(JsonSerializer.SerializeToNode(new {
                    targetMoveId = Special, windowFirstFrame = window[1], windowLastFrame = window[2],
                    phases = "Startup,Active,Recovery", allowWhiff = false, requiresWhiff = true,
                    requiresHitConfirm = false, requiresBlockConfirm = false
                }));
            }
        }
        return fighter;
    }
}
