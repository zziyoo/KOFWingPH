using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

// Internal receiver audit only. The host fighter remains in ordinary hitstun.
// No StateDef, command, character identifier or ability to install a route.
internal sealed record HitRoot(int Number, int Time, int Action, int Clock, int Hits, int Damage,
    int Shake, int V8, int FallSpeed, int FallPosition, bool Ctrl, bool Pending)
{
    internal static readonly HitRoot Standing = new(0,0,0,0,0,0,0,0,0,0,true,false);
    internal int Element => Action switch
    {
        0 => Clock switch { <10=>1, <22=>2, <77=>3, <89=>4, <99=>5, _=>6 },
        5002 => Clock is 0 or 5 ? 1 : 2,
        5007 => Clock < 4 ? 1 : 2,
        5050 => 1,
        _ => throw new NotSupportedException("Unknown receiver action.")
    };
    internal int AnimTime => Clock - (Action switch { 0=>148, 5002=>5, _=>-1 });
}

// Bit i records a settled strike, never a predicted hit. Replay validation uses
// the single measured, unguarded contact sequence with no counter bonus.
internal sealed record SourceHitContext(int Seat, int Palette, ulong Contacts, int? RecoveryFrame, bool SourceBoxes, HitRoot Root)
{
    internal const int FirstActive = 32, LastActive = 92, LastObservation = LastActive + 1;
    // Bound the restore domain to the independently verified AIR windows.
    // These offsets only reject histories. A window never awards a hit.
    internal static ReadOnlySpan<int> Windows => [
        32,34,36,38,40,42,44,50,52,60,62,64,67,68,70,72,74,82,85,86,88,90,92
    ];

    internal static bool Near(BattleState state)
    {
        var a=state.Fighter(0);
        var b=state.Fighter(1);
        if ((a.PositionX!=-30 && a.PositionX!=-220) || b.PositionX != -a.PositionX ||
            a.Facing!=Facing.Right || b.Facing!=Facing.Left ||
            state.Fighters.Any(x=>x.PositionY!=0 || x.VelocityX!=0 || x.VelocityY!=0))
            throw new ArgumentException("Outside the fixed near or whiff geometry.");
        return a.PositionX==-30;
    }

    internal static int ScaledDamage(int priorHits)
    {
        int scale = Math.Max(1, 22 >> priorHits);
        return ((scale * 1000 + 144) / 145 + 1) / 2;
    }

    internal SourceHitContext Commit(int frame, HitDecision step, int damage, int shake)
    {
        var next = step.End;
        ulong contacts = Contacts;
        if (damage != 0)
        {
            if (frame is < FirstActive or > LastActive || next.Hits >= 23 ||
                frame != Windows[next.Hits] || damage != ScaledDamage(next.Hits) || shake != 1)
                throw new ArgumentException("Unsupported hit or shake.");
            contacts |= 1UL << (frame - FirstActive);
            next = next with {
                Number = next.Number is 5050 or 5200 ? 5020 : 5000,
                Time = 0, Ctrl = false, Pending = true, Hits = next.Hits+1, Damage = damage, Shake = shake
            };
        }
        return this with { Root=next, Contacts=contacts, RecoveryFrame=step.Recovered ? frame : RecoveryFrame };
    }

    internal static void Validate(BattleState state)
    {
        for (int seat=0;seat<2;seat++)
        {
            var f=state.Fighter(seat);
            if (f.HitContext is not {} context) continue;
            var peer=state.Fighter(1-seat);
            int frame=state.Frame;
            if (state.StateVersion!=BattleState.CurrentStateVersion || frame is <1 or > LastObservation+1 ||
                context.Seat!=seat || context.Palette is not (11 or 12) || context.Root is null ||
                peer.HitContext!=null || state.SourceObjects!=null || state.SourceOpening!=null ||
                state.Round.IsFinished || state.RoundOutro.IsActive || state.PendingThrow!=null ||
                state.ThrowLock!=null || state.ScriptedPause.IsActive || state.SuperPause.IsActive ||
                state.Projectiles.Count!=0 || state.Fighters.Any(x=>x.MaxHealth!=1000 || x.SourceLiteral!=null ||
                    x.HitstopRemainingFrames!=0 || x.SourceNeutral!=null || x.SourceAction!=null ||
                    x.RecognitionState.LastObservedFrame!=frame-1))
                throw new ArgumentException("Invalid receiver audit checkpoint.");

            bool near=Near(state);
            var expected=new SourceHitContext(seat,context.Palette,0,null,context.SourceBoxes,HitRoot.Standing);
            int life=1000, last=-1;
            for (int i=0;i<frame;i++)
            {
                var tick=HitDecision.Evaluate(expected.Root,context.Palette,life,context.RecoveryFrame==i);
                life-=expected.Root.Damage;
                bool hit=i>=FirstActive && (context.Contacts & (1UL << (i-FirstActive)))!=0;
                if (hit!=(near && Windows.Contains(i)))
                    throw new ArgumentException("Receiver history contradicts the strike windows.");
                if (hit) last=i;
                expected=expected.Commit(i,tick,hit ? ScaledDamage(expected.Root.Hits) : 0,hit ? 1 : 0);
            }
            int hits=expected.Root.Hits;
            var buttons=f.RecognitionState.HeldAttacks;
            var presses=f.RecognitionState.Presses;
            bool recovery=context.RecoveryFrame==frame-1;
            if ((recovery ? Simulation.HitContextProbe.Recovery : 0)!=buttons ||
                presses.Count!=(recovery ? 1 : 0) ||
                recovery && (presses[0].Bits!=buttons || presses[0].Frame!=frame-1 || presses[0].UsedByMove) ||
                expected!=context || f.Combo.Count!=hits || f.Health!=life || peer.Health!=1000 ||
                f.LogicState!=(hits==0 ? FighterLogicState.Standing : FighterLogicState.Hitstun) ||
                f.LastHitContactGroups!=(1u<<hits)-1 || f.LastHitAttackStartFrame!=(hits==0 ? -1 : 0) ||
                hits!=0 && (f.Combo.AttackerId!=1-seat || f.StunRemainingFrames!=19-(frame-1-last)) ||
                peer.MoveStartedFrame!=0 || peer.MoveElapsedFrames!=frame-1 || peer.HitConfirmFrame!=last)
                throw new ArgumentException("Contact history, receiver or attacker clock disagrees.");
        }
    }
}
