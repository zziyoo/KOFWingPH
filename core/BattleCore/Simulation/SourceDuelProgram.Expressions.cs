using System.Globalization;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceDuelProgram
{
    private sealed partial class Stepper
    {
        private Actor Redirect(Actor a, Expr target)
        {
            int index = target.Args.Length == 0 ? 0 : (int)Eval(a, target.Args[0]);
            return target.Value switch {
                "root" => Root(a),
                "enemy" or "enemynear" when index == 0 => Other(a),
                "helper" => _w.Helpers.Single(h => h.Seat == a.Seat && h.Helper == index && !h.Destroyed),
                _ => throw new InvalidDataException($"Unlinked redirect {target.Value}({index}).")
            };
        }

        private bool EqualText(Actor a, Expr left, string value)
        {
            if (left.Kind == "redirect")
                return EqualText(Redirect(a, left.Args[0]), left.Args[1], value);
            if (left.Value == "command") return a.Input?.Names.Contains(value, StringComparer.Ordinal) == true;
            if (left.Value == "hitdefattr") {
                if (a.Move != "A" || a.Strike is not { } strike) return false;
                string[] parts = value.Split(',');
                // Every linked HitDef is a normal attack. AA includes NA, SA and HA.
                return parts[0].Contains(strike.Posture) && parts.Skip(1).Any(t => t is "NA" or "AA");
            }
            string text = left.Value switch {
                "statetype" => a.Kind, "movetype" => a.Move,
                "p2statetype" => Other(a).Kind, "p2movetype" => Other(a).Move,
                "name" => "Zero", "authorname" => "TightRiam",
                _ => throw new InvalidDataException($"Unlinked text {left.Value}.")
            };
            return string.Equals(text, value, StringComparison.OrdinalIgnoreCase);
        }

        private float Fact(Actor a, string key) => key switch {
            "roundno" => _w.Round, "roundsexisted" => _w.Round - 1, "roundstate" => Phase,
            "teamside" => a.Seat + 1, "teammode" => 0, "turns" or "numenemy" or "palno" => 1,
            "ishelper" => Bit(a.Helper != 0), "win" => Bit(_w.Winner == a.Seat),
            "winko" => Bit(_w.Winner == a.Seat && _w.Finish == 1),
            "matchover" => Bit(_w.Wins[0] >= 2 || _w.Wins[1] >= 2), "alive" => Bit(!a.KO),
            "life" => a.Life, "power" => Root(a).Power, "ctrl" => Bit(a.Ctrl),
            "stateno" => a.State, "prevstateno" => a.Prev, "time" => a.Time,
            "anim" => a.Anim, "animtime" => AnimTime(a), "facing" => a.Facing,
            "hitpausetime" => a.Pause, "movehit" => a.MoveHit, "moveguarded" => a.MoveGuarded,
            "movecontact" => a.Contact, "hitover" => Bit(a.Hit.Time < 0),
            "hitshakeover" => Bit(a.Hit.Shake <= 0), "hitfall" => Bit(a.Hit.Fall),
            "canrecover" => Bit(a.Hit.Recover && a.Hit.FallTime >= 4),
            "inguarddist" => Bit(a.InGuardDist), "numtarget" => Bit(a.Target >= 0),
            "numpartner" or "numproj" or "projhit" => 0, "random" => _random.Next(),
            "vel x" => a.Vx, "vel y" => a.Vy, "pos y" => a.Y,
            "p2stateno" => Other(a).State, "p2life" => Other(a).Life,
            "p2dist x" => (int)((Other(a).X - a.X) * a.Facing),
            "p2bodydist x" => BodyDistance(a), "p2bodydist y" => VerticalDistance(a),
            "backedgebodydist" => BackEdge(a),
            _ => throw new InvalidDataException($"Unlinked fact {key}.")
        };

        private static float GetHit(Injury hit, string key) => key switch {
            "damage" => hit.Damage, "guarded" => Bit(hit.Guarded), "animtype" => hit.AnimType,
            "groundtype" => hit.GroundType, "airtype" => hit.AirType, "fall" => Bit(hit.Fall),
            "yvel" => hit.Vy, "yaccel" => hit.Accel, "fall.yvel" => hit.Bounce,
            "slidetime" => hit.Slide, "ctrltime" => hit.Ctrl, "hitshaketime" => hit.Shake,
            _ => throw new InvalidDataException($"Unlinked hit variable {key}.")
        };

        private static float Compare(float x, string op, float y) => Bit(op switch {
            "=" => x == y, "!=" => x != y, "<" => x < y, "<=" => x <= y, ">" => x > y, ">=" => x >= y,
            _ => throw new InvalidDataException($"Unsupported operator {op}.")
        });

        private static float Choose(float condition, float yes, float no) => condition != 0 ? yes : no;

        private float Eval(Actor a, Expr expression)
        {
            Expr[] args = expression.Args;
            string op = expression.Value;
            int Index() => (int)Eval(a, args[0]);
            switch (expression.Kind) {
                case "number": return float.Parse(op, CultureInfo.InvariantCulture);
                case "symbol": return Fact(a, op);
                case "redirect":
                    // The legacy TimeMod = period, remainder form is a tuple in the source IR.
                    if (args[0] is { Kind: "binary", Value: "=" } mod && mod.Args[0].Value == "timemod")
                        return Bit(a.Time % (int)Eval(a, mod.Args[1]) == Eval(a, args[1]));
                    return Eval(Redirect(a, args[0]), args[1]);
                case "call":
                    switch (op) {
                        case "numhelper":
                            int helper = Index();
                            return _w.Helpers.Count(h => h.Seat == a.Seat && h.Helper == helper && !h.Destroyed);
                        case "numtarget": return Bit(a.Target >= 0 && Other(a).Hit.Id == Index());
                        case "numexplod": return Bit(a.Effects.ContainsKey(Index()));
                        case "gethitvar": return GetHit(a.Hit, args[0].Value);
                        case "projhittime": return -1;
                        case "var": return a.Vars.GetValueOrDefault(Index());
                        case "fvar": return a.Floats.GetValueOrDefault(Index());
                        case "sysvar": return a.Sys.GetValueOrDefault(Index());
                        case "const": return Const(args[0].Value);
                        case "selfanimexist": return Bit(_data.Air.ContainsKey(Index()));
                        case "ifelse": return Choose(Eval(a, args[0]), Eval(a, args[1]), Eval(a, args[2]));
                        case "abs": return MathF.Abs(Eval(a, args[0]));
                        case "floor": return MathF.Floor(Eval(a, args[0]));
                        case "ceil": return MathF.Ceiling(Eval(a, args[0]));
                        default: throw new InvalidDataException($"Unlinked call {op}.");
                    }
                case "unary" when op == "!": return Bit(Eval(a, args[0]) == 0);
                case "unary" when op == "-": return -Eval(a, args[0]);
                case "legacy-animelem":
                    int age = _data.Air[a.Anim].ElementTime(a.Clock, Index());
                    return age == int.MinValue ? 0 : Compare(age, op, Eval(a, args[1]));
                case "interval":
                    float x = Eval(a, args[0]), lo = Eval(a, args[1]), hi = Eval(a, args[2]);
                    bool inside = (op[^2] == '[' ? x >= lo : x > lo) && (op[^1] == ']' ? x <= hi : x < hi);
                    return Bit(op[0] == '!' ? !inside : inside);
                case "group": case "binary":
                    if (op == "&&") return Bit(Eval(a, args[0]) != 0 && Eval(a, args[1]) != 0);
                    if (op == "||") return Bit(Eval(a, args[0]) != 0 || Eval(a, args[1]) != 0);
                    // P2 is removed from the targeting list at over-KO. EnemyNear
                    // is a separate redirect and continues to see the opposing root.
                    if (args[0].Kind == "symbol" && args[0].Value.StartsWith("p2", StringComparison.Ordinal) &&
                        Other(a).State == 5150) return 0;
                    if (args[1].Kind is "string" or "attr-mask") {
                        bool match = EqualText(a, args[0], args[1].Value);
                        return Bit(op == "=" ? match : !match);
                    }
                    float left = Eval(a, args[0]), right = Eval(a, args[1]);
                    return op switch {
                        "+" => left + right, "-" => left - right, "*" => left * right,
                        "/" => left / right, "%" => left % right, _ => Compare(left, op, right)
                    };
                default: throw new InvalidDataException($"Unlinked expression {expression.Kind}/{op}.");
            }
        }
    }
}
