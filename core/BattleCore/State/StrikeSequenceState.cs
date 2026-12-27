using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

// The debit is the current segment at contact age one. Damage, meter and next
// script are resolved from the immutable definition, never accepted on the wire.
public sealed record StrikeSequenceState(string MoveId, int StartFrame, int Source, bool Close,
    int Segment = -1, int Count = 0, int Contact = 0, bool Guard = false, bool Low = false)
{
    public bool Pending => Contact == 1;
}

// Script == 0 before TargetState. After SelfState, the receiver owns the
// landing again, but the original source retains its target until wake-up.
public sealed record SequenceReaction(int Source, int HitId, FixedPoint OriginX,
    int Script = 0, int Age = 0, decimal Travel = 0, decimal Height = 0,
    decimal Vx = 0, decimal Vy = 0, int Landing = -1, bool Guard = false)
{
    public bool Borrowed => Script != 0 && Landing < 0;
    public int StateOwner => Borrowed ? Source : 1-Source;
}
