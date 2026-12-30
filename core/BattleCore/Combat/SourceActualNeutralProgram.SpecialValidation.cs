using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private static void ValidateSpecial(SpecialLibrary lib,SourceActualNeutralHostState owner,SourceActualNeutralHostState other)
    {
        var x=owner.OwnedRound!;
        var y=other.OwnedRound!;
        var b=x.Match!.Special!;
        var z=y.Match!.Special!;
        var f=owner.Root;
        var t=other.Root;
        int frame=owner.Frame;
        var command=b.Command;
        var body=lib.Body;
        var g=lib.Throw;
        if(b.Owner!=SourceSpecialBody.Digest||z.Owner!=b.Owner||b.StateOwner!=b.Seat||b.AirOwner!=b.Seat||
           b.Seat!=1-z.Seat||b.Recovery!=null||b.Bound||b.Shake!=0||b.Hit!=-1||b.GuardSite!=0||
           b.BindX!=0||b.BindY!=0||z.Attack!=null||z.Command!=new SourceSpecialCommand(z.Command.Raw))
            throw new ArgumentException("Unproved special ownership.");
        void CheckTarget(SourceOwnedRound round,SourceSpecialBank actor,SourceActualNeutralFrame target,SourceOwnedRound targetRound)
        {
            SourceTargetIdentity Id(int seat)=>new(seat,0,0,seat,RoundSerial:round.Match!.Clock.Number);
            int acquired=round.Match!.Normals!.Acquisition(round.LastContact);
            // addTarget keeps an already held entity. A cancel can inherit
            // the normal's acquisition, as can a guard interrupted mid-slide.
            if(actor.Attack is {Contacts.Count:>0} receipt)
            {
                if(receipt is {Origin:230,Contacts:[{Guarded:false}]})
                    acquired=round.Match!.Normals!.Contacts.LastOrDefault().Frame;
                else if(receipt.Contacts.Count==2)
                {
                    var first=receipt.Contacts[0];
                    var hit=body.Guard(first.Site).Payment;
                    if(receipt.Contacts[1].Frame-first.Frame<=hit.GuardShake+hit.Slide)
                        acquired=first.Frame;
                }
            }
            SourceTargetRelation? link=MoveType(target,targetRound)=="H"&&acquired>=0?
                new(Id(actor.Seat),Id(1-actor.Seat),acquired):null;
            if(link!=actor.Relation)throw new ArgumentException("Acquisition or retirement drift.");
        }
        CheckTarget(x,b,t,y);
        CheckTarget(y,z,f,x);
        if(command.Progress!=0)
        {
            InputBits forward=f.Facing==1?InputBits.Right:InputBits.Left;
            if(command.Started<0||command.Started!=frame-command.Progress||command.Edge!=-1||
               command.Buffer!=0||command.Raw!=(command.Progress switch{
                   1=>InputBits.Down,2=>InputBits.Down|forward,3=>forward,
                   _=>throw new ArgumentException("Unproved direction step.")}))
                throw new ArgumentException("Unreachable motion prefix.");
        }
        if(command.Edge!=-1)
        {
            // The first unpaused action consumes the first extra tick.
            int entry=b.Attack?.Entry??frame;
            bool buffered=command.Edge<entry;
            if(command.Started<0||command.Edge!=command.Started+3||command.Edge>=frame||
               command.Edge>entry||entry-command.Edge>body.Window||
               command.Buffer!=(buffered?Math.Max(0,3-(frame-entry)):Math.Max(0,2-(frame-entry)))||
               (b.Attack?.Released is >=0&&t.State==0&&t.PreviousState==5120||HasRecoveredMiss(body,owner,other)?
                   command.Raw!=0&&command.Raw!=InputBits.LightPunch&&command.Raw!=(f.Facing==1?InputBits.Right:InputBits.Left):
                   command.Raw!=(command.Edge==frame-1?InputBits.LightKick:InputBits.None))||
               buffered&&(b.Attack?.Origin??f.State)!=230)
                throw new ArgumentException("Unreachable command buffer.");
        }
        else if(command.Buffer!=0||command.Progress==0&&command.Started!=-1||b.Attack!=null)
            throw new ArgumentException("Missing special command edge.");

        if(b.Attack is not {} attack)
        {
            if(f.State is 1010 or 1012||t.State==1013||z.GuardSite!=0||z.Recovery!=null||
                z.BindX!=0||z.BindY!=0||z.Hit!=-1||z.Shake!=0||z.AllImmune!=0||b.AllImmune!=0)
                throw new ArgumentException("Missing special receipt.");
            return;
        }
        if(attack.Entry<0||attack.Entry>=frame||attack.Origin is not(12 or 230)||
           attack.Origin==230&&(!x.Match.Normals!.Contacts.Any(c=>c.State==230&&c.Frame<attack.Entry)||x.Cancels<1)||
           attack.Origin==12&&command.Edge!=attack.Entry||
           b.AllImmune!=Math.Max(0,4-(frame-attack.Entry-1)))
            throw new ArgumentException("Special entry or immunity drift.");

        int pause=0,guard=0,prior=0,grabFrame=-1;
        foreach(var c in attack.Contacts)
        {
            if(c.Tick<=prior||body.Activation(c.Tick)<=prior||body.Site(c.Tick)!=c.Site||
                c.Frame!=attack.Entry+c.Tick-1+pause||c.Frame>=frame||c.Frame>x.LastContact)
                throw new ArgumentException("Special contact or activation drift.");
            var h=body.Guard(c.Site).Payment;
            int spark=c.Guarded?h.GuardSpark:h.Spark;
            int duration=body.Lifetime(spark);
            if(frame-c.Frame<=duration&&!x.Match.Sparks.Contains(new(spark,c.Frame,duration)))
                throw new ArgumentException("Missing live special spark.");
            if(c.Guarded)
            {
                guard=c.Site;
                pause+=Math.Max(0,h.GuardPause-1);
            }
            else
            {
                if(!body.Grab(c.Site)||attack.Contacts.Count!=1)
                    throw new ArgumentException("Unlinked throw contact.");
                grabFrame=c.Frame;
            }
            prior=c.Tick;
        }
        if(guard!=z.GuardSite||prior!=0&&(y.Duel!.OriginState!=1010||
           y.Duel.OriginPrevious!=attack.Origin||attack.Contacts[^1].Frame!=x.LastContact))
            throw new ArgumentException("Receiver origin drift.");

        int elapsed=frame-attack.Entry;
        int age=grabFrame<0?-1:frame-grabFrame-1;
        int freeze=guard==0?0:Math.Max(0,body.Guard(guard).Payment.GuardPause-(frame-x.LastContact));
        int tick=age>=0?prior:Math.Min(body.Duration,elapsed-pause+freeze);
        int activation=body.Activation(tick);
        int earlierPause=attack.Contacts.Where(c=>c.Tick<activation&&c.Guarded)
            .Sum(c=>Math.Max(0,body.Guard(c.Site).Payment.GuardPause-1));
        bool live=age<0&&elapsed<=body.Duration+pause;
        bool throwing=age>=0&&age<=g.OwnerDuration;
        if(live!=(f.State==1010)||throwing!=(f.State==1012)||attack.Site!=body.Site(tick)||
           attack.Activated!=(activation==0?-1:attack.Entry+activation-1+earlierPause)||
           attack.Available!=(live&&activation>prior)||f.ContactFreeze!=freeze||
           x.Duel!.AttackPauseTicks!=pause-freeze||
           live&&(f.Time!=tick||f.AirTime!=tick||f.Animation!=1010||f.PreviousState!=attack.Origin)||
           throwing&&(age!=f.Time||age==0&&f.AirTime!=tick)||
           attack.Width!=(throwing?g.Width(age):0)||attack.HitAdd!=(age>0?1:0))
            throw new ArgumentException("Special HitDef or throw clock drift.");
        int contact=throwing?age+1:live&&guard!=0?tick-prior+1:0;
        if(x.MoveContact!=contact||x.Guarded!=(contact>0&&guard!=0))
            throw new ArgumentException("Special move contact drift.");
        int fx=age-g.ExplodTick;
        int bind=Math.Max(0,Math.Min(age,g.ReleaseTick));
        if(attack.Released!=(age>=g.ReleaseTick?grabFrame+g.ReleaseTick:-1)||
           attack.Explod!=(fx>=0&&fx<g.ExplodDuration(7040)?grabFrame+g.ExplodTick:-1)||
           z.Bound!=(age>0&&age<g.ReleaseTick&&g.Bound(age))||
           z.BindX!=g.BindX(bind)||z.BindY!=g.BindY(bind)||
           z.StateOwner!=(t.State==1013?b.Seat:z.Seat)||z.AirOwner!=(t.State==1013&&age>0?b.Seat:z.Seat))
            throw new ArgumentException("Transfer, binding or lifetime drift.");
        if(throwing)g.ValidateOwner(f);
        if(age>=0&&age<g.ReleaseTick)
        {
            g.ValidateTarget(t,f);
            var h=body.Guard(attack.Site).Payment;
            if(z.PositionY!=g.PositionY(age)||z.Shake!=Math.Max(0,h.Shake-age)||
               z.Hit!=Math.Max(-1,h.GroundHitTime+1-Math.Max(0,age-h.Shake+1))||
               age==0&&(t.PreviousState!=5000||t.VelocityX!=y.Duel!.StruckVelocityX||
                    t.Animation!=(attack.Origin==230?5011:0)))
                throw new ArgumentException("Borrowed target or hit clock drift.");
        }
        else if(z.Shake!=0||z.Hit!=-1||t.State==1013)
            throw new ArgumentException("Released target retained hit state.");
        if(z.Recovery is {} cursor)
        {
            if(attack.Released<0||cursor.ActiveTicks!=frame-attack.Released)
                throw new ArgumentException("Missing paid release.");
            lib.Landing.Validate(t,cursor);
        }
        else if(attack.Released>=0&&(t.State!=0||t.PreviousState!=5120||z.AllImmune!=Math.Max(0,4-t.Time)))
            throw new ArgumentException("Invalid recovery exit.");
    }
}
