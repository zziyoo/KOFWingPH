using System.Collections.Immutable;
using System.Globalization;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceMotionProgram
{
    // Values observable in the admitted human vs idle-peer domain. A guard
    // that leaves it stops the step before the session can commit any writes.
    private class Conditions
    {
        protected readonly Image Data;
        protected readonly SourceMotionCommands Keys;
        protected readonly MotionMoment? Start;
        protected readonly SourceRandomFrame? Random;
        protected IntroRoot Root;
        protected string Kind;
        protected float Y, Vx, Vy;
        protected ImmutableSortedDictionary<int, int> Ints, Sys;

        private readonly int _phase = 2;

        internal Conditions(Image image, SourceMotionCommands clock, MotionHelper helper, int phase)
        {
            Data = image;
            Keys = clock;
            _phase = phase;
            Root = new(helper.State, 0, helper.Time, helper.Time == 0, helper.Time == 0, helper.Air);
            Kind = "S";
            Ints = Sys = ImmutableSortedDictionary<int, int>.Empty;
            if (helper.V59.HasValue) Ints = Ints.Add(59, helper.V59.Value);
        }

        protected Conditions(Image image, MotionMoment m, int raw)
        {
            Data = image;
            Start = m;
            Keys = m.Commands.Sample(raw, m.Facing);
            Random = new(m.Random);
            Root = m.Root;
            Kind = m.Kind;
            (Y, Vx, Vy) = (m.Y, m.Vx, m.Vy);
            (Ints, Sys) = (m.Integers, m.Sys);
        }

        private static int Bit(bool value) => value ? 1 : 0;
        private float Fact(string key) => key switch {
            "roundno" or "alive" or "numenemy" or "palno" or "turns" => 1,
            "roundstate" => _phase, "life" => 1500, "ctrl" => Bit(Root.Ctrl),
            "ishelper" => Bit(Start == null), "teamside" => Start!.Seat + 1, "facing" => Start!.Facing,
            "stateno" => Root.Number, "prevstateno" => Root.Previous, "time" => Root.Time,
            "anim" => Root.Air.Number, "animtime" => Root.Air.AnimTime,
            "random" => Random!.Next(),
            "pos y" => Y, "vel x" => Vx, "vel y" => Vy, "p2dist x" => 95 - Start!.X * Start.Facing,
            "hitpausetime" or "movehit" or "movecontact" or "moveguarded" or "projhit" or
            "numtarget" or "numpartner" or "winko" or "win" or "inguarddist" or "p2stateno" or
            "roundsexisted" or "teammode" or "power" => 0,
            _ => throw new InvalidDataException($"Unsupported S1 fact {key}.")
        };

        private string Text(Expr e) => e switch {
            { Kind: "symbol", Value: "statetype" } => Kind,
            { Kind: "symbol", Value: "p2statetype" } => "S",
            { Kind: "symbol", Value: "movetype" or "p2movetype" } => "I",
            { Kind: "redirect" } when e.Args[0].Value is "enemy" or "enemynear" => e.Args[1].Value switch {
                "statetype" => "S", "movetype" => "I", "name" => "Peer", "authorname" => "",
                _ => throw new InvalidDataException("Unsupported peer text.")
            },
            _ => throw new InvalidDataException($"Unsupported S1 string {e.Value}.")
        };

        private float Redirect(Expr who, Expr what)
        {
            if (who.Value == "helper" && Eval(who.Args[0]) == 20000 &&
                what.Value == "var" && Eval(what.Args[0]) == 59)
                return Start!.Helpers.Single(h => h.Id == 20000).V59 ?? 0;
            if (who.Value is not ("enemy" or "enemynear") || who.Args.Length > 0 && Eval(who.Args[0]) != 0)
                throw new InvalidDataException("Unsupported S1 redirect.");
            return what.Value switch {
                "facing" => -Start!.Facing, "life" => 1800, "ctrl" => 1, "vel y" or "roundsexisted" => 0,
                // The fixed-scale 320-wide stage has two 15-unit margins.
                // At wide separation both tension zones bind, centering the
                // pair. The grounded peer has no Width edge offset. Ikemen
                // truncates this trigger to int32 (bytecode.go:2511).
                "backedgebodydist" => (int)((290f - Fact("p2dist x")) * 0.5f),
                _ => throw new InvalidDataException($"Unsupported peer read {what.Value}.")
            };
        }

        private static int Compare(float x, string op, float y) => Bit(op switch {
            "=" => x == y, "!=" => x != y, "<" => x < y, "<=" => x <= y, ">" => x > y, ">=" => x >= y,
            _ => throw new InvalidDataException($"Unsupported comparison {op}.")
        });

        internal float Eval(Expr e)
        {
            var a = e.Args;
            string op = e.Value;
            switch (e.Kind) {
                case "number": return float.Parse(op, CultureInfo.InvariantCulture);
                case "symbol": return Fact(op);
                case "redirect": return Redirect(a[0], a[1]);
                case "call":
                    return op switch {
                        "var" => Ints.GetValueOrDefault((int)Eval(a[0])),
                        "sysvar" => Sys.GetValueOrDefault((int)Eval(a[0])),
                        "numhelper" => Start!.Helpers.Count(h => h.Id == (int)Eval(a[0])),
                        "numexplod" or "numtarget" => 0, "projhittime" => -1,
                        "gethitvar" when a[0].Value == "damage" => 0,
                        "const" => Data.Constants[a[0].Value],
                        "ifelse" => Choose(Eval(a[0]), Eval(a[1]), Eval(a[2])),
                        "abs" => Math.Abs(Eval(a[0])),
                        _ => throw new InvalidDataException($"Unsupported S1 call {op}.")
                    };
                case "unary" when op == "!": return Bit(Eval(a[0]) == 0);
                case "unary" when op == "-": return -Eval(a[0]);
                case "legacy-animelem":
                    int start = Data.Air[Root.Air.Number].Ticks.Take((int)Eval(a[0]) - 1).Sum();
                    return Compare(Root.Air.Tick - start, op, Eval(a[1]));
                case "interval":
                    float x = Eval(a[0]), lo = Eval(a[1]), hi = Eval(a[2]);
                    bool inside = (op[^2] == '[' ? x >= lo : x > lo) && (op[^1] == ']' ? x <= hi : x < hi);
                    return Bit(op[0] == '!' ? !inside : inside);
                case "group": case "binary":
                    if (op == "&&") return Bit(Eval(a[0]) != 0 && Eval(a[1]) != 0);
                    if (op == "||") return Bit(Eval(a[0]) != 0 || Eval(a[1]) != 0);
                    if (a[1].Kind == "string" && op is "=" or "!=") {
                        bool match = a[0].Value == "command" ? Keys.Active(a[1].Value) :
                            string.Equals(Text(a[0]), a[1].Value, StringComparison.OrdinalIgnoreCase);
                        return Bit(op == "=" ? match : !match);
                    }
                    float left = Eval(a[0]), right = Eval(a[1]);
                    return op switch {
                        "*" => left * right, "%" => left % right, "-" => left - right,
                        "+" => left + right, _ => Compare(left, op, right)
                    };
                default: throw new InvalidDataException($"Unsupported S1 expression {e.Kind}.");
            }
        }

        private static float Choose(float condition, float yes, float no) => condition != 0 ? yes : no;
    }
}
