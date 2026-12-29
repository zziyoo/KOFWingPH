using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

// The engine uses HitID 0 for every NT. Identity includes the round and
// actual grant frame, independent of the local AIR and button level.
public sealed record NormalReceipt(int Round,int Issuer,int Receiver,int Contact,int HitId,
    RootLifePayment Paid,NormalReceipt? Previous);
public sealed record NormalPursuit
{
    public NormalView Camera { get; init; }=new();
    public NormalReceipt? History {get;init;}
    public int PendingIdle {get;init;}
    public int IssuerProtection {get;init;}
}

// Only the pinned, accelerated 320-wide view, with no zoom controls.
// Integer centre quarters and float viewport width have different precision.
public sealed record NormalView(float Center=0,float Scale=1)
{
    internal float Min => Center-160/Scale+15;
    internal float Max => Center-160/Scale+320/Scale-15;

    internal NormalView Follow(float left,float right,float leftSpeed,float rightSpeed)
    {
        float half=160/Scale;
        float lo=Center-half,hi=Center+half;
        // Fit the tracked envelope with 60 units of tension. The stage ends
        // are never reached in this restricted pursuit.
        float l=lo,h=hi;
        if(left<lo+60)
        {
            l=left-60;
            h=Math.Max(hi-(lo-l),right+60);
        }
        else if(right>hi-60)
        {
            h=right+60;
            l=Math.Min(lo-(hi-h),left-60);
        }
        if(h-l>320)
        {
            float excess=(h-l-320)/2;
            l+=excess;
            h-=excess;
            float shift=left-l<15 ? left-l-15 : h-right<15 ? 15-(h-right) : 0;
            l+=shift;
            h+=shift;
        }
        float Slide(float start,float goal)
        {
            float x=start;
            for(int i=0;i<3;i++)
            {
                x+=(goal-x)*.05f*.01f;
                x=x<goal ? Math.Min(goal,x+.001f) : Math.Max(goal,x-.001f);
                float delta=x-start;
                if(delta>0 && delta<rightSpeed) x=Math.Min(goal,start+rightSpeed);
                if(delta<0 && delta>leftSpeed) x=Math.Max(goal,start+leftSpeed);
            }
            return x;
        }
        float x1=Slide(lo,l),x2=Slide(hi,h);
        return new(MathF.Ceiling((x1+x2)*2-.5f)/4,Math.Min(1,320/(x2-x1)));
    }
}

public sealed partial class NormalThrowProgram
{
    // Round presentation is outside the live NT body. Resume only at the
    // next verified playable opening, with fresh clocks, life and serial.
    public BattleSession NextPlayableRound(BattleState terminal)
    {
        if(terminal.NormalThrow is not {Settings:{Pursue:true,Round:1,TargetLife:187},
           Released:true,Dead:true, Pursuit.History:not null} r || !terminal.Round.IsFinished)
            throw new ArgumentException("No certified second opening.");
        r.Validate(terminal);
        var second=r.Settings with {Round=2,TargetLife=_image.Motion.Life};
        return Open(true,second,Start(second));
    }

