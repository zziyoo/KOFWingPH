using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;
public sealed class R19E11ParentPredicateTests
{
    private static SourceObjectPlanDocument Generate(string variant="baseline"){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e11",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in variant=="baseline"?new[]{"-B","tools/MugenImporter/tests/test_r19e10_parent_write.py","--emit",path}:new[]{"-B","tools/MugenImporter/tests/test_r19e11_parent_predicate.py","--emit-"+variant,path})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e11");
    }
    private static readonly Lazy<SourceObjectPlanDocument> Fixture=new(()=>Generate());
    private static JsonNode Number(int n)=>new JsonObject{["kind"]="number",["value"]=n.ToString(System.Globalization.CultureInfo.InvariantCulture),["args"]=new JsonArray()};
    private const string Marker="repeatOwnedRootParentPredicate";
    private static JsonNode Symbol(string name)=>new JsonObject{["kind"]="symbol",["value"]=name,["args"]=new JsonArray()};
    private static JsonNode Binary(string op,JsonNode a,JsonNode b)=>new JsonObject{["kind"]="binary",["value"]=op,["args"]=new JsonArray(a,b)};
    private static JsonNode Unary(string op,JsonNode a)=>new JsonObject{["kind"]="unary",["value"]=op,["args"]=new JsonArray(a)};
    private static JsonObject Wire(){
        var root=JsonNode.Parse(Fixture.Value.Json)!.AsObject();
        root[Marker]=true;
        var rows=root["definitions"]![0]!["program"]!["controllers"]!.AsArray();
        var first=rows.First(c=>c!["kind"]!.GetValue<string>()=="parentvarset")!;
        first["condition"]=Binary("&&",first["condition"]!.DeepClone(),Binary("=",Symbol("var(36)"),Number(3)));
        return root;
    }
    private static int Slot(BattleState s,int seat,int n)=>s.SourceObjects!.RootVariables![seat][$"var({n})"];
    private static (BattleSimulation,BattleState) Start(int seat,SourceObjectPlanDocument doc,bool dual=false){
        var rival=dual?doc.Fighter:new FighterDefinition("PlainRival",[],[]);
        var roster=seat==0?new FightRoster(doc.Fighter,rival):new FightRoster(rival,doc.Fighter);
        var plan=SourceObjectPlanLoader.Load(seat==0||dual?doc:null,seat==1||dual?doc:null)!;
        return(new(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan.ForRoster(roster)),new(0,[
            FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion));
    }
    private static BattleState Step(BattleSimulation sim,BattleState s,InputBits a=0,InputBits b=0){
        var input=new FrameInput(s.Frame,a,b);
        var next=sim.Step(s,input).State;
        Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));return next;
    }
    private static BattleState At(BattleSimulation sim,BattleState s,int frame){while(s.Frame<frame)s=Step(sim,s);return s;}
    [Theory][InlineData(0)][InlineData(1)]
    public void ExplicitWirePredicateReadsOwnedLocalCell(int seat){
        var doc=new SourceObjectPlanDocument(Fixture.Value.Fighter,Wire().ToJsonString(),"predicate-wire");
        var(sim,s)=Start(seat,doc);s=At(sim,s,5);
        Assert.Equal(5,Slot(s,seat,36));Assert.Equal(3,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(36)"]);
        s=At(sim,s,7);Assert.Equal(2,Slot(s,seat,36));
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void SourceGroupedPredicateIsLateAndObservesEarlierLocalWrites(int seat){
        var doc=Generate("normal");var(sim,s)=Start(seat,doc);s=At(sim,s,4);
        Assert.Equal(7,Slot(s,seat,36));
        s=Step(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        Assert.EndsWith("State410",s.Fighter(seat).MoveId);
        Assert.Equal(5,Slot(s,seat,36));Assert.Equal(0,Slot(s,seat,37));Assert.Equal(0,Slot(s,seat,38));
        Assert.Equal(-2,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(30)"]);
        s=Step(sim,s);Assert.Equal(1,Slot(s,seat,37));Assert.Equal(1,Slot(s,seat,38));Assert.Equal(5,Slot(s,seat,36));
        s=Step(sim,s);Assert.Equal(0,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(30)"]);
        Assert.Equal(2,Slot(s,seat,36));Assert.Equal(1,Slot(s,seat,37));
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);Assert.Equal(2,Slot(s,seat,36));Assert.Equal(0,Slot(s,seat,37));
        s=Step(sim,s);Assert.Equal(5,Slot(s,seat,36));Assert.Equal(2,Assert.Single(s.SourceObjects!.Instances).InstanceId);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void FalseLocalPredicateDoesNotPublishEvenWhenRootHasSameCell(int seat){
        var root=Wire();var first=root["definitions"]![0]!["program"]!["controllers"]!.AsArray().First(c=>c!["kind"]!.GetValue<string>()=="parentvarset")!;
        first["condition"]=Binary("=",Symbol("var(36)"),Number(7));
        var(sim,s)=Start(seat,new(Fixture.Value.Fighter,root.ToJsonString(),"local-not-parent"));s=At(sim,s,5);
        Assert.Equal(7,Slot(s,seat,36));Assert.Equal(3,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(36)"]);
    }
    [Theory][InlineData("or",5)][InlineData("false",7)]
    public void SourceAlternateTriggerGroupAndFalseGroupAreDistinguished(string variant,int expected){
        var doc=Generate(variant);var(sim,s)=Start(0,doc);s=At(sim,s,5);
        Assert.Equal(expected,Slot(s,0,36));
        Assert.Equal(variant=="or"?9:0,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(30)"]);
        s=At(sim,s,6);Assert.Equal(expected==5?1:0,Slot(s,0,37));
    }
    [Theory][InlineData(0,2)][InlineData(1,5)]
    public void LocalPredicateHonorsPersistence(int persistent,int final){
        var doc=Generate("normal");var root=JsonNode.Parse(doc.Json)!;
        var row=root["definitions"]![0]!["program"]!["controllers"]!.AsArray().First(c=>c!["kind"]!.GetValue<string>()=="parentvarset")!;
        row["condition"]=Symbol("var(30)");row["persistent"]=persistent;
        var(sim,s)=Start(0,new(doc.Fighter,root.ToJsonString(),"local-persistence"));
        s=At(sim,s,5);Assert.Equal(5,Slot(s,0,36));
        s=At(sim,s,7);Assert.Equal(2,Slot(s,0,36));
        s=At(sim,s,8);Assert.Empty(s.SourceObjects!.Instances);Assert.Equal(final,Slot(s,0,36));
    }
    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void IndependentClockPublishesLocalPredicateWhileRootIsFrozen(int seat,bool hitstop){
        var(sim,s)=Start(seat,Generate("normal"));s=At(sim,s,5);
        if(hitstop){
            var fs=s.Fighters.ToArray();fs[seat]=fs[seat] with{HitstopRemainingFrames=4};
            s=new(s.Frame,fs,s.StateVersion,sourceObjects:s.SourceObjects);
        }
        for(int i=0;i<2;i++){
            if(!hitstop)s=new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
            s=Step(sim,s);
            Assert.Equal(i==0?5:2,Slot(s,seat,36));Assert.Equal(0,Slot(s,seat,37));
        }
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void RootHitDefUsesPreviousPublicationEvenWhenHelperReborn(int seat){
        var(sim,s)=Start(seat,Generate("normal"));
        s=new(0,[FighterState.Create(0,1000,-24,Facing.Right),FighterState.Create(1,1000,24,Facing.Left)],BattleState.CurrentStateVersion);
        s=At(sim,s,4);s=Step(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        s=At(sim,s,8);Assert.Equal(2,Slot(s,seat,36));Assert.Empty(s.SourceObjects!.Instances);
        s=Step(sim,s);
        Assert.Equal(997,s.Fighter(1-seat).Health);
        Assert.Equal(5,Slot(s,seat,36));Assert.Equal(2,Assert.Single(s.SourceObjects!.Instances).InstanceId);
    }
    [Fact]
    public void SameSourceIdTwoSeatsHaveIndependentLocalPredicates(){
        var left=Generate("normal");var right=Generate("false");
        var roster=new FightRoster(left.Fighter,right.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(left,right)!.ForRoster(roster));
        var s=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
        s=At(sim,s,5);Assert.Equal(2,s.SourceObjects!.Instances.Count);
        Assert.Equal(5,Slot(s,0,36));Assert.Equal(7,Slot(s,1,36));
        s=Step(sim,s);Assert.Equal(1,Slot(s,0,37));Assert.Equal(0,Slot(s,1,37));
        s=Step(sim,s);Assert.Equal(2,Slot(s,0,36));Assert.Equal(2,Slot(s,1,36));
    }
    [Theory][InlineData("old")][InlineData("missing-parent")][InlineData("false")][InlineData("number")]
    [InlineData("undeclared")][InlineData("dead-undeclared")][InlineData("arithmetic")][InlineData("bitwise")][InlineData("time-outside")]
    [InlineData("cell-cell")][InlineData("bare-time")][InlineData("compare")]
    public void WireRejectsUnprovedPredicateGrammar(string fault){
        var root=Wire();var row=root["definitions"]![0]!["program"]!["controllers"]!.AsArray().First(c=>c!["kind"]!.GetValue<string>()=="parentvarset")!;
        switch(fault){
            case "old":root.Remove(Marker);break;
            case "missing-parent":root.Remove("repeatOwnedRootParentWrite");break;
            case "false":root[Marker]=false;break;
            case "number":root[Marker]=1;break;
            case "undeclared":row["condition"]=Symbol("var(59)");break;
            case "dead-undeclared":row["condition"]=Binary("||",Number(1),Symbol("var(59)"));break;
            case "arithmetic":row["condition"]=Binary("=",Binary("+",Symbol("var(36)"),Number(0)),Number(3));break;
            case "bitwise":row["condition"]=Binary("&",Symbol("var(36)"),Number(1));break;
            case "time-outside":row["condition"]=Binary("||",Number(1),Binary("=",Symbol("time"),Number(4)));break;
            case "cell-cell":row["condition"]=Binary("=",Symbol("var(36)"),Symbol("var(36)"));break;
            case "bare-time":row["condition"]=Symbol("time");break;
            case "compare":row["condition"]=Binary(">",Symbol("var(36)"),Number(0));break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(Fixture.Value.Fighter,root.ToJsonString(),fault),null));
    }
    [Fact]
    public void PreviousParentCheckpointCorpus(){
        var doc=Fixture.Value;var rows=new List<string>();
        foreach(var scenario in new[]{0,1,2}){
            var(sim,s)=Start(scenario==1?1:0,doc,scenario==2);
            for(int t=0;t<37;t++){
                if(t is 6 or 24 or 25)s=new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
                InputBits a=0,b=0;if(t is 4 or 20){if(scenario!=1)a=InputBits.LightPunch;if(scenario!=0)b=InputBits.LightPunch;}
                s=Step(sim,s,a,b);
                rows.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BattleCheckpoint.Write(s))).ToLowerInvariant());
            }
        }
        Assert.Equal(111,rows.Count);
        var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(string.Join("\n",rows)+"\n"))).ToLowerInvariant();
        Assert.Equal("852b9a2c3e037c311999d3fcb5b326cca3838d081be1486940b9a0f0fedafa7c",digest);
    }
}
