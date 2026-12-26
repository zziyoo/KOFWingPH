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
public sealed class R19E15ParentSelectTests
{
    private static SourceObjectPlanDocument Generate(string variant="prior")=>Generate(variant,out _);
    private static SourceObjectPlanDocument Generate(string variant,out string? bindingJson){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e15",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"-B",variant=="prior"?"tools/MugenImporter/tests/test_r19e14_independent_air.py":"tools/MugenImporter/tests/test_r19e15_parent_select.py","--emit",path})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        bindingJson=variant!="prior"?File.ReadAllText(Path.Combine(path,"binding.json")):null;
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e15");
    }
    private const string Marker="repeatOwnedLocalParentSelect";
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
    public void PriorE14CheckpointCorpus(){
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
        Assert.Equal("2b961f819695b87cabdb80864c96e32837dee9b8fb5e8317655713867f9ed52d",digest);
    }

    private static JsonObject Number(string n)=>new(){["kind"]="number",["value"]=n,["args"]=new JsonArray()};
    private static JsonObject Symbol(string n)=>new(){["kind"]="symbol",["value"]=n,["args"]=new JsonArray()};
    private static JsonObject AtTime(int t)=>new(){["kind"]="binary",["value"]="=",["args"]=new JsonArray(Symbol("time"),Number(t.ToString()))};
    private static JsonObject Store(int slot,int time,JsonObject value)=>new(){["kind"]="varset",["condition"]=AtTime(time),["persistent"]=1,["ignoreHitPause"]=false,["values"]=new JsonObject{[$"var({slot})"]=value}};
    private static JsonObject Select(string side="1",string yes="var(10)",string no="var(11)")=>new(){["kind"]="ownedparentselect",["value"]="",["args"]=new JsonArray(Number(side),Symbol(yes),Symbol(no))};
    private static JsonObject Wire(SourceObjectPlanDocument prior){
        var root=JsonNode.Parse(prior.Json)!.AsObject();root[Marker]=true;
        var p=root["definitions"]![0]!["program"]!;
        for(int n=10;n<=13;n++)p["initialVariables"]![$"var({n})"]=0;
        var rows=p["controllers"]!.AsArray();int i=rows.Count-1;
        rows.Insert(i++,Store(10,0,Number("-7")));rows.Insert(i++,Store(11,0,Number("13")));
        rows.Insert(i++,Store(12,0,Select()));rows.Insert(i,Store(13,4,Select("2")));
        return root;
    }
    [Fact]
    public void ExplicitWireSupportsProvenOwnedParentSelect(){
        var prior=Generate();var raw=Wire(prior);
        Assert.NotNull(SourceObjectPlanLoader.Load(new(prior.Fighter,raw.ToJsonString(),"parent-select-wire"),null));
    }
    [Theory][InlineData("marker")][InlineData("dependency")][InlineData("side")][InlineData("missing")][InlineData("self")][InlineData("late")][InlineData("conditional")][InlineData("extra-source")][InlineData("extra-target")][InlineData("alias")][InlineData("selector-condition")][InlineData("persistent")][InlineData("marker-false")][InlineData("marker-int")][InlineData("no-selector")][InlineData("same-source")][InlineData("late-selector")]
    public void InvalidWireFailsClosed(string fault){
        var prior=Generate();var root=Wire(prior);var p=root["definitions"]![0]!["program"]!;
        var rows=p["controllers"]!.AsArray();int i=rows.Count-5;
        switch(fault){
            case "marker":root.Remove(Marker);break;
            case "marker-false":root[Marker]=false;break;
            case "marker-int":root[Marker]=1;break;
            case "no-selector":rows[i+2]!["values"]!["var(12)"]=Number("-7");rows[i+3]!["values"]!["var(13)"]=Number("13");break;
            case "same-source":rows[i+2]!["values"]!["var(12)"]=Select(no:"var(10)");break;
            case "late-selector":rows[i+3]!["condition"]=AtTime(6);break;
            case "dependency":root.Remove("repeatOwnedLocalIndependentAir");break;
            case "side":rows[i+2]!["values"]!["var(12)"]=Select("3");break;
            case "missing":rows[i+2]!["values"]!["var(12)"]=Select(yes:"var(59)");break;
            case "self":rows[i+2]!["values"]!["var(12)"]=Select(yes:"var(12)");break;
            case "late":var r=rows[i]!;rows.RemoveAt(i);rows.Insert(i+2,r);break;
            case "conditional":rows[i]!["condition"]=Number("1");break;
            case "extra-source":rows.Insert(i+4,Store(10,2,Number("9")));break;
            case "extra-target":rows.Insert(i+4,Store(12,2,Number("9")));break;
            case "alias":rows[i+2]!["values"]!["var(12)"]=Select(yes:"var(010)");break;
            case "selector-condition":rows[i+2]!["condition"]=Number("1");break;
            case "persistent":rows[i+2]!["persistent"]=2;break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(prior.Fighter,root.ToJsonString(),fault),null));
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void SourceSelectsForOwningSeatBeforeAndAfterAirLoop(int seat){
        var doc=Generate("new");var(sim,s)=Start(seat,doc);s=At(sim,s,4);
        s=Step(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        var i=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(seat==0?-7:13,i.Execution.Variables["var(12)"]);
        Assert.Equal(0,i.Execution.Variables["var(13)"]);
        for(int t=0;t<4;t++)s=Step(sim,s);
        i=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(5,i.StateTicks);Assert.Equal(seat==0?13:-7,i.Execution.Variables["var(13)"]);
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);
        s=Step(sim,s);i=Assert.Single(s.SourceObjects!.Instances);Assert.Equal(2,i.InstanceId);
        Assert.Equal(seat==0?-7:13,i.Execution.Variables["var(12)"]);
    }

