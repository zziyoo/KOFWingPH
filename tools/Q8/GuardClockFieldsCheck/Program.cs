using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using System.Text.Json.Nodes;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
var labels=new[]{"Amber","Slate"};
var cases=new (string Name,int Hit,int Slide,int Ctrl,int Pause,int Shake,int Vel)[]{
    ("independent",6,2,1,1,0,-4),("late",4,1,9,3,3,-6),("defaultZero",0,0,0,2,3,-4),
    ("defaultSlide",12,12,12,2,3,-4),("zeroShake",0,0,0,0,0,0),("zeroSlide",6,0,2,1,2,-4)};
int contacts=0,steps=0,restores=0,returns=0,neutral=0,payments=0,moving=0,earlyCtrl=0,lateCtrl=0,
    instantKnockReturn=0,zeroSlide=0,rejectCancel=0,zeroPause=0,badClockProof=0;
foreach(var c in cases)
{
    var actors=labels.Select(id=>FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(args[0],c.Name,id,"out","fighter.json")),id).Definition).ToArray();
    foreach(string field in new[]{"slideTime","ctrlTime"})
    {
        var j=JsonNode.Parse(File.ReadAllText(Path.Combine(args[0],c.Name,"Amber","out","fighter.json")))!;
        var r=j["sourceNeutral"]!["commonGuardContacts"]!["attackReceipts"]![0]!;
        r[field]=(int)r[field]!+1;
        try{FighterDataLoader.LoadDocument(j.ToJsonString(),"bad-clock");throw new Exception("changed resolved clock accepted");}
        catch(FighterDataException){badClockProof++;}
    }
    for(int first=0;first<2;first++)
    for(int seat=0;seat<2;seat++)
    for(int variant=0;variant<3;variant++)
    {
        int other=1-seat,id=first^other;var attacker=actors[id];var back=seat==0?InputBits.Left:InputBits.Right;
        BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
        var sim=Make();var state=new BattleState(0,[FighterState.Create(0,1000,-20,Facing.Right),FighterState.Create(1,1000,20,Facing.Left)],BattleState.CurrentStateVersion);
        bool entered=false,returned=false,done=false,ctrl=false,knock=false;
        int s=c.Shake,h=c.Hit,kt=0,n=0,freeze=c.Pause,selected=0;
        float pos=seat==0?-20:20,vel=0,attackerX=-pos;
        for(int t=0;t<100;t++)
        {
            var prior=state.Fighter(seat);
            bool down=variant==1||variant==2&&entered&&n%2==1;
            var raw=t<2?0:!returned?back|(down?InputBits.Down:0):(down?InputBits.Down:0);
            var atk=t==1?attacker.Commands[0].RequiredButtons:0;
            var input=new FrameInput(state.Frame,seat==0?raw:atk,seat==1?raw:atk);
            var checkpoint=BattleCheckpoint.Write(state);
            var result=sim.Step(state,input);state=result.State;
            var replay=Make().Step(BattleCheckpoint.Read(checkpoint),input);
            Check(BattleCheckpoint.Write(state).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay.State))&&result.Events.SequenceEqual(replay.Events),"restore drift");
            steps++;restores++;
            var f=state.Fighter(seat);var e=state.Fighter(other);
            if(!entered&&f.SourceGuardReaction is {} initial)
            {
                contacts++;entered=true;
                Check(initial.Clock.ActiveTicks==0&&initial.Clock.Hit==h&&initial.Clock.Shake==s&&
                    initial.Clock.Reaction.Contact.SlideTime==c.Slide&&initial.Clock.Reaction.Contact.CtrlTime==c.Ctrl&&
                    initial.Clock.Reaction.Control==false&&e.HitstopRemainingFrames==freeze,"initial source timers");
                Check(initial.Clock.Reaction.State==(down?152:150)&&f.Health==1000&&f.Power==0&&e.Power==0,"initial block contact");
                if(freeze==0)zeroPause++;
                continue;
            }
            if(entered&&!returned&&prior.SourceGuardReaction is not null)
            {
                bool terminal=s==0&&h<0;
                if(s==0&&!knock)
                {
                    knock=true;selected=down?153:151;
                    if(terminal)instantKnockReturn++;
                }
                if(terminal)
                {
                    Check(f.SourceGuardReaction is null&&f.SourceNeutral?.CommonGuardCursor is { Control:true,Time:1 } returnedGuard&&
                        returnedGuard.Posture==(down?"C":"S"),"actual terminal body");
                    Check(f.PositionX==FixedPoint.FromRaw((long)(pos*65536)),"terminal moved");
                    if(!ctrl)lateCtrl++;
                    returned=true;returns++;continue;
                }
                if(s==0)
                {
                    if(kt==0)vel=c.Vel;
                    if(kt==c.Slide)vel=0;
                    if(kt==c.Ctrl)ctrl=true;
                    float dx=seat==0?vel:-vel; pos+=dx;if(dx!=0)moving++;
                    if(c.Slide==0){Check(dx==0,"zero slide displaced");zeroSlide++;}
                    vel*=down?.5f:id==0?.5f:.75f; // actual receiver friction
                    if(!down&&Math.Abs(vel)<1)vel=0;
                    kt++;
                }
                if(s>0)s--;
                if(s==0&&h>=0)h--;
                n++;if(freeze>0)freeze--;
                var p=f.SourceGuardReaction??throw new Exception("premature return");
                Check(p.Clock.ActiveTicks==n&&p.Clock.Hit==h&&p.Clock.Shake==s&&p.Clock.Reaction.Control==ctrl&&
                    p.Clock.Reaction.Contact.SlideTime==c.Slide&&p.Clock.Reaction.Contact.CtrlTime==c.Ctrl&&e.HitstopRemainingFrames==freeze,"guard clock or ctrl drift");
                Check((p.Clock.Reaction.VelocityX==BitConverter.SingleToUInt32Bits(vel)||vel==0&&(p.Clock.Reaction.VelocityX&0x7fffffffu)==0)&&
                    f.PositionX==FixedPoint.FromRaw((long)(pos*65536))&&e.PositionX==FixedPoint.FromInt((int)attackerX),"actual recoil drift");
                if(knock)Check(p.Clock.Reaction.State==selected&&p.Clock.Reaction.Time==kt,"knockback clock drift");
                if(n==1){Check(f.Health==999&&f.Power==3&&e.Power==5&&result.Events.Count(x=>x.Type==BattleEventType.SourceGuardDamage)==1,"first payment");payments++;}
                else Check(f.Health==999&&f.Power==3&&e.Power==5&&!result.Events.Any(x=>x.Type==BattleEventType.SourceGuardDamage),"duplicate payment");
                if(ctrl&&!prior.SourceGuardReaction!.Clock.Reaction.Control)
                {
                    earlyCtrl++;
                    // The native ctrl receipt is preserved, but cancellation is
                    // still outside the admitted isolated live domain.
                    try{Make().Step(state,new FrameInput(state.Frame,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0));throw new Exception("unproved cancel");}
                    catch(ArgumentException){rejectCancel++;}
                }
            }
            else if(returned&&f.SourceNeutral is {State:0 or 11})
            {neutral++;done=true;break;}
        }
        Check(done&&entered&&returned,$"incomplete {c.Name} {first} {seat} {variant}");
    }
}
Console.WriteLine($"contacts={contacts} steps={steps} restores={restores} returns={returns} neutral={neutral} payments={payments} movement={moving} earlyCtrl={earlyCtrl} lateCtrl={lateCtrl} instantKnockReturn={instantKnockReturn} zeroSlide={zeroSlide} cancelRejects={rejectCancel} zeroPause={zeroPause} badClockProof={badClockProof}");
