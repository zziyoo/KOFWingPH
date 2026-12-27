using System.Text.Json.Nodes;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class R19F31WinnerRootTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void TerminalAirHoldsSpriteButAdvancesRealElementClockUntilAuthoredExit(int winner,bool hold)
    {
        var (roster,plan)=Load(j=> {
            // Both branches have a real positive AIR prefix, then a terminal element.
            for(int i=0;i<2;i++){
                var root=j["winnerRootBranches"]![i]!;
                root["terminalHold"]=true;
                root["totalFrames"]=3;
                root["frameStarts"]=JsonNode.Parse("[0,2]");
                var site=j["spawnRules"]![i]!;
                site["winnerTick"]=5;
            }
        });
        var match=NewMatch(roster,plan,winner);
        var core=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
        var decoded=new SpriteTimeline([2,-1],0,loop:false);
        var authoritative=new List<int>();var spriteFrames=new List<int>();var births=new List<int>();
        BattleState? beforeHold=null, inHold=null;
        int snapshots=0;
        while(match.State.IsRoundLive){
            var before=match.CurrentBattleState!;
            InputBits input=before.Frame==0?InputBits.LightPunch:
                hold && before.RoundOutro.WinnerTick.HasValue?InputBits.LightKick:0;
            var sample=new FrameInput(before.Frame,winner==0?input:0,winner==1?input:0);
            match.StepExact(1,_=>sample);
            var next=match.CurrentBattleState!;
            void Compare(ref BattleState? checkpoint){
                if(checkpoint is null)return;
                checkpoint=core.Step(checkpoint,sample).State;
                Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(checkpoint));
                Assert.Equal(plan.WinnerRootPose(next),plan.WinnerRootPose(checkpoint));
                snapshots++;
            }
            Compare(ref beforeHold);Compare(ref inHold);
            if(plan.WinnerRootPose(next) is not {} pose)continue;
            Assert.Equal(winner,pose.Seat);
            Assert.Equal(hold?2111:2110,pose.Animation);
            int sourceTick=pose.AnimationTick;
            authoritative.Add(sourceTick);
            spriteFrames.Add(decoded.FrameAt(sourceTick));
            Assert.Equal(decoded.FrameAt(sourceTick)+1,pose.AnimElem);
            Assert.Equal(sourceTick<2?sourceTick:sourceTick-2,pose.ElementElapsed);
            if(sourceTick==1)beforeHold=BattleCheckpoint.Read(BattleCheckpoint.Write(next));
            if(sourceTick==4)inHold=BattleCheckpoint.Read(BattleCheckpoint.Write(next));
            if(sourceTick<2)Assert.Empty(next.SourceObjects!.Instances);
            else {
                var prop=Assert.Single(next.SourceObjects!.Instances);
                births.Add(prop.CreatedFrame);
                // Allocation runs on the input frame; presentation sees its newly committed result.
                if(sourceTick==2)Assert.Equal(before.Frame,prop.CreatedFrame);
                Assert.Equal(sourceTick-1,prop.StateTicks);
            }
        }
        Assert.Equal(Enumerable.Range(0,8),authoritative);
        Assert.Equal(new[]{0,0,1,1,1,1,1,1},spriteFrames);
        Assert.Single(births.Distinct());
        Assert.Equal(11,snapshots);
        Assert.Null(plan.WinnerRootPose(match.CurrentBattleState!));
        Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);
    }

    [Theory]
    [InlineData("no-prefix")]
    [InlineData("wrong-span")]
    [InlineData("misreported-window")]
    [InlineData("invalid-flag")]
    public void TerminalAirCannotLoseFirstTerminalSampleOrPretendAForwardFrameIsNegative(string defect)
    {
        var e=Assert.Throws<ArgumentException>(()=>Load(j=>{
            var root=j["winnerRootBranches"]![0]!;
            root["terminalHold"]=true;
            root["totalFrames"]=4;
            if(defect=="no-prefix"){
                root["frameStarts"]=JsonNode.Parse("[0]");
                root["totalFrames"]=1;
            }
            if(defect=="wrong-span")root["totalFrames"]=5;
            if(defect=="misreported-window"){
                root["totalFrames"]=10;
                root["frameStarts"]=JsonNode.Parse("[0,1,9]");
            }
            if(defect=="invalid-flag")root["terminalHold"]="true";
        }));
        Assert.Contains("winner root AIR",e.Message,StringComparison.OrdinalIgnoreCase);
    }
}
