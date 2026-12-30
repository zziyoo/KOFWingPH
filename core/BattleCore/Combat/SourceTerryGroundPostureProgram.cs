using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

// Actual ground posture prefix: forward/neutral roots use the existing
// source opening host, then the authored crouch/hold/rise host and the
// authenticated neutral body own the rest. No route label or future pose.
public sealed record SourceTerryGroundPostureInput(SourceCrouchOpeningInput Actor,SourceCrouchOpeningInput Peer);
public sealed record SourceTerryGroundPostureCursor(SourceTerryJumpPose InitialActor,SourceTerryJumpPose InitialPeer,SourceTerryJumpPose Actor,SourceTerryJumpPose Peer,
    SourceCrouchOpeningCursor? Opening,int Elapsed,SourceTerryGroundPostureInput[] History);
public sealed record SourceTerryGroundPostureActorStep(SourceTerryJumpPose Command,SourceTerryJumpPose Prepared,SourceTerryJumpPrepBody[] Bodies,
    SourceTerryJumpPose Action,SourceTerryJumpPose PostCollision,SourceTerryJumpPose End,SourceCrouchGeometryRect[]? Hurt);
public sealed record SourceTerryGroundPostureStep(SourceTerryGroundPostureActorStep Actor,SourceTerryGroundPostureActorStep Peer,float PushOverlap,SourceTerryGroundPostureCursor? Next);
public sealed class SourceTerryGroundPostureProgram
{
    readonly SourceCrouchOpeningMotionHost _opening;
    readonly SourceCrouchPeerApproach _clock;
    readonly SourceAuthoredPostureBodyProgram _body;
    readonly SourceAuthoredPostureHost _posture;
    readonly SourceTerryNeutralBodyProgram _neutral;
    readonly int _duration;
    readonly float _front;
    SourceTerryGroundPostureProgram(SourceCrouchOpeningMotionHost opening,SourceCrouchPeerApproach clock,SourceAuthoredPostureBodyProgram body,
        SourceTerryNeutralBodyProgram neutral,int duration,float front)=>(_opening,_clock,_body,_posture,_neutral,_duration,_front)=(opening,clock,body,new(body),neutral,duration,front);
    static void Need(bool b,string why){if(!b)throw new ArgumentException(why);}
    static uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
    static bool Exact(SourceTerryJumpPose a,SourceTerryJumpPose b)=>a==b&&Bits(a.X)==Bits(b.X)&&Bits(a.Y)==Bits(b.Y)&&Bits(a.Vx)==Bits(b.Vx)&&Bits(a.Vy)==Bits(b.Vy);
    static SourceAuthoredPostureFrame Frame(SourceTerryJumpPose p)=>new(p.State,p.Time,p.Type,p.Physics,p.Animation,p.AnimTime,p.Control,0,Bits(p.Vx));
    static SourceTerryJumpPose Apply(SourceTerryJumpPose p,SourceAuthoredPostureFrame f)
        =>p with{State=f.State,Time=f.Time,Animation=f.Animation,AnimTime=f.AnimTime,Type=f.StateType,Physics=f.Physics,Control=f.Control,Vx=BitConverter.UInt32BitsToSingle(f.VelocityX)};
    public static SourceTerryGroundPostureProgram Parse(byte[] flight,byte[] push,byte[] opening,byte[] idle,byte[] posture)
    {
        _=SourceTerryForwardFlightProgram.Parse(flight,push,opening);_=SourceTerryLandingProgram.Parse(flight,idle);
        using var i=JsonDocument.Parse(idle);using var p=JsonDocument.Parse(push);
        int duration=i.RootElement.GetProperty("actions").GetProperty("0").GetProperty("times").EnumerateArray().Sum(t=>t.GetInt32());
        float front=p.RootElement.GetProperty("constants").GetProperty("ground.front")[0].GetSingle();
        var rows=i.RootElement.GetProperty("rows").EnumerateArray().Select(r=>r.Clone()).ToArray();
        Need(float.IsFinite(front)&&front>0&&duration>0,"Unproved ground geometry/AIR");
        return new(SourceCrouchOpeningMotionHost.Parse(opening),SourceCrouchPeerApproach.ParsePaidReturn(opening),
            SourceAuthoredPostureBodyProgram.Parse(posture),new(rows,duration),duration,front);
    }
    SourceCrouchPeerCursor Admit(SourceTerryJumpPose p)
    {
        Need(p.State==0&&p.Previous==192&&p.Time==6&&p.Animation==0&&p.AnimTime==6-_duration&&p.Facing is -1 or 1&&p.Control&&
            p.Type=="S"&&p.Physics=="S"&&p.Move=="I"&&p.X==-40*p.Facing&&Bits(p.Y)==0&&Bits(p.Vx)==0&&Bits(p.Vy)==0&&p.Life>0&&p.Power>=0,
            "Unproved F308 original neutral frontier");
        return new(p.State,p.Time,p.Animation,6,0,p.Facing,p.Type,p.Physics,p.Control,false,false,p.X,p.Y,p.Vx,p.Vy);
    }
    public SourceTerryGroundPostureCursor Begin(SourceTerryJumpPose actor,SourceTerryJumpPose peer)
    {
        var a=Admit(actor);var p=Admit(peer);Need(a.Facing==-p.Facing,"Unproved grounded mirrors");
        return new(actor,peer,actor,peer,actor.Facing==1?_opening.Begin(308,a,p):_opening.Begin(308,p,a),0,[]);
    }
    static bool Bank(SourceCrouchOpeningInput i)=>i.Var59 is -1 or 0&&i.Var55==0&&i.Var10==0&&i.Var57==6&&i.RoundState==2;
    static void Input(SourceTerryGroundPostureCursor c,SourceTerryGroundPostureInput f)
    {
        int forward=c.InitialActor.Facing==1?8:4;
        Need(Bank(f.Actor)&&Bank(f.Peer)&&f.Peer.Physical==0&&(c.Opening!=null?(f.Actor.Physical==0||f.Actor.Physical==2||f.Actor.Physical==forward):
            (f.Actor.Physical==0||f.Actor.Physical==2&&c.Actor.State is 10 or 11)),"Unproved grounded physical/bank domain");
    }
    SourceTerryJumpPose Pose(SourceTerryJumpPose original,SourceCrouchPeerCursor c,int previous)
        =>original with{State=c.State,Previous=previous,Time=c.Time,Animation=c.Anim,AnimTime=_clock.ReturnAnimTime(c),Facing=c.Facing,
            Control=c.Control,Type=c.Type,Physics=c.Physics,Move="I",X=c.X,Y=c.Y,Vx=c.Vx,Vy=c.Vy};
    static SourceTerryGroundPostureActorStep ActorStep(SourceTerryJumpPose command,SourceTerryJumpPose prepared,SourceTerryJumpPrepBody[] bodies,
        SourceTerryJumpPose action,SourceTerryJumpPose post,SourceTerryJumpPose end,SourceCrouchGeometryRect[]? hurt=null)
        =>new(command,prepared,bodies,action,post,end,hurt);
    SourceTerryGroundPostureActorStep Leading(SourceTerryJumpPose command,SourceCrouchPeerStep s,SourceCrouchPeerCursor next)
    {
        Need(s.Bodies.Length==1,"Unproved opening nested state");int state=s.Bodies[0].Before.State;
        int prev=state==command.State?command.Previous:command.State;
        var prepared=state==command.State?command:command with{State=state,Previous=prev,Time=0,Vx=state==10?0f:command.Vx};
        var body=new SourceTerryJumpPrepBody(Pose(command,s.Bodies[0].Before,prev),s.Bodies[0].Sites);
        var action=Pose(command,s.Collision,prev);
        return ActorStep(command,prepared,[body],action,Pose(command,s.Collision with{X=next.X},prev),Pose(command,next,prev),_opening.Hurt(s.Collision));
    }
    SourceTerryGroundPostureStep Advance(SourceTerryGroundPostureCursor c,SourceTerryGroundPostureInput f,bool keepHistory)
    {
        Input(c,f);Need(c.Elapsed<182,"Unproved ground route length");
        SourceTerryGroundPostureActorStep actor,peer;float overlap;SourceCrouchOpeningCursor? opening=null;bool done=false;
        if(c.Opening!=null){
            var prior=c.Actor.Facing==1?c.Opening.Seat0:c.Opening.Seat1;
            var other=c.Actor.Facing==1?c.Opening.Seat1:c.Opening.Seat0;
            Need(Exact(c.Actor,Pose(c.Actor,prior,c.Actor.Previous))&&Exact(c.Peer,Pose(c.Peer,other,c.Peer.Previous)),"Unproved opening custody");
            var step=_opening.Step(c.Opening,c.Actor.Facing==1?new(f.Actor,f.Peer):new(f.Peer,f.Actor));
            var a=c.Actor.Facing==1?step.Seat0:step.Seat1;var p=c.Actor.Facing==1?step.Seat1:step.Seat0;
            actor=Leading(c.Actor,a,c.Actor.Facing==1?step.Next.Seat0:step.Next.Seat1);
            peer=Leading(c.Peer,p,c.Actor.Facing==1?step.Next.Seat1:step.Next.Seat0);
            overlap=step.PushOverlap;
            if(actor.End.State==10){
                var check=_posture.Begin(c.Actor.State,c.Actor.Control,0,Bits(c.Actor.Vx),c.Actor.Facing,true);
                Need(check.Frame==Frame(actor.End)&&!check.ReturnedToNeutral,"Opening and authored crouch disagree at entry");
            }else opening=step.Next;
        }else{
            var quiet=_neutral.Step(c.Peer,c.Actor,f.Peer.Var59,null);
            peer=ActorStep(c.Peer,c.Peer,[quiet.Body],quiet.Action,quiet.Action,quiet.End);
            var p=c.Actor;bool down=f.Actor.Physical==2;
            var prepared=!down&&p.State is 10 or 11?p with{State=12,Previous=p.State,Time=0}:p;
            var frame=prepared.State!=p.State?_body.Enter(12,p.Control,0,Bits(p.Vx)):Frame(p);
            var pose=Apply(prepared,frame);var r=_body.Evaluate(frame);
            var bodies=new List<SourceTerryJumpPrepBody>{new(pose,r.FiredSites.ToArray())};
            var host=_posture.Step(new(Frame(p),p.Facing,false),down,Bits(p.X),Bits(c.Peer.X));
            Need(host.Facing==p.Facing,"Unproved posture turn");
            if(r.TargetState==11){
                Need(pose.State==10,"Unproved crouch nested state");
                frame=_body.Enter(11,r.Frame.Control,r.Frame.SpritePriority,r.Frame.VelocityX);
                pose=Apply(pose with{Previous=10},frame);r=_body.Evaluate(frame);bodies.Add(new(pose,r.FiredSites.ToArray()));
            }
            SourceTerryJumpPose action,end;
            if(r.TargetState==0){
                Need(pose.State==12&&host.ReturnedToNeutral&&host.Frame==null,"Unproved actual rise release");
                var neutral=_neutral.Step(Apply(pose,r.Frame) with{State=0,Previous=12,Time=0},c.Peer,f.Actor.Var59,f.Actor.Var10);
                bodies.Add(neutral.Body);action=neutral.Action;end=neutral.End;done=true;
            }else{
                Need(r.TargetState==null&&!r.ChangeAnimation.HasValue&&!host.ReturnedToNeutral&&host.Frame!=null,"Unproved held posture end");
                var af=r.Frame with{Time=r.Frame.Time+1,VelocityX=r.Frame.Physics=="S"?0u:r.Frame.VelocityX};
                Need(host.Frame==af with{AnimTime=Math.Min(0,af.AnimTime+1)},"Posture source host clock disagreement");
                action=Apply(pose,af);end=Apply(action,host.Frame!);
            }
            overlap=Math.Max(0,2*_front-(peer.Action.X-action.X)*action.Facing);
            Need(overlap==0&&Bits(action.Vx)==0&&Bits(peer.Action.Vx)==0,"Unproved stationary posture collision");
            actor=ActorStep(p,prepared,bodies.ToArray(),action,action,end);
        }
        var history=keepHistory?c.History.Append(f).ToArray():Array.Empty<SourceTerryGroundPostureInput>();
        var next=done?null:new SourceTerryGroundPostureCursor(c.InitialActor,c.InitialPeer,actor.End,peer.End,opening,c.Elapsed+1,history);
        return new(actor,peer,overlap,next);
    }
    public SourceTerryGroundPostureStep Step(SourceTerryGroundPostureCursor c,SourceTerryGroundPostureInput f)
    {
        Input(c,f);
        Need(c.Elapsed>=0&&c.Elapsed<182&&c.History.Length==c.Elapsed,"Unproved ground history length");
        // Bounded evidence replay of only the physical/bank prefix already
        // carried in the cursor, never any native observation. Not live FPS
        // scheduling; this catches corrupt restored derived states.
        var replay=Begin(c.InitialActor,c.InitialPeer);
        foreach(var previous in c.History)replay=Advance(replay,previous,false).Next??throw new ArgumentException("Ground route already returned");
        Need(replay.Elapsed==c.Elapsed&&replay.Opening==c.Opening&&Exact(replay.Actor,c.Actor)&&Exact(replay.Peer,c.Peer),"Corrupt source ground cursor");
        return Advance(c,f,true);
    }
}
