using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

// Bounded composition of Q248 jump preparation and Q189 authored posture.
// The two committed initial frontiers and negative-state facts are external.
// Later peer clocks/positions, jump motion and absence of push are computed.
public sealed record SourceTerryPairPrepInput(int JumperPhysical,int PeerPhysical,bool Forward,bool Back,bool Up,bool Down,bool JumpCommand,bool Helper9Zero,int Human);
public sealed record SourceTerryPairPrepCursor(SourceTerryJumpPose InitialJump,SourceTerryJumpPose InitialPeer,SourceTerryJumpPose Peer,SourceTerryJumpPrepCursor? Prep,int Tick);
public sealed record SourceTerryPairPrepStep(SourceTerryJumpPose JumpCommand,SourceTerryJumpPose JumpPrepared,SourceTerryJumpPrepStep Jump,
    SourceTerryJumpPose PeerCommand,SourceTerryJumpPrepBody PeerBody,SourceTerryJumpPose PeerAction,SourceTerryJumpPose PeerEnd,
    float PushOverlap,SourceTerryPairPrepCursor? Next);

public sealed class SourceTerryPairPreparationProgram
{
    readonly SourceTerryForwardJumpPrepProgram _prep;
    readonly SourceAuthoredPostureBodyProgram _body;
    readonly SourceAuthoredPostureHost _host;
    readonly float _groundFront,_airFront;
    private SourceTerryPairPreparationProgram(SourceTerryForwardJumpPrepProgram prep,SourceAuthoredPostureBodyProgram body,float groundFront,float airFront)
        =>(_prep,_body,_host,_groundFront,_airFront)=(prep,body,new(body),groundFront,airFront);
    static void Need(bool b,string why){if(!b)throw new ArgumentException(why);}
    static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    static bool Finite(SourceTerryJumpPose p)=>new[]{p.X,p.Y,p.Vx,p.Vy}.All(float.IsFinite);
    static SourceAuthoredPostureFrame Frame(SourceTerryJumpPose p)=>new(p.State,p.Time,p.Type,p.Physics,p.Animation,p.AnimTime,p.Control,0,Bits(p.Vx));
    static SourceTerryJumpPose Apply(SourceTerryJumpPose p,SourceAuthoredPostureFrame f)
        =>p with{State=f.State,Time=f.Time,Animation=f.Animation,AnimTime=f.AnimTime,Type=f.StateType,Physics=f.Physics,Control=f.Control, Vx=BitConverter.UInt32BitsToSingle(f.VelocityX)};
    public static SourceTerryPairPreparationProgram Parse(byte[] prep,byte[] flight,byte[] push,byte[] opening,byte[] posture)
    {
        // Reuse the previous exact geometry fingerprint/size reconciliation.
        _=SourceTerryForwardFlightProgram.Parse(flight,push,opening);
        using var doc=JsonDocument.Parse(push);var c=doc.RootElement.GetProperty("constants");
        float gf=c.GetProperty("ground.front")[0].GetSingle(),af=c.GetProperty("air.front")[0].GetSingle();
        Need(float.IsFinite(gf)&&float.IsFinite(af)&&gf>0&&af>0,"Unproved paired preparation geometry");
        return new(SourceTerryForwardJumpPrepProgram.Parse(prep),SourceAuthoredPostureBodyProgram.Parse(posture),gf,af);
    }
    void Initial(SourceTerryJumpPose j,SourceTerryJumpPose p)
    {
        Need(Finite(j)&&Finite(p)&&j.State==0&&j.Previous==20&&j.Time==38&&j.Animation==0&&j.AnimTime==-10&&j.Type=="S"&&j.Physics=="S"&&j.Move=="I"&&j.Control&&
            j.Facing is -1 or 1&&Bits(j.Y)==0&&Bits(j.Vx)==0&&Bits(j.Vy)==0&&j.Life>0&&j.Power>=0&&MathF.Abs(j.X)<150,
            "Unproved F365 standing frontier");
        Need(p.State==11&&p.Previous==10&&p.Time==20&&p.Animation==11&&p.AnimTime==0&&p.Type=="C"&&p.Physics=="C"&&p.Move=="I"&&p.Control&&
            p.Facing==-j.Facing&&Bits(p.Y)==0&&Bits(p.Vx)==0&&Bits(p.Vy)==0&&p.Life>0&&p.Power>=0&&MathF.Abs(p.X)<150&&
            (p.X-j.X)*j.Facing==2*_groundFront,"Unproved F365 crouch/spacing frontier");
        _host.Validate(new(Frame(p),p.Facing,false));
    }
    public SourceTerryPairPrepCursor Begin(SourceTerryJumpPose jump,SourceTerryJumpPose peer)
    {
        Initial(jump,peer);return new(jump,peer,peer,null,0);
    }
    public SourceTerryPairPrepStep Step(SourceTerryPairPrepCursor c,SourceTerryPairPrepInput input)
    {
        Initial(c.InitialJump,c.InitialPeer);
        Need(c.Tick is >=0 and <6&&c.Peer==c.InitialPeer with{Time=c.InitialPeer.Time+c.Tick}&&
            (c.Tick==0)==(c.Prep==null),"Corrupt paired preparation carry");
        var j=c.Prep?.Pose??c.InitialJump;var p=c.Peer;
        if(c.Prep!=null)Need(j.Time==c.Tick&&c.Prep.OriginX==c.InitialJump.X&&j.Facing==c.InitialJump.Facing&&j.Life==c.InitialJump.Life&&j.Power==c.InitialJump.Power&&c.Prep.PeerX==p.X&&c.Prep.PeerFacing==p.Facing,"Corrupt jump preparation carry");
        int physicalForward=j.Facing==1?9:5;
        Need(input.PeerPhysical==2&&input.Human==-1&&input.Helper9Zero&&!input.JumpCommand&&!input.Back&&!input.Down&&
            input.JumperPhysical==(input.Forward?physicalForward:0)&&input.Up==input.Forward&&(c.Tick!=0||input.Forward),
            "Unproved physical paired preparation input");
        // Existing source command clock resolved the hold/tap names; the host
        // checks their agreement with the actual admitted physical level.
        var command=new SourceTerryJumpPrepInput(input.Forward,input.Back,input.Up,input.Down,input.JumpCommand,input.Helper9Zero,input.Human,p.X,p.Facing);
        var prep=c.Prep??_prep.Begin(j,command);var jump=_prep.Step(prep,command);
        // No turn is possible in this preparation domain (committed positions
        // retain their source facing/gap until the final launch update).
        var frame=Frame(p);var peerBody=_body.Evaluate(frame);
        Need(peerBody.TargetState==null&&!peerBody.ChangeAnimation.HasValue&&peerBody.FiredSites.Count==0,"Unproved held crouch body");
        var end=_host.Step(new(frame,p.Facing,false),true,Bits(p.X),Bits(j.X));
        Need(!end.ReturnedToNeutral&&end.Facing==p.Facing&&end.Frame!=null,"Unproved quiet peer posture");
        var action=Apply(p,peerBody.Frame with{Time=peerBody.Frame.Time+1});
        var peerEnd=Apply(p,end.Frame!);
        Need(peerEnd==action&&Bits(peerEnd.X)==Bits(p.X)&&Bits(peerEnd.Vx)==0,"Unproved stationary peer end");
        // The authored stationary peer and the preparation/first flight
        // update have facing front extents; if their intervals overlap, this
        // bounded no-push bridge is inapplicable. No native collision sample
        // is supplied to determine this overlap.
        float front=jump.Action.Type=="A"?_airFront:_groundFront;
        float gap=(action.X-jump.Action.X)*j.Facing;
        float overlap=Math.Max(0,front+_groundFront-gap);
        Need(float.IsFinite(gap)&&gap>0&&overlap==0,"Unproved preparation collision overlap");
        Need((jump.Next==null)==(c.Tick==5),"Unproved launch boundary");
        var next=jump.Next==null?null:new SourceTerryPairPrepCursor(c.InitialJump,c.InitialPeer,peerEnd,jump.Next,c.Tick+1);
        return new(j,prep.Pose,jump,p,new(p,peerBody.FiredSites.ToArray()),action,peerEnd,overlap,next);
    }
}
