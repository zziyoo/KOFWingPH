using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using System.Text.Json.Nodes;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json")),id).Definition).ToArray();
int contacts=0,payments=0,returns=0,steps=0,restores=0,rejected=0,cap=0,attackFrozen=0,negative=0,nonNeutral=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
for(int variant=0;variant<5;variant++)
{
    int other=1-seat,id=first^other;
    var a=actors[id];var back=seat==0?InputBits.Left:InputBits.Right;
    int damage=id==0?1:3,get=id==0?5:7,give=id==0?3:4;
    int health=variant==2?damage+1:variant==3?damage:1000,pa=variant==1?2998:7,pr=variant==1?2999:8;
    var roster=new[]{actors[first],actors[1-first]};
    if(variant==4)
    {
        var j=JsonNode.Parse(File.ReadAllText(Path.Combine(args[0],labels[id],"out","fighter.json")))!;
        j["outgoingDamageMultiplier"]=1.25m;
        roster[other]=FighterDataLoader.LoadDocument(j.ToJsonString(),labels[id]).Definition;
    }
    BattleSimulation Make()=>new(new FightRoster(roster[0],roster[1]),new StageDefinition(-640,640,0,1));
    var sim=Make();var f=new[]{FighterState.Create(0,1000,-20,Facing.Right),FighterState.Create(1,1000,20,Facing.Left)};
    f[seat]=f[seat] with{Health=health,Power=pr};f[other]=f[other] with{Power=pa};
    var state=new BattleState(0,f,BattleState.CurrentStateVersion);
    bool contact=false,paid=false,done=false;
    for(int t=0;t<90;t++)
    {
        var before=state.Fighter(seat);var attackerBefore=state.Fighter(other);
        var raw=t>=2&&!paid?back|(variant==1?InputBits.Down:0):0;
        var atk=t==1?a.Commands[0].RequiredButtons:0;
        var input=new FrameInput(state.Frame,seat==0?raw:atk,seat==1?raw:atk);
        var bytes=BattleCheckpoint.Write(state);
        try
        {
            var result=sim.Step(state,input);state=result.State;
            var replay=Make().Step(BattleCheckpoint.Read(bytes),input);
            Check(BattleCheckpoint.Write(state).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay.State))&&result.Events.SequenceEqual(replay.Events),"payment restore");
            steps++;restores++;
            var after=state.Fighter(seat);var enemy=state.Fighter(other);
            if(!contact&&after.SourceGuardReaction is {} p)
            {
                Check(variant<3&&p.Clock.ActiveTicks==0&&p.Payment is {} receipt&&receipt.Damage==damage&&receipt.AttackerPower==get&&receipt.ReceiverPower==give,"pending source payment missing");
                Check(after.Health==health&&after.Power==pr&&enemy.Power==pa,"payment prematurely applied");
                Check(result.Events.Count(e=>e.Type==BattleEventType.Blocked&&e.Amount==0)==1,"contact receipt duplicated payment");
                contact=true;contacts++;
                var wire=JsonNode.Parse(BattleCheckpoint.Write(state))!;
                Check((string?)wire["RootSchema"]=="Q33/C/SourceGuardPayment","unversioned paid checkpoint");
                wire["RootSchema"]="Q31/C/SourceGuardReaction";
                try{BattleCheckpoint.Read(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(wire));throw new Exception("wrong paid discriminator accepted");}catch(System.Text.Json.JsonException){rejected++;}
                var wrong=state.Fighters.ToArray();wrong[seat]=after with{SourceGuardReaction=p with{Payment=p.Payment! with{Damage=damage+1}}};
                try{Make().Step(new BattleState(state.Frame,wrong,state.StateVersion),FrameInput.Empty(state.Frame));throw new Exception("tampered amount accepted");}catch(ArgumentException){rejected++;}
                wrong=state.Fighters.ToArray();wrong[seat]=after with{SourceGuardReaction=p with{Payment=null}};
                try{Make().Step(new BattleState(state.Frame,wrong,state.StateVersion),FrameInput.Empty(state.Frame));throw new Exception("missing payment accepted");}catch(ArgumentException){rejected++;}
                continue;
            }
            if(contact&&!paid)
            {
                Check(after.SourceGuardReaction?.Clock.ActiveTicks==1&&after.Health==health-damage&&after.Power==Math.Min(3000,pr+give)&&enemy.Power==Math.Min(3000,pa+get),"next action payment mismatch");
                Check(result.Events.Count(e=>e.Type==BattleEventType.SourceGuardDamage&&e.Amount==damage&&e.SourceFighterId==other&&e.TargetFighterId==seat)==1,"deferred payment event");
                Check(attackerBefore.HitstopRemainingFrames>0,"fixture did not exercise frozen attacker power");
                attackFrozen++;payments++;paid=true;if(variant==1)cap++;
                var wrong=state.Fighters.ToArray();wrong[other]=enemy with{Power=pa};
                try{Make().Step(new BattleState(state.Frame,wrong,state.StateVersion),FrameInput.Empty(state.Frame));throw new Exception("missing paid attacker power accepted");}catch(ArgumentException){rejected++;}
            }
            else if(paid)
            {
                Check(after.Health==health-damage&&after.Power==Math.Min(3000,pr+give)&&enemy.Power==Math.Min(3000,pa+get),"paid twice or lost payment");
                Check(!result.Events.Any(e=>e.Type==BattleEventType.SourceGuardDamage||e.Type==BattleEventType.Blocked),"duplicate event");
                if(after.SourceNeutral is {State:0 or 11}&&after.SourceGuardReaction is null){returns++;done=true;break;}
            }
        }
        catch(ArgumentException e) when(variant>=3&&e.Message.Contains("guard contact",StringComparison.OrdinalIgnoreCase))
        {
            Check(!contact&&!paid&&state.Fighter(seat).Health==health&&state.Frame>2,"unsupported payment accepted or mutated");
            if(variant==3)negative++;else nonNeutral++;
            done=true;break;
        }
    }
    Check(done&&(variant>=3||contact&&paid),"payment cycle not completed");
}
Console.WriteLine($"contacts={contacts} payments={payments} returns={returns} steps={steps} restores={restores} tamperRejects={rejected} cap={cap} frozenAttackerPayments={attackFrozen} lethalRejects={negative} nonNeutralRejects={nonNeutral}");
