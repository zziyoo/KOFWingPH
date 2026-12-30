using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

namespace NewKOF;

/// <summary>Optional visual projection of imported AIR frames; never affects simulation.</summary>
internal sealed class MugenSpriteVisual
{
    private readonly Sprite2D _sprite;
    private readonly Material _originalMaterial;
    private ShaderMaterial? _paintMaterial;
    private Texture2D? _activeLookup;
    private bool _flash, _maxBlink;
    private (SourcePaletteRgb Add,SourcePaletteRgb Mul)? _sourcePalette;
    private readonly string _directory;
    private readonly float _scale;
    private readonly SpriteBinding _binding;
    private readonly Dictionary<string, (SpriteClipBinding Clip, ActionData Action, SpriteTimeline Timeline)> _clips;
    private readonly HashSet<string> _reported = new(StringComparer.Ordinal);
    private readonly JsonElement[] _sprites;
    // Shared exclusively between a fighter and the companions it spawns.
    private sealed class PaletteSlot { public SpritePalette? Current; }
    private readonly PaletteSlot _palette;
    private readonly bool _effect;
    private readonly record struct AssetIdentity(string? Sff, string? Act, SourceBirthPalette? Selected);
    private readonly AssetIdentity _assetIdentity;
    private readonly Dictionary<int, Texture2D> _textures = new();
    // Companions can borrow successfully bound pages. Their own failures, palette
    // lookups, material and disposal must stay independent from the fighter.
    private IReadOnlyDictionary<int, Texture2D>? _boundPages;
    private readonly HashSet<int> _missingPages = new();
    private readonly Func<string, Texture2D?> _loadTexture;
    private Rect2? _visibleLocalRect;
    private sealed record ActionData(JsonElement[] Frames, int LoopStart, bool HasExplicitLoopStart,bool Ambiguous=false);
    private sealed record ManifestData(int Localcoord, JsonElement[] Sprites, Dictionary<int, ActionData> Actions,AssetIdentity Sources);
    private sealed record SpriteTemplate(float Scale, SpriteBinding Binding,
        Dictionary<int, ActionData> Actions, JsonElement[] Sprites,AssetIdentity Sources);
    private static readonly object TemplateLock = new();
    private static readonly Dictionary<string, (ulong ManifestTime, ulong BindingTime,
        long ManifestSize, long BindingSize, SpriteTemplate Template)> TemplateByDirectory =
        new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (ulong Time, long Size, ManifestData? Data)> ManifestByDirectory =
        new(StringComparer.Ordinal);
    private static readonly Dictionary<string, ManifestData> ManifestByHash = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (ulong Time, long Size, SpriteBinding? Binding)> BindingByDirectory =
        new(StringComparer.Ordinal);
    private static readonly Dictionary<string, SpriteBinding> BindingByHash = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Task> PrefetchTasks = new(StringComparer.Ordinal);
    private static readonly Shader FlashShader = MakeShader(false);
    private static readonly Shader PaintShader = MakeShader(true);
    private static readonly Shader PaintAddShader = MakeShader(true, additive: true);

    // Preserve the original atlas UVs, alpha, blend and vertex tint. Rendering a
    // cropped sprite in place of the atlas changes nearest-neighbour rounding at
    // fractional camera zoom. Only its RGB samples are read from the local LUT.
    private static Shader MakeShader(bool paint, bool additive = false)
    {
        const string paintInputs = """
            uniform sampler2D painted : source_color, filter_nearest, repeat_disable;
            varying vec3 tint;
            void vertex() { tint = COLOR.rgb; }
            """;
        const string applyPaint = """
            vec4 source = texture(TEXTURE, UV);
            int lo = 0;
            int hi = textureSize(painted, 0).x;
            for (int i = 0; i < 8 && lo < hi && source.a > 0.0; i++) {
                int mid = (lo + hi) / 2;
                vec3 key = texelFetch(painted, ivec2(mid, 0), 0).rgb;
                if (all(equal(key, source.rgb))) {
                    COLOR.rgb = texelFetch(painted, ivec2(mid, 1), 0).rgb * tint;
                    break;
                }
                bool less = key.r != source.r ? key.r < source.r :
                    (key.g != source.g ? key.g < source.g : key.b < source.b);
                if (less) lo = mid + 1; else hi = mid;
            }
            """;
        return new Shader
        {
            Code = $$"""
                shader_type canvas_item;
                {{(additive ? "render_mode blend_add;" : "")}}
                {{(paint ? paintInputs : "")}}
                uniform bool flash = false;
                uniform bool max_blink = false;
                uniform vec4 silhouette : source_color = vec4(0.0);
                uniform bool source_palfx = false;
                uniform vec3 source_palette_add = vec3(0.0);
                uniform vec3 source_palette_mul = vec3(1.0);
                void fragment() {
                    {{(paint ? applyPaint : "")}}
                    if (flash) {
                        COLOR.rgb = vec3(1.0);
                    } else if (silhouette.a > 0.0) {
                        COLOR.rgb = silhouette.rgb;
                    } else {
                        if (source_palfx) COLOR.rgb = clamp((COLOR.rgb + source_palette_add) * source_palette_mul, vec3(0.0), vec3(1.0));
                        if (max_blink) COLOR.rgb = min(COLOR.rgb + vec3(0.22), vec3(1.0));
                    }
                }
                """
        };
    }

    public bool HasClip(string clip) => _clips.ContainsKey(clip);

