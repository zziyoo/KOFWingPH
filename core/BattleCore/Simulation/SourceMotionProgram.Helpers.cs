using System.Collections.Immutable;

namespace NewKOF.BattleCore.Simulation;

// ScaleX stores the engine float bits. Effects belong to an instance, not a state number.
public sealed record MotionExplod(int Id, int OwnerId, int ScaleX, int Time);
public sealed record MotionHelper(int Id, int Instance, int State, int Time, int Facing, IntroAir Air,
    int? V59, SourceMotionCommands? Commands, ImmutableArray<MotionExplod> Effects,
    bool Invisible, bool NoShadow);

public sealed partial class SourceMotionProgram
{
    private sealed record HelperTest(string Op, int N, string? Name, HelperTest? A, HelperTest? B);
    private sealed record HelperRow(string Site, HelperTest Guard, string Op, int Arg);
    private sealed record HelperBody(int State, int Air, int Ticks, bool KeyCtrl, HelperRow[] Rows);
    private sealed record HelperProgram(Dictionary<int, HelperBody> States);

    private static bool ValidHelpers(MotionMoment m)
    {
        // No pause, inherited facing, no replacement or power gain in this domain.
        // Reconstruct the gauge's age from the first live tick, not its creator's age.
        if (m.Frame is < 123 or int.MaxValue || m.Helpers.IsDefaultOrEmpty ||
            m.Helpers[0] is not { Id: 8000, Instance: 58, State: 8000, Commands: null,
                Invisible: true, NoShadow: true, V59: null } gauge ||
            gauge.Time != m.Frame || gauge.Facing != m.Facing || gauge.Effects.IsDefault ||
            gauge.Air != new IntroAir(8500, 1, 1, 0, 0, 1) || m.Commands is not { } root)
            return false;
        int age = m.Frame - 123, id = 4000 + m.Seat * 100;
        if (age == 0 ? !gauge.Effects.IsEmpty : gauge.Effects.Length != 2 ||
            gauge.Effects[0] != new MotionExplod(id, 58, BitConverter.SingleToInt32Bits(1f), age) ||
            gauge.Effects[1] != new MotionExplod(id + 2, 58, 0, age))
            return false;

        if (m.Helpers.Length == 1)
            return age > 0 && (root.N != m.Frame || root.S != -m.Frame);
        if (m.Helpers.Length != 2 ||
            m.Helpers[1] is not { Id: 20000, Instance: 59, State: 20000, V59: null,
                Invisible: false, NoShadow: false, Commands: { } child } ai ||
            ai.Time != m.Frame || ai.Facing != m.Facing || ai.Effects.IsDefault || !ai.Effects.IsEmpty ||
            ai.Air != new IntroAir(9999, m.Frame, 1, m.Frame, m.Frame + 1, 1))
            return false;
        // A live switch can only have seen neutral or diagonals. Any strict
        // cardinal or Start edge would have fired the local write and DestroySelf.
        bool NoTaps(SourceMotionCommands c) => c.ForwardWindow == 0 && c.BackWindow == 0 &&
            c.DownWindow == 0 && !c.FF && !c.BB && !c.LongJump;
        int ChildAge(int n) => n == -m.Frame ? n + 1 : n == m.Frame ? n - 1 : n;
        return NoTaps(root) && NoTaps(child) && root.S == -m.Frame &&
            ((root.U > 0 || root.D > 0) == (root.B > 0 || root.F > 0)) &&
            child.U == ChildAge(root.U) && child.D == ChildAge(root.D) &&
            child.L == ChildAge(root.L) && child.R == ChildAge(root.R) &&
            child.F == ChildAge(root.F) && child.B == ChildAge(root.B) &&
            child.N == ChildAge(root.N) && child.S == ChildAge(root.S);
    }

    private ImmutableArray<MotionHelper> Spawn(IntroMoment m)
    {
        if (m.Round != 1 || m.Frame != 0 || m.Helpers.Length != 2)
            throw new InvalidDataException("Unexpected S0 helper birth.");
        return m.Helpers.Select(h => {
            var body = _image.Helpers.States[h.Id];
            if (body.Air != h.Air.Number || h.Time != 1)
                throw new InvalidDataException("Helper clock does not belong to this opening.");
            var first = new IntroAir(body.Air, 0, 1, 0, -body.Ticks, 1);
            return new MotionHelper(h.Id, h.Instance, body.State, 0, m.Facing, first,
                null, body.KeyCtrl ? new() : null, [], false, false);
        }).ToImmutableArray();
    }

