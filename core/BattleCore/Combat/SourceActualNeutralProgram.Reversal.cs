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

    // An uninterrupted diagonal is not the cardinal B used by back_x.
    // No horizontal walk/brake receipt may be synthesized for this edge.
    internal bool GuardButton(SourceActualNeutralHostState host)=>
        HasReversal && HasQuietSource && host.Root.Attack==null &&
        host.PublicRound?.Cast?.Chain?.Sequence?.Launch?.Route is
            {Reversal:{Press:-1},DownGap:null,BackGap:null} r &&
        host.LastBackFrame==(r.Released<0?host.Frame:r.Released)-1 &&
        IsolatedPunch(host.Frame,host.LastForwardFrame,-1) &&
        (r.Guard is {Reaction.State:153,Hit:0 or -1} && r.Released<0 ||
         r.Pose is {State:140,Time:1,Control:true} && r.Reversal.Return==host.Frame-1);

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
            Route=Route with{Reversal=Route.Reversal! with{BodyDistance=distance}};
            return distance;
        }

        internal bool CanAnswer(SourceActualNeutralFrame f)=>Seat(f)==Defender && f.State==140 &&
            Route.Reversal is {Entry:-1} w && w.Press==frame && (_nested || w.Return==frame-1);

        private void PrepareReversal(SourceActualNeutralFrame d,HashSet<string> input)
        {
            if(Route.Reversal is not {} w)
            {
                if(frame==Data.Press+1 && !(_back && _down))
                    throw new ArgumentException("Expected low guard.");
                return;
            }
            bool x=input.Contains(target.AttackEdge);
            bool last=Route.Guard is {Reaction.State:153,Hit:-1};
            bool early=Route.Guard is {Reaction.State:153,Hit:0};
            if(x)
            {
                bool fresh=w.Press<0 && input.SetEquals([target.AttackEdge,target.AttackHold]);
                if(!fresh || !(last || early || w.Return==frame-1 && d.State==140))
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
            if(f.Attack!=null)return true;
            if(w.Press==frame)throw new ArgumentException("Source declined reversal.");
            f=next;
            return false;
        }

        internal void TrackReply(SourceActualNeutralFrame d)
        {
            if(Route.Reversal is not {} w || d.Attack==null)return;
            int start=d.Attack.EntryFrame;
            if(w.BodyDistance==null || w.Press!=start || start<w.Return || start>w.Return+1 || d.PreviousState!=140 ||
               d.State!=target.AttackState || d.Time!=frame-start+1 ||
               target.AtDistance(Math.Abs(F(Data.AttackerX)-F(d.PositionX)),actor)!=target)
                throw new ArgumentException("Unlinked guard answer.");
            Route=Route with{Pose=null,Reversal=w with{Entry=start,Origin=d.PositionX,
                PreviousControl=w.Return==frame,GotHit=false}};
        }

        private void ValidateStun(SourceGuardClockFrame hit,int last,int strike)
        {
            if(!target.HasReversal)return;
            var w=Route.Reversal;
            if(w==null || w.Origin!=null || w.BodyDistance!=null || w.Return!=-1 || w.Entry!=-1 || w.NestedReads!=0 ||
               w.PreviousControl!=(last==strike || hit.Reaction.Control) || w.GotHit!=(last!=strike) ||
               (w.Press<0 ? w.Press!=-1 || w.DirectReads!=0 || Route.Released!=-1 :
                  w.Press!=last || Route.Released!=last || hit.Hit!=-1 || w.DirectReads!=4) ||
               Route.Raised!=Route.Released || Route.DownGap!=null || Route.BackGap!=null)
                throw new ArgumentException("Invalid reversal flags in blockstun.");
        }

        private bool ValidateReversal(SourceActualNeutralFrame d,int leave,int last,uint x,int retired)
        {
            if(!target.HasReversal)return false;
            var w=Route.Reversal??throw new ArgumentException("Missing reversal flags.");
            bool waiting=w.Press==-1 && last==leave;
            bool early=w.Press==leave-1;
            bool nested=w.Press==leave;
            bool active=nested || w.Press==leave+1;
            if(w.Return!=leave || w.GotHit || w.PreviousControl!=(!active || nested && last==leave) ||
               !waiting && (!early && !active || w.Press>last) || w.Entry!=(active?w.Press:-1) ||
               w.DirectReads!=(waiting?0:early || nested?4:2) || w.NestedReads!=(nested?2:0) ||
               Route.Raised!=Route.Released || Route.Released!=(early?w.Press:leave) ||
               Route.DownGap!=null || Route.BackGap!=null || Route.Exit!=null)
                throw new ArgumentException("Invalid +1 command receipt.");
            if(w.Origin!=(active?x:null) || w.BodyDistance!=(active
                ?target.StandingDistance((F(Data.AttackerX)-F(x))*d.Facing,actor.SourceFront):null))
                throw new ArgumentException("Invalid guard reply distance.");
            if(!active)return false;
            if(Route.Pose!=null || w.Entry+target._standard!.FirstStrike().Tick<retired ||
               Route.End<0 && (last>=retired || d.PositionX!=x || d.Attack?.EntryFrame!=w.Entry))
                throw new ArgumentException("Invalid normal overlap with rise.");
            if(Route.End<0)target.Validate(d);
            return true;
        }
    }
}
