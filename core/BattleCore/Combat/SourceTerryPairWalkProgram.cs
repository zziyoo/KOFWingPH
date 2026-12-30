namespace NewKOF.BattleCore.Combat;

// Scoped bridge through the actual original opening movement and push host.
// The initial pair and explicit negative-state observations are external; all
// subsequent positive body, motion, AIR and facing are source computed.
public sealed record SourceTerryPairWalkInput(SourceCrouchOpeningInput Jumper,SourceCrouchOpeningInput Peer);
public sealed record SourceTerryPairWalkCursor(SourceTerryJumpPose InitialJump,SourceTerryJumpPose InitialPeer,
    SourceCrouchOpeningCursor Motion,int JumpPrevious,int PeerPrevious,int Elapsed);
public sealed record SourceTerryPairWalkActorStep(SourceTerryJumpPose Command,SourceTerryJumpPose Prepared,SourceTerryJumpPrepBody[] Bodies,
    SourceTerryJumpPose Action,SourceTerryJumpPose PostCollision,SourceTerryJumpPose End,SourceCrouchPeerCursor Prior,
    SourceCrouchPeerStep Motion,SourceCrouchPeerCursor Committed,SourceCrouchGeometryRect[] Hurt);
public sealed record SourceTerryPairWalkStep(SourceTerryPairWalkActorStep Jump,SourceTerryPairWalkActorStep Peer,float PushOverlap,SourceTerryPairWalkCursor? Next);

