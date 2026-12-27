using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using System.Text.Json.Nodes;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
var labels=new[]{"Amber","Slate"};
var actors=labels.Select(id=>FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json")),id).Definition).ToArray();
int entries=0,steps=0,restores=0,knocks=0,returns=0,pausedAttack=0,rejects=0,blockEvents=0,postContact=0,neutralReturns=0,actionResumes=0,holdReturns=0,endReturns=0,changedTarget=0,expiredThreat=0,releaseBack=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
for(int variant=0;variant<6;variant++)
{
    int other=1-seat,id=first^other;
    var attacker=actors[id];var back=seat==0?InputBits.Left:InputBits.Right;
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();var state=new BattleState(0,[FighterState.Create(0,1000,-20,Facing.Right),FighterState.Create(1,1000,20,Facing.Left)],BattleState.CurrentStateVersion);
    bool entered=false,returned=false,neutral=false,resumed=false;int s=0,h=0,ticks=0,hitstop=0;
    for(int t=0;t<100;t++)
    {
        var prior=state.Fighter(seat);
        bool down=variant is 1 or 4||variant==2&&entered&&ticks%2==0||variant==5&&entered&&h<0;
        bool hold=variant<3||!entered||h>=0;
        // After returning into guard, release Back to exercise 140 and the
        // already linked neutral route. On return itself some cases hold it.
        if(returned)hold=false;
        var raw=t>=2?(hold?back:0)|(down?InputBits.Down:0):0;
        if(neutral)
        {
            var move=actors[first^seat].Moves.First(m=>m.AllowedFrom==(down?MoveAllowedStates.Crouching:MoveAllowedStates.Standing));
            raw=(down?InputBits.Down:0)|actors[first^seat].Commands.First(c=>c.CommandId==move.CommandId).RequiredButtons;
        }
        var atk=t==1?attacker.Commands[0].RequiredButtons:0;
        bool threat=GuardThreat.FromMove(prior.PositionX,state.Fighter(other),attacker);
        var input=new FrameInput(t,seat==0?raw:atk,seat==1?raw:atk);
        var cp=BattleCheckpoint.Write(state);
        try
        {
            var result=sim.Step(state,input);state=result.State;
            Check(BattleCheckpoint.Write(state).AsSpan().SequenceEqual(BattleCheckpoint.Write(Make().Step(BattleCheckpoint.Read(cp),input).State)),"exact restore");restores++;steps++;
            var f=state.Fighter(seat);var enemy=state.Fighter(other);
            Check(f.Health==1000&&enemy.Health==1000&&f.Power==0&&enemy.Power==0,"nonzero payment");
            if(f.SourceGuardReaction is not {} p)
            {
                if(entered&&!returned)
                {
                    Check(prior.SourceGuardReaction is not null&&h<0&&s==0,"reaction lost before HitOver");
                    int fixedTarget=prior.SourceGuardReaction!.Clock.Reaction.State==151?130:131;
                    int requested=down?131:130;
                    int expected=hold&&threat?requested:140;
                    var g=f.SourceNeutral?.CommonGuardCursor??throw new Exception("missing actual guard return");
                    Check(g.State==expected&&g.Posture==(down?"C":"S")&&g.Physics==g.Posture&&g.Time==1&&
                        g.ControlTick==1&&g.Control&&g.Animation==(expected==140?(down?141:140):requested),
                        $"actual true guard returned body: {fixedTarget} -> {expected}, got {g}");
                    Check(f.LogicState==(down?FighterLogicState.Crouching:FighterLogicState.Standing)&&
                        f.StunRemainingFrames==0&&f.GroundGuardCrouching==null,"legacy reaction remained");
                    returned=true;returns++;
                    if(expected==140)endReturns++;else holdReturns++;
                    if(fixedTarget!=requested)changedTarget++;
                    if(!threat)expiredThreat++;
                    if(!hold)releaseBack++;
                    continue;
                }
                if(returned&&!neutral&&f.SourceNeutral is {State:0 or 11} n)
                {
                    Check(n.State==(down?11:0)&&n.Ticks==1&&f.HitstopRemainingFrames==0,"neutral return wrong source");
                    neutral=true;neutralReturns++;continue;
                }
                if(neutral)
                {
                    Check(f.MoveId is not null&&f.IsInMove,"real button after guard failed");
                    resumed=true;actionResumes++;break;
                }
                continue;
            }
            Check(f.LogicState==FighterLogicState.Blockstun&&f.HitstopRemainingFrames==0,"legacy pause leaked");
            if(!entered)
            {
                entered=true;entries++;s=id==0?2:1;h=id==0?6:4;hitstop=id==0?1:3;
                Check(p.Clock.Reaction.State==(variant is 1 or 4?152:150)&&p.Clock.ActiveTicks==0,"contact initial phase");
                Check(p.AttackerSeat==other&&p.HitDefSite==0&&p.SourceState==attacker.Moves[0].SourceProgram!.State,"contact provenance");
                Check(result.Events.Count(e=>e.Type==BattleEventType.Blocked&&e.TargetFighterId==seat)==1,"missing actual block event");
                blockEvents++;
                InputBits badInput=InputBits.LightPunch;
                try{Make().Step(state,new FrameInput(state.Frame,seat==0?badInput:0,seat==1?badInput:0));throw new Exception("unproved cancel accepted");}catch(ArgumentException){rejects++;}
                var missing=state.Fighters.ToArray();missing[seat]=f with {SourceGuardReaction=null};
                try{Make().Step(new BattleState(state.Frame,missing,state.StateVersion),FrameInput.Empty(state.Frame));throw new Exception("missing guard owner accepted");}catch(ArgumentException){rejects++;}
                // Old checkpoint still replays the actual contact.
                var wire=JsonNode.Parse(BattleCheckpoint.Write(state))!;wire.AsObject().Remove("RootSchema");
                try{BattleCheckpoint.Read(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(wire));throw new Exception("missing schema accepted");}catch(System.Text.Json.JsonException){rejects++;}
                var changed=state.Fighters.ToArray();changed[seat]=f with {SourceGuardReaction=p with {Clock=p.Clock with {ReceiptFingerprint=new string('0',64)}}};
                try{Make().Step(new BattleState(state.Frame,changed,state.StateVersion),FrameInput.Empty(state.Frame));throw new Exception("bad guard clock accepted");}catch(ArgumentException){rejects++;}
            }
            else
            {
                Check(!result.Events.Any(e=>e.Type is BattleEventType.Blocked or BattleEventType.Hit),"repeated contact event");postContact++;
                ticks++;if(s>0)s--;if(s==0&&h>=0)h--;if(hitstop>0){hitstop--;pausedAttack++;}
                Check(p.Clock.ActiveTicks==ticks,"source reaction did not run");
                if(prior.SourceGuardReaction!.Clock.Reaction.State%2==0&&p.Clock.Reaction.State%2==1)knocks++;
            }
            Check(p.Clock.Shake==s&&p.Clock.Hit==h&&enemy.HitstopRemainingFrames==hitstop,"independent native clocks");
        }
        catch(SourceGuardReactionBoundaryException e)
        {
            throw new InvalidOperationException("previous Q31 return refusal persisted",e);
        }
    }
    Check(entered&&returned&&neutral&&resumed,$"missing full committed guard cycle: {first},{seat},{variant}");
}
Console.WriteLine($"committed={entries} steps={steps} restores={restores} knockback={knocks} returns={returns} hold={holdReturns} end={endReturns} changedTarget={changedTarget} expiredThreat={expiredThreat} releaseBack={releaseBack} neutralReturns={neutralReturns} resumed={actionResumes} attackerFrozen={pausedAttack} rejections={rejects} blockEvents={blockEvents} postContact={postContact}");

Check(holdReturns>0&&endReturns>0&&changedTarget>0&&expiredThreat>0&&releaseBack>0,"missing return branch coverage");

// Exercise a second real contact in the very same match. The attack
// instance must be different, not a replay of an old contact group.
int repeatedContacts=0,repeatedFrames=0,repeatedRestores=0,repeatedReturns=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
{
    int other=1-seat;var attacker=actors[first^other];var back=seat==0?InputBits.Left:InputBits.Right;
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();var state=new BattleState(0,[FighterState.Create(0,1000,-20,Facing.Right),FighterState.Create(1,1000,20,Facing.Left)],BattleState.CurrentStateVersion);
    int cycles=0,phase=0,priorStart=-1;
    for(int t=0;t<130&&cycles<2;t++)
    {
        var receiver=state.Fighter(seat);var enemy=state.Fighter(other);
        InputBits attack=0,guard=0;
        if(phase==0&&receiver.SourceNeutral is { State:0,Ticks:>0,CommonGuardCursor:null }&&
            enemy.SourceNeutral is {State:0,Ticks:>0,CommonGuardCursor:null})
        {attack=attacker.Commands[0].RequiredButtons;phase=1;}
        else if(phase==1)guard=back;
        else if(phase==2&&receiver.SourceGuardReaction?.Clock.Hit>=0)guard=back;
        var input=new FrameInput(state.Frame,seat==0?guard:attack,seat==1?guard:attack);
        var cp=BattleCheckpoint.Write(state);
        var result=sim.Step(state,input);state=result.State;
        Check(BattleCheckpoint.Write(state).AsSpan().SequenceEqual(BattleCheckpoint.Write(Make().Step(BattleCheckpoint.Read(cp),input).State)),"second contact replay");repeatedFrames++;repeatedRestores++;
        var after=state.Fighter(seat);
        if(phase==1&&after.SourceGuardReaction is {} pending)
        {
            Check(pending.AttackStartFrame>priorStart&&after.LastHitAttackStartFrame==pending.AttackStartFrame&&
                result.Events.Count(e=>e.Type==BattleEventType.Blocked)==1,"second contact not a new instance");
            priorStart=pending.AttackStartFrame;phase=2;repeatedContacts++;
        }
        else if(phase==2&&after.SourceGuardReaction is null)
        {
            Check(after.SourceNeutral?.State==140,"released source guard hit return");
            phase=3;
        }
        else if(phase==3&&after.SourceNeutral is {State:0,Ticks:1})
        {
            cycles++;repeatedReturns++;phase=0;
        }
        Check(after.Health==1000&&after.Power==0,"zero payment or health drift");
    }
    Check(cycles==2,"two complete guard cycles in one match");
}
Console.WriteLine($"two-contact matches=4 contacts={repeatedContacts} frames={repeatedFrames} restores={repeatedRestores} returns={repeatedReturns}");
