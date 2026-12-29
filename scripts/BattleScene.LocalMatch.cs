using System.Security.Cryptography;
using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.Game;

namespace NewKOF;

public partial class BattleScene
{
    private LocalMatchFile? _playback;
    private LocalMatchHeader? _recordHeader;
    private LocalMatchTimeline? _timeline;
    private bool _localAudit;
    private bool _singleReplayStep;
    private double _roundHold;
    private uint _duelSeed;

    internal bool IsMatchPlayback => _playback is not null;
    internal bool CheckingMatch { get; private set; }
    internal bool LocalMatchError { get; private set; }
    internal bool ReplayConfigMismatch { get; private set; }
    internal int PlaybackSpeed { get; private set; } = 1;
    internal int ReplayPosition => _timeline?.Total ?? 0;
    internal int ReplayLength { get; private set; }
    internal LocalMatchFile? FinalRecording => _timeline?.Completed;

    // Set before constructing the roster and opening state. The replay's buffer
    // setting belongs to this scene only. Never write it back to GameSettings.
    internal void SetReplaySource(LocalMatchFile file) => _playback = file;

    internal void AttachLocalMatch(RosterEntry p1, RosterEntry p2, StageRuntime stage)
    {
        if (TeamActive || _trainingMode || _managedP2Ai || !_managed || p1.Hidden || p2.Hidden ||
            _isolatedObjectPlan is not null || UsesResearchReplayArgs() ||
            ArgValue("--hp") is not null || ArgValue("--power") is not null ||
            _duelRoster is not { } roster || !roster.UsePlayerRecoveryRules ||
            !ReferenceEquals(roster.Player1, p1.CatalogEntry.Definition) ||
            !ReferenceEquals(roster.Player2, p2.CatalogEntry.Definition))
        {
            LocalMatchError = true;
            return;
        }

        var header = new LocalMatchHeader(p1.FighterId, p2.FighterId, stage.StageId, "",
            _duelSeed, _rules.RoundsToWin, _rules.MaxRounds, _rules.RoundTimeSeconds,
            roster.ActionBufferFramesOverride);
        var bounds = stage.Definition;
        var configuration = JsonSerializer.SerializeToUtf8Bytes(new
        {
            header, p1Data = p1.CombatDigest, p2Data = p2.CombatDigest,
            p1Tech = roster.AirTechAnimationFramesFor(0), p2Tech = roster.AirTechAnimationFramesFor(1),
            stage.StartHalfDistance, left = bounds.MinX.RawValue, right = bounds.MaxX.RawValue,
            floor = bounds.GroundY.RawValue, minimum = bounds.MinimumFighterSeparation.RawValue,
            maximum = bounds.MaximumFighterSeparation?.RawValue
        });
        header = header with { Configuration = Convert.ToHexString(SHA256.HashData(configuration)) };
        _localAudit = HasArg("--local-match-audit") && HasArg("--ui-flow-audit") &&
            OS.GetCmdlineUserArgs().Any(arg => arg.StartsWith("--ui-key=", StringComparison.Ordinal));
        if (_playback is null)
        {
            _recordHeader = header;
            _timeline = new(header);
            return;
        }
        if (_playback.Header != header)
        {
            ReplayConfigMismatch = true;
            LocalMatchError = true;
            return;
        }

        ReplayLength = _playback.Rounds.Sum(r => r.Frames.Length);
        CheckingMatch = true;
        _timeline = new(header, _playback);
        PrimeReplayRound();
    }

    private void CaptureOpening(FrameInput[] samples)
    {
        if (_timeline is null || IsMatchPlayback) return;
        // PrimeOpeningInputs renumbers the last eleven intro samples starting
        // at zero, without decrementing the round timer or producing events.
        try
        {
            _timeline.BeginRound(_match.State.RoundNumber,
                samples.Select((input, i) => input with { Frame = i }).ToArray());
        }
        catch (InvalidDataException)
        {
            LocalMatchError = true;
            _timeline = null;
        }
    }

    private void ObserveDuelFrame(PresentationFrame frame)
    {
        if (_timeline is not null)
        {
            try
            {
                var input = (IsMatchPlayback ? _timeline.LastInput : _match.RoundInputBuffer.LastInput)
                    ?? throw new InvalidDataException("Missing committed frame.");
                var effective = _match.CurrentRound?.LastCommittedStep?.Input
                    ?? throw new InvalidDataException("Missing simulation commit.");
                var digest = _timeline.Observe(frame, input, _match.State, effective);
                if (_localAudit && !CheckingMatch && input != effective)
                    GD.Print($"[LocalMatchMasked] round={frame.Scope} frame={frame.LogicFrame} " +
                        $"effective={(int)effective.Player1},{(int)effective.Player2}");
                if (_localAudit && !CheckingMatch)
                    GD.Print($"[LocalMatchStep] round={frame.Scope} frame={frame.LogicFrame} " +
                        $"input={(int)input.Player1},{(int)input.Player2} digest={Convert.ToHexString(digest)} " +
                        $"events={string.Join(',', frame.Events.Select(e => e.Type))}");
            }
            catch (Exception e) when (!IsMatchPlayback && MatchDataFailure(e))
            {
                // A recording limit or codec failure must never fault live play.
                LocalMatchError = true;
                _timeline = null;
            }
        }
        if (!CheckingMatch) _frameBuffer.Enqueue(frame);
    }

