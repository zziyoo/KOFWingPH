using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>First-round source-owned state, retained alongside the existing
/// actual root. Positive state numbers alone do not confer control.</summary>
public sealed record SourceOwnedRound(
    int Countdown=5, bool Intro=false, bool HideBar=false, bool Control=false,
    bool SwitchAlive=false, int SwitchTicks=0, int Damage=0, int Hits=0, int Received=0,
    int MoveContact=0, int LastContact=-1, int Starts=0, int Cancels=0,
    bool InGuardDistance=false, bool GuardReady=false, bool ThrowImmunity=false, bool Guarded=false,
    int Blocks=0, int Blocked=0, SourceCommonGuardFrame? Guard=null, SourceGuardClockFrame? GuardHit=null,
    SourceGroundHitClockFrame? Reaction=null, string PairDigest="")
{
    internal FighterState Project(SourceActualNeutralHostState host,int seat,int life)
    {
        var root=host.Root;
        return FighterState.Create(seat,life,0,root.Facing==1?Facing.Right:Facing.Left) with
        {
            PositionX=SourceFloat32.Project(root.PositionX),Power=root.Power,Health=life-Damage,
            LogicStateTicks=root.Time,SourceActualNeutralHost=host,
            LogicState=GuardHit.HasValue?FighterLogicState.Blockstun:Reaction.HasValue?FighterLogicState.Hitstun:FighterLogicState.Standing,
            StunRemainingFrames=GuardHit is {} guard?2+guard.Shake+Math.Max(0,guard.Hit):Reaction is {} hit?2+hit.Shake+Math.Max(0,hit.Hit):0
        };
    }

    internal void CheckSeat(SourceActualNeutralHostState host,FighterState fighter)
    {
        var f=host.Root;
        int n=host.Frame;
        if(f is null || f.Owned is not {} o || f.Owner!=SourceActualNeutralProgram.BattleDigest ||
            n is <0 or >600 || f.Facing!=(fighter.Id==0?1:-1) || f.Time<0 || f.Time>n ||
            !SourceFloat32.Finite(f.PositionX)||!SourceFloat32.Finite(f.VelocityX)||
            f.State is not (5900 or 190 or 0 or 20 or 120 or 130 or 140 or 150 or 151 or 200 or 5000 or 5001) ||
            f.Hit!=null || f.Session!=null || f.ContactFreeze!=0 ||
            (f.State==200)!=(f.Attack!=null) || (f.State is 5000 or 5001)!=Reaction.HasValue ||
            (f.State is 120 or 130 or 140)!=Guard.HasValue || (f.State is 150 or 151)!=GuardHit.HasValue ||
            f.Variables.Count!=60 || f.Variables[59]!=0 || f.Variables[12]!=0 || f.Variables[13]!=0 ||
            f.Variables[14]!=0 || f.Power is <0 or >124 || Damage is <0 or >112 ||
            n==0!=(f.State==5900) || n!=o.Ticks || o.HelperTime!=n || o.HelperId!=(n==0?0:8000) ||
            o.DisplayIds.Count!=(Countdown==0?2:0) ||
            o.DisplayIds.Count>0 && (o.DisplayIds[0]!=4000+100*fighter.Id || o.DisplayIds[1]!=o.DisplayIds[0]+2) ||
            n>0 && (o.CustomDefense!=0x3f800000 || !o.DefenseMulDelay || !o.NoAirGuard || !o.NoJuggleCheck ||
                o.Float1!=(n==1?0u:0x3f800000u)) ||
            Countdown is <0 or >5 || n>0 && n<SwitchTicks || SwitchAlive && SwitchTicks!=n ||
            (Countdown!=0 && (Control||f.Power!=0||Damage!=0||Starts!=0)) ||
            host.Punch==null || host.Punch.LastPressFrame>=n || host.Punch.LastPressFrame< -1 ||
            host!=new SourceActualNeutralHostState(f,n,host.LastDirection,host.LastForwardFrame,host.LastBackFrame)
                {Punch=host.Punch,OwnedRound=this} || fighter.MaxHealth!=1500 ||
            fighter!=Project(host,fighter.Id,fighter.MaxHealth))
            throw new ArgumentException("Owned round projection or authority drift.");
    }

    // Corruption check over both immutable roots and the random cursor. It
    // complements structural validation and is not a signature or a replay.
    internal static string Digest(SourceActualNeutralHostState a,SourceActualNeutralHostState b,SourceRandomState rng)
    {
        static SourceActualNeutralHostState Bare(SourceActualNeutralHostState h)=>
            h with{OwnedRound=h.OwnedRound! with{PairDigest=""}};
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{One=Bare(a),Two=Bare(b),rng})));
    }

    internal static void CheckPair(BattleState state,SourceRandomState rng)
    {
        rng.Validate();
        var a=state.Fighter(0).SourceActualNeutralHost!;
        var b=state.Fighter(1).SourceActualNeutralHost!;
        if(a.OwnedRound is not {} x||b.OwnedRound is not {} y||x.Countdown!=y.Countdown||
           x.Hits!=y.Received||y.Hits!=x.Received||x.Blocks!=y.Blocked||y.Blocks!=x.Blocked||x.Hits+y.Hits+x.Blocks+y.Blocks>2||
           x.PairDigest!=y.PairDigest||x.PairDigest!=Digest(a,b,rng))
            throw new ArgumentException("Mismatched owned battle checkpoint.");
        x.CheckSeat(a,state.Fighter(0));
        y.CheckSeat(b,state.Fighter(1));
    }
}
