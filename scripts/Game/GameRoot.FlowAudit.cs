using System.Text.Json;
using Godot;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    // Read-only package evidence. Never used to advance or settle a match.
    internal void PrintFlowAudit(int render)
    {
        var state = _battle?.CurrentBattleState;
        var team = _mode == MatchMode.Team ? _battle?.CurrentTeamState : null;
        var duel = _mode != MatchMode.Team ? _battle?.CurrentMatchState : null;
        GD.Print("[FlowAudit] " + JsonSerializer.Serialize(new
        {
            render, screen = _screen.ToString(), mode = _mode.ToString(),
            stage = Stage.StageId, p1 = P1Entry.FighterId, p2 = P2Entry.FighterId,
            team1 = _p1Team.Select(i => Selectable[i].FighterId).ToArray(),
            team2 = _p2Team.Select(i => Selectable[i].FighterId).ToArray(),
            count = Selectable.Count, index1 = _p1Index, index2 = _p2Index,
            ready1 = _p1Ready, ready2 = _p2Ready,
            battle = _battle is not null, paused = _battle?.ManagedPaused,
            pauseMenu = _pauseOpen, intro = _introActive,
            logic = _battle?.CurrentLogicFrame,
            phase = team?.Phase.ToString() ?? duel?.Phase.ToString(),
            round = team?.BoutNumber ?? duel?.RoundNumber,
            reason = team?.LastBoutReason.ToString() ?? duel?.CurrentRoundReason.ToString(),
            wins1 = duel?.P1Wins, wins2 = duel?.P2Wins,
            active1 = team?.P1?.ActiveSlot, active2 = team?.P2?.ActiveSlot,
            remaining1 = team?.P1?.RemainingCount, remaining2 = team?.P2?.RemainingCount,
            timer = state?.RoundTimerRemainingFrames,
            health = state?.Fighters.Select(f => f.Health).ToArray(),
            power = state?.Fighters.Select(f => f.Power).ToArray(),
            nodes = GetTree().GetNodeCount(),
            memory = OS.GetStaticMemoryUsage(),
        }));
    }
}
