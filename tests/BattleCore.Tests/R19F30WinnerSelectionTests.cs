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

public sealed class R19F30WinnerSelectionTests
{
    private static (FightRoster roster,SourceObjectPlan plan) Load(string finish="[\"Knockout\",\"TimeOver\"]",
        Action<JsonObject>? change=null,bool? timelineThrow=null,int throwDamage=90)
    {
        FighterDefinition Find(string id)
        {
            var commands=new List<CommandDefinition>{new("strike",[],InputBits.LightPunch)};
            var moves=new List<MoveDefinition>{new("jab","strike",1,1,6,attacks:[
                new AttackDefinition(FixedPoint.FromInt(32),FixedPoint.FromInt(25),FixedPoint.FromInt(25),
                    FixedPoint.FromInt(25),0,0,AttackHeight.Mid,20,8,4)])};
            if(timelineThrow.HasValue){
                var life=timelineThrow.Value?new ThrowTimeline(6,0,
                    [new(0,5,FixedPoint.FromInt(32),0)],
                    [new(2,new DynamicAttackDamage(throwDamage,throwDamage,false,false))],
                    new ThrowRelease(0,0,0,3,2),"capture","release","hold"):null;
                commands.Add(new("grab",[],InputBits.HeavyPunch));
                moves.Add(new MoveDefinition("throw","grab",1,1,8,throws:[
                    new ThrowDefinition("grab",FixedPoint.FromInt(80),0,0,life is null?throwDamage:0,
                        techable:life is null,timeline:life)]));
            }
            return new(id,commands,moves,MovementDefinition.CreateDefault(),
                damageRules:timelineThrow is true?new(DamageRatio.One,DamageRatio.One,DamageRatio.One,DamageRatio.One,0,0):null);
        }
        SourceObjectPlanDocument Side(FighterDefinition fighter)
        {
            string[] names=["fallback","left","right"];
            var defs=names.Select((id,i)=>new {id,sourceId=87+i,totalFrames=2,
                program=JsonDocument.Parse(R19F7GlobalCreationTests.Neutral(87+i,2).ToJson()).RootElement.Clone(),
                presentation=true,lifetime="WinnerUntilRoundEnd",headerAxes=new {type="S",moveType="I",physics="N"}});
            var rules=names.Select((id,i)=>new {phase="WinnerOutro",targetDefinitionId=id,winnerTick=3,winnerDuration=8,winnerBranch=id,
                space=new {basis="Parent",x=7+5*i,y=-9},pauseClock=new {pauseMoveTime=0,superMoveTime=0}});
            var plan=JsonSerializer.SerializeToNode(new {schemaVersion=2,fighterId=fighter.FighterId,definitions=defs,
                spawnRules=rules,commandRoutes=Array.Empty<object>(),
                winnerSelector=new {finishKinds=JsonNode.Parse(finish),inputOpenTick=1,decisionTick=2,initialBranch="fallback",
                    rows=new[] {
                        new {branch="left",button="A",input="Hold",randomModulo=(int?)4,randomEquals=(int?)0},
                        new {branch="right",button="B",input="Edge",randomModulo=(int?)4,randomEquals=(int?)1},
                    }}})!.AsObject();
            change?.Invoke(plan);
            return new(fighter,plan.ToJsonString(),"authored winner selector");
        }
        var roster=new FightRoster(Find("first"),Find("second"));
        return(roster,SourceObjectPlanLoader.Load(Side(roster.Player1),Side(roster.Player2))!.ForRoster(roster));
    }

    private static MatchSession Match(FightRoster roster,SourceObjectPlan plan,int victor,bool timeout,bool draw=false,
        Action<MatchEvent>? publish=null,int? timerOverride=null)
    {
        var match=new MatchSession(new MatchRules(),(_,_)=>roster,_=>new BattleState(0,[
            FighterState.Create(0,100,-24,Facing.Right) with {Health=draw?(timeout?100:10):victor==0?100:10},
            FighterState.Create(1,100,24,Facing.Left) with {Health=draw?(timeout?100:10):victor==1?100:10}],30,
            roundTimerRemainingFrames:timerOverride??(timeout?1:null)),eventsCommitted:publish,
            roundEndOutro:true,sourceObjectsForRoster:_=>plan);
        match.StartMatch();
        return match;
    }

    private static JsonNode CurrentSelector(BattleState state)=>JsonNode.Parse(BattleCheckpoint.Write(state))!["RoundOutro"]!["WinnerBranch"]!;

