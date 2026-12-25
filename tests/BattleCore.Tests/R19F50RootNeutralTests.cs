using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F50RootNeutralTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Product = new(()=>Build(""));
    private static readonly Lazy<SourceObjectPlanDocument> ScalarProduct = new(()=>Build("","320"));
    private static readonly Lazy<SourceObjectPlanDocument> CancelProduct = new(()=>Build("cancel"));
    private static readonly Lazy<SourceObjectPlanDocument> ImmobileStandingProduct = new(()=>Build("push","320",true));
    private static readonly Lazy<SourceObjectPlanDocument> ImmobileAutomaticProduct = new(()=>Build("f51-first","320",true));
    private static readonly Lazy<SourceObjectPlanDocument> ImmobileCancelProduct = new(()=>Build("cancel","320",true));
    private static readonly Lazy<SourceObjectPlanDocument> PushProduct = new(()=>Build("push"));
    private static SourceObjectPlanDocument Build(string variant,string coordinate="320,240",bool standing=false) {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string output=Path.Combine(root,"build/validation/f50",Guid.NewGuid().ToString("N"));
        var psi=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"tools/R19F/root_neutral_acceptance.py","--out",output,"--coord",coordinate})psi.ArgumentList.Add(arg);
        if(variant.Length>0){psi.ArgumentList.Add("--fault");psi.ArgumentList.Add(variant);}
        if(standing)psi.ArgumentList.Add("--standing-s");
        using var proc=Process.Start(psi)!;var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
        Assert.True(proc.WaitForExit(90000));Assert.True(proc.ExitCode==0,stdout.Result+stderr.Result);
        string generated=Path.Combine(output,"generated");
        Assert.True(File.Exists(Path.Combine(generated,"source-object-plan.json")),File.ReadAllText(Path.Combine(generated,"import-report.json")));
        return new(FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(generated,"fighter.json")),"F50 authored").Definition,
            File.ReadAllText(Path.Combine(generated,"source-object-plan.json")),"F50 authored");
    }

    private static JsonNode? Neutral(BattleState state,int seat)=>
        JsonNode.Parse(BattleCheckpoint.Write(state))!["Fighters"]![seat]!["State"]!["SourceNeutral"];

    [Theory] [InlineData(0,false)] [InlineData(1,false)]
    [InlineData(0,true)] [InlineData(1,true)]
    public void SameTickOrderedAnimationAndAuthenticAttackReturn(int seat,bool near)
    {
        var doc=Product.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        BattleSimulation Simulation()=>new(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var sim=Simulation();
        var s=near?R19F44C1ObjectHitStatesTests.Start(seat):new BattleState(0,
            [FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
        var observedMove=false;var returned=false;var laterAnim=false;var sawFrozenMove=false;
        for(int t=0;t<60;t++){
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,t==1?InputBits.LightPunch:0);
            var observed=sim.Step(s,input);var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);
            Assert.Equal(BattleCheckpoint.Write(observed.State),BattleCheckpoint.Write(replay.State));s=observed.State;
            var root=s.Fighter(seat);var neutral=Neutral(s,seat);
            if(t==0){
                Assert.Equal(1,s.SourceObjects!.RootVariables![seat]["var(20)"]);
                Assert.NotNull(neutral);Assert.Equal(17,(int)neutral["State"]!);
                Assert.Equal(9901,(int)neutral["Animation"]!);Assert.Equal(1,(int)neutral["Ticks"]!);
                Assert.Null(root.MoveId);
            }
            if(root.MoveId is not null){observedMove=true;Assert.Null(neutral);sawFrozenMove|=root.HitstopRemainingFrames>0;}
            else if(observedMove&&!returned){
                returned=true;Assert.NotNull(neutral);
                Assert.Equal(1810,(int)neutral["Animation"]!);Assert.Equal(1,(int)neutral["Ticks"]!);
            }else if(returned && (int?)neutral?["Animation"]==9902)laterAnim=true;
        }
        Assert.True(observedMove&&returned&&laterAnim);Assert.Equal(near,sawFrozenMove);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void SourceCancelDoesNotReenterNeutralUntilTheActualSuccessorFinishes(int seat) =>
        CheckSourceCancel(seat,CancelProduct.Value);

    [Theory] [InlineData(0)] [InlineData(1)]
    public void R19F52AuthoredSRealCancelDoesNotReenterUntilSuccessorCompletes(int seat) =>
        CheckSourceCancel(seat,ImmobileCancelProduct.Value);

    private static void CheckSourceCancel(int seat,SourceObjectPlanDocument doc)
    {var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(seat);bool seenFirst=false,seenCancel=false,returned=false;
        for(int t=0;t<60;t++) {
            var before=s.Fighter(seat);
            var command=t==1?InputBits.LightPunch:
                !seenCancel && before.MoveId?.EndsWith("410")==true && before.MoveElapsedFrames==7?InputBits.HeavyPunch:InputBits.None;
            var i=R19F44C1ObjectHitStatesTests.Input(s,seat,command);
            var next=sim.Step(s,i);
            Assert.Equal(BattleCheckpoint.Write(next.State),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i).State));
            s=next.State;var f=s.Fighter(seat);
            if(f.MoveId?.EndsWith("410")==true)seenFirst=true;
            if(f.MoveId?.EndsWith("411")==true){Assert.True(seenFirst);seenCancel=true;Assert.Null(f.SourceNeutral);}
            if(seenFirst && !seenCancel)Assert.Null(f.SourceNeutral);
            if(seenCancel && f.SourceNeutral is {} idle && !returned){returned=true;Assert.Equal(1811,idle.Animation);}
        }
        Assert.True(seenFirst&&seenCancel&&returned);
    }

    [Fact]
    public void RootReturnMustReferenceTheActuallyLoadedNeutralProgram()
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string output=Path.Combine(root,"build/validation/f50",Guid.NewGuid().ToString("N"));
        var psi=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"tools/R19F/root_neutral_acceptance.py","--out",output})psi.ArgumentList.Add(arg);
        using var proc=Process.Start(psi)!;var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
        Assert.True(proc.WaitForExit(90000));Assert.True(proc.ExitCode==0,stdout.Result+stderr.Result);
        var rootDoc=JsonNode.Parse(File.ReadAllText(Path.Combine(output,"generated","fighter.json")))!;
        rootDoc["moves"]![0]!["sourceProgram"]!["initialVelocity"]=new JsonObject {["x"]=65536,["y"]=0};
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(rootDoc.ToJsonString()));
        rootDoc["moves"]![0]!["sourceProgram"]!.AsObject().Remove("initialVelocity");
        rootDoc["moves"]![0]!["sourceProgram"]!["rootNeutralReturn"]=18;
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(rootDoc.ToJsonString()));
        rootDoc["moves"]![0]!["sourceProgram"]!["rootNeutralReturn"]=17;
        rootDoc.AsObject().Remove("sourceNeutral");
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(rootDoc.ToJsonString()));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void OpponentsSuperPauseOnTheExactAuthoredReturnRetainsInheritedAir(int seat)
    {
        var doc=Product.Value;
        var legacy=new FighterDefinition("FrozenRival",
            [new NewKOF.BattleCore.Commands.CommandDefinition("Pause",[],InputBits.HeavyPunch)],
            [new MoveDefinition("Pause","Pause",5,1,2,MoveAllowedStates.GroundIdle,
                superPause:new SuperPauseDefinition(3,0))]);
        var roster=seat==0?new FightRoster(doc.Fighter,legacy):new FightRoster(legacy,doc.Fighter);
        var plan=(seat==0?SourceObjectPlanLoader.Load(doc,null):SourceObjectPlanLoader.Load(null,doc))!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan);
        var s=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
        for(int t=0;t<=18;t++){
            var i=R19F44C1ObjectHitStatesTests.Input(s,seat,t==1?InputBits.LightPunch:0,t==13?InputBits.HeavyPunch:0);
            var next=sim.Step(s,i);
            Assert.Equal(BattleCheckpoint.Write(next.State),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i).State));
            s=next.State;
            if(t is >=13 and <=17) {
                var idle=s.Fighter(seat).SourceNeutral;Assert.NotNull(idle);
                Assert.Equal(1810,idle.Animation);Assert.Equal(11,idle.AnimationTick);
                Assert.Equal(13,idle.EntryFrame);Assert.Equal(t==17?1:0,idle.Ticks);
                Assert.Equal(t<=15,s.SuperPause.IsActive);
            }
            if(t==18)Assert.Equal(9902,s.Fighter(seat).SourceNeutral!.Animation);
        }
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)]
    [InlineData(0,true)] [InlineData(1,true)]
    public void NativeWalkingAtWorldInteriorOrWallDoesNotConsumeSourceNeutral(int seat,bool atWall)
    {
        var doc=Product.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=new BattleState(0,[FighterState.Create(0,1000,atWall&&seat==0?-640:-160,Facing.Right),
            FighterState.Create(1,1000,atWall&&seat==1?640:160,Facing.Left)],BattleState.CurrentStateVersion);
        s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;
        var initial=s.Fighter(seat);Assert.NotNull(initial.SourceNeutral);
        var outward=seat==0?InputBits.Left:InputBits.Right;
        var inward=seat==0?InputBits.Right:InputBits.Left;
        var input=R19F44C1ObjectHitStatesTests.Input(s,seat,atWall?outward:inward);
        var move=sim.Step(s,input);
        Assert.Equal(BattleCheckpoint.Write(move.State),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));
        s=move.State;var walking=s.Fighter(seat);
        Assert.Equal(FighterLogicState.Standing,walking.LogicState);
        Assert.Equal(atWall?NewKOF.BattleCore.Commands.CommandDirection.Back:NewKOF.BattleCore.Commands.CommandDirection.Forward,
            NewKOF.BattleCore.Presentation.AnimationResolver.ResolveWalkDirection(initial,walking));
        if(atWall)Assert.Equal(initial.PositionX,walking.PositionX);
        else Assert.NotEqual(initial.PositionX,walking.PositionX);
        Assert.Null(walking.SourceNeutral);
        var native=FighterBoxes.GetHurtboxes(walking,doc.Fighter);
        Assert.Equal(FighterBoxes.GetHurtboxes(walking,FightRoster.CreateEmpty().Player1).ToArray(),native.ToArray());
        if(!atWall) {
            var back=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat,outward)).State;
            Assert.NotEqual(walking.PositionX,back.Fighter(seat).PositionX);
            Assert.Equal(NewKOF.BattleCore.Commands.CommandDirection.Back,
                NewKOF.BattleCore.Presentation.AnimationResolver.ResolveWalkDirection(walking,back.Fighter(seat)));
            Assert.Null(back.Fighter(seat).SourceNeutral);s=back;
        }
        var idle=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;
        var returned=idle.Fighter(seat).SourceNeutral;
        Assert.NotNull(returned);Assert.Equal(1,returned.Ticks);
        Assert.Equal(s.Frame,returned.EntryFrame);Assert.Equal(9901,returned.Animation);
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)]
    [InlineData(0,true)] [InlineData(1,true)]
    public void OriginalPushUsesSameTickAuthoredClsn2OrNativeWalk(int seat,bool walk)
    {
        var doc=PushProduct.Value;Assert.NotNull(doc.Fighter.OriginalPush);
        var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=new BattleState(0,[FighterState.Create(0,1000,-12,Facing.Right),
            FighterState.Create(1,1000,12,Facing.Left)],BattleState.CurrentStateVersion);
        s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;
        Assert.Equal(24,(s.Fighter(1).PositionX-s.Fighter(0).PositionX).ToDouble());
        Assert.Equal(9901,s.Fighter(seat).SourceNeutral!.Animation);
        var input=R19F44C1ObjectHitStatesTests.Input(s,seat,walk?(seat==0?InputBits.Right:InputBits.Left):InputBits.None);
        var next=sim.Step(s,input);
        Assert.Equal(BattleCheckpoint.Write(next.State),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));
        Assert.Equal(9902,next.State.Fighter(1-seat).SourceNeutral!.Animation);
        if(walk)Assert.Null(next.State.Fighter(seat).SourceNeutral);
        else Assert.Equal(9902,next.State.Fighter(seat).SourceNeutral!.Animation);
        Assert.Equal(40,(next.State.Fighter(1).PositionX-next.State.Fighter(0).PositionX).ToDouble());
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void CrouchJumpAndLandingFollowTheNativePathBeforeReenteringNeutral(int seat)
    {
        var doc=Product.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),
            FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
        void Step(InputBits input=InputBits.None)
        {
            var i=R19F44C1ObjectHitStatesTests.Input(s,seat,input);
            var observed=sim.Step(s,i);
            Assert.Equal(BattleCheckpoint.Write(observed.State),
                BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i).State));
            s=observed.State;
        }
        Step();Assert.NotNull(s.Fighter(seat).SourceNeutral);
        Step(InputBits.Down);Assert.Equal(FighterLogicState.Crouching,s.Fighter(seat).LogicState);
        Assert.Null(s.Fighter(seat).SourceNeutral);
        Step(InputBits.Up);Assert.Equal(FighterLogicState.PreJump,s.Fighter(seat).LogicState);
        Assert.Null(s.Fighter(seat).SourceNeutral);
        bool wasAirborne=false,landed=false;
        for(int i=0;i<90;i++) {
            var frame=s.Frame;
            Step();
            var f=s.Fighter(seat);
            if(f.PositionY>NewKOF.BattleCore.Numerics.FixedPoint.Zero)wasAirborne=true;
            if(f.SourceNeutral is {} idle) {
                Assert.True(wasAirborne);
                Assert.Equal(9901,idle.Animation);Assert.Equal(1,idle.Ticks);
                Assert.Equal(frame,idle.EntryFrame);
                landed=true;break;
            }
        }
        Assert.True(landed);
    }

    [Fact]
    public void NeutralCannotBePairedWithBorrowedReceiverDomain()
    {
        var doc=Product.Value;var j=JsonNode.Parse(doc.Json)!;
        j["targetStateDomain"]=new JsonObject {
            ["localCoord"]=new JsonArray(320,240),["emptyReceiverAnimations"]=new JsonArray(),
            ["receiverHurtboxes"]=new JsonArray(),["bindings"]=new JsonArray() };
        var paired=doc with {Json=j.ToJsonString()};
        var e=Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(paired,paired));
        Assert.Contains("root-neutral",e.Message);
        Assert.NotNull(SourceObjectPlanLoader.Load(doc,doc));
    }

    [Fact]
    public void SnapshotNeutralTicksCannotExceedTheElapsedEntryFrames()
    {
        var doc=Product.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(0);
        s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,0)).State;
        var j=JsonNode.Parse(BattleCheckpoint.Write(s))!;
        j["Fighters"]![0]!["State"]!["SourceNeutral"]!["Ticks"]=s.Frame+1;
        var e=Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(j.ToJsonString())));
        Assert.Contains("entry frame",e.Message);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void R19F52ScalarDefinitionPreservesActionWalkFreezeAndSnapshotOnEitherSeat(int seat)
    {
        var authored=ScalarProduct.Value;var baseline=Product.Value;
        BattleSimulation Sim(SourceObjectPlanDocument doc) {
            var roster=new FightRoster(doc.Fighter,doc.Fighter);
            return new(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        }
        var orig=Sim(baseline);var scalar=Sim(authored);
        var s=R19F44C1ObjectHitStatesTests.Start(seat);var a=s;
        bool hit=false,move=false,walk=false,returned=false,pause=false;
        for(int tick=0;tick<48;tick++) {
            if(tick==23) {
                BattleState Pause(BattleState state)=>new(state.Frame,state.Fighters,state.StateVersion,state.Round,state.Projectiles,
                    state.NextProjectileId,state.RoundTimerRemainingFrames,state.PendingThrow,state.ScriptedPause,state.ThrowLock,
                    new SuperPauseState(1-seat,3,0),state.RoundOutro,state.SourceObjects);
                s=Pause(s);a=Pause(a);
            }
            var basis=a.Fighter(seat);
            var i=R19F44C1ObjectHitStatesTests.Input(a,seat,tick==1?InputBits.LightPunch:
                tick is 31 or 32 ? (seat==0?InputBits.Left:InputBits.Right):InputBits.None);
            var pa=scalar.Step(a,i);var pb=orig.Step(s,i);
            var expected=BattleCheckpoint.Write(pb.State);
            Assert.Equal(expected,BattleCheckpoint.Write(pa.State));
            Assert.Equal(expected,BattleCheckpoint.Write(scalar.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(a)),i).State));
            a=pa.State;s=pb.State;
            var root=a.Fighter(seat);
            move|=root.MoveId is not null;hit|=a.Fighter(1-seat).Health<1000;
            pause|=a.SuperPause.IsActive;
            if(tick is 31 or 32)walk|=root.PositionX!=basis.PositionX && root.SourceNeutral is null;
            if(tick==35)returned=root.SourceNeutral is {Animation:9902};
        }
        Assert.True(hit&&move&&walk&&returned&&pause);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void R19F52ImmobileStandingSIncludesSameFramePushAndNativeRecovery(int seat)
    {
        BattleSimulation Sim(SourceObjectPlanDocument product) {
            var roster=new FightRoster(product.Fighter,product.Fighter);
            return new(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(product,product)!.ForRoster(roster));
        }
        var actual=Sim(ImmobileStandingProduct.Value);var reference=Sim(PushProduct.Value);
        BattleState New()=>new(0,[FighterState.Create(0,1000,-12,Facing.Right),
            FighterState.Create(1,1000,12,Facing.Left)],BattleState.CurrentStateVersion);
        var s=New();var r=New();
        bool hit=false,walking=false,paused=false;
        for(int t=0;t<47;t++) {
            if(t==24) {
                BattleState Stop(BattleState a)=>new(a.Frame,a.Fighters,a.StateVersion,a.Round,a.Projectiles,
                    a.NextProjectileId,a.RoundTimerRemainingFrames,a.PendingThrow,a.ScriptedPause,a.ThrowLock,
                    new SuperPauseState(1-seat,3,0),a.RoundOutro,a.SourceObjects);
                s=Stop(s);r=Stop(r);
            }
            var previous=s.Fighter(seat);
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,t==4?InputBits.LightPunch:
                t is 31 or 32 ? (seat==0?InputBits.Left:InputBits.Right):InputBits.None);
            var a=actual.Step(s,input);var b=reference.Step(r,input);
            Assert.Equal(BattleCheckpoint.Write(a.State),BattleCheckpoint.Write(
                actual.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));
            s=a.State;r=b.State;
            // The neutral fingerprint must differ because StateDef physics and
            // the authored friction proof differ; combat states and AIR clocks do not.
            string Normal(BattleState state) {
                var doc=JsonNode.Parse(BattleCheckpoint.Write(state))!;
                foreach(var k in doc["Fighters"]!.AsArray())
                    if(k!["State"]!["SourceNeutral"] is JsonObject n)n.Remove("Fingerprint");
                return doc.ToJsonString();
            }
            Assert.Equal(Normal(r),Normal(s));
            foreach(var f in s.Fighters)if(f.SourceNeutral is not null) {
                Assert.Equal(0,f.VelocityX.ToDouble());Assert.Equal(0,f.VelocityY.ToDouble());
            }
            if(t<2)Assert.Equal(t==0?24:40,(s.Fighter(1).PositionX-s.Fighter(0).PositionX).ToDouble());
            hit|=s.Fighter(1-seat).Health<1000;
            paused|=s.SuperPause.IsActive;
            if(t is 31 or 32)walking|=s.Fighter(seat).SourceNeutral is null && s.Fighter(seat).PositionX!=previous.PositionX;
        }
        Assert.True(hit&&walking&&paused);
        Assert.NotNull(s.Fighter(seat).SourceNeutral);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void R19F52AutomaticSReturnKeepsExactZeroMotionAndAuthoredAir(int seat)
    {
        var d=ImmobileAutomaticProduct.Value;
        var roster=new FightRoster(d.Fighter,d.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(d,d)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(seat);
        bool move=false,returned=false;
        for(int t=0;t<60;t++) {
            var i=R19F44C1ObjectHitStatesTests.Input(s,seat,t==1?InputBits.LightPunch:0);
            var next=sim.Step(s,i);
            Assert.Equal(BattleCheckpoint.Write(next.State),
                BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i).State));
            var a=next.State.Fighter(seat);
            move|=a.MoveId is not null;
            if(move && a.SourceNeutral is {} n && !returned) {
                returned=true;Assert.Equal(1810,n.Animation);
                Assert.Equal(0,a.VelocityX.ToDouble());Assert.Equal(0,a.VelocityY.ToDouble());
            }
            s=next.State;
        }
        Assert.True(move&&returned);
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)]
    [InlineData(0,true)] [InlineData(1,true)]
    public void R19F52TechableNativeThrowKeepsFrozenSUntilRealHitOrTech(int seat,bool tech)
    {
        var d=ImmobileStandingProduct.Value;
        var rival=new FighterDefinition("NativeGrab",
            [new NewKOF.BattleCore.Commands.CommandDefinition("Grab",[],InputBits.HeavyKick)],
            [new MoveDefinition("Grab","Grab",2,2,8,throws:[new ThrowDefinition("Native",70,
                damage:35,knockdownFrames:12,wakeupFrames:8,techable:true)])]);
        var roster=seat==0?new FightRoster(d.Fighter,rival):new FightRoster(rival,d.Fighter);
        var plan=(seat==0?SourceObjectPlanLoader.Load(d,null):SourceObjectPlanLoader.Load(null,d))!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan);
        var s=R19F44C1ObjectHitStatesTests.Start(seat);
        bool observed=false;int settled=0,teched=0;
        for(int t=0;t<12;t++) {
            var my=tech && s.PendingThrow is not null ? InputBits.LightPunch|InputBits.LightKick : 0;
            var input=R19F44C1ObjectHitStatesTests.Input(s,seat,my,t==1?InputBits.HeavyKick:0);
            var next=sim.Step(s,input);
            Assert.Equal(BattleCheckpoint.Write(next.State),
                BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State));
            if(s.PendingThrow is not null && next.State.PendingThrow is not null)
                Assert.Equal(s.Fighter(seat).SourceNeutral,next.State.Fighter(seat).SourceNeutral);
            if(next.State.PendingThrow is not null) {
                observed=true;Assert.NotNull(next.State.Fighter(seat).SourceNeutral);
            }
            if(next.State.Fighter(seat).Health<s.Fighter(seat).Health) {
                settled++;Assert.Null(next.State.Fighter(seat).SourceNeutral);
            }
            if(next.Events.Any(e=>e.Type==BattleEventType.ThrowTech)) {
                teched++;Assert.Equal(s.Fighter(seat).SourceNeutral,next.State.Fighter(seat).SourceNeutral);
            }
            s=next.State;
        }
        Assert.True(observed);
        Assert.Equal(tech?1:0,teched);Assert.Equal(tech?0:1,settled);
        Assert.Equal(tech?1000:965,s.Fighter(seat).Health);
    }

    [Theory] [InlineData("missing")] [InlineData("not-finite")] [InlineData("velocity")]
    public void R19F52TypedStandingSRejectsUnprovedPhysicsData(string fault)
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string output=Path.Combine(root,"build/validation/f52",Guid.NewGuid().ToString("N"));
        var psi=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"tools/R19F/root_neutral_acceptance.py","--out",output,"--standing-s"})psi.ArgumentList.Add(arg);
        using var p=Process.Start(psi)!;var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();
        Assert.True(p.WaitForExit(60000));Assert.True(p.ExitCode==0,stdout.GetAwaiter().GetResult()+stderr.GetAwaiter().GetResult());
        var doc=JsonNode.Parse(File.ReadAllText(Path.Combine(output,"generated","fighter.json")))!;
        var neutral=doc["sourceNeutral"]!;
        if(fault=="missing")neutral.AsObject().Remove("immobileStandFriction");
        if(fault=="not-finite")neutral["immobileStandFriction"]!["denominator"]=0;
        if(fault=="velocity")neutral["program"]!["initialVelocity"]=new JsonObject {["x"]=65536,["y"]=0};
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(doc.ToJsonString()));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void FullPausePreservesNeutralClockAndCheckpointFeature(int seat)
    {
        var doc=Product.Value;var roster=new FightRoster(doc.Fighter,doc.Fighter);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var s=R19F44C1ObjectHitStatesTests.Start(seat);s=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;
        var original=s.Fighter(seat).SourceNeutral;Assert.NotNull(original);
        s=new BattleState(s.Frame,s.Fighters,s.StateVersion,s.Round,s.Projectiles,s.NextProjectileId,s.RoundTimerRemainingFrames,
            s.PendingThrow,s.ScriptedPause,s.ThrowLock,new SuperPauseState(seat,3,0),s.RoundOutro,s.SourceObjects);
        for(int t=0;t<3;t++){
            var i=R19F44C1ObjectHitStatesTests.Input(s,seat);
            var next=sim.Step(s,i);
            Assert.Equal(BattleCheckpoint.Write(next.State),BattleCheckpoint.Write(sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i).State));
            s=next.State;
            Assert.Equal(original,s.Fighter(seat).SourceNeutral);
        }
        var restored=sim.Step(s,R19F44C1ObjectHitStatesTests.Input(s,seat)).State;var idle=restored.Fighter(seat).SourceNeutral;
        Assert.NotNull(idle);Assert.Equal(original.Ticks+1,idle.Ticks);Assert.Equal(9902,idle.Animation);
        var node=JsonNode.Parse(BattleCheckpoint.Write(restored))!;
        Assert.True((int)node["Format"]!>=1280000);
        node["Format"]=(int)node["Format"]!-1280000;
        Assert.Throws<System.Text.Json.JsonException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(node.ToJsonString())));
    }
}
