using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Commands;

// Keep wire-only access next to its owner: neither the hot input path nor callers gain mutable state.
public readonly partial struct BufferedResult
{
    internal sealed record Checkpoint(CommandMatch Match, bool Consumed, CommandBufferPolicy? Policy,
        int RootTicks, int HelperTicks, int InputAge, InputBits Buttons, bool HelperActive,
        int SuperPauseCredit, bool WaitingForThaw, bool HeldForMaxActivation, bool ImmediateOnly, int DedupeThroughFrame);

    internal Checkpoint Capture() => new(Match, Consumed, Policy, RootTicks, HelperTicks, InputAge,
        Buttons, HelperActive, SuperPauseCredit, WaitingForThaw, HeldForMaxActivation, ImmediateOnly, DedupeThroughFrame);

    internal static BufferedResult Restore(Checkpoint c) => new(c.Match, c.Consumed, c.Policy, c.RootTicks,
        c.HelperTicks, c.InputAge, c.Buttons, c.HelperActive, c.SuperPauseCredit, c.WaitingForThaw,
        c.HeldForMaxActivation, c.ImmediateOnly, c.DedupeThroughFrame);
}

public sealed partial class RecognitionState
{
    internal sealed record Edge(int Frame, CommandDirection Direction, bool Overlap);
    internal sealed record Checkpoint(int LastObservedFrame, InputBits HeldAttacks, DirectionEntry[] Directions,
        PressRecord[] Presses, BufferedResult[] Buffer, int[] ConsumedEndFrames, ChargePending[] ChargePendings,
        CommandMatch? Last, bool Forward, bool Down, bool Frozen, InputBits PhysicalDirections,
        DirectionEntry[] KeyboardDirections, InputBits ResolvedPhysicalDirections, Edge[] KeyboardEdges);

    // The original C/D/F wires already carry the physical button edge. Store
    // main's extra bit only when it cannot be recovered from that edge, e.g.
    // after pruning or when an already-consumed result spans jump entry.
    private static CommandMatch MapProvenance(CommandMatch match, IReadOnlyList<PressRecord> presses, bool saving)
    {
        if (match.ButtonFrame < 0) return match;
        bool? fromEdge = null;
        foreach (var p in presses)
        {
            if (!p.SampledWithActionBuffer || p.Frame != match.ButtonFrame) continue;
            if (fromEdge.HasValue) throw new ArgumentException("Duplicate buffered button origin.");
            fromEdge = !p.PressedWhileAirActionLocked;
        }
        if (fromEdge is not bool unlocked) return match;
        if (!saving)
            return match.AirInputUnlocked.HasValue ? match : match.WithAirInputUnlocked(unlocked);
        if (match.AirInputUnlocked != unlocked) return match;
        return match.WithAirInputUnlocked(null);
    }

    private static BufferedResult[] MapBuffer(IEnumerable<BufferedResult> buffer,
        IReadOnlyList<PressRecord> presses, bool saving) => buffer.Select(r =>
            BufferedResult.Restore(r.Capture() with { Match = MapProvenance(r.Match, presses, saving) })).ToArray();

    internal Checkpoint Capture() => new(LastObservedFrame, HeldAttacks, Directions.ToArray(), Presses.ToArray(),
        MapBuffer(Buffer, Presses, true), ConsumedEndFrames.ToArray(), ChargePendings.ToArray(),
        Last == null ? null : MapProvenance(Last, Presses, true), ReservationDirections.Forward,
        ReservationDirections.Down, ReservationDirections.Frozen, PhysicalDirections, KeyboardDirections.ToArray(),
        ResolvedPhysicalDirections, KeyboardEdges.Select(e => new Edge(e.Frame, e.Direction, e.Overlap)).ToArray());

    internal static RecognitionState Restore(Checkpoint c) => new(c.LastObservedFrame, c.HeldAttacks,
        Array.AsReadOnly(c.Directions), Array.AsReadOnly(c.Presses), Array.AsReadOnly(MapBuffer(c.Buffer, c.Presses, false)),
        Array.AsReadOnly(c.ConsumedEndFrames), Array.AsReadOnly(c.ChargePendings),
        c.Last == null ? null : MapProvenance(c.Last, c.Presses, false),
        new HeldGroundDirections(c.Forward, c.Down, c.Frozen), c.PhysicalDirections,
        Array.AsReadOnly(c.KeyboardDirections), c.ResolvedPhysicalDirections, Array.AsReadOnly(
            c.KeyboardEdges.Select(e => new KeyboardEdge(e.Frame, e.Direction, e.Overlap)).ToArray()));
}