    // Never substitute the fighter's fallback, a loop, or a retimed clip for an imported removal.
    internal bool HasProjectileAnimation(string clip, ProjectileAnimation animation) =>
        _clips.TryGetValue(clip, out var mapped) && mapped.Clip.Action == animation.Action &&
        mapped.Clip is { StartTick: 0, FirstFrame: 0, LastFrame: null, Loop: false, FrameSchedule: null,
            OffsetX: 0, OffsetY: 0, SilhouetteColor: null, Layer: 0 } &&
        !mapped.Action.HasExplicitLoopStart && !mapped.Action.Ambiguous &&
        mapped.Action.Frames.All(f => f.GetProperty("time").GetInt32() > 0) &&
        ClipDuration(clip) == animation.Frames;

    // The explicit isolated root plan must agree with the actual loaded manifest and atlas.
    // A generic fallback, retime, cropped/looping clip or blank sprite cannot pass as the source pose.
    internal void ValidateWinnerRoot(SourceWinnerRootBranch branch)
    {
        if(!_clips.TryGetValue(branch.Clip,out var mapped) || mapped.Clip.Action!=branch.Animation ||
            !mapped.Clip.MoveClock || mapped.Clip.StartTick!=0 || mapped.Clip.FirstFrame!=0 ||
            mapped.Clip.LastFrame is not null || mapped.Clip.Loop || mapped.Clip.FrameSchedule is not null ||
            mapped.Clip.OffsetX!=0 || mapped.Clip.OffsetY!=0 || mapped.Clip.SilhouetteColor is not null || mapped.Clip.Layer!=0 ||
            mapped.Action.LoopStart>0 || mapped.Action.Frames.Length!=branch.FrameStarts.Count)
            throw new InvalidOperationException($"Missing exact winner root AIR binding: {branch.Clip}.");

        int offset=0;
        for(int i=0;i<mapped.Action.Frames.Length;i++) {
            var f=mapped.Action.Frames[i];int duration=f.GetProperty("time").GetInt32();
            bool terminal=branch.TerminalHold && i==mapped.Action.Frames.Length-1;
            if(branch.FrameStarts[i]!=offset || (terminal?duration!=-1:duration<=0) || f.GetProperty("group").GetInt32()<0 ||
                f.GetProperty("image").GetInt32()<0 || !f.GetProperty("sprite_index").TryGetInt32(out int spriteIndex) ||
                spriteIndex<0 || spriteIndex>=_sprites.Length)
                throw new InvalidOperationException($"Unproved winner root AIR element {i+1} in {branch.Clip}.");
            // The actual manifest keeps -1; only the minimum validated span counts its first visible tick.
            offset=checked(offset+(terminal?1:duration));
            var sprite=_sprites[spriteIndex];
            var region=sprite.GetProperty("region");
            int x=region.GetProperty("x").GetInt32(), y=region.GetProperty("y").GetInt32();
            int w=region.GetProperty("w").GetInt32(), h=region.GetProperty("h").GetInt32();
            if(sprite.GetProperty("group").GetInt32()!=f.GetProperty("group").GetInt32() ||
                sprite.GetProperty("image").GetInt32()!=f.GetProperty("image").GetInt32() ||
                !TryGetTexture(region.GetProperty("page").GetInt32(),branch.Clip,out var texture) ||
                x<0 || y<0 || w<=0 || h<=0 || (long)x+w>texture.GetWidth() || (long)y+h>texture.GetHeight())
                throw new InvalidOperationException($"Missing winner root sprite for {branch.Clip} element {i+1}.");
        }
        if(offset!=branch.TotalFrames)throw new InvalidOperationException($"Stale winner root AIR duration in {branch.Clip}.");
    }

