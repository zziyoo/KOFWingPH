using System.Diagnostics;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F53RootNeutralBirthTests
{
    private static readonly Lazy<(SourceObjectPlanDocument Doc,SpriteBinding Sprite)> Birth=new(Generate);

    private static (SourceObjectPlanDocument,SpriteBinding) Generate()
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string output=Path.Combine(root,"build/validation/f53",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/root_neutral_acceptance.py","--out",output,"--fault","birth-idle"})
            info.ArgumentList.Add(arg);
        using var process=Process.Start(info)!;
        var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(90000));
        Assert.True(process.ExitCode==0,stdout.GetAwaiter().GetResult()+stderr.GetAwaiter().GetResult());
        string build=Path.Combine(output,"generated");
        var fighter=FighterDataLoader.Load(File.ReadAllText(Path.Combine(build,"fighter.json")));
        Assert.NotNull(fighter.SourceNeutral);
        var sprite=SpriteBinding.Parse(File.ReadAllText(Path.Combine(build,"binding.json")),"owned-f50-return-pilot");
        return (new(fighter,File.ReadAllText(Path.Combine(build,"source-object-plan.json")),"owned canonical idle"),sprite);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void CanonicalIdleBirthAndActualSourceReturnUseDifferentAirAndClocks(int seat)
    {
        var (doc,sprite)=Birth.Value;
        var rival=new FighterDefinition("LegacyFreeze",
            [new CommandDefinition("Freeze",[],InputBits.HeavyPunch)],
            [new MoveDefinition("Freeze","Freeze",5,1,2,MoveAllowedStates.GroundIdle,
                superPause:new SuperPauseDefinition(3,0))]);
        var roster=seat==0?new FightRoster(doc.Fighter,rival):new FightRoster(rival,doc.Fighter);
        var plan=(seat==0?SourceObjectPlanLoader.Load(doc,null):SourceObjectPlanLoader.Load(null,doc))!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan);
        var start=new BattleState(0,[FighterState.Create(0,1000,-160,Facing.Right),FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
        FrameInput Make(BattleState s,InputBits inputs=0,InputBits opposition=0) =>
            R19F44C1ObjectHitStatesTests.Input(s,seat,inputs,opposition);
        BattleState VerifyReplay(BattleState s,FrameInput i) {
            var next=sim.Step(s,i).State;
            var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),i).State;
            Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(replay));
            return next;
        }
        string baseRole=AnimationResolver.ResolveClipName(start.Fighter(seat),AnimationSet.CreateFallback("ReturnPilot","#ffffff"));
        Assert.Equal("idle",sprite.ResolveStateClip(baseRole,"Standing"));
        Assert.Equal(9000,sprite.Clips[baseRole].Action);
        Assert.Equal(9000,doc.Fighter.SourceNeutral!.InitialAnimation);

        var created=VerifyReplay(start,Make(start));
        var root=created.Fighter(seat);
        Assert.Equal(9901,root.SourceNeutral!.Animation); // Two source ChangeAnims on entry consume birth AIR 9000.
        Assert.Equal(9901,sprite.Clips[$"sourceNeutral_{root.SourceNeutral.Animation}"].Action);
        Assert.Contains(FighterBoxes.GetHurtboxes(root,doc.Fighter),box=>(box.MaxX-box.MinX).ToDouble()==34);
        var walking=VerifyReplay(created,Make(created,seat==0?InputBits.Right:InputBits.Left));
        Assert.Null(walking.Fighter(seat).SourceNeutral);
        Assert.NotEqual(root.PositionX,walking.Fighter(seat).PositionX);
        var back=VerifyReplay(walking,Make(walking));
        Assert.Equal(9901,back.Fighter(seat).SourceNeutral!.Animation);

        var s=created;
        for(int t=1;t<=18;t++) {
            s=VerifyReplay(s,Make(s,t==1?InputBits.LightPunch:0,t==13?InputBits.HeavyPunch:0));
            if(t is >=13 and <=17) {
                var idle=s.Fighter(seat).SourceNeutral!;
                Assert.Equal(1810,idle.Animation); // Real source move owned the preceding AIR.
                Assert.Equal(11,idle.AnimationTick);
                Assert.Equal(13,idle.EntryFrame);
                Assert.Equal(t==17?1:0,idle.Ticks);
                Assert.Equal(1810,sprite.Clips[$"sourceNeutral_{idle.Animation}"].Action);
            }
        }
        Assert.Equal(9902,s.Fighter(seat).SourceNeutral!.Animation);
    }
}
