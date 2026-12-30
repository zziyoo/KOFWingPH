using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasContactSession {get;private set;}
    private bool _sessionWalk;
    private const int SessionLimit=4;
    private static int Seat(SourceActualNeutralFrame f)=>f.Facing==1?0:1;
    private static int PriorPower(SourceActualNeutralFrame f)=>Math.Min(3000,
        (f.PrecedingHelper is {} epoch && epoch.Payment.Boundary.Attacker==Seat(f)?epoch.OwnerPower:0)+
        (f.Pursuit?.Run?.Impact?.Power(Seat(f))??0)+(f.Pursuit?.Hit?.Power(Seat(f))??0)+(f.CompletedLaunch?.PowerFor(Seat(f))??0)+
        (f.Exchanges?.Power(Seat(f))??0)+
        (f.PrecedingHelper?.FundingHit is {} normal && normal.Boundary.Defender==Seat(f)?normal.ReceivePower:0)+
        (f.PrecedingHelper?.Earlier?.Payment is {} earlier && earlier.Boundary.Defender==Seat(f)?earlier.GivePower:0)+
        (f.PrecedingHelper?.Payment is {} paid && paid.Boundary.Defender==Seat(f)?paid.GivePower:0)+
        (f.Session??[]).Sum(h=>h.Boundary.Attacker==Seat(f)?h.AttackPower:h.ReceivePower));
    private static int PriorDamage(SourceActualNeutralFrame f)=>
        (f.Pursuit?.Run?.Impact is {Paid:true} intercept && intercept.Boundary.Defender==Seat(f)?intercept.Damage:0)+
        (f.Pursuit?.Hit is {Paid:true} air && air.Boundary.Defender==Seat(f)?air.Damage:0)+
        (f.CompletedLaunch is {} q && q.Seat!=Seat(f)?q.PaidDamage:0)+
        (f.Exchanges?.Damage(Seat(f))??0)+
        (f.PrecedingHelper?.FundingHit is {} normal && normal.Boundary.Defender==Seat(f)?normal.Damage:0)+
        (f.PrecedingHelper?.Earlier?.Payment is {} earlier && earlier.Boundary.Defender==Seat(f)?earlier.Damage:0)+
        (f.PrecedingHelper?.Payment is {} paid && paid.Boundary.Defender==Seat(f)?paid.Damage:0)+
        (f.Session??[]).Where(h=>h.Boundary.Defender==Seat(f)).Sum(h=>h.Damage);
    private void CheckSession(SourceActualNeutralPair pair)
    {
        var a=pair.P1;var b=pair.P2;
        if(!HasContactSession)
        {
            if(a.Session!=null||b.Session!=null)throw new ArgumentException("Unproved actual session owner.");
            return;
        }
        var ledger=a.Session??[];
        if(ledger.Count>SessionLimit||!ledger.SequenceEqual(b.Session??[])||
            (a.Session is null)!=(b.Session is null)||a.Session is {Count:0})
            throw new ArgumentException("Actual shared ledger drift.");
        int end=-1;
        foreach(var h in ledger)
        {
            var c=h.Boundary;
            ForSite(c.SourceSite).ValidateCompletedReceipt(h,pair,end);
            end=c.Frame+1+h.Clock.ActiveTicks;
        }
        var active=a.Hit??b.Hit;
        if(active!=null&&(ledger.Count>=SessionLimit||active.Boundary.Frame<=end||active.Boundary.Frame>=pair.Frame))
            throw new ArgumentException("Unproved active session contact order.");
        foreach(var f in new[]{a,b})
        {
            int seat=Seat(f);
            int expected=PriorPower(f)+(active is {Paid:true} h?(seat==h.Boundary.Attacker?h.AttackPower:h.ReceivePower):0);
            if(HasQuietSession){int roll=f.Hit?.VoiceRoll??ledger.LastOrDefault(h=>h.Boundary.Defender==seat)?.VoiceRoll??0;if(f.Variables[4]!=roll)throw new ArgumentException("Actual accumulated voice bank drift.");}
            if(f.Power!=Math.Min(3000,expected)||PriorDamage(f)+(f.Hit is {Paid:true} current?current.Damage:0)>=SourceLife)
                throw new ArgumentException("Actual accumulated payment drift.");
        }
    }
    private void ValidateCompletedReceipt(SourceActualHit h,SourceActualNeutralPair pair,int end)
    {
        var a=pair.P1;var b=pair.P2;
        var c=h.Boundary;
        if((HasQuietSession?h.VoiceRoll is null or <0 or >30:h.VoiceRoll!=null)||c.SourceOwner!=_owner||c.HitDefPayloadSha256!=_contactPayloadSha||c.Attacker is <0 or >1||c.Defender!=1-c.Attacker||
            c.Frame<=end||c.Frame>=pair.Frame||h.Origin is not {} origin||origin.InitialFreeze!=_pause-1||
            h.Damage!=_damage||h.AttackPower!=_attackPower||h.ReceivePower!=_receivePower||!h.Paid||
            !h.Clock.Reaction.TerminalRequested||h.Clock.ActiveTicks is <1 or >600||
            !SourceFloat32.Finite(origin.AttackerX)||!SourceFloat32.Finite(origin.ReceiverX)||
            origin.IdleAirTime<1||origin.IdleAirTime>Duration(0))
            throw new ArgumentException("Unproved completed contact receipt.");
        var receiver=c.Defender==0?a:b;var attacker=c.Attacker==0?a:b;
        var bound=BindActualHit(receiver.Facing);var clock=bound.Enter(false);
        for(int i=0;i<h.Clock.ActiveTicks;i++)
        {
            var step=bound.Step(clock,false);
            if(step.Reaction.ReturnState!=null)throw new ArgumentException("Ledger crossed return.");
            clock=step.After;
        }
        var terminal=bound.Step(clock,false);
        if(terminal.Reaction.ReturnState!=0||terminal.After!=h.Clock)throw new ArgumentException("Completed recovery clock drift.");
        int contactTick=HasQuietSession?_contactAir[AttackState].Durations.Take(c.AttackElement-1).Sum():_activationTick;
        var contactA=attacker with{State=AttackState,Animation=AttackState,AirTime=contactTick+1,PositionX=origin.AttackerX,
            Attack=new(c.Frame-contactTick,_juggle,_priority,_hitSite,true,c.Frame-contactTick+_activationTick)};
        var contactD=receiver with{State=0,Animation=0,AirTime=origin.IdleAirTime,PositionX=origin.ReceiverX,Attack=null};
        if(HasQuietSession&&!ActualActivationAtContact(contactA,c)||FindContactBoundary(c.Attacker==0?contactA:contactD,c.Attacker==0?contactD:contactA,c.Frame)!=c)
            throw new ArgumentException("Ledger original collision drift.");
    }
    private SourceActualNeutralPair RetireIfComplete(SourceActualNeutralPair pair)
    {
        CheckSession(pair);
        if(!HasContactSession||(pair.P1.Hit??pair.P2.Hit) is not {Clock.Reaction.TerminalRequested:true} hit)return pair;
        Validate(pair.P1);Validate(pair.P2);
        _=ValidateHitPair(pair,[],[]);
        var ledger=(pair.P1.Session??[]).Append(hit).ToArray();
        return pair with{P1=pair.P1 with{Hit=null,Session=ledger},P2=pair.P2 with{Hit=null,Session=ledger}};
    }
}
