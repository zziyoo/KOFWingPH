using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using System.Text.Json.Nodes;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
var labels=new[]{"Amber","Slate"};
int contacts=0,steps=0,restores=0,movingSteps=0,returns=0,payments=0,wallRejects=0,negative=0,standing=0,crouching=0,originRejects=0;
foreach(var root in args)
{
 var actors=labels.Select(id=>FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(root,id,"out","fighter.json")),id).Definition).ToArray();
 bool paid=actors[0].Moves[0].Attacks[0].GuardDamage>0;
 var wrongCorner=JsonNode.Parse(File.ReadAllText(Path.Combine(root,"Amber","out","fighter.json")))!;
 wrongCorner["sourceNeutral"]!["commonGuardContacts"]!["attackReceipts"]![0]!["motionCornerpush"]=1;
 try{FighterDataLoader.LoadDocument(wrongCorner.ToJsonString(),"bad-corner");throw new Exception("bad corner proof accepted");}catch(FighterDataException){negative++;}

 for(int first=0;first<2;first++)
 for(int seat=0;seat<2;seat++)
 for(int variant=0;variant<5;variant++)
 {
    int other=1-seat,id=first^other;
    var a=actors[id];var back=seat==0?InputBits.Left:InputBits.Right;
    // Keep the receiver two units from the wall for the boundary case.
    int sx=variant==3?-38:-20,ex=variant==3?2:20;
    int border=variant==3?40:640;
    if(seat==1){sx=variant==3?-2:-20;ex=variant==3?38:20;}
    var stage=new StageDefinition(-border,border,0,1);
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),stage);
    var sim=Make();var roots=new[]{FighterState.Create(0,1000,sx,Facing.Right),FighterState.Create(1,1000,ex,Facing.Left)};
    if(variant==4){roots[0]=roots[0] with{PositionX=FixedPoint.FromRaw(300L*65536+1)};roots[1]=roots[1] with{PositionX=FixedPoint.FromRaw(340L*65536+1)};}
    var state=new BattleState(0,roots,BattleState.CurrentStateVersion);
    bool contact=false,done=false;float pos=seat==0?sx:ex,attackerX=seat==0?ex:sx,local=0;
    int shake=-1,hit=-1,knockTime=0,holdSlide=id==0?6:4,attackFreeze=0;
    for(int t=0;t<100;t++)
    {
        var before=state.Fighter(seat);
        bool down=variant==1||variant==2&&before.SourceGuardReaction?.Clock.ActiveTicks%2==1;
        var raw=t>=2&&(!contact||before.SourceGuardReaction is not null)?back|(down?InputBits.Down:0):0;
        var atk=t==1?a.Commands[0].RequiredButtons:0;
        var input=new FrameInput(state.Frame,seat==0?raw:atk,seat==1?raw:atk);
        var bytes=BattleCheckpoint.Write(state);
        try
        {
            var result=sim.Step(state,input);state=result.State;
            var replay=Make().Step(BattleCheckpoint.Read(bytes),input);
            Check(BattleCheckpoint.Write(state).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay.State))&&result.Events.SequenceEqual(replay.Events),"motion restore");
            steps++;restores++;
            var after=state.Fighter(seat);var enemy=state.Fighter(other);
            if(!contact&&after.SourceGuardReaction is {} p)
            {
                Check(p.Motion is not null&&p.Clock.ActiveTicks==0&&after.VelocityX==FixedPoint.Zero&&after.PositionX==FixedPoint.FromInt((int)pos),"initial motion owner");
                Check((p.Payment is not null)==paid,"payment and motion owner");
                contact=true;contacts++;shake=id==0?2:1;hit=id==0?6:4;attackFreeze=id==0?1:3;
                var wrong=state.Fighters.ToArray();wrong[seat]=after with{SourceGuardReaction=p with{Motion=null}};
                try{Make().Step(new BattleState(state.Frame,wrong,state.StateVersion),FrameInput.Empty(state.Frame));throw new Exception("missing motion accepted");}catch(ArgumentException){negative++;}
                continue;
            }
            if(contact&&before.SourceGuardReaction is not null)
            {
                if(shake==0&&hit>=0)
                {
                    if(knockTime==0)local=id==0?-4:-6;
                    if(knockTime==holdSlide)local=0;
                    float delta=seat==0?local:-local;
                    pos+=delta;
                    if(delta!=0)movingSteps++;
                    // Receiver's actual movement constants, no legacy linear decay.
                    local*=id==0?.5f:.75f;
                    if(down)crouching++;else {standing++;if(Math.Abs(local)<1)local=0;}
                    knockTime++;
                }
                if(shake>0)shake--;
                if(shake==0&&hit>=0)hit--;
                Check(after.PositionX==FixedPoint.FromRaw((long)(pos*65536))&&enemy.PositionX==FixedPoint.FromInt((int)attackerX),"world displacement differs from source");
                if(after.SourceGuardReaction is {} p2)
                {
                    Check(p2.Clock.Reaction.VelocityX==BitConverter.SingleToUInt32Bits(local)||local==0&&(p2.Clock.Reaction.VelocityX&0x7fffffffu)==0,"native motion velocity");
                    Check(after.VelocityX==FixedPoint.Zero&&p2.Motion!.ReceiverX==after.PositionX,"legacy velocity leaked");
                    if(paid&&p2.Clock.ActiveTicks==1){Check(after.Health==999&&enemy.Power==5&&after.Power==3,"first payment drift");payments++;}
                }
                else
                {
                    Check(after.SourceNeutral?.CommonGuardCursor is not null,"missing returned guard state");
                    returns++;
                }
            }
            if(contact&&after.SourceGuardReaction is null&&after.SourceNeutral is {State:0 or 11})
            {done=true;break;}
        }
        catch(ArgumentException e) when(variant==4&&e.Message.Contains("source guard origin",StringComparison.OrdinalIgnoreCase))
        {
            Check(!contact,"unproved origin committed");
            originRejects++;done=true;break;
        }
        catch(ArgumentException e) when(variant==3&&e.Message.Contains("source guard motion crosses stage",StringComparison.OrdinalIgnoreCase))
        {
             Check(contact&&before.SourceGuardReaction is not null&&state.Fighter(seat).PositionX==before.PositionX,"boundary partially committed");
             wallRejects++;done=true;break;
        }
    }
    Check(done,"motion loop did not finish");
 }
}
Console.WriteLine($"contacts={contacts} steps={steps} restores={restores} moving={movingSteps} standPhysics={standing} crouchPhysics={crouching} returns={returns} firstPayments={payments} wallRejects={wallRejects} originRejects={originRejects} rejects={negative}");
