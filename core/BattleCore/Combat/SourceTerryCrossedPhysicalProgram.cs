using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public enum SourceTerryCrossedPhase { Walk,Crouch,Prepare,FlightAndLanding,Release }
public sealed record SourceTerryCrossedCursor(int PeerSeat,int InitialJumpFacing,SourceTerryCrossedPhase Phase,
    SourceTerryJumpPose Seat0,SourceTerryJumpPose Seat1,SourceTerryGroundDetectorCursor Detector,
    SourceTerryPairWalkCursor? Walk,SourceTerryPairCrouchCursor? Crouch,SourceTerryPairPrepCursor? Prep,
    SourceTerryCrossingCursor? Cross,SourceTerryPairReleaseCursor? Release);
public sealed record SourceTerryCrossedActor(SourceTerryJumpPose Prior,SourceTerryJumpPose Prepared,SourceTerryJumpPose Action,SourceTerryJumpPose End);
public sealed record SourceTerryCrossedStep(SourceTerryCrossedActor[] Seats,SourceTerryGroundDetectorSeat[] Detector,SourceTerryCrossedCursor? Next);

// Composes only the reviewed paired original walk, crouch, jump preparation,
// flight, landing and release lanes. Root command names and human latches
// originate in physical samples, not later observations. Other mode and
// negative-bank operands retain their explicit admitted quiet-domain values.
public sealed class SourceTerryCrossedPhysicalProgram
{
    readonly SourceTerryGroundDetector _detector;
    readonly SourceTerryPairWalkProgram _walk;
    readonly SourceTerryPairCrouchProgram _crouch;
    readonly SourceTerryPairPreparationProgram _prep;
    readonly SourceTerryCrossingPairProgram _cross;
    readonly SourceTerryPairReleaseProgram _release;
    SourceTerryCrossedPhysicalProgram(SourceTerryGroundDetector detector,SourceTerryPairWalkProgram walk,SourceTerryPairCrouchProgram crouch,
        SourceTerryPairPreparationProgram prep,SourceTerryCrossingPairProgram cross,SourceTerryPairReleaseProgram release)
        =>(_detector,_walk,_crouch,_prep,_cross,_release)=(detector,walk,crouch,prep,cross,release);
    static void Need(bool b,string why)=>SourceOrderedActorQueue.Require(b,why);
    static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    static bool Exact(SourceTerryJumpPose a,SourceTerryJumpPose b)=>a==b&&Bits(a.X)==Bits(b.X)&&Bits(a.Y)==Bits(b.Y)&&Bits(a.Vx)==Bits(b.Vx)&&Bits(a.Vy)==Bits(b.Vy);
    public static SourceTerryCrossedPhysicalProgram Parse(byte[] detector,byte[] command,byte[] body,byte[] physical,byte[] prep,byte[] flight,byte[] push,byte[] opening,byte[] idle,byte[] posture)
    {
        // The detector parser authenticates the full original helper/body
        // product as well as both physical command programs.
        var d=SourceTerryGroundDetector.Parse(detector,command,body,physical);
        ProveHelperNine(body);
        return new(d,SourceTerryPairWalkProgram.Parse(opening),SourceTerryPairCrouchProgram.Parse(flight,push,opening,idle,posture),
            SourceTerryPairPreparationProgram.Parse(prep,flight,push,opening,posture),SourceTerryCrossingPairProgram.Parse(flight,push,opening,idle,posture),
            SourceTerryPairReleaseProgram.Parse(flight,push,opening,idle,posture));
    }
    // Isolated zero invariant, not the whole command-helper implementation:
    // authenticated creator makes a normal helper with a zero-initialised bank;
    // only jump command can make slot 9 positive. In this lane it never occurs.
    static void ProveHelperNine(byte[] body)
    {
        using var d=JsonDocument.Parse(body);
        var root=d.RootElement;
        var creator=root.GetProperty("creators").EnumerateArray().Single(r=>r.GetProperty("site").GetInt32()==16);
        var cp=creator.GetProperty("params").EnumerateArray().ToDictionary(p=>p[0].GetString()!,p=>p[1].GetString()!);
        Need(cp["helpertype"]=="normal"&&cp["id"]=="99999"&&cp["stateno"]=="99999"&&cp["keyctrl"]=="1","Changed command helper creation");
        var h=root.GetProperty("bodies").EnumerateArray().Single(r=>r.GetProperty("state").GetInt32()==99999);
        var rows=h.GetProperty("rows").EnumerateArray().ToArray();
        var writers=rows.Where(r=>r.GetProperty("params").EnumerateArray().Any(p=>p[0].GetString()=="var(9)")).ToArray();
        Need(writers.Select(x=>x.GetProperty("site").GetInt32()).SequenceEqual(new[]{56,57})&&writers[0].GetProperty("kind").GetString()=="varset"&&writers[1].GetProperty("kind").GetString()=="varadd"&&
          writers[0].GetProperty("params")[0][1].GetString()=="3"&&writers[1].GetProperty("params")[0][1].GetString()=="-1","Changed helper slot 9 writers");
        // Product authentication pins the exact guards and creator topology,
        // including the !ishelper-only selfstate; this projection proves only
        // the zero invariant of the admitted live helper birth.
        Need(!rows.Any(r=>r.GetProperty("kind").GetString()=="destroyself"),"Unproved command helper lifetime");
    }
    public SourceTerryCrossedCursor Begin(int peerSeat,SourceTerryJumpPose seat0,SourceTerryJumpPose seat1)
    {
        Need(peerSeat is 0 or 1&&seat0.Facing==1&&seat1.Facing==-1,"Unproved crossed seat identity");
        var j=peerSeat==0?seat1:seat0;var p=peerSeat==0?seat0:seat1;
        var d=_detector.Begin();for(int i=0;i<309;i++){var s=_detector.Step(d,0,0,0);Need(s.Seats.All(x=>!x.Commands.Contains("jump")),"Unproved quiet helper history");d=s.Next;}
        return new(peerSeat,j.Facing,SourceTerryCrossedPhase.Walk,seat0,seat1,d,_walk.Begin(j,p),null,null,null,null);
    }
    public SourceTerryCrossedStep Step(SourceTerryCrossedCursor c,int keys0,int keys1)
    {
        Need(c.PeerSeat is 0 or 1&&c.InitialJumpFacing==(c.PeerSeat==0?-1:1)&&
             new object?[]{c.Walk,c.Crouch,c.Prep,c.Cross,c.Release}.Count(x=>x!=null)==1,"Corrupt crossed phase or seat");
        int p=c.PeerSeat,j=1-p;var prior=new[]{c.Seat0,c.Seat1};int[] keys=[keys0,keys1];
        var d=_detector.StepCrossed(c.Detector,keys0,keys1,prior[0].Facing,prior[1].Facing);
        Need(d.Seats.All(x=>!x.Commands.Contains("jump")),"Unproved nonzero command helper var9");
        // The actual mode host domain remains explicit. Q268 removes command
        // and human-latch observations; bank integration is independently gated.
        SourceCrouchOpeningInput Bank(int i)=>new(keys[i],d.Seats[i].Human,0,0,6,2);
        SourceTerryCrossedActor A(int i,SourceTerryJumpPose prep,SourceTerryJumpPose action,SourceTerryJumpPose end)=>new(prior[i],prep,action,end);
        SourceTerryCrossedActor jump,peer;SourceTerryCrossedCursor? next;
        switch(c.Phase){
            case SourceTerryCrossedPhase.Walk:
              Need(c.Walk!=null,"Missing walk phase");
              var w=_walk.Step(c.Walk!,new(Bank(j),Bank(p)));
              Need(Exact(prior[j],w.Jump.Command)&&Exact(prior[p],w.Peer.Command),"Corrupt walk pose carry");
              jump=A(j,w.Jump.Prepared,w.Jump.Action,w.Jump.End);peer=A(p,w.Peer.Prepared,w.Peer.Action,w.Peer.End);
              next=w.Next!=null?c with{Walk=w.Next}:c with{Phase=SourceTerryCrossedPhase.Crouch,Walk=null,Crouch=_crouch.Begin(jump.End,peer.End)};
              break;
            case SourceTerryCrossedPhase.Crouch:
              Need(c.Crouch!=null,"Missing crouch phase");
              var h=_crouch.Step(c.Crouch!,new(keys[j],keys[p],d.Seats[j].Human));
              Need(Exact(prior[j],h.JumpCommand)&&Exact(prior[p],h.PeerCommand)&&d.Seats[p].Human==-1,"Corrupt crouch carry");
              jump=A(j,h.JumpCommand,h.JumpAction,h.JumpEnd);peer=A(p,h.PeerPrepared,h.PeerAction,h.PeerEnd);
              next=h.Next!=null?c with{Crouch=h.Next}:c with{Phase=SourceTerryCrossedPhase.Prepare,Crouch=null,Prep=_prep.Begin(jump.End,peer.End)};
              break;
            case SourceTerryCrossedPhase.Prepare:
              Need(c.Prep!=null&&d.Seats[p].Human==-1,"Missing prep phase");
              var n=d.Seats[j].Commands;
              var q=_prep.Step(c.Prep!,new(keys[j],keys[p],n.Contains("holdfwd"),n.Contains("holdback"),n.Contains("holdup"),n.Contains("holddown"),n.Contains("jump"),true,d.Seats[j].Human));
              Need(Exact(prior[j],q.JumpCommand)&&Exact(prior[p],q.PeerCommand),"Corrupt preparation carry");
              jump=A(j,q.JumpPrepared,q.Jump.Action,q.Jump.End);peer=A(p,q.PeerCommand,q.PeerAction,q.PeerEnd);
              next=q.Next!=null?c with{Prep=q.Next}:c with{Phase=SourceTerryCrossedPhase.FlightAndLanding,Prep=null,Cross=_cross.Begin(q.Jump,q.PeerEnd)};
              break;
            case SourceTerryCrossedPhase.FlightAndLanding:
              Need(c.Cross!=null&&d.Seats[p].Human==-1&&Exact(c.Cross!.JumpPose,prior[j])&&Exact(c.Cross.Peer,prior[p]),"Corrupt crossing carry");
              var x=_cross.Step(c.Cross!,new(keys[j],keys[p],d.Seats[j].Human,c.Cross!.Landing?.Pose.Time==11?0:null));
              jump=A(j,prior[j],x.Landing?.Action??x.Flight!.Action!,x.JumpEnd);peer=A(p,x.PeerCommand,x.PeerAction,x.PeerEnd);
              next=x.Next!=null?c with{Cross=x.Next}:c with{Phase=SourceTerryCrossedPhase.Release,Cross=null,Release=_release.Begin(jump.End,peer.End)};
              break;
            case SourceTerryCrossedPhase.Release:
              Need(c.Release!=null,"Missing release phase");
              var y=_release.Step(c.Release!,new(keys[j],keys[p],d.Seats[j].Human,d.Seats[p].Human,prior[p].State==12&&prior[p].Time==4?0:null));
              Need(Exact(prior[j],y.JumpCommand)&&Exact(prior[p],y.PeerCommand),"Corrupt crossed release carry");
              jump=A(j,y.JumpCommand,y.JumpAction,y.JumpEnd);peer=A(p,y.PeerPrepared,y.PeerAction,y.PeerEnd);
              next=y.Next!=null?c with{Release=y.Next}:null;break;
            default:throw new ArgumentException("Foreign phase");
        }
        SourceTerryCrossedActor[] seats=j==0?[jump,peer]:[peer,jump];
        if(next!=null)next=next with{Seat0=seats[0].End,Seat1=seats[1].End,Detector=d.Next};
        return new(seats,d.Seats,next);
    }
}
