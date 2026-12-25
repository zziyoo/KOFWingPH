using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19F59OwnedEffectCountTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Read=new(()=>Make("active")),Plain=new(()=>Make("unread")),OtherId=new(()=>Make("renumbered")),LocalRead=new(()=>Make("local-read-control"));
    private static SourceObjectPlanDocument Make(string variant)=>R19F55OpeningInputTests.Generate("input-preintro-config-global-bars-retained-count-"+variant);
    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void RootReadsPreviousInstanceCommitNotHelperOpponentOrRenderer(int seat,bool localReads){
        var active=localReads?LocalRead.Value:Read.Value;
        var a=seat==0?active:Plain.Value;var b=seat==1?active:Plain.Value;var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var state=new BattleState(0,[FighterState.Create(0,1000,-185,Facing.Right),FighterState.Create(1,1000,185,Facing.Left)],BattleState.CurrentStateVersion,roundTimerRemainingFrames:300);
        var op=sim.BuildTeamOpening(state,5,3);var observed=new HashSet<(int,int)>();
        bool independent=false,removed=false,reachedHelperOnly=false;
        for(int i=0;i<78;i++){
            var inputs=new InputBits[2];if(i==14)inputs[seat]=InputBits.LightPunch;if(i==26)inputs[1-seat]=InputBits.LightPunch;
            if(i==47)inputs[seat]=InputBits.HeavyPunch;
            var input=new FrameInput(state.Frame,inputs[0],inputs[1]);
            int Count(BattleState s,int n)=>s.SourceObjects?.Explods?.Instances.Count(e=>e.SourceId==58 && e.Owner.Seat==n && e.Owner.RootId==s.Fighter(n).Id && !e.Owner.HelperId.HasValue)??0;
            int prev=Count(state,seat);
            BattleState Advance(BattleState s)=>i<8?sim.SampleOpeningInput(s,input,op).State:sim.Step(s,input).State;
            var next=Advance(state);Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(Advance(BattleCheckpoint.Read(BattleCheckpoint.Write(state)))));
            var d=next.SourceObjects!;bool expected=i<8 || prev==1;
            Assert.Equal(expected?1:0,d.RootVariables![seat]["var(25)"]);
            Assert.Equal(i<8?1:0,d.RootVariables[1-seat]["var(25)"]);
            Assert.Equal(expected,d.BarAssertion is not null);
            if(i>=8){
                observed.Add((prev,Count(next,seat)));
                independent|=Count(next,1-seat)>0 && Count(next,seat)==0 && !expected;
                removed|=d.Explods?.Removals.Any(r=>r.Reason==SourceExplodExit.Explicit)==true;
                reachedHelperOnly|=Count(next,seat)==0 && d.Explods?.Instances.Any(e=>e.Owner.Seat==seat && e.Owner.HelperId.HasValue)==true;
            }
            state=next;
        }
        foreach(var edge in new[]{(0,1),(1,2),(2,1),(1,0),(0,0)})Assert.Contains(edge,observed);
        Assert.True(independent);Assert.True(removed);Assert.True(reachedHelperOnly);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void RealPopulationsAndRetainedBankRespectSeparateHitstopGates(int seat){
        var a=seat==0?Read.Value:Plain.Value;var b=seat==1?Read.Value:Plain.Value;var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var s=new BattleState(0,[FighterState.Create(0,1000,-185,Facing.Right),FighterState.Create(1,1000,185,Facing.Left)],BattleState.CurrentStateVersion,roundTimerRemainingFrames:300);
        var op=sim.BuildTeamOpening(s,5,3);var cases=new HashSet<(int,int)>();
        for(int t=0;t<35;t++){
            var input=new FrameInput(s.Frame,t==14 && seat==0?InputBits.LightPunch:0,t==14 && seat==1?InputBits.LightPunch:0);
            if(t>=9){
                int count=s.SourceObjects!.Explods?.Instances.Count(e=>e.SourceId==58 && e.Owner.Seat==seat && e.Owner.RootId==s.Fighter(seat).Id && !e.Owner.HelperId.HasValue)??0;
                int old=s.SourceObjects.RootVariables![seat]["var(25)"];
                if((old,count) is (0,1) or (1,2)){
                    var roots=s.Fighters.ToArray();roots[seat]=roots[seat] with {HitstopRemainingFrames=2};
                    var stopped=new BattleState(s.Frame,roots,s.StateVersion,s.Round,s.Projectiles,s.NextProjectileId,s.RoundTimerRemainingFrames,s.PendingThrow,s.ScriptedPause,s.ThrowLock,s.SuperPause,s.RoundOutro,s.SourceObjects);
                    // Same source-derived previous effect population and real writer program. Isolate only root hitstop eligibility.
                    Assert.Equal(1,plan.BeginGlobals(stopped,input)!.View.RootVariables![seat]["var(25)"]);
                    Assert.Equal(count==1?1:0,plan.BeginGlobals(s,input)!.View.RootVariables![seat]["var(25)"]);
                    cases.Add((old,count));
                }
            }
            s=t<8?sim.SampleOpeningInput(s,input,op).State:sim.Step(s,input).State;
        }
        Assert.Contains((0,1),cases);Assert.Contains((1,2),cases);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void ACompleteProducerCorpusOnTheOtherSeatCannotValidateThisFighter(int seat){
        var bad=new SourceObjectPlanDocument(OtherId.Value.Fighter,Read.Value.Json,"retained from a different action corpus");
        var a=seat==0?bad:Read.Value;var b=seat==1?bad:Read.Value;
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,b));
    }
    [Theory][InlineData("command")][InlineData("other-value")][InlineData("other-condition")][InlineData("global-spawn")]
    public void AProvedCountCannotAuthorizeExtraGlobalReadSites(string defect){
        var d=Read.Value;var j=JsonNode.Parse(d.Json)!;var rows=j["globalControllers"]!.AsArray();
        var active=rows.Single(x=>x!["ownedEffectSources"]!=null)!;
        var eq=active["condition"]!["args"]![1]!.DeepClone();
        if(defect=="command")j["commandGuards"]![0]!["condition"]=eq;
        if(defect=="other-value"){var unknown=eq["args"]![0]!.DeepClone();unknown["args"]![0]!["value"]="999";rows.Single(x=>(string?)x!["slot"]=="var(30)")!["value"]=unknown;}
        if(defect=="other-condition")rows.Single(x=>(string?)x!["slot"]=="var(30)")!["condition"]=eq;
        if(defect=="global-spawn")j["spawnRules"]!.AsArray().First(x=>x!["condition"]!=null)!["condition"]=eq;
        var bad=new SourceObjectPlanDocument(d.Fighter,j.ToJsonString(),defect);
        for(int seat=0;seat<2;seat++){
            var a=seat==0?bad:Read.Value;var b=seat==1?bad:Read.Value;
            Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,b));
        }
    }
    [Theory][InlineData("drop")][InlineData("partial")][InlineData("wrongstate")][InlineData("wrongsite")][InlineData("wronganim")]
    [InlineData("duplicate")][InlineData("reordered")][InlineData("foreign")][InlineData("threshold")][InlineData("plain")][InlineData("otherwriter")]
    public void AGlobalCountCannotBorrowAnUnboundEmitterIndex(string defect){
        var d=Read.Value;var json=JsonNode.Parse(d.Json)!;var writes=json["globalControllers"]!.AsArray();
        var set=writes.Single(w=>(string?)w!["slot"]=="var(25)" && (string?)w["value"]!["value"]=="1")!;
        var producers=set["ownedEffectSources"]!.AsArray();
        if(defect=="drop")set.AsObject().Remove("ownedEffectSources");
        if(defect=="partial")producers.RemoveAt(0);
        if(defect=="duplicate")producers.Add(producers[0]!.DeepClone());
        if(defect=="reordered"){var first=producers[0]!.DeepClone();producers.RemoveAt(0);producers.Add(first);}
        if(defect=="wrongstate")producers[0]!["state"]=701;
        if(defect=="wrongsite")producers[0]!["controller"]=31;
        if(defect=="wronganim")producers[0]!["animation"]=777;
        if(defect=="foreign")set["condition"]!["args"]![1]!["args"]![0]!["args"]![0]!["value"]="99";
        if(defect=="threshold")set["condition"]!["args"]![1]!["args"]![1]!["value"]="2";
        if(defect=="plain")set["condition"]=set["condition"]!["args"]![0]!.DeepClone();
        if(defect=="otherwriter")writes.First(w=>w!=set)!["ownedEffectSources"]=producers.DeepClone();
        var bad=new SourceObjectPlanDocument(d.Fighter,json.ToJsonString(),defect);
        for(int seat=0;seat<2;seat++){
            var a=seat==0?bad:Plain.Value;var b=seat==1?bad:Plain.Value;
            Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,b));
        }
    }
}
