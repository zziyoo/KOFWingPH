using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasReactionWhiff {get;private set;}

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseReactionWhiffSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept,byte[] reaction)
    {
        var (a,b)=ParseInterruptedReactionSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept,reaction);
        a.HasReactionWhiff=b.HasReactionWhiff=
            a._closeVariant!.HasReactionWhiff=b._closeVariant!.HasReactionWhiff=true;
        return (a,b);
    }

    // Only the linked far normal has an observed trailing window during
    // 5001. Require the old return before the attack's own transition.
    private bool CanMissReaction=>HasReactionWhiff && HasQuietSource && !HasQuietNear;
    private bool AllowsOverlapAge(int age)=>age<=FirstStrike().Tick ||
        CanMissReaction && age<Duration(AttackState);

    private static bool ReactionContact(SourceActualNeutralProgram owner,SourceActualNeutralProgram receiver,
        SourceActualNeutralFrame a,SourceActualNeutralFrame d,int frame)
    {
        if(a.Attack is not {HitDefActive:true} || !CanStrikeReaction(receiver,d,frame))
            throw new ArgumentException("Missing active reaction geometry.");
        return (Seat(a)==0?FindMixedContact(owner,receiver,a,d,frame)
                          :FindMixedContact(receiver,owner,d,a,frame))!=null;
    }

    // Restoring a miss must also rule out a lost impact on earlier active
    // elements. Replay the previous owner's HitDef only up to elapsed slots.
    private static void VerifyMissedReaction(SourceActualNeutralProgram left,SourceActualNeutralProgram right,
        SourceActualNeutralProgram owner,SourceActualNeutralProgram receiver,SourceActualNeutralFrame a,
        SourceActualNeutralFrame d,SourceActualHit prior,int start,int until)
    {
        SelectHistorical(ref left,ref right,prior.Boundary);
        bool p1=prior.Boundary.Attacker==0;
        var bound=(p1?left:right).BindActualHit(d.Facing,p1?right:left);
        var cursor=bound.Enter(false);
        int first=start+owner.FirstStrike().Tick;
        for(int t=prior.Boundary.Frame+1;t<until;t++)
        {
            cursor=bound.Step(cursor,false).After;
            if(t<first)continue;
            var pose=cursor.Reaction;
            var target=d with{State=pose.State,PreviousState=5000,Time=pose.Time,Animation=pose.Animation,
                AirTime=pose.ControlTick,VelocityX=pose.VelocityX,Hit=prior with{Clock=cursor}};
            var attack=a with{Time=t-start+1,AirTime=t-start+1};
            if(ReactionContact(owner,receiver,attack,target,t))
                throw new ArgumentException("Lost impact during grounded recovery.");
        }
    }
}
