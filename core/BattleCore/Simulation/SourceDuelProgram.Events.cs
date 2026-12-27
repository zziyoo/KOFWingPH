using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceDuelProgram
{
    private sealed partial class Stepper
    {
        private readonly List<AttackContact> _contacts = new();
        private readonly List<AttackContactBox> _boxes = new();
        private readonly List<BattleEvent> _battle = new();

        private void Emit(BattleEventType type, int source, int target, string? move, int amount = 0)
        {
            if (_battle.Count >= BattleEvent.MaxEventsPerFrame)
                throw new InvalidOperationException("Duel event limit reached.");
            int id = checked(_w.Frame * BattleEvent.MaxEventsPerFrame + _battle.Count);
            _battle.Add(new(_w.Frame, id, type, source, target, move, amount));
        }

        private static string Action(Actor a) => SourceDuelRoot.Action(a.Owner, a.State);

        private void Active(Actor a)
        {
            if (a.Move == "A" && a.Strike != null && !a.Used && _data.Air[a.Anim].Attack[a.Draw].Length > 0)
                Emit(BattleEventType.AttackActive, a.Seat, a.Seat, Action(a));
        }

        private readonly record struct Overlap(int Index, FixedRect Box);

        private void Contact(Actor a, Actor b, Overlap overlap, Injury hit)
        {
            string move = Action(a);
            _boxes.Add(new(a.Seat, move, overlap.Box, Blocked: hit.Guarded));
            Emit(hit.Guarded ? BattleEventType.Blocked : BattleEventType.Hit,
                a.Seat, b.Seat, move, hit.Damage);
        }

        public BattleStepResult Result(FrameInput input, BattleState committed)
        {
            var anchors = _battle.Select(e => {
                var actor = committed.Fighter(e.TargetFighterId >= 0 ? e.TargetFighterId : e.SourceFighterId);
                return new EventAnchor(e.EventId, actor.PositionX, actor.PositionY);
            }).ToArray();
            return new BattleStepResult(input.Frame, committed.Frame, input, committed, _contacts.AsReadOnly(),
                _battle.AsReadOnly(), anchors, _boxes) { SourceDuelEvents = _events.AsReadOnly() };
        }
    }
}