    [Theory]
    [InlineData(0,false)]
    [InlineData(1,true)]
    public void RealVictorSelectsUsingOnlyOwnEligibleCommandsAndScoresOnce(int winner,bool timeout)
    {
        var (roster,plan)=Load();
        var events=new List<BattleEventType>();var m=Match(roster,plan,winner,timeout,publish:e=>events.Add(e.RoundEvent.Type));
        var sim=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
        var samples=new List<BattleState>();var attached=new List<BattleState>();int restores=0;string? decided=null;
        while(m.State.IsRoundLive){
            var s=m.CurrentBattleState!;var own=(InputBits)0;var other=(InputBits)0;
            if(!timeout && s.Frame==0)own=InputBits.LightPunch;
            if(s.RoundOutro.WinnerTick is int tick){
                // A was held before the gate; first eligible B counts as edge.
                // A still held next tick overrides that earlier branch because B is no longer an edge.
                own=tick>2?InputBits.LightKick:InputBits.LightPunch|InputBits.LightKick;
                other=InputBits.LightKick|InputBits.HeavyPunch;
            }
            var sample=new FrameInput(s.Frame,winner==0?own:other,winner==1?own:other);
            m.StepExact(1,_=>sample);var next=m.CurrentBattleState!;
            foreach(int i in Enumerable.Range(0,attached.Count)){
                attached[i]=sim.Step(attached[i],sample).State;
                Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(attached[i]));restores++;
            }
            if(next.RoundOutro.WinnerTick is int after){
                var d=CurrentSelector(next);
                if(after is 0 or 2 or 4)attached.Add(BattleCheckpoint.Read(BattleCheckpoint.Write(next)));
                if(after==2)Assert.Equal("right",d["Branch"]!.GetValue<string>());
                if(after>=3){decided=d["Branch"]!.GetValue<string>();Assert.Equal("left",decided);}
                if(after>=4){
                    var obj=Assert.Single(next.SourceObjects!.Instances);
                    Assert.Equal(88,obj.SourceId);Assert.Equal(winner,obj.OwnerSeat);
                }
                samples.Add(next);
            }
            Assert.True(next.Frame<249);
        }
        Assert.Equal("left",decided);Assert.NotEmpty(samples);Assert.True(restores>10);
        Assert.Equal(timeout?RoundEndReason.TimeOver:RoundEndReason.Knockout,m.CurrentBattleState!.Round.Reason);
        Assert.Single(events,x=>x==BattleEventType.RoundEnded);
        Assert.Single(events,x=>x==(timeout?BattleEventType.TimeOver:BattleEventType.Knockout));
        Assert.DoesNotContain(timeout?BattleEventType.Knockout:BattleEventType.TimeOver,events);
        Assert.Empty(m.CurrentBattleState.SourceObjects!.Instances);
        m.StartNextRound();Assert.Null(m.CurrentBattleState!.SourceObjects);
        Assert.False(m.CurrentBattleState.RoundOutro.IsActive);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(true,true)]
    public void UnsupportedFinishKindAndDrawNeverActivateBranch(bool timeout,bool draw)
    {
        var (roster,plan)=Load(timeout?"[\"Knockout\"]":"[\"TimeOver\"]");
        var m=Match(roster,plan,0,timeout,draw);
        while(m.State.IsRoundLive){
            m.StepExact(1,f=>new FrameInput(f,f==0&&!timeout?InputBits.LightPunch:0,
                f==0&&!timeout&&draw?InputBits.LightPunch:0));
            Assert.Null(m.CurrentBattleState!.RoundOutro.WinnerTick);
            Assert.Empty(m.CurrentBattleState.SourceObjects?.Instances??[]);
        }
        Assert.Equal(draw ? (timeout?RoundEndReason.TimeOverDraw:RoundEndReason.DoubleKO) :
            (timeout?RoundEndReason.TimeOver:RoundEndReason.Knockout),m.CurrentBattleState!.Round.Reason);
    }

    [Fact]
    public void SeededPerRoundDrawsAdvanceInSourceOrderAndStopOnceBranchIsCommitted()
    {
        var (roster,plan)=Load(change:j=>j["winnerSelector"]!["inputOpenTick"]=0);
        var m=Match(roster,plan,0,true,timerOverride:9);
        int rounds=0,previousStart=0;bool multiple=false,zero=false;
        while(rounds<2){
            while(m.State.IsRoundLive){
                var prior=m.CurrentBattleState!;
                m.StepExact(1,f=>new FrameInput(f,InputBits.None,InputBits.LightKick)); // losing seat never blocks RNG
                var after=m.CurrentBattleState!;
                if(after.RoundOutro.WinnerTick is not int tick)continue;
                var now=CurrentSelector(after);int seed=now["RandomState"]!.GetValue<int>();
                if(tick==0){
                    if(rounds==0)previousStart=seed;else Assert.NotEqual(previousStart,seed);
                    continue;
                }
                var old=CurrentSelector(prior);
                int last=old["RandomState"]!.GetValue<int>();int draws=old["Draws"]!.GetValue<int>();
                string selected=old["Branch"]!.GetValue<string>();
                int assignments=0;
                if(tick<=3)for(int i=0;i<2;i++){
                    last=(int)((long)last*16807%int.MaxValue);draws++;
                    if((last/(int.MaxValue/1000+1))%4==i){selected=i==0?"left":"right";assignments++;}
                }
                if(tick<=3){multiple|=assignments==2;zero|=assignments==0;}
                Assert.Equal(last,seed);
                Assert.Equal(draws,now["Draws"]!.GetValue<int>());
                Assert.Equal(selected,now["Branch"]!.GetValue<string>());
            }
            rounds++;if(rounds<2)m.StartNextRound();
        }
        Assert.True(multiple && zero); // legal real Round 1 contains both cases; no test installs an RNG state.
    }

    [Fact]
    public void RoundTwoPendingAndActiveSnapshotsOwnTheirStreamAndFreezeDoesNotSample()
    {
        var (roster,plan)=Load();
        var m=Match(roster,plan,0,true);
        while(m.State.IsRoundLive)m.StepExact(1,f=>FrameInput.Empty(f));
        m.StartNextRound();
        m.StepExact(1,f=>FrameInput.Empty(f));
        var pending=m.CurrentBattleState!;
        Assert.True(pending.RoundOutro.IsActive);
        Assert.Null(pending.RoundOutro.WinnerTick);
        // Independent restore knows the same assets but has no live second-round MatchSession state.
        var sim=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
        var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(pending));
        while(replay.RoundOutro.WinnerTick!=1){
            m.StepExact(1,f=>FrameInput.Empty(f));
            replay=sim.Step(replay,FrameInput.Empty(replay.Frame)).State;
            Assert.Equal(BattleCheckpoint.Write(m.CurrentBattleState!),BattleCheckpoint.Write(replay));
        }
        var paused=BattleCheckpoint.Read(BattleCheckpoint.Write(new BattleState(replay.Frame,replay.Fighters,
            replay.StateVersion,replay.Round,replay.Projectiles,replay.NextProjectileId,replay.RoundTimerRemainingFrames,
            scriptedPause:new(1,0,true),roundOutro:replay.RoundOutro,sourceObjects:replay.SourceObjects)));
        var frozen=sim.Step(paused,new FrameInput(paused.Frame,InputBits.LightKick,0)).State;
        Assert.Equal(replay.RoundOutro.WinnerTick,frozen.RoundOutro.WinnerTick);
        Assert.Equal(CurrentSelector(replay).ToJsonString(),CurrentSelector(frozen).ToJsonString());
        var resumed=sim.Step(frozen,new FrameInput(frozen.Frame,InputBits.LightKick,0)).State;
        Assert.Equal("right",CurrentSelector(resumed)["Branch"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClockZeroDiscardsUncommittedThrowDamageOnlyOnRealTimeout(bool timeline)
    {
        var (roster,plan)=Load(timelineThrow:timeline);
        var trace=new List<MatchEvent>();
        var m=Match(roster,plan,0,true,publish:trace.Add,timerOverride:2);
        var stillLive=Match(roster,plan,0,true,timerOverride:9);
        FrameInput InputFor(int frame)=>new(frame,0,frame==0?InputBits.HeavyPunch:0);
        stillLive.StepExact(2,InputFor);
        if(timeline)Assert.NotNull(stillLive.CurrentBattleState!.ThrowLock);
        else Assert.NotNull(stillLive.CurrentBattleState!.PendingThrow);
        m.StepExact(2,InputFor);
        var boundary=m.CurrentBattleState!;
        Assert.Equal(0,boundary.RoundTimerRemainingFrames);
        Assert.Equal(RoundEndReason.TimeOver,boundary.RoundOutro.Reason);
        Assert.Null(boundary.PendingThrow);Assert.Null(boundary.ThrowLock);
        Assert.NotEqual(FighterLogicState.Thrown,boundary.Fighter(0).LogicState);
        while(m.State.IsRoundLive){
            m.StepExact(1,f=>FrameInput.Empty(f));
            Assert.Equal(100,m.CurrentBattleState!.Fighter(0).Health);
        }
        Assert.Equal(RoundOutcome.P1Win,m.CurrentBattleState!.Round.Outcome);
        Assert.DoesNotContain(trace,e=>e.RoundEvent.Type==BattleEventType.ThrowDamage ||
            e.RoundEvent.Type==BattleEventType.ThrowHit && e.RoundEvent.Amount>0);
    }

    [Fact]
    public void TimelineDamageAlreadyCommittedOnClockZeroIsNotUndone()
    {
        var (roster,plan)=Load(timelineThrow:true,throwDamage:30);
        var trace=new List<MatchEvent>();
        var m=Match(roster,plan,0,true,publish:trace.Add,timerOverride:4);
        m.StepExact(4,f=>new FrameInput(f,0,f==0?InputBits.HeavyPunch:0));
        var time=m.CurrentBattleState!;
        Assert.Equal(RoundEndReason.TimeOver,time.RoundOutro.Reason);
        Assert.Equal(70,time.Fighter(0).Health);
        var lost=Assert.Single(trace,e=>e.RoundEvent.Type==BattleEventType.ThrowDamage);
        Assert.Equal(time.RoundOutro.StartFrame,lost.RoundEvent.Frame);
        Assert.Null(time.ThrowLock);
        while(m.State.IsRoundLive)m.StepExact(1,f=>FrameInput.Empty(f));
        Assert.Equal(70,m.CurrentBattleState!.Fighter(0).Health);
        Assert.Equal(RoundEndReason.TimeOver,m.CurrentBattleState.Round.Reason);
        Assert.Single(trace,e=>e.RoundEvent.Type==BattleEventType.ThrowDamage);
    }

    [Fact]
    public void PendingSelectorCannotPassTheOldAbsoluteDeadlineEvenWhenFrozen()
    {
        var (roster,plan)=Load();
        var m=Match(roster,plan,0,true);
        m.StepExact(1,f=>FrameInput.Empty(f));
        var state=m.CurrentBattleState!;
        var sim=new BattleSimulation(roster,playRoundEndOutro:true,sourceObjects:plan);
        BattleState Freeze(BattleState old)=>new(old.Frame,old.Fighters,old.StateVersion,old.Round,old.Projectiles,
            old.NextProjectileId,old.RoundTimerRemainingFrames,scriptedPause:new(1,0,true),
            roundOutro:old.RoundOutro,sourceObjects:old.SourceObjects);
        while(!state.RoundOutro.ExpiredAt(state.Frame)){
            state=sim.Step(Freeze(state),FrameInput.Empty(state.Frame)).State;
            Assert.False(state.Round.IsFinished);
            Assert.Null(state.RoundOutro.WinnerTick);
        }
        int hardFrame=state.RoundOutro.StartFrame+240;
        Assert.Equal(hardFrame,state.Frame);
        state=sim.Step(Freeze(state),FrameInput.Empty(state.Frame)).State;
        Assert.True(state.Round.IsFinished);
        Assert.Equal(RoundEndReason.TimeOver,state.Round.Reason);
        Assert.Empty(state.SourceObjects?.Instances??[]);
    }

    [Theory]
    [InlineData("prelude-overlap")]
    [InlineData("undefined-branch")]
    [InlineData("unreferenced-row")]
    [InlineData("incomplete-random")]
    [InlineData("unknown-finish")]
    [InlineData("nonattack-button")]
    public void MalformedSelectionContractIsRejected(string bad)
    {
        var e=Assert.Throws<ArgumentException>(()=>Load(change:j=> {
            var selector=j["winnerSelector"]!;
            if(bad=="prelude-overlap")j["spawnRules"]![0]!["winnerTick"]=2;
            if(bad=="undefined-branch")selector["initialBranch"]="missing";
            if(bad=="unreferenced-row")selector["rows"]!.AsArray().RemoveAt(1);
            if(bad=="incomplete-random")selector["rows"]![0]!.AsObject().Remove("randomEquals");
            if(bad=="unknown-finish")selector["finishKinds"]=new JsonArray("DoubleKO");
            if(bad=="nonattack-button")selector["rows"]![0]!["button"]="Up";
        }));
        Assert.Contains("winner selector",e.Message,StringComparison.OrdinalIgnoreCase);
    }
}
