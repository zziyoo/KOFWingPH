using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

public sealed record SourcePublicBirth(int Slot,string RgbaSha256,int SparkDuration);

/// <summary>First-round context retained across the public state 0 handoff.
/// The entry effect uses a root-relative clock. The two-tick global meter
/// requests have independent lifetimes and do not participate in collision.</summary>
public sealed record SourcePublicRound(int Countdown=5, bool Intro=false, bool HideBar=false,
    int OverlayAge=0, int MeterCount=0, string PairDigest="")
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourcePublicCast? Cast {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourcePublicBirth? Birth {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int SparkAge {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int PriorSparkAge {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int BlockSparkDuration {get;init;}

    internal static string Digest(SourceActualNeutralHostState left, SourceActualNeutralHostState right,
        SourceRandomState random)
    {
        static SourceActualNeutralHostState Bare(SourceActualNeutralHostState h) =>
            h with { PublicRound=h.PublicRound! with { PairDigest="" } };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { a=Bare(left), b=Bare(right), random })));
    }

    internal static void ValidatePair(SourceActualNeutralHostState left, SourceActualNeutralHostState right,
        SourceRandomState random)
    {
        if (left.PublicRound is not {} a || right.PublicRound is not {} b ||
            a.Cast!=b.Cast || a.Countdown!=b.Countdown || a.PairDigest!=b.PairDigest ||
            (a.Birth==null ? a!=b : b.Birth==null || !left.MixedSession || !right.MixedSession || random.InitialSeed!=1 && !(a.Cast?.Chain?.Interlude!=null && random.InitialSeed==123)) ||
            a.PairDigest!=Digest(left,right,random))
            throw new ArgumentException("Unproved opening pair or clock.");
        if(a.Cast?.Chain?.Sequence is {CanInterruptReaction:true,Wall:not null})
        {
            var owner=left.QuietSource?left:right;
            var other=left.QuietSource?right:left;
            var display=owner.PublicRound!;
            var impacts=(other.Root.Session??[]).AsEnumerable();
            if(other.Root.Hit is {} current)impacts=impacts.Append(current);
            var ages=impacts.Select(hit=>owner.Frame-hit.Boundary.Frame)
                .Where(age=>age>0 && age<=display.Birth!.SparkDuration).Reverse().ToArray();
            if(ages.Length>2 || display.SparkAge!=ages.ElementAtOrDefault(0) ||
               display.PriorSparkAge!=ages.ElementAtOrDefault(1))
                throw new ArgumentException("Unverified overlapping spark clocks.");
        }
    }

    internal void Validate(SourceActualNeutralHostState host, FighterState fighter)
    {
        if(PriorSparkAge!=0 && (Cast?.Chain?.Sequence is not {CanInterruptReaction:true,Wall:not null} ||
           !host.QuietSource || Birth==null || SparkAge<=0 || PriorSparkAge<=SparkAge ||
           PriorSparkAge>Birth.SparkDuration || BlockSparkDuration!=0))
            throw new ArgumentException("Unexpected overlapping spark.");
        if(BlockSparkDuration!=0 && (Cast?.AfterRise!=true || BlockSparkDuration<1 || SparkAge<1 ||
            SparkAge>BlockSparkDuration))throw new ArgumentException("Unproved block effect.");
        var f=host.Root;
        if (Birth!=null)
        {
            bool quiet=f?.Owner==SourceMixedOpening.FirstRoot;
            if(f==null || !quiet && f.Owner!=SourceMixedOpening.SecondRoot || host.OwnedRound!=null ||
                !host.MixedSession || !host.MixedNeutral || !host.MixedWhiff || !host.MixedContact ||
                !host.MixedPayment || !host.MixedRecovery || host.AttackProfile!=0 ||
                host.QuietSource!=quiet || host.QuietWalk!=quiet || host.QuietAttack!=quiet ||
                !host.ContactGeometry || !host.ContactSettlement || !host.ContactRecovery || !host.ContactSession ||
                host.Frame<0 || host.Frame>(Cast?.Chain==null?600:Cast.Chain.Sequence?.CanRoute==true?SourceLaunch.RouteLimit:Cast.Chain.Sequence?.Launch!=null?SourceLaunch.Limit:SourceRecast.FrameLimit(Cast.StartPower)) || Countdown is <0 or >5 || OverlayAge<0 || MeterCount is <0 or >2 ||
                Birth.Slot<1 || Birth.Slot>(quiet?12:1) || Birth.RgbaSha256 is not {Length:64} ||
                Birth.SparkDuration<=0 || SparkAge<0 || SparkAge>(BlockSparkDuration>0?BlockSparkDuration:Birth.SparkDuration) || !quiet && (OverlayAge!=0 || MeterCount!=0) ||
                fighter.MaxHealth!=(quiet?1000:1200) || f.Facing!=(fighter.Id==0?1:-1) ||
                Countdown==0 && (Intro || HideBar || OverlayAge!=0 || f.State is 5900 or 190 or 191))
                throw new ArgumentException("Unproved mixed opening authority.");
            Cast?.Check(host,fighter);
            if(Countdown==0)return;
            if(host.Punch!=new SourceActualPunchHistory() || host.LastDirection!=0 ||
                host.LastForwardFrame!=-1 || host.LastBackFrame!=-1 || SparkAge!=0 ||
                f.State==191 && !quiet || f.State==0 && (f.Animation!=0 || f.AirTime<1 || f.AirTime>f.Time))
                throw new ArgumentException("Premature public input or presentation.");
        }
        else if (Cast!=null || SparkAge!=0 || f==null || f.Owner!=SourceMixedOpening.PublicDigest || host.OwnedRound!=null || host.MixedNeutral ||
            host.AttackProfile!=57 || !host.QuietAttack || !host.QuietSource || !host.QuietWalk ||
            !host.ContactGeometry || !host.ContactSettlement || !host.ContactRecovery || !host.ContactSession ||
            host.Frame is <0 or >600 || Countdown is <0 or >5 || OverlayAge<0 || MeterCount is <0 or >2 ||
            fighter.MaxHealth!=1000 || f.Facing!=(fighter.Id==0?1:-1) ||
            Countdown==0 && (Intro || HideBar || OverlayAge!=0 || f.State is 5900 or 190 or 191))
            throw new ArgumentException("Foreign public entry projection.");
        if (Countdown==0) return;
        if ((Birth==null && host!=new SourceActualNeutralHostState(f,host.Frame) {PublicRound=this, Punch=new(),
                AttackProfile=57,QuietAttack=true,QuietSource=true,QuietWalk=true,ContactGeometry=true,
                ContactSettlement=true,ContactRecovery=true,ContactSession=true}) ||
            (host.Frame==0)!=(f.State==5900) || f.State is not (5900 or 190 or 191 or 0) ||
            f.Time<0 || f.Time>host.Frame || ((Birth==null || f.State!=0) && f.AirTime!=f.Time) || f.VelocityX!=0 ||
            !SourceFloat32.Finite(f.PositionX) || f.Power!=(host.QuietSource?Cast?.StartPower??0:0) || f.Attack!=null || f.Hit!=null ||
            f.Session!=null || f.ContactFreeze!=0 || f.Owned!=null || f.Variables is not {Count:60} ||
            f.Variables.Where((v,i)=>i!=22).Any(v=>v!=0) ||
            f.Variables[22]!=(host.QuietSource && host.Frame>=2?fighter.MaxHealth:0) || fighter!=host.Project(fighter.Id,fighter.MaxHealth))
            throw new ArgumentException("Unproved first-round authority.");
    }
}
