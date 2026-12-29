// Opt-in: dotnet build NewKOF.csproj -p:NewKofInputAcceptance=true
// godot --headless --path . res://tests/GodotHudAcceptance/TerryInputProbe.tscn -- --power=1000 --sim-pad
// On Windows omit --headless and replace --sim-pad with --native-keys for WM_KEYDOWN/UP.
using Godot;
using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;

public partial class TerryInputProbe : Node
{
    private enum Device { Keyboard, PhysicalOnly, Pad }
    private enum Response { Wave, ExpiredWave, ReplacePunchWithKick, UnqueuedGeyser }
    private BattleScene _battle = null!;
    private Device _device;
    private int _cases, _steps;
    private readonly TrainingMeterHistory _meter = new();
    private readonly List<string> _errors = [];

    // Independent expectations for the standard layout. The digit notation is relative
    // to each seat's starting facing. Lowercase attack letters select P2's alternate keys.
    private const string Symbols = "4268ABCDXYZ";
    private static readonly Key[][] Keys =
    [
        [Key.A, Key.S, Key.D, Key.W, Key.J, Key.U, Key.K, Key.I, Key.O, Key.P, Key.H],
        [Key.Right, Key.Down, Key.Left, Key.Up, Key.Kp1, Key.Kp4, Key.Kp2, Key.Kp5,
            Key.L, Key.Apostrophe, Key.Kp3]
    ];
    private static readonly Key[] Alternate = [Key.Comma, Key.Slash, Key.Period, Key.Semicolon];
    private static readonly JoyButton[][] Pads =
    [
        [JoyButton.DpadLeft, JoyButton.DpadDown, JoyButton.DpadRight, JoyButton.DpadUp,
            JoyButton.A, JoyButton.X, JoyButton.B, JoyButton.Y,
            JoyButton.LeftShoulder, JoyButton.RightShoulder, JoyButton.LeftStick],
        [JoyButton.DpadRight, JoyButton.DpadDown, JoyButton.DpadLeft, JoyButton.DpadUp,
            JoyButton.X, JoyButton.A, JoyButton.Y, JoyButton.B,
            JoyButton.LeftShoulder, JoyButton.RightShoulder, JoyButton.RightStick]
    ];

