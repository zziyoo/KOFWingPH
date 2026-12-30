using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // Directed, round-local acquisition survives ChangeState. Losing H
    // drops it even if the victim's idle control is still off (get-up).
    private static void MaintainTargets(RoundPass[] pass,SourceActualNeutralFrame[] roots,int frame)
    {
        for(int i=0;i<2;i++)
        {
            var d=pass[i].Data;
            var m=d.Match!;
            var b=m.Special!;
            var relation=b.Relation;
            if(MoveType(roots[1-i],pass[1-i].Data)!="H")relation=null;
            else if(d.LastContact==frame&&relation==null)
            {
                SourceTargetIdentity Id(int seat)=>new(seat,0,0,seat,RoundSerial:m.Clock.Number);
                relation=new(Id(i),Id(1-i),frame);
            }
            if(relation!=b.Relation)
                pass[i].Data=d with{Match=m with{Special=b with{Relation=relation}}};
        }
    }

    private void SpecialContact(int i,int j,SourceActualNeutralFrame[] roots,RoundPass[] pass,
        HashSet<string>[] cmd,int frame,List<SourceActualRequest> requests,float gap)
    {
        var lib=_session!.Special!;
        var src=roots[i];
        var target=roots[j];
        var actor=pass[i].Data;
        var m=actor.Match!;
        var b=m.Special!;
        var attack=b.Attack!;
        var victim=pass[j].Data;
        bool threat=gap>0&&gap<lib.Body.Distance;
        pass[j].Data=victim=victim with{InGuardDistance=threat,GuardReady=cmd[j].Contains("holdback")&&
            (victim.Control||victim.Guard!=null||victim.GuardHit!=null)};
        if(src.State!=1010||!attack.Available||!lib.Body.Contact(src,target))return;
        int site=attack.Site;
        var hit=lib.Body.Guard(site);
        var h=hit.Payment;
        bool guard=threat&&victim.GuardReady&&(victim.Guard is {State:120 or 130 or 131}||
            victim.GuardHit!=null)&&(hit.GuardFlag=="ma"||hit.GuardFlag=="ha"&&Posture(victim)=="S");
        if(!guard&&!lib.Body.Grab(site))
            throw new ArgumentException("Unlinked special hit or alternate transfer.");
        if(attack.Contacts.Count>=2||attack.Contacts.Any(c=>c.Frame>=attack.Activated)||
           actor.Hits+actor.Blocks+victim.Hits+victim.Blocks>=m.ContactLimit||
           victim.Match!.Special!.AllImmune!=0||victim.Match.FinalDefense!=Bits(1)||
           victim.Damage+(guard?h.Damage:lib.Throw.ThrowDamage)>=SourceLife)
            throw new ArgumentException("Unproved repeated payment, defense or lethal special.");
        var origin=victim.Duel! with{OriginState=src.State,OriginSite=0,OriginPrevious=src.PreviousState,
            StruckState=target.State,StruckVelocityX=target.VelocityX};
        var receiver=victim.Match;
        var other=receiver.Special!;
        if(guard)
        {
            var block=hit with{Fall=false,P2State=0};
            var clock=victim.GuardHit is {} previous?
                _session.OwnGuard.ReenterHit(previous,target.Facing,block):
                _session.OwnGuard.EnterHit(victim.Guard!.Value,target.Facing,block);
            roots[j]=target with{State=clock.Reaction.State,PreviousState=target.State,Time=0};
            other=other with{GuardSite=site};
            victim=victim with{GuardHit=clock,Blocked=victim.Blocked+1};
            roots[i]=src with{ContactFreeze=Math.Max(0,h.GuardPause-1)};
        }
        else
        {
            if(target.State is not(0 or 5000 or 5001)||victim.GuardHit!=null||
                victim.Guard!=null||attack.Contacts.Count!=0||h.Pause!=0||h.AttackPower!=0)
                throw new ArgumentException("Unlinked grapple acquisition.");
            // The hit enters 5000 before the P2StateNo transfer. Both
            // outgoing AIRs persist until the first delegated body action.
            roots[j]=target with{State=1013,PreviousState=5000,Time=0};
            roots[i]=src with{State=1012,PreviousState=src.State,Time=0};
            other=other with{StateOwner=i,Shake=h.Shake,Hit=h.GroundHitTime+1};
            victim=victim with{Reaction=null,Received=victim.Received+1};
        }
        pass[j].Data=victim with{Match=receiver with{Special=other},Control=false,Guard=null,Duel=origin};
        attack=attack with{Available=false,Contacts=Array.AsReadOnly<SourceSpecialContact>(
            [..attack.Contacts,new(frame,site,src.Time,guard)])};
        int spark=guard?h.GuardSpark:h.Spark;
        pass[i].Data=actor with{MoveContact=1,Guarded=guard,LastContact=frame,
            Hits=actor.Hits+(guard?0:1),Blocks=actor.Blocks+(guard?1:0),
            Match=m with{Special=b with{Attack=attack},Sparks=Array.AsReadOnly<SourceMatchSpark>(
                [..m.Sparks,new(spark,frame,lib.Body.Lifetime(spark))])}};
        requests.Add(new(i,src.State,site,"sound",guard?h.GuardSoundGroup:h.SoundGroup,
            guard?h.GuardSoundSample:h.SoundSample,-1));
        pass[i].Aux(src.State,site,guard?"guardspark":"hitspark",spark,h.SparkX,h.SparkY,j);
    }
}
