using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19CRootPaletteFxTests
{
    static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    static object I(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object T(int n)=>E("binary","=",E("symbol","gametime"),I(n));
    static object Cell(int n)=>E("rootvar","var",I(n),I(0),I(1));
    static object Tint(int order,object condition,int time,int[] add,int[] mul,bool ignoreHitPause=false)=>new{
        order,condition,time,add,mul,ignoreHitPause};
    static SourceObjectPlanDocument Doc(bool active=true,string defect="",bool second=false)
    {
        string id=second?"PaletteB":"PaletteA";
        var f=new FighterDefinition(id,[],[]);
        var p=JsonSerializer.SerializeToNode(new{
            schemaVersion=2,fighterId=id,definitions=new[]{new{id="unit",sourceId=12,totalFrames=2,lifetime="Persistent",
                program=new{format=1,state=100,animation=100,frameStarts=new[]{0},initialMoveType="I",initialStateType="S",
                    initialVariables=new Dictionary<string,int>(),attackOwners=Array.Empty<int>(),controllers=Array.Empty<object>()}}},
            spawnRules=new[]{new{targetDefinitionId="unit",phase="GlobalTick",order=10,condition=E("unary","!",E("numhelper","",I(12))),ignoreHitPause=false}},
            commandRoutes=Array.Empty<object>(),rootVariableSlots=new[]{"var(20)"},
            globalControllers=new[]{new{order=0,kind="VarSet",slot="var(20)",condition=I(1),value=I(0),ignoreHitPause=false},
                new{order=1,kind="VarSet",slot="var(20)",condition=T(0),value=I(1),ignoreHitPause=false}}
        })!.AsObject();
        if(defect is "visible" or "independent" or "shared" or "malformed" or "mixed"){
            p["definitions"]![0]!["presentation"]=true;
            p["spawnRules"]![0]!["space"]=JsonSerializer.SerializeToNode(new{basis="Parent",x=0,y=0});
            if(defect!="visible")p["spawnRules"]![0]!["paletteOwnership"]=defect is "independent" or "mixed"?"independent":defect;
            if(defect=="mixed"){
                var alternative=p["spawnRules"]![0]!.DeepClone().AsObject();alternative.Remove("paletteOwnership");
                alternative["order"]=11;alternative["condition"]=JsonSerializer.SerializeToNode(T(100));
                p["spawnRules"]!.AsArray().Add(alternative);
            }
        }
        if(active){
            p["rootPaletteControllers"]=JsonSerializer.SerializeToNode(new[]{
                Tint(2,E("binary","=",Cell(20),I(1)),second?2:3,[20,30,-40],[128,192,256]),
                Tint(3,T(1),1,[0,40,0],[256,256,256]),
                Tint(4,T(4),-1,[30,0,0],[256,256,128]),
                Tint(5,T(7),0,[0,0,0],[256,256,256])
            });
            if(defect=="sameframe")p["rootPaletteControllers"]!.AsArray().Add(JsonSerializer.SerializeToNode(Tint(6,T(0),1,[80,0,0],[256,256,256])));
            if(defect=="ignore")p["rootPaletteControllers"]![1]!["ignoreHitPause"]=true;
            if(defect=="indefinite")p["rootPaletteControllers"]!.AsArray().RemoveAt(3);
            if(defect=="unknown")p["rootPaletteControllers"]![0]!["sinadd"]=JsonSerializer.SerializeToNode(new[]{9,2,1,5});
            if(defect=="time")p["rootPaletteControllers"]![0]!["time"]=-2;
            if(defect=="count")p["rootPaletteControllers"]![0]!["add"]=JsonSerializer.SerializeToNode(new[]{1,2});
            if(defect=="multiply")p["rootPaletteControllers"]![0]!["mul"]=JsonSerializer.SerializeToNode(new[]{128,-1,256});
            if(defect=="order")p["rootPaletteControllers"]![0]!["order"]=1;
            if(defect=="p2")p["rootPaletteControllers"]![0]!["condition"]=JsonSerializer.SerializeToNode(E("identityeq","p2.name",E("identityliteral","Other Root")));
        }
        return new(f,p.ToJsonString(),id);
    }
    static BattleSimulation Sim(SourceObjectPlanDocument a,SourceObjectPlanDocument? b=null)
    {
        var roster=new FightRoster(a.Fighter,b?.Fighter??new FighterDefinition("PlainPeer",[],[]));
        return new(roster,sourceObjects:SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster));
    }
    static BattleState Next(BattleSimulation sim,BattleState s)=>sim.Step(s,FrameInput.Empty(s.Frame)).State;
    static JsonNode? Effect(FighterState f)=>JsonSerializer.SerializeToNode(f)?.AsObject()["SourceLocalPaletteFx"];
    static void AssertFx(BattleState s,int seat,int? remaining,int add=0,int mul=256)
    {
        var fx=Effect(s.Fighter(seat));if(remaining is null){Assert.Null(fx);return;}
        Assert.NotNull(fx);Assert.Equal(remaining.Value,fx["Remaining"]!.GetValue<int>());
        Assert.Equal(add,fx["Add"]!["R"]!.GetValue<int>());Assert.Equal(mul,fx["Mul"]!["R"]!.GetValue<int>());
    }
    static BattleState Stops(BattleState s,int hitstop=0,bool scripted=false,bool super=false)
    {
        var roots=s.Fighters.ToArray();roots[0]=roots[0] with {HitstopRemainingFrames=hitstop};
        return new(s.Frame,roots,s.StateVersion,s.Round,s.Projectiles,s.NextProjectileId,s.RoundTimerRemainingFrames,
            scriptedPause:scripted?new(1,1,true):default,superPause:super?new(1,2,0):default,sourceObjects:s.SourceObjects);
    }

    [Fact]public void RealOrderedRootPaletteWritesRefreshBeforeDecrementAndReplaceOldFields()
    {
        var sim=Sim(Doc(),Doc(second:true));var s=BattleState.CreateDefault();
        s=Next(sim,s);AssertFx(s,0,2,20,128);AssertFx(s,1,1,20,128);
        s=Next(sim,s);AssertFx(s,0,0);AssertFx(s,1,0); // visible one-tick replacement
        Assert.Equal(40,Effect(s.Fighter(0))!["Add"]!["G"]!.GetValue<int>());
        s=Next(sim,s);AssertFx(s,0,null);AssertFx(s,1,null);
        s=Next(sim,s);AssertFx(s,0,null);
        s=Next(sim,s);AssertFx(s,0,-1,30);AssertFx(s,1,-1,30);
        for(int i=0;i<2;i++){
            var snapshot=BattleCheckpoint.Read(BattleCheckpoint.Write(s));s=Next(sim,s);
            AssertFx(s,0,-1,30);Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(Next(sim,snapshot)));
        }
        s=Next(sim,s);AssertFx(s,0,null);AssertFx(s,1,null);
    }
    [Fact]public void HitStopTicksOwnedColorButScriptAndOpponentSuperPauseFreezeItsClock()
    {
        var sim=Sim(Doc());var born=Next(sim,BattleState.CreateDefault());
        var s=Next(sim,Stops(born,hitstop:2));AssertFx(s,0,1,20,128); // no writer during hit pause
        s=Next(sim,s);AssertFx(s,0,0,20,128);
        s=Next(sim,s);AssertFx(s,0,null);
        var script=Next(sim,Stops(born,scripted:true));AssertFx(script,0,2,20,128);
        AssertFx(Next(sim,script),0,1,20,128);
        var frozen=Next(sim,Stops(born,super:true));AssertFx(frozen,0,2,20,128);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(frozen));
        frozen=Next(sim,frozen);AssertFx(frozen,0,2,20,128);
        Assert.Equal(BattleCheckpoint.Write(frozen),BattleCheckpoint.Write(Next(sim,restored)));
        AssertFx(Next(sim,frozen),0,1,20,128);
    }
    [Fact]public void LaterSameTickStoreReplacesAndIgnoreHitPauseIsAnExplicitWriterLicense(){
        var sim=Sim(Doc(defect:"sameframe"));var first=Next(sim,BattleState.CreateDefault());
        AssertFx(first,0,0,80);Assert.Equal(0,Effect(first.Fighter(0))!["Add"]!["G"]!.GetValue<int>());
        var ignore=Sim(Doc(defect:"ignore"));var born=Next(ignore,BattleState.CreateDefault());
        var hit=Next(ignore,Stops(born,hitstop:2));AssertFx(hit,0,0);
        Assert.Equal(40,Effect(hit.Fighter(0))!["Add"]!["G"]!.GetValue<int>());
        AssertFx(Next(ignore,hit),0,null);
    }
    [Fact]public void RealRoundResetAndCheckpointFormatDoNotLeakLocalPalette(){
        var a=Doc(defect:"indefinite");var b=new FighterDefinition("PlainPeer",[],[]);
        var roster=new FightRoster(a.Fighter,b);var plan=SourceObjectPlanLoader.Load(a,null)!.ForRoster(roster);
        var m=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        m.StartMatch();m.StepExact(1);var birth=m.CurrentBattleState!;
        var json=JsonNode.Parse(BattleCheckpoint.Write(birth))!;var f=json["Fighters"]![0]!["State"]!;
        f.AsObject().Remove("SourceLocalPaletteFx");
        Assert.ThrowsAny<Exception>(()=>BattleCheckpoint.Read(Encoding.UTF8.GetBytes(json.ToJsonString())));
        json=JsonNode.Parse(BattleCheckpoint.Write(birth))!;
        json["Fighters"]![0]!["State"]!["SourceLocalPaletteFx"]!["Remaining"]=3600;
        Assert.ThrowsAny<Exception>(()=>BattleCheckpoint.Read(Encoding.UTF8.GetBytes(json.ToJsonString())));
        m.StepExact(59);AssertFx(m.CurrentBattleState!,0,-1,30);m.StartNextRound();
        AssertFx(m.CurrentBattleState!,0,null);m.StepExact(1);AssertFx(m.CurrentBattleState!,0,2,20,128);
    }
    [Fact]public void UnprovedOwnedVisualCannotSilentlyOmitSharedLocalColor(){
        var error=Assert.Throws<ArgumentException>(()=>Sim(Doc(defect:"visible")));
        Assert.Contains("palette ownership",error.Message,StringComparison.OrdinalIgnoreCase);
        // The peer's separately owned visual doesn't inherit this actor's local color.
        var sim=Sim(Doc(),Doc(active:false,second:true,defect:"visible"));
        var s=Next(sim,BattleState.CreateDefault());AssertFx(s,0,2,20,128);AssertFx(s,1,null);
    }
    [Fact]public void ProvedIndependentOwnVisualCanRunWithRootPaletteButUnknownOwnershipCannot(){
        var a=Doc(defect:"independent");var b=Doc(second:true,defect:"independent");
        var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,sourceObjects:plan);var s=Next(sim,BattleState.CreateDefault());
        AssertFx(s,0,2,20,128);AssertFx(s,1,1,20,128);
        Assert.Equal(2,plan.VisualPoses(s).Count);
        Assert.Equal(2,plan.VisualPoses(BattleCheckpoint.Read(BattleCheckpoint.Write(s))).Count);
        foreach(var defect in new[]{"visible","shared","malformed"})
            Assert.Throws<ArgumentException>(()=>Sim(Doc(defect:defect)));
        Assert.Throws<ArgumentException>(()=>Sim(Doc(active:false,defect:"independent")));
        var mixed=Assert.Throws<ArgumentException>(()=>Sim(Doc(defect:"mixed")));
        Assert.Contains("palette ownership",mixed.Message,StringComparison.OrdinalIgnoreCase);
    }
    [Fact]public void RejectUnprovedPaletteOperandsAndMixedOrdering(){
        foreach(var defect in new[]{"time","count","multiply","order","p2","unknown"})
            Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(Doc(defect:defect),null));
    }
}
