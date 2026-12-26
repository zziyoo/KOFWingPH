using System.Text.Json;
using Godot;

namespace NewKOF.Game;

/// <summary>Optional, visual-only portion of a schema 1 stage. Distances are in meters.</summary>
public sealed record Stage3DSettings
{
    public required string Scene { get; init; }
    public string? Background { get; init; }
    public string? Foreground { get; init; }
    public float UnitsPerMeter { get; init; }
    public float Distance { get; init; }
    public float PitchDegrees { get; init; }
    public float Far { get; init; }
    public bool Orthographic { get; init; }
    public bool VertexColors { get; init; }
    public float ContactOpacity { get; init; }
    public Color Sky { get; init; }
    public Color Ambient { get; init; }
    public float AmbientEnergy { get; init; }
    public Color Sun { get; init; }
    public float SunEnergy { get; init; }
    public float SunPitch { get; init; }
    public float SunYaw { get; init; }

    public static Stage3DSettings Parse(JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Object)
            throw new FormatException("stage3d must be an object");

        string? ScenePath(string field)
        {
            if (!json.TryGetProperty(field, out var item))
                return null;
            string path = item.GetString() ?? "";
            if (!path.StartsWith("res://", StringComparison.Ordinal) || path.Contains("..") ||
                path.Contains('\\') || Path.GetExtension(path) is not (".glb" or ".gltf" or ".tscn"))
                throw new FormatException($"invalid local scene {field}={path}");
            return path;
        }
        float Number(string field, float value, float min, float max)
        {
            if (!json.TryGetProperty(field, out var item))
                return value;
            if (item.TryGetSingle(out float n) && float.IsFinite(n) && n >= min && n <= max)
                return n;
            throw new FormatException($"{field} must be in [{min}, {max}]");
        }
        Color Rgb(string field, string fallback)
        {
            string? value = json.TryGetProperty(field, out var item) ? item.GetString() : fallback;
            if (value?.Length != 7 || value[0] != '#' || !Color.HtmlIsValid(value))
                throw new FormatException($"{field} requires #RRGGBB");
            return Color.FromHtml(value);
        }

        float distance = Number("distance", 10, .5f, 100);
        return new Stage3DSettings
        {
            Scene = ScenePath("scene") ?? throw new FormatException("missing scene"),
            Background = ScenePath("background"),
            Foreground = ScenePath("foreground"),
            UnitsPerMeter = Number("unitsPerMeter", 50, 1, 1000),
            Distance = distance,
            PitchDegrees = Number("pitchDegrees", 0, -30, 60),
            Far = Number("far", 150, distance + 1, 2000),
            Orthographic = json.TryGetProperty("projection", out var projection) && projection.GetString() switch
            {
                "perspective" => false,
                "orthographic" => true,
                _ => throw new FormatException("expected perspective or orthographic"),
            },
            VertexColors = json.TryGetProperty("vertexColors", out var colors) && colors.GetBoolean(),
            ContactOpacity = Number("contactOpacity", .58f, 0, 1),
            Sky = Rgb("sky", "#4f6783"),
            Ambient = Rgb("ambient", "#ffffff"),
            AmbientEnergy = Number("ambientEnergy", 1, 0, 8),
            Sun = Rgb("sun", "#fff3dc"),
            SunEnergy = Number("sunEnergy", 0, 0, 8),
            SunPitch = Number("sunPitch", -45, -90, 0),
            SunYaw = Number("sunYaw", 25, -360, 360),
        };
    }
}
