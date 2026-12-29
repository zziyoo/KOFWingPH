using System.Text;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19NormalPursuitTests
{
    internal sealed class PursuitTheory : TheoryAttribute
    {
        public PursuitTheory()
        {
            if(Environment.GetEnvironmentVariable("R19_NORMAL_PROGRAM")==null)
                Skip="Requires the private normal image";
        }
    }

    internal static NormalThrowProgram Program() => NormalThrowProgram.Link(
        File.ReadAllBytes(Environment.GetEnvironmentVariable("R19_NORMAL_PROGRAM")!));

    internal static FrameInput Tape(int tick,int a,int second=216,bool triple=false)
    {
        var f=a==0 ? InputBits.Right : InputBits.Left;
        var b=a==1 ? InputBits.Right : InputBits.Left;
        var key=tick is >=4 and <44 ? f : tick==51 ? f|InputBits.HeavyPunch :
            tick>=130 && tick<second ? b : tick==second ? b|InputBits.HeavyPunch :
            triple && tick is >=295 and <381 ? f : triple && tick==381 ? f|InputBits.HeavyPunch : 0;
        return new(tick,a==0 ? key : 0,a==1 ? key : 0);
    }

    [PursuitTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void Q3TripleAndDelayedShotStayIndependentAcrossMixedRestores(int seat)
    {
        var plan = R19CommandImpactTests.Plan(seat);
        var sim = BattleSimulation.ForRootReversal(plan);
        var d = R19CommandImpactTests.Start(seat);
        for (int t = 0; t < 445; t++)
            d = sim.Step(d,R19CommandBirthTests.Input(t,t-385,seat,true)).State;
        var program = Program();
        var settings = new NormalThrowSettings(seat) { Pursue = true };
        var run = program.Open(true,settings);
        run.StepExact(d.Frame,t => Tape(t,seat,216,true));
        var f = run.CurrentState;
        Assert.Equal(431,f.NormalThrow!.Payment!.Frame);
        Assert.Equal(939,f.Fighter(1-seat).Health);
        Assert.Equal(1125,d.Fighter(1-seat).Health);
        var next = sim.Step(d,FrameInput.Empty(d.Frame));
        run.StepExact(1,t => Tape(t,seat,216,true));
        var expected = BattleCheckpoint.WritePair(next.State,run.CurrentState);
        Assert.Equal(107,Assert.Single(next.Events).Amount);
        Assert.Empty(run.LastCommittedStep!.Events);
        var saved = BattleCheckpoint.WritePair(d,f);
        Assert.Throws<ArgumentException>(() => BattleCheckpoint.ReadPair(saved));
        for (int mask=0; mask<4; mask++)
        {
            var node = JsonNode.Parse(saved)!;
            if ((mask & 1)!=0) node["Dispatch"] = JsonNode.Parse(BattleCheckpoint.WriteHistorical(d));
            if ((mask & 2)!=0) node["Throws"] = JsonNode.Parse(BattleCheckpoint.WriteHistorical(f));
            var pair = BattleCheckpoint.ReadPair(Encoding.UTF8.GetBytes(node.ToJsonString()),normal:program);
            Assert.Equal(saved,BattleCheckpoint.WritePair(pair.Dispatch,pair.Throws));
            var replay = BattleSimulation.ForRootReversal(plan).Step(pair.Dispatch,FrameInput.Empty(d.Frame));
            var fork = program.Open(true,settings,pair.Throws);
            fork.StepExact(1,t => Tape(t,seat,216,true));
            Assert.Equal(next.Events.ToArray(),replay.Events.ToArray());
            Assert.Empty(fork.LastCommittedStep!.Events);
            Assert.Equal(expected,BattleCheckpoint.WritePair(replay.State,fork.CurrentState));
        }
        var ambiguous = JsonNode.Parse(BattleCheckpoint.WriteHistorical(d))!;
        ambiguous["NormalThrow"] = JsonNode.Parse(BattleCheckpoint.WriteHistorical(f))!["NormalThrow"]!.DeepClone();
        Assert.Throws<System.Text.Json.JsonException>(() =>
            program.Restore(Encoding.UTF8.GetBytes(ambiguous.ToJsonString())));
        foreach (var options in new[] { NewKOF.O2.ReplayV29.Trace, NewKOF.O2.ReplayV29.Fields })
            Assert.Throws<NotSupportedException>(() => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(d,options));
    }

    [PursuitTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void Q3NormalPaymentUsesBothK2FactorsBeforeClamping(int seat)
    {
        var program = Program();
        var owner = new FighterDefinition("Owner",[],[],outgoingDamageMultiplier:1.25m,incomingDamageMultiplier:3m);
        var target = new FighterDefinition("Target",[],[],outgoingDamageMultiplier:4m,incomingDamageMultiplier:0.5m);
        var roster = seat==0 ? new FightRoster(owner,target) : new FightRoster(target,owner);
        Assert.Equal(117,program.Pay(101,1500,roster,seat).Damage);
        Assert.Equal(187,program.Pay(101,1500,FightRoster.CreateEmpty(),seat).Damage);
        var half = new FighterDefinition("Half",[],[],outgoingDamageMultiplier:0.5m);
        var quarter = seat==0 ? new FightRoster(half,target) : new FightRoster(target,half);
        // At 30 HP the native request still exceeds life. Clipping first
        // would incorrectly scale 30 instead of the uncapped native amount.
        var payment = program.Pay(101,30,quarter,seat);
        var native = (int)Math.Round(-(double)payment.Request/payment.Defense,MidpointRounding.AwayFromZero);
        Assert.True(native > 30);
        Assert.Equal(Math.Min(30,(native+2)/4),payment.Damage);
        Assert.NotEqual(8,payment.Damage);
    }

    [PursuitTheory]
    [InlineData(0,false)]
    [InlineData(1,false)]
    [InlineData(0,true)]
    [InlineData(1,true)]
    public void Q3NormalAndRepeatNeedTheirOwnMarkersAndProgram(int seat, bool pursue)
    {
        var program = Program();
        var settings = new NormalThrowSettings(seat) { Pursue = pursue };
        var run = program.Open(true,settings);
        int frame = pursue ? 216 : 101;
        run.StepExact(frame,t => Tape(t,seat));
        var state = run.CurrentState;
        var tagged = BattleCheckpoint.Write(state);
        var schema = pursue ? "Q3/F/NormalThrow+Pursuit" : "Q3/F/NormalThrow";
        Assert.Equal(schema,(string?)JsonNode.Parse(tagged)!["RootSchema"]);
        var old = BattleCheckpoint.WriteHistorical(state);
        run.StepExact(1,t => Tape(t,seat));
        foreach (var bytes in new[] { old, tagged })
        {
            Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(bytes));
            var loaded = program.Restore(bytes);
            Assert.Equal(tagged,BattleCheckpoint.Write(loaded));
            Assert.Equal(old,BattleCheckpoint.WriteHistorical(loaded));
            var fork = program.Open(true,settings,loaded);
            fork.StepExact(1,t => Tape(t,seat));
            Assert.Equal(run.LastCommittedStep!.Events.ToArray(),fork.LastCommittedStep!.Events.ToArray());
            Assert.Equal(BattleCheckpoint.Write(run.CurrentState),BattleCheckpoint.Write(fork.CurrentState));
            Assert.Equal(BattleCheckpoint.WriteHistorical(run.CurrentState),BattleCheckpoint.WriteHistorical(fork.CurrentState));
        }
        var bad = JsonNode.Parse(tagged)!.AsObject();
        bad["RootSchema"] = "Q1/D/RootReversal+SourceCommands";
        Assert.Throws<System.Text.Json.JsonException>(() => program.Restore(Encoding.UTF8.GetBytes(bad.ToJsonString())));
        bad.Remove("RootSchema");
        Assert.Throws<System.Text.Json.JsonException>(() => program.Restore(Encoding.UTF8.GetBytes(bad.ToJsonString())));
        foreach (var options in new[] { NewKOF.O2.ReplayV29.Trace, NewKOF.O2.ReplayV29.Fields })
            Assert.Throws<NotSupportedException>(() => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(state,options));
    }

    [PursuitTheory]
    [InlineData(0,215)]
    [InlineData(1,215)]
    [InlineData(0,216)]
    [InlineData(1,216)]
    [InlineData(0,217)]
    [InlineData(1,217)]
    public void CheckTheReceiverSlotAfterDecrementAndBeforeTheNextHit(int a,int t)
    {
        var p=Program();
        var s=new NormalThrowSettings(a) {Pursue=true};
        var run=p.Open(true,s);
        run.StepExact(t,i=>Tape(i,a,t));
        Assert.Null(run.CurrentState.SourceTargets);
        Assert.Equal(217-t,run.CurrentState.NormalThrow!.Mask.Slot1Ticks);
        run.StepExact(1,i=>Tape(i,a,t));
        var now=run.CurrentState;
        var r=now.NormalThrow!;
        if(t==215)
        {
            Assert.Equal(800,r.Actor.State);
            var active=now.Fighter(a);
            Assert.Equal(FighterLogicState.Active,active.LogicState);
            Assert.Equal(t,active.MoveStartedFrame);
            Assert.Equal(-1,active.HitConfirmFrame);
            Assert.Equal(0,active.StunRemainingFrames);
            Assert.Equal(FighterLogicState.Standing,now.Fighter(1-a).LogicState);
            Assert.Equal(active,p.Restore(BattleCheckpoint.Write(now)).Fighter(a));
            Assert.Equal(1,r.Mask.Slot1Ticks);
            Assert.False(r.Pending);
            Assert.Null(now.SourceTargets);
            Assert.Empty(run.LastCommittedStep!.Events);
            Assert.Throws<NotSupportedException>(()=>run.StepExact(1));
            Assert.Same(now,run.CurrentState);
            return;
        }
        Assert.Equal(t,Assert.Single(now.SourceTargets!).AcquiredFrame);
        Assert.Equal(0,Assert.Single(now.SourceTargets!).HitId);
        Assert.Null(r.Payment);
        Assert.Equal(1313,now.Fighter(1-a).Health);
        Assert.True(r.Pending);
        Assert.Equal(new NormalCursor(0,t==216 ? 1 : 2,t==216 ? 4 : 0),p.Animation(now,1-a));
        Assert.Equal(0,r.Mask.Slot1Ticks);
    }

    [PursuitTheory]
    [InlineData(0,1500,939,551)]
    [InlineData(1,1500,939,551)]
    [InlineData(0,200,0,490)]
    [InlineData(1,200,0,490)]
    [InlineData(0,187,0,325)]
    [InlineData(1,187,0,325)]
    [InlineData(0,188,1,386)]
    [InlineData(1,188,1,386)]
    public void RepeatedIdZeroCreatesDistinctRelationsAndPaysOnce(int a,int life,int after,int count)
    {
        var p=Program();
        var settings=new NormalThrowSettings(a,life){Pursue=true};
        var run=p.Open(true,settings);
        var captures=new List<int>();
        var payments=new List<int>();
        var releases=new List<int>();
        int b=1-a;
        for(int t=0;t<count;t++)
        {
            var prior=run.CurrentState;
            var key=Tape(t,a,216,count>400);
            run.StepExact(1,_=>key);
            var step=run.LastCommittedStep!;
            var state=step.State;
            var r=state.NormalThrow!;
            foreach(var e in step.Events)
            {
                if(e.Type==BattleEventType.ThrowHit)
                {
                    Assert.Null(prior.SourceTargets);
                    var link=Assert.Single(state.SourceTargets!);
                    Assert.Equal(link,Assert.Single(state.SourceTargetedBy!));
                    Assert.Equal(0,link.HitId);
                    Assert.Equal(t,link.AcquiredFrame);
                    Assert.Equal(820,r.Target.State);
                    Assert.Equal(a,r.Target.Owner);
                    captures.Add(t);
                }
                if(e.Type==BattleEventType.ThrowDamage)
                {
                    Assert.Equal(captures[^1]+50,t);
                    Assert.Equal(prior.Fighter(b).Health,r.Payment!.Before);
                    Assert.Equal(prior.Fighter(b).Health-state.Fighter(b).Health,e.Amount);
                    payments.Add(t);
                }
                if(e.Type==BattleEventType.ThrowRelease)
                {
                    Assert.Null(state.SourceTargets);
                    Assert.Null(state.SourceTargetedBy);
                    releases.Add(t);
                }
            }
            if(r.Contact.HasValue && t==r.Contact+82)
            {
                Assert.Equal(b,r.Target.Owner);
                Assert.Equal(5100,r.Target.State);
                Assert.Single(state.SourceTargets!);
            }
            if(t is 130 or 185 or 213 or 215 or 216 or 217 or 266 or 298 or 324 or 381 or 431 or 463)
            {
                var save=BattleCheckpoint.Write(prior);
                var restored=p.Open(true,settings,p.Restore(save));
                restored.Scheduler.Pause();
                Assert.Equal(0,restored.Advance(.5,_=>throw new InvalidOperationException()));
                Assert.Equal(save,BattleCheckpoint.Write(restored.CurrentState));
                restored.Scheduler.Resume();
                restored.StepExact(1,_=>key);
                Assert.Equal(step.Events.ToArray(),restored.LastCommittedStep!.Events.ToArray());
                Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(restored.CurrentState));
            }
        }
        Assert.Equal(count>400 ? new[]{51,216,381} : new[]{51,216},captures.ToArray());
        Assert.Equal(captures.Count,payments.Count);
        Assert.Equal(captures.Count,releases.Count);
        Assert.Equal(after,run.CurrentState.Fighter(b).Health);
        Assert.Equal(after==0,run.CurrentState.Round.IsFinished);
    }

    [PursuitTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void RejectStaleReceiptsAndEarlyRematches(int a)
    {
        var p=Program();
        var config=new NormalThrowSettings(a,187){Pursue=true};
        var session=p.Open(true,config);
        session.StepExact(267,t=>Tape(t,a));
        Assert.Throws<ArgumentException>(()=>p.NextPlayableRound(session.CurrentState));
        var save=BattleCheckpoint.Write(session.CurrentState);
        void Reject(Action<JsonNode> edit)
        {
            var wire=JsonNode.Parse(save)!;
            edit(wire["NormalThrow"]!);
            Assert.ThrowsAny<ArgumentException>(()=>p.Restore(Encoding.UTF8.GetBytes(wire.ToJsonString())));
        }
        Reject(n=>n["Pursuit"]!["History"]!["Contact"]=216);
        Reject(n=>n["Pursuit"]!["History"]!["HitId"]=800);
        Reject(n=>n["Pursuit"]!["History"]!["Paid"]!["Before"]=90);
        Reject(n=>n["Pursuit"]!["Camera"]!["Center"]=0);
        Reject(n=>n["Payment"]=n["Pursuit"]!["History"]!["Paid"]!.DeepClone());
        Reject(n=>n["Payment"]=null);
        Reject(n=>n["Target"]!["Time"]=49);
        Reject(n=>n["Settings"]!["Round"]=2);
        session.StepExact(58,FrameInput.Empty);
        var terminal=p.Restore(BattleCheckpoint.Write(session.CurrentState));
        Assert.Throws<ArgumentException>(()=>session.StepExact(1));
        var next=p.NextPlayableRound(terminal);
        var reopened=next.CurrentState.NormalThrow!.Settings;
        Assert.Equal(2,reopened.Round);
        Assert.Throws<ArgumentException>(()=>p.Open(true,reopened));
        Assert.Throws<ArgumentException>(()=>p.Open(true,reopened,terminal));
        Assert.Null(next.CurrentState.NormalThrow.Pursuit!.History);
        Assert.Null(next.CurrentState.SourceTargets);
        next.StepExact(267,t=>Tape(t,a));
        Assert.Equal(1126,next.CurrentState.Fighter(1-a).Health);
        Assert.Equal(2,next.CurrentState.SourceTargetRoundSerial);
        Assert.Equal(216,Assert.Single(next.CurrentState.SourceTargets!).AcquiredFrame);
        Assert.Equal(2,next.CurrentState.NormalThrow!.Pursuit!.History!.Round);
    }

    [PursuitTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void DenyUnsupportedEdgesEvenDuringTheSecondBorrow(int a)
    {
        var p=Program();
        var config=new NormalThrowSettings(a){Pursue=true};
        foreach(int tick in new[]{190,217,264,266,430})
        {
            var run=p.Open(true,config);
            run.StepExact(tick,t=>Tape(t,a,216,true));
            var prior=run.CurrentState;
            var pad=Tape(51,1-a) with {Frame=tick};
            Assert.Throws<NotSupportedException>(()=>run.StepExact(1,_=>pad));
            Assert.Same(prior,run.CurrentState);
            if(tick==190)
                Assert.Throws<NotSupportedException>(()=>run.StepExact(1,i=>Tape(i,a,190)));
        }
    }
}