    // A held source effect must project its own actual AIR, never a synthetic timeout
    // or a similarly named looping clip. Check once, before creating its visual node.
    private static readonly string[] ScreenFrameKeys=["group","image","x","y","time"];
    internal void ValidateEffectClock(string clip,NewKOF.BattleCore.State.SourceExplodInstance effect)
    {
        if(!_clips.TryGetValue(clip,out var data))throw new InvalidOperationException("Missing Explod AIR: "+clip);
        var frames=data.Action.Frames;
        bool actualHeld=frames.Length>0 && frames[^1].GetProperty("time").GetInt32()==-1;
        if(effect.ScreenLeftTop is {} screen) {
            if(effect.LoopStart!=0 || !Mathf.IsEqualApprox(_scale,320f/screen.SourceWidth) || _binding.Scale!=1 || _binding.OffsetX!=0 || _binding.OffsetY!=0 ||
               data.Clip.Action!=effect.Animation || !data.Clip.MoveClock || data.Clip.Loop==effect.TerminalHold ||
               data.Clip.StartTick!=0 || data.Clip.FirstFrame!=0 || data.Clip.LastFrame!=null ||
               data.Clip.FrameSchedule!=null || data.Clip.OffsetX!=0 || data.Clip.OffsetY!=0 ||
               data.Clip.SilhouetteColor!=null || data.Clip.Layer!=0 || data.Action.HasExplicitLoopStart || data.Action.Ambiguous || actualHeld!=effect.TerminalHold)
                throw new InvalidOperationException("Unproved screen Explod binding: "+clip);
            var sourceLayout=new byte[checked(64+frames.Length*48)];
            bool Digest(string? hex,int offset){
                if(hex?.Length!=64 || !hex.All(Uri.IsHexDigit))return false;
                Convert.FromHexString(hex).CopyTo(sourceLayout,offset);return true;
            }
            if(!Digest(_assetIdentity.Sff,0) || _assetIdentity.Act!=null && !Digest(_assetIdentity.Act,32))
                throw new InvalidOperationException("Stale screen Explod asset identity: "+clip);
            int ticks=0;
            for(int i=0;i<frames.Length;i++){
                var f=frames[i];int duration=f.GetProperty("time").GetInt32();
                if((effect.TerminalHold && i==frames.Length-1)?duration!=-1:duration is <1 or >3600)
                    throw new InvalidOperationException("Unproved screen Explod time: "+clip);
                if(f.EnumerateObject().Any(p=>p.Name is not ("group" or "image" or "x" or "y" or "time" or "flip" or "sprite_index")) || f.GetProperty("flip").GetString()!="" || !f.GetProperty("sprite_index").TryGetInt32(out int idx) ||
                    idx<0 || idx>=_sprites.Length || f.GetProperty("group").GetInt32()<0 || f.GetProperty("image").GetInt32()<0 ||
                    _sprites[idx].GetProperty("group").GetInt32()!=f.GetProperty("group").GetInt32() ||
                    _sprites[idx].GetProperty("image").GetInt32()!=f.GetProperty("image").GetInt32())
                    throw new InvalidOperationException("Unproved screen Explod sprite: "+clip);
                int pos=64+i*48;
                foreach(var key in ScreenFrameKeys){
                    System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(sourceLayout.AsSpan(pos,4),f.GetProperty(key).GetInt32());pos+=4;
                }
                var record=_sprites[idx];var region=record.GetProperty("region");
                foreach(int v in new[]{record.GetProperty("origin_x").GetInt32(),record.GetProperty("origin_y").GetInt32(),region.GetProperty("w").GetInt32(),region.GetProperty("h").GetInt32(),region.GetProperty("page").GetInt32(),region.GetProperty("x").GetInt32(),region.GetProperty("y").GetInt32()}){
                    System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(sourceLayout.AsSpan(pos,4),v);pos+=4;
                }
                ticks=checked(ticks+Math.Max(1,duration));
            }
            if(ticks!=effect.AnimationLength || !string.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(sourceLayout)),screen.AirLayout,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Stale screen Explod source elements: "+clip);
        }
        if(!actualHeld && !effect.TerminalHold)return; // preserve certified finite-only presentations
        if(!effect.TerminalHold || !actualHeld || data.Clip.Action!=effect.Animation ||
            !data.Clip.MoveClock || data.Clip.Loop || data.Clip.StartTick!=0 ||
            data.Clip.FirstFrame!=0 || data.Clip.LastFrame.HasValue || data.Clip.FrameSchedule!=null ||
            data.Action.HasExplicitLoopStart || effect.LoopStart!=0)
            throw new InvalidOperationException("Explod held-tail presentation is not its compiled AIR: "+clip);
        int span=1; // one addressable sample for the final unbounded element
        for(int i=0;i<frames.Length-1;i++) {
            int duration=frames[i].GetProperty("time").GetInt32();
            if(duration<=0 || duration>3600)throw new InvalidOperationException("Unproved Explod AIR timing: "+clip);
            span=checked(span+duration);
        }
        if(span!=effect.AnimationLength)throw new InvalidOperationException("Stale Explod held-tail span: "+clip);
    }

    public int ClipDuration(string clip) => _clips.TryGetValue(clip, out var value)
        ? value.Clip.FirstPassFrames(value.Timeline) : 0;

    internal bool Silhouette { get; private set; }
    internal Sprite2D CanvasSprite => _sprite;
    internal Texture2D? ActiveLookup => _activeLookup;
    private CompanionBlend? _blend;
    internal bool UsesBlend(CombatVisualPlan? plan, string clip) =>
        plan?.Blend(_binding.VisualId, clip) is { } config && BlendEffect.Parse(config.Mode) != BlendMode.Legacy;

    internal void ConfigureBlend(CombatVisualPlan? plan, string clip)
    {
        if (plan?.Blend(_binding.VisualId, clip) is { } config && BlendEffect.Parse(config.Mode) != BlendMode.Legacy)
            _blend = new CompanionBlend(_sprite, config);
    }

    internal (int Frames, bool Repeats)? AutomaticAirTechTiming =>
        _clips.TryGetValue(AirTechPose.AuthoredSpriteClip, out var roll)
            ? (roll.Clip.FirstPassFrames(roll.Timeline), roll.Timeline.Repeats)
            : null;
    public IReadOnlyList<SpriteEffectBinding> EffectsFor(string moveId) => _binding.EffectsFor(moveId);
    public IReadOnlyList<SpriteSoundBinding> SoundsFor(string moveId) => _binding.SoundsFor(moveId);
    public (string Clip, int Tick)? HitReactionClip(string? moveId, int elapsed, bool crouching = false) =>
        _binding.ResolveHitReaction(moveId, elapsed, crouching) is { } result && HasClip(result.Clip) ? result : null;
    public int LaunchReactionTick(string? moveId, int reactionTicks) =>
        _binding.ResolveLaunchTick(moveId, reactionTicks);
    public string StateClip(string defaultClip, string state)
    {
        string clip = _binding.ResolveStateClip(defaultClip, state);
        return HasClip(clip) ? clip : defaultClip;
    }

