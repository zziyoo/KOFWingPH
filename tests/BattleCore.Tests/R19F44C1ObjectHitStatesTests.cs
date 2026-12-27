using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F44C1ObjectHitStatesTests
{
    internal static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    internal static object N(int n)=>E("number",n.ToString());
    internal static object S(string s)=>E("symbol",s);
    internal static object B(string op,object a,object b)=>E("binary",op,a,b);
    internal static object C(string kind,object condition,string? key=null,object? value=null)=>new{
        kind,condition,persistent=1,ignoreHitPause=false,
        values=key is null?new Dictionary<string,object>():new Dictionary<string,object>{{key,value!}}};
    internal static SourceControllerProgram Program(int state,string type,string move,params object[] controllers)=>
        SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new{
            format=1,state,animation=state,frameStarts=new[]{0},initialMoveType=move,initialStateType=type,
            attackOwners=Array.Empty<int>(),initialVariables=new Dictionary<string,int>{{"var(0)",0},{"var(1)",0}},controllers}),300);

    // Explicit combat + closed local header/state corpus opts in. The root has no such graph.
    internal static SourceObjectPlan Plan(int owner,bool air=false,bool exit=true,bool terminal=false,int hp=80,int copies=1,int spawnX=0,SourceObjectHitOverride? hitOverride=null,int recoveryState=81,bool transientExit=false,IEnumerable<SourceRootScope>? scopes=null,bool crouch=false,bool rebirth=false,bool outgoing=false)
    {
        var entry=Program(80,air?"A":crouch?"C":"S","I",C("varadd",N(1),"var(1)",N(1)));
        var states=new List<SourceObjectStateEntry>();
        foreach(var (id,type) in new[]{(5000,"S"),(5010,"C"),(5020,"A"),(150,"S"),(152,"C"),(154,"A")}){
            var controls=new List<object>{C("varadd",B("=",S("time"),N(0)),"var(0)",N(id))};
            if(terminal)controls.Add(C("terminal",B("&&",B("=",S("alive"),N(0)),B(">=",S("time"),N(12)))));
            if(exit)controls.Add(C("selfstate",B("&&",B("<=",E("gethitvar","hittime"),N(0)),B(">=",S("time"),N(10))),"target",N(recoveryState)));
            states.Add(new(Program(id,type,"H",controls.ToArray()),new(type,"H","N")));
        }
        if(exit){
            string recoveryMove=recoveryState==5150?"H":"I";
            var recoveryControls=new List<object>{C("varadd",N(1),"var(1)",N(100))};
            if(transientExit)recoveryControls.Add(C("changestate",N(1),"target",N(82)));
            states.Add(new(Program(recoveryState,air?"A":"S",recoveryMove,recoveryControls.ToArray()),new(air?"A":"S",recoveryMove,"N")));
            if(transientExit)states.Add(new(Program(82,"S","H"),new("S","H","N")));
        }
        var body=new SourceObjectCombatProfile(hp,[new(0,80,80,[new(-10,10,0,45)],outgoing?[new(28,28,26,26,1,5,damage:7)]:[])],spawnX:spawnX,spawnY:air?15:0);
        var def=new SourceObjectDefinition("receiver",711,entry,combat:body,persistentLifetime:true,
            header:new(air?"A":crouch?"C":"S","I","N"),states:states,hitOverride:hitOverride);
        return new([def],rebirth?[SourceObjectSpawnRule.OnGlobalTick(owner,"receiver",JsonSerializer.SerializeToElement(B("=",E("numhelper","",N(711)),N(0))))]:
            Enumerable.Range(0,copies).Select(_=>SourceObjectSpawnRule.OnRoundStart(owner,"receiver")),rootScopes:scopes);
    }
    internal static FighterDefinition Fighter()=>new("f44c-owned",[new("strike",[],InputBits.LightPunch)],[
        new("strike","strike",1,5,12,attacks:[new(28,28,26,26,damage:11,guardDamage:0,hitstunFrames:8,
            blockstunFrames:8,hitstopFrames:2,contactGroup:1)])],allowStrikeClash:false);
    internal static BattleSimulation Game(SourceObjectPlan? plan=null)=>new(new(Fighter(),Fighter()),new StageDefinition(-640,640,0,1),sourceObjects:plan);
    internal static BattleState Start(int seat,int hp=1000)=>new(0,[
        FighterState.Create(0,hp,seat==0?0:-42,Facing.Right),FighterState.Create(1,hp,seat==0?42:0,Facing.Left)],BattleState.CurrentStateVersion);
    internal static FrameInput Input(BattleState s,int seat,InputBits own=0,InputBits other=0)=>new(s.Frame,seat==0?own:other,seat==1?own:other);

    [Theory] [InlineData(0,false,false)] [InlineData(1,false,false)]
    [InlineData(0,true,false)] [InlineData(1,true,false)]
    [InlineData(0,false,true)] [InlineData(1,false,true)]
    [InlineData(0,true,true)] [InlineData(1,true,true)]
    public void AcceptedContactRunsReceiverOwnedGraphAndControllerExit(int seat,bool air,bool guard)
    {
        var sim=Game(Plan(1-seat,air));var s=Start(seat);SourceObjectInstance? entered=null,recovered=null;
        int receipts=0,freeze=0;
        for(int t=0;t<40;t++){
            var before=s.SourceObjects?.Instances.SingleOrDefault();
            var input=Input(s,seat,t==2?InputBits.LightPunch:0,guard?(seat==0?InputBits.Right:InputBits.Left):0);
            var a=sim.Step(s,input);var b=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input);
            Assert.Equal(BattleCheckpoint.Write(a.State),BattleCheckpoint.Write(b.State));
            Assert.Equal(a.ObjectContacts.ToArray(),b.ObjectContacts.ToArray());s=a.State;
            var obj=Assert.Single(s.SourceObjects!.Instances);
            if(a.ObjectContacts.Any(c=>c.Incoming)){
                var hit=Assert.Single(a.ObjectContacts,c=>c.Incoming);Assert.Equal(guard,hit.Blocked);Assert.Equal(guard?0:11,hit.Damage);
                entered=obj;receipts++;
                Assert.Equal(guard?(air?154:150):(air?5020:5000),obj.StateNumber);
                Assert.Equal("H",obj.Execution.MoveType);Assert.Equal(0,obj.StateTicks);
                Assert.Equal(1-seat,obj.Flow!.Value.StateOwnerSeat);
            }
            if(before?.Combat?.HitstopRemaining>0){Assert.Equal(before.StateTicks+1,obj.StateTicks);freeze++;}
            if(obj.StateNumber==81)recovered??=obj;
        }
        Assert.Equal(1,receipts);Assert.NotNull(entered);Assert.NotNull(recovered);Assert.True(freeze>=2);
        Assert.Equal(entered.InstanceId,recovered.InstanceId);Assert.Equal(entered.CreatedFrame,recovered.CreatedFrame);
        Assert.Equal(entered.Facing,recovered.Facing);Assert.Equal(entered.StateNumber,recovered.Execution.Variables["var(0)"]);
        Assert.Equal("I",recovered.Execution.MoveType);Assert.True(recovered.Execution.Variables["var(1)"]>=100);
        Assert.Equal(guard?80:69,recovered.Combat!.Value.Health);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void NativeGetHitShakeAllowsStateBodyButDelaysHitTime(int seat)
    {
        var sim=Game(Plan(1-seat));var s=Start(seat);
        for(int t=0;t<4;t++)s=sim.Step(s,Input(s,seat,t==2?InputBits.LightPunch:0)).State;
        var before=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(5000,before.StateNumber);Assert.Equal(2,before.Combat!.Value.HitstopRemaining);
        s=sim.Step(s,Input(s,seat)).State;
        var next=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(1,next.StateTicks);Assert.Equal(5000,next.Execution.Variables["var(0)"]);
        using var json=JsonDocument.Parse(BattleCheckpoint.Write(s));
        var hit=json.RootElement.GetProperty("SourceObjects").GetProperty("Instances")[0].GetProperty("GetHit");
        Assert.Equal(8,hit.GetProperty("HitTime").GetInt32());Assert.Equal(1,hit.GetProperty("ShakeTime").GetInt32());
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void ZeroHitTimeDoesNotInventRecoveryWithoutController(int seat)
    {
        var sim=Game(Plan(1-seat,exit:false));var s=Start(seat);
        for(int t=0;t<60;t++)s=sim.Step(s,Input(s,seat,t==2?InputBits.LightPunch:0)).State;
        var obj=Assert.Single(s.SourceObjects!.Instances);
        Assert.Equal(5000,obj.StateNumber);Assert.Equal("H",obj.Execution.MoveType);Assert.True(obj.StateTicks>40);
        Assert.Equal(5000,obj.Execution.Variables["var(0)"]);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void LethalObjectHitRunsOwnGraphUntilAuthoredDestroy(int seat)
    {
        var sim=Game(Plan(1-seat,exit:false,terminal:true,hp:5));var s=Start(seat);bool zero=false;
        for(int t=0;t<30;t++){
            s=sim.Step(s,Input(s,seat,t==2?InputBits.LightPunch:0)).State;
            if(s.SourceObjects!.Instances.SingleOrDefault() is {} obj && obj.Combat!.Value.Health==0){zero=true;Assert.Equal(5000,obj.StateNumber);}
        }
        Assert.True(zero);Assert.Empty(s.SourceObjects!.Instances);Assert.Equal(1000,s.Fighter(1-seat).Health+11);
    }
}
