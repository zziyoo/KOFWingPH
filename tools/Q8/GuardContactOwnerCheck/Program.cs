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
    var back=seat==0?InputBits.Left:InputBits.Right;
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();var state=new BattleState(0,[FighterState.Create(0,1000,-20,Facing.Right),FighterState.Create(1,1000,20,Facing.Left)],BattleState.CurrentStateVersion);
    bool reached=false;
    for(int t=0;t<40;t++)
    {
        var bits=t>=2?back|(variant==1?InputBits.Down:0):0;
        var atk=t==1?attacker.Commands[0].RequiredButtons:0;
        var input=new FrameInput(t,seat==0?bits:atk,seat==1?bits:atk);
        var checkpoint=BattleCheckpoint.Write(state);
        try{state=sim.Step(state,input).State;frames++;}
        catch(SourceGuardContactBoundaryException e)
        {
            Check(e.AttackerSeat==attackerSeat&&e.SourceState==attacker.Moves[0].SourceProgram!.State&&e.HitDefSite==0,"wrong actual source site");
            Check(e.InitialAttackerPause==(id==0?2:4)&&e.InitialReaction.Shake==(id==0?2:1)&&e.InitialReaction.Hit==(id==0?6:4),"different guard clocks");
            Check(e.InitialReaction.Reaction.State==(variant==0?150:152)&&e.InitialReaction.ActiveTicks==0,"first actual reaction");
            Check(e.InitialReaction.Reaction.Contact.StandFriction==BitConverter.SingleToUInt32Bits(id==0?.5f:.75f)&&e.InitialReaction.Reaction.Contact.CrouchFriction==BitConverter.SingleToUInt32Bits(id==0?.5f:.75f),"receiver-owned friction not attacker fallback");
            Check(e.ProposedGuardDamage==1&&e.ProposedAttackerPower==5&&e.ProposedReceiverPower==3,"actual settlement receipt");
            Check(checkpoint.AsSpan().SequenceEqual(BattleCheckpoint.Write(state)),"partial payment escaped rejected step");
            try{Make().Step(BattleCheckpoint.Read(checkpoint),input);throw new Exception("replay did not reject");}
            catch(SourceGuardContactBoundaryException r){Check(r.InitialReaction==e.InitialReaction&&r.Frame==e.Frame&&r.SourceState==e.SourceState,"receipt restore");restores++;}
            reached=true;boundaries++;break;
        }
    }
    Check(reached,"missing guard collision");
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{FighterDataLoader.LoadDocument(j.ToJsonString(),"negative");}catch(FighterDataException){rejects++;return;}throw new InvalidOperationException("bad source owner accepted");}
Reject(j=>j["sourceNeutral"]!["commonGuardContacts"]!["attackReceipts"]![0]!["controllerIndex"]=1);
Reject(j=>j["sourceNeutral"]!["commonGuardContacts"]!["attackReceipts"]![0]!["triggerTime"]=3);
Reject(j=>j["sourceNeutral"]!["commonGuardContacts"]!["attackReceipts"]![0]!["hitTime"]=5);
Reject(j=>j["sourceNeutral"]!["commonGuardContacts"]!["attackReceipts"]![0]!["guardDamage"]=2);
Reject(j=>j["sourceNeutral"]!["commonGuardContacts"]!["attackReceipts"]![0]!["receiverSha256"]="bad");
Reject(j=>j["sourceNeutral"]!["commonGuardContacts"]!["attackReceipts"]![0]!["attackerPause"]=3);
Reject(j=>j["sourceNeutral"]!["commonGuardContacts"]!["standFriction"]=.25);
Reject(j=>j["sourceNeutral"]!["commonGuardContacts"]!["attackReceipts"]![0]!["attackerSha256"]=new string('0',64));
Console.WriteLine($"actual blocked boundaries={boundaries} restores={restores} precontact steps={frames} rejects={rejects}");
