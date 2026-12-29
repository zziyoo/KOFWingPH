using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>One guarded standing normal following a completed helper fall.
/// Its zero-chip receipt outlives the target and the pose, just like ghv.guarded.</summary>
public sealed record SourceStandingBlock(int StartFrame,uint OriginX,SourceCommonGuardFrame? Pose,
    SourceGuardClockFrame? Impact=null,SourceActualContactBoundary? Contact=null,int PaidFrame=-1,
    int ReturnFrame=-1,bool Released=false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool WalkForward {get;init;}
}

public sealed partial class SourceActualNeutralProgram
{
    private static SourceActualNeutralStep StepStandingGuard(SourceActualNeutralProgram first,
        SourceActualNeutralProgram second,SourceActualNeutralPair pair,HashSet<string> x,HashSet<string> y)
    {
        if(first.HasContinuous)
        {
            CheckMixedLedger(first,second,pair);
            if(ContactCount(pair.P1)>=first.MixedLimit)throw new ArgumentException("No remaining guard slot.");
        }
        else CheckEpoch(first,second,pair);
        var roots=new[]{pair.P1,pair.P2};
        var inputs=new[]{x,y};
        var programs=new[]{first,second};
        int d=pair.P1.Block!=null || x.Contains("holdback")?0:1;
        int a=1-d;
        var attacker=programs[a];
        var defender=programs[d];
        var striker=roots[a];
        var to=roots[d];
        int frame=pair.Frame;
        bool back=inputs[d].Contains("holdback");
        bool walk=inputs[d].SetEquals(["holdfwd"]) && defender.HasRelease && defender.HasQuietSource &&
            to.Block is {Released:true,PaidFrame:>=0,ReturnFrame:-1,Pose:{State:140,Control:true} pose} &&
            pose.ControlTick+1==defender.Duration(pose.Animation) && striker.State==0 &&
            to.Signals is {InGuardDistance:false};
        if(inputs[a].Count!=0 || !walk && inputs[d].Count!=(back?1:0) || striker.Block!=null ||
           roots.Any(f=>!first.HasContinuous && f.Session!=null || f.Hit!=null) || to.Attack!=null)
            throw new ArgumentException("Unproved guard competition.");
        var receipt=to.Block;
        if(receipt==null)
        {
            if(!back || to.Signals?.InGuardDistance!=true || striker.State!=attacker.AttackState || striker.Time!=1 ||
               to.State!=0 || to.VelocityX!=0 || to.PrecedingHelper!.ReturnFrame>=frame)
                throw new ArgumentException("Unproved standing guard entry.");
            receipt=new(frame,to.PositionX,defender._standingGuard!.Pose.Enter(false,true));
            roots[d]=to with{Block=receipt,PreviousState=to.State,State=120,Time=0};
        }
        else
        {
            if(back && (receipt.Released || receipt.ReturnFrame>=0 || to.State==140) ||
               !back && receipt.Contact==null)
                throw new ArgumentException("Unproved guard re-entry or early release.");
            defender.ValidateBlock(to,receipt,frame,attacker,striker);
            // Native automatic walking runs before negative states when
            // the end-guard pose has control. It consumes this pose directly.
            roots[d]=walk?to with{State=20,PreviousState=to.State,Time=0,
                Block=receipt with{Pose=null,WalkForward=true,ReturnFrame=frame}}:
                to with{Block=receipt with{Released=!back}};
        }
        if(striker.Power!=PriorPower(striker)+(receipt.PaidFrame<0?0:attacker._attackPower/2) ||
           to.Power!=PriorPower(to)+(receipt.PaidFrame<0?0:attacker._receivePower/2))
            throw new ArgumentException("Incorrect guard balance.");
        var trace=new ActualRunTrace();
        var random=new SourceRandomFrame(pair.Random);
        int leader=RootPriority(pair.P2)>RootPriority(pair.P1)?1:0;
        void Run(int id)=>roots[id]=programs[id].ActRoot(roots[id],roots[1-id],inputs[id],id,frame,null,
            programs[1-id].SourceFront,random,trace);
        Run(leader);
        Run(1-leader);
        striker=roots[a];to=roots[d];
        if(receipt.Contact==null && frame>receipt.StartFrame)
        {
            var boundary=FindMixedContact(first,second,roots[0],roots[1],frame);
            if(boundary==null || boundary.Attacker!=a || !attacker.ActualActivationAtContact(striker,boundary) ||
               to.State is not(120 or 130) || !back || to.Signals?.InGuardDistance!=true)
                throw new ArgumentException("Standing guard requires a proved overlap.");
            var effect=attacker._standingGuard!;
            var impact=defender._standingGuard!.Impact.Enter(false,to.Facing);
            striker=striker with{ContactFreeze=attacker._pause-1};
            to=to with{State=150,PreviousState=to.State,Time=0,
                Block=to.Block! with{Contact=boundary,Pose=null,Impact=impact}};
            if(first.HasContinuous)trace.payments.Add(new("touch",a,2,d,attacker._strikePriority));
            trace.requests.Add(new(a,attacker.AttackState,boundary.SourceSite,"sound",effect.Group,effect.Sample,-1));
            trace.requests.Add(new(a,attacker.AttackState,boundary.SourceSite,"aux"){
                Aux=new("guard-spark",boundary.SourceSite,effect.Spark,effect.X,effect.Y,effect.Duration)});
        }
        else if(receipt.Contact is {} c && receipt.PaidFrame<0)
        {
            if(c.Frame!=frame-1)throw new ArgumentException("Stale guard payment.");
            if(first.HasContinuous)
            {
                trace.payments.Add(new("attack",a,attacker._attackPower/2));
                trace.payments.Add(new("receive",d,attacker._receivePower/2));
            }
            striker=striker with{Power=striker.Power+attacker._attackPower/2};
            to=to with{Power=to.Power+attacker._receivePower/2,Block=to.Block! with{PaidFrame=frame}};
        }
        roots[a]=striker;roots[d]=to;
        return new(new(roots[0],roots[1],random.State,frame+1),trace.sites,trace.reads,trace.writes,
            trace.draws,trace.transfers,trace.animWrites){Requests=trace.requests.AsReadOnly(),ContactWrites=trace.payments.AsReadOnly()};
    }

