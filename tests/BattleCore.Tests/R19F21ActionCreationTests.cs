using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public sealed class R19F21ActionCreationTests
{
    private static string Fixture(string file)=>Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../tests/fixtures/r19-f21/",file));
    private static (BattleSimulation,SourceControllerProgram) Setup()
    {
        var f=FighterDataLoader.LoadDocument(File.ReadAllText(Fixture("fighter.json")),"original action fixture").Definition;
        var roster=new FightRoster(f,f);
        var doc=new SourceObjectPlanDocument(f,File.ReadAllText(Fixture("source-object-plan.json")),"original");
        return(new(roster,sourceObjects:SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster)),f.FindMoveById("GlobalOwnedState188")!.SourceProgram!);
    }
    [Fact] public void BothSeatsCreateAtElementWithControllerPoseAndRestoreOnce()
    {
        var (sim,_)=Setup();var state=BattleState.CreateDefault();BattleState? copy=null;
        var births=new Dictionary<(int,int),SourceObjectInstance>();
        for(int frame=0;frame<17;frame++){
            var input=new FrameInput(state.Frame,frame==2?InputBits.Right|InputBits.LightPunch:0,frame==2?InputBits.Left|InputBits.LightPunch:0);
            state=sim.Step(state,input).State;
            if(copy is not null){copy=sim.Step(copy,input).State;Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(copy));}
            foreach(var child in state.SourceObjects!.Instances.Where(i=>i.SourceId==73))births.TryAdd((child.OwnerSeat,child.CreatedFrame),child);
            if(frame==3)copy=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        }
        Assert.Equal(4,births.Count);
        foreach(int seat in new[]{0,1}){
            int sign=seat==0?1:-1;
            var first=births[(seat,4)];var second=births[(seat,5)];
            Assert.Equal(9,first.Space!.Value.Y.ToIntTruncated());
            Assert.Equal(8,second.Space!.Value.Y.ToIntTruncated());
            // The first sees +8 and var(9)=6. The second sees the later +9 and offset -4.
            Assert.Equal(FixedPoint.FromInt(-sign),second.Space.Value.X-first.Space.Value.X);
            Assert.Equal(seat==0?Facing.Right:Facing.Left,first.Facing);
        }
        Assert.DoesNotContain(state.SourceObjects!.Instances,i=>i.SourceId==73);
    }
    [Fact] public void ConditionsUseLocalClockAndHitpauseAndReentryResetPersistence()
    {
        var (_,program)=Setup();var baseState=FighterState.Create(0,1000,-100,Facing.Right) with {
            MoveId="GlobalOwnedState188",MoveStartedFrame=0,LogicState=FighterLogicState.Startup,PhaseRemainingFrames=9};
        var other=FighterState.Create(1,1000,100,Facing.Left);var calls=new List<SourceActionCreation>();
        FighterState Tick(FighterState f,int t,bool frozen=false)=>program.Advance(f with {MoveElapsedFrames=t},other,frozen,out _,out _,out _,create:calls.Add);
        var state=Tick(baseState,0);state=Tick(state,1);state=Tick(state,2,true);Assert.Empty(calls);
        state=Tick(state,2);state=Tick(state,2);Assert.Single(calls);
        state=Tick(state,3);Assert.Equal(2,calls.Count);
        state=Tick(state with {MoveStartedFrame=20},0);state=Tick(state,2);Assert.Equal(3,calls.Count);
        Assert.Equal(2,calls[0].Site);
    }
    [Fact] public void RepeatCountersAdvanceOnEligibleVisitsAndSurviveCheckpoint()
    {
        var (_,p)=Setup();var doc=JsonNode.Parse(p.ToJson())!;
        var c=doc["controllers"]![2]!;c["persistent"]=3;c["ignoreHitPause"]=true;
        c["condition"]=JsonNode.Parse("{\"kind\":\"number\",\"value\":\"1\",\"args\":[]}");
        var program=SourceControllerProgram.Parse(System.Text.Json.JsonDocument.Parse(doc.ToJsonString()).RootElement,p.AttackOwners.Count,9);
        var f=FighterState.Create(0,1000,-120,Facing.Right) with {MoveId="repeat",MoveStartedFrame=0,LogicState=FighterLogicState.Startup,PhaseRemainingFrames=9};
        var other=FighterState.Create(1,1000,120,Facing.Left);var calls=new List<SourceActionCreation>();
        f=program.Advance(f,other,false,out _,out _,out _,create:calls.Add);
        var state=new BattleState(1,[f,other],30);
        f=BattleCheckpoint.Read(BattleCheckpoint.Write(state)).Fighter(0);
        for(int t=1;t<=3;t++)f=program.Advance(f with {MoveElapsedFrames=t},other,true,out _,out _,out _,create:calls.Add);
        Assert.Equal(2,calls.Count);
    }
}
