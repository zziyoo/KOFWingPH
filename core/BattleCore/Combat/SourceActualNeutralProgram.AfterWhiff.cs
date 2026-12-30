using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasAfterWhiff {get;private set;}

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseAfterWhiffSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept,byte[] reaction)
    {
        var (a,b)=ParseReactionWhiffSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept,reaction);
        a.HasAfterWhiff=b.HasAfterWhiff=a._closeVariant!.HasAfterWhiff=b._closeVariant!.HasAfterWhiff=true;
        return (a,b);
    }

    // One fresh Forward edge, held through the sample preceding X.
    // ReleaseEdge still checks velocity, opposing directions and the CMD window.
    internal bool IsWhiffPress(SourceActualNeutralHostState host)=>HasAfterWhiff && HasQuietSource &&
        host.PublicRound?.Cast?.Chain?.Sequence is
            {CanAfterWhiff:true,WhiffWalk:{Press:-1} walk,Last:{} miss} &&
        host.Punch is {Held:false} p && p.LastPressFrame==miss.Frame &&
        host.LastDirection==1 && host.LastForwardFrame==host.Frame-1 &&
        host.Root.State==20 && host.Root.Time==host.Frame-walk.Start;

    private const int MaxWhiffSteps=10;

    private SourceWhiffWalk? AfterWhiff(SourceActualNeutralProgram peer,SourceNormalSequence s,
        SourceActualNeutralHostState actor,SourceActualNeutralHostState target,
        InputBits key,InputBits other,InputBits forward,int now)
    {
        var walk=s.WhiffWalk;
        var a=actor.Root;
        var d=target.Root;
        int before=s.Wall==null?0:1;
        var miss=walk is {Press:>=0}?s.Last?.Earlier:s.Last;
        if(walk==null)
        {
            // Do not change paths outside the previously rejected repeat window.
            if(miss==null || key!=forward || other!=0 || now-miss.Frame>AfterPunchWindow ||
               a is not {State:0,VelocityX:0} || a.PreviousState!=miss.State || a.Attack!=null || a.Hit!=null ||
               d is not {State:0,VelocityX:0,Hit:null,Attack:null} || d.Session?.Count>before ||
               miss.Attacker!=Seat(a) || miss.State!=AttackState ||
               (before==0?miss.Earlier!=null:miss.Earlier?.Earlier!=null || s.Wall?.PeerStop==null))
                return null;
            walk=new(now);
        }
        if(!HasAfterWhiff || miss==null || miss.State!=AttackState || miss.Attacker!=Seat(a) ||
           miss.RecoveringFrom!=null || miss.IdleAirTime<1 || s.Push!=null || s.Launch!=null ||
           (before==0?miss.Earlier!=null:miss.Earlier is not {Earlier:null} || s.Wall?.PeerStop==null) ||
           a.Block!=null || d.Block!=null || a.Hit!=null || d.Attack!=null ||
           a.Exchanges!=null || d.Exchanges!=null || target.LastDirection!=0 || other!=0 ||
           walk.Start-miss.Frame<=Duration(miss.State) || walk.Start-miss.Frame>AfterPunchWindow)
            throw new ArgumentException("Unverified miss origin.");

        // The previous choice has no hit or guard. CheckSelections verifies
        // every one of its Clsn1 elements against the original idle clock.
        int stop=walk.Press<0?now:walk.Press;
        int n=stop-walk.Start;
        var stride=_walk.StandMotion(_walk.ForwardBits);
        uint x=miss.AttackerX,y=miss.DefenderX;
        uint dx=a.Facing==1?stride.LocalDisplacementX:SourceFloat32.Negate(stride.LocalDisplacementX);
        int air=0;
        if(n<0 || n>MaxWhiffSteps || actor.LastBackFrame>=miss.Frame ||
           (n==0?actor.LastForwardFrame>=miss.Frame:actor.LastForwardFrame!=stop-1))
            throw new ArgumentException("Unverified walk edges.");
        for(int i=0;i<n;i++)
        {
            x=SourceFloat32.Add(x,dx);
            air=1+(air>=Duration(20)?_walk.LoopStartTick(20)??0:air);
        }
        if((F(y)-F(x))*a.Facing<=_frontSum)
            throw new ArgumentException("Unproved push on renewed approach.");
        int idle=miss.IdleAirTime;
        for(int i=miss.Frame+1;i<stop;i++)
            idle=1+(idle>=peer.Duration(0)?peer._walk.LoopStartTick(0)??0:idle);

        if(walk.Press<0)
        {
            if((d.Session?.Count??0)!=before || d.Hit!=null || d.State!=0 || d.AirTime!=idle ||
               d.VelocityX!=0 || d.PositionX!=y || a.PositionX!=x || a.Attack!=null ||
               actor.Punch is not {Held:false} p || p.LastPressFrame!=miss.Frame ||
               (n==0 ? actor.LastDirection!=0 || a.State!=0 || a.PreviousState!=miss.State ||
                  a.Time!=now-miss.Frame-Duration(miss.State) || a.VelocityX!=0 :
                  actor.LastDirection!=1 || a.State!=20 || a.PreviousState!=0 || a.Time!=n ||
                  a.Animation!=20 || a.AirTime!=air || a.VelocityX!=stride.VelocityAfterX))
                throw new ArgumentException("Invalid approach after miss.");
            if(key==forward && n<MaxWhiffSteps)return walk;
            if(n==0 || key!=InputBits.LightPunch || !IsWhiffPress(actor))
                throw new ArgumentException("Unproved follow-up to miss.");
            var body=AtDistance((F(y)-F(x))*a.Facing,peer);
            if(s.Wall!=null && Screen-F(y)*a.Facing>body._slideRoom)
                throw new ArgumentException("Unverified slide after miss.");
            return walk with{Press=now};
        }

        idle=1+(idle>=peer.Duration(0)?peer._walk.LoopStartTick(0)??0:idle);
        var last=s.Last!;
        if(key!=0 || actor.LastDirection!=0 || n==0 || last.RecoveringFrom!=null ||
           last.Frame!=stop || last.Attacker!=miss.Attacker || last.AttackerX!=x ||
           last.DefenderX!=y || last.IdleAirTime!=idle ||
           last.Motion!=new SourceWalkRelease(stop-1,actor.LastBackFrame,n,stride.VelocityAfterX,null))
            throw new ArgumentException("Lost independent selection.");
        var hit=d.Hit??d.Session?.ElementAtOrDefault(before);
        if(hit!=null)
        {
            var profile=AtDistance((F(y)-F(x))*a.Facing,peer);
            var receiver=profile.HasQuietNear?peer._closeVariant!:peer._standard!;
            int lead=profile.FirstStrike().Tick;
            for(int i=0;i<lead;i++)
                idle=1+(idle>=receiver.Duration(0)?receiver._walk.LoopStartTick(0)??0:idle);
            if(hit.Boundary.Frame!=stop+lead || hit.Origin is not
               {RehitFrom:null,Interrupted:false,Mutual:false} origin ||
               origin.AttackerX!=x || origin.ReceiverX!=y || origin.IdleAirTime!=idle ||
               profile.WallHit(hit)!=(s.Wall!=null))
                throw new ArgumentException("Wrong post-miss payment.");
            x=profile.RecoilX(hit,receiver,out y,includeFreeSlide:true);
        }
        if(a.PositionX!=x || d.PositionX!=y)
            throw new ArgumentException("Displaced post-miss pair.");
        return walk;
    }
}
