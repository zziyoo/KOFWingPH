using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;
public class Q338ExternalFightFxTests
{
    [Fact]
    public void BorrowedFightFxPreservesSeparateActorAndDefinitionOwnership()
    {
        string actor=new('a',64),definition=new('b',64);
        var values=new Dictionary<string,SourceActionValue>();
        foreach(var k in new[]{"postype","x","y","scalex","scaley","anim","id","bindtime","removetime","ownpal","ontop","pausemovetime","supermovetime","sprpriority","facing","ignorehitpause"})
            values[k]=new SourceActionValue(0);
        values["postype"]=new SourceActionValue(0,Text:"P1");
        values["anim"]=new SourceActionValue(61);
        var authored=new SourceActionEffect(200,4,3,42,"fightfxexplod",values);
        var request=new SourceExternalFightFx(1,64,17,200,3,42,61,true,3.25f,0,-1,actor,actor)
            {AuthoredExplod=authored,DefinitionOwner=definition,DefinitionArchive=definition};
        Assert.True(request.Valid);
        Assert.False((request with{DefinitionOwner=actor}).Valid);
        Assert.False((request with{DefinitionArchive=null}).Valid);
        Assert.False((request with{AuthoredExplod=null}).Valid);
        var frame=new SourceExplodFrame(new SourceExplodsState(1,[],[]));
        frame.RequestExternal(request);
        Assert.Equal(request,Assert.Single(frame.Snapshot().ExternalFightFx!));
    }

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
