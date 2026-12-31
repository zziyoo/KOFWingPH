using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;
public class Q324ExplodAnchorTests
{
    [Fact]
    public void NonQ16NativeBirthAndBindKeepExactAnchor()
    {
        var (p,a)=SourceRootExplodTransaction.Project(.1f,-.2f);
        Assert.NotNull(a);
        Assert.Equal(BitConverter.SingleToUInt32Bits(.1f),a.Value.X);
        Assert.Equal(BitConverter.SingleToUInt32Bits(-.2f),a.Value.Y);
        Assert.Equal(SourceFloat32.Project(a.Value.X),p.X);
        Assert.Equal(SourceFloat32.Project(a.Value.Y),p.Y);
        var frame=new SourceExplodFrame(new SourceExplodsState(1,[],[]));
        var owner=new SourceExplodOwner(0,0);
        string source=new('a',64);
        var visual=new SourceRootExplodVisual(17,-2,1,false,2,3,1,1,false,false,0,source,source);
        frame.CreateRoot(owner,0,0,1,0,2,0,0,-1,-1,0,0,false,1,p,Facing.Left,visual,false,a);
        var e=Assert.Single(frame.Snapshot().Instances);
        Assert.Equal(a,e.FloatAnchor);
        Assert.Equal(p.X-2,e.X);
        Assert.Equal(p.Y-3,e.Y);
        Assert.Equal(.1f-2,a.Value.WorldX(2,Facing.Left));
        Assert.Equal(-.2f-3,a.Value.WorldY(3));
        Assert.Throws<ArgumentException>(()=>new SourceExplodsState(2,[e with { X=e.X+1 }],[]));
    }
    [Fact]
    public void AnonymousNativeWorldExplodIsRenderedButExcludedFromCnsSelectors()
    {
        var frame=new SourceExplodFrame(new SourceExplodsState(1,[],[]));
        var owner=new SourceExplodOwner(0,0);
        string source=new('a',64);
        var visual=new SourceRootExplodVisual(17,0,1,false,2,3,1,1,false,false,0,source,source);
        var (p,a)=SourceRootExplodTransaction.Project(10,20);
        frame.CreateRoot(owner,53,0,1,6052,4,0,-1,-2,1,0,0,true,-1,p,Facing.Right,visual,false,a);
        frame.CreateRoot(owner,53,1,1,6052,4,0,7,-2,-1,0,0,true,1,p,Facing.Right,visual,false,a);
        Assert.Equal(1,frame.Count(owner));
        Assert.Equal(new[]{7},frame.Ids(owner));
        Assert.Equal(1,frame.Snapshot().Count(owner));
        Assert.False(frame.ModifyRoot(owner,99,2,2,null,17,source,source));
        Assert.True(frame.ModifyRoot(owner,-1,2,2,null,17,source,source));
        frame.Remove(owner,-1);
        var anonymous=Assert.Single(frame.Snapshot().Instances);
        Assert.Equal(-1,anonymous.SourceId);
        Assert.Equal(1,anonymous.BindTime);
        Assert.Equal(1f,anonymous.RootVisual!.ScaleX);
        Assert.Equal(0,frame.Count(owner));
        Assert.Throws<ArgumentException>(()=>new SourceExplodsState(3,[anonymous with{BindTime=2}],[]));
    }
    [Theory]
    [InlineData(0f,-0f)]
    [InlineData(1.25f,-2.5f)]
    public void ExactOldAnchorsDoNotChangeCheckpointSchema(float x,float y)
    {
        var (p,a)=SourceRootExplodTransaction.Project(x,y);
        Assert.Null(a);Assert.Equal((double)x,p.X.ToDouble());Assert.Equal((double)y,p.Y.ToDouble());
    }
}
