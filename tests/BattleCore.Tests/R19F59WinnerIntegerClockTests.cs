using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19F59WinnerIntegerClockTests {
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string,string> FighterJson=new();
    private static readonly Lazy<SourceObjectPlanDocument> Active=new(()=>Make("active")),Plain=new(()=>Make("control")),Long=new(()=>Make("long")),ShortEffect=new(()=>Make("short-effect")),Renumbered=new(()=>Make("renumbered")),Cross=new(()=>Make("cross-seat")),PostSite=new(()=>Make("postsite"));
    private static SourceObjectPlanDocument Make(string name){
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dir=Path.Combine(root,"build/validation/f59winner",Guid.NewGuid().ToString("N"));
        var spec=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var s in new[]{"tools/R19F/winner_clock_writes_acceptance.py","--out",dir,"--variant",name})spec.ArgumentList.Add(s);
        using var proc=Process.Start(spec)!;var so=proc.StandardOutput.ReadToEndAsync();var se=proc.StandardError.ReadToEndAsync();
        Assert.True(proc.WaitForExit(120000));Assert.True(proc.ExitCode==0,so.Result+se.Result);
        var output=Path.Combine(dir,"generated"); string Read(string p)=>File.ReadAllText(Path.Combine(output,p));
        FighterJson[name]=Read("fighter.json");
        return new(FighterDataLoader.LoadDocument(FighterJson[name],"authored winner root").Definition,Read("source-object-plan.json"),name);
    }
    [Theory][InlineData(0,false,false)][InlineData(1,false,false)][InlineData(0,true,false)][InlineData(1,true,false)]
    [InlineData(0,false,true)][InlineData(1,false,true)]
    [InlineData(0,false,false,true)][InlineData(1,false,false,true)]
    [InlineData(0,true,false,false,true)][InlineData(1,true,false,false,true)]
    [InlineData(0,false,false,false,false,true)][InlineData(1,false,false,false,false,true)]
    [InlineData(0,false,false,false,false,false,true)][InlineData(1,false,false,false,false,false,true)]
    [InlineData(0,false,false,false,false,false,false,true)][InlineData(1,false,false,false,false,false,false,true)]
    public void OfficialVerdictSelectedRootAndLocalTicksDecideWrites(int w,bool ko,bool alternate,bool longClock=false,bool shortEffect=false,bool renumber=false,bool cross=false,bool postSite=false){
        var authored=longClock?Long.Value:shortEffect?ShortEffect.Value:renumber?Renumbered.Value:cross?Cross.Value:postSite?PostSite.Value:Active.Value;
        var a=w==0?authored:longClock?Long.Value:Plain.Value;var b=w==1?authored:longClock?Long.Value:Plain.Value;var r=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(r);
        var sim=new BattleSimulation(r,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:plan,
            sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var f0=FighterState.Create(0,1000,-24,Facing.Right) with{Health=w==0?1000:ko?1:600};
        var f1=FighterState.Create(1,1000,24,Facing.Left) with{Health=w==1?1000:ko?1:600};
        var s=new BattleState(0,[f0,f1],BattleState.CurrentStateVersion,roundTimerRemainingFrames:ko?400:16);
        var opening=sim.BuildTeamOpening(s,5,3);var seen=new List<int>();bool hadWindow=false,afterWindow=false,isolatedKo=false;
        for(int i=0;i<530&&!s.Round.IsFinished;i++){
            InputBits own=ko&&i==14?InputBits.LightPunch:alternate&&s.RoundOutro.WinnerTick is int wt&&wt==2?InputBits.LightKick:0;
            var sample=new FrameInput(s.Frame,w==0?own:0,w==1?own:0);
            BattleState Step(BattleState p)=>i<8?sim.SampleOpeningInput(p,sample,opening).State:sim.Step(p,sample).State;
            var next=Step(s);if(s.RoundOutro.IsActive)Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)))));
            if(plan.WinnerRootPose(next) is {} pose){
                Assert.Equal(w,pose.Seat);int t=next.RoundOutro.WinnerTick!.Value-4;
                int lo=longClock?100:2,hi=longClock?189:4;
                bool on=!ko&&!alternate&&t>=lo&&t<=hi;
                if(longClock&&t>=100)Assert.True(pose.AnimationTick<t);
                Assert.Equal(ko?RoundEndReason.Knockout:RoundEndReason.TimeOver,next.RoundOutro.Reason);
                Assert.Equal(alternate?742:renumber?753:cross?17:740,pose.SourceState);
                int previousCount=s.SourceObjects!.Explods?.Instances.Count(e=>e.Owner.Seat==w&&e.Owner.RootId==s.Fighter(w).Id&&e.Owner.HelperId==null&&e.SourceId==58)??0;
                if(ko&&t>=lo&&t<=hi&&previousCount!=1)isolatedKo=true;
                Assert.Equal(on||previousCount==1?1:0,next.SourceObjects!.RootVariables![w][renumber?"var(26)":"var(25)"]);
                Assert.Equal(0,next.SourceObjects.RootVariables[1-w]["var(25)"]);
                if(on)hadWindow=true;if(t>hi)afterWindow=true;seen.Add(t);
            }
            s=next;
        }
        if(shortEffect)Assert.True(isolatedKo);
        Assert.True(s.Round.IsFinished);Assert.True(afterWindow);Assert.Equal(!ko&&!alternate,hadWindow);
        if(longClock)foreach(var t in new[]{99,100,140,189,190})Assert.Contains(t,seen);
        Assert.Contains(0,seen);Assert.Contains(2,seen);Assert.Contains(4,seen);Assert.Contains(5,seen);
    }
    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void SettledRootMinusTwoIsIndependentOfAnyLocalWinnerWrite(int loser,bool neitherHasLocal){
        var win=neitherHasLocal?Plain.Value:Active.Value;var a=loser==0?Plain.Value:win;var b=loser==1?Plain.Value:win;
        var r=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(r);
        foreach(var timer in Enumerable.Range(10,5)){
            var sim=new BattleSimulation(r,new StageDefinition(-640,640,0,1),playRoundEndOutro:true,sourceObjects:plan,
                sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
            var s=new BattleState(0,[FighterState.Create(0,1000,-90,Facing.Right) with{Health=loser==0?600:1000},
                FighterState.Create(1,1000,90,Facing.Left) with{Health=loser==1?600:1000}],BattleState.CurrentStateVersion,roundTimerRemainingFrames:timer);
            var opening=sim.BuildTeamOpening(s,5,3);int seen=0,one=0;
            for(int i=0;i<180&&!s.Round.IsFinished;i++){
                int count=s.SourceObjects?.Explods?.Instances.Count(e=>e.SourceId==58&&e.Owner.Seat==loser&&e.Owner.RootId==s.Fighter(loser).Id&&e.Owner.HelperId==null)??0;
                var bits=i==14?InputBits.LightPunch:0;var input=new FrameInput(s.Frame,loser==0?bits:0,loser==1?bits:0);
                var n=i<8?sim.SampleOpeningInput(s,input,opening).State:sim.Step(s,input).State;
                if(s.RoundOutro.IsActive&&!n.Round.IsFinished){
                    Assert.Equal(count==1?1:0,n.SourceObjects!.RootVariables![loser]["var(25)"]);seen++;if(count==1)one++;
                }
                s=n;
            }
            Assert.True(s.Round.IsFinished);Assert.True(seen>0&&one>0);Assert.Equal(RoundEndReason.TimeOver,s.Round.Reason);
        }
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void RejectMisboundActualWinnerOwners(int seat){
        var src=Active.Value;var other=Plain.Value;
        foreach(int target in new[]{17,410,411,732,731,0,987654}){
            var data=JsonNode.Parse(src.Json)!.AsObject();
            var root=data["winnerRootBranches"]!.AsArray().Select(n=>n!.AsObject()).Single(n=>n["timeWinIntegerWrites"]!=null);
            root["sourceState"]=target;var changed=src with{Json=data.ToJsonString()};
            var a=seat==0?changed:other;var b=seat==1?changed:other;
            Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,b)!.ForRoster(new FightRoster(a.Fighter,b.Fighter)));
        }
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void BothDocumentsMustDescribeTheSameActualSourceActor(int seat){
        var src=Active.Value;var control=Plain.Value;
        foreach(string variant in new[]{"missing-origin","missing-endpoint","anchor","terminal","write-removed","forwarded-window","bad-end","control-substitution","both-neutral","both-helper","both-action"}){
            var actor=JsonNode.Parse(FighterJson["active"])!.AsObject();var side=JsonNode.Parse(src.Json)!.AsObject();
            var ev=actor["winnerClockSource"]!.AsObject();var ends=side["winnerClockEndpoints"]!.AsObject();
            var branch=ev["branches"]!.AsArray().Select(x=>x!.AsObject()).Single(x=>x["writes"]!.AsArray().Count!=0);
            var step=side["winnerRootBranches"]!.AsArray().Select(x=>x!.AsObject()).Single(x=>x["timeWinIntegerWrites"]!=null);
            switch(variant){
                case "missing-origin":actor.Remove("winnerClockSource");break;
                case "missing-endpoint":side.Remove("winnerClockEndpoints");break;
                case "anchor":ends["anchor"]=9876;break;
                case "terminal":ends["terminal"]=9876;break;
                case "write-removed":branch["writes"]!.AsArray().Clear();break;
                case "forwarded-window":branch["writes"]![0]!["first"]=1;break;
                case "bad-end":ev["terminal"]=ev["anchor"]!.DeepClone();break;
                case "control-substitution":actor=JsonNode.Parse(FighterJson["control"])!.AsObject();break;
                default:int n=variant=="both-neutral"?17:variant=="both-helper"?732:410;branch["state"]=n;step["sourceState"]=n;break;
            }
            var error=Record.Exception(()=>{
                var changed=src with{Fighter=FighterDataLoader.LoadDocument(actor.ToJsonString(),"test actor").Definition,Json=side.ToJsonString()};
                var a=seat==0?changed:control;var b=seat==1?changed:control;
                return SourceObjectPlanLoader.Load(a,b)!.ForRoster(new(a.Fighter,b.Fighter));
            });
            Assert.True(error is ArgumentException or FighterDataException or InvalidDataException,variant+": "+error);
        }
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void TypedReadersRejectUnboundWinnerWritesBeforeBattle(int seat){
        var original=Active.Value;var control=Plain.Value;
        foreach(string mutation in new[]{"unretained","wrong-slot","negative-start","reversed","beyond","wrong-value","wrong-site","duplicate","empty","negative-site","no-timeout","orphan-branch","unknown-field"}){
            var packet=JsonNode.Parse(original.Json)!.AsObject();
            var root=packet["winnerRootBranches"]!.AsArray().Select(n=>n!.AsObject()).Single(n=>n["timeWinIntegerWrites"] is not null);
            var list=root["timeWinIntegerWrites"]!.AsArray();var row=list[0]!.AsObject();
            switch(mutation){
                case "unretained":packet["rootNativeIntegers"]!["persistFrom"]=26;break;
                case "wrong-slot":row["slot"]=31;break;
                case "negative-start":row["first"]=-1;break;
                case "reversed":row["last"]=0;break;
                case "beyond":row["last"]=50;break;
                case "wrong-value":row["value"]=0;break;
                case "wrong-site":row["controller"]=5;break;
                case "duplicate":list.Add(row.DeepClone());break;
                case "empty":list.Clear();break;
                case "negative-site":row["controller"]=-1;break;
                case "no-timeout":packet["winnerSelector"]!["finishKinds"]=new JsonArray("Knockout");break;
                case "orphan-branch":root["branch"]="borrowed";break;
                case "unknown-field":row["other"]=-1;break;
            }
            var changed=original with{Json=packet.ToJsonString()};
            var a=seat==0?changed:control;var b=seat==1?changed:control;
            var failure=Record.Exception(()=>SourceObjectPlanLoader.Load(a,b)!.ForRoster(new(a.Fighter,b.Fighter)));
            Assert.True(failure is ArgumentException or System.Text.Json.JsonException or InvalidDataException,mutation+": invalid typed corpus should refuse: "+failure);
        }
    }

}
