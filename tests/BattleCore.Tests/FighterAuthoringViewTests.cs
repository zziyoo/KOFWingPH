using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Data;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// P2 authoring interface: positive and negative cases for schemaVersion 2 validation,
/// normalized move/command/cancel/resource/AI-readable projection, and deterministic export.
/// </summary>
public sealed class FighterAuthoringViewTests
{
    private static string ProfilePath(string folder, string file) => Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..",
        "data", "characters", folder, file));

    private static string LoadJson(string folder, string file) => File.ReadAllText(ProfilePath(folder, file));

    private const string MinimalJson = """
        {
          "schemaVersion": 2, "fighterId": "EditorKite", "displayName": "风筝",
          "movement": {
            "walkForwardSpeed": {"numerator": 2, "denominator": 1},
            "walkBackwardSpeed": {"numerator": 3, "denominator": 2},
            "preJumpFrames": {"numerator": 3, "denominator": 1},
            "shortHopInitialVelocity": {"numerator": 4, "denominator": 1},
            "highJumpInitialVelocity": {"numerator": 13, "denominator": 2},
            "jumpGravity": {"numerator": 1, "denominator": 2},
            "horizontalJumpSpeed": {"numerator": 3, "denominator": 1}
          },
          "commands": [{
            "commandId": "KiteInput", "directions": ["Down", "DownForward", "Forward"],
            "buttons": ["LightPunch"], "maxSequenceFrames": 20, "buttonToleranceFrames": 3,
            "priority": 10, "bufferLifetimeFrames": 8, "chargeHoldFrames": 0,
            "chargeReleaseToleranceFrames": 3
          }],
          "moves": [{
            "moveId": "SignalKite", "commandId": "KiteInput", "allowedFrom": "Standing,Crouching",
            "startupFrames": 8, "activeFrames": 3, "recoveryFrames": 16,
            "powerCost": 1000, "powerCostFrame": 0, "superTier": "Normal",
            "attacks": [], "cancels": [], "throws": [], "projectiles": []
          }]
        }
        """;

    [Fact]
    public void ReadOnlyViewReportsWallPushControlTimingAndGuardCancelGate()
    {
        var input = JsonNode.Parse(MinimalJson)!;
        input["allowWallPushOvershoot"] = true;
        var move = input["moves"]![0]!;
        move["controlReturnsAt"] = 26;
        move["controlReturnsOnFinalFrame"] = true;
        move["guardCancel"] = JsonNode.Parse("""
            {"commandId":"KiteInput","powerCost":1000,"minimumBlockstunTicks":2,"forbidHeldDown":true}
            """);

        var loaded = FighterAuthoring.Load(input.ToJsonString(), "editor-fixture");
        Assert.True(loaded.Ok, loaded.Diagnostic?.Reason);
        var json = JsonNode.Parse(loaded.View!.ToJson())!;
        Assert.True(json["allowWallPushOvershoot"]!.GetValue<bool>());
        var projected = json["moves"]![0]!;
        Assert.Equal(26, projected["controlReturnsAt"]!.GetValue<int>());
        Assert.True(projected["controlReturnsOnFinalFrame"]!.GetValue<bool>());
        Assert.True(projected["hasGuardCancel"]!.GetValue<bool>());
        var guard = projected["guardCancel"]!;
        Assert.Equal("KiteInput", guard["commandId"]!.GetValue<string>());
        Assert.Equal(1000, guard["powerCost"]!.GetValue<int>());
        Assert.Equal(2, guard["minimumBlockstunTicks"]!.GetValue<int>());
        Assert.False(guard["allowDuringBlockShake"]!.GetValue<bool>());
        Assert.True(guard["forbidHeldDown"]!.GetValue<bool>());
    }

    [Fact]
    public void FormalProfiles_ExposeNormalizedViewAndAiMoves()
    {
        foreach ((string folder, string file) in new[]
                 {
                     ("terry98-mvp-d-default", "default.fighter.json"),
                     ("terry98-mvp-d-mode2", "mode2.fighter.json"),
                 })
        {
            AuthoringLoadResult loaded = FighterAuthoring.Load(LoadJson(folder, file), folder + "/" + file);
            Assert.True(loaded.Ok, loaded.Diagnostic?.Reason);
            Assert.Null(loaded.Diagnostic);
            FighterAuthoringView view = loaded.View!;

            Assert.Equal(FighterDataLoader.SupportedSchemaVersion, view.SchemaVersion);
            Assert.Equal(2, view.SchemaVersion);
            Assert.NotEmpty(view.Commands);
            Assert.NotEmpty(view.Moves);
            Assert.Equal(view.Moves.Length, view.AiMoves.Length);
            Assert.All(view.AiMoves, ai =>
            {
                AuthoringMove move = Assert.Single(view.Moves, m => m.MoveId == ai.MoveId);
                Assert.Equal(move.CommandId, ai.CommandId);
                Assert.Equal(move.StartupFrames + move.ActiveFrames + move.RecoveryFrames, ai.TotalFrames);
                Assert.Equal(move.IsSuper, ai.IsSuper);
                Assert.Equal(move.Resource.PowerCost, ai.PowerCost);
                Assert.Equal(move.Resource.PowerCostInMaxMode, ai.PowerCostInMaxMode);
                Assert.Equal(move.Resource.RequiresMaxMode, ai.RequiresMaxMode);
            });

            AuthoringMove lightPunch = Assert.Single(view.Moves, m => m.MoveId == "TerryStandLightPunch200");
            Assert.NotEmpty(lightPunch.Attacks);
            Assert.Contains(lightPunch.Attacks, attack =>
                attack.FirstActiveFrame == 0 && attack.LastActiveFrame >= 1);
            Assert.NotNull(view.FindMove(lightPunch.MoveId));
            Assert.NotNull(view.FindCommand(lightPunch.CommandId));

            AuthoringMove super = Assert.Single(view.Moves, m => m.MoveId == "TerryPowerGeyserWeak3000");
            Assert.True(super.IsSuper);
            Assert.False(super.IsMaxActivation);
            Assert.Equal(1000, super.Resource.PowerCost);
            Assert.Equal("Normal", super.SuperTier);
            Assert.NotNull(super.SuperPause);
            Assert.Equal(28, super.SuperPause!.TimeFrames);
            Assert.Equal(28, super.SuperPause.MoveTimeTicks);

            AuthoringMove activation = Assert.Single(view.Moves, m => m.MoveId == "TerryMaxActivate750");
            Assert.False(activation.IsSuper);
            Assert.True(activation.IsMaxActivation);
            Assert.NotNull(activation.MaxMode);
            Assert.Equal(1200, activation.MaxMode!.DurationFrames);
        }
    }

    [Fact]
    public void FormalProfile_CancelAndResourceRulesArePositiveAndNegativeChecked()
    {
        AuthoringLoadResult loaded = FighterAuthoring.Load(
            LoadJson("terry98-mvp-d-default", "default.fighter.json"), "default.fighter.json");
        Assert.True(loaded.Ok);
        FighterAuthoringView view = loaded.View!;
        string[] superTargets = view.Moves.Where(m => m.IsSuper)
            .Select(m => m.MoveId).ToArray();
        Assert.NotEmpty(superTargets);

        AuthoringMove lightPunch = Assert.Single(view.Moves, m => m.MoveId == "TerryStandLightPunch200");
        AuthoringCancel[] superCancels = lightPunch.Cancels
            .Where(cancel => superTargets.Contains(cancel.TargetMoveId)).ToArray();
        Assert.NotEmpty(superCancels);
        Assert.All(superCancels, cancel =>
        {
            Assert.True(cancel.RequiresHitConfirm);
            Assert.True(cancel.RequiresBlockConfirm);
            Assert.False(cancel.AllowWhiff);
            Assert.Equal(24, cancel.MaximumInputAge);
            Assert.Contains("Active", cancel.Phases);
            Assert.Contains(cancel.TargetMoveId, view.AiMoves.Single(a => a.MoveId == lightPunch.MoveId).CancelTargets);
        });

        // Negative: ordinary specials and supers themselves must not cancel into supers.
        foreach (string sourceId in new[]
                 {
                     "TerryPowerWave1000", "TerryPowerWave1050",
                     "TerryRisingTackle1200", "TerryRisingTackle1210",
                     "TerryPowerGeyserWeak3000", "TerryMaxPowerGeyser3050Weak",
                 })
        {
            AuthoringMove? source = view.FindMove(sourceId);
            if (source is null) continue;
            Assert.DoesNotContain(source.Cancels, cancel => superTargets.Contains(cancel.TargetMoveId));
        }

        // MAX super variants expose explicit resource gates and clearing.
        AuthoringMove maxGeyser = Assert.Single(view.Moves, m => m.MoveId == "TerryMaxPowerGeyser3050Weak");
        Assert.True(maxGeyser.IsSuper);
        Assert.Equal(1000, maxGeyser.Resource.PowerCost);
        Assert.Equal(1000, maxGeyser.Resource.PowerCostInMaxMode);
        Assert.True(maxGeyser.Resource.RequiresMaxMode);
        Assert.True(maxGeyser.Resource.ClearsMaxMode);
        Assert.Equal("Max", maxGeyser.SuperTier);
    }

    [Fact]
    public void MinimalDocument_LoadsThroughFormalLoaderAndExportsDeterministicJson()
    {
        AuthoringLoadResult loaded = FighterAuthoring.Load(MinimalJson, "fighters/EditorKite.json");
        Assert.True(loaded.Ok, loaded.Diagnostic?.Reason);
        FighterAuthoringView view = loaded.View!;
        Assert.Equal("EditorKite", view.FighterId);
        Assert.Equal("风筝", view.DisplayName);
        AuthoringCommand command = Assert.Single(view.Commands);
        Assert.Equal(new[] { "Down", "DownForward", "Forward" }, command.Directions);
        Assert.Equal(new[] { "LightPunch" }, command.Buttons);
        AuthoringMove move = Assert.Single(view.Moves);
        Assert.Equal("SignalKite", move.MoveId);
        Assert.Equal(27, move.TotalFrames);
        Assert.True(move.IsSuper);
        Assert.Equal(1000, move.Resource.PowerCost);
        Assert.Equal("Normal", move.SuperTier);
        AuthoringAiMove ai = Assert.Single(view.AiMoves);
        Assert.Equal("Standing", ai.AllowedFrom[0]);
        Assert.Contains("Crouching", ai.AllowedFrom);

        string compactA = view.ToJson();
        string compactB = view.ToJson();
        Assert.Equal(compactA, compactB);
        using JsonDocument parsed = JsonDocument.Parse(compactA);
        Assert.Equal("EditorKite", parsed.RootElement.GetProperty("fighterId").GetString());
        Assert.Equal(2, parsed.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("SignalKite", parsed.RootElement.GetProperty("moves")[0].GetProperty("moveId").GetString());
        string indented = view.ToJson(indented: true);
        Assert.Contains("\n", indented);
    }

    [Fact]
    public void NonThrowingLoader_ReturnsSameDocumentOrDiagnostic()
    {
        Assert.True(FighterDataLoader.TryLoadDocument(MinimalJson, "ok.json",
            out FighterDataResult result, out FighterDataException? error));
        Assert.Null(error);
        Assert.Equal("EditorKite", result.FighterId);

        string badJson = MinimalJson.Replace("\"startupFrames\": 8", "\"startupFrames\": 0");
        Assert.False(FighterDataLoader.TryLoadDocument(badJson, "bad.json",
            out _, out FighterDataException? bad));
        Assert.NotNull(bad);
        Assert.Equal("bad.json", bad!.SourceName);
        Assert.NotEmpty(bad.FieldPath);
        Assert.NotEmpty(bad.Reason);
    }

    [Theory]
    [InlineData("unknownTopLevel")]
    [InlineData("unknownFieldInMove")]
    [InlineData("missingMovement")]
    [InlineData("unknownCommand")]
    [InlineData("cancelMissingTarget")]
    [InlineData("zeroStartup")]
    [InlineData("badTier")]
    [InlineData("badFraction")]
    public void InvalidDocuments_AreRejectedWithDiagnostic(string kind)
    {
        string bad = kind switch
        {
            "unknownTopLevel" => MinimalJson.Replace("\"schemaVersion\": 2,", "\"schemaVersion\": 2, \"extra\": 1,"),
            "unknownFieldInMove" => MinimalJson.Replace("\"startupFrames\": 8", "\"startupFrames\": 8, \"mystery\": true"),
            "missingMovement" => MinimalJson.Replace("""
                  "movement": {
                    "walkForwardSpeed": {"numerator": 2, "denominator": 1},
                    "walkBackwardSpeed": {"numerator": 3, "denominator": 2},
                    "preJumpFrames": {"numerator": 3, "denominator": 1},
                    "shortHopInitialVelocity": {"numerator": 4, "denominator": 1},
                    "highJumpInitialVelocity": {"numerator": 13, "denominator": 2},
                    "jumpGravity": {"numerator": 1, "denominator": 2},
                    "horizontalJumpSpeed": {"numerator": 3, "denominator": 1}
                  },
                """, string.Empty),
            "unknownCommand" => MinimalJson.Replace("\"commandId\": \"KiteInput\", \"allowedFrom\"",
                "\"commandId\": \"MissingCommand\", \"allowedFrom\""),
            "cancelMissingTarget" => MinimalJson.Replace("\"cancels\": []",
                "\"cancels\": [{\"targetMoveId\": \"NoSuchMove\", \"windowFirstFrame\": 0, \"windowLastFrame\": 2, \"allowWhiff\": true}]"),
            "zeroStartup" => MinimalJson.Replace("\"startupFrames\": 8", "\"startupFrames\": 0"),
            "badTier" => MinimalJson.Replace("\"superTier\": \"Normal\"", "\"superTier\": \"Ultra\""),
            "badFraction" => MinimalJson.Replace("\"numerator\": 2, \"denominator\": 1",
                "\"numerator\": 2, \"denominator\": 0"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        AuthoringLoadResult loaded = FighterAuthoring.Load(bad, "fighters/invalid.json");
        Assert.False(loaded.Ok);
        Assert.Null(loaded.View);
        AuthoringDiagnostic diagnostic = Assert.IsType<AuthoringDiagnostic>(loaded.Diagnostic);
        Assert.False(diagnostic.IsValid);
        Assert.Equal("fighters/invalid.json", diagnostic.SourceName);
        Assert.False(string.IsNullOrWhiteSpace(diagnostic.FieldPath));
        Assert.False(string.IsNullOrWhiteSpace(diagnostic.Reason));
    }
}
