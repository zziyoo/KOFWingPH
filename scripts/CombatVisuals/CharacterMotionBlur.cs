using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Presentation;

namespace NewKOF;

/// One current-pose, trailing shutter per seat. The mask is evaluated in the
/// displayed cell's coordinates, never from a screen texture or a ghost sprite.
internal sealed class CharacterMotionBlur(int runPercent, int jumpPercent)
{
    private int _scope, _frame = -1;
    private Vector2 _step;
    private float _strength;
    private ColorRect? _quad;
    private ShaderMaterial? _material;

    internal void Observe(in PresentationFrame pose, int seat, bool frozen)
    {
        var before = pose.StateBefore;
        var after = pose.StateAfter;
        bool continuous = _frame == before.Frame && _scope == pose.Scope;
        _frame = after.Frame;
        _scope = pose.Scope;
        _step = Vector2.Zero;
        if (!continuous || frozen || after.Round.IsFinished || after.RoundOutro.IsActive ||
            after.ScriptedPause.IsActive || after.SuperPause.Frozen(seat) || after.PendingThrow != null) return;

        var a = before.Fighter(seat);
        var b = after.Fighter(seat);
        if (b.Health <= 0 || b.Health != a.Health || b.HitstopRemainingFrames > 0 ||
            b.Facing != a.Facing || b.SourceLocalPaletteFx != null || b.MaxModeRemainingFrames > 0) return;
        // In a cross-up, the airborne fighter can keep facing forward until landing.
        var x0 = a.PositionX - before.Fighter(1-seat).PositionX;
        var x1 = b.PositionX - after.Fighter(1-seat).PositionX;
        if (Math.Sign(x0.RawValue) != Math.Sign(x1.RawValue)) return;

        int percent = b.LogicState == FighterLogicState.Running ? runPercent :
            HyperJumpAfterimageController.IsHyperJump(b) ? jumpPercent : 0;
        if (percent == 0) return;
        // Running can have VelocityX == 0 even when the feet advanced. Measure
        // only this commit, in world units, before camera interpolation/shake.
        Vector2 delta = new((float)(b.PositionX - a.PositionX).ToDouble(),
            (float)(a.PositionY - b.PositionY).ToDouble());
        if (delta.LengthSquared() is < .0625f or > 256f) return;
        _strength = percent * .01f;
        _step = delta * _strength;
    }

    internal void Draw(int frame, CanvasItem? target, Texture2D? table)
    {
        if (_frame != frame || _step == Vector2.Zero || target is not { Visible: true })
        {
            Clear();
            return;
        }

        Rect2 cell;
        Texture2D? page = null;
        Color fill = Colors.White;
        if (target is Sprite2D { Texture: { } atlas, RegionEnabled: true, Centered: false } sprite)
        {
            cell = sprite.RegionRect;
            page = atlas;
        }
        else if (target is ColorRect body)
        {
            cell = new Rect2(Vector2.Zero, body.Size);
            fill = body.Color;
        }
        else
        {
            Clear();
            return;
        }

        if (_quad == null || !GodotObject.IsInstanceValid(_quad) || _quad.GetParent() != target)
        {
            ReleaseQuad();
            _material = new ShaderMaterial { Shader = Filter.Value };
            _quad = new ColorRect
            {
                Name = "CharacterMotionBlur", Material = _material, ShowBehindParent = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            target.AddChild(_quad);
        }

        // The sprite transform contains the AIR flip, facing and native scale.
        // Move trailing pixels backwards, then integrate samples towards the body.
        Vector2 travel = target.GetGlobalTransform().AffineInverse().BasisXform(_step).LimitLength(16);
        // Keep the quad on source texel boundaries. Fractional Control layout
        // rounding otherwise lets the trail shine through translucent edges.
        _quad.Position = new Vector2(Math.Min(0, -travel.X), Math.Min(0, -travel.Y)).Floor();
        _quad.Size = cell.Size + travel.Abs().Ceil();
        _material!.SetShaderParameter("atlas", page == null ? default(Variant) : page);
        _material.SetShaderParameter("geometry", page == null);
        _material.SetShaderParameter("fill_color", fill);
        _material.SetShaderParameter("cell", new Vector4(cell.Position.X, cell.Position.Y, cell.Size.X, cell.Size.Y));
        _material.SetShaderParameter("travel", travel);
        _material.SetShaderParameter("opacity", .72f * _strength);
        CombatSurface.BindTable(table, _material);
        _quad.Visible = true;
    }

    internal void Clear()
    {
        _step = Vector2.Zero;
        if (_quad == null || !GodotObject.IsInstanceValid(_quad) || !_quad.Visible) return;
        _quad.Visible = false;
        _material!.SetShaderParameter("atlas", default(Variant));
        CombatSurface.BindTable(null, _material);
    }

    private void ReleaseQuad()
    {
        if (_quad != null && GodotObject.IsInstanceValid(_quad))
        {
            _quad.Visible = false;
            _quad.Material = null;
            _quad.QueueFree();
        }
        _quad = null;
        _material?.Dispose();
        _material = null;
    }

    internal void Reset()
    {
        _frame = -1;
        _step = Vector2.Zero;
        ReleaseQuad();
    }

    internal static readonly Lazy<Shader> Filter = new(() => new Shader
    {
        Code = $$"""
            shader_type canvas_item;
            render_mode unshaded;
            {{BlendEffect.LookupCode}}
            uniform sampler2D atlas : source_color, filter_nearest, repeat_disable;
            uniform bool geometry;
            uniform vec4 fill_color : source_color;
            uniform vec4 cell;
            uniform vec2 travel;
            uniform float opacity;

            vec4 read_cell(vec2 p) {
                if (any(lessThan(p, vec2(0.0))) || any(greaterThanEqual(p, cell.zw))) return vec4(0.0);
                if (geometry) return fill_color;
                return texelFetch(atlas, ivec2(cell.xy + floor(p)), 0);
            }

            void fragment() {
                vec2 p = UV * (cell.zw + ceil(abs(travel))) + floor(min(-travel, vec2(0.0)));
                // Leave even partly transparent source pixels untouched.
                if (read_cell(p).a > 0.0) discard;
                float n = clamp(ceil(length(travel) * 1.5), 3.0, 16.0);
                vec4 sum = vec4(0.0);
                for (int i = 0; i < 16; ++i) {
                    if (float(i) >= n) break;
                    float t = (float(i) + 0.5) / n;
                    vec4 c = read_cell(p + t * travel);
                    if (c.a > 0.0) {
                        float weight = c.a * (1.0 - t);
                        sum += vec4(lookup_rgb(c.rgb), 1.0) * weight;
                    }
                }
                if (sum.a <= 0.0) discard;
                COLOR *= vec4(sum.rgb / sum.a, opacity * sum.a * (2.0 / n));
            }
            """
    });
}