public sealed class SourceTerryPairWalkProgram
{
    readonly SourceCrouchOpeningMotionHost _host;
    readonly SourceCrouchPeerApproach _clock;
    SourceTerryPairWalkProgram(SourceCrouchOpeningMotionHost host,SourceCrouchPeerApproach clock)=>(_host,_clock)=(host,clock);
    public static SourceTerryPairWalkProgram Parse(byte[] opening)=>new(SourceCrouchOpeningMotionHost.Parse(opening),SourceCrouchPeerApproach.ParsePaidReturn(opening));
    static void Need(bool b,string why){if(!b)throw new ArgumentException(why);}
    static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    static void Initial(SourceTerryJumpPose p)
    {
        Need(p.State==0&&p.Previous==192&&p.Time==6&&p.Animation==0&&p.AnimTime==-42&&p.Facing is -1 or 1&&p.Control&&
            p.Type=="S"&&p.Physics=="S"&&p.Move=="I"&&p.X==-40*p.Facing&&Bits(p.Y)==0&&Bits(p.Vx)==0&&Bits(p.Vy)==0&&p.Life>0&&p.Power>=0,
            "Unproved F308 standing frontier");
    }
    SourceCrouchPeerCursor Admit(SourceTerryJumpPose p)
    {
        Initial(p);
        // Committed original finite standing AIR time six has just displayed
        // the first six-tick element, and the next draw is source-computed.
        var c=new SourceCrouchPeerCursor(p.State,p.Time,p.Animation,6,0,p.Facing,p.Type,p.Physics,p.Control,false,false,p.X,p.Y,p.Vx,p.Vy);
        Need(_clock.ReturnAnimTime(c)==p.AnimTime,"Unproved initial AIR clock");
        return c;
    }
    public SourceTerryPairWalkCursor Begin(SourceTerryJumpPose jump,SourceTerryJumpPose peer)
    {
        var j=Admit(jump);var p=Admit(peer);Need(j.Facing==-p.Facing,"Unproved opening pair mirrors");
        var motion=jump.Facing==1?_host.Begin(308,j,p):_host.Begin(308,p,j);
        return new(jump,peer,motion,jump.Previous,peer.Previous,0);
    }
    static SourceTerryPairWalkInput BoundedInput(SourceTerryJumpPose initial,int elapsed)
        =>new(new(elapsed<19?(initial.Facing==1?8:4):0,-1,0,0,6,2),new(0,0,0,0,6,2));
    static SourceCrouchOpeningFacts SeatFacts(SourceTerryJumpPose j,SourceTerryPairWalkInput f)
        =>j.Facing==1?new(f.Jumper,f.Peer):new(f.Peer,f.Jumper);
    static (SourceCrouchPeerCursor Jump,SourceCrouchPeerCursor Peer) Seats(SourceTerryJumpPose j,SourceCrouchOpeningCursor c)
        =>j.Facing==1?(c.Seat0,c.Seat1):(c.Seat1,c.Seat0);
    static (SourceCrouchPeerStep Jump,SourceCrouchPeerStep Peer) Seats(SourceTerryJumpPose j,SourceCrouchOpeningStep c)
        =>j.Facing==1?(c.Seat0,c.Seat1):(c.Seat1,c.Seat0);
    static int Previous(SourceCrouchPeerCursor prior,SourceCrouchPeerStep step,int previous)
    {
        int current=prior.State;
        foreach(var b in step.Bodies){
            if(b.Before.State!=current){previous=current;current=b.Before.State;}
        }
        Need(current==step.Next.State,"Unproved body-state carry");
        return previous;
    }
    void Validate(SourceTerryPairWalkCursor c,SourceTerryPairWalkInput input)
    {
        Need(c.Elapsed is >=0 and <33&&input==BoundedInput(c.InitialJump,c.Elapsed),"Unproved native forward/release or external bank");
        // This narrow observed held/release route admits a single prior
        // physical/bank prefix. Re-evaluate that prefix through the actual
        // Q220 host to reject a forged serialized pair without any future
        // native pose or collision input.
        var replay=Begin(c.InitialJump,c.InitialPeer);var motion=replay.Motion;
        int jp=replay.JumpPrevious,pp=replay.PeerPrevious;
        for(int i=0;i<c.Elapsed;i++){
            var prior=Seats(c.InitialJump,motion);var step=_host.Step(motion,SeatFacts(c.InitialJump,BoundedInput(c.InitialJump,i)));
            var s=Seats(c.InitialJump,step);jp=Previous(prior.Jump,s.Jump,jp);pp=Previous(prior.Peer,s.Peer,pp);motion=step.Next;
        }
        Need(motion==c.Motion&&jp==c.JumpPrevious&&pp==c.PeerPrevious,"Corrupt restored opening pair, clock, or previous state");
    }
    SourceTerryJumpPose Pose(SourceTerryJumpPose original,SourceCrouchPeerCursor c,int previous)
        =>original with{State=c.State,Previous=previous,Time=c.Time,Animation=c.Anim,AnimTime=_clock.ReturnAnimTime(c),
            Facing=c.Facing,Control=c.Control,Type=c.Type,Physics=c.Physics,Move="I",X=c.X,Y=c.Y,Vx=c.Vx,Vy=c.Vy};
    SourceTerryPairWalkActorStep Actor(SourceTerryJumpPose initial,SourceCrouchPeerCursor prior,SourceCrouchPeerStep step,SourceCrouchPeerCursor committed,int previous)
    {
        var command=Pose(initial,prior,previous);var prepared=command;
        Need(step.Bodies.Length==1,"Unproved walking/standing body nesting");
        int state=step.Bodies[0].Before.State;
        if(state!=prior.State){
            Need((prior.State,state) is (0,20) or (20,0),"Unproved original walk state transfer");
            previous=prior.State;prepared=command with{State=state,Previous=previous,Time=0};
        }
        var body=new SourceTerryJumpPrepBody(Pose(initial,step.Bodies[0].Before,previous),step.Bodies[0].Sites);
        Need(body.Before==prepared,"Unproved header changed prior walk/standing state");
        var action=Pose(initial,step.Collision,previous);
        var post=Pose(initial,step.Collision with{X=committed.X},previous);
        var end=Pose(initial,committed,previous);
        return new(command,prepared,[body],action,post,end,prior,step,committed,_host.Hurt(step.Collision));
    }
    public SourceTerryPairWalkStep Step(SourceTerryPairWalkCursor c,SourceTerryPairWalkInput input)
    {
        Validate(c,input);var prior=Seats(c.InitialJump,c.Motion);
        var result=_host.Step(c.Motion,SeatFacts(c.InitialJump,input));
        var s=Seats(c.InitialJump,result);var end=Seats(c.InitialJump,result.Next);
        var jump=Actor(c.InitialJump,prior.Jump,s.Jump,end.Jump,c.JumpPrevious);
        var peer=Actor(c.InitialPeer,prior.Peer,s.Peer,end.Peer,c.PeerPrevious);
        var next=c.Elapsed==32?null:new SourceTerryPairWalkCursor(c.InitialJump,c.InitialPeer,result.Next,jump.End.Previous,peer.End.Previous,c.Elapsed+1);
        return new(jump,peer,result.PushOverlap,next);
    }
}
