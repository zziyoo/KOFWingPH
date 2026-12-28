using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>First-round context retained across the public state 0 handoff.
/// The entry effect uses a root-relative clock. The two-tick global meter
/// requests have independent lifetimes and do not participate in collision.</summary>
public sealed record SourcePublicRound(int Countdown=5, bool Intro=false, bool HideBar=false,
    int OverlayAge=0, int MeterCount=0, string PairDigest="")
{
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
        if (left.PublicRound is not {} a || right.PublicRound is not {} b || a!=b ||
            a.PairDigest!=Digest(left,right,random))
            throw new ArgumentException("Unproved opening pair or clock.");
    }

    internal void Validate(SourceActualNeutralHostState host, FighterState fighter)
    {
        var f=host.Root;
        if (f==null || f.Owner!=SourceMixedOpening.PublicDigest || host.OwnedRound!=null || host.MixedNeutral ||
            host.AttackProfile!=57 || !host.QuietAttack || !host.QuietSource || !host.QuietWalk ||
            !host.ContactGeometry || !host.ContactSettlement || !host.ContactRecovery || !host.ContactSession ||
            host.Frame is <0 or >600 || Countdown is <0 or >5 || OverlayAge<0 || MeterCount is <0 or >2 ||
            fighter.MaxHealth!=1000 || f.Facing!=(fighter.Id==0?1:-1) ||
            Countdown==0 && (Intro || HideBar || OverlayAge!=0 || f.State is 5900 or 190 or 191))
            throw new ArgumentException("Foreign public entry projection.");
        if (Countdown==0) return;
        if (host!=new SourceActualNeutralHostState(f,host.Frame) {PublicRound=this, Punch=new(),
                AttackProfile=57,QuietAttack=true,QuietSource=true,QuietWalk=true,ContactGeometry=true,
                ContactSettlement=true,ContactRecovery=true,ContactSession=true} ||
            (host.Frame==0)!=(f.State==5900) || f.State is not (5900 or 190 or 191 or 0) ||
            f.Time<0 || f.Time>host.Frame || f.AirTime!=f.Time || f.VelocityX!=0 ||
            !SourceFloat32.Finite(f.PositionX) || f.Power!=0 || f.Attack!=null || f.Hit!=null ||
            f.Session!=null || f.ContactFreeze!=0 || f.Owned!=null || f.Variables is not {Count:60} ||
            f.Variables.Where((v,i)=>i!=22).Any(v=>v!=0) ||
            f.Variables[22]!=(host.Frame>=2?fighter.MaxHealth:0) || fighter!=host.Project(fighter.Id,fighter.MaxHealth))
            throw new ArgumentException("Unproved first-round authority.");
    }
}
