using System.Security.Cryptography;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasReversal=>_launch?.Low?.Reversal==true;

    // Opt in to the root-only +1 rule from the engine used by these products.
    // Other system rules, custom states, pauses and recursive RunState are not admitted.
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseGuardReversalSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system)
    {
        if(Convert.ToHexString(SHA256.HashData(system))!="50C1264C0CF5F4E0FB86860B5FEF9C3E60C614DE0004E7CDC701557D294D56A5")
            throw new ArgumentException("Different +1 rules.");
        var (a,b)=ParseGuardEdgeSession(pair,subject,peer,cast,recovery,session,commands,recast,
            close,release,launch,routes,exit,low);
        a._launch!.Low!.Reversal=true;
        return (a,b);
    }

    internal bool HasStandingReversal=>_launch?.Low?.StandingReversal==true;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseStandingReversalSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system)
    {
        var (a,b)=ParseGuardReversalSession(pair,subject,peer,cast,recovery,session,commands,recast,
            close,release,launch,routes,exit,low,system);
        a._launch!.Low!.StandingReversal=true;
        return (a,b);
    }

    // Back (optionally preceded by DB or restored beyond the tap window) cannot
    // complete the directional punch commands. No isolated Down or
    // unverified double tap is accepted and the prior Forward has expired.
    // No horizontal walk/brake receipt may be synthesized for this edge.
    internal bool GuardButton(SourceActualNeutralHostState host)=>
        HasReversal && HasQuietSource && host.Root.Attack==null &&
        host.PublicRound?.Cast?.Chain?.Sequence?.Launch?.Route is
            {Reversal:{Press:-1},DownGap:null} r && (r.BackGap==null || HasContactRelease) &&
        host.LastBackFrame==(r.Released<0?host.Frame:r.Released)-1 &&
        IsolatedPunch(host.Frame,host.LastForwardFrame,-1) &&
        (r.Guard is {Hit:0 or -1} hit && (HasStandingReversal?hit.Reaction.State==151:hit.Reaction.State==153 && r.Released<0) ||
         StandingSlot(r,host.Frame));

    private sealed partial class LaunchPass
    {
        private bool _nested;

        internal void ReadButton(int seat)
        {
            if(seat!=Defender || Data.Route?.Reversal is not {} w || w.Press!=frame)return;
            Route=Route with{Reversal=_nested?w with{NestedReads=w.NestedReads+1}
                :w with{DirectReads=w.DirectReads+1}};
        }

        // Record the actual P2BodyDist read during command evaluation.
        // Both roots use their own pinned front widths. The sample does
        // not choose which controller fires.
        internal int Distance(SourceActualNeutralFrame f,SourceActualNeutralFrame enemy)
        {
            int distance=target.StandingDistance((F(enemy.PositionX)-F(f.PositionX))*f.Facing,actor.SourceFront);
            var w=Route.Reversal!;
            Route=Route with{Reversal=LockedRead(f)?w with{LockedDistance=distance}:w with{BodyDistance=distance}};
            return distance;
        }

        // StateType S reaches the range test even when Ctrl is false.
        // The regular -1 read must not authorize the later ChangeState.
        internal bool LockedRead(SourceActualNeutralFrame f)=>target.HasStandingReversal &&
            Seat(f)==Defender && f.State==151 && Route.Reversal?.Press==frame && !_nested;

        private void CheckLockedDistance(uint x,int facing)
        {
            if(Route.Reversal!.LockedDistance!=target.StandingDistance((F(Data.AttackerX)-F(x))*facing,actor.SourceFront))
                throw new ArgumentException("Incorrect pre-slide distance.");
        }

        internal bool CanAnswer(SourceActualNeutralFrame f)=>Seat(f)==Defender && f.State==140 &&
            Route.Reversal is {Entry:-1} w && w.Press==frame && (_nested || target.StandingSlot(Route,frame));

        private void PrepareReversal(SourceActualNeutralFrame d,HashSet<string> input)
        {
            if(Route.Reversal is not {} w)
            {
                if(frame==Data.Press+1 && !(_back && (_down || target.HasStandingReversal)))
                    throw new ArgumentException("Expected guard.");
                return;
            }
            bool x=input.Contains(target.AttackEdge);
            int slide=target.HasStandingReversal?151:153;
            bool last=Route.Guard is {Hit:-1} g && g.Reaction.State==slide;
            bool early=Route.Guard is {Hit:0} h && h.Reaction.State==slide;
            if(target.HasStandingReversal)
            {
                // Down must be up when the shake clock expires. Back
                // may end independently up to and including the X edge.
                if(_down && (!Route.Low || Route.Raised>=0 || !_back || Route.Guard is not {Shake:>0}) ||
                   _back && (Route.Released>=0 && !CanRetake() || w.Return>=0 || w.Press>=0) ||
                   !x && w.Return>=0 && w.Press<0)
                    throw new ArgumentException("Unverified standing guard edge.");
                if(!x)return;
            }
            if(x)
            {
                bool fresh=w.Press<0 && input.SetEquals([target.AttackEdge,target.AttackHold]);
                if(!fresh || !(last || early || target.StandingSlot(Route,frame) && d.State==140))
                    throw new ArgumentException("Outside verified reversal input window.");
                Route=Route with{Reversal=w with{Press=frame}};
                return;
            }
            // Either keep DB until the return, or release both directions
            // together. After one press no further action overlaps the rise.
            bool hold=w.Return<0 && !last;
            if(_down!=hold || _back!=hold || w.Return>=0 && w.Press<0)
                throw new ArgumentException("Unverified guard release or missing reply.");
        }

        // ReceiveGuard normally returns the *next* action's cursor. Expose
        // the pre-advance guard state to +1, without running another motion
        // or another -3/-2. No command is buffered from a previous action.
        internal bool Reenter(ref SourceActualNeutralFrame f,Action<int> run)
        {
            if(Seat(f)!=Defender || Data.Route?.Reversal is not {} w)return false;
            if(ReplyEdge && AirHit?.Pose is {State:5040,Time:0,Control:true})
            {
                // The first controlled action reaches system +1 before
                // physics. The queued ChangeState must run its body here.
                run(-1);
                if(AirHit.Reply==null)throw new ArgumentException("No nested aerial transfer.");
                Fly(ref f);
                return false;
            }
            if(lib.Choices!=null && AirHit?.Pose is {State:5040,Time:1,Control:true})
            {
                // +1 rechecks -1 on the first controlled aerial action.
                // Only direction or neutral can arrive here, never an air attack.
                var output=f;
                f=f with{Time=0,AirTime=0};
                run(-1);
                if(f.State!=5040 || f.Attack!=null)throw new ArgumentException("Unlinked aerial reply.");
                f=output;
                return false;
            }
            if(Route.Guard is {} hit)
            {
                Route=Route with{Reversal=w with{PreviousControl=hit.Reaction.Control,GotHit=Hurt(f)}};
                return false;
            }
            if(w.Return>=0)return false;
            if(Route.Pose is not {State:140,Posture:"S",Time:1,Control:true} ||
               f.PreviousState!=130 || Move(f)!="I" || w.PreviousControl || !w.GotHit || _nested)
                throw new ArgumentException("Unproved +1 guard return.");
            var next=f;
            f=f with{Time=f.Time-1,AirTime=f.AirTime-1};
            _nested=true;
            run(-1);
            _nested=false;
            // RunState queues ChangeState under minus=-4. The +1 maps
            // still see the outgoing idle control before stateChange2.
            Route=Route with{Reversal=Route.Reversal! with{Return=frame,PreviousControl=true,GotHit=false}};
            if(f.Attack!=null || Route.Dash!=null)return true;
            if(w.Press==frame)throw new ArgumentException("Source declined reversal.");
            f=next;
            return false;
        }

        internal void TrackReply(SourceActualNeutralFrame d)
        {
            if(_doubleBack && Route.Dash==null)throw new ArgumentException("Source declined BB.");
            if(Route.Dash!=null)
            {
                var flags=Route.Reversal!;
                Route=Route with{Reversal=flags with{PreviousControl=flags.Return==frame || d.State==0}};
                return;
            }
            if(Route.Reversal is not {} w || d.Attack==null)return;
            int start=d.Attack.EntryFrame;
            if(w.BodyDistance==null || w.Press!=start || start!=w.Return && !target.ControlWindow(Route,w.Return).Includes(start) || d.PreviousState!=140 ||
               d.State!=target.AttackState || d.Time!=frame-start+1 ||
               target.AtDistance(Math.Abs(F(Data.AttackerX)-F(d.PositionX)),actor)!=target)
                throw new ArgumentException("Unlinked guard answer.");
            Route=Route with{Pose=null,Reversal=w with{Entry=start,Origin=d.PositionX,
                PreviousControl=w.Return==frame,GotHit=false}};
        }

        private bool StandingKeys(SourceGuardReversal w,bool locked,bool afterShake)=>
            (Route.Low ? Route.Raised>=0 || !afterShake && Route.Released<0 : Route.Raised==-1) &&
            (Route.Released<0 || Route.Raised<=Route.Released) &&
            (w.Press<0 || Route.Released>=0 && Route.Released<=w.Press) &&
            (w.LockedDistance!=null)==locked;

        private void ValidateStun(SourceGuardClockFrame hit,int last,int strike)
        {
            if(!target.HasReversal)return;
            var w=Route.Reversal;
            if(w==null || w.Origin!=null || w.BodyDistance!=null || w.Return!=-1 || w.Entry!=-1 || w.NestedReads!=0 ||
               w.PreviousControl!=(last==strike || hit.Reaction.Control) || w.GotHit!=(last!=strike) ||
               (w.Press<0 ? w.Press!=-1 || w.DirectReads!=0 :
                  w.Press!=last || hit.Hit!=-1 || w.DirectReads!=4) ||
               (target.HasStandingReversal
                   ? !StandingKeys(w,w.Press>=0,hit.Reaction.State==151) || hit.Reaction.State==153
                   : Route.Raised!=Route.Released || Route.Released!=w.Press || w.LockedDistance!=null) ||
               Route.DownGap!=null || Route.BackGap!=null && !target.HasContactRelease)
                throw new ArgumentException("Invalid reversal flags in blockstun.");
        }

        private bool ValidateReversal(SourceActualNeutralFrame d,int leave,int last,uint x,int retired)
        {
            if(!target.HasReversal)return false;
            var w=Route.Reversal??throw new ArgumentException("Missing reversal flags.");
            if(target.HasGuardWalk && Route.BackClock!=null && w.Press==-1 && last>leave ||
               Route.Dash!=null)
            {
                ValidateGuardExit(w,leave,last);
                return false;
            }
            bool waiting=w.Press==-1 && last==leave;
            bool early=w.Press==leave-1;
            bool nested=w.Press==leave;
            bool active=nested || target.ControlWindow(Route,leave).Includes(w.Press);
            if(w.Return!=leave || w.GotHit || w.PreviousControl!=(!active || nested && last==leave) ||
               !waiting && (!early && !active || w.Press>last) || w.Entry!=(active?w.Press:-1) ||
               w.DirectReads!=(waiting?0:early || nested?4:2) || w.NestedReads!=(nested?2:0) ||
               (target.HasStandingReversal ? !StandingKeys(w,early || nested,true)
                   : Route.Raised!=Route.Released || Route.Released!=(early?w.Press:leave) || w.LockedDistance!=null) ||
               Route.DownGap!=null || Route.BackGap!=null && !target.HasContactRelease || Route.Exit!=null)
                throw new ArgumentException("Invalid +1 command receipt.");
            if(w.Origin!=(active?x:null) || w.BodyDistance!=(active
                ?target.StandingDistance((F(Data.AttackerX)-F(x))*d.Facing,actor.SourceFront):null))
                throw new ArgumentException("Invalid guard reply distance.");
            if(!active)return false;
            if(Route.Pose!=null || FirstWalk(leave,w.Entry)>=0 || w.Entry+target._standard!.FirstStrike().Tick<retired ||
               Route.End<0 && (last>=retired || d.PositionX!=x || d.Attack?.EntryFrame!=w.Entry))
                throw new ArgumentException("Invalid normal overlap with rise.");
            if(Route.End<0)target.Validate(d);
            return true;
        }
    }
}
