using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchCommandCursor(int Tick,SourceOpeningPhysicalState Seat0,SourceOpeningPhysicalState Seat1,int LastFace0,int LastFace1);
/// <summary>Only the independently evidenced earlier negative-state prefix and banks remain external.</summary>
public sealed record SourceCrouchCommandSelectionFacts(int RoundState,int Var59,int Var2,bool PrefixAccepted,int[]? HelperBank);

/// <summary>Two authored physical command clocks, bound to the actual computed
/// opening motion when selecting a crouch attack. No caller-supplied named commands
/// are accepted by this entry; neutral first-round inputs and normal sampling only.
/// This is an opt-in source host, not the full negative scheduler.</summary>
public sealed class SourceCrouchCommandOpening
{
    private readonly SourceOpeningPhysicalCommandClock _clock;
    public SourceCrouchCommandOpening(SourceOpeningPhysicalCommandClock clock)=>_clock=clock??throw new ArgumentNullException(nameof(clock));
    public SourceCrouchCommandCursor Begin()=>new(0,_clock.Empty(0),_clock.Empty(1),0,0);
    private void Validate(SourceCrouchCommandCursor c)
    {
        ArgumentNullException.ThrowIfNull(c);
        SourceOrderedActorQueue.Require(c.Tick>=0&&c.Seat0.Seat==0&&c.Seat1.Seat==1&&c.Seat0.Samples==c.Tick&&c.Seat1.Samples==c.Tick&&(c.Tick==0?c.LastFace0==0&&c.LastFace1==0:c.LastFace0 is 1 or -1&&c.LastFace1 is 1 or -1),"Unproved paired physical clock epoch");
        _clock.Validate(c.Seat0);_clock.Validate(c.Seat1);
    }
    private static SourceOpeningPhysicalSample Decode(int native,int facing)
    {
        SourceOrderedActorQueue.Require(native>=0&&(native&~2047)==0,"Unproved native input bits");
        InputBits[] bits=[InputBits.Up,InputBits.Down,InputBits.Left,InputBits.Right,InputBits.LightKick,InputBits.HeavyKick,InputBits.SourceC,
            InputBits.LightPunch,InputBits.HeavyPunch,InputBits.SourceZ,InputBits.Start];
        InputBits held=0;for(int i=0;i<bits.Length;i++)if((native&(1<<i))!=0)held|=bits[i];
        return new(held,facing);
    }
    public SourceCrouchCommandCursor Sample(SourceCrouchCommandCursor c,int keys0,int keys1,int face0,int face1)
    {
        Validate(c);
        return new(checked(c.Tick+1),_clock.Sample(c.Seat0,Decode(keys0,face0)),_clock.Sample(c.Seat1,Decode(keys1,face1)),face0,face1);
    }
    public SourceCrouchCommandCursor SampleOpening(SourceCrouchCommandCursor c,int keys0,int keys1,SourceCrouchOpeningCursor opening)
    {
        SourceOrderedActorQueue.Require(opening.Tick==c.Tick,"Opening and physical sample clocks disagree");
        return Sample(c,keys0,keys1,opening.Seat0.Facing,opening.Seat1.Facing);
    }
    public string[] Active(SourceCrouchCommandCursor c,int seat)
    {
        Validate(c);SourceOrderedActorQueue.Require(seat is 0 or 1,"Foreign command seat");
        return _clock.Active(seat==0?c.Seat0:c.Seat1).ToArray();
    }
    public SourceCrouchApproachExchangeCursor EnterExchange(SourceCrouchCommandCursor commands,SourceCrouchOpeningCursor motion,
        int attackerSeat,int attackerId,int receiverId,SourceCrouchCommandSelectionFacts external,SourceCrouchOpeningMotionHost opening,SourceCrouchApproachExchangeHost host)
    {
        SourceOrderedActorQueue.Require(commands.Tick==checked(motion.Tick+1)&&commands.LastFace0==motion.Seat0.Facing&&commands.LastFace1==motion.Seat1.Facing,"Crouch selection requires the current tick's physical sample");
        var names=Active(commands,attackerSeat);
        var f=new SourceCrouchSelectorFacts(0,"",false,external.RoundState,external.Var59,external.Var2,false,external.PrefixAccepted,names,external.HelperBank);
        return opening.EnterExchange(motion,attackerSeat,attackerId,receiverId,f,host);
    }
}