    // Read-only projection for correlating committed battle frames with AIR data.
    public string Describe(string clip, int visualFrame, int moveFrame, bool inMove, string? moveId, string phase)
    {
        (string Clip, int Tick) selection = inMove
            ? _binding.ResolveMoveClip(clip, moveId, phase, moveFrame)
            : (clip, visualFrame);
        clip = selection.Clip;
        if (!_clips.TryGetValue(clip, out var mapped) &&
            (_binding.Fallback is null || !_clips.TryGetValue(_binding.Fallback, out mapped)))
            return $"clip={clip} fallback=geometry";
        int elapsed = inMove && mapped.Clip.MoveClock ? selection.Tick : visualFrame;
        int tick = (int)Math.Min(int.MaxValue, (long)Math.Max(0, elapsed) + mapped.Clip.StartTick);
        int index = mapped.Clip.FrameAt(mapped.Timeline, tick, mapped.Action.Frames.Length);
        JsonElement frame = mapped.Action.Frames[index];
        return $"clip={clip} action={mapped.Clip.Action} tick={tick} frame={index} sprite={frame.GetProperty("group").GetInt32()},{frame.GetProperty("image").GetInt32()} sprite_index={frame.GetProperty("sprite_index")} duration={frame.GetProperty("time").GetInt32()}" +
            (mapped.Clip.Layer != 0 ? $" layer={_sprite.ZIndex}" : "");
    }

    private MugenSpriteVisual(Node2D root, string directory, float scale,
        SpriteBinding binding, Dictionary<int, ActionData> actions, JsonElement[] sprites,AssetIdentity sources, Func<string, Texture2D?> loadTexture)
    {
        _directory = directory; _scale = scale * (float)binding.Scale; _binding = binding; _sprites = sprites; _assetIdentity=sources; _loadTexture = loadTexture;
        _palette = new PaletteSlot();
        _clips = new(StringComparer.Ordinal);
        foreach (var (name, clip) in binding.Clips)
        {
            if (!actions.TryGetValue(clip.Action, out var action)) continue;
            _clips.Add(name, (clip, action, CreateClipTimeline(clip, action)));
        }
        (_sprite, _originalMaterial) = CreateSprite(root, additive: false);
    }

    private static SpriteTimeline CreateClipTimeline(SpriteClipBinding clip, ActionData action)
    {
        if (clip.FrameSchedule is not null && clip.FrameSchedule.Any(index => index >= action.Frames.Length))
            throw new ArgumentException($"Scheduled frame outside action {clip.Action}.");
        return new SpriteTimeline(action.Frames.Select(f => f.GetProperty("time").GetInt32()),
            action.LoopStart, clip.Loop, clip.FirstFrame, clip.LastFrame);
    }

    private MugenSpriteVisual(Node2D root, MugenSpriteVisual source, bool additive, bool independent = false)
    {
        _directory = source._directory;
        _scale = source._scale;
        _binding = source._binding;
        _sprites = source._sprites; _assetIdentity=source._assetIdentity;
        // The selected ACT is already baked into the original atlas. A direct ownpal=1
        // birth must never acquire subsequent editor replacements or a local root effect.
        _palette = independent ? new PaletteSlot() : source._palette;
        _effect = true;
        _loadTexture = source._loadTexture;
        _boundPages = source._boundPages;
        _clips = source._clips;
        (_sprite, _originalMaterial) = CreateSprite(root, additive);
    }

    internal MugenSpriteVisual CreateObjectCompanion(Node2D root, SourceBirthPalette? selected)
    {
        if (selected is null) return CreateCompanion(root);
        if (_assetIdentity.Selected != selected || _palette.Current is not null)
            throw new InvalidOperationException("Object birth palette differs from the selected source atlas.");
        return new(root, this, additive: false, independent: true);
    }

    internal void SetPalette(SpritePalette? palette) =>
        _palette.Current = palette?.VisualId == _binding.VisualId ? palette : null;

    public MugenSpriteVisual CreateCompanion(Node2D root, bool additive = false) => new(root, this, additive);

    /// <summary>Copy the currently rendered frame into a detached ghost sprite.</summary>
    public bool CaptureSnapshot(Node2D parent)
    {
        if (!_sprite.Visible || _sprite.Texture is null)
            return false;
        var ghost = new Sprite2D
        {
            Centered = _sprite.Centered,
            RegionEnabled = _sprite.RegionEnabled,
            RegionRect = _sprite.RegionRect,
            Texture = _sprite.Texture,
            TextureFilter = _sprite.TextureFilter,
            Transform = _sprite.Transform,
            FlipH = _sprite.FlipH,
            FlipV = _sprite.FlipV,
            Visible = true,
        };
        if (_activeLookup is not null && _paintMaterial is not null)
        {
            // A detached afterimage must not inherit later poses or hit flashes.
            var snapshot = (ShaderMaterial)_paintMaterial.Duplicate();
            snapshot.SetShaderParameter("flash", false);
            snapshot.SetShaderParameter("max_blink", false);
            snapshot.SetShaderParameter("silhouette", Colors.Transparent);
            ghost.Material = snapshot;
        }
        parent.AddChild(ghost);
        return true;
    }

    private static (Sprite2D Sprite, Material Material) CreateSprite(Node2D root, bool additive)
    {
        Material material = additive
            ? new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
            : new ShaderMaterial { Shader = FlashShader };
        var sprite = new Sprite2D { Centered = false, RegionEnabled = true, Material = material,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, Visible = false };
        root.AddChild(sprite);
        return (sprite, material);
    }

    private void ApplyPaint(Texture2D? lookup)
    {
        if (ReferenceEquals(lookup, _activeLookup)) return;
        _activeLookup = lookup;
        Material next = _originalMaterial;
        if (lookup is not null)
        {
            _paintMaterial ??= new ShaderMaterial
            {
                Shader = _originalMaterial is CanvasItemMaterial ? PaintAddShader : PaintShader
            };
            _paintMaterial.SetShaderParameter("painted", lookup);
            next = _paintMaterial;
        }
        if (next == _sprite.Material) return;
        _sprite.Material = next;
        ApplySourcePalette();
        SetFlash(_flash);
        SetMaxBlink(_maxBlink);
    }