    public override async void _Ready()
    {
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GD.Print($"[TerryInput] connected joypads={Input.GetConnectedJoypads().Count}");
            var modes = new[] { "default", "mode1", "mode2" };
            var data = modes.Select(mode =>
            {
                string path = $"res://data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json";
                return new FighterDataDocument(path, Godot.FileAccess.GetFileAsString(path));
            }).ToArray();
            BattleScene.InjectedCatalog = FighterDataLoader.LoadCatalog(data);
            GameSettings.Current.ActionBufferFrames = null;
            var bindings = InputBindings.Current;
            bindings.ResetDefaults(); // In-memory only.
            _battle = new BattleScene();
            AddChild(_battle);
            _battle.SetProcess(false);
            _battle.TrainingFrame = _meter.Observe;
            if (OS.GetCmdlineUserArgs().Contains("--native-keys"))
            {
                await NativeKeys("TerryStrongRisingTackle");
                GetTree().Quit();
                return;
            }
            foreach (var device in Enum.GetValues<Device>())
            {
                _device = device;
                if (device == Device.Pad)
                {
                    if (!InputBindings.SimulatedPads) continue;
                    bindings.P1PadGuid = "sim-pad-1";
                    bindings.P2PadGuid = "sim-pad-2";
                    bindings.P1Device = bindings.P2Device = PlayerDevice.Gamepad;
                }
                foreach (var fighter in BattleScene.InjectedCatalog.Entries)
                    foreach (bool training in new[] { false, true })
                        Suite(fighter.FighterId, training);
                GD.Print($"[TerryInput] {device} cumulative cases={_cases} steps={_steps} failed={_errors.Count}");
            }
            SetKeys(0, "");
            SetKeys(1, "");
            foreach (string error in _errors.Take(12)) GD.PrintErr(error);
            GetTree().Quit(_errors.Count == 0 ? 0 : 1);
        }
        catch (Exception error)
        {
            GD.PrintErr(error);
            GetTree().Quit(2);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(nint handle, uint message, nuint key, nint data);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    private static extern uint MapVirtualKey(uint code, uint type);

    // Only send to this probe's own window. This exercises the Windows event
    // translation and SceneTree dispatch, without system-wide keyboard injection.
    private async Task NativeKeys(string id)
    {
        nint window = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle);
        if (window == 0 || DisplayServer.GetName() != "Windows") throw new Exception("No Windows display");
        void Send(uint key, bool down)
        {
            uint scan = MapVirtualKey(key, 0);
            uint data = 1 | (scan << 16) | (key >= 0x25 && key <= 0x28 ? 1u << 24 : 0);
            if (!down) data |= 0xc0000000;
            if (!PostMessage(window, down ? 0x100u : 0x101u, key, unchecked((int)data)))
                throw new Exception($"Cannot post key {key}");
        }
        foreach (bool training in new[] { false, true })
        {
            Start(id, training);
            uint[] held = [];
            // P1: 426D. P2: 623A with the comma alias.
            foreach (uint[] keys in new uint[][] { [0x41, 0x25], [0x53, 0x28], [0x44, 0x49, 0x28, 0x25, 0xbc], [] })
            {
                foreach (uint key in held.Except(keys)) Send(key, false);
                foreach (uint key in keys.Except(held)) Send(key, true);
                held = keys;
                for (int i = 0; i < 3; i++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                Tick();
                GD.Print($"[Native] training={training} {_battle.CurrentEffectiveInput}");
            }
            var state = _battle.CurrentBattleState!;
            if (state.Fighter(0).MoveId != "TerryPowerCharge1510" ||
                state.Fighter(1).MoveId != "TerryRisingTackle1200" ||
                _battle.CurrentEffectiveInput != FrameInput.Empty(3))
                throw new Exception($"Native input mismatch {state.Fighter(0).MoveId}/{state.Fighter(1).MoveId}");
        }
        GD.Print("[Native] PASS");
    }

    private void Change(int seat, char symbol, bool pressed)
    {
        int index = Symbols.IndexOf(char.ToUpperInvariant(symbol));
        if (_device == Device.Pad)
        {
            using var pad = new InputEventJoypadButton
                { Device = seat, ButtonIndex = Pads[seat][index], Pressed = pressed };
            GetViewport().PushInput(pad);
            return;
        }
        Key code = seat == 1 && char.IsLower(symbol) ? Alternate[index - 4] : Keys[seat][index];
        PushKey(code, pressed, _device == Device.PhysicalOnly);
    }

    private void PushKey(Key code, bool pressed, bool physical, bool echo = false)
    {
        using var key = new InputEventKey
        {
            Keycode = physical ? Key.None : code,
            PhysicalKeycode = code, Pressed = pressed, Echo = echo
        };
        GetViewport().PushInput(key);
    }

    private readonly string[] _held = ["", ""];

    private void SetKeys(int seat, string keys)
    {
        foreach (char c in _held[seat].Except(keys)) Change(seat, c, false);
        foreach (char c in keys.Except(_held[seat])) Change(seat, c, true);
        _held[seat] = keys;
    }

    private void Tick()
    {
        int frame = _battle.CurrentLogicFrame;
        if (_battle.TrainingMode)
        {
            _battle._Process(1d / 60);
            if (_battle.CurrentLogicFrame != frame) throw new Exception("Training advanced without a step");
            _battle.RequestTrainingStep();
        }
        _battle._Process(1d / 60);
        if (_battle.CurrentLogicFrame != frame + 1 || _battle.CurrentEffectiveInput?.Frame != frame ||
            _battle.LastPresentationLogicFrame != frame || _battle.DroppedSteps != 0)
            throw new Exception($"Expected exactly one tick at {frame}");
        if (_battle.TrainingMode && (_meter.Count != frame + 1 || _meter.Latest.Frame != frame ||
            _battle.TrainingInputHistory[^1] != _battle.CurrentEffectiveInput))
            throw new Exception($"Training meter or input history diverged at {frame}");
        _steps++;
    }

    private static StageRuntime Arena(int distance) => new()
    {
        StageId = "input", DisplayName = "input", Category = "", Author = "", SourcePath = "",
        WorldScale = 1, ZOffset = 155, Camera = new(), Layers = [], StartHalfDistance = distance,
        Definition = StageDefinition.CreatePlayerArena(-285, 285, 60, scroll: true),
        ThumbnailPath = "", BgmPath = "", Unsupported = []
    };

    private void Start(string fighter, bool training, bool close = false)
    {
        SetKeys(0, "");
        SetKeys(1, "");
        var stage = Arena(close ? 20 : 80);
        if (training)
        {
            _meter.Reset();
            _battle.StartManagedTraining(fighter, fighter, stage);
            if (close) _battle.ResetTrainingPositions(4);
            _battle.SetTrainingDummy(DummyStance.Manual, DummyGuard.Never);
            _battle.FramePaused = true;
        }
        else _battle.StartManagedDuel(fighter, fighter, stage, false, MatchRules.CreateDefault());
    }

    // Drive only the attacking seat until the other is actually locked. Record
    // the committed inputs, then replay both seats from the original snapshot.
    private void Counter(string fighter, bool training, int seat, string trigger, Response response, string wave)
    {
        bool flash = trigger == "246A";
        Start(fighter, training, close: !flash);
        var initial = _battle.CurrentBattleState!;
        var log = new List<FrameInput>();
        BattleState State() => _battle.CurrentBattleState!;
        FighterState Actor() => State().Fighter(seat);
        void Step(string counter = "", string attack = "")
        {
            SetKeys(seat, counter);
            SetKeys(1 - seat, attack);
            Tick();
            log.Add(_battle.CurrentEffectiveInput!.Value);
        }
        int remaining = response == Response.Wave ? 5 : 8;
        if (flash)
        {
            Step(attack: "2");
            Step(attack: "4");
            Step(attack: "6A");
            if (!State().SuperPause.Frozen(seat)) throw new Exception("Geyser did not freeze defender");
        }
        else
        {
            bool guard = trigger == "BlockedA";
            Step(guard ? "4" : "", guard ? "A" : trigger);
            bool sweep = trigger == "2D";
            var locked = sweep ? FighterLogicState.Wakeup :
                guard ? FighterLogicState.Blockstun : FighterLogicState.Hitstun;
            // Hitstun releases during its last tick. Wakeup releases one step later.
            while (Actor().LogicState != locked || Actor().HitstopRemainingFrames > 0 ||
                Actor().StunRemainingFrames != remaining + (sweep ? 0 : 1))
            {
                if (log.Count > 150) throw new Exception($"Missing {trigger} lock for {fighter} P{seat + 1}");
                Step(guard ? "4" : "");
            }
        }

        string? target = response switch
        {
            Response.Wave => wave,
            Response.ReplacePunchWithKick or Response.UnqueuedGeyser => "TerryStandLightKick230",
            _ => null
        };
        string[] keys = response switch
        {
            Response.ReplacePunchWithKick => ["A", "", "", "", "B"],
            Response.UnqueuedGeyser => ["B", "", "", "2", "4", "6C"],
            _ => ["2", "26", "6A"]
        };
        foreach (string key in keys) Step(key);
        int wait = flash ? State().SuperPause.RemainingFrames : remaining - keys.Length;
        for (int i = 0; i <= wait; i++)
        {
            if (Actor().MoveId != null) throw new Exception($"Early {trigger} counter at {log.Count}");
            Step();
        }
        if (Actor().MoveId != target)
            _errors.Add($"{fighter} training={training} P{seat + 1} {trigger} {response} at {log.Count}: " +
                $"{Actor().MoveId} {Actor().LogicState} stun={Actor().StunRemainingFrames}");

        var sim = new BattleSimulation(_battle.CurrentDuelRoster, _battle.StageRuntime!.Definition,
            training ? new TrainingRules() : null, playRoundEndOutro: true);
        var replay = initial;
        foreach (var tick in log) replay = sim.Step(replay, tick).State;
        if (!BattleCheckpoint.Write(State()).SequenceEqual(BattleCheckpoint.Write(replay)))
            throw new Exception($"Two-seat replay diverged after {trigger} at {log.Count}");
        _cases++;
    }

    // Use the initial physical layout throughout: after a crossover, the
    // key labelled "4" here becomes the new forward direction for that seat.
    private void Cross(string fighter, bool training, int seat, string wave)
    {
        Start(fighter, training, close: true);
        Facing old = _battle.CurrentBattleState!.Fighter(seat).Facing;
        SetKeys(1 - seat, "2");
        for (int t = 0; t < 45; t++)
        {
            SetKeys(seat, t switch { 0 => "2", 1 => "6", 2 => "8", _ => "" });
            Tick();
            if (t == 7 && _battle.CurrentBattleState!.Fighter(seat).JumpKind != JumpKind.HyperHop)
                throw new Exception("268 failed to launch");
        }
        var landed = _battle.CurrentBattleState!;
        if (landed.Fighter(seat).Facing == old || landed.Fighter(1 - seat).Facing != old)
            throw new Exception($"268 did not change both facings for {fighter} P{seat + 1}");
        SetKeys(1 - seat, "");
        foreach (string key in new[] { "2", "24", "4A" })
        {
            SetKeys(seat, key);
            Tick();
        }
        if (_battle.CurrentBattleState!.Fighter(seat).MoveId != wave)
            throw new Exception($"236 after crossover failed for {fighter} P{seat + 1}");
        _cases++;
    }

    // A tap entirely between ticks must survive once. On keyboard only the
    // attack lacks a logical keycode. On pads use sticks instead of the D-pad.
    private void Tap(string fighter, bool training, string light, string heavy)
    {
        Start(fighter, training);
        bool pad = _device == Device.Pad;
        void Axis(int seat, JoyAxis axis, float value)
        {
            using var motion = new InputEventJoypadMotion { Device = seat, Axis = axis, AxisValue = value };
            GetViewport().PushInput(motion);
        }

        for (int t = 0; t < 4; t++)
        {
            for (int seat = 0; seat < 2; seat++)
            {
                if (pad)
                {
                    Axis(seat, JoyAxis.LeftY, t < 2 ? 0.56f : 0.54f);
                    Axis(seat, JoyAxis.LeftX, (seat == 0 ? 1 : -1) * (t is 1 or 2 ? 0.56f : 0.54f));
                }
                else SetKeys(seat, t switch { 0 => "2", 1 => "26", 2 => "6", _ => "" });
                if (t == 2)
                {
                    char button = seat == 0 ? 'C' : 'A';
                    foreach (bool down in new[] { true, false })
                    {
                        if (pad) Change(seat, button, down);
                        else PushKey(seat == 0 ? Key.K : Key.Comma, down, physical: true);
                    }
                }
                if (t == 3 && !pad)
                    PushKey(seat == 0 ? Key.K : Key.Comma, true, physical: true, echo: true);
            }
            Tick();
        }
        var state = _battle.CurrentBattleState!;
        if (state.Fighter(0).MoveId != heavy || state.Fighter(1).MoveId != light ||
            _battle.CurrentEffectiveInput != FrameInput.Empty(3))
            throw new Exception($"Lost or repeated tap on {_device} {fighter}, training={training}");
        _cases++;
    }

    private void Suite(string fighter, bool training)
    {
        void Run(string name, string[] frames, Func<FighterState, bool> expected)
        {
            Start(fighter, training);
            foreach (string keys in frames)
            {
                SetKeys(0, keys);
                SetKeys(1, keys);
                Tick();
            }
            _cases++;
            for (int seat = 0; seat < 2; seat++)
            {
                var state = _battle.CurrentBattleState!.Fighter(seat);
                if (!expected(state))
                    _errors.Add($"{_device} training={training} {fighter} {name} P{seat+1}: " +
                        $"{state.MoveId} {state.LogicState} {state.JumpKind} power={state.Power} {_battle.CurrentEffectiveInput}");
            }
        }

        void Move(string id, params string[] frames) => Run(id, frames, f => f.MoveId == "Terry" + id);

        bool rb2 = fighter.EndsWith("Mode1", StringComparison.Ordinal);
        bool mode2 = fighter.EndsWith("Mode2", StringComparison.Ordinal);
        foreach (bool heavy in new[] { false, true })
        {
            string punch = heavy ? "C" : "A";
            string kick = heavy ? "D" : "B";
            string wave = rb2 || mode2 ? heavy ? "PowerWave1060" : "PowerWave1050" :
                heavy ? "PowerWave1010" : "PowerWave1000";
            string charge = rb2 ? heavy ? "FireKick1610" : "FireKick1600" :
                mode2 ? heavy ? "MowCharge1560" : "MowCharge1550" :
                heavy ? "PowerCharge1510" : "PowerCharge1500";
            Move(wave, "2", "26", "6" + punch);
            Move(wave, "6", "6A", "6", "2", "26", "6" + punch, "", "");
            Move(charge, "4", "42" + kick, "426" + kick, "26", "6");
            Move(charge, "4", "2", "6" + kick.ToLowerInvariant());
            if (!mode2)
                Move(rb2 ? "DoubleKong1700" : heavy ? "RisingTackle1210" : "RisingTackle1200",
                    "6", "2", "26" + punch.ToLowerInvariant());
        }
        Move("GroundBlowback250", "CD");
        Move("GroundBlowback250", "6CD");
        Move("AirBlowback650", "8", "", "", "", "", "", "", "Y");
        Move("BackKnuckle300", "6", "6A", "2", "26C", "", "");
        Run("ambiguous 426BD", ["4", "42", "426BD", "6", ""],
            f => f.MoveId is not ("TerryPowerCharge1500" or "TerryPowerCharge1510" or
                "TerryFireKick1600" or "TerryFireKick1610" or "TerryMowCharge1550" or "TerryMowCharge1560"));
        // Default breaks the AC tie in command order (Stage32). RB2 requires
        // exact A or C, and mode2 has no motion DP.
        if (!rb2 && !mode2)
            Move("RisingTackle1200", "6", "2", "26AC", "");
        else
            Run("623AC", ["6", "2", "26AC", ""], f => f.MoveId != "TerryDoubleKong1700");
        if (mode2)
            foreach (string attack in new[] { "A", "C" })
                Run("623" + attack, ["6", "2", "26" + attack, ""],
                    f => f.MoveId is not ("TerryRisingTackle1200" or "TerryRisingTackle1210" or "TerryDoubleKong1700"));
        Move("GroundBlowback250", "6Y");
        Move("DodgeForward700N", "AB", "", "", "", "", "");
        Move("DodgeForward700N", "X", "", "", "", "", "");
        foreach (string chord in new[] { "ABC", "Z" })
            Run(chord, [chord, "", "", "", "", "", ""], f =>
                f.MoveId == "TerryMaxActivate750" && f.Power == 0 && f.MaxModeRemainingFrames == 1200);
        Run("66", ["6", "", "6"], f => f.LogicState == FighterLogicState.Running);
        Run("44", ["4", "", "4"], f => f.LogicState == FighterLogicState.BackDash);
        foreach (string horizontal in new[] { "6", "4" })
            Run("2" + horizontal + "8", ["2", horizontal, "8", "", "", "", "", ""],
                f => f.JumpKind == JumpKind.HyperHop &&
                    Math.Sign(f.VelocityX.RawValue) == ((f.Facing == Facing.Right) == (horizontal == "6") ? 1 : -1));

        string lightWave = rb2 || mode2 ? "TerryPowerWave1050" : "TerryPowerWave1000";
        if (_device != Device.PhysicalOnly)
            Tap(fighter, training, lightWave, rb2 || mode2 ? "TerryPowerWave1060" : "TerryPowerWave1010");
        for (int seat = 0; seat < 2; seat++)
        {
            Cross(fighter, training, seat, lightWave);
            if (_device != Device.Keyboard) continue;
            foreach (string trigger in new[] { "A", "2D", "BlockedA" })
                foreach (var response in Enum.GetValues<Response>())
                    Counter(fighter, training, seat, trigger, response, lightWave);
            Counter(fighter, training, seat, "246A", Response.Wave, lightWave);
            Counter(fighter, training, seat, "246A", Response.ReplacePunchWithKick, lightWave);
        }
    }
}
