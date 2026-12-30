using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

// Composition of the previously bounded original Terry jump, landing,
// and owner-authored crouch host. Only one peer frontier is external. Later
// peer placement, turns and source positive body derive from committed X,
// both actors' local clocks, and held physical Down. Actual native samples are
// not inputs to this API; negative-state scheduler/root banks remain external.
public sealed record SourceTerryCrossingInput(int JumperPhysical,int PeerPhysical,int Human,int? IdleMode);
public sealed record SourceTerryCrossingCursor(SourceTerryFlightCursor? Flight,SourceTerryLandingCursor? Landing,
    SourceTerryJumpPose InitialPeer,SourceTerryJumpPose Peer,float PeerShift,int Tick)
{
    public SourceTerryJumpPose JumpPose=>Flight?.Pose??Landing?.Pose??throw new ArgumentException("Missing admitted jumper phase");
}
public sealed record SourceTerryCrossingStep(SourceTerryJumpPose PeerCommand,SourceTerryJumpPrepBody PeerBody,
    SourceTerryJumpPose PeerAction,SourceTerryJumpPose PeerPostCollision,SourceTerryJumpPose PeerEnd,
    int PeerDraw,bool Turned,float PushOverlap,SourceTerryFlightStep? Flight,SourceTerryLandingStep? Landing,
    SourceTerryJumpPose JumpEnd,SourceTerryCrossingCursor? Next);