    public static MugenSpriteVisual? TryLoad(Node2D root, string fighterId, bool required = false,
        string baseDirectory = "res://data/imported-characters/", Func<string, Texture2D?>? loadTexture = null)
    {
        if (!SpriteBinding.ValidId(fighterId))
        {
            if (required) GD.PushWarning("MUGEN: invalid visual ID; geometric fallback.");
            return null;
        }
        string? directory = ResolveDirectory(fighterId, baseDirectory);
        if (directory is null)
        {
            if (required) GD.PushWarning($"MUGEN {fighterId}: missing manifest or binding; geometric fallback.");
            return null;
        }
        string bindingPath = directory + "binding.json";
        string manifestPath = directory + "manifest.json";
        long perfParse = PerfProbe.Begin();
        try
        {
            SpriteTemplate template = LoadTemplate(directory, bindingPath, manifestPath, fighterId);
            var visual = new MugenSpriteVisual(root, directory, template.Scale, template.Binding,
                template.Actions, template.Sprites, template.Sources, loadTexture ?? LoadProjectTexture);
            PerfProbe.End("sprite-bind-parse", perfParse,
                $"dir={fighterId} actions={template.Actions.Count} sprites={template.Sprites.Length} clips={visual._clips.Count}");
            return visual;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException or OverflowException or FormatException or System.IO.IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Invalid optional MUGEN presentation for {fighterId}: {ex.Message}");
            return null;
        }
    }

    /// <summary>Read timing from the canonical selected fighter template, without creating
    /// graphics nodes, loading textures or consulting the current renderer.</summary>
    internal static int? ReadAutomaticAirTechFrames(string visualId)
    {
        if (!SpriteBinding.ValidId(visualId) || ResolveDirectory(visualId) is not { } directory)
            return null;
        try
        {
            var template = LoadTemplate(directory, directory + "binding.json", directory + "manifest.json", visualId);
            return template.Binding.Clips.TryGetValue(AirTechPose.AuthoredSpriteClip, out var clip) &&
                template.Actions.TryGetValue(clip.Action, out var action)
                ? clip.FirstPassFrames(CreateClipTimeline(clip, action)) : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException or OverflowException or FormatException or System.IO.IOException or UnauthorizedAccessException)
        {
            // Rendering reports invalid optional art itself. Use the normal geometry
            // timing instead of preventing the hosted round from starting.
            return null;
        }
    }

    internal static string? ResolveDirectory(string fighterId,
        string baseDirectory = "res://data/imported-characters/")
    {
        // MVP-A packages only data/characters; research profiles still live under
        // data/imported-characters. Prefer the packaged tree, then the legacy tree.
        string[] roots = baseDirectory == "res://data/imported-characters/"
            ? new[] { "res://data/characters/", "res://data/imported-characters/" }
            : new[] { baseDirectory };
        foreach (string baseRoot in roots)
        {
            string candidate = $"{baseRoot}{fighterId}/";
            if (Godot.FileAccess.FileExists(candidate + "binding.json") &&
                Godot.FileAccess.FileExists(candidate + "manifest.json"))
                return candidate;
        }
        return null;
    }

    /// <summary>Parse a visual's manifest/binding off the main thread while menus are visible.</summary>
    internal static void Prefetch(string fighterId)
    {
        if (!SpriteBinding.ValidId(fighterId))
            return;
        string? directory = ResolveDirectory(fighterId);
        if (directory is null)
            return;
        string manifestPath = directory + "manifest.json";
        string bindingPath = directory + "binding.json";
        ulong manifestTime = Godot.FileAccess.GetModifiedTime(manifestPath);
        ulong bindingTime = Godot.FileAccess.GetModifiedTime(bindingPath);
        long manifestSize = FileLength(manifestPath);
        long bindingSize = FileLength(bindingPath);
        lock (TemplateLock)
        {
            if (TryCachedTemplate(directory, manifestTime, bindingTime, manifestSize, bindingSize, out _))
                return;
            if (PrefetchTasks.ContainsKey(directory))
                return;
        }
        string manifestText = Godot.FileAccess.GetFileAsString(manifestPath);
        string bindingText = Godot.FileAccess.GetFileAsString(bindingPath);
        Task task = Task.Run(() =>
        {
            try
            {
                BuildTemplate(directory, bindingPath, manifestPath, manifestTime, bindingTime,
                    manifestSize, bindingSize, manifestText, bindingText, fighterId);
            }
            catch
            {
                // TryLoad falls back to synchronous parsing and reports the real error.
            }
        });
        lock (TemplateLock) { PrefetchTasks[directory] = task; }
    }

    internal static IReadOnlyList<string>? PrefetchedAudio(string visualId)
    {
        string? directory = ResolveDirectory(visualId);
        if (directory is null) return Array.Empty<string>();
        lock (TemplateLock)
        {
            if (TemplateByDirectory.TryGetValue(directory, out var template))
                return template.Template.Binding.AudioPaths;
            if (PrefetchTasks.TryGetValue(directory, out var task) && task.IsCompleted)
                return Array.Empty<string>(); // The regular loader reports a failed optional binding.
        }
        return null;
    }

