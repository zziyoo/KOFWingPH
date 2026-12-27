using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19CNativeEntryIdentityTests
{
    static JsonNode E(string kind,string value,params JsonNode[] args)=>
        JsonSerializer.SerializeToNode(new{kind,value,args})!;
    static JsonNode I(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static JsonNode Eq(JsonNode a,JsonNode b)=>E("binary","=",a,b);
    static JsonNode And(JsonNode a,JsonNode b)=>E("group","&&",a,b);
    static JsonNode Id(string selector,string match)=>E("identityeq",selector,E("identityliteral",match));
    static JsonNode Cell(int n)=>E("rootvar","var",I(n),I(int.MinValue),I(int.MaxValue));
    static JsonNode Sym(string name)=>E("symbol",name);
    static JsonNode Write(int slot,int value,JsonNode expression)=>new JsonObject{
        ["first"]=slot,["last"]=slot,["operand"]=value,["floating"]=false,["firstTeamRound"]=false,["identityCondition"]=expression};
    private static (string Fighter,string Plan) Build(){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-entry-identity",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B","tools/R19F/root_life_acceptance.py",dir,"full"})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;
        var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        return(Read("fighter.json"),Read("source-object-plan.json"));
    }
    private static readonly Lazy<(string Fighter,string Plan)> Fixture=new(Build);
    static SourceObjectPlanDocument Doc(bool hub,string defect="",bool provider=true,bool native=true)
    {
        var f=JsonNode.Parse(Fixture.Value.Fighter)!;var p=JsonNode.Parse(Fixture.Value.Plan)!;
        string name=hub?"Amber Entry":"Cobalt Entry",author=hub?"Blue Studio":defect=="different-author"?"Different Studio":"Red Studio",id=hub?"AmberEntry":"CobaltEntry";
        f["fighterId"]=id;p["fighterId"]=id;
        if(provider)p["rootIdentity"]=new JsonObject{{"name",name},{"authorName",author}};
        if(!native)p.AsObject().Remove("nativeRoundEntry");
        else if(hub){
            var entry=p["nativeRoundEntry"]!;var writes=entry["writes"]!.AsArray();
            // Append after the fixture's actual zero/restore LifeSet and integer clearing. Prove
            // that consecutive operations see updated root slots, not stale -2 or prior-frame values.
            var condition=And(Id(defect=="unproved-selector"?"p2.authorname":"p2.name","COBALT ENTRY"),
                And(Id("enemy.authorname","red studio"),And(Eq(Sym("entrytime"),I(0)),
                    And(Eq(Sym("roundsexisted"),I(0)),Eq(Sym("entrylife"),I(137))))));
            writes.Add(new JsonObject{["first"]=30,["last"]=31,["operand"]=0,["floating"]=false,["firstTeamRound"]=false});
            writes.Add(Write(30,42,defect=="no-predicate"?I(1):condition));
            writes.Add(Write(31,19,And(Id("self.name","Amber Entry"),Eq(Cell(30),I(42)))));
            if(defect=="span")writes[^1]!["last"]=32;
            if(defect=="first-round")writes[^1]!["firstTeamRound"]=true;
            if(defect=="undeclared")writes[^1]!["identityCondition"]=And(Id("self.name","Amber Entry"),Eq(Cell(60),I(42)));
            if(defect=="root-global")p["globalControllers"]!.AsArray()[0]!["condition"]=Id("p2.name","Cobalt Entry");
        }
        return new(FighterDataLoader.Load(f.ToJsonString()),p.ToJsonString(),id);
    }
    static BattleState Birth(bool swap)=>new(0,[
        FighterState.Create(0,swap?223:137,-100,Facing.Right) with {Health=23},
        FighterState.Create(1,swap?137:223,100,Facing.Left) with {Health=31}],30,roundTimerRemainingFrames:60);
    [Theory][InlineData(false)][InlineData(true)]
    public void RealNativeOpeningUsesProvedP2IdentityLifeAndSequentialBankValues(bool swap)
    {
        var a=Doc(true);var b=Doc(false);var roster=new FightRoster(swap?b.Fighter:a.Fighter,swap?a.Fighter:b.Fighter);
        var plan=SourceObjectPlanLoader.Load(swap?b:a,swap?a:b)!.ForRoster(roster);
        var m=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,initialStateFactory:_=>Birth(swap),sourceObjectsForRoster:_=>plan);
        m.StartMatch();var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:m.CurrentSourceRound);
        var birth=BattleCheckpoint.Read(BattleCheckpoint.Write(m.CurrentBattleState!));m.StepExact(1);
        var cur=m.CurrentBattleState!;Assert.Equal(BattleCheckpoint.Write(cur),BattleCheckpoint.Write(sim.Step(birth,FrameInput.Empty(0)).State));
        var bank=cur.SourceObjects!.RootVariables!;
        Assert.Equal(42,bank[swap?1:0]["var(30)"]);Assert.Equal(19,bank[swap?1:0]["var(31)"]);
        Assert.Equal(0,bank[swap?0:1]["var(30)"]);Assert.Equal(0,bank[swap?0:1]["var(31)"]);
        for(int i=0;i<6;i++){
            var snapshot=BattleCheckpoint.Read(BattleCheckpoint.Write(m.CurrentBattleState!));
            m.StepExact(1);Assert.Equal(BattleCheckpoint.Write(m.CurrentBattleState!),
                BattleCheckpoint.Write(sim.Step(snapshot,FrameInput.Empty(snapshot.Frame)).State));
        }
        m.StepExact(53);m.StartNextRound();m.StepExact(1);
        // The conditional VarSet with a first-team guard must not be implicitly repeated.
        // An explicit preceding store cleared the value in this new source 5900.
        Assert.Equal(0,m.CurrentBattleState!.SourceObjects!.RootVariables![swap?1:0]["var(30)"]);
    }
    [Fact]public void ARealButDifferentPeerDoesNotMatch(){
        var a=Doc(true);var b=Doc(false,"different-author");var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var m=new MatchSession(new(),(_,_)=>roster,initialStateFactory:_=>Birth(false),sourceObjectsForRoster:_=>plan);
        m.StartMatch();m.StepExact(1);
        Assert.Equal(0,m.CurrentBattleState!.SourceObjects!.RootVariables![0]["var(30)"]);
        Assert.Equal(0,m.CurrentBattleState!.SourceObjects!.RootVariables![0]["var(31)"]);
    }
    [Fact]public void UnprovedPeerSelectorsAndEntryWritesStayRejected(){
        var good=Doc(true);var peer=Doc(false);
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(good,null));
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(good,Doc(false,provider:false)));
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(good,Doc(false,native:false)));
        foreach(string defect in new[]{"unproved-selector","no-predicate","span","first-round","undeclared","root-global"})
            Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(Doc(true,defect),peer));
    }
}
