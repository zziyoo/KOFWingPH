using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Identity of one resolved first-round root palette, bound to the
/// same archive and DEF as the owned common library. No grant of control,
/// creator states or playable role follows from parsing this receipt.</summary>
public sealed class SourceOwnedRootBirth
{
    // The first group is pinned to the Q7 published native selections and
    // exact canonical local plan fingerprints. The second is the dual-seat
    // first-round control. No wildcard selection by RGB or ACT equality.
    private static readonly HashSet<string> Reviewed = new(StringComparer.Ordinal)
    {
        "d438a6d0882940d0d67e705473327f0e4d06d728204cd091feb6bde34cacacb7",
        "771b77eccfedb25bcb5a3b9a25a0b3207a9f815f2521a9a32809fd1cbb41aa9c",
        "80029674560aeef69d62d93aac517505caeb3268f7c2798a03c9581b1a0c6415",
        "3442d74d036b1f8c148d0a2c648bfec8540f65a296c657fa44e11dbfe65c05fa",
        "79ddd26b61434e3edd44013cf918971d0994d3fc4763e3bf8be1c4d782ff59a2",
        "bc70f61c5c67fb847d00c55979a96ca7288e148e5c432cee174664fa3b486a93",
        "b092420053933dc6fc80de3a2c1f447d1342415aef9da7ec61c6b90221a1ad4f",
        "5090078e786fc465dbf9093ab4a5b91abd3237e6c0ac358bc99f4c577b487d48"
    };

    public string Owner { get; }
    public string ArchiveSha256 { get; }
    public string DefinitionSha256 { get; }
    public string RgbaSha256 { get; }
    public SourceBirthPalette Palette { get; }
    public SourceOwnedCommonMotionProgram Motion { get; }

    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static SourceOwnedRootBirth Parse(byte[] receipt, byte[] motion, byte[]? localPlan = null)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentNullException.ThrowIfNull(motion);
        if (!Reviewed.Contains(Digest(receipt)))
            throw new ArgumentException("Unproved root birth selection.");
        using var doc = JsonDocument.Parse(receipt);
        return new(doc.RootElement, SourceOwnedCommonMotionProgram.Parse(motion), localPlan);
    }

    private SourceOwnedRootBirth(JsonElement d, SourceOwnedCommonMotionProgram motion, byte[]? localPlan)
    {
        string Text(string key) => d.GetProperty(key).GetString()!;
        Owner = Text("owner");
        ArchiveSha256 = Text("archiveSha256");
        DefinitionSha256 = Text("definitionSha256");
        RgbaSha256 = Text("rgbaSha256");
        Palette = new(d.GetProperty("slot").GetInt32(), Text("actSha256"), Text("sffSha256"));
        Motion = motion;
        if (Text("scope") != "owned-root-birth-v1" || d.GetProperty("dependencyClosed").GetBoolean() ||
            d.GetProperty("finalLinked").GetBoolean() || !Matches(motion) ||
            d.GetProperty("localPlanSha256").GetString() != (localPlan == null ? null : Digest(localPlan)))
            throw new ArgumentException("Foreign birth owner, motion or independent object plan.");
    }

    internal bool Matches(SourceOwnedCommonMotionProgram motion) =>
        Owner == motion.Owner && ArchiveSha256 == motion.ArchiveSha256 && DefinitionSha256 == motion.DefinitionSha256;
}
