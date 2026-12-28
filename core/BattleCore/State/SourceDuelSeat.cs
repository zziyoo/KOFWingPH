using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>Extra authority for the directed mixed match only. The previous
/// attack and struck state identify its receiver clock across re-entries.</summary>
public sealed record SourceDuelSeat(int Facing,bool Down=false,int FrozenTicks=0,int AttackPauseTicks=0,
    int OriginState=0,int OriginPrevious=0,int StruckState=0,uint StruckVelocityX=0)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? RollOwner {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceCrossing? Crossing {get;init;}
}

public sealed record SourceCrossing(int Entry,uint Start,uint Opponent,int Facing,bool NoPush);

public sealed partial record SourceOwnedRound
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceDuelSeat? Duel {get;init;}

    private void CheckDuelSeat(SourceActualNeutralHostState h,FighterState fighter)
    {
        var d=Duel!;
        int n=h.Frame;
        int birth=Match?.MeterBirth??1;
        bool held=n==0||Match is {Clock.Number:2}&&Countdown>0&&!Foreign;
        bool ko=Match?.Lethal!=null;
        bool win=Match is {Clock.WinPose:<=0}&&!ko;
        var f=h.Root;
        var bank=Match?.Normals;
        bool normal=bank!=null&&f.State is >=210 and <500;
        bool free=bank!=null&&Guard==null&&SourceCrouch.IsPose(f.State);
        if(bank!=null&&(bank.Commands!=SourceActualNeutralProgram.CommandsDigest||bank.Moves!=SourceGroundNormals.Digest||
           bank.Crouch!=SourceCrouch.Digest||bank.Posture is not("C" or "S")||bank.Contacts==null||
           bank.Contacts.Count>Hits+Blocks||bank.Button is not(null or "a" or "b" or "x" or "y")||
           (bank.Button!=null)!=(normal&&f.Attack?.EntryFrame==n-1)))
            throw new ArgumentException("Invalid normal command or ownership.");
        if(f==null||MixedOwner!=SourceActualNeutralProgram.SessionDigest||n<0||n>(Match?.FrameLimit??600)||
            f.Owner!=(Foreign?SourceActualNeutralProgram.ForeignReceiverOwner:SourceActualNeutralProgram.BattleDigest)||
            f.Facing!=d.Facing||f.Facing is not(-1 or 1)||f.Time<0||f.Time>n||f.AirTime<0||
            !SourceFloat32.Finite(f.PositionX)||!SourceFloat32.Finite(f.VelocityX)||
            d.RollOwner is not(null or SourcePeerRoll.Digest)||
            (f.State==850||f.Animation==5||d.Crossing!=null)&&d.RollOwner==null||
            f.State==850&&(d.Crossing==null||Control||f.Animation!=f.State||f.AirTime!=f.Time)||
            f.Animation==5&&(f.State!=0||!Control||f.AirTime is <1 or >4)||
            d.Crossing is {} c&&(!Foreign||c.Entry<0||c.Entry>=n||c.Facing!=f.Facing||
                !SourceFloat32.Finite(c.Start)||!SourceFloat32.Finite(c.Opponent)||
                f.State!=850&&(f.State!=0||f.PreviousState!=850||f.Time!=1||c.NoPush))||
            f.Hit!=null||f.Session!=null||f.ContactFreeze<0||f.ContactFreeze>(normal?43:Match?.Jump?.Connected==true?10:9)||f.Variables.Count!=60||
            held!=(f.State==5900)||(normal||f.State is 200 or 201 or 205)!=(f.Attack!=null)||
            (ko?f.State is not(5000 or 5030 or 5035 or 5050 or 5100 or 5101 or 5110 or 5150): (f.State is 5000 or 5001)!=Reaction.HasValue)||(!free&&f.State is 10 or 11 or 12 or 120 or 130 or 131 or 140)!=Guard.HasValue||
            (f.State is 150 or 151 or 152 or 153)!=GuardHit.HasValue||
            Guard is {} pose&&(pose.State!=f.State||pose.Time!=f.Time||pose.Animation!=f.Animation||pose.ControlTick!=f.AirTime)||
            GuardHit is {} gh&&(gh.Reaction.State!=f.State||gh.Reaction.Time!=f.Time)||
            Reaction is {} rx&&(rx.Reaction.State!=f.State||rx.Reaction.Time!=f.Time)||
            SwitchAlive||SwitchTicks!=0||Countdown is <0 or >5||Countdown>0&&(Control||f.Power!=(Match?.OpeningPower??0)||Damage!=0||Starts!=0)||
            Starts<0||Starts>n||Cancels<0||Cancels>Starts||Hits<0||Blocks<0||Hits+Blocks>Starts||
            Received<0||Blocked<0||LastContact>=n||LastContact< -1||(Hits+Blocks==0)!=(LastContact==-1)||
            d.FrozenTicks<0||d.FrozenTicks>n||d.AttackPauseTicks<0||d.AttackPauseTicks>(bank!=null?43:9)||
            d.Down&&h.LastDirection!=-1&&!(bank!=null&&h.LastDirection==0)||h.LastDirection is < -1 or >1||h.LastForwardFrame< -1||h.LastBackFrame< -1||
            h.LastForwardFrame>=n||h.LastBackFrame>=n||h.LastDirection==1&&h.LastForwardFrame!=n-1||
            h.LastDirection==-1&&h.LastBackFrame!=n-1||
            h.Punch==null||h.Punch.LastPressFrame>=n||h.Punch.LastPressFrame< -1||
            h!=new SourceActualNeutralHostState(f,n,h.LastDirection,h.LastForwardFrame,h.LastBackFrame){Punch=h.Punch,OwnedRound=this}||
            fighter.MaxHealth!=(Foreign?1200:1500)||fighter!=Project(h,fighter.Id,fighter.MaxHealth))
            throw new ArgumentException("Invalid mixed session root or input projection.");
        if(Foreign)
        {
            if(f.Owned!=null||f.Variables[20]!=0||(win?f.State!=184:!ko&&!normal&&f.State is not(5900 or 192 or 0 or 20 or 200 or 201 or 850 or 5000 or 5001
                or 10 or 11 or 12 or 120 or 130 or 131 or 140 or 150 or 151 or 152 or 153))||
                f.ContactFreeze>0&&f.Attack==null)
                throw new ArgumentException("Public pose or attack ownership drift.");
        }
        else if(f.Owned is not {} o||f.Variables[59]!=0||f.ContactFreeze!=0&&!normal&&Match?.Jump?.Connected!=true||
            d.FrozenTicks!=0&&bank==null&&Match?.AirHitFrame is not >=0||
            (!ko&&(win?f.State is not(181 or 182):Match?.Jump!=null?
                f.State is not(40 or 50 or 52)&&!(f.State==600&&(Match.Jump.HitDefActive||Match.Jump.Connected)):!normal&&!free&&f.State is not (5900 or 193 or 0 or 20 or 200 or 205 or 5000 or 5001 or 120 or 130 or 131 or 140 or 150 or 151 or 152 or 153)))||
            o.Ticks!=n||o.HelperId!=(n<=birth?0:8000)||o.HelperTime!=Math.Max(0,n-birth)||
            o.DisplayIds.Count!=(Match!=null?(Match.Clock.Phase==2?2+f.Power/1000:0):Countdown==0?2:0)||
            o.DisplayIds.Count>0&&(o.DisplayIds[0]!=4000+100*fighter.Id||o.DisplayIds[1]!=o.DisplayIds[0]+2||
                o.DisplayIds.Skip(2).Where((id,i)=>id!=o.DisplayIds[0]+3+i).Any())||
            o.Float1!=(n>birth?0x3f800000:0u)||(Match?.Defense==null?o.CustomDefense!=0x3f800000:
                !SourceFloat32.Finite(o.CustomDefense)||o.CustomDefense<0x3f800000||o.CustomDefense>0x41000000)||o.DefenseMulDelay!=(n>birth)||
            o.NoAirGuard!=(n>birth)||o.NoJuggleCheck!=(n>birth))
            throw new ArgumentException("Owned pose, global or display drift.");
    }

    private static void CheckDuelPair(SourceActualNeutralHostState a,SourceActualNeutralHostState b)
    {
        var x=a.OwnedRound!;var y=b.OwnedRound!;
        if(x.Duel==null||y.Duel==null||x.Foreign==y.Foreign||x.Duel.RollOwner!=y.Duel.RollOwner)
            throw new ArgumentException("Mixed seat or crossing authority.");
        float gap=(BitConverter.UInt32BitsToSingle(b.Root.PositionX)-BitConverter.UInt32BitsToSingle(a.Root.PositionX))*a.Root.Facing;
        if((x.Foreign?x:y).Duel!.Crossing is {} cursor)
        {
            if((x.Foreign?b:a).Root.PositionX!=cursor.Opponent||!cursor.NoPush&&Math.Abs(gap)<34)
                throw new ArgumentException("Missing push suppression or moving opponent.");
        }
        else if(a.Root.Facing!=-b.Root.Facing||gap<34)
            throw new ArgumentException("Mixed orientation or push overlap.");
    }
}
