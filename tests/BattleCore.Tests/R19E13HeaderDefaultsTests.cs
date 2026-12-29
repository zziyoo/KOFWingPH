using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Presentation;
using Xunit;

namespace NewKOF.BattleCore.Tests;
public sealed class R19E13HeaderDefaultsTests
{
    private static SourceObjectPlanDocument Generate(string variant="prior")=>Generate(variant,out _);
    private static SourceObjectPlanDocument Generate(string variant,out string? bindingJson){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e13",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"-B",variant=="prior"?"tools/MugenImporter/tests/test_r19e12_local_store.py":"tools/MugenImporter/tests/test_r19e13_header_defaults.py","--emit",path})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        bindingJson=variant!="prior"?File.ReadAllText(Path.Combine(path,"binding.json")):null;
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e12");
    }
    private const string Marker="repeatOwnedLocalHeaderDefaults";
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
    [Fact]
    public void PriorE12CheckpointCorpus(){
        var doc=Generate();var rows=new List<string>();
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
        Assert.Equal("bb37697bc0f03a3963f846647ea074340afb45c79adeab95595e5529471ab172",digest);
    }
    [Fact]
    public void ExplicitHeaderMarkerAcceptsNullAndLiteralDefaultAxes(){
        var prior=Generate();var root=JsonNode.Parse(prior.Json)!;
        root[Marker]=true;root["definitions"]![0]!["headerAxes"]!["moveType"]=null;
        Assert.NotNull(SourceObjectPlanLoader.Load(new(prior.Fighter,root.ToJsonString(),"raw-default"),null));
    }
    [Theory][InlineData("type")][InlineData("moveType")][InlineData("physics")][InlineData("missing")]
    public void ExplicitMarkerRejectsInheritedOrMissingHeader(string lane){
        var prior=Generate();var root=JsonNode.Parse(prior.Json)!;root[Marker]=true;
        var def=root["definitions"]![0]!.AsObject();
        if(lane=="missing")def.Remove("headerAxes");else def["headerAxes"]![lane]="U";
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(prior.Fighter,root.ToJsonString(),"bad-header"),null));
    }
    [Theory][InlineData("false")][InlineData("numeric")][InlineData("dependency")]
    public void ExplicitMarkerRequiresTrueLocalStoreScope(string fault){
        var prior=Generate();var root=JsonNode.Parse(prior.Json)!.AsObject();root[Marker]=true;
        if(fault=="false")root[Marker]=false;
        else if(fault=="numeric")root[Marker]=1;
        else root.Remove("repeatOwnedLocalPredicateStore");
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(prior.Fighter,root.ToJsonString(),"bad-marker"),null));
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void SourceDefaultsPreserveOrderedPublicationAndVisualPose(int seat){
        var doc=Generate("new",out var bindingJson);
        var(sim,s)=Start(seat,doc);s=At(sim,s,4);
        Assert.Equal(7,Slot(s,seat,36));
        s=Step(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        Assert.Equal(5,Slot(s,seat,36));var i=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(-3,i.Execution.Variables["var(36)"]);
        Assert.Equal("S",i.Execution.StateType);Assert.Equal("I",i.Execution.MoveType);
        var plan=SourceObjectPlanLoader.Load(seat==0?doc:null,seat==1?doc:null)!;
        var rival=new FighterDefinition("PlainRival",[],[]);var roster=seat==0?new FightRoster(doc.Fighter,rival):new FightRoster(rival,doc.Fighter);
        var pose=Assert.Single(plan.ForRoster(roster).VisualPoses(s));Assert.Equal(seat,pose.OwnerSeat);Assert.Equal(2201,pose.Animation);
        var binding=SpriteBinding.Parse(bindingJson!,JsonNode.Parse(bindingJson!)!["visualId"]!.GetValue<string>());
        Assert.Equal(-7,binding.Clips["sourceObject_2201"].Layer);Assert.Equal(2201,binding.Clips["sourceObject_2201"].Action);
        s=Step(sim,s);Assert.Equal(1,Slot(s,seat,37));Assert.Equal(1,Slot(s,seat,38));
        s=Step(sim,s);Assert.Equal(2,Slot(s,seat,36));
        Assert.Equal(2,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(36)"]);
    }
}
