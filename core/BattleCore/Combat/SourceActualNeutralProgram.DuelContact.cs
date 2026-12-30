using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private sealed partial class RoundPass
    {
        internal object? PeerSymbol(string name,SourceActualNeutralFrame f,SourceActualNeutralFrame enemy)
        {
            return name switch
            {
                "animtime" when GroundTime(f) is float ground=>ground,
                "win" or "winko" when Data.Match!=null=>round>=3&&peer().Match!.OwnedKnockout!=null?1f:0f,
                "p2life" when Data.Match!=null=>(float)(program.SourceLife-peer().Damage),
                "animtime" when f.Animation==184&&program._match?.PeerVictory is {} win=>
                    (float)win.AnimTime(f.Animation,f.AirTime),
                "alive" when Data.Match!=null=>Data.Damage<program.Foreign!.SourceLife?1f:0f,
                "life" when Data.Match!=null=>(float)(program.Foreign!.SourceLife-Data.Damage),
                "roundno" when Data.Match!=null=>(float)Data.Match.Clock.Number,
                "roundsexisted" when Data.Match!=null=>(float)(Data.Match.Clock.Number-1),
                "pos y" when Data.Match?.Knockout is {} y=>F(y.PositionY),
                "vel y" when Data.Match?.Knockout is {} v=>F(v.VelocityY),
                "animtime" when Data.Match?.Knockout!=null&&f.Animation>=5000=>
                    (float)program._match!.Knockout.AnimTime(f.Animation,f.AirTime),
                "statetype"=>Posture(Data),"p2statetype"=>Posture(peer()),
                "movetype"=>MoveType(f,Data),"p2movetype"=>MoveType(enemy,peer()),
                "movehit"=>Data.Guarded?0f:(float)Data.MoveContact,"movecontact"=>(float)Data.MoveContact,
                "inguarddist"=>Data.InGuardDistance?1f:0f,
                "animtime" when Roll!=null&&f.Animation==Roll.State=>(float)Roll.AnimTime(f.AirTime),
                "animtime" when f.Animation is 10 or 11 or 12 or >=120 and <=153=>
                    (float)Session!.PeerGuard.AnimTime(f.Animation,f.AirTime),
                _=>null
            };
        }
    }

    private void ResolveDuelContact(int i,int j,SourceActualNeutralFrame[] roots,RoundPass[] pass,
        HashSet<string>[] cmd,int frame,List<SourceActualRequest> requests)
    {
        var lib=_session!;
        var geometry=lib.Contact;
        var src=roots[i];
        var target=roots[j];
        bool owned=!pass[i].Data.Foreign;
        float gap=(F(target.PositionX)-F(src.PositionX))*src.Facing;
        var protection=ProjectSweepProtection(lib.Ground?.Moves,pass[j].Data,pass[i].Data,frame);
        if(owned&&lib.Capture!=null&&src.State is 1500 or 1501)
        {
            if(protection.Throw)throw new ArgumentException("Unlinked throw during sweep getup protection.");
            CaptureContact(lib.Capture.Body,i,j,roots,pass,frame,gap);
            return;
        }
        if(!owned&&lib.Special!=null&&src.State is 1010 or 1012)
        {
            if(protection.Throw)throw new ArgumentException("Unlinked special capture during sweep getup protection.");
            SpecialContact(i,j,roots,pass,cmd,frame,requests,gap);
            return;
        }
        var jump=pass[i].Data.Match?.Jump;
        var air=jump?.Air;
        if(src.State==600&&(!owned||air==null||gap<_match!.Jump.MinimumGap||target.Facing!=-src.Facing||
            !jump!.Connected&&(!air.HitDefActive||target.State!=0||target.Animation!=0||target.VelocityX!=0)))
            throw new ArgumentException("Unproved airborne collision.");
        bool ordered=pass[i].Data.BorrowedNormal==null&&lib.Ground?.Moves.Ordered(owned,src.State)==true;
        var normal=pass[i].Data.BorrowedNormal==null&&lib.Ground?.Moves.Supports(owned,src.State)==true?
            lib.Ground.Moves.Hit(owned,src.State,ordered?src.Attack!.HitDefSite:0):null;
        bool threat=src.State==600?gap<air!.GuardDistance:
            normal!=null?gap<lib.Ground!.Moves.GuardDistance(owned,src.State,src.Time):
            src.Attack!=null&&gap<geometry.GuardDistance(owned,src.Time,src.State);
        var defender=pass[j].Data;
        pass[j].Data=defender=defender with{InGuardDistance=threat,GuardReady=cmd[j].Contains("holdback")&&
            (defender.Control||defender.Guard!=null||defender.GuardHit!=null)};
        SourceOwnedHitDef h;
        int site;
        var activation=src.Attack;
        if(src.State==600)
        {
            if(protection.Body||lib.Air==null||!lib.Air.Contact(src,jump!,target))return;
            if(pass[i].Data.Match!.AirHitFrame!=-1||!defender.Control||defender.Guard!=null)
                throw new ArgumentException("Unlinked repeat or guarded aerial attack.");
            h=lib.Air.Hit(src);
            site=air!.HitDefSite;
        }
        else
        {
            if(activation is not {HitDefActive:true}||protection.Body)return;
            if(target.Attack!=null)throw new ArgumentException("Simultaneous attacks require a priority transaction.");
            if(normal!=null)
            {
                if(!lib.Ground!.Moves.Contact(owned,src,target,BufferedNormal(src,pass[i].Data,src.Attack!.EntryFrame)))return;
                if((normal.Fall&&!lib.Ground!.Moves.IsSweep(owned,src.State)||normal.P2State!=0)&&!lib.Ground!.Moves.IsBorrowed(owned,src.State))
                    throw new ArgumentException("Unlinked fall or custom victim state.");
                h=lib.Ground.Moves.Hit(owned,src.State,activation.HitDefSite).Payment;
            }
            else
            {
                if(!geometry.Contact(owned,src,target))return;
                if(pass[i].Data.Match is {Normals.Moves:SourceGroundNormals.ExchangeDigest,
                    Special.Attack:{Contacts.Count:0,Released:-1}})
                    throw new ArgumentException("Unlinked follow-up contact after a missed cancel.");
                h=geometry.Hit(owned,src.PreviousState,src.State);
            }
            site=activation.HitDefSite;
        }
        if(pass[0].Data.Hits+pass[1].Data.Hits+pass[0].Data.Blocks+pass[1].Data.Blocks>=(defender.Match?.ContactLimit??8))
            throw new ArgumentException("Ground contact count outside the verified domain.");
        bool repeat=ordered&&pass[i].Data.LastContact>=activation!.EntryFrame&&
            defender.Duel!.OriginState==src.State&&pass[i].Data.LastContact<activation.ActivatedFrame;
        // char.go reasserts SCF_guard for a running guard state during
        // update, even after the horizontal key is released in blockstun.
        bool reblock=repeat&&defender.GuardHit is {Shake:0}&&target.State is 151 or 153;
        bool guarded=defender.Guard is {State:120 or 130 or 131} && defender.GuardReady && threat||reblock;
        bool opened=guarded&&normal?.GuardFlag=="l"&&Posture(defender)!="C";
        if(opened)guarded=false;
        var origin=defender.Duel! with{OriginState=src.State,OriginSite=ordered?site:0,
            OriginPrevious=src.PreviousState,StruckState=target.State,StruckVelocityX=target.VelocityX};
        if(guarded)
        {
            // Guard resolves the guard transaction, not the authored on-hit
            // state transfer. Keep the original payment, flag and guard clock.
            var guardNormal=normal!=null&&lib.Ground!.Moves.IsBorrowed(owned,src.State)?
                normal with{Fall=false,P2State=0}:normal;
            var pose=defender.Guard.GetValueOrDefault();
            var clock=reblock?lib.OwnGuard.ReenterHit(defender.GuardHit!.Value,target.Facing,normal!):
                guardNormal!=null?
                owned?lib.PeerGuard.EnterHit(pose,target.Facing,guardNormal):lib.OwnGuard.EnterHit(pose,target.Facing,guardNormal):
                owned?lib.PeerGuard.EnterHit(pose,target.Facing,Bits(h.Velocity),h.Slide,h.GuardCtrlTime,h.GuardShake):
                lib.OwnGuard.EnterHit(pose,target.Facing,Bits(h.Velocity),h.Slide,h.GuardCtrlTime,h.GuardShake);
            roots[j]=target with{State=clock.Reaction.State,PreviousState=target.State,Time=0};
            pass[j].Data=defender with{Control=false,Guard=null,GuardHit=clock,Blocked=defender.Blocked+1,Duel=origin};
        }
        else
        {
            bool rehit=repeat&&target.State==5001&&defender.Reaction is {Shake:0};
            if(target.State!=0&&!opened&&!rehit && !(normal==null&&target.State==5001 && defender.Reaction!=null &&
                pass[i].Data.LastContact<activation!.EntryFrame))
                throw new ArgumentException("Unlinked interruption or guard release at contact.");
            bool borrowedNormal=lib.Ground?.Moves.IsBorrowed(owned,src.State)==true;
            bool sweep=normal?.Fall==true&&!borrowedNormal;
            roots[j]=target with{State=borrowedNormal?normal!.P2State:sweep?5070:5000,PreviousState=target.State,Time=0};
            var receipt=defender with{Control=false,Guard=null,Received=defender.Received+1,Duel=origin};
            if(!owned&&defender.Match is {FinalDefense:not 0x3f800000})
                throw new ArgumentException("No linked payment against an active damage multiplier.");
            if(_match!=null&&defender.Damage+geometry.Damage(owned,h.Damage)>=(owned?Foreign!:this).SourceLife)
            {
                if((!owned&&_match.OwnedKo==null)||target.State!=0||src.State!=200||src.PreviousState!=0)
                    throw new ArgumentException("No lethal receiver for this contact.");
                var match=defender.Match!;
                pass[j].Data=receipt with{Match=owned?
                    match with{Knockout=_match.Knockout.Enter(roots[j],h)}:
                    match with{OwnedKnockout=_match.OwnedKo!.Enter(roots[j],h)}};
            }
            else if(borrowedNormal)
            {
                if(!owned||target.State!=0||target.VelocityX!=0||target.ContactFreeze!=0)
                    throw new ArgumentException("Unproved borrowed normal contact.");
                var clock=lib.Ground!.Moves.BorrowReceiver!;
                pass[j].Data=receipt with{BorrowedNormal=new(frame,src.State,clock.Enter(target.PositionX,target.Facing,target.Animation))};
            }
            else if(sweep)
            {
                var clock=lib.Ground!.Moves.SweepReaction(owned);
                pass[j].Data=receipt with{Sweep=new(frame,src.State,target.PositionX,target.VelocityX,
                    target.Animation,target.Facing,0,clock.Enter(target.PositionX,target.VelocityX,target.Facing,target.Animation))};
            }
            else
            {
                var clock=normal!=null?lib.Ground!.Receiver.Enter(owned,target.Facing,normal):
                    owned?Foreign!.ForeignHitClock(this,target.Facing,origin).Enter(false):
                    _battle!.Receiver.Enter(target.Facing,Bits(h.Velocity),h.Slide,h.GroundHitTime,h.Shake);
                pass[j].Data=receipt with{Reaction=clock};
            }
        }
        // Native WinMUGEN compatibility consumes the first pause tick on
        // collision. The receiver's independent shake clock starts next Step.
        roots[i]=src with{Attack=activation==null?null:activation with{HitDefActive=false},ContactFreeze=Math.Max(0,(guarded?h.GuardPause:h.Pause)-1)};
        var data=pass[i].Data;
        if(src.State==600)
            data=data with{Match=data.Match! with{Jump=lib.Air!.OnContact(jump!),AirHitFrame=frame}};
        if(normal!=null)
        {
            var m=data.Match!;
            var n=m.Normals!;
            var item=new SourceNormalContact(src.State,frame,guarded);
            if(ordered)item=item with{Site=new(activation!.EntryFrame,site,activation.ActivatedFrame!.Value)};
            if(!guarded&&lib.Ground?.Moves.BorrowOwner==SourceGroundNormals.GenericBorrowDigest&&
                pass[j].Data.BorrowedNormal is {Cursor.Body:{} body} borrowed&&borrowed.ContactFrame==frame)
                item=item with{BorrowOrigin=new(body.Identity,body.State,body.OriginX,body.Facing,body.OriginAnimation)};
            data=data with{Match=m with{Normals=n with{Contacts=Array.AsReadOnly<SourceNormalContact>(
                [..n.Contacts,item])}}};
            if(!guarded&&normal.EnvShakeTime!=0)
                pass[i].Aux(src.State,site,"envshake",normal.EnvShakeTime,normal.EnvShakeFreq,normal.EnvShakeAmpl);
        }
        pass[i].Data=data with{MoveContact=1,Guarded=guarded,LastContact=frame,
            Hits=data.Hits+(guarded?0:1),Blocks=data.Blocks+(guarded?1:0)};
        requests.Add(new(i,src.State,site,"sound",guarded?h.GuardSoundGroup:h.SoundGroup,
            guarded?h.GuardSoundSample:h.SoundSample,-1));
        if(_match!=null)pass[i].Data=_match.Impact(pass[i].Data,guarded?h.GuardSpark:h.Spark,guarded,frame);
        pass[i].Aux(src.State,site,guarded?"guardspark":"hitspark",guarded?h.GuardSpark:h.Spark,
            h.SparkX,h.SparkY,j);
    }
}
