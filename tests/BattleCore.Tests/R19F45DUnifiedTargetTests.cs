using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using Xunit.Abstractions;
using static NewKOF.BattleCore.Tests.R19F44C1ObjectHitStatesTests;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F45DUnifiedTargetTests
{
    private readonly ITestOutputHelper _output;
    public R19F45DUnifiedTargetTests(ITestOutputHelper output)=>_output=output;
    void ReplayCuts(BattleSimulation sim,IReadOnlyList<BattleState> states,IReadOnlyList<BattleStepResult> steps)
    {
        int frames=0;
        foreach(int cut in new[]{0,1,2,3,4,5,6,7,8,9,12,20,22,29,30,31,32,33,34,35,36,37,40,44,45,46,47,48,50,54,55,60}.Where(c=>c<steps.Count)){
            var replay=BattleCheckpoint.Read(BattleCheckpoint.Write(states[cut]));
            for(int t=cut;t<steps.Count;t++){
                var a=sim.Step(replay,steps[t].Input);var expected=steps[t];
                Assert.Equal(BattleCheckpoint.Write(expected.State),BattleCheckpoint.Write(a.State));
                Assert.Equal(expected.Events.ToArray(),a.Events.ToArray());Assert.Equal(expected.Contacts.ToArray(),a.Contacts.ToArray());
                Assert.Equal(expected.ObjectContacts.ToArray(),a.ObjectContacts.ToArray());Assert.Equal(expected.TargetAcquisitions.ToArray(),a.TargetAcquisitions.ToArray());
                replay=a.State;frames++;
            }
        }
        _output.WriteLine($"F45_CONTINUATION_FRAMES={frames}");
    }
    static readonly string Root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
    static readonly ConcurrentDictionary<string,Lazy<string>> Generated=new();
    internal static string Generate(bool actor=false,int copies=2,int hp=40,bool immune=false,bool selectFilter=false)
    {
        string key=$"{actor}-{copies}-{hp}-{immune}-{selectFilter}";
        return Generated.GetOrAdd(key,_=>new Lazy<string>(()=>{
            string output=Path.Combine(Root,"build/validation/f45",$"original-{key}-{Guid.NewGuid():N}");
            var info=new ProcessStartInfo("python") {WorkingDirectory=Root,RedirectStandardOutput=true,RedirectStandardError=true};
            foreach(var arg in new[]{"tools/R19F/target_acceptance.py","--out",output,"--copies",copies.ToString(),"--hp",hp.ToString()})info.ArgumentList.Add(arg);
            if(actor)info.ArgumentList.Add("--actor");if(immune)info.ArgumentList.Add("--immune");if(selectFilter)info.ArgumentList.Add("--select-filter");
            using var process=Process.Start(info)!;var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
            Assert.True(process.WaitForExit(60000),"Original source importer exceeded 60 seconds");
            Assert.True(process.ExitCode==0,stdout.GetAwaiter().GetResult()+stderr.GetAwaiter().GetResult());
            return Path.Combine(output,"generated");
        })).Value;
    }
    internal static BattleSimulation Game(int seat,bool actor=false,int copies=2,int hp=40,bool dual=false,bool immune=false,bool selectFilter=false,Action<FighterDefinition,SourceObjectPlan>? inspect=null)
    {
        var path=Generate(actor,copies,hp,immune,selectFilter);
        var f=FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(path,"fighter.json")),"original TargetWorkshop").Definition;
        var roster=new FightRoster(f,f);
        var doc=new SourceObjectPlanDocument(f,File.ReadAllText(Path.Combine(path,"source-object-plan.json")),"original TargetWorkshop plan");
        int owner=actor && !immune?seat:1-seat;
        var plan=SourceObjectPlanLoader.Load(dual||owner==0?doc:null,dual||owner==1?doc:null)!.ForRoster(roster);
        inspect?.Invoke(f,plan);
        return new(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan);
    }

    [Theory] [InlineData(0,false,1)] [InlineData(1,false,1)] [InlineData(0,true,1)] [InlineData(1,true,1)]
    [InlineData(0,false,2)] [InlineData(1,false,2)] [InlineData(0,true,2)] [InlineData(1,true,2)]
    public void OriginalSourceRunsInputAcquireReadSuccessorDropAndReattack(int seat,bool guard,int copies)
    {
        var sim=Game(seat,copies:copies);var s=Start(seat);bool acquired=false,observed=false,dropped=false,again=false,moved=false;
        var states=new List<BattleState>{s};var steps=new List<BattleStepResult>();
        var born=new HashSet<int>();var dead=new HashSet<int>();
        for(int t=0;t<65;t++){
            var before=s;
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,t is 2 or 30?InputBits.LightPunch:0,guard?(seat==0?InputBits.Right:InputBits.Left):0);
            var result=sim.Step(s,input);var restored=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);
            Assert.Equal(BattleCheckpoint.Write(result.State),BattleCheckpoint.Write(restored.State));
            Assert.Equal(result.Events.ToArray(),restored.Events.ToArray());Assert.Equal(result.ObjectContacts.ToArray(),restored.ObjectContacts.ToArray());s=result.State;
            steps.Add(result);states.Add(s);
            R19F44C2TargetRelationsTests.BothDirections(s);
            if(s.Fighter(seat).SourceAction is {} a){
                if(a.Variables["var(0)"]==copies+1){observed=true;Assert.Equal(1,a.Variables["var(2)"]);}
                if(a.Variables["var(0)"]==copies+1 && a.Variables["var(3)"]==0){dropped=true;Assert.Empty(s.SourceTargets!);}
            }
            if(s.SourceTargets!.Any(r=>r.HitId==27)){acquired=true;Assert.All(s.SourceTargets!,r=>Assert.Equal(27,r.HitId));}
            if(s.SourceTargets!.Any(r=>r.HitId==29)){again=true;Assert.All(s.SourceTargets!,r=>Assert.Equal(29,r.HitId));}
            if(s.Fighter(seat).PositionX!=before.Fighter(seat).PositionX)moved=true;
            foreach(var obj in s.SourceObjects!.Instances)born.Add(obj.InstanceId);
            foreach(var obj in before.SourceObjects?.Instances??[])if(!s.SourceObjects.Instances.Any(i=>i.InstanceId==obj.InstanceId))dead.Add(obj.InstanceId);
        }
        Assert.True(acquired);Assert.True(observed);Assert.True(dropped);Assert.True(again);Assert.Equal(!guard,moved);
        Assert.Equal(guard?1000:952,s.Fighter(1-seat).Health);
        Assert.Equal(copies,s.SourceObjects!.Instances.Count);
        if(!guard){Assert.Equal(copies,dead.Count);Assert.Equal(copies*2,born.Count);}
        Assert.Empty(s.SourceTargets!);
        ReplayCuts(sim,states,steps);
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void OriginalIndependentInstancesConsumeOnlyTheirOwnRelationsAndRetireThenRebuild(int seat,bool guard)
    {
        var sim=Game(seat,actor:true);var s=Start(seat);bool hit=false,read=false,drop=false,rebuilt=false;
        var states=new List<BattleState>{s};var steps=new List<BattleStepResult>();
        for(int t=0;t<40;t++){
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,0,guard?(seat==0?InputBits.Right:InputBits.Left):0);
            var a=sim.Step(s,input);var b=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);
            Assert.Equal(BattleCheckpoint.Write(a.State),BattleCheckpoint.Write(b.State));s=a.State;
            steps.Add(a);states.Add(s);
            foreach(var obj in s.SourceObjects!.Instances){
                var v=obj.Execution.Variables;
                if(v["var(0)"]==1){read=true;Assert.Equal(guard?0:77,v["var(2)"]);}
                if(v["var(0)"]==1 && v["var(3)"]==0)drop=true;
                if(obj.InstanceId>2)rebuilt=true;
            }
            if(s.SourceTargets!.Count>0){hit=true;Assert.All(s.SourceTargets!,r=>{Assert.True(r.AttackerInstanceId>0);Assert.Equal(37,r.HitId);});}
            Assert.Equal(0,SourceTargetRelations.Count(s,SourceTargetRelations.Identity(s,seat)));
            R19F44C2TargetRelationsTests.BothDirections(s);
        }
        Assert.True(hit);Assert.True(read);Assert.True(drop);Assert.True(rebuilt);
        ReplayCuts(sim,states,steps);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void UnifiedWhiffHasActualAttackButNoTargetConsumersSeeOne(int seat)
    {
        var sim=Game(seat);var s=R19F44C3ContactResultsTests.Far(seat);bool active=false;
        for(int t=0;t<25;t++){
            var a=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0));s=a.State;
            active|=a.Events.Any(e=>e.Type==BattleEventType.AttackActive);
            Assert.Empty(s.SourceTargets!);Assert.Equal(1000,s.Fighter(1-seat).Health);
            if(s.Fighter(seat).SourceAction is {} p){Assert.Equal(0,p.Variables["var(0)"]);Assert.Equal(0,p.Variables["var(3)"]);}
        }
        Assert.True(active);
    }

    [Fact]
    public void UnconsumedSourceHitIdDoesNotEnableSelectionOrChangeLegacySnapshots()
    {
        var withId=R19F45ATargetSelectionTests.Attacker();
        var doc=JsonNode.Parse(withId.Moves.Single().SourceProgram!.Document.GetRawText())!;
        doc["controllers"]![0]!["values"]!.AsObject().Remove("id");
        var p=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(doc),1,35);
        var without=new FighterDefinition("f45-owner",[new("strike",[],InputBits.LightPunch)],[new("strike","strike",1,29,5,
            attacks:[new(28,28,26,26,damage:11,guardDamage:0,hitstunFrames:15,blockstunFrames:15,hitstopFrames:0,contactGroup:1)],sourceProgram:p)],allowStrikeClash:false);
        var a=new BattleSimulation(new(withId,withId),new StageDefinition(-640,640,0,1));
        var b=new BattleSimulation(new(without,without),new StageDefinition(-640,640,0,1));
        var x=Start(0);var y=Start(0);
        for(int t=0;t<45;t++){
            var input=R19F44C1ObjectHitStatesTests.Input(x,0,t==2?InputBits.LightPunch:0);
            x=a.Step(x,input).State;y=b.Step(y,input).State;
            Assert.Equal(BattleCheckpoint.Write(y),BattleCheckpoint.Write(x));Assert.Null(x.SourceTargetSelection);
        }
    }

    [Fact]
    public void TargetLifeArithmeticCannotAssumeAnInventedMaximumRootHealth()
    {
        Assert.Throws<ArgumentException>(()=>R19F45ATargetSelectionTests.Attacker(27,
            C("varset",N(1),"var(0)",B("+",R19F45BTargetReadsTests.Read("life"),N(1)))));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void OriginalSourceProtectionRejectsOverlappingAttackAndLeavesCountZero(int seat)
    {
        FighterDefinition f=null!;SourceObjectPlan plan=null!;
        var sim=Game(seat,actor:true,copies:1,immune:true,inspect:(fighter,objects)=>{f=fighter;plan=objects;});
        var s=R19F44C3ContactResultsTests.Far(seat);bool overlap=false,active=false;
        for(int t=0;t<12;t++){
            var step=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0));s=step.State;
            var pose=Assert.Single(plan.CombatPoses(s));
            overlap|=FighterBoxes.GetActiveHitboxesWithIndex(s.Fighter(seat),f).Any(b=>pose.HurtBoxes.Any(h=>b.Box.Overlaps(h)));
            active|=step.Events.Any(e=>e.Type==BattleEventType.AttackActive);
            Assert.Empty(step.ObjectContacts);Assert.Empty(s.SourceTargets!);Assert.Empty(s.SourceTargetedBy!);
            Assert.Equal(40,Assert.Single(s.SourceObjects!.Instances).Combat!.Value.Health);
            if(s.Fighter(seat).SourceAction is {} action)Assert.Equal(0,action.Variables["var(0)"]);
        }
        Assert.True(overlap);Assert.True(active);Assert.Equal(1000,s.Fighter(seat).Health);Assert.Equal(1000,s.Fighter(1-seat).Health);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void UnifiedFilteredDropAndRedirectUseAcquisitionOrderInsteadOfSnapshotSort(int seat)
    {
        var sim=Game(seat,selectFilter:true);var s=R19F44C3ContactResultsTests.Far(seat);
        var states=new List<BattleState>{s};var steps=new List<BattleStepResult>();bool mixed=false,kept=false;
        for(int t=0;t<35;t++){
            var step=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0));s=step.State;
            steps.Add(step);states.Add(s);
            var owner=SourceTargetRelations.Identity(s,seat);var ordered=SourceTargetRelations.Ordered(s,owner);
            if(ordered.Count==3){
                Assert.Equal(new[]{1,2,0},ordered.Select(r=>r.TargetInstanceId));
                Assert.Equal(new[]{27,27,29},ordered.Select(r=>r.HitId!.Value));
                Assert.Equal(0,s.SourceTargets![0].TargetInstanceId);Assert.Equal(1,SourceTargetRelations.Select(s,owner)!.Object!.InstanceId);mixed=true;
            }
            if(s.Fighter(seat).SourceAction is {} a && a.Variables["var(0)"]==3 && a.Variables["var(3)"]==2){
                Assert.Equal(new[]{1,2},ordered.Select(r=>r.TargetInstanceId));
                Assert.Empty(SourceTargetRelations.TargetedBy(s,SourceTargetRelations.Identity(s,1-seat)));
                Assert.Equal(5000,a.Variables["var(7)"]);kept=true;
            }
            R19F44C2TargetRelationsTests.BothDirections(s);
        }
        Assert.True(mixed);Assert.True(kept);Assert.Equal(987,s.Fighter(1-seat).Health);ReplayCuts(sim,states,steps);
    }

    [Fact]
    public void BothImportedSeatsKeepIndependentActorTargetsThroughDrops()
    {
        var sim=Game(0,actor:true,dual:true);var s=Start(0);var acquired=new HashSet<int>();bool released=false;
        for(int t=0;t<24;t++){
            s=sim.Step(s,new(s.Frame,0,0)).State;
            foreach(var r in s.SourceTargets!){Assert.NotEqual(r.AttackerSeat,r.TargetSeat);Assert.True(r.AttackerInstanceId>0);Assert.Equal(0,r.TargetInstanceId);acquired.Add(r.AttackerSeat);}
            R19F44C2TargetRelationsTests.BothDirections(s);
            if(t>5 && s.SourceTargets.Count==0)released=true;
        }
        Assert.Equal(new[]{0,1},acquired.Order());Assert.True(released);
    }

    [Fact]
    public void StaleRawTargetCountCannotTurnMissingEntityIntoOpponentOrZero()
    {
        var sim=Game(0,selectFilter:true);var s=R19F44C3ContactResultsTests.Far(0);
        for(int t=0;t<5;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0,t==2?InputBits.LightPunch:0)).State;
        Assert.Equal(2,s.SourceTargets!.Count);Assert.All(s.SourceTargets,r=>Assert.True(r.TargetInstanceId>0));
        var json=JsonNode.Parse(BattleCheckpoint.Write(s))!;
        // Negative checkpoint: retain genuinely acquired raw edges, delete only entities.
        json["SourceObjects"]!["Instances"]!.AsArray().Clear();
        var stale=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(json));
        Assert.Equal(2,SourceTargetRelations.Count(stale,SourceTargetRelations.Identity(stale,0)));
        Assert.Equal(0,SourceTargetRelations.Count(stale,SourceTargetRelations.Identity(stale,0),27));
        Assert.Equal(SourceTargetFault.MissingEntity,Assert.Throws<SourceTargetReadException>(()=>
            sim.Step(stale,R19F44C1ObjectHitStatesTests.Input(stale,0))).Fault);
    }

    [Fact]
    public void UnboundNativeReactionPostureIsNotInventedAsStanding()
    {
        var sim=R19F45ATargetSelectionTests.Sim(27,null,C("varset",
            B(">",R19F45BTargetReadsTests.Count(),N(0)),"var(0)",
            B("=",R19F45BTargetReadsTests.Read("statetype"),E("string","S"))));
        var s=Start(0);
        for(int t=0;t<4;t++)s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0,t==2?InputBits.LightPunch:0)).State;
        Assert.Single(s.SourceTargets!);
        Assert.Equal(SourceTargetFault.UnsupportedProperty,Assert.Throws<SourceTargetReadException>(()=>
            sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0))).Fault);
    }
}