    private NormalThrowRound Pursue(NormalThrowRound old,int frame,char pad)
    {
        var chase=old.Pursuit!;
        var camera=chase.Camera;
        NormalThrowRound next;
        if(old.Contact==null)
        {
            // Keep the new opening separate from the wider F8 straight approach.
            char opening=frame is >=4 and <44 ? '>' : frame==51 ? 'Y' : '.';
            if(pad!=opening) throw new NotSupportedException("Unobserved pursuit opening.");
            next=Approach(old,frame,pad);
            if(next.Pending)
                chase=chase with { PendingIdle=old.Target.Time+1+(old.Settings.Round==2 ? 8 : 0) };
            return next with {Pursuit=chase};
        }

        if(old.Actor.State==_image.Hit.Entry)
            throw new NotSupportedException("The 215 fallback strike is outside the throw contract.");
        // Advance the borrowed or personal target even during the issuer's
        // approach. The HitDef sees the resulting slots, not last tick's mask.
        next=Execute(old,frame);
        int protection=next.Mask.ThrowsOnly ? next.Mask.Slot0Ticks : Math.Max(0,chase.IssuerProtection-1);
        chase=chase with {IssuerProtection=protection};
        var a=next.Actor;
        var b=next.Target;
        float vx=0;
        bool walking=old.Actor.State==20;
        bool start=old.Actor.State==_bind.Issuer && old.Actor.Control;
        bool second=chase.History!=null;
        bool walkingInput=pad==(second ? '>' : '<');
        bool throwInput=pad==(second ? 'Y' : 'B');
        if((walking || start) && walkingInput)
        {
            // Only the tested first chase and its reflected continuation.
            if(chase.History?.Previous!=null ||
                (second && (old.Settings.Round!=1 || old.Settings.TargetLife is not (1500 or 200) ||
                            old.Contact-chase.History!.Contact!=165)) ||
                (b.Control && b.Time>(second ? 3 : 4)))
                throw new NotSupportedException("Unobserved approach.");
            int dir=second ? (old.Settings.Issuer==0 ? 1 : -1) : (old.Settings.Issuer==0 ? -1 : 1);
            vx=dir*_image.Motion.Walk256/256f;
            a=a with { State=20,Time=walking ? old.Actor.Time+1 : 1,Direction=walking ? dir : -dir,
                X=old.Actor.X+vx };
        }
        else if(walking && throwInput)
        {
            if(!old.Released || old.Payment==null || !b.Control || b.Time is <3 or >5 ||
               (second && b.Time!=4) || (b.Time!=4 && (old.Settings.TargetLife!=1500 || old.Settings.Round!=1)))
                throw new NotSupportedException("Unobserved repeat timing.");
            a=old.Actor;
            var attempt=next with {Actor=a};
            if(!StandingOverlap(attempt))
                throw new NotSupportedException("Repeat lacks physical contact.");
            if(next.Mask.BlocksThrow)
            {
                // The actual 800 body ran, but slot 1 denied it. No new pair.
                a=a with {State=_image.Hit.Entry,Control=false,Time=1};
            }
            else
            {
                var receipt=new NormalReceipt(old.Settings.Round,old.Settings.Issuer,1-old.Settings.Issuer,
                    old.Contact.Value,_image.Hit.Id,old.Payment,chase.History);
                chase=chase with { History=receipt,PendingIdle=b.Time };
                a=a with {State=_bind.Issuer,Time=0,Control=false};
                b=b with {State=_bind.Receiver,Owner=a.Owner,Time=0,Control=false};
                next=next with { Contact=frame,Payment=null,Released=false,BindOrdinal=null };
            }
        }
        else if(walking || (pad!='.' && !RepeatedButton(old,pad)))
            throw new NotSupportedException("Unproved chase, escape or cancel.");

        // Tracking precedes equal-priority push. The issuer's Width contributes
        // on body calls only. A grounded impact has no tracking velocity.
        // With no walk input 810 runs Width before its final ChangeState.
        // An earlier command transition directly into 20 bypasses that call.
        int width=old.Actor.State==_bind.Issuer && a.State!=20 ? _image.Width : 0;
        // 5101 is installed on a frozen landing tick. Its stored slide
        // velocity first contributes to camera tracking on the next call.
        float speed=b.State==_image.Landing || b.State==_image.Recovery.Bounce && b.Time==1 ? 0 : b.VX;
        float left=Math.Min(a.X-width,b.X),right=Math.Max(a.X+width,b.X);
        camera=camera.Follow(left,right,left==b.X ? speed : vx*_image.Recovery.Friction,
            right==b.X ? speed : vx*_image.Recovery.Friction);
        if(a.State==20 && (b.State==0 || b.State==_image.Recovery.Rise))
        {
            float overlap=2*_image.Motion.Front-(b.X-a.X)*a.Direction;
            if(overlap>0)
            {
                float half=overlap*.5f*a.Direction;
                a=a with {X=a.X-half};
                b=b with {X=b.X+half};
            }
        }
        return next with {Actor=a,Target=b,Pursuit=chase with {Camera=camera}};
    }

    private static bool RepeatedButton(NormalThrowRound old,char pad)
    {
        // No new edge while 810 is executing. Only the observed held and
        // repeated forward+y presses during the second body are supported.
        if(old.Settings is not {TargetLife:1500,Round:1} || pad!='B' ||
           old.Pursuit?.History is not {Previous:null} || old.Actor.State!=810 ||
           old.Contact!=216) return false;
        int age=old.Actor.Time+1;
        return age<=9 && old.Inputs[^1]=='B' || age is 2 or 4 or 50 or 52;
    }
}
