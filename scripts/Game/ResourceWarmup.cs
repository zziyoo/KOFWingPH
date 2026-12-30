using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.Game;

/// <summary>
/// Background ResourceLoader warm-up used by menus and the VS screen.
/// Requests run off the main thread; gameplay still loads synchronously as a fallback,
/// so resources that are not ready yet never change behaviour or deterministic frames.
/// Disable with <c>--no-preload</c> for A/B comparisons.
/// </summary>
internal static class ResourceWarmup
{
    private static readonly bool Disabled = OS.GetCmdlineUserArgs().Contains("--no-preload");
    private static readonly HashSet<string> Requested = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> Pending = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Resource> Retained = new(StringComparer.Ordinal);
    private static readonly HashSet<string> WaitingFighterAudio = new(StringComparer.Ordinal);
    private static readonly HashSet<string> RequestedFighterAudio = new(StringComparer.Ordinal);
    private static readonly string[] BattleAudio =
    {
        "res://data/audio/battle/hit.wav",
        "res://data/audio/battle/guard.wav",
        "res://data/audio/battle/explosion.wav",
        "res://data/audio/battle/fight.wav",
        "res://data/audio/battle/round.wav",
        "res://data/audio/battle/ko.wav",
        "res://data/audio/battle/super-flash.wav",
        "res://data/audio/battle/max-burst.wav",
        "res://data/audio/bgm/battle-dawn.mp3",
        "res://data/audio/ui/confirm.wav",
        "res://data/audio/ui/move.wav",
        "res://data/audio/ui/back.wav",
    };
    private static readonly string[] SuperSparkAtlases =
    {
        "res://data/effects/kofxi-super-sparks/blue-violet.png",
        "res://data/effects/kofxi-super-sparks/red.png",
        "res://data/effects/kofxi-super-sparks/gold.png",
    };

    public static int PendingCount => Pending.Count;

    public static void Request(string path, string typeHint = "")
    {
        if (Disabled || string.IsNullOrEmpty(path) || Requested.Contains(path))
            return;
        Requested.Add(path);
        if (!ResourceLoader.Exists(path))
            return;
        long started = PerfProbe.Begin();
        Error error = ResourceLoader.LoadThreadedRequest(path, typeHint, useSubThreads: true,
            cacheMode: ResourceLoader.CacheMode.Reuse);
        if (error == Error.Ok)
            Pending[path] = typeHint;
        PerfProbe.End("warmup-request", started, $"path={path} error={error}");
    }

    // A VS screen owns its scene requests only until the battle takes over.
    // Large scene resources must not accumulate in the menu cache across matches.
    public static PackedScene? TakeScene(string path)
    {
        Requested.Remove(path);
        if (Pending.Remove(path))
            return ResourceLoader.LoadThreadedGet(path) as PackedScene;
        if (Retained.Remove(path, out var resource))
            return resource as PackedScene;
        return ResourceLoader.Load<PackedScene>(path);
    }

    public static void WarmCommon()
    {
        foreach (string path in BattleAudio)
            Request(path);
        foreach (string path in SuperSparkAtlases)
            Request(path, "Texture2D");
        WarmSimulationJit();
    }

    private static Task? _jitTask;

    /// <summary>
    /// Run one throwaway BattleCore session off the main thread so the .NET JIT for the
    /// first real logic tick does not land inside the first unpaused battle frame.
    /// </summary>
    public static void WarmSimulationJit()
    {
        if (Disabled || _jitTask is not null)
            return;
        _jitTask = Task.Run(() =>
        {
            try
            {
                var roster = NewKOF.BattleCore.Combat.DemoRoster.CreateKaiVsRei();
                var rules = new NewKOF.BattleCore.Match.MatchRules(
                    roundsToWin: 1, maxRounds: 1, roundTimeSeconds: 99, enableTimeout: false);
                var session = new NewKOF.BattleCore.Match.MatchSession(rules, (_, _) => roster);
                session.SelectFighters("Kai", "Rei");
                session.StartMatch();
                for (int i = 0; i < 12; i++)
                    session.Advance(1.0 / 60.0);
                PerfProbe.Mark("simulation-jit-warm");
            }
            catch
            {
                // Warm-up only; the real match still runs normally if this fails.
            }
        });
    }

    internal static readonly bool FirstMoveEnabled = !Disabled &&
        !OS.GetCmdlineUserArgs().Contains("--no-first-move-warmup");
    private static Task<string>? _moveTask;
    private static bool _moveWarmed;

