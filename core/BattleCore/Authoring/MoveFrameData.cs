using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Authoring;

/// <summary>Inclusive one-based action frames. Emission frames describe the owner, never projectile lifetime.</summary>
public readonly record struct MoveFrameWindow(int First, int Last)
{
    public override string ToString() => First == Last ? $"{First}" : $"{First}–{Last}";
}

/// <summary>One possible contact, not a guaranteed combo. OwnerFrames are one-based move frames;
/// ProjectileAge, when present, belongs to the projectile's own clock. A launch has no finite
/// HitstunFrames. Throw lock and knockdown are never reported as guard or hit stun.</summary>
public readonly record struct MoveStunWindow(MoveStunSource Source, MoveFrameWindow OwnerFrames,
    MoveFrameWindow? ProjectileAge, int? BlockstunFrames, int? HitstunFrames, bool UntilLanding,
    bool LaunchOnAirborneOnly = false, bool AllowsAirTech = false)
{
    internal static MoveStunWindow From(AttackDefinition hit, MoveStunSource source,
        MoveFrameWindow ownerFrames, MoveFrameWindow? age = null, bool allowsAirTech = false)
    {
        bool launcher = hit.LaunchesAgainst(airborne: false);
        return new(source, ownerFrames, age, hit.BlockstunFrames, launcher ? null : hit.HitstunFrames,
            launcher, hit.LaunchOnAirborneOnly, allowsAirTech);
    }
}

public enum MoveStunSource { Strike, Projectile, Throw }

public sealed record MoveFrameData(int StartupFrames, int ActiveFrames, int RecoveryFrames,
    int TotalFrames, IReadOnlyList<MoveFrameWindow> StrikeWindows,
    IReadOnlyList<MoveFrameWindow> ThrowWindows, IReadOnlyList<MoveFrameWindow> EmissionWindows)
{
    public IReadOnlyList<MoveStunWindow> StunWindows { get; init; } = Array.Empty<MoveStunWindow>();
    public bool RecoveryUntilLanding { get; init; }
    public bool HasOffense => StrikeWindows.Count + ThrowWindows.Count + EmissionWindows.Count > 0;

    public static MoveFrameData From(MoveDefinition move)
    {
        int total = checked(move.StartupFrames + move.ActiveFrames + move.RecoveryFrames);
        MoveFrameWindow Window(int first, int last) => new(move.StartupFrames + first + 1,
            move.StartupFrames + Math.Min(last, move.ActiveFrames - 1) + 1);
        var strikes = Merge(move.Attacks.Select(a => Window(a.FirstActiveFrame, a.LastActiveFrame)));
        var grabs = Merge(move.Throws.Select(a => Window(a.FirstActiveFrame, a.LastActiveFrame)));
        var emissions = Merge(move.Projectiles.Select(p => Window(p.SpawnAtActiveFrame, p.SpawnAtActiveFrame)));
        var all = Merge(strikes.Concat(grabs).Concat(emissions));
        int controlEnd = move.ControlReturnsOnFinalFrame ? total : Math.Min(total, move.ControlReturnsAt ?? total);
        // Non-attacking system actions and hidden animation previews retain their authored phases.
        MoveFrameData data = all.Count == 0
            ? new(move.StartupFrames, move.ActiveFrames,
                Math.Max(0, controlEnd - move.StartupFrames - move.ActiveFrames), total, strikes, grabs, emissions)
            : new(all[0].First - 1, all.Sum(w => w.Last - w.First + 1), Math.Max(0, controlEnd - all[^1].Last),
                total, strikes, grabs, emissions);
        // Mirrors ResolveAttack/ApplyProjectileHit: an entity timeline replaces the base Hit.
        // Keep individual contact windows even if the display later coalesces repeated values.
        var stun = new List<MoveStunWindow>();
        foreach (var attack in move.Attacks)
            stun.Add(MoveStunWindow.From(attack, MoveStunSource.Strike,
                Window(attack.FirstActiveFrame, attack.LastActiveFrame),
                allowsAirTech: attack.LaunchReaction?.AirTech is not null));
        foreach (var projectile in move.Projectiles)
        {
            var spawn = Window(projectile.SpawnAtActiveFrame, projectile.SpawnAtActiveFrame);
            if (projectile.Timeline is not { } timeline)
            {
                stun.Add(MoveStunWindow.From(projectile.Hit, MoveStunSource.Projectile, spawn));
                continue;
            }
            for (int i = 0; i < timeline.HitSpans.Count; i++)
            {
                var span = timeline.HitSpans[i];
                bool canTech = span.LaunchReaction?.AirTech is not null || span.AirLaunchReaction?.AirTech is not null;
                if (i == 0 && timeline.ContactOnSpawnFrame)
                    stun.Add(MoveStunWindow.From(span.Hit, MoveStunSource.Projectile, spawn,
                        new MoveFrameWindow(0, 0), canTech));
                stun.Add(MoveStunWindow.From(span.Hit, MoveStunSource.Projectile, spawn,
                    new MoveFrameWindow(span.FirstFrame, span.LastFrame), canTech));
            }
        }
        foreach (var grab in move.Throws)
            stun.Add(new(MoveStunSource.Throw, Window(grab.FirstActiveFrame, grab.LastActiveFrame),
                null, null, null, UntilLanding: grab.Timeline is not null));
        return data with
        {
            RecoveryUntilLanding = move.AllowedFrom == MoveAllowedStates.Airborne,
            StunWindows = Array.AsReadOnly(stun.OrderBy(s => s.OwnerFrames.First).ToArray())
        };
    }

    internal static IReadOnlyList<MoveFrameWindow> Merge(IEnumerable<MoveFrameWindow> source)
    {
        var result = new List<MoveFrameWindow>();
        foreach (var next in source.OrderBy(w => w.First).ThenBy(w => w.Last))
        {
            if (result.Count > 0 && next.First <= result[^1].Last + 1)
                result[^1] = new(result[^1].First, Math.Max(result[^1].Last, next.Last));
            else result.Add(next);
        }
        return result.AsReadOnly();
    }
}

