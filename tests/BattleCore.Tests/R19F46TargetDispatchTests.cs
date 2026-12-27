using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F44C1ObjectHitStatesTests;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F46TargetDispatchTests
{
    // Acquire the root and two same-source-ID helpers by a real imported hit.
    // No target relation or order is synthesized by this test.
    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void StateControllerDefaultIsAllAndIndexAppliesAfterLiveHitIdFilter(int seat,bool guard)
    {
        var sim=R19F45DUnifiedTargetTests.Game(seat,copies:2);
        var state=Start(seat);
        for(int t=0;t<5;t++)state=sim.Step(state,R19F44C1ObjectHitStatesTests.Input(state,seat,
            t==2?InputBits.LightPunch:0,guard?(seat==0?InputBits.Right:InputBits.Left):0)).State;
        var owner=SourceTargetRelations.Identity(state,seat);
        var all=SourceTargetRelations.SelectForController(state,owner);
        Assert.Equal(new[]{0,1,2},all.Select(i=>i.InstanceId));
        Assert.All(all,i=>Assert.Equal(1-seat,i.Seat));
        Assert.Equal(all,SourceTargetRelations.SelectForController(state,owner,-7,-4));
        Assert.Equal(all,SourceTargetRelations.SelectForController(state,owner,27,-1));
        Assert.Equal(all[1],Assert.Single(SourceTargetRelations.SelectForController(state,owner,27,1)));
        Assert.Empty(SourceTargetRelations.SelectForController(state,owner,711,-1));
        Assert.Empty(SourceTargetRelations.SelectForController(state,owner,27,3));
        Assert.Empty(SourceTargetRelations.SelectForController(state,SourceTargetRelations.Identity(state,1-seat)));
        Assert.Equal(all,SourceTargetRelations.SelectForController(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),owner));
        // Only negative-path restore: deliberately retire one live identity but
        // keep its retained relation. Dispatch must not replace or renumber it.
        var tree=JsonNode.Parse(BattleCheckpoint.Write(state))!;
        tree["SourceObjects"]!["Instances"]!.AsArray().RemoveAt(0);
        var retired=BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree));
        Assert.Equal(3,SourceTargetRelations.Count(retired,owner));
        Assert.Equal(new[]{0,2},SourceTargetRelations.SelectForController(retired,owner).Select(i=>i.InstanceId));
        Assert.Equal(all[2],Assert.Single(SourceTargetRelations.SelectForController(retired,owner,-1,1)));
        Assert.Throws<InvalidOperationException>(()=>SourceTargetRelations.SelectForController(retired,all[1]));
    }
}
