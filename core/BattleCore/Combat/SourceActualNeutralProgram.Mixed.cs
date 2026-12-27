using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal static void RequireMixedNeutralOwners(SourceActualNeutralProgram first,SourceActualNeutralProgram second,bool whiff=false,bool contact=false)
    {
        if(contact&&!whiff||first.Owner==second.Owner||first._archiveSha256==second._archiveSha256||new[]{first,second}.Any(p=>p.HasNormalAttack!=whiff||whiff&&p.AttackState!=200||p.HasContactGeometry!=contact||p.HasContactSettlement||p.HasNormalSet||
            !p.HasHorizontalInputProof&&!p.HasQuietWalk||p.HasQuietSource&&!p.HasQuietWalk))
            throw new ArgumentException("Mixed neutral requires distinct source-certified walk owners.");
    }
    internal static SourceActualNeutralStep StepMixedNeutral(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair,IEnumerable<string> p1Commands,IEnumerable<string> p2Commands,bool whiff=false,bool contact=false)
    {
        RequireMixedNeutralOwners(first,second,whiff,contact);
        if(pair.Frame<0||pair.Frame>=112||pair.P1.Facing!=1||pair.P2.Facing!=-1||
            F(pair.P2.PositionX)-F(pair.P1.PositionX)<(contact?69:240))throw new ArgumentException("Unproved mixed neutral frame or separation.");
        var x=p1Commands.ToHashSet(StringComparer.Ordinal);var y=p2Commands.ToHashSet(StringComparer.Ordinal);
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
        if(contact&&FindMixedContact(first,second,a,b,pair.Frame) is {} boundary)throw new SourceActualContactBoundaryException(boundary);
        return new(new(a,b,random.State,pair.Frame+1),trace.sites,trace.reads,trace.writes,trace.draws,
            (a.State!=pair.P1.State?1:0)+(b.State!=pair.P2.State?1:0)+trace.transfers,trace.animWrites){Requests=trace.requests.AsReadOnly()};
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