    private void ValidateBlock(SourceActualNeutralFrame f,SourceStandingBlock g,int frame,
        SourceActualNeutralProgram owner,SourceActualNeutralFrame attacker)
    {
        var program=_standingGuard!;
        if(g.WalkForward && (!HasRelease || !HasQuietSource || g.Pose!=null || g.Impact!=null || !g.Released) ||
           g.StartFrame<=f.PrecedingHelper!.ReturnFrame || g.StartFrame>=frame ||
           g.Contact==null && (frame!=g.StartFrame+1 || g.PaidFrame!=-1 || f.State!=120) ||
           g.Contact is {} c && (c.Frame!=g.StartFrame+1 || c.Defender!=Seat(f) || c.ReceiverOwner!=Owner ||
               g.PaidFrame!=(frame==c.Frame+1?-1:c.Frame+1)))
            throw new ArgumentException("Invalid guard epoch.");
        // Re-create the source pose at overlap and verify the activation,
        // geometry and attack clock even after the guard spark has retired.
        var start=program.Pose.Step(program.Pose.Enter(false,true),true,false,true).After;
        if(g.Contact is {} saved)
        {
            var poseAt=program.Pose.Step(start,true,false,true).After;
            int entry=g.StartFrame-1;
            int tick=saved.Frame-entry;
            var a=attacker with{State=owner.AttackState,Animation=owner.AttackState,AirTime=tick+1,
                Attack=new(entry,owner._juggle,owner._priority,owner._hitSite,true,entry+owner._activationTick)};
            var d=f with{State=poseAt.State,Animation=poseAt.Animation,AirTime=poseAt.ControlTick,
                PositionX=g.OriginX};
            int elapsed=frame-saved.Frame-1;
            int remaining=Math.Max(0,owner._pause-1-elapsed);
            int body=tick+1+elapsed-(owner._pause-1-remaining);
            int length=owner.Duration(owner.AttackState);
            if(entry<=f.PrecedingHelper.ReturnFrame || !SourceFloat32.Finite(g.OriginX) ||
               attacker.ContactFreeze!=remaining || attacker.VelocityX!=0 ||
               (body<=length ? attacker.State!=owner.AttackState || attacker.Time!=body || attacker.Attack!=a.Attack :
                   attacker.State!=0 || attacker.Time!=body-length || attacker.PreviousState!=owner.AttackState) ||
               !owner.ActualActivationAtContact(a,saved) ||
               (Seat(a)==0?FindMixedContact(owner,this,a,d,saved.Frame):
                   FindMixedContact(this,owner,d,a,saved.Frame))!=saved)
                throw new ArgumentException("Invalid guard collision or attacker clock.");
        }
        else if(g.Pose!=start || g.OriginX!=f.PositionX || attacker.Time!=2 ||
            attacker.Attack?.EntryFrame!=g.StartFrame-1 || attacker.ContactFreeze!=0)
            throw new ArgumentException("Invalid incoming guard.");
        if(g.Impact is {} hit)
        {
            if(g.Contact==null || g.Pose!=null || g.ReturnFrame!=-1 ||
               hit.ActiveTicks!=frame-g.Contact.Frame-1 || hit.ActiveTicks is <0 or >600)
                throw new ArgumentException("Invalid guard impact.");
            var cursor=program.Impact.Enter(false,f.Facing);
            uint x=g.OriginX;
            for(int i=0;i<hit.ActiveTicks;i++)
            {
                var step=program.Impact.Step(cursor,false,false);
                if(step.Reaction.ReturnState!=null)throw new ArgumentException("Guard passed its terminal action.");
                var dx=step.Reaction.LocalDisplacementX;
                x=SourceFloat32.Add(x,f.Facing==1?dx:SourceFloat32.Negate(dx));
                cursor=step.After;
            }
            if(cursor!=hit || f.PositionX!=x || f.State!=hit.Reaction.State || f.Time!=hit.Reaction.Time ||
               f.VelocityX!=hit.Reaction.VelocityX || hit.ActiveTicks>0 &&
               (f.Animation!=hit.Reaction.Animation || f.AirTime!=hit.Reaction.ControlTick))
                throw new ArgumentException("Unreachable guard motion.");
        }
        else if(g.Pose is {} pose)
        {
            program.Pose.Validate(pose);
            if(g.ReturnFrame!=-1 || f.State!=pose.State || f.Animation!=pose.Animation ||
               f.Time!=pose.Time || f.AirTime!=pose.ControlTick || f.VelocityX!=0)
                throw new ArgumentException("Invalid guard pose.");
        }
        else if(g.ReturnFrame<0 || g.ReturnFrame>=frame || g.Contact==null ||
                f.Time!=frame-g.ReturnFrame || f.PreviousState!=140 ||
                (g.WalkForward?f.State!=20 || f.Animation!=20 || f.Time!=1 ||
                    f.VelocityX!=_walk.StandMotion(_walk.ForwardBits).VelocityAfterX:f.State!=0 || f.VelocityX!=0))
            throw new ArgumentException("Invalid guard return.");
    }

