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
public sealed class R19E12LocalStoreTests
{
    private static SourceObjectPlanDocument Generate(string variant="normal"){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var path=Path.Combine(root,"build/validation/e12",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in variant.StartsWith("new",StringComparison.Ordinal)?new[]{"-B","tools/MugenImporter/tests/test_r19e12_local_store.py",variant=="new"?"--emit":"--emit-"+variant[4..],path}:new[]{"-B","tools/MugenImporter/tests/test_r19e11_parent_predicate.py","--emit-"+variant,path})info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
        Assert.True(p.WaitForExit(90000));Assert.True(p.ExitCode==0,stdout+stderr);
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(path,"fighter.json"))),File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"e12");
    }
    private static readonly Lazy<SourceObjectPlanDocument> Fixture=new(()=>Generate());
    private static JsonNode Number(int n)=>new JsonObject{["kind"]="number",["value"]=n.ToString(System.Globalization.CultureInfo.InvariantCulture),["args"]=new JsonArray()};
    private const string Marker="repeatOwnedLocalPredicateStore";
    private static JsonNode Symbol(string name)=>new JsonObject{["kind"]="symbol",["value"]=name,["args"]=new JsonArray()};
    private static JsonNode Binary(string op,JsonNode a,JsonNode b)=>new JsonObject{["kind"]="binary",["value"]=op,["args"]=new JsonArray(a,b)};
    private static JsonNode Unary(string op,JsonNode a)=>new JsonObject{["kind"]="unary",["value"]=op,["args"]=new JsonArray(a)};
    private static JsonObject Wire(){
        var root=JsonNode.Parse(Fixture.Value.Json)!.AsObject();
        root[Marker]=true;
        var rows=root["definitions"]![0]!["program"]!["controllers"]!.AsArray();
        var first=rows.First(c=>c!["kind"]!.GetValue<string>()=="varset" && c["values"]!["var(36)"] is not null)!;
        first["condition"]=Unary("!",Symbol("var(36)"));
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
    public void ExplicitWireScopePreservesConditionalLocalStore(int seat){
        var doc=new SourceObjectPlanDocument(Fixture.Value.Fighter,Wire().ToJsonString(),"local-store-wire");
        var(sim,s)=Start(seat,doc);s=At(sim,s,5);
        Assert.Equal(5,Slot(s,seat,36));Assert.Equal(3,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(36)"]);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void SourceConditionalOnlyCellsObserveZeroThenSameTickWrites(int seat){
        var doc=Generate("new");var(sim,s)=Start(seat,doc);s=At(sim,s,4);
        Assert.Equal(7,Slot(s,seat,36));
        s=Step(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        Assert.EndsWith("State410",s.Fighter(seat).MoveId);
        Assert.Equal(5,Slot(s,seat,36));Assert.Equal(0,Slot(s,seat,37));Assert.Equal(0,Slot(s,seat,38));
        var instance=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(-3,instance.Execution.Variables["var(36)"]);
        Assert.Equal(0,instance.Execution.Variables["var(35)"]);Assert.Equal(0,instance.Execution.Variables["var(30)"]);
        var rows=JsonNode.Parse(doc.Json)!["definitions"]![0]!["program"]!["controllers"]!.AsArray();
        var birth=rows.Select((c,i)=>(c,i)).Where(x=>x.c!["kind"]!.GetValue<string>()=="parentvarset").ToArray();
        Assert.Equal(0,instance.Execution.FiredTicks[birth[0].i]);Assert.Equal(0,instance.Execution.FiredTicks[birth[1].i]);
        s=Step(sim,s);Assert.Equal(-3,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(36)"]);
        Assert.Equal(1,Slot(s,seat,37));Assert.Equal(1,Slot(s,seat,38));
        s=Step(sim,s);instance=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(2,instance.Execution.Variables["var(30)"]);Assert.Equal(2,instance.Execution.Variables["var(36)"]);
        Assert.Equal(2,Slot(s,seat,36));Assert.Equal(1,Slot(s,seat,37));
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);Assert.Equal(2,Slot(s,seat,36));
        s=Step(sim,s);Assert.Equal(-3,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(36)"]);
        Assert.Equal(5,Slot(s,seat,36));Assert.Equal(2,Assert.Single(s.SourceObjects!.Instances).InstanceId);
    }
    [Theory][InlineData("var(36)",-1)][InlineData("var(36)",42)][InlineData("var(35)",7)][InlineData("var(30)",2)]
    public void SnapshotRejectsValueNotWrittenByLatestFiredController(string slot,int value){
        var(sim,s)=Start(0,Generate("new"));s=At(sim,s,5);
        var obj=s.SourceObjects!;var i=Assert.Single(obj.Instances);var e=i.Execution;
        var vars=new Dictionary<string,int>(e.Variables){[slot]=value};
        var forged=i with{Execution=new SourceActionState(e.MoveId,e.StartedFrame,vars,e.FiredTicks,e.ActiveHitDef,e.MoveType,e.StateType)};
        var bad=new SourceObjectsState(obj.PlanFingerprint,obj.NextInstanceId,[forged],obj.InputModel,obj.CombatModel,obj.RootVariables,obj.PauseClockModel,obj.SpaceModel,obj.MachineModel,obj.FloatMotionModel);
        var state=new BattleState(s.Frame,s.Fighters,s.StateVersion,sourceObjects:bad);
        Assert.Throws<ArgumentException>(()=>sim.Step(state,FrameInput.Empty(s.Frame)));
    }
    [Theory][InlineData("new-or",2,2)][InlineData("new-false",-3,5)]
    public void AlternateGroupAndFalseGroupProduceDistinctLocalStores(string variant,int own,int root){
        var(sim,s)=Start(0,Generate(variant));s=At(sim,s,7);
        Assert.Equal(own,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(36)"]);
        Assert.Equal(root,Slot(s,0,36));
    }
    [Theory][InlineData(0,2)][InlineData(1,5)]
    public void LocalStorePersistenceUsesActualControllerOrder(int persistent,int final){
        var doc=Generate("new");var root=JsonNode.Parse(doc.Json)!;
        var rows=root["definitions"]![0]!["program"]!["controllers"]!.AsArray();
        var row=rows.First(c=>c!["kind"]!.GetValue<string>()=="varset" && c["values"]!["var(36)"]?["value"]?.GetValue<string>()=="-3")!;
        row["condition"]=Number(1);row["persistent"]=persistent;
        var terminal=rows.First(c=>c!["kind"]!.GetValue<string>()=="terminal")!;
        rows.Insert(rows.IndexOf(terminal),new JsonObject{["kind"]="parentvarset",["condition"]=Binary("&&",Binary("=",Symbol("time"),Number(3)),Binary("=",Symbol("var(36)"),Number(-3))),["persistent"]=1,["ignoreHitPause"]=false,["values"]=new JsonObject{["var(36)"]=Number(5)}});
        var(sim,s)=Start(0,new(doc.Fighter,root.ToJsonString(),"local-persistence"));
        s=At(sim,s,7);Assert.Equal(2,Slot(s,0,36));Assert.Equal(2,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(36)"]);
        s=Step(sim,s);Assert.Empty(s.SourceObjects!.Instances);Assert.Equal(final,Slot(s,0,36));
    }
    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void IndependentClockPublishesLocalStoreWhileRootIsFrozen(int seat,bool hitstop){
        var(sim,s)=Start(seat,Generate("new"));s=At(sim,s,5);
        if(hitstop){var fs=s.Fighters.ToArray();fs[seat]=fs[seat] with{HitstopRemainingFrames=4};s=new(s.Frame,fs,s.StateVersion,sourceObjects:s.SourceObjects);}
        for(int i=0;i<2;i++){
            if(!hitstop)s=new(s.Frame,s.Fighters,s.StateVersion,scriptedPause:new(1,0,true),sourceObjects:s.SourceObjects);
            s=Step(sim,s);Assert.Equal(i==0?5:2,Slot(s,seat,36));Assert.Equal(i==0?-3:2,Assert.Single(s.SourceObjects!.Instances).Execution.Variables["var(36)"]);
            Assert.Equal(0,Slot(s,seat,37));Assert.Equal(0,Slot(s,seat,38));
        }
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void RootHitDefUsesPreviousLocalPublicationBeforeRebirth(int seat){
        var(sim,s)=Start(seat,Generate("new"));
        s=new(0,[FighterState.Create(0,1000,-24,Facing.Right),FighterState.Create(1,1000,24,Facing.Left)],BattleState.CurrentStateVersion);
        s=At(sim,s,4);s=Step(sim,s,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0);
        s=At(sim,s,8);Assert.Equal(2,Slot(s,seat,36));Assert.Empty(s.SourceObjects!.Instances);
        s=Step(sim,s);Assert.Equal(997,s.Fighter(1-seat).Health);Assert.Equal(5,Slot(s,seat,36));
        Assert.Equal(2,Assert.Single(s.SourceObjects!.Instances).InstanceId);
    }
    [Fact]
    public void SameIdSeparateSeatLocalStoreAndPublication(){
        var left=Generate("new");var right=Generate("new-false");
        var roster=new FightRoster(left.Fighter,right.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(left,right)!.ForRoster(roster));
        var s=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
        s=At(sim,s,7);Assert.Equal(2,s.SourceObjects!.Instances.Count);
        Assert.Equal(2,s.SourceObjects!.Instances.Single(i=>i.OwnerSeat==0).Execution.Variables["var(36)"]);
        Assert.Equal(-3,s.SourceObjects!.Instances.Single(i=>i.OwnerSeat==1).Execution.Variables["var(36)"]);
        Assert.Equal(2,Slot(s,0,36));Assert.Equal(5,Slot(s,1,36));
    }
    [Theory][InlineData("missing-predicate")][InlineData("false")][InlineData("number")][InlineData("dynamic-value")][InlineData("arithmetic-value")]
    [InlineData("dead-slot")][InlineData("bad-condition")][InlineData("time-outside")][InlineData("padded")][InlineData("unwritten")][InlineData("nonzero-initial")][InlineData("add")][InlineData("postterminal")][InlineData("persistent")]
    public void WireRejectsUnprovedLocalStore(string fault){
        var root=Wire();var p=root["definitions"]![0]!["program"]!.AsObject();
        var rows=p["controllers"]!.AsArray();
        var row=rows.First(c=>c!["kind"]!.GetValue<string>()=="varset" && c["values"]!["var(36)"] is not null)!;
        switch(fault){
            case "missing-predicate":root.Remove("repeatOwnedRootParentPredicate");break;
            case "false":root[Marker]=false;break;
            case "number":root[Marker]=1;break;
            case "dynamic-value":row["values"]!["var(36)"]=Symbol("var(30)");break;
            case "arithmetic-value":row["values"]!["var(36)"]=Binary("+",Number(1),Number(2));break;
            case "dead-slot":row["condition"]=Binary("||",Number(1),Symbol("var(59)"));break;
            case "bad-condition":row["condition"]=Binary(">",Symbol("var(36)"),Number(0));break;
            case "time-outside":row["condition"]=Binary("||",Number(1),Binary("=",Symbol("time"),Number(4)));break;
            case "padded":p["initialVariables"]!["var(035)"]=0;row["values"]=new JsonObject{["var(035)"]=Number(3)};break;
            case "unwritten":p["initialVariables"]!["var(59)"]=0;break;
            case "nonzero-initial":p["initialVariables"]!["var(36)"]=3;break;
            case "add":row["kind"]="varadd";break;
            case "postterminal":int index=rows.IndexOf(row);rows.RemoveAt(index);rows.Add(row);break;
            case "persistent":row["persistent"]=2;break;
        }
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(new(Fixture.Value.Fighter,root.ToJsonString(),fault),null));
    }
    [Fact]
    public void PriorE11PredicateCheckpointCorpus(){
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
        Assert.Equal("985c3390ea26c6bf07f4e636ea0931329cef931bd8167ab97d46ea2399144cfa",digest);
    }
}
