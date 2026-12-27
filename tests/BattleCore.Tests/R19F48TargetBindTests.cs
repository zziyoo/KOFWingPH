using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F48TargetBindTests
{
    private static readonly string Root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
    private static readonly ConcurrentDictionary<(bool Issuer,string Mode,bool StartupPause,bool Scalar),Lazy<SourceObjectPlanDocument>> Products=new();
    private static SourceObjectPlanDocument Build(bool issuer,string mode,bool startupPause=false,bool scalar=false)=>Products.GetOrAdd((issuer,mode,startupPause,scalar),key=>new(()=>{
        string output=Path.Combine(Root,"build/validation/f48",Guid.NewGuid().ToString("N"));
        var script=new ProcessStartInfo("python"){WorkingDirectory=Root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/target_bind_acceptance.py","--out",output,"--mode",key.Mode})script.ArgumentList.Add(arg);
        if(key.Scalar){script.ArgumentList.Add("--coord");script.ArgumentList.Add("320");}
        if(key.Issuer)script.ArgumentList.Add("--issuer");
        using var p=Process.Start(script)!;var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
        Assert.True(p.WaitForExit(60000));Assert.True(p.ExitCode==0,stdout.Result+stderr.Result);
        string generated=Path.Combine(output,"generated");
        Assert.True(File.Exists(Path.Combine(generated,"source-object-plan.json")),File.ReadAllText(Path.Combine(generated,"import-report.json")));
        string fighterText=File.ReadAllText(Path.Combine(generated,"fighter.json"));
        if(key.StartupPause) {
            var fighter=JsonNode.Parse(fighterText)!;
            fighter["moves"]![0]!["superPause"]=new JsonObject {["time"]=3,["movetime"]=0};
            fighterText=fighter.ToJsonString();
        }
        return new(FighterDataLoader.LoadDocument(fighterText,"F48 original").Definition,
            File.ReadAllText(Path.Combine(generated,"source-object-plan.json")),"F48 original");
    })).Value;

    [Theory] [InlineData(0)] [InlineData(1)]
    public void PairLoaderRejectsSuperPauseStartupEvenWithZeroMovetime(int seat)
    {
        var d=Build(true,"interrupt");var r=Build(false,"interrupt",startupPause:true);
        Assert.NotNull(r.Fighter.Moves[0].SuperPause);
        Assert.Equal(0,r.Fighter.Moves[0].SuperPause!.MoveTimeFrames);
        var a=seat==0?d:r;var b=seat==1?d:r;
        var error=Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,b));
        Assert.Contains("SuperPause startup",error.Message,StringComparison.Ordinal);
    }

    [Theory] [InlineData("posadd","x","1")] [InlineData("posset","y","-10")]
    public void LoaderRejectsAnUnprovedMotionInTheLocalRecoveryEvenIfWireIsEdited(string kind,string axis,string value)
    {
        var issuer=Build(true,"hit");var receiver=Build(false,"hit");
        Assert.NotNull(SourceObjectPlanLoader.Load(issuer,receiver));
        var wire=JsonNode.Parse(receiver.Json)!;
        var row=wire["definitions"]![0]!["states"]!.AsArray().Single(s=>(int)s!["program"]!["state"]! ==801)!;
        row["program"]!["controllers"]!.AsArray().Add(JsonNode.Parse(
            "{\"kind\":\""+kind+"\",\"condition\":{\"kind\":\"number\",\"value\":\"1\",\"args\":[]},\"persistent\":1,"+
            "\"ignoreHitPause\":false,\"values\":{\""+axis+"\":{\"kind\":\"number\",\"value\":\""+value+"\",\"args\":[]}}}"));
        var error=Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(issuer,receiver with {Json=wire.ToJsonString()}));
        Assert.Contains("local corpus",error.Message,StringComparison.OrdinalIgnoreCase);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void RestartMatchClearsTheLiveLeaseAndBothTargetIndexes(int seat)
    {
        var d=Build(true,"hit");var r=Build(false,"hit");var a=seat==0?d:r;var b=seat==1?d:r;
        var validated=SourceObjectPlanLoader.Load(a,b)!;
        var match=new MatchSession(new(enableTimeout:false),(_,_)=>new(a.Fighter,b.Fighter),
            initialStateFactory:_=>R19F44C1ObjectHitStatesTests.Start(seat),
            stageFactory:_=>new(-640,640,0,1),sourceObjectsForRoster:validated.ForRoster);
        match.StartMatch();
        match.StepExact(6,frame=>new(frame,seat==0 && frame==2?InputBits.LightPunch:0,seat==1 && frame==2?InputBits.LightPunch:0));
        var prior=match.CurrentBattleState!;
        Assert.Contains(prior.SourceObjects!.Instances,o=>o.TargetBinding is not null);
        Assert.NotEmpty(prior.SourceTargets!);
        match.RestartMatch();match.StepExact(1,frame=>new(frame,0,0));
        var fresh=match.CurrentBattleState!;
        Assert.Empty(fresh.SourceTargets!);Assert.Empty(fresh.SourceTargetedBy!);
        Assert.All(fresh.SourceObjects!.Instances,o=>Assert.Null(o.TargetBinding));
        Assert.Equal(BattleCheckpoint.Write(fresh),BattleCheckpoint.Write(BattleCheckpoint.Read(BattleCheckpoint.Write(fresh))));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void BothSeatsGloballyFrozenRetainLiveLeaseAndReceiverClock(int seat)
    {
        var d=Build(true,"hit");var r=Build(false,"hit");var a=seat==0?d:r;var b=seat==1?d:r;
        var roster=new FightRoster(a.Fighter,b.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster),
            recordTargetAcquisitions:true);
        var s=R19F44C1ObjectHitStatesTests.Start(seat);
        for(int t=0;t<12 && s.SourceObjects?.Instances.Any(o=>o.TargetBinding is not null)!=true;t++)
            s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0)).State;
        var before=s.SourceObjects!.Instances.Single(o=>o.TargetBinding is not null);
        s=new BattleState(s.Frame,s.Fighters,s.StateVersion,s.Round,s.Projectiles,s.NextProjectileId,s.RoundTimerRemainingFrames,
            s.PendingThrow,s.ScriptedPause,s.ThrowLock,new SuperPauseState(seat,3,0),s.RoundOutro,s.SourceObjects) with {
            SourceTargets=s.SourceTargets,SourceTargetedBy=s.SourceTargetedBy,SourceTargetSelection=s.SourceTargetSelection,SourceTargetRoundSerial=s.SourceTargetRoundSerial,TargetAcquisitions=s.TargetAcquisitions};
        for(int t=0;t<3;t++) {
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat);
            var next=sim.Step(s,input);
            var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);
            Assert.Equal(BattleCheckpoint.Write(next.State),BattleCheckpoint.Write(replay.State));
            s=next.State;var after=s.SourceObjects!.Instances.Single(o=>o.InstanceId==before.InstanceId);
            Assert.Equal(before.TargetBinding,after.TargetBinding);
            Assert.Equal(before.StateTicks,after.StateTicks);
            Assert.Equal(before.Combat,after.Combat);
            Assert.Empty(next.ObjectContacts);
        }
        s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;
        Assert.Equal(before.TargetBinding!.Remaining-1,s.SourceObjects!.Instances.Single(o=>o.InstanceId==before.InstanceId).TargetBinding!.Remaining);
    }

    [Theory]
    [InlineData(0,"hit")] [InlineData(1,"hit")]
    [InlineData(0,"guard")] [InlineData(1,"guard")]
    [InlineData(0,"whiff")] [InlineData(1,"whiff")]
    [InlineData(0,"drop")] [InlineData(1,"drop")]
    [InlineData(0,"rehit")] [InlineData(1,"rehit")]
    [InlineData(0,"airborne")] [InlineData(1,"airborne")]
    [InlineData(0,"interrupt")] [InlineData(1,"interrupt")]
    [InlineData(0,"velocity")] [InlineData(1,"velocity")]
    [InlineData(0,"interrupt-idle")] [InlineData(1,"interrupt-idle")]
    public void AuthoredFiniteBindAndPhysicalHitExitUseTheSameRealReceiver(int seat,string mode) =>
        RunAuthoredBind(seat,mode,false);

    [Theory] [InlineData(0)] [InlineData(1)]
    public void R19F52MixedDefinitionCoordinatesBindInWorldAndReleaseIntoPhysicalHit(int seat) =>
        RunAuthoredBind(seat,"hit",true);

    private static void RunAuthoredBind(int seat,string mode,bool scalar)
    {
        var d=Build(true,mode,scalar:scalar);var r=Build(false,mode);var a=seat==0?d:r;var b=seat==1?d:r;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        BattleSimulation New()=>new(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,recordTargetAcquisitions:true);
        var sim=New();var s=mode=="whiff"?new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion):R19F44C1ObjectHitStatesTests.Start(seat);
        var frames=new List<BattleStepResult>();var cuts=new List<(int Frame,byte[] Wire)>();var phases=new HashSet<string>();
        Facing? facing=null;FixedPoint lastBoundX=default;
        int id=0,created=-1,bound=0,firstBind=-1,release=-1,firstPhysical=-1,returned=-1,incoming=0;
        bool leaseSawReceiverFreeze=false,sawPositiveY=false,tampered=false,sawActualGuard=false;
        var budgets=new List<int>();
        for(int t=0;t<55;t++) {
            var other=mode=="guard"?(seat==0?InputBits.Right:InputBits.Left):mode=="interrupt" && t==5?InputBits.LightPunch:0;
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,t==2?InputBits.LightPunch:0,other);
            var expected=sim.Step(s,input);var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);
            Assert.Equal(BattleCheckpoint.Write(expected.State),BattleCheckpoint.Write(replay.State));
            Assert.Equal(expected.ObjectContacts.ToArray(),replay.ObjectContacts.ToArray());s=expected.State;frames.Add(expected);
            var body=s.SourceObjects!.Instances.Single(o=>o.OwnerSeat==1-seat);
            if(id==0){id=body.InstanceId;created=body.CreatedFrame;facing=body.Facing;}
            Assert.Equal(id,body.InstanceId);Assert.Equal(created,body.CreatedFrame);Assert.Equal(facing,body.Facing);Assert.Equal(1-seat,body.Flow!.Value.StateOwnerSeat);
            var wire=BattleCheckpoint.Write(s);var node=JsonNode.Parse(wire)!;
            var record=node["SourceObjects"]!["Instances"]!.AsArray().Single(x=>(int)x!["InstanceId"]! == id)!;
            var lease=record["TargetBinding"];
            string phase=string.Empty;
            if(lease is not null) {
                firstBind=firstBind<0?s.Frame:firstBind;bound++;
                int remaining=(int)lease["Remaining"]!;budgets.Add(remaining);
                Assert.Equal(seat,(int)lease["Issuer"]!["Seat"]!);
                Assert.Equal(s.Fighter(seat).PositionX+FixedPoint.FromInt(seat==0?11:-11),body.Combat!.Value.X);
                Assert.Equal(s.Fighter(seat).PositionY+FixedPoint.FromInt(18),body.Combat.Value.Y);
                if(mode=="velocity" && bound>=2)
                    Assert.Equal(FixedPoint.FromInt(seat==0?2:-2),body.Combat.Value.VelocityX);
                lastBoundX=body.Combat.Value.X;
                Assert.Contains(s.SourceTargets!,r=>r.AttackerSeat==seat&&r.TargetInstanceId==id);
                leaseSawReceiverFreeze|=body.Combat.Value.HitstopRemaining>0;
                phase=remaining==0?"expiry":"bound";
                if(!tampered){
                    tampered=true;node["Format"]=(int)node["Format"]!-640000;
                    Assert.Throws<System.Text.Json.JsonException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(node.ToJsonString())));
                    node["Format"]=(int)node["Format"]!+640000;
                    lease["Issuer"]!["RootFighterId"]=999;
                    Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(node.ToJsonString())));
                }
            }else if(firstBind>=0 && release<0){
                release=s.Frame;phase="release";
                if(mode=="velocity")Assert.Equal(lastBoundX+FixedPoint.FromInt(seat==0?2:-2),body.Combat!.Value.X);
            }
            if(body.StateNumber==5050 && lease is null && body.Combat!.Value.Y>FixedPoint.Zero) {
                if(firstPhysical<0)firstPhysical=s.Frame;
                sawPositiveY=true;if(phase.Length==0)phase="flight";
            }
            if(body.StateNumber==801 && returned<0){returned=s.Frame;Assert.Equal(FixedPoint.Zero,body.Combat!.Value.Y);phase="own-landing-exit";}
            foreach(var receipt in expected.ObjectContacts.Where(x=>x.InstanceId==id && x.Incoming)) {
                incoming++;sawActualGuard|=receipt.Blocked;
                if(phase.Length==0)phase="accepted-gethit";
            }
            if(phase.Length!=0&&phases.Add(phase))cuts.Add((t+1,wire));
        }
        if(mode=="whiff") {Assert.Equal(0,incoming);Assert.Equal(0,bound);Assert.Equal(-1,returned);}
        else {
            Assert.True(sawPositiveY&&firstPhysical>0&&returned>firstPhysical,$"airborne H/landing missing: {firstPhysical}/{returned}; bound={bound}, incoming={incoming}, binderHP={s.Fighter(seat).Health}; states: {string.Join(',',frames.Take(12).Select(f=>f.State.SourceObjects!.Instances.Single(x=>x.OwnerSeat==1-seat).StateNumber))}");
            Assert.True(incoming==(mode=="rehit"?2:1),$"wrong incoming count: {incoming}; bind budget {string.Join(',',budgets)}, release {release}");Assert.Equal(mode=="guard",sawActualGuard);
            Assert.DoesNotContain(s.SourceTargets!,r=>r.AttackerSeat==seat&&r.TargetInstanceId==id);
            if(mode=="airborne")Assert.Equal(0,bound);
            else if(mode is "hit" or "guard" or "velocity" or "interrupt-idle"){
                Assert.Equal(new[]{3,2,1,0},budgets);Assert.Equal(firstBind+4,release);Assert.True(leaseSawReceiverFreeze);
            }
            else {Assert.InRange(bound,1,3);Assert.Equal(firstBind+bound,release);}
            if(mode=="interrupt")Assert.True(s.Fighter(seat).Health<1000);
            if(mode=="interrupt-idle")Assert.Equal(1000,s.Fighter(seat).Health);
        }
        foreach(var (at,bytes) in cuts){var restored=BattleCheckpoint.Read(bytes);var replay=New();
            for(int t=at;t<frames.Count;t++){
                var result=replay.Step(restored,frames[t].Input);restored=result.State;
                Assert.Equal(BattleCheckpoint.Write(frames[t].State),BattleCheckpoint.Write(restored));
                Assert.Equal(frames[t].ObjectContacts.ToArray(),result.ObjectContacts.ToArray());
                Assert.Equal(frames[t].Contacts.ToArray(),result.Contacts.ToArray());
                Assert.Equal(frames[t].TargetAcquisitions.ToArray(),result.TargetAcquisitions.ToArray());
            }
        }
    }
}