    // The neutral demo above never exercises attack selection, spawn or contact.
    // JIT code is process-wide: one bounded pass, no per-roster or stage cache.
    // Only immutable definitions cross the thread boundary. Never await this on entry.
    internal static void WarmFirstMove(FighterDefinition p1, FighterDefinition p2,
        StageDefinition stage, float halfDistance)
    {
        if (!FirstMoveEnabled || _moveWarmed || _moveTask != null) return;
        _moveTask = Task.Run(() =>
        {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            var roster = new FightRoster(p1, p2, usePlayerRecoveryRules: true);
            var distance = FixedPoint.FromRaw((long)(halfDistance * FixedPoint.Scale));
            FighterState Seat(int seat) =>
                FighterState.Create(seat, 1000, 0, seat == 0 ? Facing.Right : Facing.Left) with
                {
                    PositionX = seat == 0 ? -distance : distance,
                    DamageScript = roster.Fighter(seat).DamageRules == null ? default :
                        DamageScriptState.FromSeed(DamageScriptState.DefaultSeed, seat)
                };
            var feedback = new FeedbackDirector();
            var visuals = new ProjectileVisuals();
            var session = new MatchSession(new MatchRules(1, 1, 99, enableTimeout: false),
                (_, _) => roster, _ => new BattleState(0, [Seat(0), Seat(1)], BattleState.CurrentStateVersion),
                framePresented: frame =>
                {
                    visuals.Observe(frame.StateAfter);
                    foreach (var e in frame.Events) feedback.TryConsume(frame.Scope, e, out _);
                }, stageFactory: _ => stage, roundEndOutro: true);
            session.SelectFighters(p1.FighterId, p2.FighterId);
            session.StartMatch();
            // One ordinary quarter-circle punch. With other command sets this can
            // resolve to a normal or whiff. Do not force a move or synthesize a hit.
            for (int tick = 0; tick < 48 && session.State.IsRoundLive; tick++)
            {
                var input = tick switch
                {
                    < 3 => Down, < 6 => Down | Right, 6 => Right, 7 => Right | LightPunch, _ => None
                };
                session.RoundInputBuffer.Sample(input, None);
                session.Advance(FixedStepScheduler.FixedStepSeconds);
            }
            var last = session.CurrentBattleState!;
            return $"p1={p1.FighterId} p2={p2.FighterId} ticks={last.Frame} hp={last.Fighter(1).Health} " +
                $"workerMs={System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds:F3} " +
                $"workerBytes={GC.GetAllocatedBytesForCurrentThread() - bytes}";
        });
    }

    public static void WarmFighter(string? visualId)
    {
        if (string.IsNullOrEmpty(visualId) || !NewKOF.BattleCore.Presentation.SpriteBinding.ValidId(visualId))
            return;
        NewKOF.MugenSpriteVisual.Prefetch(visualId);
        if (!Disabled && RequestedFighterAudio.Add(visualId))
            WaitingFighterAudio.Add(visualId);
        string[] roots = { "res://data/characters/", "res://data/imported-characters/" };
        string? directory = null;
        foreach (string root in roots)
        {
            string candidate = $"{root}{visualId}/";
            if (Godot.FileAccess.FileExists(candidate + "manifest.json"))
            {
                directory = candidate;
                break;
            }
        }
        if (directory is null)
            return;
        for (int page = 0; page < 16; page++)
        {
            string path = $"{directory}atlas-{page:000}.png";
            if (ResourceLoader.Exists(path, "Texture2D"))
                Request(path, "Texture2D");
        }
    }

    public static void WarmStage(StageRuntime? stage)
    {
        if (stage is null)
            return;
        if (!string.IsNullOrEmpty(stage.ThumbnailPath))
            Request(stage.ThumbnailPath, "Texture2D");
        foreach (StageLayer layer in stage.Layers)
        {
            if (!string.IsNullOrEmpty(layer.SpritePath))
                Request(layer.SpritePath, "Texture2D");
            foreach (StageFrame frame in layer.Frames)
                if (!string.IsNullOrEmpty(frame.SpritePath))
                    Request(frame.SpritePath, "Texture2D");
        }
    }

    public static void Poll()
    {
        if (_moveTask is { IsCompleted: true } move)
        {
            _moveTask = null;
            _moveWarmed = move.IsCompletedSuccessfully;
            // Observe failures without failing the real battle. A later VS can retry.
            PerfProbe.Mark("first-move-warm", _moveWarmed ? move.Result :
                $"skipped={move.Exception?.GetBaseException().GetType().Name}");
        }
        foreach (string visual in WaitingFighterAudio.ToArray())
        {
            if (NewKOF.MugenSpriteVisual.PrefetchedAudio(visual) is not { } paths) continue;
            foreach (string path in paths) Request(path, "AudioStream");
            WaitingFighterAudio.Remove(visual);
            PerfProbe.Mark("fighter-audio-warm", $"visual={visual} samples={paths.Count}");
        }
        if (Pending.Count == 0)
            return;
        List<string>? done = null;
        foreach (string path in Pending.Keys)
        {
            ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(path);
            if (status == ResourceLoader.ThreadLoadStatus.InProgress)
                continue;
            long started = PerfProbe.Begin();
            Resource? resource = ResourceLoader.LoadThreadedGet(path);
            if (resource is not null)
                Retained[path] = resource;
            PerfProbe.End("warmup-finalize", started,
                $"path={path} status={status} cached={ResourceLoader.HasCached(path)} resource={resource?.GetType().Name ?? "-"}");
            (done ??= new List<string>()).Add(path);
        }
        if (done is null)
            return;
        foreach (string path in done)
            Pending.Remove(path);
    }
}
