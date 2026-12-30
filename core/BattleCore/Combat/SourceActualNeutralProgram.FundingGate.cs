using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // Only the consecutive physical realization of this pinned CMD is linked.
    // The release recognizer still owns expiry, consumption and competition.
    private sealed class ReleaseSequence
    {
        private readonly string[] _tokens;
        internal ReleaseSequence(string command)
        {
            _tokens=command.Split(',',StringSplitOptions.TrimEntries);
            if(_tokens is not ["~F","B","F","x"])
                throw new ArgumentException("Unproved release command shape.");
        }

        internal int Directions=>_tokens.Length-1;
        internal InputBits Sample(int edge,int facing)
        {
            if((uint)edge>=(uint)_tokens.Length || facing is not (1 or -1))
                throw new ArgumentException("Invalid release sample.");
            if(edge==Directions)return InputBits.LightPunch;
            int direction=_tokens[edge]=="B"?-facing:facing;
            return direction>0?InputBits.Right:InputBits.Left;
        }
    }

    // Signed separation of the two pending action slots, in unpaused
    // scans. In grounded 5001 the CNS tests hitOver (Hit < 0) before
    // decrement. Hit == 0 still owns one nonterminal slot. After return
    // the actual stand age counts slots already taken past the exit.
    private readonly record struct FundingGate(int Separation,int Limit)
    {
        internal bool WithinBounds=>Math.Abs(Separation)<=Limit;
        internal bool CanWait=>Separation> -Limit;

        internal static FundingGate Read(SourceHitFunding funding,SourceActualNeutralFrame receiver,
            int directionsLeft)
        {
            var hit=receiver.Hit??receiver.Session?.SingleOrDefault();
            if(hit is not {Paid:true,Clock.Shake:0} || receiver.ContactFreeze!=0 || directionsLeft<0)
                throw new ArgumentException("Missing settled ground reaction.");
            int remaining;
            if(hit.Clock.Reaction.TerminalRequested)
            {
                if(receiver.State!=0 || receiver.PreviousState!=5001 || receiver.Time<1 || funding.Window?.Exit is not >=0)
                    throw new ArgumentException("Unproved recovered control.");
                remaining=-receiver.Time;
            }
            else
            {
                if(receiver.State!=5001 || hit.Clock.Reaction is not {State:5001,Control:false} ||
                   hit.Clock.Hit is < -1 or >600)
                    throw new ArgumentException("Unproved pending recovery.");
                remaining=hit.Clock.Hit+1;
            }
            return new(remaining-directionsLeft,funding.Window?.OverlapSlots??0);
        }
    }

    // Verify the already consumed direction prefix against the source
    // walk controllers. This never advances a live root or consumes RNG.
    private void CheckFundingWalk(SourceActualNeutralFrame a,int samples,int standAge)
    {
        var sequence=_cast!.Release;
        if(standAge<=0 || standAge>_walk.Duration(0))
            throw new ArgumentException("Unproved idle AIR before command.");
        if(samples==0)
        {
            if(a.State!=0 || a.PreviousState!=AttackState || a.Time!=standAge || a.Animation!=0 ||
               a.AirTime!=a.Time || a.VelocityX!=0)
                throw new ArgumentException("Invalid funded stand.");
            return;
        }
        if(samples<0 || samples>sequence.Directions || a.State!=20 || a.PreviousState!=0 || a.Time!=samples)
            throw new ArgumentException("Invalid funded walk.");
        int animation=0,air=standAge;
        uint velocity=0;
        for(int i=0;i<samples;i++)
        {
            bool forward=sequence.Sample(i,1)==InputBits.Right;
            var walk=_walk.Execute(new(i,animation,air-_walk.Duration(animation),velocity,true),!forward,forward);
            var motion=_walk.AdvanceStandPhysics(walk,Bits(1));
            animation=walk.Animation;
            air=walk.AnimTime+_walk.Duration(animation);
            air=(air>=_walk.Duration(animation)?_walk.LoopStartTick(animation)??0:air)+1;
            velocity=motion.VelocityAfterX;
        }
        if(a.Animation!=animation || a.AirTime!=air || a.VelocityX!=velocity)
            throw new ArgumentException("Walk differs from the consumed direction edges.");
    }
}