    private static bool MatchDataFailure(Exception e) => e is InvalidDataException or InvalidOperationException
        or ArgumentException or NotSupportedException or JsonException or OverflowException;

    private void PrimeReplayRound()
    {
        var round = _match.State.RoundNumber;
        if (round < 1 || round > _playback!.Rounds.Length) throw new InvalidDataException("Missing round.");
        var samples = _playback.Rounds[round - 1].Opening;
        _timeline!.BeginRound(round, samples);
        _match.CurrentRound!.PrimeOpeningInputs(samples, _match.RoundInputBuffer);
    }

    // Do a complete independent run before showing any imported gameplay.
    // Yield to the UI frequently so even a long file can be cancelled.
    private void CheckReplayBatch()
    {
        try
        {
            for (int i = 0; i < 90; i++)
            {
                if (_match.State.Phase == MatchPhase.BetweenRounds)
                {
                    CaptureCarryPower();
                    _match.StartNextRound();
                    _match.CurrentRound!.Scheduler.Pause();
                    PrimeReplayRound();
                }
                _match.StepExact(1, _timeline!);
                if (_match.State.Phase != MatchPhase.MatchFinished) continue;
                if (ReplayPosition != ReplayLength) throw new InvalidDataException("Incomplete replay.");
                CheckingMatch = false;
                RestartPlayback();
                return;
            }
        }
        catch (Exception e) when (MatchDataFailure(e))
        {
            LocalMatchError = true;
        }
    }

    internal void RestartPlayback()
    {
        if (_playback is null || CheckingMatch || LocalMatchError) return;
        PlaybackSpeed = 1;
        _singleReplayStep = false;
        _roundHold = 0;
        _carryPowerP1 = _carryPowerP2 = 0;
        _feedback.Reset();
        _combatClock?.Reset();
        _timeline = new(_playback.Header, _playback);
        CreateDuelSession(_stageRuntime!.Definition);
        _match.SelectFighters(_playback.Header.Player1, _playback.Header.Player2);
        _match.StartMatch();
        BindDuelRound();
        SetManagedPaused(true);
        PrimeReplayRound();
        SetManagedPaused(false);
    }

    internal void ControlPlayback(Key key)
    {
        if (_playback is null || CheckingMatch || LocalMatchError) return;
        if (key == Key.Home) RestartPlayback();
        else if (_match.State.Phase != MatchPhase.MatchFinished)
        {
            if (key == Key.F5) PlaybackSpeed = PlaybackSpeed == 4 ? 1 : PlaybackSpeed * 2;
            if (key == Key.F3) SetManagedPaused(!_paused);
            if (key == Key.F10)
            {
                SetManagedPaused(true);
                _singleReplayStep = true;
            }
        }
    }

    private int AdvancePlayback(ref double delta)
    {
        try
        {
            bool single = _singleReplayStep;
            _singleReplayStep = false;
            delta = single ? FixedStepScheduler.FixedStepSeconds : _paused ? 0 : delta * PlaybackSpeed;
            if (delta == 0 || _match.State.Phase == MatchPhase.MatchFinished) return 0;
            if (_match.State.Phase == MatchPhase.BetweenRounds)
            {
                _roundHold += delta;
                if (!single && _roundHold < 1) return 0;
                _roundHold = 0;
                SetManagedPaused(false);
                StartNextManagedRound();
                SetManagedPaused(true);
                PrimeReplayRound();
                SetManagedPaused(single);
            }
            if (!single)
            {
                // A fast-forward batch may straddle the end of a round. Don't
                // send time for the next round to the outgoing scheduler.
                delta = Math.Min(delta, _timeline!.RemainingInRound * FixedStepScheduler.FixedStepSeconds);
                return _match.Advance(delta, _timeline);
            }
            _match.StepExact(1, _timeline!);
            return 1;
        }
        catch (Exception e) when (MatchDataFailure(e))
        {
            _frameBuffer.Clear();
            LocalMatchError = true;
            return 0;
        }
    }
}
