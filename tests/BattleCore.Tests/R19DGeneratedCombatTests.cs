using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19DGeneratedCombatTests
{
    public static IEnumerable<object[]> Cases() {
        foreach(string source in new[]{"real","owned-a","owned-b"})
        foreach(int seat in new[]{0,1})foreach(bool mirrored in new[]{false,true})
        foreach(string outcome in new[]{"hit","guard","whiff"})yield return [source,seat,mirrored,outcome];
    }
    [Theory] [MemberData(nameof(Cases))]
    public void GeneratedSourceExecutesNativeSettlementAndFullRecovery(string source,int seat,bool mirrored,string outcome)
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var fighter=FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(root,"tests/fixtures/combat-import/generated",source,"fighter.json")),source).Definition;
        var move=Assert.Single(fighter.Moves);var sim=new BattleSimulation(new FightRoster(fighter,fighter));
        int distance=outcome=="whiff"?240:30,sign=mirrored?-1:1;
        var state=new BattleState(0,[FighterState.Create(0,1000,-distance*sign,mirrored?Facing.Left:Facing.Right),
            FighterState.Create(1,1000,distance*sign,mirrored?Facing.Right:Facing.Left)],BattleState.CurrentStateVersion);
        var start=state;var defenderFacing=state.Fighter(1-seat).Facing;
        var guard=outcome=="guard"?(defenderFacing==Facing.Left?InputBits.Right:InputBits.Left):InputBits.None;
        var button=source=="owned-b"?InputBits.HeavyPunch:InputBits.LightPunch;
        var ticks=new HashSet<int>();var health=new List<int>();var stuns=new List<int>();
        int hitstopSamples=0;
        for(int tick=0;tick<90;tick++) {
            var input=tick==0?button:InputBits.None;
            state=sim.Step(state,new FrameInput(state.Frame,seat==0?input:guard,seat==1?input:guard)).State;
            var actor=state.Fighter(seat);var target=state.Fighter(1-seat);
            if(tick==0)Assert.Equal(move.MoveId,actor.MoveId);
            if(actor.MoveId==move.MoveId)ticks.Add(actor.MoveElapsedFrames);
            health.Add(target.Health);stuns.Add(target.StunRemainingFrames);
            if(actor.HitstopRemainingFrames>0)hitstopSamples++;
        }
        int damage=source=="real"?7:source=="owned-a"?29:37;
        int chip=source=="real"?0:source=="owned-a"?3:2;
        Assert.Equal(1000-(outcome=="hit"?damage:outcome=="guard"?chip:0),state.Fighter(1-seat).Health);
        Assert.Equal(outcome=="whiff" || outcome=="guard" && chip==0?0:1,health.Zip(health.Skip(1)).Count(x=>x.First!=x.Second));
        Assert.Equal(move.TotalFrames,ticks.Count);
        Assert.Equal(outcome=="whiff"?0:outcome=="hit"?move.Attacks[0].HitstunFrames:move.Attacks[0].BlockstunFrames,stuns.Max());
        Assert.Equal(outcome=="whiff"?0:outcome=="hit"?move.Attacks[0].GetPowerHit:move.Attacks[0].GetPowerGuard,state.Fighter(seat).Power);
        Assert.Equal(outcome=="whiff"?0:outcome=="hit"?move.Attacks[0].GivePowerHit:move.Attacks[0].GivePowerGuard,state.Fighter(1-seat).Power);
        Assert.Equal(outcome!="whiff",hitstopSamples>0);
        Assert.Null(state.Fighter(seat).MoveId);Assert.Equal(0,state.Fighter(seat).StunRemainingFrames);
        Assert.Equal(FighterLogicState.Standing,state.Fighter(seat).LogicState);
        Assert.Equal(0,state.Fighter(1-seat).StunRemainingFrames);
        Assert.Empty(FighterBoxes.GetActiveHitboxes(state.Fighter(seat),fighter));
        Assert.Equal(-1,state.Fighter(seat).SourceAction!.ActiveHitDef);
        Assert.Null(state.Fighter(1-seat).SourceAction);
        Assert.Null(start.Fighter(seat).SourceAction);
        if(source=="real") {
            Assert.Equal(outcome=="hit"?4:0,state.Fighter(seat).SourceAction!.Variables["fvar(13)"]);
            Assert.Equal(outcome=="guard"?8:0,state.Fighter(seat).SourceAction!.Variables["fvar(10)"]);
        }
        var row=Assert.Single(MoveListBuilder.BuildRows(new FightRoster(fighter,fighter),seat));
        Assert.Equal((move.StartupFrames,move.ActiveFrames,move.RecoveryFrames),(row.StartupFrames,row.ActiveFrames,row.RecoveryFrames));
        Assert.Equal(11,row.ActionBufferFrames);
    }
}
