using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>Only derived from the local rules build and the fighter document used for the bout.</summary>
public sealed class RulesFingerprint
{
    public string FighterId { get; }
    public string BattleHash { get; }
    public string FighterHash { get; }

    private RulesFingerprint(string fighterId, string battleHash, string fighterHash) =>
        (FighterId, BattleHash, FighterHash) = (fighterId, battleHash, fighterHash);

    private static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>Called once at roster binding. Null timings mean the production defaults.</summary>
    public static RulesFingerprint FromJson(string fighterJson, int? airTech, int? actionBuffer = null)
    {
        if (airTech < 0 || actionBuffer is < 0 or > ActionBufferOptions.MaximumFrames)
            throw new InvalidDataException("Invalid NKAI local rule timing.");
        int buffer = actionBuffer ?? ActionBufferOptions.DefaultFrames;
        int roll = airTech ?? FightRoster.CreateEmpty().AirTechAnimationFramesFor(0);
        using var doc = JsonDocument.Parse(fighterJson);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("fighterId", out var id) ||
            id.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(id.GetString()))
            throw new InvalidDataException("Expected a local fighter document with fighterId.");
        // Include every JSON field, including future damage coefficients. Preserve
        // array order, numeric precision and property order, discard whitespace.
        string rules = FormattableString.Invariant($"NKAI-BATTLE-2\n{RulesDigest.Source}\nplayer-recovery=1\naction-buffer={buffer}");
        string config = FormattableString.Invariant($"NKAI-FIGHTER-2\nair-tech={roll}\n{JsonSerializer.Serialize(root)}");
        return new RulesFingerprint(id.GetString()!, Hash(rules), Hash(config));
    }

    // Frozen from f1fb980, official local Terry assets (22-frame air tech, 11-frame buffer).
    // Never regenerate this table on build. V1 cannot attest to its original training rules.
    internal bool AllowsLegacy(string mode) =>
        BattleHash == "D0E1298809DF6C09067C0CC3063A70038128D435CFA7D1F76B3FB3FCB9FE9FA4" &&
        FighterHash == (FighterId, mode) switch
        {
            ("TerryStrongRisingTackle", "Default") => "3A7F1AC3D3644E48BB3723B41A73C1CDAB92DC79E055AC7F26A70F916624443D",
            ("TerryStrongRisingTackleMode2", "Mode 2") => "944EA00B3F14E77521A13A1BB2B40754FF01BE15E3B2EADC8489D9FA23098876",
            ("TerryStrongRisingTackleMode1", "RB2") => "ED32F8FBCDFC4BA58488A49167B96AD5257F1214495B416249B39A451881A385",
            _ => null
        };
}
