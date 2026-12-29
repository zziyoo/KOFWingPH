using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F34ExplodTests
{
    internal static JsonElement E(string k,string v,params JsonElement[] a)=>JsonSerializer.SerializeToElement(new {kind=k,value=v,args=a});
    internal static JsonElement N(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    internal static Dictionary<string,int> Spec(int id=7,int lifetime=-2,int bind=1,int pause=0,int super=0,bool ignore=true)=>new() {
        ["id"]=id,["anim"]=900,["length"]=3,["loopstart"]=0,["x"]=4,["y"]=-2,["facing"]=1,
        ["target"]=0,["bindtime"]=bind,["removetime"]=lifetime,["pausemovetime"]=pause,["supermovetime"]=super,["ignorehitpause"]=ignore?1:0 };
    internal static FighterState[] Roots()=>[FighterState.Create(0,100,-20,Facing.Right),FighterState.Create(1,100,20,Facing.Left)];
    internal static void Create(SourceExplodFrame f,int frame=0,SourceExplodOwner? owner=null,Dictionary<string,int>? spec=null)=>
        f.Create(owner??new(0,0),owner?.HelperId is null?null:"helper",100,2,frame,spec??Spec(),new(0,0,0,0),Facing.Right);

    [Fact]
    public void ActualSourceProgramObservesItsEarlierEffectOperationsInTheSameTick()
    {
        object C(string kind,Dictionary<string,JsonElement> values)=>new {kind,condition=N(1),persistent=1,ignoreHitPause=false,values};
        var query=E("numexplod","",N(7));
        var program=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new {
            format=1,state=100,animation=100,frameStarts=new[]{0},initialMoveType="I",initialStateType="S",
            initialVariables=new Dictionary<string,int>{{"var(0)",0},{"var(1)",0}},attackOwners=Array.Empty<int>(),
            controllers=new[]{C("explod",Spec().ToDictionary(v=>v.Key,v=>N(v.Value))),
                C("varset",new(){{"var(0)",query}}),C("removeexplod",new(){{"id",N(7)}}),C("varset",new(){{"var(1)",query}})}
        }),0,6);
        var root=Roots()[0] with {MoveId="original",MoveStartedFrame=0,MoveElapsedFrames=0};
        var effects=new SourceExplodFrame(null);
        var result=program.Advance(root,Roots()[1],false,out _,out _,out _,effects:effects,frame:0);
        Assert.Equal(1,result.SourceAction!.Variables["var(0)"]);
        Assert.Equal(0,result.SourceAction.Variables["var(1)"]);
        Assert.Empty(effects.Commit(0,Roots(),[],0)!.Instances);
    }

    [Fact]
    public void SameFrameCreateRemoveAndQueryAreOrderedAndCreatorScoped()
    {
        var frame=new SourceExplodFrame(null);var root=new SourceExplodOwner(0,0);var child=new SourceExplodOwner(0,0,5);
        Create(frame);Create(frame);Create(frame,owner:child);Create(frame,owner:new(1,1));
        Assert.Equal(2,frame.Count(root,7));Assert.Equal(1,frame.Count(child,7));
        frame.Remove(root,7);Assert.Equal(0,frame.Count(root,7));Assert.Equal(1,frame.Count(child,7));
        Create(frame,spec:Spec(9));frame.Remove(root,-1);Assert.Equal(0,frame.Count(root));
        var committed=frame.Commit(0,Roots(),[],SourceObjectPause.None)!;
        Assert.Equal(2,committed.Instances.Count);Assert.Equal(3,committed.Removals.Count);
        Assert.All(committed.Removals,r=>Assert.Equal(SourceExplodExit.Explicit,r.Reason));
    }

    [Theory]
    [InlineData(-2,3,SourceExplodExit.AnimationEnd)]
    [InlineData(1,1,SourceExplodExit.Lifetime)]
    [InlineData(5,5,SourceExplodExit.Lifetime)]
    public void ExpiryIsVisibleToControllersBeforeTheLateRemoval(int lifetime,int ticks,SourceExplodExit reason)
    {
        var f=new SourceExplodFrame(null);Create(f,spec:Spec(lifetime:lifetime));
        var s=f.Commit(0,Roots(),[],SourceObjectPause.None)!;
        for(int t=1;t<ticks;t++){f=new(s);Assert.Equal(1,f.Count(new(0,0)));s=f.Commit(t,Roots(),[],0)!;}
        f=new(s);Assert.Equal(1,f.Count(new(0,0)));s=f.Commit(ticks,Roots(),[],0)!;
        Assert.Empty(s.Instances);Assert.Equal(reason,Assert.Single(s.Removals).Reason);
    }

    [Fact]
    public void LoopAndFiniteInstancesWithTheSameSourceIdHaveIndependentAgesAndIdentities()
    {
        var f=new SourceExplodFrame(null);Create(f);Create(f,spec:Spec(lifetime:-1));
        var s=f.Commit(0,Roots(),[],0)!;
        for(int t=1;t<8;t++)s=new SourceExplodFrame(s).Commit(t,Roots(),[],0)!;
        var loop=Assert.Single(s.Instances);Assert.Equal(2,loop.InstanceId);Assert.Equal(8,loop.Time);Assert.Equal(1,loop.AnimationTick);
        Assert.Equal(3,s.NextInstanceId);
    }

    [Theory]
    [InlineData(SourceObjectPause.Scripted)]
    [InlineData(SourceObjectPause.Super)]
    [InlineData(SourceObjectPause.MaxActivation)]
    public void FreezeDoesNotAgeRebindOrRefillAllowances(SourceObjectPause pause)
    {
        var f=new SourceExplodFrame(null);Create(f,spec:Spec(lifetime:-1,bind:-1,pause:2,super:2));
        var s=f.Commit(0,Roots(),[],0)!;
        var moved=Roots();moved[0]=moved[0] with {PositionX=50};
        s=new SourceExplodFrame(s).Commit(1,moved,[],pause)!;
        int age=pause==SourceObjectPause.MaxActivation?1:2;
        Assert.Equal(age,s.Instances[0].Time);
        var frozen=s.Instances[0];
        for(int t=2;t<6;t++)s=new SourceExplodFrame(s).Commit(t,Roots(),[],pause)!;
        Assert.Equal(frozen,s.Instances[0]);
        s=new SourceExplodFrame(s).Commit(6,Roots(),[],0)!;
        Assert.Equal(age+1,s.Instances[0].Time);
        s=new SourceExplodFrame(s).Commit(7,moved,[],pause)!;Assert.Equal(age+1,s.Instances[0].Time);
    }

    [Fact]
    public void HitpauseFreezesOnlyAnEffectWhoseExactCreatorHasHitpause()
    {
        var roots=Roots();roots[0]=roots[0] with {HitstopRemainingFrames=3};
        var f=new SourceExplodFrame(null);Create(f,spec:Spec(lifetime:-1,ignore:false));
        Create(f,owner:new(0,0,8),spec:Spec(lifetime:-1,ignore:false));Create(f,spec:Spec(lifetime:-1));
        var s=f.Commit(0,roots,[],0)!;
        Assert.Equal(new[]{0,1,1},s.Instances.Select(e=>e.Time));
    }

    [Fact]
    public void BindingUsesSettledRootAndFreezesLastPositionAfterBindTime()
    {
        var f=new SourceExplodFrame(null);Create(f,spec:Spec(lifetime:-1,bind:2));
        var roots=Roots();var s=f.Commit(0,roots,[],0)!;
        Assert.Equal(FixedPoint.FromInt(-16),s.Instances[0].X);
        roots[0]=roots[0] with {PositionX=10};s=new SourceExplodFrame(s).Commit(1,roots,[],0)!;
        Assert.Equal(FixedPoint.FromInt(14),s.Instances[0].X);
        roots[0]=roots[0] with {PositionX=100};s=new SourceExplodFrame(s).Commit(2,roots,[],0)!;
        Assert.Equal(FixedPoint.FromInt(14),s.Instances[0].X);
    }

    [Fact]
    public void BoundOffsetAndFacingCaptureBirthDirectionRatherThanFollowingLaterTurns()
    {
        var f=new SourceExplodFrame(null);Create(f,spec:Spec(lifetime:-1,bind:-1));
        var roots=Roots();var s=f.Commit(0,roots,[],0)!;
        roots[0]=roots[0] with{PositionX=10,Facing=Facing.Left};
        s=new SourceExplodFrame(s).Commit(1,roots,[],0)!;
        Assert.Equal(FixedPoint.FromInt(14),s.Instances[0].X);Assert.Equal(Facing.Right,s.Instances[0].Facing);
    }

    [Fact]
    public void FrozenBirthResolvesSettledTargetPositionAndP2FacingWithoutSpendingTime()
    {
        var spec=Spec(lifetime:-1,bind:-1);spec["target"]=2;
        var f=new SourceExplodFrame(null);Create(f,spec:spec);
        var roots=Roots();roots[1]=roots[1] with{PositionX=70};
        var s=f.Commit(0,roots,[],SourceObjectPause.Super)!;var effect=Assert.Single(s.Instances);
        Assert.Equal(0,effect.Time);Assert.Equal(FixedPoint.FromInt(66),effect.X);Assert.Equal(Facing.Left,effect.Facing);
        Assert.Equal(-1,effect.BindTime);
    }

    [Fact]
    public void CreatorRemovalDoesNotRemoveEffectsAndRoundCleanupHasItsOwnReason()
    {
        var f=new SourceExplodFrame(null);Create(f,owner:new(0,0,8),spec:Spec(lifetime:-1,bind:-1));
        var s=f.Commit(0,Roots(),[],0)!;
        s=new SourceExplodFrame(s).Commit(1,Roots(),[],0)!;
        Assert.Single(s.Instances);Assert.Empty(s.Removals);
        Assert.Equal(SourceExplodExit.RoundEnd,Assert.Single(s.Finish().Removals).Reason);
    }

    [Fact]
    public void CheckpointRetainsAllocatorOwnershipBindingAndAnimationAcrossResume()
    {
        var f=new SourceExplodFrame(null);Create(f,spec:Spec(lifetime:-1,bind:-1));
        var effects=f.Commit(0,Roots(),[],0)!;
        var domain=new SourceObjectsState(new string('A',64),1,[]) {Explods=effects};
        var state=new BattleState(1,Roots(),41,sourceObjects:domain);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(restored));
        for(int t=1;t<12;t++) {
            var a=new SourceExplodFrame(effects).Commit(t,Roots(),[],0)!;
            var b=new SourceExplodFrame(restored.SourceObjects!.Explods).Commit(t,Roots(),[],0)!;
            Assert.Equal(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b));
            effects=a;restored=new BattleState(t+1,Roots(),41,sourceObjects:new SourceObjectsState(new string('A',64),1,[]){Explods=b});
        }
    }
}
