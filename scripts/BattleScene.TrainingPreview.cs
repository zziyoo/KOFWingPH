using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.Game;

namespace NewKOF;

public partial class BattleScene
{
    // The review panel owns its nodes, visual clocks and verified simulation.
    // Seeking never applies old poses, effects or events to the running match.
    internal sealed class TrainingPreview
    {
        private readonly BattleScene _scene;
        private readonly FightRoster _roster;
        private readonly Control _arena;
        private readonly Node2D _world = new();
        private readonly Node2D[] _actors = { new(), new() };
        private readonly FighterVisual[] _bodies = new FighterVisual[2];
        private readonly ThrowVisual _throws = new();
        private readonly ProjectileVisualLayer _shots = new();
        private readonly DebugBoxDrawer _boxes = new() { OriginX = 0, GroundY = 0 };
        private int _painted = -1;

        internal TrainingPreview(BattleScene scene, Control arena)
        {
            _scene = scene;
            _roster = scene.CurrentActiveRoster!;
            _arena = arena;
            arena.AddChild(_world);
            for (int seat = 0; seat < 2; seat++)
            {
                var actor = _actors[seat];
                _world.AddChild(actor);
                var body = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
                actor.AddChild(body);
                string fighter = _roster.Fighter(seat).FighterId;
                _bodies[seat] = new FighterVisual(actor, body, scene.SetFor(fighter), throwVisual: _throws, seat: seat);
                var choice = scene._lineups?[seat].FirstOrDefault();
                if (choice?.FighterId == fighter && choice.Asset.VisualId == _bodies[seat].AnimationSet.VisualId)
                    _bodies[seat].SetPalette(choice.CreatePalette());
                actor.Modulate = (seat == 0 ? scene._fighter1Node : scene._fighter2Node)?.Modulate ?? Colors.White;
            }
            _world.AddChild(_shots);
            _world.AddChild(_boxes);
        }

        internal bool Boxes { get => _boxes.Enabled; set => _boxes.Enabled = value; }

        internal void Show(TrainingReplay log, int index, PresentationFrame verified)
        {
            if (index < _painted)
            {
                _throws.Reset();
                _shots.Clear();
                foreach (var body in _bodies) body.Reset();
                _painted = -1;
            }
            // Rebuild the pose clocks in commit order, including skipped and frozen steps.
            for (int i = _painted + 1; i <= index; i++)
            {
                var frame = i == index ? verified : log[i].Frame;
                bool max = _scene.MaxActivationScreenFrozen(frame.StateAfter);
                _throws.Observe(frame.StateAfter, frame.Events, _roster);
                _shots.Observe(frame, max);
                for (int seat = 0; seat < 2; seat++)
                    _bodies[seat].ObserveFrame(frame, seat, !max && _scene.ResolveGuardStance(frame, seat),
                        max, max && _scene.HoldsMaxActivationPose(frame.StateAfter.Fighter(seat), seat),
                        _roster.Fighter(seat).Movement.NoAirGuard);
            }
            _painted = index;
            var state = verified.StateAfter;
            float x1 = (float)state.Fighter(0).PositionX.ToDouble();
            float x2 = (float)state.Fighter(1).PositionX.ToDouble();
            float height = (float)Math.Max(state.Fighter(0).PositionY.ToDouble(), state.Fighter(1).PositionY.ToDouble());
            float scale = Math.Min(2.4f, Math.Min(_arena.Size.X / (Math.Abs(x1 - x2) + 208),
                (_arena.Size.Y - 54) / (Math.Max(height, 0) + 134)));
            _world.Scale = Vector2.One * scale;
            _world.Position = new(_arena.Size.X / 2 - (x1 + x2) * scale / 2, _arena.Size.Y - 43);
            bool frozen = _scene.MaxActivationScreenFrozen(state);
            for (int seat = 0; seat < 2; seat++)
            {
                var fighter = state.Fighter(seat);
                _actors[seat].Position = new((float)fighter.PositionX.ToDouble(), -(float)fighter.PositionY.ToDouble());
                _bodies[seat].Apply(fighter, state.Frame, frozen, frozen && _scene.HoldsMaxActivationPose(fighter, seat),
                    _roster.Fighter(seat).Movement.NoAirGuard);
            }
            _shots.Apply(state, _bodies[0], _bodies[1], Vector2.Zero);
            _boxes.Bind(log.LastVerifiedSession!, _roster);
            _boxes.Refresh();
        }
    }
}
