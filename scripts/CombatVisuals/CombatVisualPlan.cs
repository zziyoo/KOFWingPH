using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Simulation;

namespace NewKOF;

// A sidecar, never part of a fighter definition, roster digest or snapshot.
internal sealed class CombatVisualPlan
{
    private readonly Dictionary<(string, string, BattleEventType), PaletteRule> _rules = new();
    private readonly Dictionary<(string, string), ClipBlend> _blends = new();
    internal IEnumerable<PaletteRule> Rules => _rules.Values;
    internal IEnumerable<ClipBlend> Blends => _blends.Values;
    internal Direction Direction { get; private init; } = new();

    internal PaletteRule? Find(string fighter, BattleEvent e) => e.MoveId is null ? null :
        _rules.GetValueOrDefault((fighter, e.MoveId, e.Type));

    internal ClipBlend? Blend(string visual, string clip) => _blends.GetValueOrDefault((visual, clip));

    private sealed record Config(int Version, PaletteRule[] Rules, ClipBlend[]? Blends, Direction? Direction);

    internal static CombatVisualPlan Parse(string json, bool reduceFlashes = false)
    {
        var file = JsonSerializer.Deserialize<Config>(json, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        });
        if (file is not { Version: 1, Rules: not null })
            throw new InvalidDataException("Expected combat visuals v1 rules.");
        var style = file.Direction ?? new();
        var plan = new CombatVisualPlan { Direction = reduceFlashes ? style with { ReduceFlashes = true } : style };
        foreach (var rule in file.Rules)
        {
            if (rule is null || string.IsNullOrWhiteSpace(rule.Fighter) || string.IsNullOrWhiteSpace(rule.Move)
                || rule.Fighter.Trim() != rule.Fighter || rule.Move.Trim() != rule.Move
                || rule.Event is not ("Hit" or "ProjectileHit" or "MoveStarted")
                || rule.Add is not { Length: 3 } || rule.Mul is not { Length: 3 }
                || rule.Sinadd is not { Length: 4 } || rule.Sinadd.Contains(int.MinValue)
                || Enumerable.Range(0, 3).Any(c => (long)rule.Add[c] + Math.Abs(rule.Sinadd[c]) > int.MaxValue
                    || (long)rule.Add[c] - Math.Abs(rule.Sinadd[c]) < int.MinValue)
                || rule.PreviewFadeTicks < 0 || rule.PreviewFadeTicks > Math.Max(0, rule.Time)
                || !float.IsFinite(rule.Color) || rule.Flame is not (null or "ember" or "violet")
                || !plan._rules.TryAdd((rule.Fighter, rule.Move, Enum.Parse<BattleEventType>(rule.Event)), rule))
                throw new InvalidDataException("Invalid or ambiguous combat palette rule.");
        }
        foreach (var blend in file.Blends ?? [])
        {
            if (blend is null || string.IsNullOrWhiteSpace(blend.Visual) || string.IsNullOrWhiteSpace(blend.Clip)
                || string.IsNullOrWhiteSpace(blend.Mode) || !plan._blends.TryAdd((blend.Visual, blend.Clip), blend))
                throw new InvalidDataException("Invalid or duplicate effect blend.");
            _ = BlendEffect.Parse(blend.Mode);
        }
        return plan;
    }
}

internal sealed record ClipBlend(string Visual, string Clip, string Mode, bool Premultiplied = false);
internal sealed record Direction(bool Focus = false, bool Dim = false, bool Halo = false,
    bool KoSlow = false, bool ReduceFlashes = false);

internal sealed record PaletteRule(string Fighter, string Move, string Event, [property: JsonRequired] int Time,
    int[] Add, int[] Mul, int[] Sinadd, [property: JsonRequired] float Color,
    [property: JsonRequired] bool Invertall, string? Flame = null, int PreviewFadeTicks = 0)
{
    // R19D: signed period, two-tick offset, truncate each wave component toward zero.
    internal long Offset(int channel, int age)
    {
        int period = Math.Abs(Sinadd[3]);
        if (period < 2) return Add[channel];
        double phase = (Math.Tau * (age % period) + (period == 2 ? Math.PI / 2 : 0)) / period;
        return Add[channel] + (long)(Math.Sin(phase) * Sinadd[channel] * Math.Sign(Sinadd[3]));
    }
}
