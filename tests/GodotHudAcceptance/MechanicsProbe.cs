using Godot;
using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;

// Opt-in rendering test. Requires the local atlas and training-room imports used by the game.
public partial class MechanicsProbe : Node
{
    private readonly Node2D[] _anchors = [new(), new()];
    private readonly FighterVisual[] _visuals = new FighterVisual[2];
    private readonly DebugBoxDrawer _boxes = new() { Enabled = false, OriginX = 0, GroundY = 0 };
    private GameHud _hud = null!;
    private MatchState _match = null!;
    private string _directory = "";
    private int _scope;

    public override async void _Ready()
    {
        try
        {
            _directory = OS.GetCmdlineUserArgs().Single(a => a.StartsWith("--output="))[9..];
            Directory.CreateDirectory(_directory);
            BuildScene();
            foreach (int seat in new[] { 0, 1 })
            {
                await Play(seat, guard: true);
                await Play(seat, guard: false);
            }
            GD.Print("[Mechanics] PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private void BuildScene()
    {
        for (int i = 0; i < 2; i++)
            AddChild(new Sprite2D
            {
                Texture = GD.Load<Texture2D>($"res://data/stages/assets/training-hd/{i}_0.png"),
                Centered = false, Position = new(-320, i == 0 ? -460 : 612),
            });
        var arena = new Node2D { Position = new(640, 660), Scale = new(3, 3) };
        AddChild(arena);
        var roster = RosterDatabase.Load();
        var entries = roster.Selectable.Take(2).ToArray();
        var catalog = PresentationDataLoader.LoadCatalog(new[] { "TerryDefault", "TerryMode2" }.Select(name =>
        {
            string path = $"res://data/presentation/{name}.json";
            return new PresentationDataDocument(path, Godot.FileAccess.GetFileAsString(path));
        }).ToArray());
        for (int i = 0; i < 2; i++)
        {
            arena.AddChild(_anchors[i]);
            var body = new ColorRect();
            _anchors[i].AddChild(body);
            _visuals[i] = new FighterVisual(_anchors[i], body, catalog[entries[i].FighterId], seat: i);
            if (_visuals[i].SpriteSource == null) throw new InvalidOperationException("Missing sprite manifest");
        }
        arena.AddChild(_boxes);
        _match = MatchState.NotStarted(MatchRules.CreateDefault(), entries[0].FighterId, entries[1].FighterId).StartRound();
        Font font = GD.Load<Font>("res://data/ui/fonts/NotoSansSC-VF.ttf");
        _hud = new GameHud(roster, font, GameRoot.Variation(font, 650), GameRoot.Variation(font, 850));
        AddChild(_hud);
        _hud.BindFighters(entries[0], entries[1]);
        _hud.SetTrainingVisible(false);
    }

    private static FighterDefinition Fighter(bool air) => new("Probe",
        [new CommandDefinition("A", [], InputBits.LightPunch)],
        [new MoveDefinition("TerryStandLightPunch200", "A", air ? 10 : 3, 3, 6,
            air ? MoveAllowedStates.Airborne : MoveAllowedStates.Standing,
            attacks: [new AttackDefinition(48, 50, 40, 66, damage: 50, hitstopFrames: 3)],
            guardThreatFrames: 5, guardThreatBox: new FixedRect(8, 147, 6, 101))],
        movement: MovementDefinition.CreateDefault(automaticAirTechRise: 20));

    private async Task Play(int source, bool guard)
    {
        _scope++;
        _hud.ResetCounters();
        foreach (var visual in _visuals) visual.Reset();
        int target = 1 - source;
        var pair = new FightRoster(Fighter(!guard && target == 0), Fighter(!guard && target == 1),
            usePlayerRecoveryRules: true);
        int x = guard ? 56 : 36;
        FighterState[] fighters = [FighterState.Create(0, 1000, -x, Facing.Right),
            FighterState.Create(1, 1000, x, Facing.Left)];
        if (!guard)
            fighters[target] = fighters[target] with
            {
                LogicState = FighterLogicState.Airborne, JumpKind = JumpKind.HighJump, PositionY = 43, VelocityY = -1
            };
        var session = new BattleSession(new BattleState(0, fighters, BattleState.CurrentStateVersion),
            simulation: new BattleSimulation(pair));
        _boxes.Bind(session, pair);
        _boxes.ShowGuardThreats = guard;
        string prefix = $"p{source + 1}";
        double contactY = 0, apex = 0;
        int contact = -1;
        for (int tick = 0; tick < (guard ? 3 : 58); tick++)
        {
            BattleState before = session.CurrentState;
            InputBits strike = tick == 0 ? InputBits.LightPunch : InputBits.None;
            InputBits response = !guard ? strike : target == 0 ? InputBits.Left : InputBits.Right;
            session.StepExact(1, n => new FrameInput(n, source == 0 ? strike : response, source == 0 ? response : strike));
            var step = session.LastCommittedStep!;
            var frame = new PresentationFrame(_scope, before.Frame, before, step.State, step.Events);
            _hud.UpdateDuel(_match, step.State);
            _hud.ObserveCounters(frame);
            for (int i = 0; i < 2; i++)
            {
                FighterState fighter = step.State.Fighter(i);
                bool stance = AnimationResolver.ResolveGuardStance(before.Fighter(i), fighter,
                    before.Fighter(1 - i), pair.Fighter(1 - i), null, before.Projectiles, defenderDefinition: pair.Fighter(i));
                _anchors[i].Position = new((float)fighter.PositionX.ToDouble(), -(float)fighter.PositionY.ToDouble());
                _visuals[i].ObserveFrame(frame, i, stance);
                _visuals[i].Apply(fighter, step.State.Frame);
                if (!_visuals[i].SpriteSource!.CanvasSprite.Visible) throw new InvalidOperationException("Fallback pose");
                if (guard && tick == 2 && i == target && (!stance || fighter.Health != 1000 || fighter.StunRemainingFrames != 0))
                    throw new InvalidOperationException("Expected a guard stance without a hit");
            }
            _boxes.Refresh();
            if (guard && tick == 2)
            {
                await Capture($"{prefix}-guard", step.State);
                _boxes.ShowGuardThreats = false;
                await Capture($"{prefix}-hidden", step.State);
            }
            if (guard) continue;
            FighterState victim = step.State.Fighter(target);
            double y = victim.PositionY.ToDouble();
            if (step.Events.Any(e => e.CounterPhase == CounterHitPhase.Startup && e.SourceFighterId == source))
            {
                if (contact != -1 || !victim.IsInAirTech) throw new InvalidOperationException("Invalid tech entry");
                contact = tick;
                contactY = y;
                await Capture($"{prefix}-counter", step.State);
            }
            if (contact < 0) continue;
            Label[] messages = _hud.GetChildren().OfType<Label>()
                .Where(l => l.Text == L10n.T("hud.counter") && l.Visible).ToArray();
            if (tick <= contact + 12 && (messages.Length != 1 || (messages[0].Position.X < 640) != (source == 0)))
                throw new InvalidOperationException("Missing or misplaced counter prompt");
            if (tick == 57 && messages.Length != 0)
                throw new InvalidOperationException("Counter prompt did not expire");
            apex = Math.Max(apex, y - contactY);
            if (tick == contact + 3)
            {
                if (y != contactY) throw new InvalidOperationException("Moved during hit pause");
                await Capture($"{prefix}-pause", step.State);
            }
            if (tick == contact + 12) await Capture($"{prefix}-apex", step.State);
        }
        if (!guard)
        {
            if (contact < 0 || Math.Abs(apex - 20) > 0.01 || session.CurrentState.Fighter(target).IsInAirTech)
                throw new InvalidOperationException($"Unexpected rise or landing {apex}");
            await Capture($"{prefix}-landed", session.CurrentState);
        }
    }

    private async Task Capture(string label, BattleState state)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        if (image.SavePng(Path.Combine(_directory, label + ".png")) != Error.Ok)
            throw new IOException(label);
        GD.Print($"[Mechanics] {label} frame={state.Frame} " +
            string.Join(" ", state.Fighters.Select(f => $"P{f.Id+1}={_visuals[f.Id].CurrentClip},y={f.PositionY.ToDouble():F5}")));
    }
}
