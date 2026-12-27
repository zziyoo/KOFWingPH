using System.Text.Json;
using System.Diagnostics;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19TEmptyHitByTests
{
    static object E(string kind,string value,params object[] args)=>new {kind,value,args};
    static object N(int v)=>E("number",v.ToString());
    static object Filter(bool persistent,int ending=3,int stateMask=0,int classMask=0,int duration=1,int slot=0,bool ignore=false)=>
        new {kind="hitby",persistent=1,ignoreHitPause=ignore,
        condition=persistent?N(1):E("binary","<=",E("symbol","time"),N(ending)),
        values=new {slot=N(slot),duration=N(duration),stateMask=N(stateMask),classMask=N(classMask)}};
    static SourceControllerProgram Program(params object[] controls)=>SourceControllerProgram.ParseObject(
        JsonSerializer.SerializeToElement(new {format=1,state=701,animation=801,frameStarts=new[]{0},
            initialStateType="S",initialMoveType="I",initialVariables=new Dictionary<string,int>{{"var(0)",0}},
            attackOwners=Array.Empty<int>(),controllers=controls}),20);
    static SourceObjectDefinition Body(bool filtered,bool always=false,int x=170)=>
        new("body",91,Program(filtered?new[]{Filter(always),Add()}:new[]{Add()}),
            combat:new(24,[new(0,701,801,[new(-5,5,0,30)],[])],spawnX:x));
    static object Add()=>new {kind="varadd",persistent=1,ignoreHitPause=false,condition=N(1),
            values=new Dictionary<string,object>{{"var(0)",N(1)}}};
    static BattleState Start(int x=100)=>new(0,[FighterState.Create(0,1000,-x,Facing.Right),
        FighterState.Create(1,1000,x,Facing.Left)],BattleState.CurrentStateVersion);
    static (BattleSimulation,SourceObjectPlan) Sim(int owner,bool filtered,bool always=false,int x=170)
    {
        var root=R19F44C3ContactResultsTests.Sourced();
        var plan=new SourceObjectPlan([Body(filtered,always,x)],[SourceObjectSpawnRule.OnRoundStart(owner,"body")]);
        return (new(new FightRoster(root,root),new StageDefinition(-640,640,0,1),sourceObjects:plan),plan);
    }
    [Theory][InlineData(0,false)][InlineData(1,false)][InlineData(0,true)][InlineData(1,true)]
    public void EmptyPositiveSlotRejectsOnlyItsOwnContactAndExpiresOnLocalTick(int owner,bool always)
    {
        var (sim,plan)=Sim(owner,true,always);
        var (plain,_)=Sim(owner,false);
        var s=Start();var control=Start();var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
        int first=-1;int accepted=-1;
        for(int f=0;f<16;f++) {
            var attack=f==1?InputBits.LightPunch:0;
            var input=new FrameInput(f,owner==0?0:attack,owner==1?0:attack);
            var r=sim.Step(s,input);s=r.State;
            var rr=sim.Step(replay,input);replay=BattleCheckpoint.Read(BattleCheckpoint.Write(rr.State));
            Assert.Equal(BattleCheckpoint.Write(s),BattleCheckpoint.Write(replay));
            Assert.Equal(r.ObjectContacts.ToArray(),rr.ObjectContacts.ToArray());
            var p=plain.Step(control,input);control=p.State;
            if(p.ObjectContacts.Any(c=>c.Incoming)&&first<0)first=f;
            var actor=Assert.Single(s.SourceObjects!.Instances);
            Assert.Equal(actor.StateTicks,actor.Execution.Variables["var(0)"]);
            if(r.ObjectContacts.Any(c=>c.Incoming)) {
                Assert.Equal(-1,accepted);accepted=f;
                Assert.Equal(11,Assert.Single(r.ObjectContacts).Damage);
                Assert.Equal(13,actor.Combat!.Value.Health);
                Assert.Null(plan.ActiveOwnHitFilter(actor));
            } else if(accepted<0) Assert.Equal(24,actor.Combat!.Value.Health);
            Assert.All(s.Fighters,root=>Assert.Equal(1000,root.Health));
            if(always) {
                if(actor.StateTicks==0)Assert.Null(plan.ActiveOwnHitFilter(actor));
                else Assert.True(plan.ActiveOwnHitFilter(actor)?.EmptyPositive==true);
            }
        }
        Assert.True(first>=1);
        if(always)Assert.Equal(-1,accepted);
        else Assert.True(accepted>first,$"protected {accepted}, control {first}");
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void OwnerRootCanStillBeDamagedWhileTheSlotRemainsActive(int owner)
    {
        var (sim,plan)=Sim(owner,true,true,0);
        var s=Start(25);
        for(int f=0;f<14;f++) {
            var attack=f==1?InputBits.LightPunch:0;
            var r=sim.Step(s,new(f,owner==0?0:attack,owner==1?0:attack));s=r.State;
            var actor=Assert.Single(s.SourceObjects!.Instances);
            if(actor.StateTicks==0)Assert.Null(plan.ActiveOwnHitFilter(actor));
            else Assert.True(plan.ActiveOwnHitFilter(actor)?.EmptyPositive==true);
            Assert.Equal(24,actor.Combat!.Value.Health);
            Assert.Empty(r.ObjectContacts);
        }
        Assert.Equal(989,s.Fighter(owner).Health);
    }

    [Theory][InlineData(1,0,1,0,false)][InlineData(0,1,1,0,false)][InlineData(0,0,2,0,false)]
    [InlineData(0,0,1,1,false)][InlineData(0,0,1,0,true)]
    public void OnlyLiteralEmptySingleOrdinarySlotIsAdmitted(int state,int classes,int duration,int slot,bool ignore)
        =>Assert.Throws<ArgumentException>(()=>Program(Filter(true,stateMask:state,classMask:classes,duration:duration,slot:slot,ignore:ignore)));

    [Theory][InlineData("empty-hitby")][InlineData("empty-hitby-always")]
    public void OriginalImporterWireLoadsIntoActualBattleRoster(string variant)
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string dir=Path.Combine(root,"build/validation/r19t-empty-hitby",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/runtime_acceptance.py","--out",dir,"--phase-exit",
            "--full-combat","--object-hitdef","--root-clock","--actor-filter",variant})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)!;
        var output=proc.StandardOutput.ReadToEnd();var errors=proc.StandardError.ReadToEnd();
        Assert.True(proc.WaitForExit(90000)&&proc.ExitCode==0,output+errors);
        string Read(string name)=>File.ReadAllText(Path.Combine(dir,"generated",name));
        var fighter=FighterDataLoader.Load(Read("fighter.json"));
        var doc=new SourceObjectPlanDocument(fighter,Read("source-object-plan.json"),variant);
        var roster=new FightRoster(fighter,fighter);
        var plan=SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster);
        Assert.NotNull(new BattleSimulation(roster,sourceObjects:plan));
    }

    [Fact]
    public void MultipleWritersAndNoncontactUnobservedClaimsStillFailClosed()
    {
        Assert.Throws<ArgumentException>(()=>Program(Filter(true),Filter(false)));
        Assert.Throws<ArgumentException>(()=>new SourceObjectDefinition("logic",92,Program(Filter(true)),persistentLifetime:true));
    }
}