    [Fact]
    public void SeatSelectorDoesNotDependOnReversedFacingOrPosition(){
        var doc=Generate("new");var(sim,initial)=Start(0,doc,true);
        var s=new BattleState(0,[
            FighterState.Create(0,1000,160,Facing.Left),
            FighterState.Create(1,1000,-160,Facing.Right)],initial.StateVersion);
        s=At(sim,s,5);
        Assert.All(s.SourceObjects!.Instances,i=>Assert.Equal(i.OwnerSeat==0?-7:13,i.Execution.Variables["var(12)"]));
    }
    [Fact]
    public void TwoSeatsKeepTheirSelectionDuringIndependentPauseAndRebirth(){
        var doc=Generate("new");var(sim,s)=Start(0,doc,true);s=At(sim,s,5);
        void Check(int tick,int pause,int super){
            Assert.Equal(2,s.SourceObjects!.Instances.Count);
            Assert.All(s.SourceObjects.Instances,i=>{
                Assert.Equal(tick,i.StateTicks);
                Assert.Equal(i.OwnerSeat==0?-7:13,i.Execution.Variables["var(12)"]);
                Assert.Equal(tick>=5?(i.OwnerSeat==0?13:-7):0,i.Execution.Variables["var(13)"]);
                Assert.Equal(pause,i.PauseClock!.Value.PauseRemaining);
                Assert.Equal(super,i.PauseClock!.Value.SuperRemaining);
            });
        }
        BattleState Pause(int super=0)=>new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),
            superPause:super>0?new(0,super,0):default,sourceObjects:s.SourceObjects);
        Check(1,2,1);s=Step(sim,Pause(2));Check(2,2,0);
        s=Step(sim,Pause(1));Check(2,2,0);
        s=Step(sim,Pause());Check(3,1,0);
        s=Step(sim,Pause());Check(4,0,0);
        s=Step(sim,Pause());Check(4,0,0);
        s=Step(sim,s);Check(5,0,0);
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);
        s=Step(sim,s);Check(1,2,1);
        Assert.Equal(new[]{3,4},s.SourceObjects!.Instances.Select(i=>i.InstanceId));
    }
    [Theory][InlineData(0,"operand")][InlineData(1,"operand")][InlineData(0,"selector")][InlineData(1,"future")][InlineData(0,"wrong-age")]
    public void ForgedClockedStoreReceiptIsRejected(int seat,string fault){
        var doc=Generate("new");var(sim,s)=Start(seat,doc);s=At(sim,s,5);
        if(fault=="wrong-age")s=Step(sim,s);
        var domain=s.SourceObjects!;var item=Assert.Single(domain.Instances);
        Assert.Equal(fault=="wrong-age"?2:1,item.StateTicks);
        var e=item.Execution;var fired=e.FiredTicks.ToArray();var vars=e.Variables.ToDictionary();
        // Last four stores precede the terminal. Forge a self-consistent newest-literal
        // value as well as the firing receipt, so the old check alone would accept it.
        int index=fired.Length-5;
        switch(fault){
            case "operand":fired[index]=-1;vars["var(10)"]=0;break;
            case "selector":fired[index+2]=-1;vars["var(12)"]=0;break;
            case "future":fired[index+3]=0;vars["var(13)"]=-7;break;
            case "wrong-age":fired[index]=1;break;
        }
        var forged=item with{Execution=new SourceActionState(e.MoveId,e.StartedFrame,vars,fired,e.ActiveHitDef,e.MoveType,e.StateType)};
        var obj=new SourceObjectsState(domain.PlanFingerprint,domain.NextInstanceId,[forged],domain.InputModel,domain.CombatModel,domain.RootVariables,domain.PauseClockModel,domain.SpaceModel,domain.MachineModel,domain.FloatMotionModel);
        var state=new BattleState(s.Frame,s.Fighters,s.StateVersion,sourceObjects:obj);
        Assert.Throws<ArgumentException>(()=>sim.Step(state,FrameInput.Empty(state.Frame)));
    }
}
