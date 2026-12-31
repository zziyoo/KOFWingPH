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
    [Theory]
    [InlineData(0f,-0f)]
    [InlineData(1.25f,-2.5f)]
    public void ExactOldAnchorsDoNotChangeCheckpointSchema(float x,float y)
    {
        var (p,a)=SourceRootExplodTransaction.Project(x,y);
        Assert.Null(a);Assert.Equal((double)x,p.X.ToDouble());Assert.Equal((double)y,p.Y.ToDouble());
    }
}
