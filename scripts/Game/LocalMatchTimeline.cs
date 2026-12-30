using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.State;

namespace NewKOF.Game;

// The same observer checks the offline pass and the on-screen pass. No file state
// is restored into the match. The only imported gameplay values are FrameInputs.
internal sealed class LocalMatchTimeline(LocalMatchHeader header, LocalMatchFile? playback = null) : IInputSource
{
    private readonly List<LocalMatchRound> _rounds = [];
    private readonly List<LocalMatchFrame> _frames = [];
    private int _roundNumber;
    private int _count;
    private FrameInput[] _opening = [];
    private LocalMatchRound? _expected;

    public LocalMatchFile? Completed { get; private set; }
    public FrameInput? LastInput { get; private set; }
    public int Total { get; private set; }
    public int RemainingInRound => _expected is null ? 0 : _expected.Frames.Length - _count;

    public void BeginRound(int number, FrameInput[] opening)
    {
        if (number != _roundNumber + 1 || number > header.MaxRounds || opening.Length > 11 ||
            Completed is not null || _frames.Count != 0 ||
            playback is not null && number > playback.Rounds.Length)
            throw new InvalidDataException("Unexpected round boundary.");
        _roundNumber = number;
        _count = 0;
        _opening = opening;
        _expected = playback?.Rounds[number - 1];
        LastInput = null;
    }

    public FrameInput Prepare(int frame)
    {
        if (_expected is null || _count >= _expected.Frames.Length ||
            _expected.Frames[_count].Input.Frame != frame)
            throw new InvalidDataException("No recorded input at this step.");
        return _expected.Frames[_count].Input;
    }

    public void Commit(FrameInput input) => LastInput = input;

    // Called inside MatchSession's per-commit callback, after input commit and
    // scoring. The last event or input for a render batch cannot replace this.
    public byte[] Observe(PresentationFrame frame, FrameInput input, MatchState score, FrameInput effective)
    {
        if (frame.Scope != _roundNumber || score.RoundNumber != _roundNumber ||
            frame.LogicFrame != input.Frame || input.Frame != effective.Frame ||
            input.Frame != _opening.Length + _count ||
            _count >= LocalMatchFile.MaxFramesPerRound || Completed is not null)
            throw new InvalidDataException("Noncontiguous match input.");
        var digest = Digest(frame, input, score, _count == 0 ? _opening : null, effective);
        _count++;
        Total++;
        bool ended = score.Phase is MatchPhase.BetweenRounds or MatchPhase.MatchFinished;
        if (playback is not null)
        {
            if (_expected is null || _count > _expected.Frames.Length ||
                ended != (_count == _expected.Frames.Length) ||
                ended && (score.Phase == MatchPhase.MatchFinished) != (_roundNumber == playback.Rounds.Length))
                throw new InvalidDataException("Recorded and simulated match lengths differ.");
            var expected = _expected.Frames[_count - 1];
            if (expected.Input != input || !digest.AsSpan().SequenceEqual(expected.Digest))
                throw new InvalidDataException("Replay diverged.");
        }
        else
        {
            _frames.Add(new(input, digest));
            if (ended)
            {
                _rounds.Add(new(_opening, _frames.ToArray()));
                _frames.Clear();
                if (score.Phase == MatchPhase.MatchFinished)
                    Completed = new(header, _rounds.ToArray());
            }
        }
        return digest;
    }

    // BattleCheckpoint includes hidden command buffers and latches omitted by
    // ordinary JSON. Its bytes are hashed locally, never stored or deserialized.
    internal static byte[] Digest(PresentationFrame frame, FrameInput input, MatchState score,
        FrameInput[]? opening, FrameInput effective)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(new { frame.Scope, input, opening, score, frame.Events }));
        // The KO outro can mask a held input. Preserve the submitted levels,
        // and bind the effective input too whenever the simulation masks it.
        if (input != effective) hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(effective));
        if (opening is not null)
            hash.AppendData(BattleCheckpoint.Write(frame.StateBefore));
        hash.AppendData(BattleCheckpoint.Write(frame.StateAfter));
        // A trade at birth leaves no projectile in either checkpoint. Bind the
        // ordered, confirmed cues once in the local file only. No cue means
        // exactly the original NKMR v1 bytes, with no extension marker.
        if (frame.ProjectileRemovals is { Count: > 0 } removals)
        {
            hash.AppendData("PRM1"u8);
            hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(removals.Select(c => new
            {
                c.ProjectileId, c.DefinitionOwner, c.TypeId, X = c.X.RawValue, Y = c.Y.RawValue,
                c.Left, c.Reason, c.FlightAge, c.FreezeDuringSuperPause,
                c.Animations.Flight, c.Animations.Hit, c.Animations.Remove, c.Animations.Cancel
            })));
        }
        return hash.GetHashAndReset();
    }
}
