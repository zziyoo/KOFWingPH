using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Presentation;

public sealed record SpriteClipBinding(int Action, bool MoveClock, int StartTick, int FirstFrame, int? LastFrame, bool Loop,
    IReadOnlyList<int>? FrameSchedule = null, int OffsetX = 0, int OffsetY = 0, string? SilhouetteColor = null,
    int Layer = 0)
{
    public int FirstPassFrames(SpriteTimeline timeline)
    {
        long frames = FrameSchedule is { } schedule ? schedule.Count : timeline.FirstPassFrames;
        return (int)Math.Clamp(frames - StartTick, 0, int.MaxValue);
    }

    public int FrameAt(SpriteTimeline timeline, int elapsed, int frameCount)
    {
        if (FrameSchedule is null) return timeline.FrameAt(elapsed);
        int index = FrameSchedule[Math.Min(Math.Max(0, elapsed), FrameSchedule.Count - 1)];
        if (index >= frameCount) throw new ArgumentException("Scheduled frame is outside the action.");
        return index;
    }
}

/// <summary>纯表现 Explod（E5）：在招式 tick 生成一次性视觉实体，不参与战斗判定。</summary>
public sealed record SpriteEffectBinding(int Tick, string Clip, int OffsetX, int OffsetY, double Scale,
    double Alpha, int Layer, int Duration, bool Additive, string? Sound, bool FollowOwner = false, int? BindTicks = null)
{
    /// <summary>Bound effects use the committed owner instance's pose and clock, including freezes.</summary>
    public OwnerEffectSample? SampleOwner(FighterState owner, string moveId, int moveStartedFrame)
    {
        int age = owner.MoveElapsedFrames - Tick;
        if (!FollowOwner || !owner.IsInMove || owner.MoveId != moveId ||
            owner.MoveStartedFrame != moveStartedFrame || age < 0 || age >= (BindTicks ?? Duration))
            return null;
        return new(age, owner.PositionX + FixedPoint.FromInt(owner.Facing == Facing.Right ? OffsetX : -OffsetX),
            owner.PositionY - FixedPoint.FromInt(OffsetY), owner.Facing);
    }
}

public readonly record struct OwnerEffectSample(int Tick, FixedPoint PositionX, FixedPoint PositionY, Facing Facing);

/// <summary>纯表现音效（R9）：在招式 tick 播放一次原版采样，不参与战斗判定。
/// <paramref name="Original"/> 记录 MUGEN SND 的 group,index 身份，供 AudioAudit 审计。</summary>
public sealed record SpriteSoundBinding(int Tick, string Sound, string? Original, float VolumeDb = 0, int? Channel = null,
    int? SourceController = null)
{
    public int? ExecutedTick(FighterState fighter) => SourceController is int index
        ? fighter.SourceAction is {} source && source.MoveId==fighter.MoveId && source.StartedFrame==fighter.MoveStartedFrame &&
            index<source.FiredTicks.Count && source.FiredTicks[index]>=0 ? source.FiredTicks[index] : null
        : Tick;
}

/// <summary>Validated visual-only mapping. Version 1 integer clips remain supported.</summary>
public sealed class SpriteBinding
{
    private sealed record ReactionClips(string Initial, string Followup, int FollowupTick);
    private sealed record HitReactionBinding(ReactionClips Standing, ReactionClips? Crouching, bool ZeroBasedLaunchClock);
    private sealed record MoveClipSegment(int StartTick, string Clip);

