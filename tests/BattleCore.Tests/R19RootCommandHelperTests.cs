using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19RootCommandHelperTests
{
    internal static RootReversalPlan Plan(int seat, bool twoHelpers=true)
    {
        // A real press and hit create the root's busy window; no externally
        // injected command flag, variable, or attack history.
        var jab = new MoveDefinition("Jab", "jab", 6, 1, 13, MoveAllowedStates.Standing,
            [new AttackDefinition(60,40,32,30,damage:10,hitstopFrames:10)]);
        var idleStrike = new MoveDefinition("Peer", "peer", 6,1,14,MoveAllowedStates.Standing,
            [new AttackDefinition(60,40,32,30,damage:10)]);
        var a = new FighterDefinition("North", [
            new CommandDefinition("jab", [], InputBits.HeavyPunch),
            new CommandDefinition("motion", [CommandDirection.Down,CommandDirection.DownForward,CommandDirection.Forward],
                InputBits.LightPunch, maxSequenceFrames:15, buttonToleranceFrames:0,
                bufferLifetimeFrames:10, matchHeldMotion:true, matchCompletedMotion:true, matchInitialCardinalRelease:true)], [jab]);
        var b = new FighterDefinition("South", [new CommandDefinition("peer", [], InputBits.HeavyPunch)], [idleStrike]);
        var command = new RootCommandHelperPlan("motion", 30, 10, 10, twoHelpers ? [new(10000,0),new(31250,29)] : [new(10000,0)]);
        var bank = new RootBank(12,[new("Jab",200,200)],[new(1100,false,1100)],
            minus1:[new RootBufferedRoute(19,1100)],commandHelpers:command);
        var peer = new RootBank(3,[new("Peer",100,100)],[]);
        return seat == 0 ? new(new(a,b),bank,peer) : new(new(b,a),peer,bank);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PhysicalMotionDuringHitstopReachesRootAfterCommandExpires(int seat)
    {
        var plan=Plan(seat);
        var s=new BattleState(0,[FighterState.Create(0,1000,-40,Facing.Right),
            FighterState.Create(1,1000,40,Facing.Left)],BattleState.CurrentStateVersion);
        var sim=BattleSimulation.ForRootReversal(plan);
        var fwd=seat==0?InputBits.Right:InputBits.Left;
        var writes=new List<(int Tick,int Helper,int Value)>();
        int? route=null;
        const int intro=385;
        for(int t=-intro;t<=40;t++)
        {
            var input=t switch {8=>InputBits.HeavyPunch,15=>InputBits.Down,
                16=>InputBits.Down|fwd,17=>fwd,18=>InputBits.LightPunch,_=>InputBits.None};
            var packet=seat==0?new FrameInput(s.Frame,input,0):new FrameInput(s.Frame,0,input);
            var other=BattleSimulation.ForRootReversal(plan).Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),packet);
            var next=sim.Step(s,packet);
            Assert.Equal(BattleCheckpoint.Write(next.State),BattleCheckpoint.Write(other.State));
            s=next.State;
            var buffer=s.Fighter(seat).RootReversal!.CommandHelpers!;
            if(t==-intro)Assert.Single(buffer.Instances);
            if(t==-intro+29)Assert.Equal(new[]{10000,31250},buffer.Instances.Select(x=>x.Id));
            if(t==14)Assert.Contains(next.Events,e=>e.Type==BattleEventType.Hit);
            foreach(var w in next.RootTraces![seat].ParentWrites??[])
                writes.Add((t,w.Helper,w.Value));
            if(t==18)Assert.Equal(30,buffer.ParentValue);
            if(t==28)Assert.Equal(0,buffer.ParentValue);
            if(t==29)Assert.Equal(30,buffer.ParentValue);
            if (t >= 14)
            {
                // Independently extracted from both D8 native traces, not inputs.
                int remaining = t < 18 ? 0 : t <= 24 ? 12 : Math.Max(0,36-t);
                int timer = t < 18 || t == 28 ? 0 : t < 28 ? t-17 : t < 39 ? t-28 : 0;
                int parent = timer > 0 ? 30 : 0;
                Assert.Equal(remaining,buffer.CommandRemaining);
                Assert.Equal(parent,buffer.ParentValue);
                Assert.Equal(new[]{parent,parent},buffer.Instances.Select(x=>x.LocalValue));
                Assert.Equal(new[]{timer,t>=39?10:timer},buffer.Instances.Select(x=>x.Timer));
                if (t==39) Assert.Contains(next.RootTraces![seat].Gates,
                    g=>g.Index==19 && g.Result=="command-expired" && g.Read==30);
            }
            if(t==38)Assert.True(s.Fighter(seat).RootReversal!.Ctrl,$"move={s.Fighter(seat).MoveId} phase={s.Fighter(seat).PhaseRemainingFrames} root={s.Fighter(seat).RootReversal!.Number}");
            if(s.Fighter(seat).RootReversal!.Number==1100 && !route.HasValue)route=t;
        }
        Assert.Equal(new[]{(18,10000,30),(28,10000,0),(28,31250,30),(28,31250,0),(29,10000,30),(39,10000,0)}, writes);
        Assert.Equal(39,route);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MissingMotionCannotSelectRouteAndMissingChildCannotRestore(int seat)
    {
        var plan=Plan(seat);
        var s=new BattleState(0,[FighterState.Create(0,1000,-40,Facing.Right),
            FighterState.Create(1,1000,40,Facing.Left)],BattleState.CurrentStateVersion);
        var sim=BattleSimulation.ForRootReversal(plan);
        for(int tick=0;tick<41;tick++)
        {
            // Only punches, no three-direction motion.
            var bits=tick==8?InputBits.HeavyPunch:tick==18?InputBits.LightPunch:InputBits.None;
            var result=sim.Step(s,seat==0?new(s.Frame,bits,0):new(s.Frame,0,bits));
            s=result.State;
            Assert.Equal(0,s.Fighter(seat).RootReversal!.CommandHelpers!.ParentValue);
            Assert.NotEqual(1100,s.Fighter(seat).RootReversal!.Number);
        }
        var original=s.Fighter(seat).RootReversal!;
        var helper=original.CommandHelpers!;
        Assert.Equal(2,helper.Instances.Count);
        foreach (var changed in new[] {
            new RootCommandHelperState(0,0,-1,helper.Instances.Take(1).ToArray()),
            new RootCommandHelperState(0,0,-1,helper.Instances.Select((x,i)=>i==0?x with{Time=x.Time-1}:x).ToArray()),
            new RootCommandHelperState(0,13,20,helper.Instances)
        })
        {
            var actors=s.Fighters.ToArray();
            actors[seat]=actors[seat] with{RootReversal=original with {CommandHelpers=changed}};
            var bad=new BattleState(s.Frame,actors,s.StateVersion);
            Assert.Throws<ArgumentException>(()=>sim.Step(bad,FrameInput.Empty(bad.Frame)));
        }
        // Binding to the one-instance plan cannot restore a two-instance checkpoint.
        Assert.Throws<ArgumentException>(()=>BattleSimulation.ForRootReversal(Plan(seat,false))
            .Step(s,FrameInput.Empty(s.Frame)));
    }
}
