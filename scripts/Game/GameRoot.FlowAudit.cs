using System.Text.Json;
using Godot;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    // Read-only package evidence. Never used to advance or settle a match.
    internal void PrintFlowAudit(int render)
    {
        if (_trainingMoveList && OS.GetCmdlineUserArgs().Contains("--ui-move-list-audit"))
        {
            var labels = _ui.FindChildren("*", "Label", true, false).OfType<Label>().Select(label =>
            {
                int size = label.GetThemeFontSize("font_size");
                var extent = label.GetThemeFont("font").GetStringSize(label.Text, HorizontalAlignment.Left, -1, size);
                return new { text = label.Text, size, width = label.Size.X, height = label.Size.Y,
                    neededWidth = extent.X, neededHeight = extent.Y,
                    x = label.GlobalPosition.X, y = label.GlobalPosition.Y };
            });
            GD.Print("[MoveListAudit] " + JsonSerializer.Serialize(new { render, labels }));
        }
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
            pauseVisible = _hud.PauseVisible, trainingMenu = _trainingMenu, moveList = _trainingMoveList,
            pauseItems = _pauseOpen ? PauseItems() : null, pauseIndex = _pauseIndex,
            trainingRows = _trainingMenu ? TrainingRows() : null, trainingIndex = _trainingIndex,
            moveSeat = _moveListSeat, moveCategory = _moveListCategory[_moveListSeat],
            moveScroll = _moveListScroll[_moveListSeat],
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
            x = state?.Fighters.Select(f => f.PositionX.ToDouble()).ToArray(),
            y = state?.Fighters.Select(f => f.PositionY.ToDouble()).ToArray(),
            clips = state is null ? null : new[] { _battle?.PresentedClip(0), _battle?.PresentedClip(1) },
            nodes = GetTree().GetNodeCount(),
            memory = OS.GetStaticMemoryUsage(),
        }));
    }
}
