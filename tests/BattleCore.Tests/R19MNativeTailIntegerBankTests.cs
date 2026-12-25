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

public sealed class R19MNativeTailIntegerBankTests
{
    static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    static object N(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Eq(object a,object b)=>E("binary","=",a,b);
    static object Root(int slot)=>E("rootvar","var",N(slot),N(-100),N(100));
    static FighterDefinition Fighter()=>new("integer-tail-root",
        [new("tap",[],InputBits.LightPunch)],
        [new("tap-move","tap",3,2,5)],useCommandPriority:true);
    static string Plan(int persistFrom=60,int value=-1,int slot=59)=>JsonSerializer.Serialize(new{
        schemaVersion=2,fighterId="integer-tail-root",
        definitions=new[]{new{id="mode",sourceId=31,totalFrames=3,input=new{
            nativeCommands=new[]{new{id="tap",press=1,hold=0,release=0,any=false,bufferFrames=1,bufferHitPause=true,bufferPauseEnd=true}},
            allowSameNameVariants=false,faceOpponent=false},
            program=new{format=1,state=31,animation=0,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
                initialVariables=new Dictionary<string,int>{{"var(0)",0}},attackOwners=Array.Empty<int>(),
                controllers=new[]{new{kind="varset",persistent=1,ignoreHitPause=false,condition=E("helpercommand","tap"),
                    values=new Dictionary<string,object>{{"var(0)",N(value)}}}}}}},
        spawnRules=new[]{new{phase="RootMinusOneTail",targetDefinitionId="mode",order=20,earlierCommandIds=new[]{"tap"},
            sync=new{order=30,helperSlot="var(0)",rootSlot=$"var({slot})",ignoreHitPause=true},
            ignoreHitPause=false,pauseClock=new{pauseMoveTime=-1,superMoveTime=-1},
            condition=E("group","&&",Eq(E("numhelper","",N(31)),N(0)),value<0?E("unary","!",Root(slot)):Eq(Root(slot),N(0)))}},
        rootVariableSlots=new[]{$"var({slot})"},rootNativeIntegers=new{slots=new[]{slot},persistFrom},
        globalControllers=Array.Empty<object>(),commandGuards=new[]{new{commandId="tap",condition=N(0)}}, commandRoutes=Array.Empty<object>()});
    static SourceObjectPlan Bind(FightRoster roster,string left,string right)=>SourceObjectPlanLoader.Load(
        new(roster.Player1,left,"left"),new(roster.Player2,right,"right"))!.ForRoster(roster);
    static int Bank(BattleState s,int seat)=>s.SourceObjects!.RootVariables![seat]["var(59)"];
    static SourceObjectInstance[] Own(BattleState s,int seat)=>s.SourceObjects!.Instances.Where(i=>i.OwnerSeat==seat).ToArray();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ActualRoundBoundaryClearsDefaultButRetainsExplicitTail(int retained){
        var f=Fighter();var roster=new FightRoster(f,f);
        var plan=Bind(roster,Plan(retained==0?59:60,-1),Plan(retained==1?59:60,1));
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();var s=match.CurrentBattleState!;
        Assert.Equal(0,Bank(s,0));Assert.Equal(0,Bank(s,1));Assert.Empty(s.SourceObjects!.Instances);
        match.StepExact(1,FrameInput.Empty);s=match.CurrentBattleState!;
        Assert.Single(Own(s,0));Assert.Single(Own(s,1));Assert.Equal(0,Bank(s,0));
        match.StepExact(1,n=>new(n,InputBits.LightPunch,InputBits.LightPunch));s=match.CurrentBattleState!;
        Assert.Equal(-1,Bank(s,0));Assert.Equal(1,Bank(s,1));
        match.StepExact(2,FrameInput.Empty);s=match.CurrentBattleState!;
        Assert.Empty(s.SourceObjects!.Instances);Assert.Equal(-1,Bank(s,0));Assert.Equal(1,Bank(s,1));
        match.StepExact(56,FrameInput.Empty);Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();s=match.CurrentBattleState!;
        Assert.Equal(retained==0?-1:1,Bank(s,retained));Assert.Equal(0,Bank(s,1-retained));Assert.Empty(s.SourceObjects!.Instances);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,winnerRoundNumber:match.State.RoundNumber);
        match.StepExact(1,FrameInput.Empty);s=match.CurrentBattleState!;restored=sim.Step(restored,FrameInput.Empty(restored.Frame)).State;
        Assert.Empty(Own(s,retained));Assert.Single(Own(s,1-retained));Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
        match.RestartMatch();s=match.CurrentBattleState!;
        Assert.Equal(0,Bank(s,0));Assert.Equal(0,Bank(s,1));
    }
    [Fact]
    public void DirectBattleBirthUsesSameZeroAndNonzeroLatch(){
        var f=Fighter();var roster=new FightRoster(f,f);var plan=Bind(roster,Plan(),Plan());
        var sim=new BattleSimulation(roster,sourceObjects:plan);
        var s=sim.Step(BattleState.CreateDefault(),FrameInput.Empty(0)).State;
        Assert.Equal(0,Bank(s,0));Assert.Single(Own(s,0));
        s=sim.Step(s,new(s.Frame,InputBits.LightPunch,0)).State;Assert.Equal(-1,Bank(s,0));Assert.Equal(0,Bank(s,1));
        s=sim.Step(s,FrameInput.Empty(s.Frame)).State;Assert.Empty(Own(s,0));Assert.Equal(-1,Bank(s,0));Assert.Single(Own(s,1));
    }
    [Fact]
    public void LastTickSyncRetainsOnlyOwnedPersistentValueAcrossVerdict(){
        var f=Fighter();var roster=new FightRoster(f,f);
        var plan=Bind(roster,Plan(59,-1),Plan(60,1));
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan);
        match.StartMatch();match.StepExact(59,FrameInput.Empty);
        Assert.Equal(0,Bank(match.CurrentBattleState!,0));
        Assert.Single(Own(match.CurrentBattleState!,0));
        match.StepExact(1,n=>new(n,InputBits.LightPunch,InputBits.LightPunch));
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        Assert.Equal(-1,Bank(match.CurrentBattleState!,0));Assert.Equal(1,Bank(match.CurrentBattleState!,1));
        match.StartNextRound();Assert.Equal(-1,Bank(match.CurrentBattleState!,0));Assert.Equal(0,Bank(match.CurrentBattleState!,1));
        Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);
    }
    [Fact]
    public void ModifiedSeatCorpusCannotInheritOldLatchFromSameFighterId(){
        var f=Fighter();var roster=new FightRoster(f,f);
        var original=Bind(roster,Plan(59,-1),Plan(59,1));
        var changed=Bind(roster,Plan(59,1),Plan(59,1));
        bool switched=false;
        var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,
            sourceObjectsForRoster:_=>switched?changed:original);
        match.StartMatch();
        match.StepExact(1,FrameInput.Empty);
        match.StepExact(1,n=>new(n,InputBits.LightPunch,InputBits.LightPunch));
        match.StepExact(58,FrameInput.Empty);
        Assert.Equal(-1,Bank(match.CurrentBattleState!,0));Assert.Equal(1,Bank(match.CurrentBattleState!,1));
        switched=true;match.StartNextRound();var s=match.CurrentBattleState!;
        Assert.Equal(0,Bank(s,0));Assert.Equal(1,Bank(s,1));
        match.StepExact(1,FrameInput.Empty);s=match.CurrentBattleState!;
        Assert.Single(Own(s,0));Assert.Empty(Own(s,1));
    }
    [Theory]
    [InlineData("no-sync")]
    [InlineData("no-zero-guard")]
    [InlineData("extra-slot")]
    [InlineData("global-writer")]
    [InlineData("wrong-sync-slot")]
    public void RejectUnprovedNativeTailBank(string mutation){
        var row=JsonNode.Parse(Plan())!.AsObject();
        var rule=row["spawnRules"]![0]!.AsObject();
        switch(mutation){
            case "no-sync":rule.Remove("sync");break;
            case "no-zero-guard":rule["condition"]=JsonSerializer.SerializeToNode(Eq(E("numhelper","",N(31)),N(0)));break;
            case "extra-slot":row["rootNativeIntegers"]!["slots"]!.AsArray().Add(58);row["rootVariableSlots"]!.AsArray().Add("var(58)");break;
            case "global-writer":row["globalControllers"]!.AsArray().Add(JsonSerializer.SerializeToNode(new{order=0,kind="VarSet",slot="var(59)",condition=N(1),value=N(0),ignoreHitPause=false}));break;
            case "wrong-sync-slot":rule["sync"]!["rootSlot"]="var(58)";break;
        }
        var f=Fighter();var roster=new FightRoster(f,f);
        Assert.Throws<ArgumentException>(()=>Bind(roster,row.ToJsonString(),Plan()));
    }
}
