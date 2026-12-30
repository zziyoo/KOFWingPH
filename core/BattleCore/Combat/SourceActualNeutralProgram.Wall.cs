using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasWallWalk {get;private set;}
    internal bool HasPartialWall {get;private set;}
    internal bool HasLateWall {get;private set;}
    private float _cornerOffset,_slideRoom;
    // Verified early release envelope, in source walk samples.
    private const int PeerStrides=4,MaxSolo=7;
    // Fixed mixed-session screen, already checked at construction and entry.
    private const float Screen=600;
    // Measured physical sample limits, independent of body widths and CMD timers.
    private const int MaxTogether=320,MaxAway=20,MinRest=8;
    internal static bool WallButtonRest(int delay)=>delay>=MinRest;
    private static uint ScreenX(uint x)=>Bits(Math.Clamp(F(x),-Screen,Screen));

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseWallSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (owner,other)=ParseGroundSeparationSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        // These authenticated standing normals use the legacy grounded
        // default. Derive each offset from its own guard velocity.
        void Link(SourceActualNeutralProgram variant,byte[] source)
        {
            using var doc=JsonDocument.Parse(source);
            var attack=doc.RootElement.GetProperty("roots")[0].GetProperty("attack");
            if(attack.GetProperty("state").GetInt32()!=variant.AttackState)
                throw new ArgumentException("Wrong wall attack source.");
            variant._cornerOffset=attack.GetProperty("guardVelocity").GetSingle()*1.3f;
            variant.HasWallWalk=true;
        }
        Link(owner,session);
        Link(owner._closeVariant!,close);
        other.HasWallWalk=other._closeVariant!.HasWallWalk=true;
        foreach(var id in new[]{10,12})
        {
            var posture=other._launch!.Low!.PostureAir[id];
            other._contactAir.Add(id,posture);
            other._closeVariant._contactAir.Add(id,posture);
        }
        return (owner,other);
    }

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParsePartialWallSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (a,b)=ParseWallSession(pair,subject,peer,cast,recovery,session,commands,recast,close,release,
            launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        a.HasPartialWall=b.HasPartialWall=a._closeVariant!.HasPartialWall=b._closeVariant!.HasPartialWall=true;
        return (a,b);
    }

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseLateWallSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (a,b)=ParsePartialWallSession(pair,subject,peer,cast,recovery,session,commands,recast,close,
            release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        a.HasLateWall=b.HasLateWall=a._closeVariant!.HasLateWall=b._closeVariant!.HasLateWall=true;
        // Only the first two authored standing slide steps are covered.
        foreach(var profile in new[]{a,a._closeVariant})
            profile._slideRoom=-profile._hitVelocity*(1+F(b._stand));
        return (a,b);
    }

    private static bool WithinWithdrawal(uint position,int facing,uint stride)
    {
        float room=Screen+facing*F(position);
        return room>0 && room<=PeerStrides*Math.Abs(F(stride));
    }

    private void RequireWallStop(uint peer,SourceBodyPush? push)
    {
        float room=Screen-Math.Abs(F(peer));
        if(push==null || room<0 || room>Math.Max(_standard!._slideRoom,_closeVariant!._slideRoom))
            throw new ArgumentException("Unconfirmed constrained stop.");
    }

    private static SourceBodyPush PushAtScreen(SourceActualNeutralFrame a,SourceActualNeutralFrame b,
        ref SourceActualNeutralFrame l,ref SourceActualNeutralFrame r,float x,float y,float overlap,float half,bool earlyRelease)
    {
        // char.go compares actual travel against each half *after* clamping.
        // When one side is constrained the free side takes the full overlap,
        // even if the constrained side already moved a fraction of its half.
        if(!earlyRelease && x!=-Screen && y!=Screen)
            throw new ArgumentException("Unlinked partial screen push.");
        float lx=Math.Max(-Screen,x-half),ry=Math.Min(Screen,y+half);
        float left=x-lx,right=ry-y;
        bool stuckL=left+.0001f<half,stuckR=right+.0001f<half;
        if(stuckL && stuckR || !earlyRelease && !stuckL && !stuckR)
            throw new ArgumentException("Ambiguous screen share.");
        if(stuckL && right>0)ry=Math.Min(Screen,ry+Math.Max(0,overlap-right));
        if(stuckR && left>0)lx=Math.Max(-Screen,lx-Math.Max(0,overlap-left));
        l=a with{PositionX=Bits(lx)};
        r=b with{PositionX=Bits(ry)};
        return new(a.PositionX,b.PositionX,Bits(overlap));
    }

    private bool WallHit(SourceActualHit hit)
    {
        if(!HasWallWalk || !HasQuietSource || hit.Origin is not {Interrupted:false,Mutual:false} o)
            return false;
        float room=Screen-(hit.Boundary.Attacker==0?1:-1)*F(o.ReceiverX);
        return room>=0 && room<=_slideRoom;
    }

    // checkCornerPush sees the target before its movement slot. The offset
    // ages even on unconfined frames. Only travel still available to the
    // target can be deducted, never the portion lost to screen clamping.
    private uint RecoilStep(uint x,uint y,uint localVelocity,int facing,int elapsed)
    {
        if(elapsed<0)return x;
        float dx=_cornerOffset;
        for(int i=0;i<elapsed && Math.Abs(dx)>=1;i++)dx*=.7f;
        float next=F(y)+facing*F(localVelocity);
        if(Math.Abs(dx)<1 || Math.Abs(next)<Screen)return x;
        float travel=Math.Abs(Math.Clamp(next,-Screen,Screen)-F(y));
        if(travel>=Math.Abs(dx))return x;
        return Bits(F(x)-facing*(dx-Math.Sign(dx)*travel));
    }

    // Replay the same two independent clocks from the authenticated impact.
    // A checkpoint cannot substitute either current coordinate for the origin.
    private uint RecoilX(SourceActualHit hit,SourceActualNeutralProgram receiver,out uint y,bool includeFreeSlide=false)
    {
        var origin=hit.Origin!;
        uint x=origin.AttackerX;
        y=origin.ReceiverX;
        bool bounded=WallHit(hit);
        if(!bounded && !includeFreeSlide)return x;
        int facing=hit.Boundary.Attacker==0?-1:1;
        var bound=BindActualHit(facing,receiver);
        var cursor=bound.Enter(false);
        for(int i=0;i<hit.Clock.ActiveTicks;i++)
        {
            if(bounded)x=RecoilStep(x,y,cursor.Reaction.VelocityX,facing,i-origin.InitialFreeze);
            var step=bound.Step(cursor,false);
            var dx=step.Reaction.LocalDisplacementX;
            y=ScreenX(SourceFloat32.Add(y,facing==1?dx:SourceFloat32.Negate(dx)));
            cursor=step.After;
        }
        return x;
    }

    // SampleWall has checked recovery and both sticks have remained neutral
    // since the last physical X. The authenticated horizontal alphabet
    // has no multi-X command except 19-edge AI strings (limit here is 5).
    // ReleaseCommand still checks the complete directional window.
    internal bool IsWallRepeat(SourceActualNeutralHostState host)=>HasLateWall && HasQuietSource &&
        host.PublicRound?.Cast?.Chain?.Sequence is
            {CanLateWall:true,Wall.PeerStop:not null,Last:{Earlier:not null} last} &&
        host.Punch is {Held:false} punch && punch.LastPressFrame==last.Frame &&
        host.LastForwardFrame<last.Frame && host.LastBackFrame<last.Frame;

    internal SourcePublicCast SampleWall(SourceActualNeutralProgram second,SourcePublicCast cast,
        SourceActualNeutralHostState left,SourceActualNeutralHostState right,FrameInput input)
    {
        var chain=cast.Chain!;
        var s=chain.Sequence!;
        var wall=s.Wall;
        var owner=HasQuietSource?this:second;
        var peer=HasQuietSource?second:this;
        var a=HasQuietSource?left:right;
        var b=HasQuietSource?right:left;
        var k=HasQuietSource?input.Player1:input.Player2;
        var other=HasQuietSource?input.Player2:input.Player1;
        var forward=a.Root.Facing==1?InputBits.Right:InputBits.Left;
        var back=a.Root.Facing==1?InputBits.Left:InputBits.Right;
        int frame=input.Frame;
        if(wall!=null)owner.CheckWall(peer,s,wall,a,b,frame);
        if(s.CanAfterWhiff && owner.AfterWhiff(peer,s,a,b,k,other,forward,frame) is {} walk)
            return cast with{Chain=chain with{Sequence=s with{WhiffWalk=walk}}};
        if(wall==null)
        {
            if(other!=(InputBits.LightPunch|InputBits.Down) || s.Launch!=null)return cast;
            if(!s.CanWallWalk || s.Last is not {Earlier:null,State:205} prior || k!=0 ||
               a.Root is not {State:0,VelocityX:0,PreviousState:205} ||
               b.Root is not {State:0,VelocityX:0,PreviousState:5001} ||
               a.Root.PositionX!=prior.AttackerX || b.Punch?.LastPressFrame!=-1 ||
               b.Root.Session is not {Count:1} || a.Root.Hit!=null || b.Root.Hit!=null ||
               a.LastDirection!=0 || b.LastDirection!=0 || b.Root.CompletedLaunch!=null)
                throw new ArgumentException("Unproved screen approach.");
            wall=new(frame);
        }
        else
        {
            bool together=k==forward && other==forward;
            bool idle=k==0 && other==0;
            if(s.Last!.Earlier!=null)
            {
                if(idle)return cast;
                var paid=b.Root.Hit??b.Root.Session?.LastOrDefault();
                if(!s.CanLateWall || wall.PeerStop==null || k!=InputBits.LightPunch || other!=0 ||
                   b.Root.Session is not {Count:>0} history ||
                   Math.Abs(F((history.Count>1?history[1]:paid)?.Origin?.ReceiverX??Bits(Screen)))>=Screen ||
                   a.Root is not {State:0,VelocityX:0} || paid is not {Paid:true} ||
                   !(b.Root is {State:0,VelocityX:0} && paid.Clock.Reaction.TerminalRequested ||
                     owner.AtDistance((F(b.Root.PositionX)-F(a.Root.PositionX))*a.Root.Facing,peer)
                         .CanOverlap(a.Root,b.Root)) ||
                   paid.Boundary.Frame<s.Last.Frame)
                    throw new ArgumentException("No recovered wall attack to continue.");
                return cast;
            }
            if(wall.Start<0)
            {
                if(together && b.Root is {State:0,PreviousState:12} && b.Root.Time>MinRest)
                    wall=wall with{Start=frame};
                else if(!idle)throw new ArgumentException("Unverified post-crouch motion.");
            }
            else if(wall.Stop<0)
            {
                if(wall.PeerStop is int released)
                {
                    if(idle)wall=wall with{Stop=frame};
                    else if(k!=forward || other!=0 || frame-released>=MaxSolo ||
                            frame-wall.Start>=MaxTogether || Math.Abs(F(b.Root.PositionX))>=Screen)
                        throw new ArgumentException("Unlinked continuation after early release.");
                }
                else if(k==forward && other==0 && s.CanPartialWall && frame-wall.Start<MaxTogether &&
                        s.Push==null && a.Root.State==20 && b.Root.State==20 &&
                        WithinWithdrawal(b.Root.PositionX,b.Root.Facing,peer._walk.BackBits))
                    wall=wall with{PeerStop=frame};
                else if(idle && s.Push!=null)wall=wall with{Stop=frame};
                else if(!together || frame-wall.Start>=MaxTogether)
                    throw new ArgumentException("Unsupported paired walk.");
            }
            else if(wall.Back>=0 && wall.Lift<0)
            {
                if(idle)wall=wall with{Lift=frame};
                else if(k!=back || other!=0 || frame-wall.Back>=MaxAway)
                    throw new ArgumentException("Unlinked wall retreat.");
            }
            else if(!idle)
            {
                int rest=frame-Math.Max(wall.Stop,wall.Lift);
                if(!WallButtonRest(rest) || other!=0 || a.Root is not {State:0,VelocityX:0} ||
                   b.Root is not {State:0,VelocityX:0})
                    throw new ArgumentException("Incomplete wall release.");
                if(k==back && wall.Back<0)wall=wall with{Back=frame};
                else if(k!=InputBits.LightPunch)throw new ArgumentException("Unlinked edge.");
                else
                {
                    var profile=owner.AtDistance((F(b.Root.PositionX)-F(a.Root.PositionX))*a.Root.Facing,peer);
                    if(Screen-F(b.Root.PositionX)*a.Root.Facing>profile._slideRoom)
                        throw new ArgumentException("Unverified wall approach for this strike.");
                }
            }
        }
        return cast with{Chain=chain with{Sequence=s with{Wall=wall}}};
    }

    // Verify from the previously paid normal, not from the positions
    // in the current snapshot. Only the physical edge clocks are retained.
    private void CheckWall(SourceActualNeutralProgram peer,SourceNormalSequence sequence,SourceWallWalk w,
        SourceActualNeutralHostState a,SourceActualNeutralHostState b,int now)
    {
        var f=a.Root;
        var d=b.Root;
        var selected=sequence.Last!;
        var later=new Stack<SourceNormalChoice>();
        while(selected.Earlier?.Earlier!=null)
        {
            if(!HasLateWall || w.PeerStop==null || later.Count>=sequence.ButtonLimit-2)
                throw new ArgumentException("Unlinked further wall selection.");
            later.Push(selected);
            selected=selected.Earlier;
        }
        bool selectedAgain=selected.Earlier!=null;
        var initial=selected.Earlier??selected;
        int end=selectedAgain?selected.Frame:now;
        int rise=w.Chord+1+_launch!.Low!.Durations[12];
        if(w.Start< -1 || w.Stop< -1 || w.Back< -1 || w.Lift< -1 ||
           w.PeerStop is int release && (!HasPartialWall || w.Start<0 || release<=w.Start ||
               release>=end || (w.Stop>=0?w.Stop:end)-release is <1 or >MaxSolo) ||
           w.Start>=end || w.Stop>=end || w.Back>=end || w.Lift>=end ||
           w.Start>=0 && (w.Start<=rise+MinRest || (w.Stop>=0?w.Stop:end)-w.Start>MaxTogether) ||
           w.Stop>=0 && (w.Start<0 || w.Stop<=w.Start) ||
           w.Back>=0 && (w.Stop<0 || !WallButtonRest(w.Back-w.Stop) || (w.Lift>=0?w.Lift:end)-w.Back>MaxAway) ||
           w.Lift>=0 && (w.Back<0 || w.Lift<=w.Back) ||
           selectedAgain && (w.Stop<0 || w.Back>=0 && w.Lift<0 || !WallButtonRest(end-Math.Max(w.Stop,w.Lift)) ||
                       selected.Attacker!=Seat(f) || selected.Motion==null) ||
           initial.State!=205 || d.Session is not {Count:>0} || d.Session[0] is not
               {Origin:{} origin,Paid:true,Clock.Reaction.TerminalRequested:true} paid ||
           origin.AttackerX!=initial.AttackerX || origin.ReceiverX!=initial.DefenderX ||
           paid.Boundary.Defender!=Seat(d) || w.Chord<=paid.Boundary.Frame+paid.Clock.ActiveTicks+1)
            throw new ArgumentException("Invalid wall inputs or opening.");
        uint x=origin.AttackerX,y=origin.ReceiverX;
        var bound=_closeVariant!.BindActualHit(d.Facing,peer._closeVariant!);
        var cursor=bound.Enter(false);
        static uint World(uint pos,int facing,uint dx)=>
            SourceFloat32.Add(pos,facing==1?dx:SourceFloat32.Negate(dx));
        for(int i=0;i<paid.Clock.ActiveTicks;i++)
        {
            var step=bound.Step(cursor,false);
            y=World(y,d.Facing,step.Reaction.LocalDisplacementX);
            cursor=step.After;
        }
        if(w.Start<0)
        {
            int state=now==w.Chord+1?10:now<=rise?12:0;
            int age=now-(state==10?w.Chord:state==12?w.Chord+1:rise);
            int idle=now-initial.Frame-_closeVariant!.Duration(initial.State)-origin.InitialFreeze;
            if(selectedAgain || sequence.Push!=null || f.PositionX!=x || d.PositionX!=y ||
               f.Time!=idle || f.AirTime!=IdleClock(this,idle) || f.Animation!=0 ||
               a.LastDirection!=0 || b.LastDirection!=0 || a.LastForwardFrame>=w.Chord ||
               b.LastForwardFrame>=w.Chord || b.LastBackFrame>=w.Chord || a.LastBackFrame>=w.Chord ||
               f.State!=0 || f.PreviousState!=initial.State || f.VelocityX!=0 ||
               d.State!=state || d.PreviousState!=(state==10?0:state==12?10:12) || d.Animation!=state ||
               d.Time!=age || d.AirTime!=(state==0?IdleClock(peer,age):age) || d.VelocityX!=0)
                throw new ArgumentException("Wall posture drift.");
            return;
        }
        int until=w.Stop>=0?w.Stop:end;
        int peerUntil=w.PeerStop??until;
        if((sequence.WhiffWalk==null && (a.LastForwardFrame!=until-1 ||
               a.LastDirection!=(w.Stop<0?1:w.Back>=0 && w.Lift<0?-1:0))) ||
           b.LastBackFrame!=peerUntil-1 ||
           b.LastDirection!=(peerUntil==end?-1:0) || b.LastForwardFrame>=w.Chord ||
           (w.Back<0?a.LastBackFrame>=w.Chord:a.LastBackFrame!=(w.Lift<0?end:w.Lift)-1))
            throw new ArgumentException("Wall direction history drift.");
        var walk=_walk.StandMotion(_walk.ForwardBits);
        var away=_walk.StandMotion(_walk.BackBits);
        var withdraw=peer._walk.StandMotion(peer._walk.BackBits);
        int ageA=0,ageB=0,animA=0,animB=0,clockA=0,clockB=0;
        uint vx=0,vy=0;
        SourceBodyPush? push=null;
        static int Next(SourceActualNeutralProgram p,int anim,int air)=>
            1+(air>=p.Duration(anim)?p._walk.LoopStartTick(anim)??0:air);
        static int IdleClock(SourceActualNeutralProgram p,int time)
        {
            int air=0;
            for(int i=0;i<time;i++)air=Next(p,0,air);
            return air;
        }
        for(int t=w.Start;t<end;t++)
        {
            bool moving=t<until;
            bool leaving=w.Back>=0 && t>=w.Back && (w.Lift<0 || t<w.Lift);
            bool withdrawing=t<peerUntil;
            if(w.PeerStop is int released)
            {
                if(t==released && (push!=null || !WithinWithdrawal(y,d.Facing,peer._walk.BackBits)) ||
                   t>=released && moving && Math.Abs(F(y))>=Screen)
                    throw new ArgumentException("Unverified release origin.");
            }
            else if(t==w.Stop && push==null)throw new ArgumentException("Stopped before screen contact.");
            int aa=moving?20:leaving?21:0,bb=withdrawing?21:0;
            var stride=moving?walk:leaving?away:_walk.StandMotion(0);
            if(aa==0 && vx!=0)
            {
                var body=_quietStand!.Execute(new(animA==0?ageA:0,animA,clockA-Duration(animA),vx,0,true,true,0));
                if(body.RequestedState!=null || body.After.Animation!=0)throw new ArgumentException("Invalid coast.");
                stride=_walk.StandMotion(body.After.VelocityX);
            }
            if(aa!=animA){animA=aa;ageA=clockA=0;}
            if(bb!=animB){animB=bb;ageB=clockB=0;}
            ageA++;
            ageB++;
            clockA=Next(this,animA,clockA);
            clockB=Next(peer,animB,clockB);
            x=World(x,f.Facing,stride.LocalDisplacementX);
            vx=stride.VelocityAfterX;
            if(withdrawing)y=ScreenX(World(y,d.Facing,withdraw.LocalDisplacementX));
            vy=withdrawing?withdraw.VelocityAfterX:peer._walkExitX!.Value;
            push=null;
            if(f.Facing==1?F(x)+SourceFront>F(y)-peer.SourceFront:
                F(y)+peer.SourceFront>F(x)-SourceFront)
            {
                var actor=f with{PositionX=x,State=aa==0?0:20,Animation=aa,AirTime=clockA};
                var other=d with{PositionX=y,State=bb==0?0:20,Animation=bb,AirTime=clockB};
                var policy=t<peerUntil?w with{PeerStop=null}:w;
                push=f.Facing==1?ResolvePush(this,peer,ref actor,ref other,policy):
                    ResolvePush(peer,this,ref other,ref actor,policy);
                x=actor.PositionX;
                y=other.PositionX;
            }
            if(t==w.Stop && w.PeerStop!=null)RequireWallStop(y,push);
        }
        if(sequence.Push!=push || !selectedAgain && d.PositionX!=y)
            throw new ArgumentException("Invalid constrained displacement.");
        if(!selectedAgain)
        {
            if(f.PositionX!=x || f.VelocityX!=vx || d.VelocityX!=vy || f.Time!=ageA || d.Time!=ageB ||
               f.State!=(animA==0?0:20) || d.State!=(animB==0?0:20) ||
               f.PreviousState!=(animA==0?20:0) || d.PreviousState!=(animB==0?20:0) ||
               f.Animation!=animA || d.Animation!=animB || f.AirTime!=clockA || d.AirTime!=clockB)
                throw new ArgumentException("Screen motion or AIR drift.");
            return;
        }
        if(later.Count>0 && Math.Abs(F(y))>=Screen)
            throw new ArgumentException("Continuation requires a mid-hit wall arrival.");
        int idleB=Next(peer,0,clockB);
        int receipt=1;
        while(true)
        {
            if(selected.Attacker!=Seat(f) || selected.AttackerX!=x || selected.DefenderX!=y ||
               selected.IdleAirTime!=idleB || selected.Motion?.Time!=ageA || selected.Motion.VelocityX!=vx)
                throw new ArgumentException("Unverified wall selection.");
            var profile=AtDistance((F(y)-F(x))*f.Facing,peer);
            var receiver=profile.HasQuietNear?peer._closeVariant!:peer._standard!;
            if(Screen-F(y)*f.Facing>profile._slideRoom)
                throw new ArgumentException("Unproved slide room for this attack.");
            // A missed first wall selection consumes no receipt. The new
            // walk validates its own origin and any subsequent recoil.
            if(sequence.WhiffWalk!=null)
            {
                if(selected.Motion.Forward!=until-1 || later.Count>1 || w.PeerStop==null ||
                   selected.Motion.Back!=a.LastBackFrame || Math.Abs(F(y))>=Screen)
                    throw new ArgumentException("Unlinked wall miss.");
                return;
            }
            var hit=receipt<d.Session.Count?d.Session[receipt]:receipt==d.Session.Count?d.Hit:null;
            if(hit==null)
            {
                if(later.Count!=0)throw new ArgumentException("Unpaid wall continuation.");
                break;
            }
            if(hit.Origin is not {} h || h.AttackerX!=x || h.ReceiverX!=y ||
               hit.Boundary.Frame<selected.Frame || !profile.WallHit(hit))
                throw new ArgumentException("Unverified wall impact.");
            x=profile.RecoilX(hit,receiver,out y);
            receipt++;
            if(!later.TryPop(out var next))break;
            bool cut=HasInterruptReaction && !hit.Clock.Reaction.TerminalRequested && receipt<=d.Session.Count;
            int returned=hit.Boundary.Frame+(cut?0:1)+hit.Clock.ActiveTicks;
            if(!hit.Paid || next.Frame-selected.Frame<=1 || Math.Abs(F(y))!=Screen)
                throw new ArgumentException("Unrecovered wall continuation.");
            if(next.RecoveringFrom is int priorImpact)
            {
                var nextProfile=AtDistance((F(y)-F(x))*f.Facing,peer);
                if(!HasRecoveryOverlap || priorImpact!=hit.Boundary.Frame ||
                   next.Frame>returned || !nextProfile.AllowsOverlapAge(returned-next.Frame) ||
                   cut && returned!=next.Frame+nextProfile.FirstStrike().Tick ||
                   !cut && !hit.Clock.Reaction.TerminalRequested && (returned!=now || d.Hit!=hit ||
                        f.Attack?.EntryFrame!=next.Frame || f.Time!=now-next.Frame))
                    throw new ArgumentException("Invalid pre-return wall startup.");
                idleB=0;
            }
            else
            {
                if(!hit.Clock.Reaction.TerminalRequested || next.Frame<=returned)
                    throw new ArgumentException("Expected a completed wall return.");
                idleB=IdleClock(peer,next.Frame-returned+1);
            }
            ageA=next.Frame-selected.Frame-profile.Duration(selected.State)-h.InitialFreeze;
            vx=0;
            selected=next;
        }
        if(f.PositionX!=x || d.PositionX!=y || receipt!=d.Session.Count+(d.Hit==null?0:1))
            throw new ArgumentException("Wall recoil origin drift.");
    }
}