    public string VisualId { get; private init; } = "";
    public double Scale { get; private init; }
    public int OffsetX { get; private init; }
    public int OffsetY { get; private init; }
    public string? Fallback { get; private init; }
    public IReadOnlyDictionary<string, SpriteClipBinding> Clips { get; private init; } = null!;
    private Dictionary<string, Dictionary<string, string>> _moves = new(StringComparer.Ordinal);
    private Dictionary<string, IReadOnlyList<MoveClipSegment>> _moveTimelines = new(StringComparer.Ordinal);
    private Dictionary<string, HitReactionBinding> _hitReactions = new(StringComparer.Ordinal);
    private Dictionary<string, IReadOnlyList<SpriteEffectBinding>> _effects = new(StringComparer.Ordinal);
    private Dictionary<string, IReadOnlyList<SpriteSoundBinding>> _sounds = new(StringComparer.Ordinal);
    private Dictionary<string, string> _states = new(StringComparer.Ordinal);
    public IReadOnlyList<SpriteEffectBinding> EffectsFor(string moveId) =>
        _effects.TryGetValue(moveId, out var effects) ? effects : Array.Empty<SpriteEffectBinding>();
    public IReadOnlyList<SpriteSoundBinding> SoundsFor(string moveId) =>
        _sounds.TryGetValue(moveId, out var sounds) ? sounds : Array.Empty<SpriteSoundBinding>();
    /// <summary>Only referenced samples are candidates for asynchronous presentation warm-up.</summary>
    public IReadOnlyList<string> AudioPaths => Array.AsReadOnly(_sounds.Values.SelectMany(s => s).Select(s => s.Sound)
        .Concat(_effects.Values.SelectMany(e => e).Where(e => e.Sound is not null).Select(e => e.Sound!))
        .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray());
    public string ResolveClip(string defaultClip, string? moveId, string phase)
    {
        if (moveId is null || !_moves.TryGetValue(moveId, out var stages))
            return defaultClip;
        if (stages.TryGetValue(phase, out var clip))
            return clip;
        // AirAttack is a NewKOF logic state, not an original MUGEN phase. Original air
        // normals bind one clip for startup/active/recovery, so use the active segment.
        if (phase == "AirAttack")
            foreach (string alternate in new[] { "Active", "Startup", "Recovery" })
                if (stages.TryGetValue(alternate, out clip))
                    return clip;
        return defaultClip;
    }

    public (string Clip, int Tick) ResolveMoveClip(string defaultClip, string? moveId, string phase, int elapsed)
    {
        int tick = Math.Max(0, elapsed);
        if (moveId is not null && _moveTimelines.TryGetValue(moveId, out var timeline))
        {
            MoveClipSegment? selected = timeline.LastOrDefault(segment => segment.StartTick <= tick);
            if (selected is not null) return (selected.Clip, tick - selected.StartTick);
        }
        return (ResolveClip(defaultClip, moveId, phase), tick);
    }

    public string ResolveStateClip(string defaultClip, string state) =>
        _states.TryGetValue(state, out string? clip) ? clip : defaultClip;

    public (string Clip, int Tick)? ResolveHitReaction(string? moveId, int elapsed, bool crouching = false)
    {
        if (moveId is null || !_hitReactions.TryGetValue(moveId, out HitReactionBinding? reaction))
            return null;
        ReactionClips poses = crouching ? reaction.Crouching ?? reaction.Standing : reaction.Standing;
        return elapsed < poses.FollowupTick
            ? (poses.Initial, Math.Max(0, elapsed - 1))
            : (poses.Followup, elapsed - poses.FollowupTick);
    }

    public int ResolveLaunchTick(string? moveId, int reactionTicks) =>
        moveId is not null && _hitReactions.TryGetValue(moveId, out var reaction) && reaction.ZeroBasedLaunchClock
            ? Math.Max(1, reactionTicks) - 1 : reactionTicks;
    public static bool ValidId(string id) => id.Length is > 0 and <= 80 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
    public static string SelectVisualId(string fighterId, string? visualOverride, string? onlyFighter) =>
        visualOverride is not null && (onlyFighter is null || onlyFighter == fighterId) ? visualOverride : fighterId;

    public static SpriteBinding Parse(string json, string expectedId) => Parse(json, expectedId, null);

