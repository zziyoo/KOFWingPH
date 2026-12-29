using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// Last aerial integration, before any automatic landing. A landing tick can
// execute a controller and still lose the hit boxes before collision.
public sealed record SourceAirReply(int Press,int Site,int Age,uint X,uint Y,uint Vx,uint Vy,
    SourceActualAttackFrame? Attack)
{
    internal bool Active=>Attack!=null;
}

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasAirReply=>_launch?.Reply!=null;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseAirReplySession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,byte[] reply)
    {
        var (d,a)=ParseClosePursuitSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices);
        if(Convert.ToHexString(SHA256.HashData(reply))!="800C89EE045E573883F07A2D55FB054F706B0ED6AD9E6B68BF88B93F87410045")
            throw new ArgumentException("Unknown aerial reply.");
        using var doc=JsonDocument.Parse(reply);
        var data=doc.RootElement;
        if(data.GetProperty("owner").GetProperty("archiveSha256").GetString()!=d._archiveSha256)
            throw new ArgumentException("Unbound aerial reply.");
        d._launch!.Reply=new(data);
        return (d,a);
    }

    private static bool ReplyWindow(SourcePursuit? p)=>p is {Drive:null,Hit:{Paid:true,Reply:null}} &&
        p.LivePose is {State:5030,Hit:<0} or {State:5040,Control:true};

    // Back alone cannot complete the X command requiring both directions.
    // Keep the full Forward and double-tap windows, and reject all chording.
    internal bool AirButton(SourceActualNeutralHostState h)=>HasAirReply && HasQuietSource &&
        h.PublicRound?.Cast?.Chain?.Sequence?.Neutral is {End:-1,Dash:not null} &&
        ReplyWindow(h.Root.Pursuit) && h.LastDirection==0 && h.Punch is {Held:false} button &&
        (button.LastPressFrame<0 || h.Frame-button.LastPressFrame>AfterPunchWindow) &&
        h.Frame-h.LastBackFrame>BackTapWindow+1 && IsolatedPunch(h.Frame,h.LastForwardFrame,-1);

    private sealed class AirReplyLibrary
    {
        internal readonly int Site;
        private readonly int _state,_juggle,_priority;
        private readonly uint _gravity;
        private readonly ContactAir _animation;
        internal ContactAir Geometry=>_animation;
        private readonly JsonElement _ops;

        internal AirReplyLibrary(JsonElement doc)
        {
            Site=doc.GetProperty("command").GetInt32();
            var header=doc.GetProperty("header");
            int Field(string name)=>int.Parse(header.GetProperty(name).GetString()!);
            _state=Field("anim");
            _priority=Field("sprpriority");
            _juggle=Field("juggle");
            _gravity=Bits(doc.GetProperty("gravity").GetSingle());
            _ops=doc.GetProperty("ops").Clone();
            var air=doc.GetProperty("animation");
            LocalBox[][] Boxes(string name)=>air.GetProperty(name).Deserialize<int[][][]>()!.Select(
                frame=>frame.Select(b=>new LocalBox(b[0],b[1],b[2],b[3])).ToArray()).ToArray();
            _animation=new(air.GetProperty("durations").Deserialize<int[]>()!,Boxes("attack"),Boxes("hurt"));
        }

        internal SourceAirImpact Select(SourceAirImpact hit,int frame,int seat,ActualRunTrace? trace)
        {
            var p=hit.Pose;
            if(hit.Reply!=null || p is not {State:5040,Control:true} || !hit.Paid)
                throw new ArgumentException("No aerial reply control.");
            if(trace!=null)
            {
                trace.transfers++;
                trace.animWrites++;
                trace.requests.Add(new(seat,_state,Site,"start"));
            }
            return hit with{Pose=p with{Previous=p.State,State=_state,Animation=_state,Time=0,AirTime=0,Control=false},
                Reply=new(frame,Site,0,p.X,p.Y,p.Vx,p.Vy,null)};
        }

        internal SourceAirImpact Advance(SourceAirImpact hit,int facing,AirNormalLibrary reaction,ActualRunTrace? trace)
        {
            var p=hit.Pose;
            var r=hit.Reply!;
            int seat=facing==1?0:1;
            if(p.State!=_state || p.Time!=r.Age || p.AirTime!=p.Time || r.Active!=(p.Time>0))
                throw new ArgumentException("Invalid aerial strike cursor.");
            var attack=r.Attack;
            foreach(var op in _ops.EnumerateArray())
            {
                if(trace!=null){trace.sites++;trace.reads++;}
                int at=op.GetProperty("at").GetInt32();
                int due=op.GetProperty("clock").GetString() switch
                {
                    "time"=>at,
                    "animelem"=>_animation.Durations.Take(at-1).Sum(),
                    _=>throw new ArgumentException("Unknown aerial trigger.")
                };
                if(p.Time!=due)continue;
                int site=op.GetProperty("site").GetInt32();
                var effect=op.GetProperty("effect");
                switch(op.GetProperty("kind").GetString())
                {
                    case "playsnd":
                        trace?.requests.Add(new(seat,_state,site,"sound",effect.GetProperty("group").GetInt32(),
                            effect.GetProperty("sample").GetInt32(),effect.GetProperty("channel").GetInt32()));
                        break;
                    case "hitdef" when attack==null:
                        attack=new(r.Press,_juggle,_priority,site,true,r.Press);
                        trace?.requests.Add(new(seat,_state,site,"hitdef"));
                        break;
                    default:throw new ArgumentException("Unverified aerial controller.");
                }
            }
            if(attack==null)throw new ArgumentException("Missing aerial HitDef.");
            // ST_A moves by current velocity, applies the owner's gravity,
            // then checks for landing before the collision frame is committed.
            p=p with{Time=p.Time+1,AirTime=p.AirTime+1,
                X=SourceFloat32.Add(p.X,facing==1?p.Vx:SourceFloat32.Negate(p.Vx)),
                Y=SourceFloat32.Add(p.Y,p.Vy),Vy=SourceFloat32.Add(p.Vy,_gravity)};
            bool land=F(p.Vy)>0 && F(p.Y)>=0;
            r=r with{Age=p.Time,X=p.X,Y=p.Y,Vx=p.Vx,Vy=p.Vy,Attack=land?null:attack};
            if(land)
            {
                if(trace!=null){trace.transfers++;trace.animWrites++;}
                p=reaction.Step(p with{State=52,Previous=_state,Animation=47,Time=0,AirTime=0},facing,trace);
            }
            return hit with{Pose=p,Reply=r};
        }

        internal void RequireMiss(SourceActualNeutralProgram peer,SourceActualNeutralFrame a,
            SourceActualNeutralFrame d,SourceAirImpact hit)
        {
            if(hit.Reply is not {Active:true} r)return;
            bool walking=peer.HasWalkIntercept && a is {State:20,Animation:20,Attack:null,
                Pursuit.Run.Far:{Walking:true,Returned:-1}};
            if(!walking && a is not {State:0,Animation:0,Attack:null} || d.State!=_state || d.PositionX!=r.X)
                throw new ArgumentException("Unverified aerial opponent.");
            int age=r.Age-1,element=0;
            while(_animation.Durations[element]>0 && age>=_animation.Durations[element])
                age-=_animation.Durations[element++];
            foreach(var box in _animation.Attack[element])
            foreach(var body in peer._contactAir[a.Animation].Hurt[peer.ContactElement(a)])
            {
                var strike=World(box,d);
                var hurt=World(body,a);
                if(Math.Min(strike.Right,hurt.Right)>=Math.Max(strike.Left,hurt.Left) &&
                   Math.Min(strike.Bottom+F(r.Y),hurt.Bottom)>=Math.Max(strike.Top+F(r.Y),hurt.Top))
                    throw new ArgumentException("Unlinked aerial reply contact.");
            }
        }
    }

    private sealed partial class LaunchPass
    {
        internal bool ReplyEdge;
        private void Fly(ref SourceActualNeutralFrame f)
        {
            AirHit=lib.Reply!.Advance(AirHit!,f.Facing,lib.AirNormal!,trace);
            var p=AirHit.Pose;
            f=f with{State=p.State,PreviousState=p.Previous,Time=p.Time,Animation=p.Animation,
                AirTime=p.AirTime,PositionX=p.X,VelocityX=p.Vx};
        }
    }
}
