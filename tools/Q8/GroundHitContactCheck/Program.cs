using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
int boundaries=0,restores=0,frames=0,rejects=0,steps=0,paused=0,returns=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
for(int variant=0;variant<2;variant++)
{
    int attackerSeat=1-seat,id=first^attackerSeat;
    var attacker=actors[id];
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();var state=new BattleState(0,[FighterState.Create(0,1000,-20,Facing.Right),FighterState.Create(1,1000,20,Facing.Left)],BattleState.CurrentStateVersion);
    bool reached=false;
    for(int t=0;t<40;t++)
    {
        var bits=variant==1&&t>=1?InputBits.Down:0;
        var atk=t==5?attacker.Commands[0].RequiredButtons:0;
        var input=new FrameInput(t,seat==0?bits:atk,seat==1?bits:atk);
        var checkpoint=BattleCheckpoint.Write(state);
        try{state=sim.Step(state,input).State;frames++;}
        catch(SourceGroundHitBoundaryException e)
        {
            Check(e.AttackerSeat==attackerSeat&&e.State==attacker.Moves[0].SourceProgram!.State&&e.Site==0,"wrong actual source site");
            var r=e.InitialReaction;
            Check(e.Clock.InitialAttackerPause==(id==0?3:1)&&r.Shake==(id==0?3:0)&&r.Hit==13,"ordinary clocks");
            Check(r.Reaction.State==(variant==0?5000:5010)&&r.ActiveTicks==0,"first reaction");
            Check(r.Reaction.Contact.GroundType==(id==0?2:1)&&r.Reaction.Contact.AnimType==(id==0?1:2),"source reaction type");
            Check(r.Reaction.Contact.StandFriction==BitConverter.SingleToUInt32Bits(id==0?.5f:.75f),"receiver friction");
            Check(e.Payment==(attacker.Moves[0].Attacks[0].Damage,10,5),"ordinary payment");
            Check(checkpoint.AsSpan().SequenceEqual(BattleCheckpoint.Write(state)),"partial payment");
            try{Make().Step(BattleCheckpoint.Read(checkpoint),input);throw new Exception("replay did not reject");}
            catch(SourceGroundHitBoundaryException rr){Check(rr.InitialReaction==r&&rr.Frame==e.Frame&&rr.State==e.State,"boundary restore");restores++;}
            for(int t2=0;t2<30;t2++)
            {
                var restored=JsonSerializer.Deserialize<SourceGroundHitClockFrame>(JsonSerializer.Serialize(r));
                if(t2==0)
                {try{e.Clock.Step(r with{Hit=r.Hit+1},false);throw new Exception("forged clock");}catch(ArgumentException){rejects++;}}
                var stop=t2%4==1;
                var s=e.Clock.Step(r,stop);
                Check(s==e.Clock.Step(restored,stop),"clock restore");
                steps++;
                if(stop){Check(s.After==r,"pause moved");paused++;}
                if(s.Reaction.ReturnState is int ret)
                {Check(ret==(variant==0?0:11)&&s.Reaction.DefenceReset&&r.Hit<0,"ordinary return");returns++;break;}
                r=s.After;
            }
            reached=true;boundaries++;break;
        }
    }
    Check(reached,"missing ordinary collision");
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad source receipt accepted");}
Reject(j=>j["sourceNeutral"]!["commonGroundHitContacts"]!["attackReceipts"]![0]!["controllerIndex"]=1);
Reject(j=>j["sourceNeutral"]!["commonGroundHitContacts"]!["attackReceipts"]![0]!["triggerTime"]=3);
Reject(j=>j["sourceNeutral"]!["commonGroundHitContacts"]!["attackReceipts"]![0]!["hitTime"]=5);
Reject(j=>j["sourceNeutral"]!["commonGroundHitContacts"]!["attackReceipts"]![0]!["damage"]=2);
Reject(j=>j["sourceNeutral"]!["commonGroundHitContacts"]!["receiverSha256"]="bad");
Reject(j=>j["sourceNeutral"]!["commonGroundHitContacts"]!["attackReceipts"]![0]!["attackerPause"]=3);
Reject(j=>j["sourceNeutral"]!["commonGroundHitContacts"]!["standFriction"]=.25);
Reject(j=>j["sourceNeutral"]!["commonGroundHitContacts"]!["attackReceipts"]![0]!["attackerSha256"]=new string('0',64));
Reject(j=>j["sourceNeutral"]!["commonGroundHitContacts"]!["attackReceipts"]![0]!["animType"]=2);
Reject(j=>j["sourceNeutral"]!["commonGroundHitContacts"]!["neutralPaymentBase"]!["attack"]=120);
Check(returns==boundaries,"missing return");
Console.WriteLine($"actual ordinary boundaries={boundaries} restores={restores} precontact steps={frames} local clocks={steps} pauses={paused} returns={returns} rejects={rejects}");
