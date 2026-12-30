using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.State;

namespace NewKOF.AiExchange;

public sealed record Duel(string P1, string P2, int Seconds = 15, DateOnly? ValidThrough = null);
public readonly record struct CommittedInput(int Round, FrameInput Input);
public sealed record MatchResult(int Rounds, int P1Wins, int P2Wins, MatchOutcome Outcome,
    int Frames, int Events, int Restores, int RestoredFrames);

// Only public, committed state. Coordinates and velocities are Q16.16 world values.
// In particular, no current input, recognition buffer, policy plan or PRNG state.
public sealed record FighterView(string Fighter, int Wins, int Health, int Power, long X, long Y,
    long Vx, long Vy, int Facing, int LogicState, int Hitstop, int Projectiles);
public sealed record Observation(int Round, int Frame, int Timer, FighterView Self, FighterView Opponent);
public sealed record ImitationExample(Observation Observation, InputBits Action);
public sealed record Transition(Observation Observation, InputBits Action, Observation Next,
    int Dealt, int Taken, bool RoundEnded, bool MatchEnded, RoundEndReason Reason, int RoundResult, int MatchResult);

public interface IImitationSource
{
    IEnumerable<ImitationExample> Imitation(int seat);
}

/// <summary>Consumers choose the reward and reset at round boundaries.</summary>
public interface ITransitionSource
{
    IEnumerable<Transition> Reinforcement(int seat);
}

internal sealed record Views(int Timer, FighterView P1, FighterView P2)
{
    public static Views From(BattleState state, MatchState match)
    {
        FighterView View(int seat)
        {
            var f = state.Fighter(seat);
            return new(seat == 0 ? match.P1FighterId! : match.P2FighterId!,
                seat == 0 ? match.P1Wins : match.P2Wins, f.Health, f.Power,
                f.PositionX.RawValue, f.PositionY.RawValue, f.VelocityX.RawValue, f.VelocityY.RawValue,
                (int)f.Facing, (int)f.LogicState, f.HitstopRemainingFrames,
                state.Projectiles.Count(p => p.OwnerFighterId == seat));
        }
        return new(state.RoundTimerRemainingFrames!.Value, View(0), View(1));
    }

    public Observation For(int seat, int round, int frame) => seat switch
    {
        0 => new(round, frame, Timer, P1, P2),
        1 => new(round, frame, Timer, P2, P1),
        _ => throw new ArgumentOutOfRangeException(nameof(seat))
    };
}

internal sealed record FrameRow(int Round, FrameInput Input, Views Before, int Events,
    string StateSha256, string EventSha256);
internal sealed record Step(FrameRow Row, Views After, RoundEndReason Reason, MatchOutcome Outcome);

/// <summary>Created only after a complete, scored duel. No mutable core state escapes.</summary>
public sealed class VerifiedMatch : IImitationSource, ITransitionSource
{
    private readonly Header _header;
    private readonly Step[] _steps;
    public IReadOnlyList<CommittedInput> Inputs { get; }
    public MatchResult Result { get; }

    internal VerifiedMatch(Header header, Step[] steps, MatchResult result)
    {
        _header = header;
        _steps = steps;
        Result = result;
        Inputs = Array.AsReadOnly(steps.Select(t => new CommittedInput(t.Row.Round, t.Row.Input)).ToArray());
    }

    public byte[] Encode() => Wire.Encode(_header, _steps, Result);

    public IEnumerable<ImitationExample> Imitation(int seat)
    {
        foreach (var step in _steps)
        {
            var row = step.Row;
            yield return new(row.Before.For(seat, row.Round, row.Input.Frame), row.Input.ForPlayer(seat));
        }
    }

    public IEnumerable<Transition> Reinforcement(int seat)
    {
        foreach (var step in _steps)
        {
            var row = step.Row;
            var obs = row.Before.For(seat, row.Round, row.Input.Frame);
            var next = step.After.For(seat, row.Round, row.Input.Frame + 1);
            yield return new(obs, row.Input.ForPlayer(seat), next,
                obs.Opponent.Health - next.Opponent.Health, obs.Self.Health - next.Self.Health,
                step.Reason != RoundEndReason.None, step.Outcome != MatchOutcome.None, step.Reason,
                next.Self.Wins - obs.Self.Wins - (next.Opponent.Wins - obs.Opponent.Wins),
                step.Outcome switch
                {
                    MatchOutcome.P1Win => seat == 0 ? 1 : -1,
                    MatchOutcome.P2Win => seat == 1 ? 1 : -1,
                    _ => 0
                });
        }
    }
}
