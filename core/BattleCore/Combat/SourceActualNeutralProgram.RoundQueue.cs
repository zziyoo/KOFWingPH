using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private static int RootPriority(SourceActualNeutralFrame root,SourceOwnedRound? round=null) => MoveType(root,round) switch
    {
        "A"=>5, "H"=>3, _=>4
    };
    private readonly record struct RoundSlot(int Seat,int Helper,int Priority,int SpawnOrder);

    internal (SourceActualNeutralHostState,SourceActualNeutralHostState) RunBattle(
        SourceActualNeutralHostState a,SourceActualNeutralHostState b,FrameInput input,
        SourceRandomFrame random,List<SourceActualRequest> requests)
    {
        var lib=_battle!;
        int frame=input.Frame;
        _session?.ValidateLedger(a,b);
        ValidateMatch(a,b);
        if(a.OwnedRound!.Match?.Clock.Over==true)
        {
            int Skipped(SourceOwnedRound d)=>d.Duel!.FrozenTicks+Math.Max(0,(d.Match!.OwnedKnockout?.ActiveTicks??0)-1)+
                (d.Match.BorrowHistory?.Sum(r=>r.Cursor.BorrowedTicks)??0);
            int skipped=Skipped(a.OwnedRound)+Skipped(b.OwnedRound!);
            a=_match!.Restart(this,a,skipped);
            b=_match.Restart(this,b,skipped);
        }
        if(_match!=null)
        {
            bool peerFirst=a.OwnedRound!.Foreign;
            var action=peerFirst?input.Player2:input.Player1;
            var otherKey=peerFirst?input.Player1:input.Player2;
            if((action==InputBits.Up||(peerFirst?b:a).OwnedRound!.Match!.Jump!=null)&&otherKey!=0)
                throw new ArgumentException("Unlinked interaction during a jump.");
        }
        if(HasCrossing)PrepareCrossing(ref a,ref b,input);
        var cmd=new HashSet<string>[2];
        var pass=new RoundPass[2];
        // Explicit screenpack contract: start.waittime=2, ctrl.time=2,
        // advance every action tick, no skip. stepRoundState precedes action.
        int remaining=a.OwnedRound!.Countdown;
        if(remaining>0)
        {
            bool asserted=a.OwnedRound.Intro||b.OwnedRound!.Intro;
            if(!(asserted&&remaining==3))remaining--;
        }
        int phase=remaining>3?0:remaining>0?1:2;
        if(_match!=null)PrepareMatch(ref a,ref b,remaining,out phase);
        var previous=new[]{a,b};
        var roots=new[]{a.Root,b.Root};
        var hosts=new[]{a,b};
        int birth=a.OwnedRound!.Match?.MeterBirth??MeterBirth;
        var queue=new List<RoundSlot>(6);
        void Append(int seat,int id)
        {
            if(frame!=birth&&id!=_match?.FlashId||queue.Any(slot=>slot.Seat==seat&&slot.Helper==id))
                throw new ArgumentException("Duplicate or late first-round helper.");
            queue.Add(new(seat,id,2,queue.Count));
        }
        for(int i=0;i<2;i++)
        {
            var root=roots[i];
            if(_session!=null)ValidateDuelCursor(hosts[i]);
            else
            {
                if(root.State==200)lib.Normal.Validate(root,frame);
                if(hosts[i].OwnedRound!.Reaction is {} rx && !hosts[i].OwnedRound!.Foreign)lib.Receiver.Validate(rx);
                if(hosts[i].OwnedRound!.Guard is {} g)lib.Guard.Validate(g);
                if(hosts[i].OwnedRound!.GuardHit is {} gh)lib.Guard.ValidateHit(gh);
            }
            queue.Add(new(i,0,RootPriority(root,hosts[i].OwnedRound),i));
            if(root.Owned is {HelperId: not 0})queue.Add(new(i,_display!.State,2,2+i*2));
            if(hosts[i].OwnedRound!.Match?.FlashTime>=1)queue.Add(new(i,_match!.FlashId,2,3+i*2));
            if(hosts[i].OwnedRound!.SwitchAlive)queue.Add(new(i,lib.Switch.State,2,3+i*2));
        }
        queue.Sort((x,y)=>x.Priority!=y.Priority?y.Priority.CompareTo(x.Priority):x.SpawnOrder.CompareTo(y.SpawnOrder));
        int oldCount=queue.Count;
        // Command update and preparation happen before either root executes.
        for(int i=0;i<2;i++)
        {
            int other=1-i;
            var host=previous[i];
            var f=roots[i];
            var data=host.OwnedRound!;
            InputBits raw=i==0?input.Player1:input.Player2;
            if(_session!=null)
            {
                cmd[i]=new(StringComparer.Ordinal);
                hosts[i]=_session.Capture!=null?PrepareCapture(host,previous[other],raw,phase,remaining,cmd[i]):
                    _session.Special!=null?PrepareSpecial(host,previous[other],raw,phase,remaining,cmd[i]):
                    PrepareDuel(host,previous[other],raw,phase,remaining,cmd[i]);
                roots[i]=hosts[i].Root;
                pass[i]=new(this,i,hosts[i],phase,random,requests,Append,()=>pass[other].Data);
                continue;
            }
            if(_duel!=null && raw!=0 && (data.Foreign||raw!=InputBits.LightPunch||data.Starts!=0||f.State!=0))
                throw new ArgumentException("Only one owned normal against the foreign receiver is linked.");
            if(raw is not(InputBits.None or InputBits.LightPunch or InputBits.Left or InputBits.Right)||
               phase!=2&&raw!=0 || data.Reaction!=null&&raw!=0)
                throw new ArgumentException("Unproved round input authority.");
            if(phase==2&&data.Countdown>0)
            {
                if(f.State!=0)throw new ArgumentException("First-round control before authored intro exit.");
                data=data with{Control=true};
            }
            data=data with{Countdown=remaining,Intro=false,HideBar=false,ThrowImmunity=false};
            bool punch=raw==InputBits.LightPunch,edge=punch&&!host.Punch!.Held;
            int dir=raw==InputBits.Right?f.Facing:raw==InputBits.Left?-f.Facing:0;
            var commands=cmd[i]=new(StringComparer.Ordinal);
            if(edge)commands.Add("x");
            if(punch)commands.Add("holdx");
            if(dir!=0)
            {
                if(host.Punch!.Held || (data.Guard!=null||data.GuardHit!=null ? dir!=-1||f.State==140 :
                    !data.Control||f.State is not (0 or 20) || previous[other].Root.State!=0 &&
                    !(dir==-1 && data.GuardReady && data.InGuardDistance && previous[other].Root.State==200)))
                    throw new ArgumentException("Unlinked directional route.");
                commands.Add(dir==1?"holdfwd":"holdback");
                if(dir!=host.LastDirection)
                {
                    int last=dir==1?host.LastForwardFrame:host.LastBackFrame;
                    if(last>=0&&frame-last<=(dir==1?ForwardTapWindow:BackTapWindow)+1)
                        throw new ArgumentException("Unlinked double tap.");
                    commands.Add(dir==1?"fwd":"back");
                }
            }
            if(punch&&(f.State is not (0 or 200)||host.LastDirection!=0 || previous[other].Root.State==20))
                throw new ArgumentException("Unproved punch transition.");
            if(dir==-1&&data.GuardReady&&data.InGuardDistance&&data.Control&&f.State==20)
            {
                data=data with{Guard=lib.Guard.Enter()};
                f=f with{State=120,PreviousState=20,Time=0};
            }
            else if(dir!=0&&f.State==0)f=f with{State=20,PreviousState=0,Time=0};
            else if(dir==0&&f.State==20)f=f with{State=0,PreviousState=20,Time=0};
            roots[i]=f;
            hosts[i]=host with{Root=f,OwnedRound=data,Frame=frame+1,
                LastDirection=dir,LastForwardFrame=dir==1?frame:host.LastForwardFrame,
                LastBackFrame=dir==-1?frame:host.LastBackFrame,
                Punch=new(punch,edge?frame:host.Punch!.LastPressFrame)};
            pass[i]=new(this,i,hosts[i],phase,random,requests,Append,()=>pass[other].Data);
        }
        var trace=new ActualRunTrace();
        for(int k=0;k<queue.Count;k++)
        {
            var slot=queue[k];
            int i=slot.Seat,j=1-i;
            var p=pass[i];
            if(slot.Helper==0)
            {
                if(p.Data.Match?.Clock.Pause?.Actor(0).Frozen==true)continue;
                if(roots[i].ContactFreeze==0&&p.Data.Match is {Normals.Filter:not null} m)
                    p.Data=p.Data with{Match=m with{Normals=m.Normals with{Filter=null}}};
                roots[i]=p.Data.Foreign ? p.ActRival(roots[i],roots[j],cmd[i]) :
                    ActRoot(roots[i],roots[j],cmd[i],i,frame,null,Foreign?.SourceFront??SourceFront,random,trace,battle:p);
                if(p.Data.Match?.Capture!=null)
                    pass[j].PeerActionAir=Math.Max(0,roots[i].AirTime-1);
                if(p.PendingCapture)roots[j]=p.TransferCapture(roots[j],pass[j]);
                if(p.ReleaseDamage!=0)roots[j]=p.Transfer(roots[j],pass[j]);
                if(p.Data.Match?.Defense!=null)
                    p.ApplyDefense(roots[i]);
                // Native life and power commit at the end of each root
                // action, before the queued meter reads its owner's power.
                var own=previous[i].OwnedRound!;
                var other=previous[j].OwnedRound!;
                if(own.Reaction is {ActiveTicks:0} || own.Sweep is {ActiveTicks:0} || own.BorrowedNormal is {Cursor.ActiveTicks:0} || own.GuardHit is {ActiveTicks:0} || own.Match?.Lethal is {ActiveTicks:0})
                {
                    bool guarded=own.GuardHit!=null;
                    var hit=_session?.Incoming(own)??lib.Normal.HitFor(previous[j].Root.PreviousState);
                    roots[i]=roots[i] with{Power=roots[i].Power+(guarded?hit.GuardReceivePower:hit.ReceivePower)};
                    int damage=guarded?(own.Duel?.OriginState==1010?hit.Damage:0):_session!=null?_session.Contact.Damage(own.Foreign,hit.Damage):
                        own.Foreign?_duel!.Contact.Damage(hit.Damage):hit.Damage;
                    if(own.Match?.Lethal is {ActiveTicks:0})
                    {
                        int life=(own.Foreign?Foreign!:this).SourceLife-p.Data.Damage;
                        if(life<=0||damage<life)throw new ArgumentException("Unfunded lethal receipt.");
                        damage=life;
                        if(own.Foreign)
                        {
                            var sound=_match!.Peer.GetProperty("koSound");
                            requests.Add(new(i,roots[i].State,0,"sound",sound[0].GetInt32(),sound[1].GetInt32(),-1));
                        }
                        else
                        {
                            var sound=_match!.OwnedKo!.KoSound;
                            requests.Add(new(i,roots[i].State,0,"sound",sound.Group,sound.Sample,-1));
                        }
                    }
                    p.Data=p.Data with{Damage=p.Data.Damage+damage};
                    requests.Add(new(j,own.Duel?.OriginState??hit.Id,0,guarded?"block":"payment",damage));
                }
                if(other.Reaction is {ActiveTicks:0} || other.Sweep is {ActiveTicks:0} || other.BorrowedNormal is {Cursor.ActiveTicks:0} || other.GuardHit is {ActiveTicks:0} || other.Match?.Lethal is {ActiveTicks:0})
                {
                    var hit=_session?.Incoming(other)??lib.Normal.HitFor(previous[i].Root.PreviousState);
                    roots[i]=roots[i] with{Power=roots[i].Power+(other.GuardHit!=null?hit.GuardAttackPower:hit.AttackPower)};
                }
                continue;
            }
            // The child has no movement prepare. Newborns do not participate
            // in this tick's commandUpdate. Their body runs at their own slot.
            if(slot.Helper==_match?.FlashId)p.StepFlash();
            else if(slot.Helper==lib.Switch.State)
            {
                if(!p.Data.SwitchAlive)throw new ArgumentException("Revived command helper.");
                var result=lib.Switch.Step(k>=oldCount,phase,cmd[i].ToArray(),k>=oldCount?[]:cmd[i].ToArray(),
                    roots[i].Variables[59],(F(roots[j].PositionX)-F(roots[i].PositionX))*roots[i].Facing-2*SourceFront);
                p.Data=p.Data with{SwitchAlive=result.Alive,SwitchTicks=p.Data.SwitchTicks+1};
                if(!result.Alive)p.Aux(slot.Helper,0,"destroyself",slot.Helper,result.Var59);
            }
            else
            {
                var f=roots[i];
                if(p.Data.Match is {Capture:{} cap,Clock.Pause:{} pause} m)
                {
                    var allowance=pause.Actor(cap.HelperAllowance,k<oldCount);
                    if(allowance.Frozen)throw new ArgumentException("Unlinked meter suspension.");
                    p.Data=p.Data with{Match=m with{Capture=cap with{HelperAllowance=allowance.MoveTime}}};
                }
                var o=f.Owned!;
                if(slot.Helper!=o.HelperId||o.HelperTime!=frame-birth)throw new ArgumentException("Foreign meter slot.");
                void Emit(int line,string kind,int x,int y,int z,int w)=>p.Aux(slot.Helper,line,kind,x,y,z,w);
                var ids=_match!=null?_match.Victory.StepDisplay(i,o.DisplayIds.ToArray(),f.Variables.ToArray(),
                    f.Power,phase,f.State,Emit,out _,out _):
                    _display!.StepRound(i,o.DisplayIds.ToArray(),f.Variables.ToArray(),f.Power,phase,f.State,Emit,out _,out _);
                roots[i]=f with{Owned=o with{HelperTime=o.HelperTime+1,DisplayIds=Array.AsReadOnly(ids)}};
            }
        }

        // Body separation precedes hit detection. Trading against a fresh
        // opposing HitDef while the one-action filter is live is unlinked.
        for(int i=0;i<2;i++)
        {
            if(pass[i].ExtraFront>0)
                _session!.Ground!.Moves.ApplyWidth(ref roots[i],ref roots[1-i],pass[i].ExtraFront);
            if(pass[i].Data.Match?.Normals?.Filter!=null&&roots[1-i].Attack!=null)
                throw new ArgumentException("Unlinked attack against authored HitBy.");
        }
        for(int i=0;i<2;i++)
        {
            int j=1-i;
            if(_session!=null)
            {
                ResolveDuelContact(i,j,roots,pass,cmd,frame,requests);
                continue;
            }
            bool threat=roots[i].State==200 &&
                (F(roots[j].PositionX)-F(roots[i].PositionX))*roots[i].Facing<lib.Normal.GuardDistance(roots[i].Time);
            var defender=pass[j].Data;
            pass[j].Data=defender with{InGuardDistance=threat,
                GuardReady=cmd[j].Contains("holdback")&&(defender.Control||defender.Guard!=null||defender.GuardHit!=null)};
            if(roots[i].Attack is not {HitDefActive:true} attack)continue;
            bool guarded=defender.Guard!=null;
            if(guarded)
            {
                if(!lib.Guard.Contact(roots[i].AirTime,roots[i].PositionX,roots[i].Facing,defender.Guard!.Value,roots[j].PositionX))continue;
                if(!pass[j].Data.GuardReady||!threat)throw new ArgumentException("Guard release at contact.");
            }
            else if(roots[j].State==20&&roots[i].Time==1&&cmd[j].Contains("holdback")&&threat)
            {
                // First back-walk tick, before the previous guard flags
                // can enter 120. AIR 200 has no active boxes on entry.
                continue;
            }
            else
            {
                if(roots[j].State!=0 && !(roots[j].State==5001 && roots[i].PreviousState==200 &&
                    pass[i].Data.LastContact<attack.EntryFrame))throw new ArgumentException("Unlinked simultaneous action.");
                if(!(defender.Foreign?_duel!.Contact.Contact(roots[i],roots[j]):lib.Normal.Contact(roots[i],roots[j])))continue;
            }
            var h=lib.Normal.HitFor(roots[i].PreviousState);
            if(pass[0].Data.Hits+pass[1].Data.Hits+pass[0].Data.Blocks+pass[1].Data.Blocks>=2||
               h.Pause!=0||h.GuardPause!=0)
                throw new ArgumentException("Unproved extra payment or attacker pause.");
            roots[i]=roots[i] with{Attack=attack with{HitDefActive=false}};
            pass[i].Data=pass[i].Data with{MoveContact=1,Guarded=guarded,LastContact=frame};
            if(guarded)
            {
                var clock=lib.Guard.EnterHit(defender.Guard!.Value,roots[j].Facing,Bits(h.Velocity),h.Slide,h.GuardCtrlTime,h.GuardShake);
                roots[j]=roots[j] with{State=150,Time=0,PreviousState=roots[j].State};
                pass[i].Data=pass[i].Data with{Blocks=pass[i].Data.Blocks+1};
                pass[j].Data=pass[j].Data with{Control=false,Guard=null,GuardHit=clock,Blocked=defender.Blocked+1};
            }
            else
            {
                var clock=defender.Foreign?Foreign!.ForeignHitClock(this,roots[j].Facing).Enter(false):
                    lib.Receiver.Enter(roots[j].Facing,Bits(h.Velocity),h.Slide,h.GroundHitTime,h.Shake);
                roots[j]=roots[j] with{State=5000,Time=0,PreviousState=roots[j].State};
                pass[i].Data=pass[i].Data with{Hits=pass[i].Data.Hits+1};
                pass[j].Data=pass[j].Data with{Control=false,Reaction=clock,Received=defender.Received+1};
            }
            requests.Add(new(i,200,attack.HitDefSite,"sound",guarded?h.GuardSoundGroup:h.SoundGroup,
                guarded?h.GuardSoundSample:h.SoundSample,-1));
            pass[i].Aux(200,attack.HitDefSite,guarded?"guardspark":"hitspark",
                guarded?h.GuardSpark:h.Spark,h.SparkX,h.SparkY,j);
        }
        if(_session?.Special!=null)MaintainTargets(pass,roots,frame);
        if(_match!=null)
        {
            int actor=pass[0].Data.Foreign?1:0;
            // Only the peer body issues Pause in this linked pair. Publish
            // the request after the sorted queue, never to a later slot.
            if(pass[actor].Data.Match is {Capture:not null} m)
                pass[actor].Data=pass[actor].Data with{Match=m with{Clock=m.Clock with{Pause=pass[1-actor].Data.Match!.Clock.Pause}}};
            if(pass[actor].Data.Match!.OwnedKnockout!=null)actor=1-actor;
            var d=pass[1-actor].Data;
            pass[1-actor].Data=d with{Match=d.Match! with{Clock=pass[actor].Data.Match!.Clock}};
        }
        SourceActualNeutralHostState Commit(int i)=>hosts[i] with{Root=roots[i],OwnedRound=pass[i].Data};
        var first=Commit(0);var second=Commit(1);
        _session?.ValidateLedger(first,second);
        return (first,second);
    }
}
