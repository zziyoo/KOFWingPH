using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19CRootIdentityTests
{
    static object E(string kind,string value,params object[] args)=>new {kind,value,args};
    static object I(int n)=>E("number",n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    static object Eq(string target,string value)=>E("identityeq",target,E("identityliteral",value));
    static object Not(object v)=>E("unary","!",v);
    static object And(object a,object b)=>E("group","&&",a,b);
    static object Write(int order,int slot,object condition,object value)=>new{
        order,kind="VarSet",slot=$"var({slot})",condition,value,ignoreHitPause=false};
    static SourceObjectPlanDocument Doc(string id,string name,string author,bool includeIdentity=true,
        string selector="enemy.authorname",bool wrongValue=false)
    {
        var f=new FighterDefinition(id,[],[]);
        var p=new{
            schemaVersion=2,fighterId=id,definitions=new[]{new{id="unit",sourceId=7,totalFrames=2,lifetime="Persistent",
                program=new{format=1,state=100,animation=100,frameStarts=new[]{0},
                   initialMoveType="I",initialStateType="S",initialVariables=new Dictionary<string,int>(),
                   attackOwners=Array.Empty<int>(),controllers=Array.Empty<object>()}}},
            spawnRules=new[]{new{targetDefinitionId="unit",phase="GlobalTick",order=6,
                condition=Not(E("numhelper","",I(7))),ignoreHitPause=false}},commandRoutes=Array.Empty<object>(),
            rootVariableSlots=new[]{"var(20)","var(21)","var(22)"},
            globalControllers=new[]{
                Write(0,20,I(1),I(0)),
                Write(1,20,And(Eq("self.name","aMBer actor"),Eq(selector,"RED LAB")),I(7)),
                Write(2,21,I(1),I(0)),
                Write(3,21,Not(Eq("enemy.name","AMBER ACTOR")),I(9)),
                Write(4,22,I(1),wrongValue?Eq("self.authorname","Blue Lab"):I(0)),
                Write(5,22,Eq("self.authorname","bLUE LaB"),I(4))
            }
        };
        var json=JsonSerializer.SerializeToNode(p)!.AsObject();
        if(includeIdentity)json["rootIdentity"]=new JsonObject{{"name",name},{"authorName",author}};
        return new(f,json.ToJsonString(),id);
    }
    static SourceObjectPlanDocument Amber()=>Doc("RoleA","Amber Actor","Blue Lab");
    static SourceObjectPlanDocument Cobalt()=>Doc("RoleB","Cobalt Actor","Red Lab");
    static BattleSimulation Sim(SourceObjectPlanDocument a,SourceObjectPlanDocument b)
    {
        var roster=new FightRoster(a.Fighter,b.Fighter);
        var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        return new BattleSimulation(roster,sourceObjects:plan);
    }
    static BattleState Next(BattleSimulation sim,BattleState s)=>sim.Step(s,FrameInput.Empty(s.Frame)).State;

    [Theory]
    [InlineData(false)][InlineData(true)]
    public void RealRootGlobalWritersUseOwnAndOpposingImmutableSourceIdentities(bool swap)
    {
        var a=Amber();var b=Cobalt();var sim=swap?Sim(b,a):Sim(a,b);
        var state=Next(sim,BattleState.CreateDefault());
        var bank=state.SourceObjects!.RootVariables!;
        Assert.Equal(7,bank[swap?1:0]["var(20)"]);
        Assert.Equal(0,bank[swap?0:1]["var(20)"]);
        Assert.Equal(9,bank[swap?1:0]["var(21)"]);
        Assert.Equal(0,bank[swap?0:1]["var(21)"]);
        Assert.Equal(4,bank[swap?1:0]["var(22)"]);
        Assert.Equal(0,bank[swap?0:1]["var(22)"]);
        // Case folding is independent of position or facing; immutable source
        // identity is not the display label or the fighter's config ID.
        var f=state.Fighters.ToArray();
        state=new BattleState(state.Frame,[f[0] with {PositionX=f[1].PositionX,Facing=Facing.Left},
              f[1] with {PositionX=f[0].PositionX,Facing=Facing.Right}],state.StateVersion,
              roundTimerRemainingFrames:state.RoundTimerRemainingFrames,sourceObjects:state.SourceObjects);
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        for(int n=0;n<20;n++){state=Next(sim,state);restored=Next(sim,restored);Assert.Equal(BattleCheckpoint.Write(state),BattleCheckpoint.Write(restored));}
        Assert.Equal(7,state.SourceObjects!.RootVariables![swap?1:0]["var(20)"]);
    }

    [Fact]
    public void MissingOrUnsupportedProvidersAreRejectedBeforeAFrame()
    {
        var a=Amber();var b=Cobalt();
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,null));
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(a,Doc("RoleB","Cobalt Actor","Red Lab",false)));
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(Doc("RoleA","Amber Actor","Blue Lab",selector:"p2.name"),b));
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(Doc("RoleA","Amber Actor","Blue Lab",selector:"enemy1.authorname"),b));
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(Doc("RoleA","Amber Actor","Blue Lab",wrongValue:true),b));
        Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(Doc("RoleA","琥珀","Blue Lab"),b));
        var changed=Sim(a,Doc("RoleB","Cobalt Actor","Different Lab"));
        var original=Sim(a,b);var state=Next(original,BattleState.CreateDefault());
        var restored=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        Assert.Throws<ArgumentException>(()=>Next(changed,restored));
        var fresh=Next(changed,BattleState.CreateDefault());
        Assert.Equal(0,fresh.SourceObjects!.RootVariables![0]["var(20)"]);
    }
}
