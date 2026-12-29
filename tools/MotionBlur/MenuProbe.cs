using Godot;
using NewKOF.BattleCore.Presentation;
using NewKOF.Game;

namespace NewKOF.Game
{
    public sealed partial class GameRoot
    {
        internal void CheckMotionMenu(bool reset)
        {
            if (reset)
            {
                MoveSettings(1);
                MoveSettings(1);
                ConfirmSettings();
                if (GameSettings.Load() is not { RunBlurPercent: 0, HyperJumpBlurPercent: 0 })
                    throw new Exception("reset did not clear both controls");
                MoveSettings(1);
                ConfirmSettings();
                if (ShellScreen != "MainMenu") throw new Exception("back");
                return;
            }
            if (_settings is not { RunBlurPercent: 0, HyperJumpBlurPercent: 0 })
                throw new Exception("legacy settings must default off");
            Go(Screen.Settings);
            MoveSettings(-1);
            MoveSettings(-1);
            MoveSettings(-1);
            ConfirmSettings();
            AdjustSetting(-1);
            MoveSettings(-1);
            ConfirmSettings();
            AdjustSetting(1);
            if (GameSettings.Load() is not { RunBlurPercent: 70, HyperJumpBlurPercent: 50 })
                throw new Exception("independent persistence");
        }
    }
}

namespace NewKOF
{
    // The menu probe only runs inside the test runner's isolated user data path.
    public partial class MenuProbe : Node
    {
        private int _counter;
        public override void _Process(double delta)
        {
            string path = OS.GetCmdlineUserArgs().Single(a => a.StartsWith("--out="))[6..];
            if (!OS.GetUserDataDir().StartsWith(path + "/user/", StringComparison.Ordinal))
                throw new Exception("use the runner's temporary XDG_DATA_HOME");
            var game = GetNode<GameRoot>("Game");
            if (++_counter == 10) game.CheckMotionMenu(false);
            if (_counter == 20)
            {
                using var image = GetViewport().GetTexture().GetImage();
                if (image.SavePng(Path.Combine(path, "settings.png")) != Error.Ok) throw new Exception("readback");
                game.CheckMotionMenu(true);
                game.PrepareQuit();
                GD.Print("[MotionMenu] PASS");
            }
            if (_counter == 35) GetTree().Quit();
        }
    }

    public partial class MotionProbe
    {
        partial void CheckMotion()
        {
            // Replay actual adjacent poses into an isolated layer. No player events.
            var blur = new CharacterMotionBlur(100, 100);
            var body = new ColorRect { Size = new Vector2(16, 32), Visible = true };
            AddChild(body);
            void Step(int f, bool expected, bool frozen = false, int? scope = null)
            {
                var p = _frames.Single(r => r.StateAfter.Frame == f);
                if (scope != null) p = new PresentationFrame(scope.Value, p.LogicFrame, p.StateBefore, p.StateAfter, p.Events);
                blur.Observe(p, 0, frozen);
                blur.Draw(f, body, null);
                if ((body.GetNodeOrNull<ColorRect>("CharacterMotionBlur")?.Visible == true) != expected)
                    throw new Exception($"unexpected motion at F{f}");
            }
            Step(20, false);
            Step(21, true);
            Step(22, true);
            Step(22, false); // repeated commit
            Step(23, true);
            Step(21, false); // rewind
            Step(22, true);
            Step(23, false, frozen: true);
            Step(24, true);
            Step(27, false); // skipped poses
            Step(28, true);
            Step(29, false, scope: 2);
            Step(30, true, scope: 2);
            blur.Draw(29, body, null);
            if (body.GetNode<ColorRect>("CharacterMotionBlur").Visible) throw new Exception("stale drawing");
            Step(31, true, scope: 2);
            blur.Reset();
            if (body.GetNode<ColorRect>("CharacterMotionBlur").Visible) throw new Exception("reset");
            body.QueueFree();
            GD.Print("[MotionChecks] PASS");
        }
    }
}
