using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Numerics;
namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal static void RequireMixedNeutralOwners(SourceActualNeutralProgram first,SourceActualNeutralProgram second,bool whiff=false,bool contact=false,bool payment=false,bool recovery=false)
    {
        if(recovery&&!payment||payment&&!contact||contact&&!whiff||first.Owner==second.Owner||first._archiveSha256==second._archiveSha256||new[]{first,second}.Any(p=>p.HasNormalAttack!=whiff||whiff&&p.AttackState!=200||p.HasContactGeometry!=contact||p.HasContactSettlement!=payment||p.HasContactRecovery!=recovery||p.HasContactSession||p.HasNormalSet||
            !p.HasHorizontalInputProof&&!p.HasQuietWalk||p.HasQuietSource&&!p.HasQuietWalk))
            throw new ArgumentException("Mixed neutral requires distinct source-certified walk owners.");
    }
    internal static SourceActualNeutralStep StepMixedNeutral(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair,IEnumerable<string> p1Commands,IEnumerable<string> p2Commands,bool whiff=false,bool contact=false,bool payment=false,bool recovery=false)
    {
        RequireMixedNeutralOwners(first,second,whiff,contact,payment,recovery);
        if(pair.Frame<0||pair.Frame>=112||pair.P1.Facing!=1||pair.P2.Facing!=-1||
            F(pair.P2.PositionX)-F(pair.P1.PositionX)<(contact?69:240))throw new ArgumentException("Unproved mixed neutral frame or separation.");
        var x=p1Commands.ToHashSet(StringComparer.Ordinal);var y=p2Commands.ToHashSet(StringComparer.Ordinal);
        if(payment&&(pair.P1.Hit!=null||pair.P2.Hit!=null))return PayMixedContact(first,second,pair,x,y,recovery);
        void Check(SourceActualNeutralProgram p,SourceActualNeutralFrame f,HashSet<string> cmd)
        {
            p.Validate(f);
            if(contact&&(f.State is not(0 or 200)||f.Animation!=f.State||F(f.VelocityX)!=0||cmd.Any(c=>c is "holdfwd" or "holdback")))throw new ArgumentException("Unproved moving mixed contact.");
            if(f.Time>pair.Frame||f.State is not(0 or 20)&&!(whiff&&f.State==p.AttackState)||f.Power!=0||f.Hit!=null||!whiff&&f.Attack!=null||f.Session!=null||f.ContactFreeze!=0||
                f.Attack is {} a&&a.EntryFrame+f.Time!=pair.Frame||
                cmd.Count>1&&!(whiff&&cmd.SetEquals(new[]{p.AttackEdge,p.AttackHold}))||
                cmd.Any(s=>s is not("holdfwd" or "holdback")&&!(whiff&&(s==p.AttackEdge||s==p.AttackHold)))||
                p.HasQuietSource&&(pair.Frame<2&&cmd.Count!=0||f.Variables[22]!=(pair.Frame>=2?p.SourceLife:0)))
                throw new ArgumentException("Unproved mixed neutral owner cursor.");
        }
        Check(first,pair.P1,x);Check(second,pair.P2,y);
        if(whiff)
        {
            bool aActive=pair.P1.Attack!=null||x.Contains(first.AttackEdge),bActive=pair.P2.Attack!=null||y.Contains(second.AttackEdge);
            if(aActive&&bActive||(aActive||bActive)&&(pair.P1.State==20||pair.P2.State==20||x.Concat(y).Any(s=>s is "holdfwd" or "holdback")))
                throw new ArgumentException("Unproved competing mixed attack or movement.");
        }
        var a=first.Prepare(pair.P1,x);var b=second.Prepare(pair.P2,y);
        var random=new SourceRandomFrame(pair.Random);var trace=new ActualRunTrace();
        a=first.ActRoot(a,b,x,0,pair.Frame,null,second.SourceFront,random,trace);
        b=second.ActRoot(b,a,y,1,pair.Frame,null,first.SourceFront,random,trace);
        if(F(b.PositionX)-F(a.PositionX)<(contact?69:240))throw new ArgumentException("Mixed neutral reaches unlinked contact domain.");
        if(contact&&FindMixedContact(first,second,a,b,pair.Frame) is {} boundary)
        {
            if(!payment)throw new SourceActualContactBoundaryException(boundary);
            var attacker=boundary.Attacker==0?a:b;var defender=boundary.Attacker==0?b:a;
            var owner=boundary.Attacker==0?first:second;var receiver=boundary.Attacker==0?second:first;
            if(!owner.ActualActivationAtContact(attacker,boundary)||defender.State!=0||owner._damage>=receiver.SourceLife)
                throw new ArgumentException("Unproved mixed payment eligibility.");
            attacker=attacker with{ContactFreeze=owner._pause-1};
            defender=defender with{State=5000,PreviousState=0,Time=0,Hit=new(boundary,owner.BindActualHit(defender.Facing,receiver).Enter(false),owner._damage,owner._attackPower,owner._receivePower)
                {Origin=recovery?new(attacker.PositionX,defender.PositionX,defender.AirTime,owner._pause-1):null}};
            ValidateMixedReceiver(owner,receiver,defender);
            if(boundary.Attacker==0){a=attacker;b=defender;}else{a=defender;b=attacker;}
        }
        return new(new(a,b,random.State,pair.Frame+1),trace.sites,trace.reads,trace.writes,trace.draws,
            (a.State!=pair.P1.State?1:0)+(b.State!=pair.P2.State?1:0)+trace.transfers,trace.animWrites){Requests=trace.requests.AsReadOnly()};
    }
    private static void ValidateMixedReceiver(SourceActualNeutralProgram attack,SourceActualNeutralProgram receiver,SourceActualNeutralFrame f)
    {
        if(f.Owner!=receiver.Owner||f.State!=5000&&!(receiver.HasContactRecovery&&f.State is (5001 or 0))||f.Variables.Count!=60||f.Variables[20]!=0||
            f.Variables.Any(v=>v is < -1000000 or >1000000)||receiver.HasQuietSource&&(f.Variables[22]!=receiver.SourceLife||f.Variables.Where((v,i)=>i!=22&&!(receiver.HasQuietRecovery&&i==4)).Any(v=>v!=0)||receiver.HasQuietRecovery&&(f.Variables[4] is <0 or >30||(f.Hit==null||f.Hit.Clock.ActiveTicks<2)&&f.Variables[4]!=0))||
            !SourceFloat32.Finite(f.PositionX)||!SourceFloat32.Finite(f.VelocityX)||Math.Abs(F(f.PositionX))>600||
            f.Session!=null||f.Hit is not {} h||h.Boundary.ReceiverOwner!=receiver.Owner||h.Boundary.Defender!=(f.Facing==1?0:1)||receiver.HasContactRecovery!=(h.Origin!=null))
            throw new ArgumentException("Unproved mixed receiver cursor.");
        attack.ValidateActualHit(f,receiver);
    }

    private static SourceActualNeutralStep PayMixedContact(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair,HashSet<string> x,HashSet<string> y,bool recovery)
    {
        var hit=pair.P1.Hit??pair.P2.Hit??throw new ArgumentException("Missing mixed contact.");
        var c=hit.Boundary;
        if(c.Attacker is <0 or >1||c.Defender!=1-c.Attacker||x.Count!=0||y.Count!=0||hit.Clock.Reaction.TerminalRequested||
            !recovery&&(hit.Paid||pair.Frame!=c.Frame+1))
            throw new ArgumentException("Unproved mixed payment or recovery continuation.");
        var owner=c.Attacker==0?first:second;var receiver=c.Attacker==0?second:first;
        var attacker=c.Attacker==0?pair.P1:pair.P2;var defender=c.Attacker==0?pair.P2:pair.P1;
        owner.Validate(attacker);ValidateMixedReceiver(owner,receiver,defender);
        if(defender.Hit!=hit||attacker.Hit!=null||attacker.Session!=null)
            throw new ArgumentException("Unproved mixed pending attack.");
        SourceActualNeutralFrame contactA,contactD;
        if(recovery)
        {
            var origin=hit.Origin??throw new ArgumentException("Missing mixed contact origin.");
            if(c.AttackElement<1||c.AttackElement>owner._attackDurations.Length)
                throw new ArgumentException("Mixed recovery element drift.");
            int n=hit.Clock.ActiveTicks,elapsed=Math.Min(n,owner._pause-1),contactTick=owner._attackDurations.Take(c.AttackElement-1).Sum();
            int bodyTime=contactTick+1+n-elapsed;bool done=bodyTime>owner.Duration(owner.AttackState);
            if(pair.Frame!=c.Frame+1+n||attacker.ContactFreeze!=owner._pause-1-elapsed||
                attacker.Power!=(hit.Paid?owner._attackPower:0)||attacker.PositionX!=origin.AttackerX||attacker.VelocityX!=0||
                attacker.State!=(done?0:owner.AttackState)||attacker.Time!=(done?bodyTime-owner.Duration(owner.AttackState):bodyTime)||
                (!done&&(attacker.Attack?.EntryFrame!=c.Frame-contactTick||attacker.Attack.ActivatedFrame!=c.Frame-contactTick+owner._activationTick||attacker.AirTime!=bodyTime))||
                (done&&attacker.PreviousState!=owner.AttackState))
                throw new ArgumentException("Mixed recovery attacker clock drift.");
            contactA=attacker with{State=owner.AttackState,Animation=owner.AttackState,AirTime=contactTick+1,PositionX=origin.AttackerX,
                Attack=new(c.Frame-contactTick,owner._juggle,owner._priority,owner._hitSite,true,c.Frame-contactTick+owner._activationTick)};
            contactD=defender with{State=0,Animation=0,AirTime=origin.IdleAirTime,PositionX=origin.ReceiverX,Hit=null};
            if(!owner.ActualActivationAtContact(contactA,c))throw new ArgumentException("Mixed recovery activation drift.");
        }
        else
        {
            if(attacker.Power!=0||attacker.ContactFreeze!=owner._pause-1||!owner.ActualActivationAtContact(attacker,c)||
                attacker.Attack is not {} active||active.EntryFrame+attacker.Time!=pair.Frame||
                defender.AirTime<1||defender.AirTime>receiver.Duration(0))
                throw new ArgumentException("Unproved mixed pending attack.");
            contactA=attacker;contactD=defender with{State=0,Time=defender.AirTime,Hit=null};
        }
        if(FindMixedContact(first,second,c.Attacker==0?contactA:contactD,c.Attacker==0?contactD:contactA,c.Frame)!=c)
            throw new ArgumentException("Mixed pending collision drift.");
        var random=new SourceRandomFrame(pair.Random);var trace=new ActualRunTrace();
        var a=first.ActRoot(pair.P1,pair.P2,x,0,pair.Frame,hit,second.SourceFront,random,trace,c.Defender==0?owner:null);
        var b=second.ActRoot(pair.P2,a,y,1,pair.Frame,hit,first.SourceFront,random,trace,c.Defender==1?owner:null);
        var afterA=c.Attacker==0?a:b;var afterD=c.Defender==0?a:b;
        owner.Validate(afterA);ValidateMixedReceiver(owner,receiver,afterD);
        if(afterA.Power!=owner._attackPower||afterD.Hit is not {Paid:true}||
            !recovery&&(afterA.ContactFreeze!=owner._pause-2||afterD.PositionX!=defender.PositionX))
            throw new ArgumentException("Mixed debit drift.");
        return new(new(a,b,random.State,pair.Frame+1),trace.sites,trace.reads,trace.writes,trace.draws,trace.transfers,trace.animWrites){Requests=trace.requests.AsReadOnly()};
    }

    private static SourceActualContactBoundary? FindMixedContact(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b,int frame)
    {
        int ai=first.ContactElement(a),bi=second.ContactElement(b);
        var aa=first._contactAir[a.Animation];var bb=second._contactAir[b.Animation];
        // The original size fronts are strictly disjoint at this gap.
        // Additionally refuse overlapping AIR hurt boxes unless both programs
        // supply the explicit fallback size proof.
        if(F(b.PositionX)-F(a.PositionX)<=first.SourceFront+second.SourceFront||
            (!first._sizeDisjoint||!second._sizeDisjoint)&&aa.Hurt[ai].Any(x=>bb.Hurt[bi].Any(y=>{var o=Overlap(x,a,y,b);return o.X>=0&&o.Y>=0;})))
            throw new ArgumentException("Unproved mixed player push scope.");
        if(a.Attack?.HitDefActive==true)return Contact(first,second,a,b,aa,bb,ai,bi,0);
        if(b.Attack?.HitDefActive==true)return Contact(second,first,b,a,bb,aa,bi,ai,1);
        return null;
        SourceActualContactBoundary? Contact(SourceActualNeutralProgram owner,SourceActualNeutralProgram receiver,
            SourceActualNeutralFrame from,SourceActualNeutralFrame to,ContactAir fromAir,ContactAir toAir,int e,int h,int seat)
        {
            if(to.State!=0||from.Owner!=owner.Owner||to.Owner!=receiver.Owner)
                throw new ArgumentException("Unproved mixed source receiver.");
            var attack=fromAir.Attack[e];var hurt=toAir.Hurt[h];
            for(int i=0;i<attack.Length;i++)for(int j=0;j<hurt.Length;j++)
            {
                var o=Overlap(attack[i],from,hurt[j],to);
                if(o.X>=0&&o.Y>=0)return new(frame,seat,1-seat,from.Attack!.HitDefSite,e+1,h+1,i,j,o.X,o.Y,owner.Owner,owner._contactPayloadSha){ReceiverOwner=receiver.Owner};
            }
            return null;
        }
    }
}
