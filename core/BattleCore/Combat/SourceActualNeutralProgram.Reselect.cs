using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // Both roots have two views: the attack library and the corresponding
    // incoming guard response. The simulator never changes either in place.
    private SourceActualNeutralProgram? _standard;
    internal bool HasReselect=>_standard!=null;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseReselectSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,int initialPower)
    {
        var (a,b)=ParseCloseRetrySession(pair,subject,peer,cast,recovery,session,commands,recast,close,initialPower);
        foreach(var root in new[]{a,b})root._standard=root._closeVariant!._standard=root;
        return (a,b);
    }

    private SourceActualNeutralProgram AtDistance(float distance,SourceActualNeutralProgram opponent,bool touching=false)
    {
        if(!float.IsFinite(distance) || distance<_frontSum && !touching || distance>600)
            throw new ArgumentException("Invalid standing origins.");
        return HasQuietSource && StandingDistance(distance,opponent.SourceFront)<_closeVariant!._quietNearThreshold
            ?_closeVariant:_standard!;
    }

    // A historical hit belongs to its own HitDef site, even during a later
    // attack by the same owner. The full geometry and response are rechecked
    // against that view by ValidateMixedCompleted / VerifyGuardReturn.
    private static void SelectHistorical(ref SourceActualNeutralProgram left,ref SourceActualNeutralProgram right,
        SourceActualContactBoundary c)
    {
        var striker=c.Attacker==0?left:right;
        bool near=striker.HasQuietSource && c.SourceSite==striker._closeVariant!._hitSite;
        left=near?left._closeVariant!:left._standard!;
        right=near?right._closeVariant!:right._standard!;
    }

    private static void SelectNext(ref SourceActualNeutralProgram left,ref SourceActualNeutralProgram right,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b,SourceRecast chain,FrameInput keys)
    {
        var sequence=chain.Sequence!;
        if(sequence.Push is {} push)
        {
            var x=a with{PositionX=push.Left};
            var y=b with{PositionX=push.Right};
            if(ResolvePush(left,right,ref x,ref y,sequence.Wall)!=push || x.PositionX!=a.PositionX || y.PositionX!=b.PositionX)
                throw new ArgumentException("Displaced walk push.");
        }
        int count=CheckSelections(left,right,a,b,sequence.Last!,keys.Frame,sequence.Wall,chain);
        bool l=keys.Player1==InputBits.LightPunch;
        bool r=keys.Player2==InputBits.LightPunch;
        var latest=sequence.Last!;
        if(sequence is {CanPushRecheck:true,Neutral:{End:>=0} path} && latest.Frame<path.End &&
           a.Pursuit?.Run?.Far is {ActiveTick:>0})
        {
            var walker=left.HasQuietSource?a:b;
            var key=left.HasQuietSource?keys.Player1:keys.Player2;
            var other=left.HasQuietSource?keys.Player2:keys.Player1;
            var forward=walker.Facing==1?InputBits.Right:InputBits.Left;
            if(other!=(sequence.Withdrawal is {Release:-1}?forward:0) ||
               key!=0 && key!=InputBits.LightPunch &&
               (key!=forward || walker.State!=20 || keys.Frame-path.End>=ApproachSamples))
                throw new ArgumentException("Unlinked second approach.");
        }
        bool near=latest.State==205;
        bool pursuit=sequence.CanPursue && sequence.Neutral is {End:-1};
        if(pursuit && sequence.CanReplyInAir && (left.HasQuietSource?l:r) && ReplyWindow(a.Pursuit))
        {
            if(l && r || count+1>=sequence.ButtonLimit || ContactCount(a)>=left.MixedLimit)
                throw new ArgumentException("Competing aerial reply.");
            left=left._standard!;
            right=right._standard!;
            return;
        }
        if(pursuit && (left.HasQuietSource?r:l))
        {
            if(count>=sequence.ButtonLimit || ContactCount(a)>=left.MixedLimit ||
               (left.HasQuietSource?l:r) || a.Pursuit is {Press:>=0})
                throw new ArgumentException("Unlinked pursuit selection.");
            left=left._standard!;
            right=right._standard!;
            return;
        }
        if(pursuit && a.Pursuit is {Press:>=0})near=false;
        if(l || r)
        {
            var target=l?b:a;
            var actor=l?left:right;
            bool overlap=sequence is {CanRecoveryOverlap:true,Wall.PeerStop:not null} &&
                actor.AtDistance(F(b.PositionX)-F(a.PositionX),l?right:left,TouchingFronts(left,right,a,b))
                    .CanOverlap(l?a:b,target);
            if((l?keys.Player2:keys.Player1)!=0 || count+(a.Pursuit is {Press:>=0}?1:0)+(a.Pursuit?.Hit?.Reply==null?0:1)>=sequence.ButtonLimit || ContactCount(a)>=left.MixedLimit ||
               !overlap && (!ValidPressPose(a,l && left.HasRelease) || !ValidPressPose(b,r && right.HasRelease)) ||
               !overlap && (a.Hit!=null || b.Hit!=null) && !(sequence is {CanLateWall:true,Wall.PeerStop:not null} &&
                    (l?b:a).Hit is {Paid:true,Clock.Reaction.TerminalRequested:true} && (l?a:b).Hit==null) ||
               a.Block!=null || b.Block!=null || a.Attack!=null || b.Attack!=null)
                throw new ArgumentException("Normal requires two recovered standing roots.");
            near=actor.AtDistance(F(b.PositionX)-F(a.PositionX),l?right:left,TouchingFronts(left,right,a,b)).HasQuietNear;
        }
        else if((keys.Player1!=0 || keys.Player2!=0) && (a.Hit!=null || b.Hit!=null))
            throw new ArgumentException("Directional input during an unresolved hit.");
        if(near)
        {
            left=left._closeVariant!;
            right=right._closeVariant!;
        }
    }

    private static void PublishChoice(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralStep step,ref SourcePublicCast cast,SourceWalkRelease? motion)
    {
        var chain=cast.Chain!;
        var last=chain.Sequence!.Last;
        int tick=step.After.Frame-1;
        var a=step.After.P1;
        var b=step.After.P2;
        bool l=a.Attack?.EntryFrame==tick;
        bool r=b.Attack?.EntryFrame==tick;
        if(a.Pursuit?.Press==tick)
        {
            var actor=first.HasQuietSource?b:a;
            if(actor.Attack?.EntryFrame!=tick || actor.State!=(a.Pursuit.Choice?.State??200) || motion==null || motion!=a.Pursuit.Edge ||
               step.Requests.Count(q=>q.Kind=="start" && q.Seat==Seat(actor) && q.State==actor.State &&
                   (a.Pursuit.Choice==null || q.Site==a.Pursuit.Choice.Site))!=1)
                throw new ArgumentException("Unpaid pursuit selection.");
            return;
        }
        if(l || r)
        {
            var f=l?a:b;
            var defender=l?b:a;
            var program=l?first:second;
            int? recovering=null;
            if(chain.Sequence is {CanRecoveryOverlap:true,Wall.PeerStop:not null})
            {
                var prior=defender.Hit??defender.Session?.LastOrDefault();
                if(prior is {Paid:true} && prior.Boundary.Frame+1+prior.Clock.ActiveTicks>=tick)
                    recovering=prior.Boundary.Frame;
            }
            if(l && r || defender.State!=0 && !(recovering!=null && defender.State==5001) || f.Time!=1 || f.State!=program.AttackState ||
               f.Attack!.HitDefSite!=program._hitSite || step.BodyPush!=null ||
               step.Requests.Count(q=>q.Kind=="start" && q.Seat==Seat(f) && q.State==f.State)!=1)
                throw new ArgumentException("Missing authored normal transfer.");
            if(motion!=null && (f.PreviousState!=0 || f.VelocityX!=0 || !program.HasRelease))
                throw new ArgumentException("Unproved release transfer.");
            last=new(tick,Seat(f),f.State,f.PositionX,defender.PositionX,recovering==null?defender.AirTime:0,last)
                {Motion=motion,RecoveringFrom=recovering};
        }
        else if(motion!=null)throw new ArgumentException("Unconsumed movement button.");
        var sequence=chain.Sequence with{Last=last,Push=step.BodyPush};
        // Only the first uninterrupted approach to a recovered
        // opponent can displace that opponent's origin. Other profiles retain
        // the original no-push contract, even on a release tick.
        if(sequence.CanRunBrake && step.BodyPush!=null && a.Pursuit?.Run?.Far is {ActiveTick:>0} &&
           (!sequence.CanPushRecheck || sequence.Neutral is not {End:>=0} path || last!.Frame>=path.End ||
            (first.HasQuietSource?b:a) is not {State:0,VelocityX:0} &&
            !(sequence.Withdrawal is {Release:-1} &&
              (first.HasQuietSource?b:a) is {State:20,Animation:21})))
            throw new ArgumentException("Unlinked ground push after pursuit.");
        // Reject an unlinked origin on the button itself, before exposing
        // the selection, its commands or requests to the session.
        if((l || r) && sequence is {CanThirdScan:true,Neutral:{} journey})
        {
            var owner=(first.HasQuietSource?first:second)._standard!;
            var peer=(first.HasQuietSource?second:first)._standard!;
            owner.CheckFollowUp(peer,sequence,journey,first.HasQuietSource?a:b,first.HasQuietSource?b:a);
        }
        cast=cast with{Chain=chain with{Sequence=sequence}};
    }

    // Match each press with at most one actual contact. Misses must have no
    // overlap on any elapsed active element against the original idle clock.
    private static int CheckSelections(SourceActualNeutralProgram left,SourceActualNeutralProgram right,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b,SourceNormalChoice last,int frame,SourceWallWalk? wall=null,SourceRecast? chain=null)
    {
        if((a.Session?.Count??0)>left.MixedLimit || (b.Session?.Count??0)>left.MixedLimit)
            throw new ArgumentException("Standing receipt limit.");
        var hits=(a.Session??[]).ToList();
        if((a.Hit??b.Hit) is {} active)hits.Add(active);
        var guards=new List<(SourceStandingBlock Block,uint X)>();
        for(var e=a.Exchanges;e!=null;e=e.Previous)
        {
            if(e.Guard==null || guards.Count>=left.MixedLimit)throw new ArgumentException("Unproved standing exchange.");
            guards.Add((e.Guard,e.AttackerX));
        }
        if((a.Block??b.Block) is {} block)guards.Add((block,a.Block==null?a.PositionX:b.PositionX));
        int until=frame,count=0;
        int? successorOrigin=null;
        for(SourceNormalChoice? entry=last;entry!=null;entry=entry.Earlier)
        {
            bool l=entry.Attacker==0;
            var striker=l?a:b;
            var to=l?b:a;
            var receiver=l?right:left;
            float gap=striker.Facing*(F(entry.DefenderX)-F(entry.AttackerX));
            bool touching=gap<left._frontSum && TouchingFronts(left,right,
                a with{PositionX=l?entry.AttackerX:entry.DefenderX},
                b with{PositionX=l?entry.DefenderX:entry.AttackerX});
            var owner=(l?left:right).AtDistance(gap,receiver,touching);
            if(owner.AttackState!=entry.State || entry.IdleAirTime>receiver.Duration(0) ||
               Math.Abs(F(entry.DefenderX))>600 || Math.Abs(F(entry.AttackerX))>600)
                throw new ArgumentException("Wrong source selection.");
            if(entry.Motion is {} edge && (!owner.HasRelease ||
                edge.Command!=owner.ReleaseCommand(edge,entry.Frame,wall,chain)))
                throw new ArgumentException("Stale movement command.");
            int start=entry.Frame;
            if(a.CompletedLaunch is {Route: {} receipt} episode && receipt.Reversal?.Entry==start &&
               entry.IdleAirTime!=receiver.ReplyAirTime(episode,receipt.End))
                throw new ArgumentException("Wrong receiver idle clock on guard reply.");
            int duration=owner.Duration(entry.State);
            int n=until-start;
            int guardIndex=guards.FindIndex(g=>g.Block.StartFrame==start+1);
            if(guardIndex>=0)
            {
                var (g,x)=guards[guardIndex];
                if(x!=entry.AttackerX || g.OriginX!=entry.DefenderX ||
                   g.Contact is {} c && (c.Attacker!=entry.Attacker || c.SourceSite!=owner._hitSite ||
                     c.Frame>=until) || count>0 && (g.ReturnFrame<0 || g.ReturnFrame>=until))
                    throw new ArgumentException("Guard and selection disagree.");
                guards.RemoveAt(guardIndex);
            }
            else
            {
                var attacker=striker with{State=entry.State,Animation=entry.State,PositionX=entry.AttackerX,
                    Attack=new(start,owner._juggle,owner._priority,owner._hitSite,true,start+owner._activationTick)};
                var defender=to with{State=0,Animation=0,PositionX=entry.DefenderX,Attack=null,Block=null,Hit=null};
                // A guard reply may start while the opponent is still
                // rising. Its idle AIR starts at the actual 12 -> 0 slot.
                var route=a.CompletedLaunch?.Route;
                int idleStart=route?.Reversal?.Entry==start?route.End:start;
                int clock=entry.IdleAirTime;
                bool cut=false;
                if(entry.RecoveringFrom is int previous)
                {
                    var prior=hits.Find(h=>h.Boundary.Frame==previous);
                    if(!owner.HasRecoveryOverlap || wall?.PeerStop==null || clock!=0 ||
                       prior is not {Paid:true} || prior.Boundary.Attacker!=entry.Attacker)
                        throw new ArgumentException("Unknown overlapping choice origin.");
                    // For a cut reaction the last executed hurt element owns
                    // the collision slot. Only a real return starts idle AIR.
                    cut=owner.HasInterruptReaction && !prior.Clock.Reaction.TerminalRequested && to.Hit!=prior;
                    idleStart=cut?previous+prior.Clock.ActiveTicks:prior.Clock.Reaction.TerminalRequested
                        ?previous+1+prior.Clock.ActiveTicks:frame;
                    if(cut)
                    {
                        if(idleStart!=start+owner.FirstStrike().Tick)throw new ArgumentException("Late re-hit.");
                        defender=InterruptedPose(receiver,defender,previous,idleStart);
                    }
                    if(idleStart<start || !owner.AllowsOverlapAge(idleStart-start))
                        throw new ArgumentException("Invalid overlapping attack interval.");
                    if(!cut && idleStart>start+owner.FirstStrike().Tick)
                        VerifyMissedReaction(left,right,owner,receiver,attacker,defender,prior,start,idleStart);
                    clock=1;
                }
                bool struck=false;
                for(int i=0;i<Math.Min(duration,n);i++)
                {
                    if(start+i>idleStart)clock=1+(clock>=receiver.Duration(0)?receiver._walk.LoopStartTick(0)??0:clock);
                    if(i<owner._activationTick || start+i<idleStart)continue;
                    var s=attacker with{Time=i+1,AirTime=i+1};
                    var d=cut?defender:defender with{AirTime=clock};
                    var contact=l?FindMixedContact(owner,receiver,s,d,start+i):FindMixedContact(receiver,owner,d,s,start+i);
                    if(contact==null)
                    {
                        if(cut)throw new ArgumentException("Lost direct re-hit.");
                        continue;
                    }
                    int index=hits.FindIndex(h=>h.Boundary==contact);
                    if(index<0 || hits[index].Origin is not {} origin || origin.AttackerX!=entry.AttackerX ||
                       origin.ReceiverX!=entry.DefenderX || origin.IdleAirTime!=(cut?0:clock) ||
                       origin.RehitFrom!=(cut?entry.RecoveringFrom:null) ||
                       count>0 && successorOrigin!=contact.Frame &&
                          (!hits[index].Clock.Reaction.TerminalRequested ||
                           contact.Frame+1+hits[index].Clock.ActiveTicks>=until))
                        throw new ArgumentException("Hit and selection disagree.");
                    hits.RemoveAt(index);
                    struck=true;
                    break;
                }
                if(!struck && n<=duration && (count!=0 || striker.Attack?.EntryFrame!=start ||
                   striker.PositionX!=entry.AttackerX || to.PositionX!=entry.DefenderX))
                    throw new ArgumentException("Lost active normal.");
            }
            successorOrigin=entry.RecoveringFrom;
            until=start;
            count++;
        }
        if(hits.Count!=0 || guards.Count!=0)throw new ArgumentException("Unmatched standing receipt.");
        return count;
    }
}
