using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Collections.Concurrent;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;
public sealed class R19F46UnifiedTransferTests(Xunit.Abstractions.ITestOutputHelper receipt)
{
    static readonly string Root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
    static readonly ConcurrentDictionary<(bool Owner,int Stop,bool Early,bool Observe,bool ReturnHurtbox), Lazy<SourceObjectPlanDocument>> Cache=new();
    static SourceObjectPlanDocument Build(bool owner,int stop,bool early=false,bool observe=false,bool returnHurtbox=false)=>Cache.GetOrAdd((owner,stop,early,observe,returnHurtbox),k=>new Lazy<SourceObjectPlanDocument>(()=>{
        string folder=Path.Combine(Root,"build/validation/f46",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=Root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/target_state_acceptance.py","--out",folder,"--hitstop",k.Stop.ToString()})info.ArgumentList.Add(arg);
        if(k.Owner)info.ArgumentList.Add("--owner");if(k.Early)info.ArgumentList.Add("--early-rehit");
        if(k.Observe)info.ArgumentList.Add("--observe-state");if(k.ReturnHurtbox)info.ArgumentList.Add("--return-hurtbox");
        using var p=Process.Start(info)!;var o=p.StandardOutput.ReadToEndAsync();var e=p.StandardError.ReadToEndAsync();
        Assert.True(p.WaitForExit(60000));Assert.True(p.ExitCode==0,o.Result+e.Result);
        var path=Path.Combine(folder,"generated");
        return new(FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(path,"fighter.json")),"F46 original").Definition,
            File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"F46 original");
    })).Value;
    [Theory] [InlineData(0,false,0)] [InlineData(1,false,0)] [InlineData(0,true,0)] [InlineData(1,true,0)]
    [InlineData(0,false,7)] [InlineData(1,false,7)]
    public void RealContactDispatchRunsIssuerCorpusAndSelfStateReturnsToActualRecipient(int seat,bool guard,int hitstop)
    {
        var donor=Build(true,hitstop);var receiver=Build(false,hitstop);
        var a=seat==0?donor:receiver;var b=seat==1?donor:receiver;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,recordTargetAcquisitions:true);
        var s=R19F44C1ObjectHitStatesTests.Start(seat);int selected=-1;bool first=false,second=false,returned=false,observed=false,waited=false;
        var baseline=new List<BattleStepResult>();var cuts=new List<(int Frame,byte[] Saved)>();var phases=new HashSet<string>();
        for(int t=0;t<33;t++){
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0,guard?(seat==0?InputBits.Right:InputBits.Left):0);
            var outcome=sim.Step(s,input);var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);
            Assert.Equal(BattleCheckpoint.Write(outcome.State),BattleCheckpoint.Write(replay.State));
            Assert.Equal(outcome.TargetAcquisitions.ToArray(),replay.TargetAcquisitions.ToArray());
            baseline.Add(outcome);s=outcome.State;
            if(s.SourceTargets?.Count==3 && selected<0)
                selected=SourceTargetRelations.SelectForController(s,SourceTargetRelations.Identity(s,seat),27,1).Single().InstanceId;
            if(s.Fighter(seat).SourceAction?.Variables.GetValueOrDefault("var(8)")==8820)observed=true;
            if(selected<0)continue;
            var o=s.SourceObjects!.Instances.Single(i=>i.InstanceId==selected);
            if(outcome.TargetAcquisitions.Any(x=>x.TargetInstanceId==selected && x.HitDefController is not null) && !observed) {
                Assert.Equal(guard,outcome.TargetAcquisitions.Single(x=>x.TargetInstanceId==selected).Blocked);
                Assert.Equal(guard?40:29,o.Combat!.Value.Health);
            }
            Assert.Equal(1-seat,o.OwnerSeat);int mark=o.Execution.Variables["var(0)"];
            if(o.Flow?.BorrowedCorpus is not null){
                var pose=plan.CombatPoses(s).Single(p=>p.InstanceId==selected);Assert.Equal(1-seat,pose.OwnerSeat);
                Assert.Empty(pose.AttackBoxes);Assert.Empty(pose.HurtBoxes);
            }
            if(o.StateNumber==8820 && mark==4100){first=true;Assert.Equal(seat,o.Flow!.Value.StateOwnerSeat);}
            if(o.StateNumber==8821 && mark==4200){second=true;Assert.Equal(seat,o.Flow!.Value.StateOwnerSeat);}
            if(second&&o.StateNumber==801&&mark==2881){returned=true;Assert.Equal(1-seat,o.Flow!.Value.StateOwnerSeat);}
            if(o.PendingTransfer is not null){Assert.Equal(seat,o.PendingTransfer.Seat);Assert.False(first);waited=true;}
            foreach(string phase in new[]{o.PendingTransfer is not null?"pending":"",first&&!second?"borrowed-1":"",
                second&&!returned?"borrowed-2":"",returned?"returned":""})
                if(phase!="" && phases.Add(phase))cuts.Add((t+1,BattleCheckpoint.Write(s)));
            Assert.DoesNotContain(s.SourceObjects!.Instances.Where(x=>x.InstanceId!=selected),x=>x.Flow?.BorrowedCorpus is not null || x.PendingTransfer is not null);
        }
        Assert.Contains(baseline.SelectMany(x=>x.TargetAcquisitions),x=>x.TargetInstanceId==selected&&x.Blocked==guard);
        Assert.True(observed&&first&&second&&returned,$"phase {observed}/{first}/{second}/{returned}; chosen={selected}");
        if(hitstop>0)Assert.True(waited);
        Assert.Equal(hitstop>0?4:3,cuts.Count);
        receipt.WriteLine($"F46 restored-to-tail: {cuts.Sum(c=>baseline.Count-c.Frame)} frames across {cuts.Count} cuts");
        foreach(var (frame,saved) in cuts){
            var restored=BattleCheckpoint.Read(saved);var fresh=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,recordTargetAcquisitions:true);
            for(int t=frame;t<baseline.Count;t++){
                var expected=baseline[t];var actual=fresh.Step(restored,expected.Input);restored=actual.State;
                Assert.Equal(BattleCheckpoint.Write(expected.State),BattleCheckpoint.Write(restored));
                Assert.Equal(expected.Contacts.ToArray(),actual.Contacts.ToArray());Assert.Equal(expected.Events.ToArray(),actual.Events.ToArray());
                Assert.Equal(expected.ObjectContacts.ToArray(),actual.ObjectContacts.ToArray());
                Assert.Equal(expected.TargetAcquisitions.ToArray(),actual.TargetAcquisitions.ToArray());
            }
        }
    }
    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void ReturnedOwnAirDeterminesActualRehit(int seat,bool positive)
    {
        var d=Build(true,7);var r=Build(false,7,returnHurtbox:positive);
        var a=seat==0?d:r;var b=seat==1?d:r;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,recordTargetAcquisitions:true);
        var before=R19F44C1ObjectHitStatesTests.Start(seat);
        int selected=-1;bool returned=false,connected=false,advancedAir=false;
        for(int t=0;t<26;t++) {
            var input=R19F44C1ObjectHitStatesTests.Input(before,seat,t==2?InputBits.LightPunch:0);
            var result=sim.Step(before,input);
            var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(before)),input);
            Assert.Equal(BattleCheckpoint.Write(result.State),BattleCheckpoint.Write(replay.State));
            Assert.Equal(result.ObjectContacts.ToArray(),replay.ObjectContacts.ToArray());
            if(selected<0)selected=result.State.SourceObjects!.Instances.SingleOrDefault(o=>o.PendingTransfer is not null)?.InstanceId??-1;
            if(selected>=0) {
                var receiver=result.State.SourceObjects!.Instances.Single(o=>o.InstanceId==selected);
                if(receiver.StateNumber==801 && receiver.Execution.Variables["var(0)"]==2881) {
                    var pose=plan.CombatPoses(result.State).Single(p=>p.InstanceId==selected);
                    Assert.Equal(801,pose.Animation);Assert.Equal(1-seat,receiver.Flow!.Value.StateOwnerSeat);
                    if(!returned){returned=true;Assert.Empty(pose.HurtBoxes);Assert.Equal(29,receiver.Combat!.Value.Health);}
                    else advancedAir|=pose.AnimationTick>0;
                }
                if(returned && result.ObjectContacts.Any(x=>x.InstanceId==selected && x.Damage==13))connected=true;
                if(!positive && returned)Assert.Equal(29,receiver.Combat!.Value.Health);
            }
            before=result.State;
        }
        Assert.True(returned);
        if(!positive)Assert.True(advancedAir);
        Assert.Equal(positive,connected);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void OwnGlobalSeesPendingStateNumberWithoutExecutingFrozenBody(int seat)
    {
        var d=Build(true,7);var r=Build(false,7,observe:true);
        var a=seat==0?d:r;var b=seat==1?d:r;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,recordTargetAcquisitions:true);
        var before=R19F44C1ObjectHitStatesTests.Start(seat);
        int pending=0;bool old=false,active=false,returned=false;
        for(int t=0;t<24;t++) {
            var input=R19F44C1ObjectHitStatesTests.Input(before,seat,t==2?InputBits.LightPunch:0);
            var result=sim.Step(before,input).State;
            Assert.Equal(BattleCheckpoint.Write(result),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(before)),input).State));
            var previous=before.SourceObjects?.Instances.SingleOrDefault(x=>x.OwnerSeat==1-seat);
            var receiver=result.SourceObjects!.Instances.Single(o=>o.OwnerSeat==1-seat);
            int observed=result.SourceObjects.RootVariables![1-seat].GetValueOrDefault("var(10)");
            if(receiver.PendingTransfer is not null) {
                Assert.Equal(5000,receiver.StateNumber);
                Assert.Null(receiver.Flow?.BorrowedCorpus);
                Assert.NotEqual(4100,receiver.Execution.Variables["var(0)"]);
                if(previous?.PendingTransfer is not null){pending++;Assert.Equal(8820,observed);}
                else {
                    // The owner global ran before this frame's root action; it must not see the future request.
                    Assert.Equal(5000,observed);
                    Assert.Equal(8820,result.Fighter(seat).SourceAction!.Variables["var(8)"]);
                }
            }
            old|=observed==5000;
            active|=receiver.StateNumber==8820 && receiver.Execution.Variables["var(0)"]==4100;
            returned|=receiver.StateNumber==801 && receiver.Execution.Variables["var(0)"]==2881;
            before=result;
        }
        Assert.True(pending>=3&&old&&active&&returned);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void AnExecutedWhiffHasNoReceiverOrTransfer(int seat){
        var donor=Build(true,0);var receiver=Build(false,0);var a=seat==0?donor:receiver;var b=seat==1?donor:receiver;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,recordTargetAcquisitions:true);
        var s=new BattleState(0,[FighterState.Create(0,1000,-262,Facing.Right),FighterState.Create(1,1000,262,Facing.Left)],BattleState.CurrentStateVersion);
        bool started=false;
        for(int t=0;t<24;t++){
            var result=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0));s=result.State;
            started|=s.Fighter(seat).IsInMove;
            Assert.Empty(result.TargetAcquisitions);Assert.True(s.SourceTargets is null || s.SourceTargets.Count==0);
            Assert.DoesNotContain(s.SourceObjects!.Instances,x=>x.Flow?.BorrowedCorpus is not null || x.PendingTransfer is not null);
        }
        Assert.True(started);
    }

    [Fact] public void UnboundRootRejectsAtGameConstruction(){
        var donor=Build(true,0);var receiver=Build(false,0);
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(new FightRoster(donor.Fighter,receiver.Fighter)));
    }

    [Theory] [InlineData("unpaired")] [InlineData("differentCoord")] [InlineData("missingReturn")] [InlineData("phantomBody")] [InlineData("unprovedAir")] [InlineData("missingCollisionTimeline")] [InlineData("mismatchedElements")]
    public void ForgedPairCannotReachGame(string fault){
        var donor=Build(true,0);var receiver=Build(false,0);
        var d=JsonNode.Parse(donor.Json)!.AsObject();var r=JsonNode.Parse(receiver.Json)!.AsObject();
        if(fault=="unpaired")r.Remove("targetStateDomain");
        if(fault=="unprovedAir")r["targetStateDomain"]!["emptyReceiverAnimations"]=new JsonArray();
        if(fault=="missingCollisionTimeline")r["targetStateDomain"]!["receiverHurtboxes"]!.AsArray().RemoveAt(0);
        if(fault=="mismatchedElements")r["targetStateDomain"]!["receiverHurtboxes"]![0]!["elements"]!.AsArray().Add(new JsonArray());
        if(fault=="differentCoord")r["targetStateDomain"]!["localCoord"]![0]=640;
        if(fault=="missingReturn")d["targetStateDomain"]!["bindings"]![0]!["returns"]![0]=9999;
        if(fault=="phantomBody")d["targetStateDomain"]!["bindings"]![0]!["states"]!.AsArray().Add(9911);
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(donor with {Json=d.ToJsonString()},receiver with {Json=r.ToJsonString()})!.ForRoster(new FightRoster(donor.Fighter,receiver.Fighter)));
    }
    [Theory] [InlineData(0)] [InlineData(1)]
    public void ANewActualHitBeforeInitializationSupersedesPendingTransfer(int seat){
        var d=Build(true,7,true);var r=Build(false,7,true);var a=seat==0?d:r;var b=seat==1?d:r;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,recordTargetAcquisitions:true);
        var s=R19F44C1ObjectHitStatesTests.Start(seat);int id=-1;bool interrupted=false;
        for(int t=0;t<22;t++){
            var z=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0));s=z.State;
            var pending=s.SourceObjects!.Instances.SingleOrDefault(o=>o.PendingTransfer is not null);
            if(pending is not null)id=pending.InstanceId;
            if(id<0)continue;
            var o=s.SourceObjects.Instances.Single(x=>x.InstanceId==id);
            if(z.TargetAcquisitions.Any(x=>x.TargetInstanceId==id)&&o.PendingTransfer is null&&o.StateNumber==5000)interrupted=true;
            Assert.Null(o.Flow?.BorrowedCorpus);Assert.NotEqual(4100,o.Execution.Variables["var(0)"]);
        }
        Assert.True(interrupted);
    }
    [Theory] [InlineData(false)] [InlineData(true)]
    public void HandWrittenProgramCannotRemoveOrRedirectHelperProof(bool wrongIndex){
        var f=Build(true,0).Fighter;var m=f.Moves.Single(x=>x.SourceProgram?.Controllers.Any(c=>c.Kind=="targetstate")==true);
        var root=JsonNode.Parse(m.SourceProgram!.ToJson())!;
        var c=root["controllers"]!.AsArray().Single(x=>(string?)x!["kind"]=="targetstate")!;
        if(wrongIndex)c["values"]!["index"]!["value"]="0";
        else c["condition"]=new JsonObject {["kind"]="number",["value"]="1",["args"]=new JsonArray()};
        using var doc=System.Text.Json.JsonDocument.Parse(root.ToJsonString());
        Assert.Throws<ArgumentException>(()=>SourceControllerProgram.Parse(doc.RootElement,m.Attacks.Count,m.SourceProgram.TotalFrames));
    }
    [Theory] [InlineData(true)] [InlineData(false)]
    public void TransferSnapshotsRequireTheirFeatureAndTheActualPairedCorpus(bool pending){
        int stop=pending?7:0;var d=Build(true,stop);var r=Build(false,stop);
        var roster=new FightRoster(d.Fighter,r.Fighter);var plan=SourceObjectPlanLoader.Load(d,r)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,recordTargetAcquisitions:true);
        var s=R19F44C1ObjectHitStatesTests.Start(0);
        for(int t=0;t<22;t++){
            s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0,t==2?InputBits.LightPunch:0)).State;
            var pick=s.SourceObjects!.Instances.SingleOrDefault(o=>pending?o.PendingTransfer is not null:o.Flow?.BorrowedCorpus is not null);
            if(pick is null)continue;
            var wire=BattleCheckpoint.Write(s);var v=JsonNode.Parse(wire)!;
            v["Format"]=(int)v["Format"]!-160000;
            Assert.Throws<System.Text.Json.JsonException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(v.ToJsonString())));
            v=JsonNode.Parse(wire)!;
            var record=v["SourceObjects"]!["Instances"]!.AsArray().Single(i=>(int)i!["InstanceId"]! == pick.InstanceId)!;
            if(pending)record["PendingTransfer"]!["Corpus"]="unlinked-corpus";
            else record["Flow"]!["BorrowedCorpus"]="unlinked-corpus";
            var bad=BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(v.ToJsonString()));
            var ex=Record.Exception(()=>sim.Step(bad,R19F44C1ObjectHitStatesTests.Input(bad,0)));
            Assert.True(ex is ArgumentException or InvalidOperationException,ex?.Message);return;
        }
        Assert.Fail("No genuine transfer checkpoint.");
    }
    [Fact] public void AlreadyLinkedPlanCannotBeReusedWithAnotherSameNumberedFighter(){
        var d=Build(true,0);var r=Build(false,0);var other=Build(true,7);
        var plan=SourceObjectPlanLoader.Load(d,r)!.ForRoster(new FightRoster(d.Fighter,r.Fighter));
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(new FightRoster(other.Fighter,r.Fighter),sourceObjects:plan));
    }
}