public sealed class SourceTerryCrossingPairProgram
{
    readonly SourceTerryForwardFlightProgram _flight;
    readonly SourceTerryLandingProgram _landing;
    readonly SourceAuthoredPostureBodyProgram _body;
    readonly SourceAuthoredPostureHost _posture;
    private SourceTerryCrossingPairProgram(SourceTerryForwardFlightProgram flight,SourceTerryLandingProgram landing,SourceAuthoredPostureBodyProgram body)
        =>(_flight,_landing,_body,_posture)=(flight,landing,body,new SourceAuthoredPostureHost(body));
    public static SourceTerryCrossingPairProgram Parse(byte[] flight,byte[] push,byte[] openingGeometry,byte[] idle,byte[] posture)
        =>new(SourceTerryForwardFlightProgram.Parse(flight,push,openingGeometry),SourceTerryLandingProgram.Parse(flight,idle),SourceAuthoredPostureBodyProgram.Parse(posture));
    static void Need(bool b,string why){if(!b)throw new ArgumentException(why);}
    static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    static float F(uint x)=>BitConverter.UInt32BitsToSingle(x);
    static bool Finite(SourceTerryJumpPose p)=>new[]{p.X,p.Y,p.Vx,p.Vy}.All(float.IsFinite);
    static SourceAuthoredPostureFrame BodyFrame(SourceTerryJumpPose p)
        =>new(p.State,p.Time,p.Type,p.Physics,p.Animation,p.AnimTime,p.Control,0,Bits(p.Vx));
    static SourceTerryJumpPose Apply(SourceTerryJumpPose p,SourceAuthoredPostureFrame b,int facing)
        =>p with{State=b.State,Time=b.Time,Type=b.StateType,Physics=b.Physics,Animation=b.Animation,AnimTime=b.AnimTime,Control=b.Control,Facing=facing,Vx=F(b.VelocityX)};
    int Duration(int anim)=>_body.AnimationDurations(anim).Sum();
    int Draw(SourceTerryJumpPose p)
    {
        var durations=_body.AnimationDurations(p.Animation);int t=Duration(p.Animation)+p.AnimTime;
        Need(t>=0&&t<=Duration(p.Animation),"Unproved peer displayed AIR clock");
        for(int i=0;i<durations.Count;i++){if(t<durations[i])return i;t-=durations[i];}
        return durations.Count-1;
    }
    static void ValidateInitialPeer(SourceTerryJumpPose p)
    {
        Need(Finite(p)&&p.State==11&&p.Previous==10&&p.Time==26&&p.Animation==11&&p.AnimTime==0&&p.Facing is -1 or 1&&p.Control&&
            p.Type=="C"&&p.Physics=="C"&&p.Move=="I"&&Bits(p.Y)==0&&Bits(p.Vx)==0&&Bits(p.Vy)==0&&p.Life>0&&p.Power>=0&&MathF.Abs(p.X)<150,"Unproved initial crouching peer frontier");
    }
    public SourceTerryCrossingCursor Begin(SourceTerryJumpPrepStep launch,SourceTerryJumpPose initialPeer)
    {
        ValidateInitialPeer(initialPeer);
        var f=_flight.Begin(launch);
        Need(initialPeer.Facing==-f.Pose.Facing&&(initialPeer.X-f.Pose.X)*f.Pose.Facing==26.5f,"Unproved mirrored initial spacing");
        return new(f,null,initialPeer,initialPeer,0,0);
    }
    void Validate(SourceTerryCrossingCursor c,SourceTerryCrossingInput f)
    {
        ValidateInitialPeer(c.InitialPeer);
        Need((c.Flight==null)!=(c.Landing==null)&&c.Tick is >=0 and <48&&f.PeerPhysical==2&&f.Human==-1,"Unproved bounded pair phase or physical peer command");
        var p=c.Peer;var i=c.InitialPeer;
        Need(Finite(p)&&p.State==11&&p.Previous==10&&p.Time==i.Time+c.Tick&&p.Type=="C"&&p.Physics=="C"&&p.Move=="I"&&p.Control&&p.Facing is -1 or 1&&
            Bits(p.Y)==0&&Bits(p.Vy)==0&&p.Life==i.Life&&p.Power==i.Power&&Bits(p.Vx)==(p.Facing==i.Facing?0u:0x80000000u)&&
            MathF.Abs(p.X)<150&&float.IsFinite(c.PeerShift)&&MathF.Abs(c.PeerShift)<=20&&c.PeerShift*i.Facing<=0&&Bits(p.X)==Bits(i.X+c.PeerShift),"Corrupt peer clock, push carry, or unsupported motion");
        _posture.Validate(new(BodyFrame(p),p.Facing,false));
        if(c.Flight!=null){
            var l=c.Flight.Launch;
            Need(c.Flight.Pose.Time==c.Tick+1&&c.Flight.AccumulatedPush==-c.PeerShift&&f.IdleMode==null&&
                 i.Facing==-l.Facing&&(i.X-l.X)*l.Facing==26.5f,"Unproved pair flight carry");
        }else{
            var land=c.Landing!;var floor=land.Floor;
            // Q250 flight AIR time is one greater than the pre-body flight
            // clock. The floor tick is also landing time zero (then one).
            int flightUpdates=floor.AnimTime-1;
            float launchX=i.X-26.5f*floor.Facing;
            float expectedX=launchX+flightUpdates*floor.Vx*floor.Facing-c.PeerShift;
            Need(land.PeerX==p.X&&land.Pose.State==53&&land.Pose.Time>0&&i.Facing==-floor.Facing&&flightUpdates>0&&
                 c.Tick==flightUpdates+land.Pose.Time-1&&Bits(floor.X)==Bits(expectedX),"Unproved peer landing and initial-pair carry");
        }
    }
    public SourceTerryCrossingStep Step(SourceTerryCrossingCursor c,SourceTerryCrossingInput f)
    {
        Validate(c,f);var p=c.Peer;var jump=c.JumpPose;
        var prior=new SourceAuthoredPostureCursor(BodyFrame(p),p.Facing,false);
        // Native command-phase turn uses the previous committed pair, not
        // the other root's later action/collision position.
        bool turn=SourceFloat32.RelativeXBehind(Bits(p.X),Bits(jump.X),p.Facing);
        var command=prior.Frame!;int face=p.Facing;
        if(turn){
            Need(p.Facing==c.InitialPeer.Facing&&p.Animation==11,"Unproved second or mid-animation peer crossing");
            face=-face;
            command=command with{VelocityX=SourceFloat32.Negate(command.VelocityX),Animation=6,AnimTime=-Duration(6)};
        }
        var commandPose=Apply(p,command,face);
        var body=_body.Evaluate(command);
        Need(body.TargetState==null,"Unproved peer leaving crouching source body");
        var beforeCollision=body.Frame;
        if(body.ChangeAnimation.HasValue){
            Need(command.Animation==6&&body.ChangeAnimation==11,"Unproved peer animation transfer");
            beforeCollision=beforeCollision with{Animation=11,AnimTime=-Duration(11)};
        }
        var actionBody=beforeCollision with{Time=beforeCollision.Time+1};
        var peerAction=Apply(p,actionBody,face);
        var sourceEnd=_posture.Step(prior,true,Bits(p.X),Bits(jump.X));
        Need(sourceEnd.Frame!=null&&!sourceEnd.ReturnedToNeutral&&sourceEnd.Facing==face&&
            sourceEnd.Frame==actionBody with{AnimTime=Math.Min(0,actionBody.AnimTime+1)},"Previously verified posture host disagrees with pair body/clock");
        var peerBody=new SourceTerryJumpPrepBody(commandPose,body.FiredSites.ToArray());
        SourceTerryFlightStep? flight=null;SourceTerryLandingStep? landing=null;
        SourceTerryFlightCursor? nextFlight=null;SourceTerryLandingCursor? nextLanding=null;
        SourceTerryJumpPose peerPost=peerAction,jumpEnd;float overlap=0;
        if(c.Flight!=null){
            // Previous Y is strictly negative in the admitted flight domain.
            // Crossing zero necessarily means positive downward velocity, so
            // the existing Q250 floor check will dispatch before any push.
            bool floor=jump.Y+jump.Vy>=0&&jump.Vy>0;
            flight=_flight.Step(c.Flight,new(f.JumperPhysical,f.Human,floor?null:peerAction));
            if(floor){
                Need(flight.FloorEntry!=null,"Expected computed original floor");
                landing=_landing.Step(_landing.Begin(flight),new(f.JumperPhysical,f.Human,f.IdleMode,peerAction));
                nextLanding=landing.Next;jumpEnd=landing.End;
            }else{
                Need(flight.Next!=null&&flight.PeerPostCollision!=null&&flight.FloorEntry==null,"Unproved continued source flight");
                nextFlight=flight.Next;peerPost=flight.PeerPostCollision!;overlap=flight.PushOverlap;jumpEnd=nextFlight!.Pose;
            }
        }else{
            landing=_landing.Step(c.Landing!,new(f.JumperPhysical,f.Human,f.IdleMode,peerAction));
            nextLanding=landing.Next;jumpEnd=landing.End;
        }
        var peerEnd=Apply(peerPost,sourceEnd.Frame!,face);
        float shift=peerEnd.X-c.InitialPeer.X;
        SourceTerryCrossingCursor? next=null;
        if(nextFlight!=null||nextLanding!=null)next=new(nextFlight,nextLanding,c.InitialPeer,peerEnd,shift,c.Tick+1);
        else Need(landing!=null&&jumpEnd.State==0&&jumpEnd.Control,"Unproved bounded pair termination");
        return new(commandPose,peerBody,peerAction,peerPost,peerEnd,Draw(peerAction),turn,overlap,flight,landing,jumpEnd,next);
    }
}
