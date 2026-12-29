using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class NormalThrowProgram
{
    private static FixedPoint Grid(float x) => FixedPoint.FromRaw((long)Math.Round((double)x*FixedPoint.Scale));

    // Standing command distance, the M- gate and the actual Clsn1/Clsn2
    // overlap are independent. No standby protection based on a state range.
    private bool StandingOverlap(NormalThrowRound r)
    {
        var h=_image.Hit;
        var actor=r.Actor;
        var target=r.Target;
        float gap=(target.X-actor.X)*actor.Direction;
        float body=gap-2*_image.Motion.Front;
        if (!actor.Control || actor.Y!=0 || target.Y!=0 || !target.Control ||
            target.State!=0 || target.Direction==actor.Direction ||
            body>h.Distance || Math.Abs(body)>h.Distance) return false;
        static FixedRect Box(NormalThrowRoot root,int[] rect) => new(
            Grid(root.X)+(root.Direction==1 ? rect[0] : -rect[2]),
            Grid(root.X)+(root.Direction==1 ? rect[2] : -rect[0]),rect[1],rect[3]);
        var attack=Box(actor,h.Attack);
        return h.Standing.Any(rect=>attack.IntersectsOrTouches(Box(target,rect)));
    }

    private NormalThrowRound Approach(NormalThrowRound r,int frame,char pad)
    {
        var a=r.Actor;
        var b=r.Target;
        if(pad=='Y')
        {
            if(r.Mask.BlocksThrow || !StandingOverlap(r))
                throw new NotSupportedException("No certified 800 hit. Fallback strikes have no linked body.");
            // Admission budget only. The pinned survival trace needs 82
            // ticks to SelfState and three after standing to clear slot 1.
            // Execute still uses the actual velocity and position for landing.
            var body=_image.Recovery;
            int tail=82+body.FloorTicks+body.BounceTicks+body.DownTicks+body.RiseTicks+3;
            if (frame+tail>=MaxTicks)
                throw new NotSupportedException("Insufficient time for a complete normal throw.");
            return r with { Contact=frame,
                Actor=a with { State=_bind.Issuer,Time=0,Control=false },
                Target=b with { State=_bind.Receiver,Owner=a.Owner,Time=0,Control=false } };
        }
        if(pad=='>' && r.Inputs.Contains(">."))
            throw new NotSupportedException("Dash or resumed approach outside the straight walk.");
        int dir=a.Direction;
        float x=a.X*dir,y=b.X*dir;
        int move=pad=='>' ? 20 : 0;
        if(move==20)
        {
            x+=_image.Motion.Walk256/256f;
            float overlap=x+2*_image.Motion.Front-y;
            if(overlap>0)
            {
                // Equal-priority root push: try half on each root. When
                // the receiver clips, Ikemen applies the FULL overlap to
                // the issuer, including the tick with partial target travel.
                float half=overlap*.5f;
                float clipped=Math.Min(y+half,OpeningEdge);
                x-=clipped-y+.0001f<half ? overlap : half;
                y=clipped;
            }
        }
        return r with {
            Actor=a with { X=x*dir,State=move,Time=a.State==move ? a.Time+1 : 1 },
            Target=b with { X=y*dir,Time=b.Time+1 }
        };
    }

    // This hidden image is only measured at unit multipliers. Keep the
    // native request uncapped until the shared K2 settlement, exactly once.
    private static readonly FightRoster NativeRoster = FightRoster.CreateEmpty();
    internal RootLifePayment Pay(int frame,int life,FightRoster roster,int issuer)
    {
        var d=_image.Payment;
        int request=checked(-(int)MathF.Ceiling((d.Base+d.Bonus)*d.Scale*d.Numerator/d.Divisor));
        var rate=d.Defense.First(b=>life>=b.MinLife).Percent/100f;
        float defense=_image.Motion.Defense*(1f/rate)/100f;
        return RootLifePayment.Settle(frame,life,request,defense,roster,issuer);
    }

    private NormalThrowRound Execute(NormalThrowRound r,int frame)
    {
        var a=r.Actor;
        var b=r.Target;
        var h=_image;
        var body=h.Recovery;
        int t=a.Time;
        var paid=r.Payment;
        int? bound=null;
        if(a.State==_bind.Issuer && t<_bind.Duration)
        {
            var camera=r.Pursuit?.Camera ?? new NormalView();
            a=a with { Time=t+1,Control=t+1==_bind.Duration && !r.Dead,
                X=Math.Clamp(a.X,camera.Min+h.Width,camera.Max-h.Width) };
            if(_bind.At(a.State,b.State,t) is {} window)
            {
                var pos=RootBindSchedule.Position(window,Grid(a.X),FixedPoint.Zero,a.Direction);
                bound=window.Ordinal;
                b=b with { X=(float)pos.X.ToDouble(),Y=(float)pos.Y.ToDouble() };
            }
            if(t==h.DebitAt)
            {
                if(paid!=null || r.Released || b.Owner!=a.Owner)
                    throw new InvalidOperationException("Repeated or unowned debit.");
                paid=Pay(frame,r.Before,NativeRoster,r.Settings.Issuer);
            }
        }
        else
        {
            // The last CtrlSet is gated by !Win. On KO the automatic turn
            // therefore follows the return to 0 by one tick.
            bool turn=a.Control && b.X!=a.X;
            a=a with { State=0,Time=a.State==0 ? a.Time+1 : 1,Control=true,
                Direction=turn ? Math.Sign(b.X-a.X) : a.Direction };
        }

        // ChangeAnim2 selects the issuer's AIR, with a cursor on the receiver.
        if(b.State==_bind.Receiver)
        {
            if(b.Time==h.TurnAt)
                b=b with { Direction=-b.Direction,VX=-b.Direction*h.ThrowX,VY=h.ThrowY };
            if(b.VY>0 && b.Y>=0)
                b=b with { State=h.Next,Time=0,VX=b.Direction*h.SpeedX,VY=h.SpeedY };
        }
        if(b.State==h.Next && b.VY>0 && b.Y>=0)
            b=b with { State=h.Landing,Owner=1-a.Owner,Time=0,Y=0,VY=0,VX=b.VX*body.SlideScale };

        if(b.State==_bind.Receiver || b.State==h.Next)
        {
            float vy=b.VY+(b.State==h.Next ? h.Gravity : 0);
            b=b with { Time=b.Time+1,X=b.X+b.VX,Y=b.Y+vy,VY=vy };
        }
        else if(b.State==h.Landing)
        {
            b=b.Time<body.FloorTicks ? b with { Time=b.Time+1 } :
                b with { State=body.Bounce,Time=1,Y=body.BounceY,VY=body.BounceSpeed };
        }
        else if(b.State==body.Bounce || b.State==body.Knockdown)
        {
            if(b.State==body.Bounce && b.VY>0 && b.Y>=body.BounceEnd)
                b=b with { State=body.Knockdown,Time=0,Y=0,VY=0 };
            if(b.State==body.Bounce)
            {
                float vy=b.VY+body.BounceGravity;
                b=b with { Time=b.Time+1,X=b.X+b.VX,Y=b.Y+vy,VY=vy };
            }
            else if(b.Time>=(r.Dead ? body.DeadTicks : body.DownTicks))
                b=b with { State=r.Dead ? body.Knockout : body.Rise,Time=1,VX=0 };
            else
            {
                float vx=b.VX*body.Friction;
                b=b with { Time=b.Time+1,X=b.X+vx,VX=vx };
            }
        }
        else if(b.State==body.Rise && b.Time==body.RiseTicks)
            b=b with { State=0,Time=1,Control=true };
        else if(b.State==body.Rise || b.State==0)
            b=b with { Time=b.Time+1 };
        else throw new NotSupportedException("Unlinked receiver successor.");
        // The terminal 5150 body writes its own one-tick SCA mask. There
        // is no rise tail and this round cannot acquire another target.
        var mask=b.State==body.Knockout ? new RootWakeupMask(1,false,0)
            : b.State==body.Rise ? RootWakeupMask.FromStand(b.Time-1-body.RiseTicks,body.RiseTicks)
            : b.State==0 ? RootWakeupMask.FromStand(b.Time-1,body.RiseTicks) : default;
        return r with { Actor=a,Target=b,BindOrdinal=bound,Payment=paid,Mask=mask,
            Released=r.Released || b.State==body.Rise || b.State==body.Knockout };
    }

    private FighterState Project(FighterState old,NormalThrowRound r,FrameInput input)
    {
        bool actor=old.Id==r.Settings.Issuer;
        var p=actor ? r.Actor : r.Target;
        var body=_image.Recovery;
        bool issuing=actor && p.State==_bind.Issuer;
        // A masked NT ends this tick in 800. There is no throw relation or
        // hit confirmation, and its following strike has not executed yet.
        bool entry=actor && p.State==_image.Hit.Entry;
        var logic=p.State switch {
            0 or 20 => FighterLogicState.Standing,
            _ when entry => FighterLogicState.Active,
            _ when issuing => FighterLogicState.Recovery,
            _ when p.State==_bind.Receiver && p.Time<=_image.TurnAt => FighterLogicState.Thrown,
            _ when p.State==_bind.Receiver => FighterLogicState.AirHitstun,
            _ when p.State==_image.Next => FighterLogicState.AirHitstun,
            _ when p.State==body.Rise => FighterLogicState.Wakeup,
            _=>FighterLogicState.Knockdown
        };
        bool flying=logic==FighterLogicState.AirHitstun;
        return old with {
            Recognition=old.RecognitionState.Advance(input.ForPlayer(old.Id),old.Facing,input.Frame,old.Id,
                [],false,actionInputLocked:!p.Control),
            Health=actor ? old.Health : r.Before-(r.Payment?.Damage ?? 0),
            PositionX=Grid(p.X), PositionY=Grid(Math.Max(0,-p.Y)), Facing=(Facing)p.Direction,
            VelocityX=flying ? Grid(p.VX) : 0,VelocityY=flying ? Grid(-p.VY) : 0,
            LogicState=logic,LogicStateTicks=p.Time,
            StunRemainingFrames=logic==FighterLogicState.Wakeup ? body.RiseTicks+1-p.Time :
                logic==FighterLogicState.Knockdown ? 1 : 0,
            LastThrowStartFrame=actor ? -1 : r.Contact ?? -1,
            MoveId=issuing || entry ? "normal" : null,
            MoveStartedFrame=entry ? input.Frame : issuing ? r.Contact!.Value : -1,
            PhaseRemainingFrames=entry ? 1 : issuing ? _bind.Duration+1-p.Time : 0,
            MoveElapsedFrames=entry ? 1 : issuing ? p.Time+1 : 0,
            HitConfirmFrame=issuing ? r.Contact!.Value : -1
        };
    }

    internal BattleStepResult Step(BattleState s,FrameInput input)
    {
        if(s.NormalThrow is not {} old || old.ImageId!=ImageSha256 || input.Frame!=s.Frame ||
            s.Round.IsFinished || s.Frame>=MaxTicks)
            throw new ArgumentException("Wrong normal throw session, frame, or outcome.");
        old.Validate(s);
        int a=old.Settings.Issuer,b=1-a;
        char pad=input==Decode(s.Frame,a,'.') ? '.' : input==Decode(s.Frame,a,'>') ? '>' :
            input==Decode(s.Frame,a,'Y') ? 'Y' :
            old.Pending && input==Decode(s.Frame,a,'T') ? 'T' :
            old.Pursuit!=null && input==Decode(s.Frame,a,'<') ? '<' :
            old.Pursuit!=null && input==Decode(s.Frame,a,'B') ? 'B' :
            throw new NotSupportedException("Unproved normal throw input.");
        // A one-tick receiver forward+y on the first 820 body call was
        // observed to leave the bind intact. No general tech rule follows.
        if(old.Pursuit==null && old.Contact!=null && pad is not ('.' or 'T'))
            throw new NotSupportedException("Unproved pursuit or escape.");
        var r=old.Pursuit!=null ? Pursue(old,s.Frame,pad) :
            old.Contact==null ? Approach(old,s.Frame,pad) : Execute(old,s.Frame);
        r=r with { Inputs=old.Inputs+pad };
        var events=new List<BattleEvent>();
        void Emit(BattleEventType type,int amount=0,int? target=null) =>
            events.Add(new BattleEvent(s.Frame,checked(s.Frame*BattleEvent.MaxEventsPerFrame+events.Count),
                type,a,target ?? b,"normal",amount) { ThrowId="nt" });
        if(r.Pending) Emit(BattleEventType.ThrowHit);
        if(old.Payment==null && r.Payment is {} payment) Emit(BattleEventType.ThrowDamage,payment.Damage);
        if(!old.Released && r.Released) Emit(BattleEventType.ThrowRelease);
        var outcome=s.Round;
        if(r.Target.State==_image.Recovery.Knockout)
        {
            outcome=RoundState.ForOutcome(a==0 ? RoundOutcome.P1Win : RoundOutcome.P2Win);
            Emit(BattleEventType.Knockout);
            Emit(BattleEventType.RoundEnded,(int)outcome.Outcome,-1);
        }
        var next=new BattleState(s.Frame+1,[Project(s.Fighter(0),r,input),Project(s.Fighter(1),r,input)],
            s.StateVersion,outcome);
        if(r.Pending)
        {
            var hit=new BattleStepResult(s.Frame,next.Frame,input,next,events:events.AsReadOnly());
            next=SourceRootThrowPair.SettleRoots(hit,r.Settings.Round,_=>("normal",_image.Hit.Id)).State;
        }
        else if(r.Contact!=null && !r.Released)
        {
            next=next with { SourceTargets=s.SourceTargets,SourceTargetedBy=s.SourceTargetedBy,
                SourceTargetSelection=true,SourceTargetRoundSerial=r.Settings.Round };
        }
        return new(s.Frame,next.Frame,input,Stamp(next,r),events:events.AsReadOnly());
    }
}
