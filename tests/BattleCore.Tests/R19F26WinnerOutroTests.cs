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

public sealed class R19F26WinnerOutroTests
{
    static (FightRoster roster,SourceObjectPlan plan) Build(int recovery=6,int tick=2,int duration=10,bool reuse=false,
        Action<JsonObject>? edit=null)
    {
        FighterDefinition Fighter(string id)=>new(id,[new CommandDefinition("strike",[],InputBits.LightPunch)],
            [new MoveDefinition("jab","strike",1,1,recovery,attacks:[
                new AttackDefinition(FixedPoint.FromInt(32),FixedPoint.FromInt(25),FixedPoint.FromInt(25),
                    FixedPoint.FromInt(25),0,0,AttackHeight.Mid,20,8,4)])],MovementDefinition.CreateDefault());
        SourceObjectPlanDocument Side(FighterDefinition f)
        {
            object Definition(string id,int sourceId,int lifetime,bool visual)=>new {id,sourceId,totalFrames=lifetime,
                program=JsonDocument.Parse(R19F7GlobalCreationTests.Neutral(sourceId,lifetime).ToJson()).RootElement.Clone(),presentation=visual};
            var rule=new {phase="WinnerOutro",targetDefinitionId="victory",winnerTick=tick,winnerDuration=duration,
                space=new {basis="Parent",x=12,y=-9},pauseClock=new {pauseMoveTime=0,superMoveTime=0}};
            var battle=new {phase="RoundStart",targetDefinitionId=reuse?"victory":"battle",
                space=new {basis="Parent",x=0,y=0},pauseClock=new {pauseMoveTime=0,superMoveTime=0}};
            string json=JsonSerializer.Serialize(new {schemaVersion=2,fighterId=f.FighterId,
                definitions=new[]{Definition("victory",71,5,true),Definition("battle",72,200,false)},
                spawnRules=new object[]{battle,rule},commandRoutes=Array.Empty<object>()});
            if(edit is not null){var root=JsonNode.Parse(json)!.AsObject();edit(root);json=root.ToJsonString();}
            return new(f,json,"winner authored contract");
        }
        var a=Fighter("first");var b=Fighter("second");
        var roster=new FightRoster(a,b);
        return(roster,SourceObjectPlanLoader.Load(Side(a),Side(b))!.ForRoster(roster));
    }

    static MatchSession Match(FightRoster roster,SourceObjectPlan? plan,int? winner,bool enableOutro=true,int targetWins=2,Action<MatchEvent>? observe=null)
    {
        var m=new MatchSession(new MatchRules(targetWins),(_,_)=>roster,_=>new BattleState(0,[
            FighterState.Create(0,100,-24,Facing.Right) with {Health=winner==0?100:10},
            FighterState.Create(1,100,24,Facing.Left) with {Health=winner==1?100:10}],30),
            eventsCommitted:observe,roundEndOutro:enableOutro,sourceObjectsForRoster:_=>plan);
        m.StartMatch();
        return m;
    }

