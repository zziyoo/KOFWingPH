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
