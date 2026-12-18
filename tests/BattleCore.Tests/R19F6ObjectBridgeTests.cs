using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F6ObjectBridgeTests
{
    static FighterDefinition Fighter(string id="mirror") => new(id,[],[]);
    const string Source = """
      {"schemaVersion":1,"fighterId":"mirror","definitions":[
        {"id":"node","sourceId":17,"totalFrames":6,"program":{"format":1,"state":42,"animation":0,"frameStarts":[0],
          "initialStateType":"S","initialMoveType":"I","initialVariables":{"var(0)":0},"attackOwners":[],
          "controllers":[{"kind":"varadd","persistent":1,"ignoreHitPause":false,"condition":{"kind":"number","value":"1","args":[]},
          "values":{"var(0)":{"kind":"number","value":"1","args":[]}}}]}}],
       "spawnRules":[{"phase":"RoundStart","targetDefinitionId":"node"}],"commandRoutes":[]}
      """;
    static IsolatedSourceObjectPlan Load(FighterDefinition a,string json=Source,FighterDefinition? b=null) =>
        SourceObjectPlanLoader.Load(new(a,json,"seat1"),b is null ? null : new(b,Source,"seat2"))!;
    [Fact]
    public void NoSidecarDoesNotCreateAnObjectPlan() => Assert.Null(SourceObjectPlanLoader.Load(null,null));
    [Fact]
    public void ActualMirroredRoundAndRestartHaveIndependentOwnersAndFreshAllocator()
    {
        var f=Fighter(); var data=Load(f,b:f);
        var roster=new FightRoster(f,f);
        var match=new MatchSession(new MatchRules(),(_,_)=>roster,sourceObjectsForRoster:data.ForRoster);
        match.StartMatch(); Assert.Null(match.CurrentBattleState!.SourceObjects);
        match.StepExact(2); var domain=match.CurrentBattleState!.SourceObjects!;
        Assert.Equal(new[]{1,2},domain.Instances.Select(o=>o.InstanceId));
        Assert.Equal(new[]{0,1},domain.Instances.Select(o=>o.OwnerSeat));
        Assert.Equal(2,domain.Instances.Select(o=>o.DefinitionId).Distinct().Count());
        Assert.All(domain.Instances,o=>{ Assert.Equal(17,o.SourceId); Assert.Equal(1,o.Execution.Variables["var(0)"]); });
        match.RestartMatch(); Assert.Null(match.CurrentBattleState!.SourceObjects);
        match.StepExact(1); var restored=match.CurrentBattleState!.SourceObjects!;
        Assert.Equal(new[]{1,2},restored.Instances.Select(o=>o.InstanceId));
        Assert.All(restored.Instances,o=>Assert.Equal(0,o.Execution.Variables["var(0)"]));
    }
    [Fact]
    public void SidecarCannotAttachToOtherSeatOrUnverifiedInstanceOfSameId()
    {
        var f=Fighter();var data=Load(f);
        Assert.Throws<ArgumentException>(()=>data.ForRoster(new(Fighter(),f)));
        Assert.Throws<ArgumentException>(()=>Load(Fighter("other")));
        var plan=data.ForRoster(new(f,Fighter())); Assert.NotNull(plan);
    }
    [Theory]
    [InlineData("\"schemaVersion\":1","\"schemaVersion\":2")]
    [InlineData("\"schemaVersion\":1","\"schemaVersion\":1,\"schemaVersion\":1")]
    [InlineData("\"id\":\"node\"","\"id\":\"node\",\"ownerSeat\":1")]
    [InlineData("\"format\":1","\"format\":1,\"format\":1")]
    [InlineData("\"totalFrames\":6","\"totalFrames\":\"6\"")]
    [InlineData("\"sourceId\":17","\"sourceId\":-1")]
    [InlineData("\"phase\":\"RoundStart\"","\"phase\":\"RoundStart\",\"rootMoveId\":\"other\"")]
    [InlineData("\"targetDefinitionId\":\"node\"","\"targetDefinitionId\":\"unknown\"")]
    public void UnknownDuplicateOutOfScopeAndWrongTypeAreRejected(string before,string after)
    {
        var invalid=Source.Replace(before,after,StringComparison.Ordinal); Assert.NotEqual(Source,invalid);
        var e=Assert.Throws<ArgumentException>(()=>Load(Fighter(),invalid));Assert.Contains("seat1",e.Message);
    }
    [Fact]
    public void InvalidOwnershipCannotBorrowAProviderFromOtherSeat()
    {
        var f=Fighter();
        var other=new FighterDefinition("other",[new("cmd",[],NewKOF.BattleCore.Input.InputBits.LightKick)],
            [new("move","cmd",1,1,1)],useCommandPriority:true);
        var foreign=JsonNode.Parse(Source)!.AsObject();
        foreign["fighterId"]="other";
        foreign["commandRoutes"]=JsonNode.Parse("""[{"sourceId":17,"slot":"var(0)","commandId":"cmd"}]""");
        var valid=InputDocument();
        Assert.NotNull(SourceObjectPlanLoader.Load(new(f,valid.ToJsonString(),"left"),null));
        var error=Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(f,valid.ToJsonString(),"left"),
            new(other,foreign.ToJsonString(),"right")));
        Assert.Contains("local input provider",error.Message);
    }
    static JsonObject CombatDocument()
    {
        var root=JsonNode.Parse(Source)!.AsObject();
        var combat=JsonNode.Parse("""
            {"maxHealth":24,"phases":[{"firstTick":0,"sourceState":42,"animation":0,"hurtboxes":[],"attacks":[]}]}
            """)!.AsObject();
        foreach(string key in new[]{"spawnX","spawnY","velocityX","velocityY","gravity"})
            combat[key]=new JsonObject {["numerator"]=key=="velocityX"?3:0,["denominator"]=1};
        root["definitions"]![0]!["combat"]=combat;
        return root;
    }
    [Fact]
    public void IsolatedCombatBodyRoundUsesAuthoredSidecarAndRejectsInvalidRational()
    {
        var f=Fighter();var combat=CombatDocument();var valid=Load(f,combat.ToJsonString());
        var m=new MatchSession(new(),(_,_)=>new(f,f),sourceObjectsForRoster:valid.ForRoster);
        m.StartMatch();m.StepExact(2);
        Assert.Single(m.CurrentBattleState!.SourceObjects!.Instances);
        combat["definitions"]![0]!["combat"]!["velocityX"]!["denominator"]=0;
        Assert.Throws<ArgumentException>(()=>Load(f,combat.ToJsonString()));
    }
    static JsonObject InputDocument()
    {
        var root=JsonNode.Parse(Source)!.AsObject();var def=root["definitions"]![0]!;
        def["input"]=JsonNode.Parse("""{"button":"A","slot":"var(0)","faceOpponent":true,"sampleDuring":0,"advanceDuring":0}""");
        def["program"]!["controllers"]=JsonNode.Parse("""
            [{"kind":"varset","ignoreHitPause":false,"persistent":1,"condition":{"kind":"command","value":"press","args":[]},
              "values":{"var(0)":{"kind":"number","value":"2","args":[]}}}]
            """);
        return root;
    }
    [Fact]
    public void AmbiguousLocalRouteRejectedButMultipleInstancesAreNotMistakenForOne()
    {
        var f=new FighterDefinition("mirror",[new("cmd",[],NewKOF.BattleCore.Input.InputBits.LightKick)],
            [new("move","cmd",1,1,1)],useCommandPriority:true);
        var doc=InputDocument();var duplicate=doc["definitions"]![0]!.DeepClone();duplicate["id"]="other";
        doc["definitions"]!.AsArray().Add(duplicate);
        doc["spawnRules"]!.AsArray().Add(JsonNode.Parse("""{"phase":"RoundStart","targetDefinitionId":"other"}"""));
        var plan=Load(f,doc.ToJsonString());
        var roster=new FightRoster(f,f);var m=new MatchSession(new(),(_,_)=>roster,sourceObjectsForRoster:plan.ForRoster);
        m.StartMatch();m.StepExact(1);
        Assert.Equal(SourceObjectReadKind.Ambiguous,m.CurrentBattleState!.SourceObjects!.ReadUnique(0,17,"var(0)").Kind);
        doc["commandRoutes"]=JsonNode.Parse("""[{"sourceId":17,"slot":"var(0)","commandId":"cmd"}]""");
        Assert.Contains("ambiguous local",Assert.Throws<ArgumentException>(()=>Load(f,doc.ToJsonString())).Message);
    }
}
