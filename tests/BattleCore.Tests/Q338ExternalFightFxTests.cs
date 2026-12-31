using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;
public class Q338ExternalFightFxTests
{
    [Fact]
    public void MissingCommonClipCannotFabricateCountOrLifetime()
    {
        string source=new('a',64);
        var owner=new SourceExplodOwner(0,0);
        var other=new SourceExplodOwner(1,1);
        var frame=new SourceExplodFrame(new SourceExplodsState(1,[],[]));
        var request=new SourceExternalFightFx(0,17,1,5100,8,2068,61,true,3.25f,0,1,source,source);
        frame.RequestExternal(request);
        Assert.Equal(request,Assert.Single(frame.Snapshot().ExternalFightFx!));
        Assert.Empty(frame.Snapshot().Instances);
        Assert.Null(frame.Snapshot().ObservedCount(owner));
        Assert.Null(frame.Snapshot().ObservedCount(owner,0));
        Assert.Equal(0,frame.Count(other));
        Assert.Equal(0,frame.Count(owner,4500));
        Assert.Throws<InvalidOperationException>(()=>frame.Count(owner,0));
        Assert.Throws<InvalidOperationException>(()=>frame.ModifyRoot(owner,0,1,1,null,17,source,source));
        frame.Remove(other,-1);
        Assert.Null(frame.Snapshot().ObservedCount(owner));
        frame.Remove(owner,4500);
        Assert.Null(frame.Snapshot().ObservedCount(owner));
        frame.Remove(owner,0);
        Assert.Null(frame.Snapshot().ExternalFightFx);
        Assert.Equal(0,frame.Count(owner));
        Assert.Throws<InvalidOperationException>(()=>frame.RequestExternal(request with{Animation=99}));
    }
}
