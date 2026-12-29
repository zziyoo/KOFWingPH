using Godot;

namespace NewKOF.Game;

/// <summary>
/// Extract local transform curves before a GLB enters the scene tree. The imported
/// player never runs. All clips share the visual clock but wrap at their own lengths.
/// </summary>
internal sealed class Stage3DMotion
{
    private readonly record struct Curve(Animation Clip, int Index, Node3D Target, Animation.TrackType Kind);
    private readonly List<Curve> _curves = new();

    public void Bind(Node3D set, int expected)
    {
        if (expected == 0) return;
        var player = set.GetChildren().OfType<AnimationPlayer>().SingleOrDefault();
        if (player == null || player.GetScript().VariantType != Variant.Type.Nil ||
            player.GetChildCount() != 0 || player.RootNode.ToString() != "..")
            throw new InvalidOperationException("expected one local GLB AnimationPlayer rooted at its parent");

        var bound = new HashSet<(Node3D, Animation.TrackType)>();
        int clips = 0;
        foreach (string name in player.GetAnimationList())
        {
            if (name == "RESET") continue;
            Animation clip = player.GetAnimation(name);
            if (!double.IsFinite(clip.Length) || clip.Length <= 0 || clip.GetScript().VariantType != Variant.Type.Nil)
                throw new InvalidOperationException($"invalid animation {name}");
            clips++;
            for (int i = 0; i < clip.GetTrackCount(); ++i)
            {
                var kind = clip.TrackGetType(i);
                var path = clip.TrackGetPath(i);
                if (kind is not (Animation.TrackType.Position3D or Animation.TrackType.Rotation3D or
                        Animation.TrackType.Scale3D) || path.IsAbsolute() || path.GetSubNameCount() != 0 ||
                    path.ToString().Split('/').Any(part => part is "." or ".." or "") ||
                    set.GetNodeOrNull<Node3D>(path) is not { } target || !set.IsAncestorOf(target))
                    throw new InvalidOperationException($"unsupported animation track {name}/{path}");

                // Godot inserts a one-key rest pose for other animated nodes in
                // every clip. Those keys must not reset concurrently moving nodes.
                if (!clip.TrackIsEnabled(i) || clip.TrackGetKeyCount(i) < 2) continue;
                if (!bound.Add((target, kind)))
                    throw new InvalidOperationException($"ambiguous animation target {path}/{kind}");
                _curves.Add(new Curve(clip, i, target, kind));
            }
        }
        if (clips != expected || bound.Count == 0)
            throw new InvalidOperationException($"expected {expected} active transform clips, imported {clips}");
        set.RemoveChild(player);
        player.Free();
        GD.Print($"[StageMotion] clips={clips} curves={_curves.Count} targets={bound.Select(t => t.Item1).Distinct().Count()}");
    }

    public void Sample(double seconds)
    {
        foreach (var (clip, index, target, kind) in _curves)
        {
            double position = seconds % clip.Length;
            switch (kind)
            {
                case Animation.TrackType.Position3D:
                    target.Position = clip.PositionTrackInterpolate(index, position);
                    break;
                case Animation.TrackType.Rotation3D:
                    target.Quaternion = clip.RotationTrackInterpolate(index, position).Normalized();
                    break;
                case Animation.TrackType.Scale3D:
                    target.Scale = clip.ScaleTrackInterpolate(index, position);
                    break;
            }
        }
    }
}
