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
int boundaries=0,restores=0,frames=0,rejects=0;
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
        var result=sim.Step(state,input);frames++;
        if(result.State.Fighter(seat).SourceGroundHitReaction is {} pending)
        {
            Check(pending.AttackerSeat==attackerSeat&&pending.SourceState==attacker.Moves[0].SourceProgram!.State&&pending.HitDefSite==0,"wrong actual source site");
            var r=pending.Clock;
            Check(result.State.Fighter(attackerSeat).HitstopRemainingFrames==(id==0?2:0)&&r.Shake==(id==0?3:0)&&r.Hit==13,"ordinary clock fields");
            Check(r.Reaction.State==(variant==0?5000:5010)&&r.ActiveTicks==0,"first ordinary reaction");
            Check(r.Reaction.Contact.GroundType==(id==0?2:1)&&r.Reaction.Contact.AnimType==(id==0?1:2),"source type");
            Check(r.Reaction.Contact.StandFriction==BitConverter.SingleToUInt32Bits(id==0?.5f:.75f),"receiver friction");
            Check(pending.Payment.Damage==attacker.Moves[0].Attacks[0].Damage&&pending.Payment.AttackerPower==10&&pending.Payment.ReceiverPower==5,"payment receipt");
            Check(checkpoint.AsSpan().SequenceEqual(BattleCheckpoint.Write(state)),"input mutation");
            var replay=Make().Step(BattleCheckpoint.Read(checkpoint),input);
            Check(BattleCheckpoint.Write(replay.State).AsSpan().SequenceEqual(BattleCheckpoint.Write(result.State)),"actual contact restore");restores++;
            reached=true;boundaries++;break;
        }
        state=result.State;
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

Console.WriteLine($"actual ordinary contacts={boundaries} restores={restores} steps={frames} rejects={rejects}");
