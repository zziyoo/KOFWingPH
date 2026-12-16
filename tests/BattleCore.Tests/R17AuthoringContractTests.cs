using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R17AuthoringContractTests
{
    private static JsonNode Example() => JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
        "data", "r17", "R17EditorExample.fighter.json")))!;

    [Fact]
    public void CompleteExampleExposesTechReflectionAndProjectileDurabilityThroughFormalView()
    {
        string json = Example().ToJsonString();
        var fighter = FighterDataLoader.Load(json);
        Assert.Equal(3, fighter.Moves.Single(m => m.MoveId == "Fireball").Projectiles[0].Interaction!.ClashHits);
        var view = FighterAuthoring.Load(json);
        Assert.True(view.Ok, view.Diagnostic?.Reason);
        Assert.Equal(3, view.View!.Moves[0].Attacks[0].LaunchReaction!.GroundTech!.PostRecoveryProtectionFrames);
        Assert.Equal(2, view.View.Moves[0].Attacks[0].LaunchReaction!.AirTech!.ProtectionFrames);
        Assert.Equal("Reflect", view.View.Moves.Single(m => m.MoveId == "Reflect").Reversals[0].ProjectileResponse);
        Assert.Equal(view.View.ToJson(), FighterAuthoring.Load(json).View!.ToJson());
    }

    [Theory]
    [InlineData("clashHits", 0)]
    [InlineData("clashHits", 65)]
    [InlineData("priority", -1)]
    [InlineData("priority", 65)]
    public void InvalidProjectilePolicyFailsAtAuthoringLoad(string field, int value)
    {
        var j = Example();
        j["moves"]![4]!["projectiles"]![0]!["interaction"]![field] = value;
        Assert.False(FighterAuthoring.Load(j.ToJsonString()).Ok);
    }

    [Theory]
    [InlineData("protectionFrames", 6)]
    [InlineData("minimumReactionFrames", -1)]
    [InlineData("durationFrames", 0)]
    public void InvalidAirRecoveryFailsAtAuthoringLoad(string field, int value)
    {
        var j = Example();
        j["moves"]![0]!["attacks"]![0]!["launchReaction"]!["airTech"]![field] = value;
        Assert.False(FighterAuthoring.Load(j.ToJsonString()).Ok);
    }

    [Fact]
    public void UnknownResponseAndUnknownProjectileFieldProduceDiagnostics()
    {
        var j = Example();
        j["moves"]![5]!["reversals"]![0]!["projectileResponse"] = "Autowin";
        var result = FighterAuthoring.Load(j.ToJsonString());
        Assert.False(result.Ok);
        Assert.Contains("projectileResponse", result.Diagnostic!.FieldPath);
        j = Example();
        j["moves"]![4]!["projectiles"]![0]!["interaction"]!["unknown"] = true;
        Assert.False(FighterAuthoring.Load(j.ToJsonString()).Ok);
    }
}
