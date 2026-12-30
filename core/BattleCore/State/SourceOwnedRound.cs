using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>First-round source-owned state, retained alongside the existing
/// actual root. Positive state numbers alone do not confer control.</summary>
public sealed partial record SourceOwnedRound(
    int Countdown=5, bool Intro=false, bool HideBar=false, bool Control=false,
    bool SwitchAlive=false, int SwitchTicks=0, int Damage=0, int Hits=0, int Received=0,
    int MoveContact=0, int LastContact=-1, int Starts=0, int Cancels=0,
    bool InGuardDistance=false, bool GuardReady=false, bool ThrowImmunity=false, bool Guarded=false,
    int Blocks=0, int Blocked=0, SourceCommonGuardFrame? Guard=null, SourceGuardClockFrame? GuardHit=null,
    SourceGroundHitClockFrame? Reaction=null, string PairDigest="")
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? MixedOwner {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceBirthPalette? BirthPalette {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool Foreign {get;init;}

    internal FighterState Project(SourceActualNeutralHostState host,int seat,int life)
    {
        var root=host.Root;
        var projected=FighterState.Create(seat,life,0,root.Facing==1?Facing.Right:Facing.Left) with
        {
            PositionX=SourceFloat32.Project(root.PositionX),Power=root.Power,Health=life-Damage,
            LogicStateTicks=root.Time,SourceActualNeutralHost=host,HitstopRemainingFrames=root.ContactFreeze,
            GroundGuardCrouching=Duel!=null&&GuardHit is {} block?block.Reaction.Posture=="C":null,
            LogicState=GuardHit.HasValue?FighterLogicState.Blockstun:Reaction.HasValue?FighterLogicState.Hitstun:
                Duel!=null&&(Guard?.Posture=="C"||Match?.Normals?.Posture=="C")?FighterLogicState.Crouching:FighterLogicState.Standing,
            StunRemainingFrames=GuardHit is {} guard?2+guard.Shake+Math.Max(0,guard.Hit):Reaction is {} hit?2+hit.Shake+Math.Max(0,hit.Hit):0
        };
        if(Sweep is {} sweep)
        {
            var c=sweep.Cursor;
            var y=SourceFloat32.Project(SourceFloat32.Negate(c.PositionY));
            projected=projected with{PositionY=y<FixedPoint.Zero?FixedPoint.Zero:y,
                VelocityY=SourceFloat32.Project(SourceFloat32.Negate(c.VelocityY)),
                LogicState=c.State==5070?FighterLogicState.Hitstun:c.State==5071?FighterLogicState.AirHitstun:
                    c.State==5110?FighterLogicState.Knockdown:FighterLogicState.Wakeup,
                StunRemainingFrames=c.State==5071?0:Math.Max(1,c.State==5110?c.Down:c.Shake+Math.Max(0,c.Hit))};
        }
        if(BorrowedNormal is {} receipt)
        {
            var c=receipt.Cursor;
            var y=SourceFloat32.Project(SourceFloat32.Negate(c.PositionY));
            projected=projected with{PositionY=y<FixedPoint.Zero?FixedPoint.Zero:y,
                VelocityY=SourceFloat32.Project(SourceFloat32.Negate(c.VelocityY)),
                LogicState=c.State==231?(y>FixedPoint.Zero||c.VelocityY!=0?FighterLogicState.AirHitstun:FighterLogicState.Hitstun):
                    c.State==232?FighterLogicState.Knockdown:FighterLogicState.Wakeup,
                StunRemainingFrames=c.State==231&&(y>FixedPoint.Zero||c.VelocityY!=0)?0:1};
        }
        return Match?.Project(projected)??projected;
    }

    internal void CheckSeat(SourceActualNeutralHostState host,FighterState fighter)
    {
        var f=host.Root;
        int n=host.Frame;
        if(Duel!=null){CheckDuelSeat(host,fighter);return;}
        if(MixedOwner!=null)
        {
            CheckMixedSeat(host,fighter);
            return;
        }
        if(BorrowedNormal!=null||Sweep!=null||Foreign || f is null || f.Owned is not {} o || f.Owner!=SourceActualNeutralProgram.BattleDigest ||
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

    private void CheckMixedSeat(SourceActualNeutralHostState host,FighterState fighter)
    {
        int n=host.Frame;
        var f=host.Root;
        if(BorrowedNormal!=null||Sweep!=null||MixedOwner!=SourceActualNeutralProgram.MixedBattleDigest || f==null || f.Owner is not {Length:64} ||
            n is <0 or >600 || f.Facing!=(fighter.Id==0?1:-1) || f.Time<0 || f.Time>n ||
            !SourceFloat32.Finite(f.PositionX)||!SourceFloat32.Finite(f.VelocityX)||
            f.Hit!=null||f.Session!=null||f.ContactFreeze!=0||f.Variables.Count!=60||
            (n==0)!=(f.State==5900) || (f.State==200)!=(f.Attack!=null) ||
            (f.State is 5000 or 5001)!=Reaction.HasValue || Guard!=null || GuardHit!=null ||
            GuardReady || Guarded || Blocks!=0 || Blocked!=0 || SwitchAlive || SwitchTicks!=0 ||
            Countdown is <0 or >5 || Countdown>0 && (Control||f.Power!=0||Damage!=0||Starts!=0) ||
            host.Punch==null || host.Punch.LastPressFrame>=n || host.Punch.LastPressFrame< -1 ||
            host!=new SourceActualNeutralHostState(f,n){Punch=host.Punch,OwnedRound=this} ||
            fighter.MaxHealth!=(Foreign?1200:1500) || fighter!=Project(host,fighter.Id,fighter.MaxHealth))
            throw new ArgumentException("Mixed round projection or authority drift.");
        if(Foreign)
        {
            if(f.Owned!=null||f.Owner!=SourceActualNeutralProgram.ForeignReceiverOwner||f.Variables[20]!=0||
               f.State is not(5900 or 192 or 0 or 5000 or 5001)||f.Power is not (0 or 20)||
               Damage is not (0 or 56)||Received is <0 or >1||Hits!=0||Starts!=0||Cancels!=0||
               host.Punch.LastPressFrame!=-1||host.Punch.Held||MoveContact!=0||LastContact!=-1)
                throw new ArgumentException("Foreign receiver drift.");
        }
        else if(f.Owner!=SourceActualNeutralProgram.BattleDigest||f.Owned is not {} o||
            f.State is not(5900 or 193 or 0 or 200)||f.Power is not (0 or 62)||f.Variables[59]!=0||
            Damage!=0||Received!=0||Hits is <0 or >1||Starts is <0 or >1||Cancels!=0||
            o.Ticks!=n||o.HelperId!=(n<2?0:8000)||o.HelperTime!=Math.Max(n-1,0)||
            o.DisplayIds.Count!=(Countdown==0?2:0)||
            o.DisplayIds.Count>0 && (o.DisplayIds[0]!=4000+100*fighter.Id||o.DisplayIds[1]!=o.DisplayIds[0]+2)||
            o.CustomDefense!=0x3f800000||o.Float1!=(n>1?0x3f800000:0u)||o.DefenseMulDelay!=(n>1)||
            o.NoAirGuard!=(n>1)||o.NoJuggleCheck!=(n>1)||o.DirectionAge!=0||o.RecentDirections!=0||o.OtherDraws!=0)
            throw new ArgumentException("Owned rival meter or command drift.");
    }

    // Only the captured seat may leave the ordinary near-wall domain. A
    // one-frame TargetBind can lapse while the throw continues to hold the
    // receiver in a borrowed state. Use ownership and the linked target here,
    // not just the transient bind flag.
    internal static (bool Capture,int WallSeat) GrappleGeometry(SourceActualNeutralHostState a,
        SourceActualNeutralHostState b)
    {
        var x=a.OwnedRound;
        var y=b.OwnedRound;
        if(x?.Match?.Special==null&&y?.Match?.Special==null)return (false,-1);
        if(x?.Match?.Special is not {} first||y?.Match?.Special is not {} second||
           x.Foreign==y.Foreign||first.Seat!=0||second.Seat!=1)
            throw new ArgumentException("Inconsistent special session seats.");
        var owner=x.Foreign?a:b;
        var target=x.Foreign?b:a;
        var peer=x.Foreign?first:second;
        var own=x.Foreign?second:first;
        var z=target.OwnedRound!.Match!.Capture;
        var k=owner.OwnedRound!.Match!.Capture;
        if((z==null)!=(k==null))throw new ArgumentException("Mixed capture authorities.");
        if(z!=null&&(target.Root.State is 1500 or 1501||owner.Root.State is 1502 or 1406||
           peer.Recovery!=null||z.Receipt is {Acquired:>=0}))
            return OwnedThrowGeometry(target,owner,own,peer,z,k!);
        var attack=peer.Attack;
        bool acquired=target.Root.State==1013;
        bool released=attack is {Released:>=0};
        bool throwing=owner.Root.State==1012;
        bool landing=own.Recovery!=null;
        if(acquired&&(!throwing||released||target.Root.Time!=owner.Root.Time||
                own.StateOwner!=peer.Seat||attack?.Contacts is not [{Guarded:false}])||
           throwing&&!acquired&&(!landing||target.Root.State is not (5100 or 5101))||
           landing&&(!released||own.Recovery!.ActiveTicks!=target.Frame-attack!.Released)||
           (acquired||landing&&target.Root.State!=5120)&&peer.Relation?.Target?.Seat!=own.Seat||
           landing&&target.Root.State==5120&&peer.Relation!=null)
            throw new ArgumentException("Invalid grapple pairing, release or target lifetime.");
        bool capture=acquired&&target.Root.Time>0;
        bool atWall=capture||landing||released&&target.Root is {State:0,PreviousState:5120};
        return (capture,atWall?own.Seat:-1);
    }

    // For the opposite direction, state and AIR ownership separate twice.
    // The receiver borrows the attacking state first, then its AIR, then
    // returns to the home AIR in flight before SelfState restores both.
    private static (bool Capture,int WallSeat) OwnedThrowGeometry(SourceActualNeutralHostState actor,
        SourceActualNeutralHostState receiver,SourceSpecialBank source,SourceSpecialBank victim,
        SourceCaptureFrame owner,SourceCaptureFrame target)
    {
        var f=actor.Root;
        var t=receiver.Root;
        int frame=receiver.Frame;
        bool held=t.State==1502,flight=t.State==1406,down=victim.Recovery!=null;
        if(owner.Receipt is not {} r||target.Receipt!=null||actor.Frame!=frame||
           f.State==1500&&r.Acquired>=0||f.State==1501&&!(held||flight)||
           (held||flight)&&f.State!=1501||held&&(r.Released>=0||t.Time!=f.Time)||
           flight&&(r.Released<0||target.Landing>=0)||
           down&&(target.Landing<0||r.Released<0||victim.Recovery!.ActiveTicks!=frame-target.Landing))
            throw new ArgumentException("Invalid root throw pairing or release.");
        if(r.Acquired<0)
        {
            if(held||flight||down||target.BorrowedTicks!=0||target.Landing>=0)
                throw new ArgumentException("Unacquired throw has a receiver.");
            return (false,-1);
        }

        var pause=actor.OwnedRound!.Match!.Clock.Pause??
            throw new ArgumentException("Missing capture pause clock.");
        // The acquisition commits with both new bodies at time zero. The
        // landing action counts once in both the flight and recovery clocks.
        int last=target.Landing>=0?target.Landing:frame-1;
        bool relation=held||flight||down&&t.State!=5120;
        if(target.BorrowedTicks!=(long)last-r.Acquired-pause.Frozen||
           target.Landing<0&&!(held||flight)||
           relation&&(source.Target!=victim.Seat||source.Relation?.AcquiredFrame!=r.Acquired)||
           down&&t.State==5120&&source.Relation!=null||
           (held||flight)&&(t.Facing!=-f.Facing||victim.StateOwner!=source.Seat||
               victim.AirOwner!=(held&&t.Time>0?source.Seat:victim.Seat)))
            throw new ArgumentException("Borrowed action count or target lifetime drift.");
        // The launch can reach the stage limit before the common body
        // takes over. The wall exception belongs only to this receiver.
        bool bound=held&&t.Time>0;
        bool atWall=bound||flight||down||t is {State:0,PreviousState:5120};
        return (bound,atWall?victim.Seat:-1);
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
           (x.BirthPalette==null)!=(y.BirthPalette==null)||x.BirthPalette!=null&&x.MixedOwner!=null||
           x.MixedOwner!=y.MixedOwner||x.MixedOwner!=null&&x.Foreign==y.Foreign||
           x.Hits!=y.Received||y.Hits!=x.Received||x.Blocks!=y.Blocked||y.Blocks!=x.Blocked||x.Hits+y.Hits+x.Blocks+y.Blocks>(x.Match!=null?x.Match.ContactLimit:x.Duel==null?2:8)||
           x.PairDigest!=y.PairDigest||x.PairDigest!=Digest(a,b,rng))
            throw new ArgumentException("Mismatched owned battle checkpoint.");
        if(x.Match!=null||y.Match!=null)CheckMatch(state,x,y);
        if(x.Duel!=null||y.Duel!=null)CheckDuelPair(a,b);
        else if(x.MixedOwner!=null)
        {
            var attacker=x.Foreign?b:a;
            var receiver=x.Foreign?a:b;
            var own=attacker.OwnedRound!;
            var target=receiver.OwnedRound!;
            bool paid=target.Received!=0&&target.Reaction is not {ActiveTicks:0};
            if(own.Starts<own.Hits || (own.Starts==1)!=(attacker.Punch?.LastPressFrame>=0) ||
               (own.Hits==0?own.LastContact!=-1:own.LastContact<0||own.LastContact>=state.Frame) ||
               attacker.Root.Power!=(paid?62:0)||receiver.Root.Power!=(paid?20:0)||target.Damage!=(paid?56:0))
                throw new ArgumentException("Unproved shared command or payment.");
        }
        x.CheckSeat(a,state.Fighter(0));
        y.CheckSeat(b,state.Fighter(1));
    }
}
