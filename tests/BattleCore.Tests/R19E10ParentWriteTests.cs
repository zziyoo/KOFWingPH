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
public sealed class R19E10ParentWriteTests
{
    private static SourceObjectPlanDocument Generate(bool old=false,bool prior=false,bool reset=false,bool signed=false){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e10",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in prior?new[]{"-B","tools/MugenImporter/tests/test_r19e9_repeat_clock.py","--emit","finite",path}:new[]{"-B","tools/MugenImporter/tests/test_r19e10_parent_write.py",old?"--emit-old":reset?"--emit-reset":signed?"--emit-signed":"--emit",path})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e10");
    }
    private static readonly Lazy<SourceObjectPlanDocument> Old=new(()=>Generate(true));
    private static readonly Lazy<SourceObjectPlanDocument> Fixture=new(()=>Generate());
    private static JsonNode Number(int n)=>new JsonObject{["kind"]="number",["value"]=n.ToString(System.Globalization.CultureInfo.InvariantCulture),["args"]=new JsonArray()};
    private static JsonObject Wire(){
        var root=JsonNode.Parse(Old.Value.Json)!.AsObject();
        root["repeatOwnedRootParentWrite"]=true;
        var cs=root["definitions"]![0]!["program"]!["controllers"]!.AsArray();
        cs.Insert(2,new JsonObject{
            ["kind"]="parentvarset",["condition"]=new JsonObject{["kind"]="binary",["value"]="=",["args"]=new JsonArray(new JsonObject{["kind"]="symbol",["value"]="time",["args"]=new JsonArray()},Number(0))},
            ["persistent"]=1,["ignoreHitPause"]=false,["values"]=new JsonObject{["var(36)"]=Number(5)}});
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
    [Theory][InlineData(0,2)][InlineData(1,5)]
    public void ConstantTrueStoreUsesAuthoredPersistenceBeforeRetirement(int persistent,int finalValue){
        var doc=Fixture.Value;var root=JsonNode.Parse(doc.Json)!;
        var first=root["definitions"]![0]!["program"]!["controllers"]!.AsArray().First(c=>c!["kind"]!.GetValue<string>()=="parentvarset");
        first!["condition"]=Number(1);first["persistent"]=persistent;
        var (sim,s)=Start(0,new(doc.Fighter,root.ToJsonString(),"constant-parent"));
        s=At(sim,s,5);Assert.Equal(5,Slot(s,0,36));
        s=Step(sim,s);Assert.Equal(5,Slot(s,0,36));
        s=Step(sim,s);Assert.Equal(2,Slot(s,0,36));
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);Assert.Equal(finalValue,Slot(s,0,36));
    }
    [Fact]
    public void SignedLiteralRangeAndParentValuesRemainExact(){
        var (sim,s)=Start(0,Generate(signed:true));s=At(sim,s,4);
        Assert.Equal(-7,Slot(s,0,36));
        s=Step(sim,s);Assert.Equal(-5,Slot(s,0,36));
        s=Step(sim,s);Assert.Equal(-5,Slot(s,0,36));
        s=Step(sim,s);Assert.Equal(-2,Slot(s,0,36));
    }
    [Fact]
    public void WireAcceptsExactExistingParentCell(){
        var doc=new SourceObjectPlanDocument(Old.Value.Fighter,Wire().ToJsonString(),"wire-parent");
        var (sim,s)=Start(0,doc);s=At(sim,s,5);
        Assert.Equal(5,Slot(s,0,36));
        Assert.Equal(3,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(36)"]);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void LateParentWriteIsInvisibleToPriorGlobalsAndActualCmd(int seat){
        var (sim,s)=Start(seat,Fixture.Value);s=At(sim,s,4);
        Assert.Equal(7,Slot(s,seat,36));
        s=Step(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        Assert.EndsWith("State410",s.Fighter(seat).MoveId);
        Assert.Equal(5,Slot(s,seat,36));
        Assert.Equal(0,Slot(s,seat,37));Assert.Equal(0,Slot(s,seat,38));
        Assert.Equal(3,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(36)"]);
        s=Step(sim,s);Assert.Equal(5,Slot(s,seat,36));
        Assert.Equal(1,Slot(s,seat,37));Assert.Equal(1,Slot(s,seat,38));
        s=Step(sim,s);Assert.Equal(2,Slot(s,seat,36));
        Assert.Equal(1,Slot(s,seat,37));Assert.Equal(1,Slot(s,seat,38));
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);
        Assert.Equal(0,Slot(s,seat,37));Assert.Equal(0,Slot(s,seat,38));
        s=Step(sim,s);Assert.Equal(5,Slot(s,seat,36));Assert.Equal(2,Assert.Single(s.SourceObjects!.Instances).InstanceId);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void IndependentPauseBudgetPublishesLateWhileRootCannotObserve(int seat){
        var (sim,s)=Start(seat,Fixture.Value);s=At(sim,s,5);
        s=Step(sim,new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects));
        Assert.Equal(5,Slot(s,seat,36));Assert.Equal(0,Slot(s,seat,37));
        s=Step(sim,new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects));
        Assert.Equal(2,Slot(s,seat,36));Assert.Equal(0,Slot(s,seat,37));Assert.Equal(0,Slot(s,seat,38));
        s=Step(sim,new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects));
        Assert.Equal(3,Assert.Single(s.SourceObjects!.Instances).StateTicks);
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);Assert.Equal(2,Slot(s,seat,36));
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void ActualHitDefAtNextBirthUsesOldParentValue(int seat){
        var (sim,s)=Start(seat,Fixture.Value);
        s=new BattleState(0,[
            FighterState.Create(0,1000,-24,Facing.Right),FighterState.Create(1,1000,24,Facing.Left)],BattleState.CurrentStateVersion);
        s=At(sim,s,4);
        s=Step(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        for(int t=5;t<8;t++)s=Step(sim,s);
        Assert.Equal(2,Slot(s,seat,36));Assert.Empty(s.SourceObjects!.Instances);
        s=Step(sim,s);
        Assert.Equal(5,Slot(s,seat,36));
        Assert.Equal(997,s.Fighter(1-seat).Health);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void OwnerHitstopDoesNotStopIndependentLateParentStore(int seat){
        var (sim,s)=Start(seat,Fixture.Value);s=At(sim,s,5);
        var fs=s.Fighters.ToArray();fs[seat]=fs[seat] with{HitstopRemainingFrames=4};
        s=new BattleState(s.Frame,fs,s.StateVersion,sourceObjects:s.SourceObjects);
        s=Step(sim,s);Assert.Equal(5,Slot(s,seat,36));Assert.Equal(0,Slot(s,seat,37));
        s=Step(sim,s);Assert.Equal(2,Slot(s,seat,36));Assert.Equal(0,Slot(s,seat,37));
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);
        s=Step(sim,s);Assert.Equal(5,Slot(s,seat,36));Assert.Equal(2,Assert.Single(s.SourceObjects!.Instances).InstanceId);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void RoundRestartHonorsAuthoredPersistenceAndClearsOldHelper(bool reset){
        var doc=reset?Generate(reset:true):Fixture.Value;int slot=reset?29:36;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var plan=SourceObjectPlanLoader.Load(doc,doc)!;
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,
            initialStateFactory:r=>new BattleState(0,[
                FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],
                BattleState.CurrentStateVersion,roundTimerRemainingFrames:r.RoundTimerFrames),sourceObjectsForRoster:plan.ForRoster);
        match.StartMatch();match.StepExact(5);
        Assert.Equal(5,Slot(match.CurrentBattleState!,0,slot));
        match.StepExact(55);Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);
        int prior=Slot(match.CurrentBattleState!,0,slot);
        match.StartNextRound();
        Assert.Equal(reset?0:prior,Slot(match.CurrentBattleState!,0,slot));
        Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);
        match.StepExact(1);Assert.Equal(0,Slot(match.CurrentBattleState!,0,slot));
        match.StepExact(4);Assert.Equal(5,Slot(match.CurrentBattleState!,0,slot));
    }
    [Fact]
    public void PreviousClockCheckpointCorpus(){
        var doc=Generate(prior:true);var rows=new List<string>();
        foreach(var scenario in new[]{0,1,2}){
            var (sim,s)=Start(scenario==1?1:0,doc,scenario==2);
            for(int t=0;t<37;t++){
                if(t is 6 or 24 or 25)s=new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
                InputBits a=0,b=0;if(t is 4 or 20){if(scenario!=1)a=InputBits.LightPunch;if(scenario!=0)b=InputBits.LightPunch;}
                s=Step(sim,s,a,b);
                rows.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BattleCheckpoint.Write(s))).ToLowerInvariant());
            }
        }
        Assert.Equal(111,rows.Count);
        var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(string.Join("\n",rows)+"\n"))).ToLowerInvariant();
        Assert.Equal("7dc9a841309f6d973dd7465fda2ead55c77d3de7fb6aa93a3fe594780beae27d",digest);
    }
    [Fact]
    public void SameSourceIdTwoSeatsPublishToTheirOwnBank(){
        var (sim,s)=Start(0,Fixture.Value,true);s=At(sim,s,5);
        Assert.Equal(2,s.SourceObjects!.Instances.Count);
        for(int seat=0;seat<2;seat++){Assert.Equal(5,Slot(s,seat,36));Assert.Equal(0,Slot(s,seat,37));}
        s=Step(sim,s);for(int seat=0;seat<2;seat++)Assert.Equal(1,Slot(s,seat,37));
        s=Step(sim,s);for(int seat=0;seat<2;seat++)Assert.Equal(2,Slot(s,seat,36));
    }
    [Fact]
    public void TwoSeatsWithSameSourceIdAndDifferentParentValuesRemainIndependent(){
        var left=Fixture.Value;
        var root=JsonNode.Parse(left.Json)!;
        var controllers=root["definitions"]![0]!["program"]!["controllers"]!.AsArray();
        var writes=controllers.Where(c=>c!["kind"]!.GetValue<string>()=="parentvarset").ToArray();
        writes[0]!["values"]!["var(36)"]=Number(4);
        writes[1]!["values"]!["var(36)"]=Number(1);
        var right=new SourceObjectPlanDocument(left.Fighter,root.ToJsonString(),"different-parent-values");
        var roster=new FightRoster(left.Fighter,right.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(left,right)!.ForRoster(roster));
        var s=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
        s=At(sim,s,5);Assert.Equal(5,Slot(s,0,36));Assert.Equal(4,Slot(s,1,36));
        s=Step(sim,s);Assert.Equal(1,Slot(s,0,37));Assert.Equal(0,Slot(s,1,37));
        s=Step(sim,s);Assert.Equal(2,Slot(s,0,36));Assert.Equal(1,Slot(s,1,36));
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void ActualLethalRootActivationDoesNotCommitNewHelperPublication(int seat){
        var (sim,s)=Start(seat,Fixture.Value);
        var fs=new[]{FighterState.Create(0,1000,-24,Facing.Right),FighterState.Create(1,1000,24,Facing.Left)};
        fs[1-seat]=fs[1-seat] with{Health=3};
        s=new BattleState(0,fs,BattleState.CurrentStateVersion);
        s=At(sim,s,4);
        s=Step(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        s=At(sim,s,8);
        Assert.Equal(2,Slot(s,seat,36));
        s=Step(sim,s);
        Assert.True(s.Round.IsFinished);Assert.Equal(0,s.Fighter(1-seat).Health);
        Assert.Empty(s.SourceObjects!.Instances);
        Assert.Equal(2,Slot(s,seat,36));
        var next=Step(sim,s);Assert.Empty(next.SourceObjects!.Instances);Assert.Equal(2,Slot(next,seat,36));
    }
    [Fact]
    public void SnapshotCannotPublishOutsideAuthoredParentInterval(){
        var (sim,s)=Start(0,Fixture.Value);s=At(sim,s,5);
        var d=s.SourceObjects!;
        var banks=d.RootVariables!.Select(b=>new Dictionary<string,int>(b)).ToArray();
        banks[0]["var(36)"]=8;
        var forged=new SourceObjectsState(d.PlanFingerprint,d.NextInstanceId,d.Instances,d.InputModel,d.CombatModel,banks,d.PauseClockModel,d.SpaceModel,d.MachineModel,d.FloatMotionModel);
        var bad=new BattleState(s.Frame,s.Fighters,s.StateVersion,sourceObjects:forged);
        Assert.Throws<ArgumentException>(()=>sim.Step(bad,FrameInput.Empty(bad.Frame)));
    }
    [Theory][InlineData("old")][InlineData("missing-clock")][InlineData("false")][InlineData("number")]
    [InlineData("range")][InlineData("undeclared")][InlineData("copy-source")][InlineData("copy-dest")]
    [InlineData("dynamic")][InlineData("add")][InlineData("root-add")][InlineData("ignore")][InlineData("reader-bound")][InlineData("post-terminal")][InlineData("dynamic-condition")][InlineData("persistent-two")]
    public void ForgedPlanCannotExpandParentAuthority(string fault){
        var root=Wire();var row=root["definitions"]![0]!["program"]!["controllers"]![2]!.AsObject();
        switch(fault){
            case "old":root.Remove("repeatOwnedRootParentWrite");break;
            case "missing-clock":root.Remove("repeatOwnedRootCreatorClock");break;
            case "false":root["repeatOwnedRootParentWrite"]=false;break;
            case "number":root["repeatOwnedRootParentWrite"]=1;break;
            case "range":row["values"]!["var(36)"]=Number(8);break;
            case "undeclared":row["values"]=new JsonObject{["var(39)"]=Number(5)};break;
            case "copy-source":row["values"]=new JsonObject{["var(30)"]=Number(5)};break;
            case "copy-dest":row["values"]=new JsonObject{["var(32)"]=Number(5)};break;
            case "dynamic":row["values"]!["var(36)"]=new JsonObject{["kind"]="symbol",["value"]="var(36)",["args"]=new JsonArray()};break;
            case "add":row["kind"]="parentvaradd";break;
            case "root-add":root["globalControllers"]!.AsArray().First(w=>w!["slot"]!.GetValue<string>()=="var(36)")!["kind"]="VarAdd";break;
            case "ignore":row["ignoreHitPause"]=true;break;
            case "post-terminal":
                var rows=root["definitions"]![0]!["program"]!["controllers"]!.AsArray();
                rows.RemoveAt(2);rows.Add(row);break;
            case "dynamic-condition":
                row["condition"]=new JsonObject{["kind"]="binary",["value"]="=",["args"]=new JsonArray(new JsonObject{["kind"]="symbol",["value"]="var(36)",["args"]=new JsonArray()},Number(3))};break;
            case "persistent-two":row["persistent"]=2;break;
            case "reader-bound":
                var reader=root["globalControllers"]!.AsArray().First(w=>w!["slot"]!.GetValue<string>()=="var(37)" && w["condition"]!["kind"]!.GetValue<string>()=="binary");
                reader!["condition"]!["args"]![0]!["args"]![2]=Number(4);break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(Old.Value.Fighter,root.ToJsonString(),fault),null));
    }
}
