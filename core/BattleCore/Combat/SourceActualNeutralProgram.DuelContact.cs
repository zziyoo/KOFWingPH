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
                "statetype"=>Posture(Data),"p2statetype"=>Posture(peer()),
                "movetype"=>MoveType(f),"p2movetype"=>MoveType(enemy),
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
        bool threat=src.Attack!=null&&(F(target.PositionX)-F(src.PositionX))*src.Facing<
            geometry.GuardDistance(owned,src.Time,src.State);
        var defender=pass[j].Data;
        pass[j].Data=defender=defender with{InGuardDistance=threat,GuardReady=cmd[j].Contains("holdback")&&
            (defender.Control||defender.Guard!=null||defender.GuardHit!=null)};
        if(src.Attack is not {HitDefActive:true} activation)return;
        if(target.Attack!=null)throw new ArgumentException("Simultaneous attacks require a priority transaction.");
        if(!geometry.Contact(owned,src,target))return;
        if(pass[0].Data.Hits+pass[1].Data.Hits+pass[0].Data.Blocks+pass[1].Data.Blocks>=8)
            throw new ArgumentException("Ground contact count outside the verified domain.");
        var h=geometry.Hit(owned,src.PreviousState,src.State);
        bool guarded=defender.Guard is {State:120 or 130 or 131} && defender.GuardReady && threat;
        var origin=defender.Duel! with{OriginState=src.State,OriginPrevious=src.PreviousState,StruckState=target.State,StruckVelocityX=target.VelocityX};
        if(guarded)
        {
            var pose=defender.Guard!.Value;
            var clock=owned?lib.PeerGuard.EnterHit(pose,target.Facing,Bits(h.Velocity),h.Slide,h.GuardCtrlTime,h.GuardShake):
                lib.OwnGuard.EnterHit(pose,target.Facing,Bits(h.Velocity),h.Slide,h.GuardCtrlTime,h.GuardShake);
            roots[j]=target with{State=clock.Reaction.State,PreviousState=target.State,Time=0};
            pass[j].Data=defender with{Control=false,Guard=null,GuardHit=clock,Blocked=defender.Blocked+1,Duel=origin};
        }
        else
        {
            if(target.State!=0 && !(target.State==5001 && defender.Reaction!=null &&
                pass[i].Data.LastContact<activation.EntryFrame))
                throw new ArgumentException("Unlinked interruption or guard release at contact.");
            var clock=owned?Foreign!.ForeignHitClock(this,target.Facing,origin).Enter(false):
                _battle!.Receiver.Enter(target.Facing,Bits(h.Velocity),h.Slide,h.GroundHitTime,h.Shake);
            roots[j]=target with{State=5000,PreviousState=target.State,Time=0};
            pass[j].Data=defender with{Control=false,Reaction=clock,Received=defender.Received+1,Duel=origin};
        }
        // Native WinMUGEN compatibility consumes the first pause tick on
        // collision. The receiver's independent shake clock starts next Step.
        roots[i]=src with{Attack=activation with{HitDefActive=false},ContactFreeze=Math.Max(0,(guarded?h.GuardPause:h.Pause)-1)};
        var data=pass[i].Data;
        pass[i].Data=data with{MoveContact=1,Guarded=guarded,LastContact=frame,
            Hits=data.Hits+(guarded?0:1),Blocks=data.Blocks+(guarded?1:0)};
        requests.Add(new(i,src.State,activation.HitDefSite,"sound",guarded?h.GuardSoundGroup:h.SoundGroup,
            guarded?h.GuardSoundSample:h.SoundSample,-1));
        pass[i].Aux(src.State,activation.HitDefSite,guarded?"guardspark":"hitspark",guarded?h.GuardSpark:h.Spark,
            h.SparkX,h.SparkY,j);
    }
}
