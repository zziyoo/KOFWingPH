using System.Text.Json;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Combat;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public sealed class R19F43ObjectFilterTests
{
    [Theory]
    [InlineData("C","S,HA",true)]     // matches live posture only; declared HitDef posture is not the current SCA
    [InlineData("A","S,NA",true)]     // matches attack class only
    [InlineData("C","S,NA",true)]     // both
    [InlineData("S","C,HA",false)]    // neither; declared posture is deliberately different
    [InlineData("A","C,SA",false)]
    public void SingleNegativeSlotUsesNativeUnionAtEachBoundary(string live,string attr,bool blocked)
    {
        var filter=new SourceNotHitBy(2,3,"C",["NA"]);
        Assert.False(filter.Excludes(1,live,attr));Assert.Equal(blocked,filter.Excludes(2,live,attr));
        Assert.Equal(blocked,filter.Excludes(4,live,attr));Assert.False(filter.Excludes(5,live,attr));
    }

    [Theory]
    [InlineData(0,0,"S","NA")] [InlineData(3599,2,"S","NA")] [InlineData(-1,1,"A","SA")]
    [InlineData(0,1,"SS","HA")] [InlineData(0,1,"L","SA")] [InlineData(0,1,"SC","XYZ")]
    public void RejectsUnprovedWindowsAndUnknownAttributes(int start,int duration,string poses,string attr) =>
        Assert.Throws<ArgumentException>(()=>new SourceNotHitBy(start,duration,poses,[attr]));

    static SourceObjectDefinition Definition(int ownedState,int start,int duration)
    {
        var doc=JsonSerializer.SerializeToElement(new{format=1,state=17,animation=31,frameStarts=new[]{0},initialStateType="S",
            initialMoveType="I",attackOwners=Array.Empty<int>(),initialVariables=new Dictionary<string,int>(),controllers=Array.Empty<object>()});
        var program=SourceControllerProgram.ParseObject(doc,12);
        var body=new SourceObjectCombatProfile(30,[new(0,ownedState,31,[new(-5,5,0,20)],[],sourceNotHitBy:new(start,duration,"C",["NA"]))]);
        return new("probe",13,program,combat:body);
    }
    [Theory]
    [InlineData(16,0,1)] [InlineData(17,11,2)]
    public void CannotBorrowAnotherStateOrOutliveItsClock(int id,int start,int duration) =>
        Assert.Throws<ArgumentException>(()=>Definition(id,start,duration));

    [Fact]
    public void UntypedOpponentIsRejectedAtRosterBindingBeforeFirstContact()
    {
        var normal=new MoveDefinition("strike","strike",1,3,1,attacks:[new(12,12,6,6,damage:7)]);
        var root=new FighterDefinition("sample",[new("strike",[],InputBits.LightPunch)],[normal]);
        var plan=new SourceObjectPlan([Definition(17,0,2)],[SourceObjectSpawnRule.OnRoundStart(0,"probe")]);
        Assert.Contains("sourced HitDef",Assert.Throws<ArgumentException>(()=>new BattleSimulation(new FightRoster(root,root),sourceObjects:plan)).Message);
    }

    [Fact]
    public void AbsenceIsNotAStandingNormalAttack()
    {
        var f=new SourceNotHitBy(1,1,"S",[]);
        Assert.Throws<InvalidOperationException>(()=>f.Excludes(1,null,"S,NA"));
        Assert.Throws<InvalidOperationException>(()=>f.Excludes(1,"S",null));
        Assert.False(f.Excludes(0,null,null));
    }
}
