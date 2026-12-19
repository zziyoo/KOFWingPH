using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class R19F31WinnerRootTests
{
    private static (FightRoster,SourceObjectPlan) Load(Action<JsonObject>? edit=null)
    {
        FighterDefinition Fighter(string id)=>new(id,[new CommandDefinition("hit",[],InputBits.LightPunch)],
            [new MoveDefinition("jab","hit",1,1,6,attacks:[new AttackDefinition(FixedPoint.FromInt(32),FixedPoint.FromInt(25),
                FixedPoint.FromInt(25),FixedPoint.FromInt(25),0,0,AttackHeight.Mid,20,8,4)])],MovementDefinition.CreateDefault());
        SourceObjectPlanDocument Side(FighterDefinition f)
        {
            string[] names=["default","other"];
            var defs=names.Select((id,i)=>new {id,sourceId=85+i,totalFrames=2,
                program=JsonDocument.Parse(R19F7GlobalCreationTests.Neutral(85+i).ToJson()).RootElement.Clone(),
                presentation=true,lifetime="WinnerUntilRoundEnd",headerAxes=new {type="S",moveType="I",physics="N"}});
            var roots=names.Select((branch,i)=>new {branch,sourceState=117+i,animation=2110+i,
                totalFrames=5,frameStarts=new[]{0,1+i,3}});
            var sites=names.Select((id,i)=>new {phase="WinnerOutro",targetDefinitionId=id,winnerTick=4+i,
                winnerAnimElem=2,winnerDuration=11,winnerBranch=id,
                space=new {basis="Parent",x=8,y=-9},pauseClock=new {pauseMoveTime=0,superMoveTime=0}});
            var root=JsonSerializer.SerializeToNode(new {schemaVersion=2,fighterId=f.FighterId,definitions=defs,
                spawnRules=sites,commandRoutes=Array.Empty<object>(),winnerRootBranches=roots,
                winnerSelector=new {finishKinds=new[]{"Knockout"},inputOpenTick=1,decisionTick=2,initialBranch="default",
                    rows=new[]{new {branch="other",button="B",input="Hold",command="hold_a"}}}})!.AsObject();
            edit?.Invoke(root);
            return new(f,root.ToJsonString(),"winner AIR test");
        }
        var r=new FightRoster(Fighter("first"),Fighter("second"));
        return (r,SourceObjectPlanLoader.Load(Side(r.Player1),Side(r.Player2))!.ForRoster(r));
    }

    private static MatchSession NewMatch(FightRoster roster,SourceObjectPlan plan,int winner)
    {
        var m=new MatchSession(new MatchRules(),(_,_)=>roster,_=>new BattleState(0,[
            FighterState.Create(0,100,-24,Facing.Right) with {Health=winner==0?100:10},
            FighterState.Create(1,100,24,Facing.Left) with {Health=winner==1?100:10}],30),
            roundEndOutro:true,sourceObjectsForRoster:_=>plan);
        m.StartMatch();return m;
    }

    [Theory]
    [InlineData(0,false)]
    [InlineData(1,true)]
    public void ActualWinnerRootAirAndChildObserveTheSameCommittedElementBoundary(int winner,bool held)
    {
        var (roster,plan)=Load();
        var m=NewMatch(roster,plan,winner);
        var s=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
        var ticks=new List<int>();int matches=0;BattleState? resumed=null;
        while(m.State.IsRoundLive){
            var b=m.CurrentBattleState!;
            InputBits own=b.Frame==0?InputBits.LightPunch:
                b.RoundOutro.WinnerTick.HasValue && held?InputBits.LightKick:0;
            var sample=new FrameInput(b.Frame,winner==0?own:0,winner==1?own:0);
            m.StepExact(1,_=>sample);
            var after=m.CurrentBattleState!;
            var pose=plan.WinnerRootPose(after);
            if(after.RoundOutro.WinnerTick is not int step || step<4){Assert.Null(pose);continue;}
            Assert.NotNull(pose);
            var shown=pose.Value;
            Assert.Equal(winner,shown.Seat);
            Assert.Equal(held?118:117,shown.SourceState);
            Assert.Equal(held?2111:2110,shown.Animation);
            Assert.Equal(after.Fighter(winner).Facing,shown.Facing);
            int age=shown.AnimationTick;
            ticks.Add(age);
            int first=held?2:1;
            if(step==4)resumed=BattleCheckpoint.Read(BattleCheckpoint.Write(after));
            else{
                resumed=s.Step(resumed!,sample).State;
                Assert.Equal(BattleCheckpoint.Write(after),BattleCheckpoint.Write(resumed));
                Assert.Equal(pose,plan.WinnerRootPose(resumed));matches++;
            }
            if(step<4+first)Assert.Empty(after.SourceObjects!.Instances);
            else {
                Assert.Equal(held?86:85,Assert.Single(after.SourceObjects!.Instances).SourceId);
                if(step==4+first){
                    Assert.Equal(first,age);Assert.Equal(2,shown.AnimElem);
                }
            }
        }
        Assert.Equal(new[]{0,1,2,3,4,4,4,4},ticks);
        Assert.Equal(7,matches);
        Assert.Null(plan.WinnerRootPose(m.CurrentBattleState!));
    }

    [Theory]
    [InlineData("absolute-tick")]
    [InlineData("unclosed-branch")]
    [InlineData("invalid-element")]
    [InlineData("interval")]
    [InlineData("too-long")]
    [InlineData("named-timeout")]
    [InlineData("alias-remap")]
    [InlineData("open-too-early")]
    public void WinnerAirProgramCannotBeHandTimedOrAttachedToAnUnprovedDomain(string defect)
    {
        var e=Assert.Throws<ArgumentException>(()=>Load(j=>{
            if(defect=="absolute-tick")j["spawnRules"]![0]!["winnerTick"]=5;
            if(defect=="unclosed-branch")j["winnerRootBranches"]!.AsArray().RemoveAt(1);
            if(defect=="invalid-element")j["spawnRules"]![0]!["winnerAnimElem"]=4;
            if(defect=="interval")j["winnerRootBranches"]![0]!["frameStarts"]=JsonNode.Parse("[0,2,2]");
            if(defect=="too-long")j["winnerRootBranches"]![0]!["totalFrames"]=10;
            if(defect=="named-timeout")j["winnerSelector"]!["finishKinds"]=new JsonArray("Knockout","TimeOver");
            if(defect=="alias-remap")j["winnerSelector"]!["rows"]!.AsArray().Add(JsonNode.Parse(
                """{"branch":"default","button":"A","input":"Hold","command":"hold_a"}"""));
            if(defect=="open-too-early")j["winnerSelector"]!["inputOpenTick"]=0;
        }));
        Assert.Contains(defect is "named-timeout" or "alias-remap" or "open-too-early"?"named winner CMD":"winner root AIR",
            e.Message,StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DottedNamedHoldMatchesTheSourceImporterContract()
    {
        var (roster,plan)=Load(j=>j["winnerSelector"]!["rows"]![0]!["command"]="hold.a");
        Assert.True(plan.HasWinnerRootPresentation);
        var m=NewMatch(roster,plan,0);
        Assert.True(m.State.IsRoundLive);
    }

    [Fact]
    public void NamedWinnerCommandRefusesAnUnprovedFrozenSamplerInsteadOfSynthesizingInput()
    {
        var (roster,plan)=Load();
        var m=NewMatch(roster,plan,0);
        while(m.CurrentBattleState!.RoundOutro.WinnerTick!=1)m.StepExact(1,f=>new FrameInput(f,
            f==0?InputBits.LightPunch:InputBits.None,0));
        var live=m.CurrentBattleState!;
        var simulatedPause=new BattleState(live.Frame,live.Fighters,live.StateVersion,live.Round,
            live.Projectiles,live.NextProjectileId,live.RoundTimerRemainingFrames,
            scriptedPause:new(1,0,true),roundOutro:live.RoundOutro,sourceObjects:live.SourceObjects);
        var replay=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
        Assert.Contains("named winner CMD",Assert.Throws<ArgumentException>(()=>replay.Step(simulatedPause,
            new FrameInput(live.Frame,InputBits.LightKick,0))).Message,StringComparison.OrdinalIgnoreCase);
    }
}
