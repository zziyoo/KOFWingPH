using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public sealed class R19F22SourcePrecisionTests
{
    private static uint B(float n)=>BitConverter.SingleToUInt32Bits(n);
    private static float F(uint n)=>BitConverter.UInt32BitsToSingle(n);
    [Fact] public void IntegerBinary32MatchesIndependentIeeeOperationsAndLongAccumulation()
    {
        uint a=B(0.1f),sum=0;float expected=0;
        for(int i=0;i<100000;i++){
            sum=SourceFloat32.Add(sum,a);expected+=0.1f;
            Assert.Equal(B(expected),sum);
        }
        Assert.Equal(0x80000000u,SourceFloat32.Multiply(B(-0.0f),B(3f)));
        Assert.Equal(0u,SourceFloat32.Add(B(-1f),B(1f)));
        uint seed=31;
        for(int i=0;i<20000;i++){
            seed=unchecked(seed*1664525+1013904223);uint x=seed&0x807fffff|((seed>>25)%200+20)<<23;
            seed=unchecked(seed*1664525+1013904223);uint y=seed&0x807fffff|((seed>>25)%200+20)<<23;
            float product=F(x)*F(y),added=F(x)+F(y);
            if(float.IsFinite(product))Assert.Equal(B(product),SourceFloat32.Multiply(x,y));
            else Assert.Throws<OverflowException>(()=>SourceFloat32.Multiply(x,y));
            if(float.IsFinite(added))Assert.Equal(B(added),SourceFloat32.Add(x,y));
        }
        Assert.Throws<ArgumentException>(()=>SourceFloat32.Add(0x7f800000,0));
        Assert.Equal(0L,SourceFloat32.Project(B(0.5f/65536)).RawValue);
        Assert.Equal(2L,SourceFloat32.Project(B(1.5f/65536)).RawValue);
        Assert.Equal(-2L,SourceFloat32.Project(B(-1.5f/65536)).RawValue);
    }
    [Theory]
    [InlineData(0.0000995f,false)]
    [InlineData(0.0001005f,true)]
    [InlineData(0.999999f,true)]
    [InlineData(1.000001f,true)]
    public void SourceDistanceReadsAuthoritativeBinary32BeforeRoundedPresentation(float distance,bool behind)
    {
        foreach(var face in new[]{Facing.Right,Facing.Left}){
            var direction=face==Facing.Right?1:-1;
            var motion=new SourceObjectFloatMotion(B(distance*direction),0,0,0);
            var context=new ObjectSpaceContext(motion.Project(),face,0,0,0,motion);
            Assert.Equal(behind,context.OpponentBehind(false));
            Assert.Equal(distance>=1f,context.OpponentBehind(true));
        }
    }
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ActualFloatHelperTurnUsesSourceXAcrossTheEpsilonAndRestoresSnapshot(int seat)
    {
        // Place the opponent at source X=0 and the helper at that exact world
        // position. Its first tick crosses behind by less than native epsilon,
        // even though the rounded presentation would already trigger Turn.
        int direction=seat==0?1:-1;
        var facing=seat==0?Facing.Right:Facing.Left;
        var positive=new {kind="symbol",value="p2behind",args=Array.Empty<object>()};
        var program=new {format=1,state=912,animation=0,frameStarts=new[]{0},initialMoveType="I",
            initialStateType="S",initialPhysics="N",sourceFloatMotion=true,initialSourceVelocity=new {x=B(0.0000995f),y=0u},
            initialVariables=new Dictionary<string,int>(),attackOwners=Array.Empty<int>(),controllers=new[]{new {
                kind="turn",condition=positive,ignoreHitPause=false,persistent=1,values=new Dictionary<string,object>()}}};
        var definition=new {id="edge",sourceId=912,totalFrames=20,program};
        string config=R19F12ObjectSpaceTests.Plan([definition],new {phase="RoundStart",targetDefinitionId="edge",
            space=new {basis="Parent",x=100,y=0}});
        var sim=R19F12ObjectSpaceTests.Sim(config,true);
        var roots=BattleState.CreateDefault().Fighters.ToArray();
        roots[seat]=roots[seat] with {PositionX=-100*direction,Facing=facing};
        roots[1-seat]=roots[1-seat] with {PositionX=0,Facing=seat==0?Facing.Left:Facing.Right};
        var state=R19F12ObjectSpaceTests.Step(sim,new BattleState(0,roots,BattleState.CreateDefault().StateVersion));
        SourceObjectInstance Item(BattleState s)=>s.SourceObjects!.Instances.Single(x=>x.OwnerSeat==seat&&x.SourceId==912);
        Assert.Equal(0u,Item(state).FloatMotion!.Value.X);
        state=R19F12ObjectSpaceTests.Step(sim,state);
        Assert.Equal(B(0.0000995f*direction),Item(state).FloatMotion!.Value.X);
        Assert.Equal(facing,Item(state).Facing);
        var copy=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        state=R19F12ObjectSpaceTests.Step(sim,state);copy=R19F12ObjectSpaceTests.Step(sim,copy);
        Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(copy));
        Assert.Equal(facing,Item(state).Facing);
        Assert.Equal(B(0.0000995f*direction+0.0000995f*direction),Item(state).FloatMotion!.Value.X);
        state=R19F12ObjectSpaceTests.Step(sim,state);copy=R19F12ObjectSpaceTests.Step(sim,copy);
        Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(copy));
        Assert.NotEqual(facing,Item(state).Facing);
        Assert.Equal(B(0.0000995f*direction),Item(state).FloatMotion!.Value.VelocityX);
    }
    [Fact] public void ActualCreatedObjectsPreserveFractionalVelocityAcrossStatesLandingAndRestore()
    {
        string At(string leaf)=>Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../tests/fixtures/r19-f22",leaf));
        var f=FighterDataLoader.LoadDocument(File.ReadAllText(At("fighter.json")),"original precision graph").Definition;
        var roster=new FightRoster(f,f);var doc=new SourceObjectPlanDocument(f,File.ReadAllText(At("source-object-plan.json")),"original");
        var sim=new BattleSimulation(roster,sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster));
        var state=BattleState.CreateDefault();BattleState? copy=null;
        var prior=new Dictionary<int,SourceObjectInstance>();var entered=new HashSet<(int,int)>();int birthCount=0;
        for(int t=0;t<50;t++){
            var input=new FrameInput(state.Frame,t==2?InputBits.Right|InputBits.LightPunch:0,t==2?InputBits.Left|InputBits.LightPunch:0);
            state=sim.Step(state,input).State;
            if(copy is not null){copy=sim.Step(copy,input).State;Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(copy));}
            foreach(var obj in state.SourceObjects!.Instances.Where(o=>o.SourceId==73)){
                var m=obj.FloatMotion!.Value;entered.Add((obj.OwnerSeat,obj.StateNumber));
                float x,y,vx,vy;
                if(!prior.TryGetValue(obj.InstanceId,out var old)){
                    birthCount++;
                    int sign=obj.OwnerSeat==0?1:-1;
                    x=(obj.CreatedFrame==4?-106:-107)*sign;y=obj.CreatedFrame==4?9:8;
                    vx=1.23456789f*sign;vy=2.1000001f;
                }else{
                    var a=old.FloatMotion!.Value;x=F(a.X);y=F(a.Y);vx=F(a.VelocityX);vy=F(a.VelocityY);
                }
                int tick=old?.StateTicks??0;int sourceState=old?.StateNumber??803;
                if(sourceState==803){
                    if(tick==1)vx=0.987654321f*(obj.OwnerSeat==0?1:-1);
                    vy-=0.37500003f;
                    if(tick==2){vx*=0.9f;vy*=1.1f;}
                    if(tick==3){sourceState=804;tick=0;}
                }
                if(sourceState==804){
                    vy-=0.37500003f;
                    if(y<=0 && vy<0){sourceState=805;tick=0;}
                }
                if(sourceState==805){if(tick==0){vx=obj.OwnerSeat==0?0.0f:-0.0f;vy=0;y=0;}}
                x+=vx;y+=vy;
                Assert.Equal(sourceState,obj.StateNumber);
                Assert.Equal(B(x),m.X);Assert.Equal(B(y),m.Y);
                Assert.Equal(B(vx),m.VelocityX);Assert.Equal(B(vy),m.VelocityY);
                Assert.Equal(SourceFloat32.Project(m.X),obj.Space!.Value.X);
                prior[obj.InstanceId]=obj;
            }
            if(t==6)copy=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        }
        Assert.Equal(4,birthCount);Assert.Equal(6,entered.Count);
        Assert.DoesNotContain(state.SourceObjects!.Instances,o=>o.SourceId==73);
    }
}