    private ImmutableArray<MotionHelper> StepHelpers(ImmutableArray<MotionHelper> before,
        SourceMotionCommands root, int raw, int seat, int state, IReadOnlyDictionary<int, int> integers,
        Action<int, string, int?> emit, int phase = 2)
    {
        var live = ImmutableArray.CreateBuilder<MotionHelper>();
        foreach (var h in before) {
            var body = _image.Helpers.States[h.Id];
            // commandUpdate precedes birth. A fresh buffer is first sampled next tick.
            var clock = h.Time == 0 ? h.Commands : h.Commands?.Sample(raw, h.Facing);
            // Normal helpers have no -3/-2. KeyCtrl=1 enables the helper's own -1.
            if (clock != null) HelperCommands(clock, h, phase);
            int? local = h.V59;
            bool destroyed = false, hidden = false;
            var effects = h.Effects.ToBuilder();

            // The S1 host is a zero-power human opening and movement session.
            // Preserve short circuiting, especially the guards before Root,AnimElem.
            int Eval(HelperTest e)
            {
                int A() => Eval(e.A!);
                int B() => Eval(e.B!);
                return e.Op switch {
                    "number" => e.N, "ishelper" => 1, "teamside" => seat + 1,
                    "roundstate" => phase, "power" => 0, "rootState" => state,
                    "rootVar" => integers.GetValueOrDefault(e.N),
                    "localVar" when e.N == 59 => local ?? 0,
                    "numexplod" => effects.Count(x => x.Id == e.N),
                    "command" => clock!.Active(e.Name!) ? 1 : 0,
                    "rootCommand" => root.Active(e.Name!) ? 1 : 0,
                    "-" => -A(), "!" => A() == 0 ? 1 : 0,
                    "&&" => A() != 0 && B() != 0 ? 1 : 0,
                    "||" => A() != 0 || B() != 0 ? 1 : 0,
                    "=" => A() == B() ? 1 : 0, "!=" => A() != B() ? 1 : 0,
                    ">=" => A() >= B() ? 1 : 0, "<" => A() < B() ? 1 : 0,
                    _ => throw new InvalidDataException($"Unsupported helper guard {e.Op}.")
                };
            }

            foreach (var row in body.Rows) {
                if (Eval(row.Guard) == 0) continue;
                emit(h.Id, row.Site, local);
                switch (row.Op) {
                    case "assertspecial": hidden = true; break;
                    case "varset": local = row.Arg; break;
                    case "destroyself": destroyed = true; break;
                    case "explod":
                        effects.Add(new(row.Arg, h.Instance, BitConverter.SingleToInt32Bits(1f), 0));
                        break;
                    case "removeexplod":
                        effects.RemoveAll(x => x.Id == row.Arg);
                        break;
                    case "modifyexplod":
                        for (int i = 0; i < effects.Count; i++) {
                            if (effects[i].Id != row.Arg) continue;
                            // The linked gauge scale uses the zero-remainder branch at Power=0.
                            if (row.Arg is not (4002 or 4102))
                                throw new InvalidDataException($"Unexpected gauge at {row.Site}.");
                            effects[i] = effects[i] with { ScaleX = 0 };
                        }
                        break;
                    default: throw new InvalidDataException($"Outside S1 at {row.Site}.");
                }
                if (destroyed) break;
            }
            if (destroyed) continue;
            for (int i = 0; i < effects.Count; i++)
                effects[i] = effects[i] with { Time = checked(effects[i].Time + 1) };
            // Both AIRs are single elements. The finite one loops every tick;
            // the infinite one keeps its age and positive AnimTime running.
            var air = h.Air;
            if (body.Ticks == -1)
                air = air with { Tick = air.Tick + 1, Age = air.Age + 1, AnimTime = air.AnimTime + 1 };
            else air = air with { Tick = 1, AnimTime = 0 };
            live.Add(h with {
                Time = checked(h.Time + 1), Air = air, V59 = local, Commands = clock,
                Invisible = hidden, NoShadow = hidden, Effects = effects.ToImmutable()
            });
        }
        return live.ToImmutable();
    }
}