public sealed record MoveChainSample(int Frame, string MoveId, int MoveTick,
    FighterLogicState Phase, bool Strike, bool Grab, bool Emission);

public sealed record MoveChainFrameData(string Outcome, int? ContactTick, int TotalFrames,
    int RecoveryFrames, IReadOnlyList<MoveChainSample> Samples);

/// <summary>Use the real action state machine for automatic chains. No inputs/cancels, hitstop or
/// SuperPause are invented. Contact is conditional on geometry; it is not a guaranteed hit.</summary>
public static class MoveChainFrames
{
    public static IReadOnlyList<MoveChainFrameData> Build(FighterDefinition fighter, MoveDefinition move)
    {
        if (move.AllowedFrom == MoveAllowedStates.Airborne) return Array.Empty<MoveChainFrameData>();
        var paths = new List<MoveChainFrameData> { Trace(fighter, move, "whiff", null) };
        if (move.ContactTransition is not null)
        {
            var data = MoveFrameData.From(move);
            var ticks = data.StrikeWindows.Concat(data.ThrowWindows)
                .SelectMany(w => Enumerable.Range(w.First - 1, w.Last - w.First + 1)).Distinct();
            foreach (int tick in ticks)
                paths.Add(Trace(fighter, move, "contact", tick));
        }
        return paths.AsReadOnly();
    }

    public static MoveChainFrameData Trace(FighterDefinition fighter, MoveDefinition root,
        string outcome, int? contactTick)
    {
        var samples = new List<MoveChainSample>();
        var current = new FighterActionTick(FighterLogicState.Startup, root.MoveId,
            root.StartupFrames, RecognitionState.Empty, null, MoveStartedFrame: 0);
        int confirmed = -1;
        int limit = fighter.Moves.Sum(m => m.StartupFrames + m.ActiveFrames + m.RecoveryFrames) + 1;
        for (int frame = 0; frame <= limit; frame++)
        {
            if (current.MoveId is null)
            {
                int last = samples.FindLastIndex(s => s.Strike || s.Grab || s.Emission);
                return new(outcome, contactTick, frame, last < 0 ? frame : frame - last - 1, samples.AsReadOnly());
            }
            var move = fighter.FindMoveById(current.MoveId)!;
            int active = current.MoveElapsedFrames - move.StartupFrames;
            bool inActive = current.State == FighterLogicState.Active;
            samples.Add(new(frame + 1, move.MoveId, current.MoveElapsedFrames, current.State,
                inActive && move.Attacks.Any(a => active >= a.FirstActiveFrame && active <= a.LastActiveFrame),
                inActive && move.Throws.Any(a => active >= a.FirstActiveFrame && active <= a.LastActiveFrame),
                inActive && move.Projectiles.Any(p => active == p.SpawnAtActiveFrame)));
            if (move == root && current.MoveElapsedFrames == contactTick) confirmed = frame;
            var next = FighterStateMachine.Tick(current.State, current.MoveId, current.PhaseRemainingFrames,
                default, current.Recognition, fighter, frame + 1, moveStartedFrame: current.MoveStartedFrame,
                moveElapsedFrames: current.MoveElapsedFrames + 1, hitConfirmFrame: confirmed);
            if (next.MoveId != current.MoveId) confirmed = -1;
            current = next;
        }
        throw new InvalidOperationException($"Automatic move chain does not terminate: {root.MoveId}");
    }
}
