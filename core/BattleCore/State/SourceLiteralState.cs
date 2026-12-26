using System.Collections.ObjectModel;
using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

/// <summary>Owned root at a committed tick boundary. No queued selection survives the tick.</summary>
public sealed record SourceLiteralState
{
    public string Fingerprint { get; }
    public int Seat { get; }
    public int State { get; }
    public int Time { get; }
    public bool Ctrl { get; }
    public int? LaunchFrame { get; }
    public int? MinusTwo { get; }
    public int? MinusOne { get; }
    public int? Initialized { get; }
    public IReadOnlyDictionary<string,int> Bank { get; }

    public SourceLiteralState(string fingerprint, int seat, int state, int time, bool ctrl, int? launchFrame,
        int? minusTwo, int? minusOne, int? initialized, IReadOnlyDictionary<string,int> bank)
    {
        if (!SourceLiteralProgram.Witnessed(fingerprint) || seat is not (0 or 1) || bank is null ||
            bank.Keys.Any(k => k is not ("v10" or "v11" or "v20" or "v21" or "v22" or "v23" or "v24" or "v25" or "v27")))
            throw new ArgumentException("Unknown literal root or variable.");
        Fingerprint=fingerprint; Seat=seat; State=state; Time=time; Ctrl=ctrl;
        LaunchFrame=launchFrame; MinusTwo=minusTwo; MinusOne=minusOne; Initialized=initialized;
        Bank=new ReadOnlyDictionary<string,int>(new SortedDictionary<string,int>(
            bank.ToDictionary(k=>k.Key,k=>k.Value), StringComparer.Ordinal));
    }

    // Only -3 has written before the decision. After it, a miss retains
    // the outgoing body, while exactly one destination owns a first-tick write.
    private bool ValidWrites()
    {
        if (State == 0 || State == 410 && Time == 1) return Bank.Count == 2;
        if (!Bank.ContainsKey("v20")) return false;
        if (State == 410) return Bank.Count == 4 && Bank.ContainsKey("v27");
        string body = State switch { 17 => "v23", 18 => "v24", _ => "v25" };
        return Bank.Count == (State == 19 ? 5 : 6) && Bank.ContainsKey("v22") == (State != 19) &&
            Bank.TryGetValue("v21",out int pending) && Bank.TryGetValue(body,out int written) &&
            written == pending && pending == (long)Bank["v20"] + 1;
    }

    internal void Validate(FighterState fighter, int seat, int frame)
    {
        bool origin = State == 410;
        bool destination = State is 17 or 18 or 19;
        if (Seat != seat || frame < 1 || Bank.GetValueOrDefault("v10") != frame ||
            Bank.GetValueOrDefault("v11") != frame || Ctrl == origin ||
            State != 0 && !origin && !destination ||
            (State == 0 ? frame > 9 || LaunchFrame.HasValue || Time != 35+frame :
                LaunchFrame is not int launch || launch < 0 || Time < 1 || Time > (origin ? 11 : 10) || launch > 8 ||
                Time != frame-launch-(destination ? 1 : 0)) ||
            !ValidWrites() ||
            (origin ? fighter.MoveId != "410" || fighter.MoveStartedFrame != LaunchFrame ||
                fighter.MoveElapsedFrames != Time-1 ||
                fighter.LogicState != (Time==1 ? FighterLogicState.Startup : Time==2 ? FighterLogicState.Active : FighterLogicState.Recovery) ||
                fighter.PhaseRemainingFrames != (Time<=2 ? 1 : 13-Time) :
                fighter.MoveId != null || fighter.LogicState != FighterLogicState.Standing) ||
            Initialized != (State != 0 && Time == 1 ? State : null) ||
            MinusTwo is not (null or 17 or 18) || MinusOne is not (null or 19 or 410) ||
            (destination && Time == 1 ? MinusTwo is null || (MinusOne ?? MinusTwo) != State :
                MinusTwo.HasValue || MinusOne != Initialized))
            throw new ArgumentException("Inconsistent literal root owner, action or clock.");
    }
}
