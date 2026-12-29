using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F47ActorCorpusTests
{
    private static readonly string Root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
    private static readonly ConcurrentDictionary<(bool Actor,bool GuardEntry,bool Scalar),Lazy<SourceObjectPlanDocument>> Products=new();
    private static SourceObjectPlanDocument Build(bool actor,bool guardEntry=false,bool scalar=false)=>Products.GetOrAdd((actor,guardEntry,scalar),key=>new(()=>{
        string output=Path.Combine(Root,"build/validation/f47",Guid.NewGuid().ToString("N"));
        var psi=new ProcessStartInfo("python"){WorkingDirectory=Root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/actor_corpus_acceptance.py","--out",output})psi.ArgumentList.Add(arg);
        if(key.Scalar){psi.ArgumentList.Add("--coord");psi.ArgumentList.Add("320");}
        if(key.Actor)psi.ArgumentList.Add("--actor");
        if(key.GuardEntry)psi.ArgumentList.Add("--guard-entry");
        using var p=Process.Start(psi)!;var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
        Assert.True(p.WaitForExit(60000));Assert.True(p.ExitCode==0,stdout.Result+stderr.Result);
        string generated=Path.Combine(output,"generated");
        Assert.True(File.Exists(Path.Combine(generated,"source-object-plan.json")),File.ReadAllText(Path.Combine(generated,"import-report.json")));
        return new(FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(generated,"fighter.json")),"F47 original").Definition,
            File.ReadAllText(Path.Combine(generated,"source-object-plan.json")),"F47 original");
    })).Value;

    [Theory]
    [InlineData(0,"hit")] [InlineData(1,"hit")]
    [InlineData(0,"guard")] [InlineData(1,"guard")]
    [InlineData(0,"whiff")] [InlineData(1,"whiff")]
    [InlineData(0,"interrupted")] [InlineData(1,"interrupted")]
    [InlineData(0,"A-back-hit")] [InlineData(1,"A-back-hit")]
    [InlineData(0,"authored-guard")] [InlineData(1,"authored-guard")]
    [InlineData(0,"trade")] [InlineData(1,"trade")]
    public void SameAuthoredObjectAttacksReceivesAndReturnsThroughItsOwnStateGraph(int owner,string mode) =>
        RunAuthoredGraph(owner,mode,false);

    [Theory] [InlineData(0)] [InlineData(1)]
    public void R19F52ScalarDefinitionOwnsRealAttackAndHitRecovery(int owner) =>
        RunAuthoredGraph(owner,"trade",true);

    private static void RunAuthoredGraph(int owner,string mode,bool scalar)
    {
        var actor=Build(true,mode=="authored-guard",scalar);var rival=Build(false);
        var a=owner==0?actor:rival;var b=owner==1?actor:rival;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        BattleSimulation Simulation()=>new(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,recordTargetAcquisitions:true);
        var sim=Simulation();var before=mode=="whiff"?new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion):R19F44C1ObjectHitStatesTests.Start(1-owner);
        bool incoming=mode is "interrupted" or "A-back-hit" or "authored-guard" or "trade";
        bool simultaneous=false;
        int id=0,created=-1,firstOutgoing=-1,lastOutgoingEntry=-1,contacts=0,received=0;
        bool preactivation=false,sawH=false,returned=false,sawOwnStop=false,sawTarget=false,sawGuardState=false;
        var frames=new List<BattleStepResult>();var cuts=new List<(int Frame,byte[] Bytes)>();var phases=new HashSet<string>();
        for(int t=0;t<59;t++) {
            InputBits my=mode is "A-back-hit" or "authored-guard"?(owner==0?InputBits.Left:InputBits.Right):0;
            InputBits other=mode=="guard"?(owner==0?InputBits.Right:InputBits.Left):incoming&&t==(mode=="trade"?4:2)?InputBits.LightPunch:0;
            var input=R19F44C1ObjectHitStatesTests.Input(before,owner,my,other);
            var result=sim.Step(before,input);var step=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(before)),input);
            Assert.Equal(BattleCheckpoint.Write(result.State),BattleCheckpoint.Write(step.State));
            Assert.Equal(result.ObjectContacts.ToArray(),step.ObjectContacts.ToArray());
            frames.Add(result);var state=result.State;
            var obj=state.SourceObjects!.Instances.Single(i=>i.OwnerSeat==owner);
            if(id==0){id=obj.InstanceId;created=obj.CreatedFrame;}
            Assert.Equal(id,obj.InstanceId);Assert.Equal(created,obj.CreatedFrame);Assert.Equal(owner,obj.Flow!.Value.StateOwnerSeat);
            var pose=plan.CombatPoses(state).Single(p=>p.InstanceId==id);
            if(obj.StateNumber==820 && obj.StateTicks<5){preactivation=true;Assert.Equal("A",obj.Execution.MoveType);Assert.Empty(pose.AttackBoxes);Assert.Equal(820,obj.Execution.Variables["var(1)"]);}
            if(obj.StateNumber==120){sawGuardState=true;Assert.Equal("I",obj.Execution.MoveType);}
            if(obj.StateNumber is 5000 or 150){sawH=true;Assert.Equal("H",obj.Execution.MoveType);Assert.Empty(pose.AttackBoxes);}
            if(sawH && obj.StateNumber==801){returned=true;Assert.Equal("I",obj.Execution.MoveType);Assert.Equal(801,obj.Execution.Variables["var(0)"]);}
            sawOwnStop|=obj.Combat!.Value.HitstopRemaining>0;
            var receivedThisStep=result.ObjectContacts.Where(x=>x.InstanceId==id).ToArray();
            simultaneous|=receivedThisStep.Any(c=>c.Incoming)&&receivedThisStep.Any(c=>!c.Incoming);
            foreach(var receipt in receivedThisStep) {
                if(receipt.Incoming) {
                    received++;Assert.True(incoming);Assert.Equal(mode=="authored-guard",receipt.Blocked);
                    Assert.Equal(receipt.Blocked?0:11,receipt.Damage);Assert.Equal(receipt.Blocked?150:5000,obj.StateNumber);
                }else{
                    contacts++;if(firstOutgoing<0)firstOutgoing=t;
                    Assert.Equal(mode=="guard",receipt.Blocked);
                    var fact=Assert.Single(result.TargetAcquisitions,r=>r.AttackerInstanceId==id && r.TargetSeat==1-owner);
                    Assert.Equal(1,fact.HitDefController);
                    var executing=receipt is {Incoming:false} && obj.Execution.MoveType=="H"?before.SourceObjects!.Instances.Single(i=>i.InstanceId==id):obj;
                    Assert.Equal(executing.Execution.StartedFrame,fact.AttackStartFrame);
                    Assert.NotEqual(lastOutgoingEntry,fact.AttackStartFrame);lastOutgoingEntry=fact.AttackStartFrame;
                }
            }
            sawTarget|=state.SourceTargets?.Any(r=>r.Attacker.InstanceId==id && r.HitId==61)==true;
            string phase=obj.StateNumber==820?obj.Combat.Value.HitstopRemaining>0?"A-stop":obj.Execution.ActiveHitDef>=0?"A-active":"A-pre":sawH?returned?"returned":"H":"idle";
            if(phases.Add(phase))cuts.Add((t+1,BattleCheckpoint.Write(state)));
            before=state;
        }
        Assert.True(preactivation);
        Assert.Equal(incoming?1:0,received);
        Assert.Equal(mode=="authored-guard",sawGuardState);
        if(mode=="whiff"){Assert.Equal(0,contacts);Assert.False(sawTarget);}
        else {Assert.True(contacts>=2,$"Expected two real independent activations; got {contacts}");Assert.True(sawTarget&&sawOwnStop);}
        if(incoming){Assert.True(sawH&&returned&&(mode=="trade"?firstOutgoing<10:firstOutgoing>10));Assert.Equal(mode=="authored-guard"?40:29,before.SourceObjects!.Instances.Single(i=>i.InstanceId==id).Combat!.Value.Health);}
        Assert.Equal(mode=="trade",simultaneous);
        Assert.Equal(1000-contacts*(mode=="guard"?1:7),before.Fighter(1-owner).Health);
        foreach(var (cursor,bytes) in cuts){
            var restored=BattleCheckpoint.Read(bytes);var replay=Simulation();
            for(int i=cursor;i<frames.Count;i++){
                var actual=replay.Step(restored,frames[i].Input);restored=actual.State;
                Assert.Equal(BattleCheckpoint.Write(frames[i].State),BattleCheckpoint.Write(restored));
                Assert.Equal(frames[i].ObjectContacts.ToArray(),actual.ObjectContacts.ToArray());
                Assert.Equal(frames[i].TargetAcquisitions.ToArray(),actual.TargetAcquisitions.ToArray());
            }
        }
    }

    [Fact]
    public void AuthoredAStartupCheckpointCannotRemoveItsFormatFeature()
    {
        var actor=Build(true);var rival=Build(false);var roster=new FightRoster(actor.Fighter,rival.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(actor,rival)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(1);
        for(int i=0;i<8;i++){
            s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0)).State;
            if(!s.SourceObjects!.Instances.Any(o=>o.OwnerSeat==0&&o.Execution.MoveType=="A"&&o.Execution.ActiveHitDef<0))continue;
            var data=JsonNode.Parse(BattleCheckpoint.Write(s))!;
            Assert.True((int)data["Format"]!>=320000);
            data["Format"]=(int)data["Format"]!-320000;
            Assert.Throws<System.Text.Json.JsonException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(data.ToJsonString())));
            return;
        }
        Assert.Fail("The authored A state did not enter its real preactivation window.");
    }

    [Fact]
    public void MissingAuthoredAttackBindingIsRejectedBeforeBattle()
    {
        var actor=Build(true);var rival=Build(false);
        var bad=JsonNode.Parse(actor.Json)!;
        bad["definitions"]![0]!["stateCombat"]!.AsArray().RemoveAt(0);
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(actor with {Json=bad.ToJsonString()},rival));
    }
}
