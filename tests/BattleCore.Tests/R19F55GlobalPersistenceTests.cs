using System.Diagnostics;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F55GlobalPersistenceTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Zero=new(()=>Generate("zero"));
    private static readonly Lazy<SourceObjectPlanDocument> Default=new(()=>Generate("default"));

    private static SourceObjectPlanDocument Generate(string mode)
    {
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var dest=Path.Combine(root,"build/validation/f55",Guid.NewGuid().ToString("N"));
        var p=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/global_persistent_acceptance.py","--out",dest,"--case",mode})p.ArgumentList.Add(arg);
        using var child=Process.Start(p)!;
        var report=child.StandardOutput.ReadToEnd();var error=child.StandardError.ReadToEnd();
        Assert.True(child.WaitForExit(90000));
        Assert.True(child.ExitCode==0,report+error);
        string generated=Path.Combine(dest,"generated");
        Assert.True(File.Exists(Path.Combine(generated,"source-object-plan.json")),report+
            File.ReadAllText(Path.Combine(generated,"import-report.json")));
        return new(FighterDataLoader.Load(File.ReadAllText(Path.Combine(generated,"fighter.json"))),
            File.ReadAllText(Path.Combine(generated,"source-object-plan.json")),mode);
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void AuthoredNegativeZeroRechecksAfterRealDestructionOnEitherOwner(bool swap)
    {
        var a=swap?Zero.Value:Default.Value;
        var b=swap?Default.Value:Zero.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan);
        var start=BattleState.CreateDefault();
        var state=start;
        for(int f=0;f<12;f++){
            var input=FrameInput.Empty(state.Frame);
            var next=sim.Step(state,input).State;
            // No accepted duplicate while NumHelper still sees the prior live instance,
            // then the same original source site can create a new runtime identity.
            Assert.Equal((f%4==3)?0:2,next.SourceObjects!.Instances.Count);
            if(f%4!=3){
                Assert.Equal(new[]{0,1},next.SourceObjects!.Instances.Select(o=>o.OwnerSeat).Order());
                Assert.All(next.SourceObjects!.Instances,o=>Assert.Equal(f%4+1,o.StateTicks));
                Assert.Equal(new[]{2*(f/4)+1,2*(f/4)+2},next.SourceObjects!.Instances.Select(o=>o.InstanceId).Order());
            }
            Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(
                sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input).State));
            state=next;
        }
    }
}
