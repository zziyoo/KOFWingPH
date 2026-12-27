using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using static NewKOF.BattleCore.Combat.SourceRootLiteralDispatch;

namespace NewKOF.BattleCore.Combat;

/// <summary>Only the no-contact projection of the witnessed single-player roots.</summary>
internal sealed class SourceLiteralProgram
{
    // Pin the entire generated document, including the command, carrier, engine,
    // source version, team, all guards, unchosen targets and body instructions.
    internal static bool Witnessed(string digest) => digest is
        "4136EF8FDCD5425A1220CB23A371083CB50E1D87A3FF5525250A173D3F007BAE" or
        "EDF745FD25F50AAAB9D5854DEE50FFE86665D246AA0E750B66DB20DAD5F481D0" or
        "A4FD948465D30425976A62722E6C325403203A01C297DBE942A6E61DD34675D1" or
        "587007EF340AC11140700F57D2D8EC1C616418514616BA3EA88F57A41FB98A60" or
        "B26ECCCA334BEAF926F46B08FCE517CD27DFABD3A9A949FF94FB934E8E10C2E4";

    private readonly string _fingerprint;
    private readonly Slice _slice;
    private readonly Host _host;
    private readonly Result _decisionProof;

    internal SourceLiteralProgram(JsonElement doc)
    {
        _fingerprint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(doc.GetRawText())));
        if (!Witnessed(_fingerprint)) throw new ArgumentException("Unwitnessed literal root document.");
        _slice=doc.GetProperty("program").Deserialize<Slice>()!;
        _host=new(doc.GetProperty("engine").GetString()!,doc.GetProperty("version").GetString()!,
            doc.GetProperty("team").GetString()!,true,true,1000,0,0,0,false);

        // Validate the slice at load time on a detached value. In the five
        // locked programs the decision is independent of -3 clocks and seat.
        // Only use this result to reject impossible restores, never to advance.
        _decisionProof=Step(true,_host,_slice,new(0,_slice.Origin,1,false,new Dictionary<string,int>()));
    }

    private void RequireReachable(SourceLiteralState root)
    {
        if (root.State == 0 || root.State == _slice.Origin && root.Time == 1) return;
        var proof=_decisionProof;
        // The non-clock cells never change after the sole decision tick.
        if (root.State != proof.Next.State || root.Ctrl != proof.Next.Ctrl ||
            root.Time == 1 && (root.MinusTwo != proof.MinusTwo || root.MinusOne != proof.MinusOne) ||
            root.Bank.Count != proof.Next.Bank.Count + 2 ||
            proof.Next.Bank.Any(p=>!root.Bank.TryGetValue(p.Key,out int value) || p.Value != value))
            throw new ArgumentException("Literal checkpoint is unreachable in the loaded program.");
    }

    internal void RequireFrame(BattleState state, int seat, FrameInput input)
    {
        var owner=state.Fighter(seat);
        if (state.StateVersion != BattleState.CurrentStateVersion || state.Round.IsFinished ||
            state.RoundOutro.IsActive || state.RoundTimerRemainingFrames != null ||
            state.PendingThrow != null || state.ThrowLock != null || state.SourceOpening != null ||
            state.SourceObjects != null || state.Projectiles.Count != 0 || state.SourceRandom != null ||
            state.SuperPause.IsActive || state.ScriptedPause.IsActive ||
            input.ForPlayer(1-seat) != 0 || (input.ForPlayer(seat) & ~InputBits.LightPunch) != 0 ||
            (state.Frame == 0 ? owner.SourceLiteral != null : owner.SourceLiteral?.Fingerprint != _fingerprint) ||
            state.Fighter(1-seat).SourceLiteral != null ||
            (owner.SourceLiteral?.LaunchFrame is int launch ? state.Frame-launch > 10 : state.Frame > 8))
            throw new ArgumentException("Outside the linked normal frame or wrong root checkpoint.");
        for (int i=0;i<2;i++)
        {
            var f=state.Fighter(i);
            if (f.Id != i || f.RecognitionState.LastObservedFrame != state.Frame-1 ||
                f.Health <= 0 || f.HitstopRemainingFrames != 0 || f.MaxModeActive ||
                f.StunRemainingFrames != 0 || f.LaunchReaction != null || f.SourceAction != null ||
                f.SourceNeutral != null || f.PendingNativeRoundAir != null || f.SourceEntryLife != null ||
                f.PositionX != (i==0 ? -55 : 55) || f.PositionY != 0 || f.VelocityX != 0 || f.VelocityY != 0 ||
                f.Facing != (i==0 ? Facing.Right : Facing.Left) ||
                f.SourceLiteral == null && (f.LogicState != FighterLogicState.Standing || f.MoveId != null))
                throw new ArgumentException("Requires two live, stationary, unfrozen, separated own roots.");
        }
        if (owner.SourceLiteral is {} root) RequireReachable(root);
    }

    // Before ordinary command consumption. A selected target owns the action tick
    // immediately. Its restricted -1 launch suffix is guarded by StateNo=0.
    internal SourceLiteralState? Advance(FighterState fighter, int seat)
    {
        if (fighter.SourceLiteral is not {State: >0} previous) return null;
        var host=_host with { Life=fighter.Health, HitPause=fighter.HitstopRemainingFrames };
        var root=new Root(seat,previous.State,previous.Time,previous.Ctrl,Clocks(previous));
        var result=Step(true,host,_slice,root);
        var next=result.Next;
        return new(_fingerprint,seat,next.State,next.Time,next.Ctrl,previous.LaunchFrame,
            result.MinusTwo,result.MinusOne,result.Initialized,next.Bank);
    }

    internal SourceLiteralState Enter(FighterState fighter, int seat, int frame, FighterActionTick tick)
    {
        bool launch=tick.MoveId != null;
        if (launch && (tick.MoveId != "410" || tick.ConsumedMatch?.CommandId != "launch" ||
            tick.MoveStartedFrame != frame || tick.ConsumedMatch.ButtonFrame != frame))
            throw new ArgumentException("Launch requires a fresh, consumed x command.");
        // Native round-state 2 starts at standing Time 35 in the pinned fixture.
        return new(_fingerprint,seat,launch ? _slice.Origin : 0,launch ? 1 : checked(36+frame),!launch,
            launch ? frame : null,null,launch ? _slice.Origin : null,launch ? _slice.Origin : null,Clocks(fighter.SourceLiteral));
    }

    private static Dictionary<string,int> Clocks(SourceLiteralState? previous)
    {
        var bank=previous == null ? new Dictionary<string,int>() : new(previous.Bank);
        foreach (var key in new[]{"v10","v11"}) bank[key]=checked(bank.GetValueOrDefault(key)+1);
        return bank;
    }
}
