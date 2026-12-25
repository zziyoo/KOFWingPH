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

public class R19CNativePaletteIdentityTests
{
    static object E(string kind,string value,params object[] args)=>new {kind,value,args};
    static object I(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Identity(string field,string literal)=>E("identityeq",field,E("identityliteral",literal));
    static object Mode(string mode)=>E("rootteammode",mode);
    static object Count(int n)=>E("binary","=",E("symbol","sourceenemycount"),I(n));
    static object And(object a,object b)=>E("group","&&",a,b);
    private static SourceObjectPlanDocument Build(string variant,bool source=true){
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/native-palette-identity",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-B",source?"tools/R19F/native_palette_identity_acceptance.py":"tools/R19F/native_entry_palette_acceptance.py",dir,variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;var stdout=proc.StandardOutput.ReadToEnd();var stderr=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,stdout+stderr);
        string Read(string f)=>File.ReadAllText(Path.Combine(dir,"generated",f));
        using(var j=JsonDocument.Parse(Read("import-report.json"))){
            var r=j.RootElement;Assert.Equal(0,r.GetProperty("gaps").GetArrayLength());
            Assert.False(r.GetProperty("releaseAccepted").GetBoolean());
        }
        return new(FighterDataLoader.Load(Read("fighter.json")),Read("source-object-plan.json"),variant);
    }
    static SourceObjectPlanDocument Wire(SourceObjectPlanDocument data,string name,string author,object condition){
        var p=JsonNode.Parse(data.Json)!;
        p["rootIdentity"]=new JsonObject{{"name",name},{"authorName",author}};
        p["rootPaletteControllers"]![0]!["condition"]=JsonSerializer.SerializeToNode(condition);
        return data with {Json=p.ToJsonString()};
    }
    static readonly Lazy<SourceObjectPlanDocument> OldAmber=new(()=>Build("amber",false)),OldCobalt=new(()=>Build("cobalt",false));
    static readonly Lazy<SourceObjectPlanDocument> Amber=new(()=>Build("amber")),Cobalt=new(()=>Build("cobalt"));
    static MatchSession Match(SourceObjectPlanDocument a,SourceObjectPlanDocument b){
        var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();return match;
    }
    [Fact]
    public void NativePaletteWireRequiresBoundImmutableIdentityProviders(){
        var a=Wire(OldAmber.Value,"Own Prism","Blue",And(Identity("self.name","OWN PRISM"),Identity("enemy.authorname","RED")));
        var b=Wire(OldCobalt.Value,"Peer Prism","Red",I(0));
        var match=Match(a,b);match.StepExact(1);
        Assert.NotNull(match.CurrentBattleState!.Fighter(0).SourceLocalPaletteFx);
        Assert.Null(match.CurrentBattleState!.Fighter(1).SourceLocalPaletteFx);
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,null));
        var bad=Wire(OldAmber.Value,"Own Prism","Blue",Identity("p2.name","Peer Prism"));
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(bad,b));
    }
    [Fact]
    public void NativePaletteWireUsesAuthoritativeSingleTopologyNotJustActiveSeats(){
        var a=Wire(OldAmber.Value,"Own Prism","Blue",And(Mode("single"),Count(1)));
        var b=Wire(OldCobalt.Value,"Peer Prism","Red",And(Mode("turns"),Count(1)));
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.StepExact(1);
        Assert.NotNull(match.CurrentBattleState!.Fighter(0).SourceLocalPaletteFx);
        Assert.Null(match.CurrentBattleState!.Fighter(1).SourceLocalPaletteFx);
        var checkpoint=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
        var noTopology=match.CurrentSourceRound with {TeamRoundAges=null};
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(roster,sourceObjects:plan,sourceMatch:noTopology).Step(checkpoint,FrameInput.Empty(checkpoint.Frame)));
        var malformed=Wire(OldAmber.Value,"Own Prism","Blue",Mode("other"));
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(malformed,b));
        var mutated=JsonNode.Parse(a.Json)!;
        mutated["globalControllers"]![0]!["condition"]=JsonSerializer.SerializeToNode(Mode("single"));
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a with {Json=mutated.ToJsonString()},b));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void ActualSourcePairedNativePaletteConditionsAreSeatIndependent(bool swap){
        var a=swap?Cobalt.Value:Amber.Value;var b=swap?Amber.Value:Cobalt.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound);
        for(int i=0;i<5;i++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));
            match.StepExact(1);var s=match.CurrentBattleState!;
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(i)).State));
            if(i==0){
                Assert.Equal(new SourceLocalPaletteFx(1,new(20,-30,40),new(128,256,64)),s.Fighter(swap?1:0).SourceLocalPaletteFx);
                Assert.Equal(new SourceLocalPaletteFx(1,new(-10,15,25),new(256,128,128)),s.Fighter(swap?0:1).SourceLocalPaletteFx);
            }else if(i==1){Assert.All(s.Fighters,f=>Assert.NotNull(f.SourceLocalPaletteFx));}
            else Assert.All(s.Fighters,f=>Assert.Null(f.SourceLocalPaletteFx));
        }
    }
    [Theory][InlineData("wrong-peer")][InlineData("wrong-mode")][InlineData("wrong-count")]
    public void ActualSourceFalseIdentityOrTopologyDoesNotColorAmber(string variant){
        var amber=variant=="wrong-peer"?Amber.Value:Build(variant);
        var cobalt=variant=="wrong-peer"?Build(variant):Cobalt.Value;
        var match=Match(amber,cobalt);match.StepExact(1);var s=match.CurrentBattleState!;
        Assert.Null(s.Fighter(0).SourceLocalPaletteFx);
        Assert.NotNull(s.Fighter(1).SourceLocalPaletteFx);
        Assert.Single(s.SourceObjects!.Explods!.Instances);
    }
}