    private static SpriteTemplate LoadTemplate(string directory, string bindingPath, string manifestPath,
        string fighterId)
    {
        ulong manifestTime = Godot.FileAccess.GetModifiedTime(manifestPath);
        ulong bindingTime = Godot.FileAccess.GetModifiedTime(bindingPath);
        long manifestSize = FileLength(manifestPath);
        long bindingSize = FileLength(bindingPath);
        Task? pending;
        lock (TemplateLock)
        {
            if (TryCachedTemplate(directory, manifestTime, bindingTime, manifestSize, bindingSize, out var cached))
                return cached;
            PrefetchTasks.TryGetValue(directory, out pending);
        }
        if (pending is not null)
        {
            try { pending.Wait(); } catch { }
            lock (TemplateLock)
            {
                if (TryCachedTemplate(directory, manifestTime, bindingTime, manifestSize, bindingSize, out var ready))
                    return ready;
            }
        }
        string manifestText = Godot.FileAccess.GetFileAsString(manifestPath);
        string bindingText = Godot.FileAccess.GetFileAsString(bindingPath);
        return BuildTemplate(directory, bindingPath, manifestPath, manifestTime, bindingTime,
            manifestSize, bindingSize, manifestText, bindingText, fighterId);
    }

    private static bool TryCachedTemplate(string directory, ulong manifestTime, ulong bindingTime,
        long manifestSize, long bindingSize, out SpriteTemplate template)
    {
        if (TemplateByDirectory.TryGetValue(directory, out var cached) &&
            cached.ManifestTime == manifestTime && cached.BindingTime == bindingTime &&
            cached.ManifestSize == manifestSize && cached.BindingSize == bindingSize)
        {
            template = cached.Template;
            return true;
        }
        template = null!;
        return false;
    }

    private static SpriteTemplate BuildTemplate(string directory, string bindingPath, string manifestPath,
        ulong manifestTime, ulong bindingTime, long manifestSize, long bindingSize,
        string manifestText, string bindingText, string fighterId)
    {
        string manifestHash = HashText(manifestText);
        string bindingHash = HashText(bindingText + "\n" + fighterId);
        ManifestData? manifest;
        SpriteBinding? binding;
        lock (TemplateLock)
        {
            ManifestByDirectory.TryGetValue(manifestPath, out var manifestCached);
            manifest = manifestCached.Data is not null && manifestCached.Time == manifestTime &&
                manifestCached.Size == manifestSize
                ? manifestCached.Data : (ManifestByHash.TryGetValue(manifestHash, out var byHash) ? byHash : null);
            BindingByDirectory.TryGetValue(bindingPath, out var bindingCached);
            binding = bindingCached.Binding is not null && bindingCached.Time == bindingTime &&
                bindingCached.Size == bindingSize
                ? bindingCached.Binding : (BindingByHash.TryGetValue(bindingHash, out var byHash2) ? byHash2 : null);
        }
        if (manifest is null)
        {
            using JsonDocument document = JsonDocument.Parse(manifestText);
            JsonElement rootData = document.RootElement;
            int localcoord = rootData.GetProperty("localcoord").GetInt32();
            if (localcoord <= 0 || localcoord > 8192)
                throw new ArgumentException("Invalid localcoord.");
            JsonElement[] sprites = rootData.GetProperty("sprites").EnumerateArray().Select(x => x.Clone()).ToArray();
            var actions = new Dictionary<int, ActionData>();
            foreach (JsonElement a in rootData.GetProperty("actions").EnumerateArray())
            {
                JsonElement[] frames = a.GetProperty("frames").EnumerateArray().Select(x => x.Clone()).ToArray();
                if (frames.Length == 0) continue;
                var marker=a.GetProperty("loop_start");
                bool declared=marker.ValueKind!=JsonValueKind.Null;
                int loop=declared?marker.GetInt32():0;
                if (loop >= frames.Length) loop = 0;
                int id=a.GetProperty("action").GetInt32();
                if(!actions.TryAdd(id,new ActionData(frames,loop,declared)))actions[id]=actions[id] with {Ambiguous=true};
            }
            string? Asset(string k)=>rootData.TryGetProperty("sources",out var info) && info.ValueKind==JsonValueKind.Object &&
                info.TryGetProperty(k,out var value) && value.ValueKind==JsonValueKind.String?value.GetString():null;
            string? sff = Asset("sff_sha256"), act = Asset("act_sha256");
            SourceBirthPalette? selected = null;
            if (sff is not null && act is not null && rootData.TryGetProperty("paletteSelection", out var selection) &&
                selection.GetProperty("palettePolicy").GetString() == "sff-v1-base-remap" &&
                selection.GetProperty("runtimeRemap").ValueKind == JsonValueKind.False &&
                selection.GetProperty("actSha256").GetString() == act &&
                rootData.GetProperty("options").GetProperty("palette_policy").GetString() == "source-v1-selected")
                selected = new(selection.GetProperty("slot").GetInt32(), act, sff);
            manifest = new ManifestData(localcoord,sprites,actions,new(sff, act, selected));
            lock (TemplateLock)
            {
                ManifestByHash[manifestHash] = manifest;
                ManifestByDirectory[manifestPath] = (manifestTime, manifestSize, manifest);
            }
        }
        if (binding is null)
        {
            binding = SpriteBinding.Parse(bindingText, fighterId);
            lock (TemplateLock)
            {
                BindingByHash[bindingHash] = binding;
                BindingByDirectory[bindingPath] = (bindingTime, bindingSize, binding);
            }
        }
        var template = new SpriteTemplate(320f / manifest.Localcoord, binding, manifest.Actions, manifest.Sprites, manifest.Sources);
        lock (TemplateLock)
        {
            TemplateByDirectory[directory] = (manifestTime, bindingTime, manifestSize, bindingSize, template);
        }
        return template;
    }