    /// <summary>A data pack supplies its own closed sample resolver. Ordinary res:// binding rules stay unchanged.</summary>
    public static SpriteBinding Parse(string json, string expectedId, Func<string, string>? resolveSample)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        int version = root.TryGetProperty("schemaVersion", out var v) ? v.GetInt32() : 1;
        if (version is not (1 or 2)) throw new ArgumentException("Unsupported binding schema.");
        string id = root.TryGetProperty("visualId", out var identifier) ? identifier.GetString() ?? "" : expectedId;
        if (!ValidId(id) || !string.Equals(id, expectedId, StringComparison.Ordinal)) throw new ArgumentException("Invalid visual ID.");
        double scale = root.TryGetProperty("scale", out var s) ? s.GetDouble() : 1;
        if (!double.IsFinite(scale) || scale <= 0 || scale > 16) throw new ArgumentException("Invalid visual scale.");
        int x = root.TryGetProperty("offsetX", out var ox) ? ox.GetInt32() : 0;
        int y = root.TryGetProperty("offsetY", out var oy) ? oy.GetInt32() : 0;
        if (Math.Abs((long)x) > 8192 || Math.Abs((long)y) > 8192) throw new ArgumentException("Invalid visual offset.");
        string? fallback = root.TryGetProperty("fallback", out var f) ? f.GetString() : null;
        var clips = new Dictionary<string, SpriteClipBinding>(StringComparer.Ordinal);
        foreach (var item in root.GetProperty("clips").EnumerateObject())
        {
            var c = item.Value;
            int action = c.ValueKind == JsonValueKind.Number ? c.GetInt32() : c.GetProperty("action").GetInt32();
            string clock = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("clock", out var cl) ? cl.GetString() ?? "" : "move";
            if (clock is not ("move" or "phase")) throw new ArgumentException("Invalid clip clock.");
            int start = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("startTick", out var st) ? st.GetInt32() : 0;
            int first = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("firstFrame", out var fi) ? fi.GetInt32() : 0;
            int? last = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("lastFrame", out var la) ? la.GetInt32() : null;
            bool loop = !(c.ValueKind == JsonValueKind.Object && c.TryGetProperty("loop", out var lp)) || lp.GetBoolean();
            if (start < 0 || first < 0 || (last.HasValue && last < first)) throw new ArgumentException("Invalid clip range.");
            IReadOnlyList<int>? schedule = null;
            if (c.ValueKind == JsonValueKind.Object && c.TryGetProperty("frameSchedule", out var fs))
            {
                var values = fs.EnumerateArray().Select(v => v.GetInt32()).ToArray();
                if (values.Length is < 1 or > 4096 || values.Any(v => v < 0) || clock != "move" || loop || start != 0 || first != 0 || last.HasValue)
                    throw new ArgumentException("Invalid frame schedule.");
                schedule = Array.AsReadOnly(values);
            }
            int offsetX = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("offsetX", out var cx) ? cx.GetInt32() : 0;
            int offsetY = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("offsetY", out var cy) ? cy.GetInt32() : 0;
            string? color = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("silhouetteColor", out var sc) ? sc.GetString() : null;
            if (Math.Abs((long)offsetX) > 8192 || Math.Abs((long)offsetY) > 8192 ||
                (color is not null && (color.Length != 7 || color[0] != '#' || !color.Skip(1).All(char.IsAsciiHexDigit))))
                throw new ArgumentException("Invalid clip appearance.");
            int layer = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("layer", out var clipLayer) ? clipLayer.GetInt32() : 0;
            if (layer is < -100 or > 100) throw new ArgumentException("Invalid sprite layer.");
            clips.Add(item.Name, new SpriteClipBinding(action, clock == "move", start, first, last, loop, schedule, offsetX, offsetY, color, layer));
        }
        if (fallback is not null && !clips.ContainsKey(fallback)) throw new ArgumentException("Unknown fallback clip.");
        var moves = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        if (root.TryGetProperty("moves", out var moveData))
        {
            foreach (var move in moveData.EnumerateObject())
            {
                var stages = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var stage in move.Value.EnumerateObject())
                {
                    string target = stage.Value.GetString() ?? "";
                    if (stage.Name is not ("Startup" or "Active" or "Recovery") || !clips.ContainsKey(target))
                        throw new ArgumentException("Invalid move phase binding.");
                    stages.Add(stage.Name, target);
                }
                moves.Add(move.Name, stages);
            }
        }
        var moveTimelines = new Dictionary<string, IReadOnlyList<MoveClipSegment>>(StringComparer.Ordinal);
        if (root.TryGetProperty("moveTimelines", out var timelineData))
        {
            foreach (var move in timelineData.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(move.Name) || move.Value.ValueKind != JsonValueKind.Array)
                    throw new ArgumentException($"Invalid move timeline for {move.Name}.");
                var segments = new List<MoveClipSegment>();
                foreach (JsonElement item in move.Value.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object ||
                        !item.TryGetProperty("startTick", out var startValue) || !startValue.TryGetInt32(out int startTick) ||
                        !item.TryGetProperty("clip", out var clipValue) || clipValue.GetString() is not string clipName ||
                        startTick < 0 || !clips.ContainsKey(clipName) ||
                        (segments.Count == 0 ? startTick != 0 : startTick <= segments[^1].StartTick))
                        throw new ArgumentException($"Invalid move timeline segment for {move.Name}.");
                    segments.Add(new MoveClipSegment(startTick, clipName));
                    if (segments.Count > 32) throw new ArgumentException($"Too many move timeline segments for {move.Name}.");
                }
                if (segments.Count == 0) throw new ArgumentException($"Empty move timeline for {move.Name}.");
                moveTimelines.Add(move.Name, Array.AsReadOnly(segments.ToArray()));
            }
        }
        var effectData = new Dictionary<string, IReadOnlyList<SpriteEffectBinding>>(StringComparer.Ordinal);
        if (root.TryGetProperty("effects", out var effectRoot))
        {
            foreach (var move in effectRoot.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(move.Name) || move.Value.ValueKind != JsonValueKind.Array)
                    throw new ArgumentException($"Invalid effect list for {move.Name}.");
                var list = new List<SpriteEffectBinding>();
                foreach (JsonElement item in move.Value.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object ||
                        !item.TryGetProperty("tick", out var tickValue) || !tickValue.TryGetInt32(out int tick) ||
                        !item.TryGetProperty("clip", out var clipValue) || clipValue.GetString() is not string clipName ||
                        !clips.ContainsKey(clipName) || tick < 0 || tick > 10000)
                        throw new ArgumentException($"Invalid effect entry for {move.Name}.");
                    int offsetX = item.TryGetProperty("offsetX", out var eox) ? eox.GetInt32() : 0;
                    int offsetY = item.TryGetProperty("offsetY", out var eoy) ? eoy.GetInt32() : 0;
                    double effectScale = item.TryGetProperty("scale", out var esc) ? esc.GetDouble() : 1;
                    double alpha = item.TryGetProperty("alpha", out var eal) ? eal.GetDouble() : 1;
                    int layer = item.TryGetProperty("layer", out var ela) ? ela.GetInt32() : 30;
                    int duration = item.TryGetProperty("duration", out var edu) ? edu.GetInt32() : 30;
                    bool additive = item.TryGetProperty("additive", out var ead) && ead.GetBoolean();
                    string? sound = item.TryGetProperty("sound", out var esnd) ? esnd.GetString() : null;
                    if (sound is not null && resolveSample is not null) sound = resolveSample(sound);
                    if (Math.Abs((long)offsetX) > 8192 || Math.Abs((long)offsetY) > 8192 ||
                        !double.IsFinite(effectScale) || effectScale <= 0.05 || effectScale > 8 ||
                        !double.IsFinite(alpha) || alpha < 0 || alpha > 1 ||
                        layer is < -100 or > 100 || duration is < 1 or > 600)
                        throw new ArgumentException($"Invalid effect appearance for {move.Name}.");
                    bool followOwner = item.TryGetProperty("followOwner", out var follow) && follow.GetBoolean();
                    int? bindTicks = item.TryGetProperty("bindTicks", out var bind) ? bind.GetInt32() : null;
                    if (bindTicks is int n && (!followOwner || n <= 0 || n > duration))
                        throw new ArgumentException($"Invalid finite bind ticks for {move.Name}.");
                    list.Add(new SpriteEffectBinding(tick, clipName, offsetX, offsetY, effectScale, alpha, layer,
                        duration, additive, sound, followOwner, bindTicks));
                }
                if (list.Count > 64) throw new ArgumentException($"Too many effects for {move.Name}.");
                if (list.Count > 0) effectData.Add(move.Name, Array.AsReadOnly(list.ToArray()));
            }
        }
        var soundData = new Dictionary<string, IReadOnlyList<SpriteSoundBinding>>(StringComparer.Ordinal);
        if (root.TryGetProperty("moveSounds", out var soundRoot))
        {
            foreach (var move in soundRoot.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(move.Name) || move.Value.ValueKind != JsonValueKind.Array)
                    throw new ArgumentException($"Invalid sound list for {move.Name}.");
                if (move.Name.Length > 80 || !ValidId(move.Name))
                    throw new ArgumentException($"Invalid sound move id for {move.Name}.");
                var list = new List<SpriteSoundBinding>();
                foreach (JsonElement item in move.Value.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object ||
                        !item.TryGetProperty("tick", out var tickValue) || !tickValue.TryGetInt32(out int tick) ||
                        !item.TryGetProperty("sound", out var soundValue) ||
                        soundValue.GetString() is not string sound ||
                        tick < 0 || tick > 10000 ||
                        (resolveSample is null && !sound.StartsWith("res://", StringComparison.Ordinal)) ||
                        !sound.EndsWith(".wav", StringComparison.Ordinal))
                        throw new ArgumentException($"Invalid sound entry for {move.Name}.");
                    if (resolveSample is not null) sound = resolveSample(sound);
                    string? original = item.TryGetProperty("original", out var originalValue)
                        ? originalValue.GetString() : null;
                    if (original is { Length: > 32 })
                        throw new ArgumentException($"Invalid original sound id for {move.Name}.");
                    float volumeDb = item.TryGetProperty("volumeDb", out var gain) ? gain.GetSingle() : 0;
                    if (!float.IsFinite(volumeDb) || volumeDb < -80 || volumeDb > 6)
                        throw new ArgumentException($"Invalid sound gain for {move.Name}.");
                    int? channel = item.TryGetProperty("channel", out var channelValue) ? channelValue.GetInt32() : null;
                    if (channel is < 0 or > 255) throw new ArgumentException($"Invalid sound channel for {move.Name}.");
                    int? controller=item.TryGetProperty("sourceController",out var sourceController)?sourceController.GetInt32():null;
                    if(controller is <0 or >127)throw new ArgumentException("Invalid sound source controller.");
                    list.Add(new SpriteSoundBinding(tick, sound, original, volumeDb, channel,controller));
                }
                if (list.Count is < 1 or > 16) throw new ArgumentException($"Too many sounds for {move.Name}.");
                list.Sort(static (a, b) => a.Tick.CompareTo(b.Tick));
                soundData.Add(move.Name, Array.AsReadOnly(list.ToArray()));
            }
        }
        var reactions = new Dictionary<string, HitReactionBinding>(StringComparer.Ordinal);
        if (root.TryGetProperty("hitReactions", out var reactionData))
        {
            foreach (var item in reactionData.EnumerateObject())
            {
                var reaction = item.Value;
                if (string.IsNullOrWhiteSpace(item.Name))
                    throw new ArgumentException($"Invalid hit reaction binding for {item.Name}.");
                reactions.Add(item.Name, new HitReactionBinding(ParseReactionClips(reaction, clips, item.Name),
                    reaction.TryGetProperty("crouching", out var crouch)
                        ? ParseReactionClips(crouch, clips, item.Name + ".crouching") : null,
                    reaction.TryGetProperty("zeroBasedLaunchClock", out var clock) && clock.GetBoolean()));
            }
        }
        var states = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.TryGetProperty("states", out var stateData))
        {
            foreach (var item in stateData.EnumerateObject())
            {
                string target = item.Value.GetString() ?? "";
                if ((item.Name != "Walking" && !Enum.GetNames<FighterLogicState>().Contains(item.Name))
                    || !clips.ContainsKey(target))
                    throw new ArgumentException($"Invalid state clip binding for {item.Name}.");
                states.Add(item.Name, target);
            }
        }
        return new SpriteBinding { VisualId = id, Scale = scale, OffsetX = x, OffsetY = y, Clips = clips,
            Fallback = fallback, _moves = moves, _moveTimelines = moveTimelines,
            _hitReactions = reactions, _effects = effectData, _sounds = soundData, _states = states };
    }

    private static ReactionClips ParseReactionClips(JsonElement reaction,
        Dictionary<string, SpriteClipBinding> clips, string move)
    {
        if (reaction.ValueKind != JsonValueKind.Object ||
            !reaction.TryGetProperty("initial", out var initial) || initial.GetString() is not string initialName ||
            !reaction.TryGetProperty("followup", out var followup) || followup.GetString() is not string followupName ||
            !reaction.TryGetProperty("followupTick", out var tick) || !tick.TryGetInt32(out int switchTick) ||
            switchTick < 1 || initialName == followupName ||
            !clips.ContainsKey(initialName) || !clips.ContainsKey(followupName))
            throw new ArgumentException($"Invalid hit reaction binding for {move}.");
        return new ReactionClips(initialName, followupName, switchTick);
    }
}
