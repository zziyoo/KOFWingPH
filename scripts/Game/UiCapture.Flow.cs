using Godot;

namespace NewKOF.Game;

public sealed partial class UiCapture
{
    private string? _flowScenario;
    private int _flowStep;
    private int _flowWait;
    private bool _flowStarted;
    private int _flowNavigation;

    private void FlowTap(Key key)
    {
        SendKey(key, true);
        _autoUps.Add(key);
    }

    private void FlowSeat(int seat) => FlowTap(InputBindings.Current.Keys(seat, FightAction.LightPunch)[0]);

    private void FlowMark(GameRoot game, string label)
    {
        GD.Print($"[FlowCheckpoint] {label}");
        game.PrintFlowAudit(_frame);
    }

    // All navigation uses real input events and the normal menu/battle paths.
    private void DriveFlow(GameRoot game)
    {
        if (!_flowStarted)
        {
            if (game.ShellScreen != "Battle") return;
            _autoStartConsumed = true;
            _flowStarted = true;
            FlowMark(game, "entry");
        }
        if (++_flowWait < 20) return;
        _flowWait = 0;
        bool training = _autoStart == "training";
        if (_flowScenario == "pause")
        {
            switch (_flowStep)
            {
                case 0:
                    if (game.CurrentLogicFrame < 90) return;
                    FlowMark(game, "live"); FlowTap(Key.Escape); break;
                case 1: FlowTap(Key.Down); break;
                case 2: if (training) FlowTap(Key.Down); break;
                case 3: FlowTap(Key.Enter); FlowMark(game, "restart-request"); break;
                case 4:
                    if (game.CurrentLogicFrame < 90) return;
                    FlowMark(game, "restarted"); FlowTap(Key.Escape); break;
                case 5: FlowTap(Key.Down); break;
                case 6: FlowTap(Key.Down); break;
                case 7: if (training) FlowTap(Key.Down); break;
                case 8: FlowTap(Key.Enter); break;
                case 9:
                    FlowMark(game, "nav-" + _flowNavigation);
                    if (_flowNavigation < 4)
                    {
                        SendP1Tap(_flowNavigation is 0 or 3 ? FightAction.Left : FightAction.Right);
                        _flowNavigation++;
                        return;
                    }
                    FlowMark(game, "reselect"); FlowSeat(0); break;
                case 10: if (_autoStart != "cpu") FlowSeat(1); break;
                case 11: FlowMark(game, "stage"); FlowTap(Key.Escape); break;
                case 12: FlowMark(game, "stage-back"); FlowSeat(0); break;
                case 13: if (_autoStart != "cpu") FlowSeat(1); break;
                case 14: FlowTap(Key.Left); break;
                case 15: FlowMark(game, "new-stage"); FlowTap(Key.Enter); break;
                case 16:
                    if (game.ShellScreen != "Battle" || game.CurrentLogicFrame < 90) return;
                    FlowMark(game, "reentered"); FlowTap(Key.Escape); break;
                case 17: FlowTap(Key.Down); break;
                case 18: FlowTap(Key.Down); break;
                case 19: FlowTap(Key.Down); break;
                case 20: FlowTap(Key.Down); break;
                case 21: if (training) FlowTap(Key.Down); break;
                case 22: FlowTap(Key.Enter); break;
                default: FlowMark(game, "main"); FinishFlow(); return;
            }
        }
        else
        {
            int choice = _flowScenario switch { "result-reselect" => 1, "result-main" => 2, _ => 0 };
            switch (_flowStep)
            {
                case 0:
                    if (game.ShellScreen != "Results") return;
                    FlowMark(game, "results"); break;
                case 1: if (choice >= 1) FlowTap(Key.Down); break;
                case 2: if (choice >= 2) FlowTap(Key.Down); break;
                case 3: FlowTap(Key.Enter); break;
                case 4:
                    FlowMark(game, "result-destination");
                    if (choice == 2) { FinishFlow(); return; }
                    if (choice == 1) FlowSeat(0);
                    break;
                case 5: if (choice == 1 && _autoStart != "cpu") FlowSeat(1); break;
                case 6: if (choice == 1) FlowTap(Key.Enter); break;
                default:
                    if (game.ShellScreen != "Battle" || game.CurrentLogicFrame < 30) return;
                    FlowMark(game, "next-live"); FinishFlow(); return;
            }
        }
        _flowStep++;
    }

    private void FinishFlow()
    {
        GD.Print("[FlowScenario] complete");
        _flowScenario = null;
        _quitFrame = _frame + 30;
    }
}