    private static string HashText(string text) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(text)));

    private static long FileLength(string path)
    {
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
        return file is null ? -1 : (long)file.GetLength();
    }

    private static Texture2D? LoadProjectTexture(string path) =>
        ResourceLoader.Exists(path, "Texture2D") ? ResourceLoader.Load<Texture2D>(path) : null;

    // Keep only pages referenced by the bound AIR actions resident during a bout.
    // Managed matches call this while binding the round, before their first tick.
    // Avoid another Exists/Load round trip on projectile and end-clip creation.
    public void PreloadBoundTextures()
    {
        long perfPreload = PerfProbe.Begin();
        int loaded = 0, total = 0;
        foreach (int page in _clips.Values.SelectMany(c => c.Action.Frames)
            .Where(f => f.GetProperty("sprite_index").ValueKind == JsonValueKind.Number)
            .Select(f => f.GetProperty("sprite_index").GetInt32())
            .Where(i => i >= 0 && i < _sprites.Length)
            .Select(i => _sprites[i].GetProperty("region").GetProperty("page").GetInt32())
            .Distinct().Order())
        {
            total++;
            if (TryGetTexture(page, "preload", out var atlas))
            {
                _palette.Current?.VerifyPage(page, atlas);
                loaded++;
            }
        }
        if (Game.ResourceWarmup.FirstMoveEnabled) _boundPages = _textures;
        PerfProbe.End("sprite-atlas-preload", perfPreload, $"dir={_directory} pages={total} hit={loaded}");
    }

    private bool TryGetTexture(int page, string clip, out Texture2D texture)
    {
        if (_effect && _boundPages != null && _boundPages.TryGetValue(page, out texture!)) return true;
        if (_textures.TryGetValue(page, out texture!)) return true;
        texture = null!;
        if (page < 0 || page > 10000) return Missing($"invalid atlas page {page}");
        if (_missingPages.Contains(page)) return Missing($"missing atlas {page}");
        long loadStart = System.Diagnostics.Stopwatch.GetTimestamp();
        Texture2D? loaded;
        try { loaded = _loadTexture(_directory + $"atlas-{page:000}.png"); }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _missingPages.Add(page);
            return Missing($"failed to load atlas {page}: {ex.Message}");
        }
        if (loaded is null) { _missingPages.Add(page); return Missing($"failed to load atlas {page}"); }
        texture = loaded;
        _textures.Add(page, texture);
        PerfProbe.End("atlas-texture-load", loadStart, $"path={_directory}atlas-{page:000}.png clip={clip}");
        if (OS.GetCmdlineUserArgs().Contains("--sprite-load-audit"))
            GD.Print($"[SpriteLoadAudit] clip={clip} page={page} path={_directory}atlas-{page:000}.png milliseconds={System.Diagnostics.Stopwatch.GetElapsedTime(loadStart).TotalMilliseconds:F3}");
        return true;
    }

    public void Dispose() { _sprite.Visible = false; _sprite.Texture = null; _textures.Clear(); _sprite.QueueFree(); }
    public void Hide() => _sprite.Visible = false;
    public string DescribeBounds() => $"opaque={_visibleLocalRect} region={_sprite.RegionRect} position={_sprite.GlobalPosition} scale={_sprite.GlobalScale} visible={VisibleWorldRect}";
    public Rect2? VisibleWorldRect
    {
        get
        {
            if (!_sprite.Visible || _sprite.Texture is null || _visibleLocalRect is not Rect2 rect) return null;
            Vector2 a = _sprite.GlobalTransform * rect.Position;
            Vector2 b = _sprite.GlobalTransform * rect.End;
            return new Rect2(a, b-a).Abs();
        }
    }
    public void SetFlash(bool enabled)
    {
        _flash = enabled;
        (_sprite.Material as ShaderMaterial)?.SetShaderParameter("flash", enabled);
    }

    public void SetMaxBlink(bool enabled)
    {
        _maxBlink = enabled;
        (_sprite.Material as ShaderMaterial)?.SetShaderParameter("max_blink", enabled);
    }

    // Palette samples are authoritative committed logic state; repeated draws and
    // changes only to remaining time do not touch uniforms or advance it.
    public void SetSourceLocalPaletteFx(SourceLocalPaletteFx? sample)
    {
        (SourcePaletteRgb Add,SourcePaletteRgb Mul)? next=sample is null?null:(sample.Add,sample.Mul);
        if(_sourcePalette==next)return;
        _sourcePalette=next;
        ApplySourcePalette();
    }

    private void ApplySourcePalette()
    {
        var next = _sourcePalette;
        var material = _sprite.Material as ShaderMaterial;
        if(next is not null && material is null)throw new InvalidOperationException("Linked local source PalFX needs its sprite material.");
        material?.SetShaderParameter("source_palfx",next.HasValue);
        if(next is {} lanes){
            material!.SetShaderParameter("source_palette_add",new Vector3(lanes.Add.R/255f,lanes.Add.G/255f,lanes.Add.B/255f));
            material.SetShaderParameter("source_palette_mul",new Vector3(lanes.Mul.R/256f,lanes.Mul.G/256f,lanes.Mul.B/256f));
        }
    }

    private bool Missing(string message)
    {
        if (_reported.Add(message)) GD.PushWarning($"MUGEN {_binding.VisualId}: {message}; geometric fallback.");
        Hide();
        return false;
    }

    public bool Apply(string clip, int visualFrame, int moveFrame, bool inMove, bool facingLeft, string? moveId = null,
        string phase = "", float rotationDegrees = 0)
    {
        _blend?.Before();
        bool visible = ApplyFrame(clip, visualFrame, moveFrame, inMove, facingLeft, moveId, phase, rotationDegrees);
        if (visible) _blend?.After(_activeLookup);
        return visible;
    }

    private bool ApplyFrame(string clip, int visualFrame, int moveFrame, bool inMove, bool facingLeft,
        string? moveId, string phase, float rotationDegrees)
    {
        (string Clip, int Tick) selection = inMove
            ? _binding.ResolveMoveClip(clip, moveId, phase, moveFrame)
            : (clip, visualFrame);
        clip = selection.Clip;
        if (!_clips.TryGetValue(clip, out var mapped) &&
            (_binding.Fallback is null || !_clips.TryGetValue(_binding.Fallback, out mapped)))
            return Missing($"unmapped clip or missing action: {clip}");
        try
        {
            int elapsed = inMove && mapped.Clip.MoveClock ? selection.Tick : visualFrame;
            long shifted = (long)Math.Max(0, elapsed) + mapped.Clip.StartTick;
            JsonElement frame = mapped.Action.Frames[mapped.Clip.FrameAt(mapped.Timeline, (int)Math.Min(int.MaxValue, shifted), mapped.Action.Frames.Length)];
            var index = frame.GetProperty("sprite_index");
            if (index.ValueKind == JsonValueKind.Null)
            {
                Hide();
                // Negative identifiers are intentional AIR blank frames; missing positive keys use fallback.
                return frame.GetProperty("group").GetInt32() < 0 || frame.GetProperty("image").GetInt32() < 0 ||
                    Missing($"missing sprite in clip {clip}");
            }
            int spriteIndex = index.GetInt32();
            if (spriteIndex < 0 || spriteIndex >= _sprites.Length) return Missing($"invalid sprite index {spriteIndex}");
            JsonElement sprite = _sprites[spriteIndex], region = sprite.GetProperty("region");
            int page = region.GetProperty("page").GetInt32();
            if (!TryGetTexture(page, clip, out var texture)) return false;
            string flip = frame.GetProperty("flip").GetString() ?? "";
            bool h = flip.Contains('H'), v = flip.Contains('V');
            float x = frame.GetProperty("x").GetInt32(), y = frame.GetProperty("y").GetInt32();
            int ox = sprite.GetProperty("origin_x").GetInt32(), oy = sprite.GetProperty("origin_y").GetInt32();
            float face = facingLeft ? -1 : 1;
            int rx = region.GetProperty("x").GetInt32(), ry = region.GetProperty("y").GetInt32();
            int rw = region.GetProperty("w").GetInt32(), rh = region.GetProperty("h").GetInt32();
            if (rx < 0 || ry < 0 || rw <= 0 || rh <= 0 || (long)rx + rw > texture.GetWidth() || (long)ry + rh > texture.GetHeight())
                return Missing($"invalid atlas region in {clip}");
            _sprite.Texture = texture;
            _sprite.RegionRect = new Rect2(rx, ry, rw, rh);
            ApplyPaint(_palette.Current?.Lookup(_effect, spriteIndex, page, texture));
            _visibleLocalRect = new Rect2(0, 0, rw, rh);
            if (sprite.TryGetProperty("opaqueBounds", out JsonElement bounds))
            {
                if (bounds.ValueKind == JsonValueKind.Null) _visibleLocalRect = null;
                else
                {
                    int bx = bounds.GetProperty("x").GetInt32(), by = bounds.GetProperty("y").GetInt32();
                    int bw = bounds.GetProperty("w").GetInt32(), bh = bounds.GetProperty("h").GetInt32();
                    if (bx < 0 || by < 0 || bw <= 0 || bh <= 0 || bx > rw-bw || by > rh-bh)
                        return Missing($"invalid opaque bounds in {clip}");
                    _visibleLocalRect = new Rect2(bx, by, bw, bh);
                }
            }
            var origin = new Vector2(face * (x + _binding.OffsetX + mapped.Clip.OffsetX + (h ? ox : -ox)) * _scale,
                (y + _binding.OffsetY + mapped.Clip.OffsetY + (v ? oy : -oy)) * _scale);
            var axisX = new Vector2(face * (h ? -_scale : _scale), 0);
            var axisY = new Vector2(0, v ? -_scale : _scale);
            if (rotationDegrees != 0)
            {
                // Rotate the trimmed sprite about its own center; the fighter's root and
                // battle-space coordinates remain unchanged, even for mirrored atlas cells.
                float angle = Mathf.DegToRad(rotationDegrees);
                Vector2 center = (rw * axisX + rh * axisY) * 0.5f;
                origin += center - center.Rotated(angle);
                axisX = axisX.Rotated(angle);
                axisY = axisY.Rotated(angle);
            }
            _sprite.Transform = new Transform2D(axisX, axisY, origin);
            _sprite.ZIndex = mapped.Clip.Layer;
            Silhouette = mapped.Clip.SilhouetteColor != null;
            if (_originalMaterial is ShaderMaterial && _sprite.Material is ShaderMaterial material)
                material.SetShaderParameter("silhouette", mapped.Clip.SilhouetteColor is string color
                    ? Color.FromHtml(color) : Colors.Transparent);
            _sprite.Visible = true;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException or OverflowException or FormatException or System.IO.IOException or UnauthorizedAccessException)
        {
            return Missing($"invalid frame in {clip}: {ex.Message}");
        }
    }
}
