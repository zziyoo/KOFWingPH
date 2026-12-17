using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;
public sealed class R18CChargeTests
{
    static FighterDefinition Load(string mode) {
        var path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data/characters",
            $"terry98-mvp-d-{mode}", $"{mode}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path),path);
    }
    public static IEnumerable<object[]> Inputs() =>
        from seat in new[] {0,1} from strong in new[] {false,true}
        from max in new[] {false,true} from outcome in new[] {"hit","guard","whiff"}
        select new object[]{seat,strong,max,outcome};
    [Theory,MemberData(nameof(Inputs))]
    public void RealGroundInputOnEitherSide(int seat,bool strong,bool max,string outcome)
    {
        var f=Load("default"); var roster=new FightRoster(f,f,usePlayerRecoveryRules:true);
        var sim=new BattleSimulation(roster,new StageDefinition(-1000,1000,0,32));
        int gap=outcome=="whiff"?300:35;
        var actors=new[]{FighterState.Create(0,1000,-gap,Facing.Right),FighterState.Create(1,1000,gap,Facing.Left)};
        if(max)actors[seat]=actors[seat] with { MaxModeRemainingFrames=600 };
        var s=new BattleState(0,actors,BattleState.CurrentStateVersion);
        InputBits front=seat==0?InputBits.Right:InputBits.Left, back=seat==0?InputBits.Left:InputBits.Right;
        var events=new List<BattleEvent>(); bool? sawMaxImpact=null;
        void Step(InputBits button) {
            var other=outcome=="guard"?front:InputBits.None;
            var r=sim.Step(s,new FrameInput(s.Frame,seat==0?button:other,seat==1?button:other));s=r.State;events.AddRange(r.Events);
            if(r.Events.Any(e=>e.Type==BattleEventType.Hit)){
                Assert.Equal(max?12.5:12,s.Fighter(1-seat).VelocityY.ToDouble(),4);
                Assert.Equal(max?2.5:2,Math.Abs(s.Fighter(1-seat).VelocityX.ToDouble()),4);sawMaxImpact=max;
            }
        }
        foreach(var key in new[]{back,back|InputBits.Down,InputBits.Down,InputBits.Down|front,front|(strong?InputBits.HeavyKick:InputBits.LightKick)}) Step(key);
        string id="TerryPowerCharge"+(strong?1510:1500);
        Assert.Equal(id,s.Fighter(seat).MoveId);
        var m=f.FindMoveById(id)!;
        Assert.Equal((strong?16:11,4,strong?24:19),(m.StartupFrames,m.ActiveFrames,m.RecoveryFrames));
        var row=Assert.Single(MoveListBuilder.BuildRows(roster,seat),r=>r.Move.MoveId==id);
        Assert.Equal((MoveListPage.Special,5),(row.Page,row.ActionBufferFrames));
        Assert.All(m.Cancels,r=>{Assert.True(r.AllowWhiff);Assert.Equal((m.StartupFrames+1,m.StartupFrames+3),(r.WindowFirstFrame,r.WindowLastFrame));});
        Assert.Equal(2,m.Cancels.Count);
        for(int i=0;i<150;i++)Step(InputBits.None);
        var contacts=events.Where(e=>e.Type is BattleEventType.Hit or BattleEventType.Blocked).ToList();
        if(outcome=="whiff") Assert.Empty(contacts);
        else Assert.Equal(outcome=="hit"?BattleEventType.Hit:BattleEventType.Blocked,Assert.Single(contacts).Type);
        if(outcome=="hit")Assert.Equal(max,sawMaxImpact);
        Assert.False(s.Fighter(seat).IsInMove);
    }
    [Theory]
    [InlineData(false, false)] [InlineData(false, true)] [InlineData(true, false)] [InlineData(true, true)]
    public void OriginalStrictWhiffWindowDispatchesBothStrengths(bool strong,bool heavyTackle) {
        var f=Load("default");var sim=new BattleSimulation(new FightRoster(f,f),new StageDefinition(-1000,1000,0,32));
        var s=new BattleState(0,[FighterState.Create(0,1000,-300,Facing.Right),FighterState.Create(1,1000,300,Facing.Left)],BattleState.CurrentStateVersion);
        void Step(InputBits key) => s=sim.Step(s,new FrameInput(s.Frame,key,InputBits.None)).State;
        foreach(var key in new[]{InputBits.Left,InputBits.Left|InputBits.Down,InputBits.Down,InputBits.Down|InputBits.Right,
            InputBits.Right|(strong?InputBits.HeavyKick:InputBits.LightKick)})Step(key);
        string charge="TerryPowerCharge"+(strong?1510:1500);
        Assert.Equal(charge,s.Fighter(0).MoveId);
        int entry=strong?16:11;
        while(s.Fighter(0).MoveElapsedFrames<entry-1)Step(InputBits.None);
        Step(InputBits.Right); Step(InputBits.Down);
        Assert.Equal(charge,s.Fighter(0).MoveId);
        Step(InputBits.Down|InputBits.Right|(heavyTackle?InputBits.HeavyPunch:InputBits.LightPunch));
        Assert.Equal("TerryRisingTackle"+(heavyTackle?1210:1200),s.Fighter(0).MoveId);
        Assert.Equal(1000,s.Fighter(1).Health);
    }
    [Fact] public void DefaultStatesNeverLeakIntoMowMode(){
        Assert.Null(Load("mode2").FindMoveById("TerryPowerCharge1500"));
        Assert.Null(Load("mode2").FindMoveById("TerryPowerCharge1510"));
    }
}
