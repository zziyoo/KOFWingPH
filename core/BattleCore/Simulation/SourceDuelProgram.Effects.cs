namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceDuelProgram
{
    private readonly record struct Effect(int Seat, int Owner, int Id, int Anim, int Limit,
        float X, float Y, int Time = 0, float Scale = 1);

    private sealed partial class Stepper
    {
        // Only the controller-visible and S2-observed object state is linked. Screen offsets
        // and spark draw offsets are separate from these source-space origin coordinates.
        private static DuelExplod EffectView(Effect e) => new(e.Seat, e.Owner, e.Id, e.Time,
            e.Anim, e.Seat, [Bits(e.X), Bits(e.Y), 0], Bits(e.Scale), Bits(1));

        private void SpawnEffect(Actor a, int id, int anim, int remove, bool screen)
        {
            if (!_data.EffectTicks.TryGetValue(anim, out var ticks) || remove < -2)
                throw new InvalidOperationException($"Unlinked effect {anim}.");
            int limit = remove == -2 ? (ticks[^1] < 0 ? -1 : ticks.Sum()) : remove;
            _w.Effects.Add(new(a.Seat, a.Id, id, anim, limit, screen ? 0 : a.X, screen ? 0 : a.Y));
        }

        private int CountEffects(Actor a, int id) => _w.Effects.Count(e => e.Owner == a.Id && e.Id == id);

        private void RemoveEffects(Actor a, int id) =>
            _w.Effects.RemoveAll(e => e.Owner == a.Id && e.Id == id);

        private void ScaleEffects(Actor a, int id, Expr scale)
        {
            for (int i = 0; i < _w.Effects.Count; ++i) {
                var e = _w.Effects[i];
                if (e.Owner == a.Id && e.Id == id) _w.Effects[i] = e with { Scale = Eval(a, scale) };
            }
        }

        private void UpdateEffects()
        {
            // Remove expired slots before advancing new and surviving entries. A spark
            // produced by collision is already time 1 when the frame is observed.
            _w.Effects.RemoveAll(e => e.Limit >= 0 && e.Time >= e.Limit);
            for (int i = 0; i < _w.Effects.Count; ++i) {
                var e = _w.Effects[i];
                _w.Effects[i] = e with { Time = e.Time + 1 };
            }
        }
    }
}
