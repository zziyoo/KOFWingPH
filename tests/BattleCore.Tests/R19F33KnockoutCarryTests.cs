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

public sealed partial class R19F31WinnerRootTests
{
    private static object CarryExpr(string kind,string value,params object[] args)=>new{kind,value,args};
    private static object CarryNumber(int n)=>CarryExpr("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    private static JsonNode CarryPlanRow(bool expires=true)
    {
        object C(string kind,object condition,string? slot=null,object? value=null)=>new {
            kind,condition,persistent=1,ignoreHitPause=false,values=slot is null?new Dictionary<string,object?>():
                new Dictionary<string,object?>{[slot]=value}};
        object P(int state,object[] controllers)=>new { format=1,state,animation=state,frameStarts=new[]{0},
            initialMoveType="I",initialStateType="S",initialVariables=new Dictionary<string,int>{{"var(4)",0}},
            attackOwners=Array.Empty<int>(),controllers };
        var time=CarryExpr("symbol","time");
        var entry=P(750,[C("varadd",CarryExpr("binary","<",time,CarryNumber(6)),"var(4)",CarryNumber(1)),
            C("changestate",CarryExpr("symbol","winko"),"target",CarryNumber(751))]);
        var exit=CarryExpr("binary","=",time,CarryNumber(expires?19:300));
        var body=P(751,[C("varadd",CarryExpr("binary","=",time,CarryNumber(0)),"var(4)",CarryNumber(20)),C("terminal",exit)]);
        var header=new {type="S",moveType="I",physics="N"};
        return JsonSerializer.SerializeToNode(new {id="old-watch",sourceId=87,totalFrames=1,program=entry,
            headerAxes=header,lifetime="Persistent",states=new[]{new {totalFrames=1,program=body,headerAxes=header}}})!;
    }
    private static void WithCarry(JsonObject doc,bool expires=true,int delayedUntil=0)
    {
        doc["winnerWaitFor"]=new JsonObject { ["sourceId"]=87 };
        doc["definitions"]!.AsArray().Add(CarryPlanRow(expires));
        var guard=CarryExpr("group","&&",CarryExpr("binary",">=",CarryExpr("symbol","gametime"),CarryNumber(delayedUntil)),
            CarryExpr("unary","!",CarryExpr("numhelper","",CarryNumber(87))));
        doc["spawnRules"]!.AsArray().Add(JsonSerializer.SerializeToNode(new {phase="GlobalTick",
            targetDefinitionId="old-watch",condition=guard,ignoreHitPause=false,
            pauseClock=new {pauseMoveTime=0,superMoveTime=0}}));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void GenuineKnockoutPreservesOnlyThePreviouslyCreatedWinnerHelperAndWaitsForItsActualRetirement(int winner)
    {
        var (r,plan)=Load(j=>WithCarry(j));var m=NewMatch(r,plan,winner);
        var sim=new BattleSimulation(r,playRoundEndOutro:true,sourceObjects:plan);
        SourceObjectInstance? owned=null;int destroyed=-1,selection=-1,settled=-1;
        int completed=0;BattleState? replay=null;
        while(m.State.IsRoundLive){
            var before=m.CurrentBattleState!;
            InputBits press=before.Frame==5?InputBits.LightPunch:before.RoundOutro.IsActive?InputBits.LightKick:0;
            var sample=new FrameInput(before.Frame,winner==0?press:0,winner==1?press:0);
            m.StepExact(1,_=>sample);
            var after=m.CurrentBattleState!;
            if(replay is not null){replay=sim.Step(replay,sample).State;
                Assert.Equal(BattleCheckpoint.Write(after),BattleCheckpoint.Write(replay));}
            if(!after.RoundOutro.IsActive) {
                if(after.Round.IsFinished){settled=after.Frame;Assert.Empty(after.SourceObjects!.Instances);}
                else {
                    var living=after.SourceObjects!.Instances;
                    Assert.Equal(2,living.Count);
                    owned=living.Single(x=>x.OwnerSeat==winner);
                    Assert.Equal(750,owned.StateNumber);
                }
            } else if(after.RoundOutro.WinnerTick is null){
                var live=after.SourceObjects!.Instances;
                Assert.Null(plan.WinnerRootPose(after));
                if(live.Count==0){destroyed=after.Frame;continue;}
                var item=Assert.Single(live);
                Assert.NotNull(owned);
                Assert.Equal(owned.InstanceId,item.InstanceId);
                Assert.Equal(owned.CreatedFrame,item.CreatedFrame);
                Assert.Equal(winner,item.OwnerSeat);
                if(item.StateNumber==751){
                    Assert.Equal(owned.Execution.Variables["var(4)"]+20,item.Execution.Variables["var(4)"]);
                    Assert.Equal(++completed,item.StateTicks);
                }
                if(replay is null)replay=BattleCheckpoint.Read(BattleCheckpoint.Write(after));
            } else if(after.RoundOutro.WinnerTick==0)selection=after.Frame;
        }
        Assert.Equal(19,completed);
        Assert.True(destroyed>0);
        Assert.Equal(destroyed+1,selection);
        Assert.Equal(selection+12,settled);
        m.StartNextRound();
        Assert.Null(m.CurrentBattleState!.SourceObjects);
    }

    [Theory]
    [InlineData("absent")]
    [InlineData("hard-deadline")]
    [InlineData("timeout")]
    [InlineData("double-ko")]
    public void NoSyntheticWinnerHelperOrScoreWhenMissingOrOutsideSupportedKo(string scenario)
    {
        var (r,plan)=Load(j=>WithCarry(j,expires:scenario!="hard-deadline",delayedUntil:scenario=="absent"?1000:0));
        bool timed=scenario=="timeout",doubleKo=scenario=="double-ko";
        var m=new MatchSession(new MatchRules(),(_,_)=>r,_=>new BattleState(0,[
            FighterState.Create(0,100,-24,Facing.Right) with {Health=doubleKo?10:100},
            FighterState.Create(1,100,24,Facing.Left) with {Health=10}],30,roundTimerRemainingFrames:timed?8:null),
            roundEndOutro:true,sourceObjectsForRoster:_=>plan);
        m.StartMatch();int started=-1;bool selected=false;
        for(int i=0;m.State.IsRoundLive && i<260;i++){
            m.StepExact(1,t=>new FrameInput(t,!timed&&i==5?InputBits.LightPunch:0,doubleKo&&i==5?InputBits.LightPunch:0));
            var s=m.CurrentBattleState!;
            if(!s.RoundOutro.IsActive)continue;
            started=s.RoundOutro.StartFrame;
            if(s.RoundOutro.WinnerTick.HasValue)selected=true;
            if(scenario=="absent"||doubleKo)Assert.DoesNotContain(s.SourceObjects?.Instances??[],x=>x.SourceId==87);
        }
        var ended=m.CurrentBattleState!;
        Assert.False(m.State.IsRoundLive);
        Assert.Empty(ended.SourceObjects!.Instances);
        Assert.Equal(scenario=="absent",selected);
        Assert.Equal(timed?RoundEndReason.TimeOver:doubleKo?RoundEndReason.DoubleKO:RoundEndReason.Knockout,ended.Round.Reason);
        if(scenario=="hard-deadline")Assert.Equal(241,ended.Frame-started);
    }

    [Fact]
    public void CheckpointCannotUsePostKoReleaseStateBeforeTheActualVerdict()
    {
        var (r,plan)=Load(j=>WithCarry(j));
        var sim=new BattleSimulation(r,playRoundEndOutro:true,sourceObjects:plan);
        var m=NewMatch(r,plan,0);
        m.StepExact(3,t=>new FrameInput(t,0,0));
        var live=m.CurrentBattleState!;
        Assert.False(live.RoundOutro.IsActive);
        var scope=live.SourceObjects!;
        var list=scope.Instances.ToArray();
        var prior=list[0];
        // Legal frame/instance/header shape, but the root has not won yet.
        list[0]=prior with { StateNumber=751,StateTicks=1,Execution=new SourceActionState(
            null,live.Frame-1,prior.Execution.Variables,[-1,-1],-1,"I","S") };
        var forged=new SourceObjectsState(scope.PlanFingerprint,scope.NextInstanceId,list,
            scope.InputModel,scope.CombatModel,scope.RootVariables,scope.PauseClockModel,
            scope.SpaceModel,scope.MachineModel,scope.FloatMotionModel);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(new BattleState(live.Frame,live.Fighters,
            live.StateVersion,live.Round,sourceObjects:forged)));
        Assert.Contains("KO",Assert.Throws<ArgumentException>(()=>sim.Step(restored,new FrameInput(live.Frame,0,0))).Message);
    }

    [Theory]
    [InlineData("or-gate")]
    [InlineData("no-global-origin")]
    [InlineData("non-ko")]
    [InlineData("unbound-winko")]
    [InlineData("unclosed-helper")]
    [InlineData("wildcard-source-id")]
    public void RetainedKoHelperCannotRunFromAnUnprovedCreationOrResult(string defect)
    {
        var e=Assert.Throws<ArgumentException>(()=>Load(j=>{
            WithCarry(j);
            if(defect=="or-gate")j["spawnRules"]!.AsArray()[2]!["condition"]!["value"]="||";
            if(defect=="no-global-origin"){
                var site=j["spawnRules"]!.AsArray()[2]!.AsObject();site["phase"]="RoundStart";
                site.Remove("condition");site.Remove("ignoreHitPause");
            }
            if(defect=="non-ko")j["winnerSelector"]!["finishKinds"]=new JsonArray("Knockout","TimeOver");
            if(defect=="unbound-winko")j.Remove("winnerWaitFor");
            if(defect=="unclosed-helper")j["winnerWaitFor"]!["sourceId"]=789;
            if(defect=="wildcard-source-id") {
                j["winnerWaitFor"]!["sourceId"]=0;j["definitions"]!.AsArray()[2]!["sourceId"]=0;
                j["spawnRules"]!.AsArray()[2]!["condition"]!["args"]![1]!["args"]![0]!["args"]![0]!["value"]="0";
            }
        }));
        Assert.Contains("KO",e.Message,StringComparison.OrdinalIgnoreCase);
    }
}