    static FrameInput Input(int frame,int? winner)=>new(frame,
        frame==0 && winner is null or 0?InputBits.LightPunch:InputBits.None,
        frame==0 && winner is null or 1?InputBits.LightPunch:InputBits.None);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RealKnockoutHandsOffOnceToWinnerThenCleansAndRestarts(int winner)
    {
        var (roster,plan)=Build();
        int roundEnds=0;
        var match=Match(roster,plan,winner,observe:e=>{if(e.RoundEvent.Type==BattleEventType.RoundEnded)roundEnds++;});
        var control=Match(roster,null,winner);
        var replay=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
        BattleState? restored=null;int end=0,clean=0,seen=0,ko=0;var ids=new HashSet<int>();
        while(control.State.IsRoundLive){control.StepExact(1,f=>Input(f,winner));end++;}
        while(match.State.IsRoundLive){
            var s=match.CurrentBattleState!;var input=s.RoundOutro.IsActive ?
                new FrameInput(s.Frame,InputBits.LightPunch|InputBits.Right,InputBits.LightPunch|InputBits.Left) : Input(s.Frame,winner);
            match.StepExact(1,_=>input);
            s=match.CurrentBattleState!;
            var objects=s.SourceObjects?.Instances??[];
            if(s.Fighter(1-winner).Health==0){
                ko++;
                Assert.DoesNotContain(objects,x=>x.SourceId==72);
                if(objects.Count==0 && seen==0)clean++;
            }else Assert.All(objects,x=>Assert.Equal(72,x.SourceId));
            if(restored is not null){
                restored=replay.Step(restored,input).State;
                Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(restored));
            }
            foreach(var o in objects.Where(x=>x.SourceId==71)){
                Assert.Equal(winner,o.OwnerSeat); Assert.True(s.Frame>end);Assert.False(s.Round.IsFinished);
                Assert.Null(o.Combat);Assert.Null(o.Input);
                Assert.Equal(FixedPoint.FromInt(9),o.Space!.Value.Y);
                var root=s.Fighter(winner);
                var offset=FixedPoint.FromInt(root.Facing==Facing.Right?12:-12);
                Assert.Equal(root.PositionX+offset,o.Space.Value.X);
                ids.Add(o.InstanceId);seen++;
                restored??=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
            }
            Assert.True(s.Frame<245);
        }
        Assert.Equal(1,roundEnds);
        Assert.True(ko>0);Assert.True(clean>0);Assert.Equal(4,seen);Assert.Single(ids);
        Assert.Equal(end+11,match.CurrentBattleState!.Frame);
        Assert.Empty(match.CurrentBattleState!.SourceObjects!.Instances);
        Assert.Equal(MatchPhase.BetweenRounds,match.State.Phase);
        match.StartNextRound();
        Assert.Null(match.CurrentBattleState!.SourceObjects);
        match.StepExact(1,f=>new FrameInput(f,0,0));
        Assert.Equal(new[]{1,2},match.CurrentBattleState!.SourceObjects!.Instances.Select(o=>o.InstanceId));
        match.RestartMatch();
        Assert.Equal(1,match.State.RoundNumber);Assert.Null(match.CurrentBattleState!.SourceObjects);
    }

    [Fact]
    public void DoubleKoAndDisabledOutroNeverEnterVictoryWindow()
    {
        var (roster,plan)=Build();
        foreach(var test in new[]{(Winner:(int?)null,Enabled:true),(Winner:(int?)0,Enabled:false)}){
            var real=Match(roster,plan,test.Winner,test.Enabled,targetWins:1);
            var control=Match(roster,null,test.Winner,test.Enabled,targetWins:1);
            while(control.State.IsRoundLive){
                control.StepExact(1,f=>Input(f,test.Winner));real.StepExact(1,f=>Input(f,test.Winner));
                Assert.DoesNotContain(real.CurrentBattleState!.SourceObjects?.Instances??[],o=>o.SourceId==71);
            }
            Assert.Equal(control.State.Phase,real.State.Phase);
            Assert.Equal(control.CurrentBattleState!.Round.Outcome,real.CurrentBattleState!.Round.Outcome);
            Assert.Empty(real.CurrentBattleState!.SourceObjects!.Instances);
        }
    }

    [Fact]
    public void NativeHardDeadlineRejectsStartingAWindowThatCannotFit()
    {
        var (roster,plan)=Build(recovery:233,duration:12);
        var real=Match(roster,plan,0);
        var control=Match(roster,null,0);
        while(control.State.IsRoundLive){
            control.StepExact(1,f=>Input(f,0));real.StepExact(1,f=>Input(f,0));
            Assert.DoesNotContain(real.CurrentBattleState!.SourceObjects?.Instances??[],o=>o.SourceId==71);
        }
        Assert.Equal(control.State.Phase,real.State.Phase);
        Assert.Equal(control.CurrentBattleState!.Frame,real.CurrentBattleState!.Frame);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnequalTimeoutAndTimeoutDrawKeepImmediateSettlement(bool draw)
    {
        var (roster,plan)=Build();
        var m=new MatchSession(new MatchRules(),(_,_)=>roster,_=>new BattleState(0,[
            FighterState.Create(0,100,-24,Facing.Right),
            FighterState.Create(1,100,24,Facing.Left) with {Health=draw?100:10}],30,
            roundTimerRemainingFrames:1),roundEndOutro:true,sourceObjectsForRoster:_=>plan);
        m.StartMatch();m.StepExact(1,f=>new FrameInput(f,0,0));
        var end=m.CurrentBattleState!;
        Assert.Equal(1,end.Frame);
        Assert.Equal(draw?RoundEndReason.TimeOverDraw:RoundEndReason.TimeOver,end.Round.Reason);
        Assert.Null(end.RoundOutro.WinnerTick);
        Assert.Empty(end.SourceObjects?.Instances??[]);
    }

    [Fact]
    public void RestoredScriptedPauseHoldsWinnerTickAndObjectsButNotHardDeadline()
    {
        var (roster,plan)=Build();
        var match=Match(roster,plan,0);
        while(match.CurrentBattleState!.RoundOutro.WinnerTick!=3){
            Assert.True(match.State.IsRoundLive);
            match.StepExact(1,f=>Input(f,0));
        }
        var live=match.CurrentBattleState!;
        var helper=Assert.Single(live.SourceObjects!.Instances);
        var sim=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
        BattleState Snapshot(int frame)=>BattleCheckpoint.Read(BattleCheckpoint.Write(
            new BattleState(frame,live.Fighters,live.StateVersion,live.Round,live.Projectiles,live.NextProjectileId,
                live.RoundTimerRemainingFrames,scriptedPause:new(1,0,true),roundOutro:live.RoundOutro,sourceObjects:live.SourceObjects)));
        Assert.Throws<ArgumentException>(()=>new BattleState(live.Frame,live.Fighters,live.StateVersion,
            roundOutro:live.RoundOutro));
        var paused=Snapshot(live.Frame);
        var after=sim.Step(paused,new FrameInput(paused.Frame,InputBits.LightPunch,InputBits.LightPunch)).State;
        Assert.Equal(live.RoundOutro.WinnerTick,after.RoundOutro.WinnerTick);
        Assert.Equal(helper.StateTicks,Assert.Single(after.SourceObjects!.Instances).StateTicks);
        var resumed=sim.Step(after,new FrameInput(after.Frame,0,0)).State;
        Assert.Equal(4,resumed.RoundOutro.WinnerTick);
        Assert.Equal(helper.StateTicks+1,Assert.Single(resumed.SourceObjects!.Instances).StateTicks);
        BattleState ForcePause(BattleState s)=>new(s.Frame,s.Fighters,s.StateVersion,s.Round,s.Projectiles,
            s.NextProjectileId,s.RoundTimerRemainingFrames,scriptedPause:new(1,0,true),
            roundOutro:s.RoundOutro,sourceObjects:s.SourceObjects);
        var cap=after;
        while(!cap.RoundOutro.ExpiredAt(cap.Frame)){
            cap=sim.Step(ForcePause(cap),new FrameInput(cap.Frame,0,0)).State;
            Assert.False(cap.Round.IsFinished);
            Assert.Equal(live.RoundOutro.WinnerTick,cap.RoundOutro.WinnerTick);
        }
        var finished=sim.Step(ForcePause(cap),new FrameInput(cap.Frame,0,0)).State;
        Assert.True(finished.Round.IsFinished);
        Assert.Empty(finished.SourceObjects!.Instances);
    }

    [Fact]
    public void UnboundedSchedulesAndPhaseSharingAreRejected()
    {
        Assert.Throws<ArgumentException>(()=>Build(tick:10));
        Assert.Throws<ArgumentException>(()=>Build(duration:121));
        Assert.Throws<ArgumentException>(()=>Build(reuse:true));
    }
    static JsonObject HeldWinner(JsonObject root)
    {
        var target=root["definitions"]![0]!.AsObject();
        target["lifetime"]="WinnerUntilRoundEnd";
        target["totalFrames"]=3;
        target["headerAxes"]=JsonNode.Parse("""{"type":"S","moveType":"I","physics":"N"}""");
        target["program"]!["frameStarts"]=JsonNode.Parse("[0,2]");
        return target;
    }

    [Theory]
    [InlineData(0,2)]
    [InlineData(1,1)]
    public void RoundOwnedWinnerPropOutlastsAirAndIsGoneOnExactSettlement(int winner,int targetWins)
    {
        var (roster,plan)=Build(edit:j=>HeldWinner(j));
        var (_,finite)=Build(); // same scenario but the legacy ordinary lifetime
        var match=Match(roster,plan,winner,targetWins:targetWins);
        var stock=Match(roster,finite,winner,targetWins:targetWins);
        var sim=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
        var ticks=new List<int>();var poses=new List<int>();
        BattleState? resumed=null;int same=0;
        while(match.State.IsRoundLive){
            var before=match.CurrentBattleState!;
            var input=before.RoundOutro.IsActive ? new FrameInput(before.Frame,InputBits.HeavyKick,InputBits.HeavyPunch) : Input(before.Frame,winner);
            match.StepExact(1,_=>input);
            stock.StepExact(1,_=>input);
            var current=match.CurrentBattleState!;
            Assert.Equal(stock.State.Phase,match.State.Phase);
            if(resumed is not null){
                resumed=sim.Step(resumed,input).State;
                Assert.Equal(BattleCheckpoint.Write(current),BattleCheckpoint.Write(resumed));same++;
            }
            if(current.RoundOutro.WinnerTick is not int tick || tick<3)continue;
            var item=Assert.Single(current.SourceObjects!.Instances);
            Assert.Equal(71,item.SourceId);Assert.Equal(winner,item.OwnerSeat);
            Assert.Equal(tick-2,item.StateTicks);
            var pose=Assert.Single(plan.VisualPoses(current));
            Assert.Equal(item.InstanceId,pose.InstanceId);
            Assert.Equal(item.Space!.Value.X,pose.X);
            Assert.Equal(item.Space.Value.Y,pose.Y);
            Assert.Equal(FixedPoint.Zero,item.Space.Value.VelocityX);
            Assert.Equal(FixedPoint.Zero,item.Space.Value.VelocityY);
            ticks.Add(tick);poses.Add(pose.AnimationTick);
            if(tick==7)resumed=BattleCheckpoint.Read(BattleCheckpoint.Write(current));
        }
        Assert.Equal(Enumerable.Range(3,8),ticks);
        Assert.Equal(new[]{0,1,2,2,2,2,2,2},poses);
        Assert.Equal(4,same);
        var final=match.CurrentBattleState!;
        Assert.Equal(stock.CurrentBattleState!.Frame,final.Frame);
        Assert.Equal(targetWins==1?MatchPhase.MatchFinished:MatchPhase.BetweenRounds,match.State.Phase);
        Assert.Empty(final.SourceObjects!.Instances);Assert.Empty(plan.VisualPoses(final));
        match.StepExact(2,f=>Input(f,winner));
        Assert.Equal(final.Frame,match.CurrentBattleState!.Frame);
        if(targetWins>1){
            match.StartNextRound();
            Assert.Empty(plan.VisualPoses(match.CurrentBattleState!));
            Assert.Null(match.CurrentBattleState!.SourceObjects);
        }else Assert.Throws<InvalidOperationException>(match.StartNextRound);
        match.RestartMatch();
        Assert.Empty(plan.VisualPoses(match.CurrentBattleState!));
        Assert.Null(match.CurrentBattleState!.SourceObjects);
    }

    [Fact]
    public void RestartCanClearAPropStillBeingPresented()
    {
        var (roster,plan)=Build(edit:j=>HeldWinner(j));
        var match=Match(roster,plan,0);
        while(match.CurrentBattleState!.RoundOutro.WinnerTick!=8){
            Assert.True(match.State.IsRoundLive);
            match.StepExact(1,f=>Input(f,0));
        }
        Assert.Single(plan.VisualPoses(match.CurrentBattleState!));
        match.RestartMatch();
        Assert.Null(match.CurrentBattleState!.SourceObjects);
        Assert.Null(match.CurrentBattleState!.RoundOutro.WinnerTick);
        Assert.Empty(plan.VisualPoses(match.CurrentBattleState!));
    }

    [Fact]
    public void RoundOwnedClockAndLegacyPlanFingerprintCannotBeForgedOnRestore()
    {
        var (roster,plan)=Build(edit:j=>HeldWinner(j));
        var (_,finite)=Build();
        var match=Match(roster,plan,0);
        while(match.CurrentBattleState!.RoundOutro.WinnerTick!=7)match.StepExact(1,f=>Input(f,0));
        var live=match.CurrentBattleState!;
        var s=live.SourceObjects!;var item=Assert.Single(s.Instances);
        var invalidAge=new SourceObjectsState(s.PlanFingerprint,s.NextInstanceId,
            [item with {StateTicks=item.StateTicks-1}],s.InputModel,s.CombatModel,s.RootVariables,
            s.PauseClockModel,s.SpaceModel,s.MachineModel,s.FloatMotionModel);
        var forged=BattleCheckpoint.Read(BattleCheckpoint.Write(new BattleState(
            live.Frame,live.Fighters,live.StateVersion,live.Round,roundOutro:live.RoundOutro,sourceObjects:invalidAge)));
        var authorized=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
        Assert.Contains("clock",Assert.Throws<ArgumentException>(()=>authorized.Step(forged,Input(forged.Frame,0))).Message);
        var old=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:finite);
        Assert.Contains("fingerprint",Assert.Throws<ArgumentException>(()=>old.Step(live,Input(live.Frame,0))).Message,StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("ordinary")]
    [InlineData("mixed")]
    [InlineData("state-controller")]
    [InlineData("destroy")]
    [InlineData("loop")]
    [InlineData("invisible")]
    [InlineData("motion")]
    public void RoundOwnedWinnerPropCannotEnterUnprovedDomains(string bad)
    {
        var text=Assert.Throws<ArgumentException>(()=>Build(edit:j=>{
            var target=HeldWinner(j);
            var rules=j["spawnRules"]!.AsArray();
            if(bad=="ordinary"){
                rules.RemoveAt(1);rules[0]!["targetDefinitionId"]="victory";rules[0]!["phase"]="GlobalTick";
                rules[0]!["condition"]=JsonNode.Parse("""{"kind":"number","value":"0","args":[]}""");
                rules[0]!["ignoreHitPause"]=false;
            }
            if(bad=="mixed")rules[0]!["targetDefinitionId"]="victory";
            if(bad=="loop")target["program"]!["objectLoopTick"]=0;
            if(bad=="destroy")target["program"]!["controllers"]=JsonNode.Parse(
                """[{"kind":"terminal","condition":{"kind":"number","value":"1","args":[]},"persistent":1,"ignoreHitPause":false,"values":{}}]""");
            if(bad=="state-controller")target["program"]!["controllers"]=JsonNode.Parse(
                """[{"kind":"null","condition":{"kind":"number","value":"1","args":[]},"persistent":1,"ignoreHitPause":false,"values":{}}]""");
            if(bad=="invisible")target["presentation"]=false;
            if(bad=="motion")target["program"]!["initialVelocity"]=JsonNode.Parse("""{"x":65536,"y":0}""");
        }));
        Assert.Contains("round-owned winner",text.Message,StringComparison.OrdinalIgnoreCase);
    }

}
