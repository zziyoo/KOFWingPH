using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class MainCancelSummaryTests
{
    [Fact]
    public void ContactOnlyFullWindowIsNotAFreeFullCancel()
    {
        var source=new MoveDefinition("source","source",2,3,5,cancels:[
            new CancelDefinition("target",0,9,MoveCancelPhases.Startup|MoveCancelPhases.Active|MoveCancelPhases.Recovery,
                requiresHitConfirm:true,requiresBlockConfirm:true)]);
        var target=new MoveDefinition("target","target",2,2,2);
        var f=new FighterDefinition("test",[new("source",[],InputBits.LightPunch),new("target",[],InputBits.HeavyPunch)],[source,target]);
        var row=MoveListBuilder.BuildRows(new FightRoster(f,f),0).Single(r=>r.Move.MoveId=="source");
        Assert.Equal(new[]{new MoveFrameWindow(1,10)},row.CancelWindows);
        Assert.False(row.CancelCoversWholeMove);
        Assert.Empty(row.CancelWhiffWindows);
        Assert.Equal(row.CancelWindows,row.CancelHitWindows);
        Assert.Equal(row.CancelWindows,row.CancelBlockWindows);
        Assert.Empty(row.CancelReversalWindows);
    }

    [Fact]
    public void EditorSnapshotPreservesEachTargetAndFreshMotionSetting(){
        var source=new MoveDefinition("source","source",2,3,5,cancels:[
            new CancelDefinition("whiff",0,9,MoveCancelPhases.Startup|MoveCancelPhases.Active|MoveCancelPhases.Recovery,
                allowWhiff:true,retainBufferedMotionHelper:true,requireFreshMotion:true),
            new CancelDefinition("hit",4,8,MoveCancelPhases.Active|MoveCancelPhases.Recovery,
                requiresHitConfirm:true)]);
        var whiff=new MoveDefinition("whiff","whiff",2,2,2);
        var hit=new MoveDefinition("hit","hit",2,2,2);
        var f=new FighterDefinition("test",[new("source",[],InputBits.LightPunch),new("whiff",[],InputBits.HeavyPunch),new("hit",[],InputBits.HeavyKick)],[source,whiff,hit],useCommandPriority:true);
        var view=FighterAuthoring.FromDefinition(f).FindMove("source")!;
        var a=Assert.Single(view.Cancels,c=>c.TargetMoveId=="whiff");
        Assert.True(a.AllowWhiff);Assert.True(a.RequireFreshMotion);Assert.True(a.RetainBufferedMotionHelper);
        var b=Assert.Single(view.Cancels,c=>c.TargetMoveId=="hit");
        Assert.True(b.RequiresHitConfirm);Assert.False(b.RequiresBlockConfirm);Assert.False(b.AllowWhiff);Assert.False(b.RequireFreshMotion);
        var row=MoveListBuilder.BuildRows(new FightRoster(f,f),0).Single(r=>r.Move.MoveId=="source");
        Assert.True(row.CancelCoversWholeMove);
        Assert.Equal(new[]{new MoveFrameWindow(1,10)},row.CancelWhiffWindows);
        Assert.Equal(new[]{new MoveFrameWindow(5,9)},row.CancelHitWindows);
    }
}
