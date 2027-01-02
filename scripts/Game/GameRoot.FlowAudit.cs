using System.Text.Json;
using Godot;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    // Read-only package evidence. Never used to advance or settle a match.
    internal void PrintFlowAudit(int render)
    {
        bool tableAudit = _trainingMoveList && OS.GetCmdlineUserArgs().Contains("--ui-move-list-audit");
        bool menuAudit = (_review is not null || _trainingMenu || _screen is Screen.MainMenu or Screen.ResourcePacks or Screen.TeamSelect or Screen.CharacterSelect or Screen.Versus or Screen.Network)
            && OS.GetCmdlineUserArgs().Contains("--ui-menu-audit");
        if (tableAudit || menuAudit)
        {
            var labels = _ui.FindChildren("*", "Label", true, false).OfType<Label>()
                .Where(label => label.IsVisibleInTree() && (!tableAudit || !_moveBody.IsAncestorOf(label) ||
                    label.GetGlobalRect().Intersects(new Rect2(27, 115, ListWidth, ListHeight))))
                .Select(label =>
            {
                int size = label.GetThemeFontSize("font_size");
                var font = label.GetThemeFont("font");
                var extent = label.AutowrapMode == TextServer.AutowrapMode.Off
                    ? font.GetStringSize(label.Text, HorizontalAlignment.Left, -1, size)
                    : font.GetMultilineStringSize(label.Text, HorizontalAlignment.Left, label.Size.X, size);
                return new { text = label.Text, size, width = label.Size.X, height = label.Size.Y,
                    neededWidth = extent.X, neededHeight = extent.Y,
                    x = label.GlobalPosition.X, y = label.GlobalPosition.Y };
            });
            GD.Print((tableAudit ? "[MoveListAudit] " : "[MenuAudit] ") +
                JsonSerializer.Serialize(new { render, labels }));
        }
        var state = _battle?.CurrentBattleState;
        (int Frame,string StateType,int Clock,int ReviewCount,int ReviewIndex,int DisplayFrame,bool ReviewVerified)? sourcePractice = _importedRound?.IsTraining==true?_importedRound.PracticeProbe():null;
        var clips = _battle?.TrainingDirector?.Recordings;
        var team = _mode == MatchMode.Team ? _battle?.CurrentTeamState : null;
        var duel = _mode != MatchMode.Team ? _battle?.CurrentMatchState : null;
        GD.Print("[FlowAudit] " + JsonSerializer.Serialize(new
        {
            render, screen = _screen.ToString(), mode = _mode.ToString(),
            mainIndex = _mainIndex, mainId = _screen == Screen.MainMenu ? MainItems()[_mainIndex].Id : null,
            stage = Stage.StageId, p1 = _sourceMatch?SourceEntry(0).Id:P1Entry.FighterId, p2 = _sourceMatch?SourceEntry(1).Id:P2Entry.FighterId,
            team1 = _p1Team.Select(i => Selectable[i].FighterId).ToArray(),
            team2 = _p2Team.Select(i => Selectable[i].FighterId).ToArray(),
            count = _sourceMatch?_importedCatalog!.Entries.Count:Selectable.Count, index1 = _sourceMatch?_importedIndices[0]:_p1Index, index2 = _sourceMatch?_importedIndices[1]:_p2Index,
            ready1 = _sourceMatch?_importedReady[0]:_p1Ready, ready2 = _sourceMatch?_importedReady[1]:_p2Ready,
            battle = _battle is not null||_importedRound!=null, paused = _importedRound?.IsPaused??_battle?.ManagedPaused,
            pauseMenu = _pauseOpen, intro = _introActive,
            pauseVisible = _hud.PauseVisible, trainingMenu = _trainingMenu, moveList = _trainingMoveList,
            pauseItems = _pauseOpen ? PauseItems() : null, pauseIndex = _pauseIndex,
            trainingRows = _trainingMenu ? TrainingRows() : null, trainingIndex = _trainingIndex,
            trainingIds = _trainingMenu ? TrainingOptions.Select(o => o.Id.ToString()).ToArray() : null,
            trainingScroll = _trainingRowScroll,
            trainingTools = _trainingTools, toolIndex = (int)_toolIndex,
            reviewCount = sourcePractice?.ReviewCount??_battle?.Replay?.Count, review = sourcePractice?.ReviewIndex>=0||_review is not null,
            reviewFrame = sourcePractice is { ReviewIndex: >= 0 } sr?sr.DisplayFrame:_review is { Index: >= 0 } r ? r.Log[r.Index].Frame.LogicFrame : (int?)null,
            reviewVerified = sourcePractice?.ReviewVerified??_review?.Verified, reviewEvent = _review?.Event.Text,
            reviewSpeed = _review is null ? (double?)null : ReviewSpeeds[_review.Speed],
            reviewPlaying = _review?.Playing, reviewBoxes = _review?.Preview.Boxes,
            netStatus = _screen == Screen.Network ? _proofStatus : null, netPicking = _networkPicking,
            netRound = _screen == Screen.Network && _proof is not null ? _proofRound + 1 : (int?)null,
            netDelay = _screen == Screen.Network ? _roomDelay : (int?)null,
            meter = _frameMeter?.IsVisibleInTree(), meterTop = _meterTop, meterScale = _meterScale,
            meterCount = _frameMeter?.History.Count, meterFrame = _frameMeter?.History.Latest.Frame,
            meterPhase = _frameMeter?.History.Latest.P1.Phase.ToString(),
            meterMarks = _frameMeter?.History.Latest.P1.Marks.ToString(),
            meterAdv = _frameMeter?.History.AdvantageP1,
            lessons = LessonsOpen, lessonRunning = LessonRunning,
            framePaused = _importedRound?.FramePaused??_battle?.FramePaused, debugBoxes = _battle?.DebugBoxesVisible,
            guardThreatBoxes = _battle?.GuardThreatBoxesVisible,
            slot = clips?.SelectedSlot, recordDirection = clips?.Current.DirectionMode.ToString(), recordFrames = clips?.Current.FrameCount,
            preview = clips?.PreviewIndex, delay = clips?.StartDelayFrames, remainingDelay = clips?.RemainingDelayFrames,
            recording = clips?.Current.Recording, playing = clips?.Current.Playing,
            playbackPaused = clips?.PlaybackPaused, loops = clips?.Current.CompletedLoops,
            moveOffset = _trainingMoveList ? Side.Offset : 0,
            moveExpanded = _trainingMoveList ? Side.Expanded : null,
            moveClosed = _trainingMoveList ? Side.Closed : null,
            moveSeat = _moveListSeat, moveCategory = _moveListCategory[_moveListSeat],
            moveScroll = _moveListScroll[_moveListSeat],
            logic = _importedRound?.Probe().Frame??_battle?.CurrentLogicFrame,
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