    private SourceActualNeutralFrame AdvanceBlock(SourceActualNeutralFrame f,bool back,int frame,
        int seat,ActualRunTrace trace,SourceCommonGuardContactProgram? impact=null,bool? objectThreat=null)
    {
        var g=f.Block!;
        var program=_standingGuard!;
        SourceCommonGuardStep pose;
        int prior=f.State;
        bool threat=objectThreat??f.Signals!.InGuardDistance;
        if(g.Impact is {} hit)
        {
            var step=(impact??program.Impact).Step(hit,false,false);
            if(step.Reaction.Feedback is {} feedback)
                trace.requests.Add(new(seat,f.State,0,"aux"){Aux=new("forcefeedback",0,feedback.Duration,0,0,0)});
            var r=step.After.Reaction;
            uint dx=step.Reaction.LocalDisplacementX;
            f=f with{PositionX=SourceFloat32.Add(f.PositionX,f.Facing==1?dx:SourceFloat32.Negate(dx)),
                VelocityX=r.VelocityX,State=r.State,Time=r.Time,Animation=r.Animation,AirTime=r.ControlTick,
                PreviousState=f.State==r.State?f.PreviousState:f.State};
            if(step.Reaction.ReturnState is not {} exit)return f with{Block=g with{Impact=step.After}};
            if(HasContinuous && (back || impact==null && threat))throw new ArgumentException("Unproved held guard return.");
            prior=exit;
            pose=program.Pose.FromHitReturn(r,exit,back,false,threat);
            g=g with{Impact=null};
        }
        else pose=program.Pose.Step(g.Pose!.Value,back,false,threat);
        var p=pose.After;
        if(pose.ReturnState==0)
            return f with{State=0,PreviousState=p.State,Time=0,Block=g with{ReturnFrame=frame,Pose=null}};
        if(pose.ReturnState!=null || p.State is not(120 or 130 or 140) || f.VelocityX!=0)
            throw new ArgumentException("Unlinked guard transfer.");
        return f with{State=p.State,Time=p.Time,Animation=p.Animation,AirTime=p.ControlTick,
            PreviousState=p.State==f.State?f.PreviousState:prior,Block=g with{Pose=p}};
    }
}
