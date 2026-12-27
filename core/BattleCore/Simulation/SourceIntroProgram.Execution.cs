using System.Collections.Immutable;
using System.Globalization;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceIntroProgram
{
    public sealed partial class Session
    {
        // Only the idle H peer and its name-only variant are in scope. The peer
        // owns no projectiles, commands, targets or attacks during this prefix.
        private sealed class ActionFrame(Session session, IntroMoment pre)
        {
            private readonly SourceRandomFrame _random = new(pre.Random);
            private ImmutableSortedDictionary<int, int> _ints = pre.Integers, _floats = pre.Floats;
            private readonly List<IntroHelper> _helpers = [.. pre.Helpers];
            private bool _intro;
            internal IntroRoot Root = pre.Root;
            internal readonly ImmutableArray<IntroEvent>.Builder Events = ImmutableArray.CreateBuilder<IntroEvent>();

            internal IntroMoment Finish()
            {
                // S0 tracks population, identity and animation only. With no keys
                // neither helper writes a parent slot or changes its own state.
                var helpers = _helpers.Select(h => h with {
                    Time = h.Time + 1, Air = session.Advance(h.Air)
                }).ToImmutableArray();
                return pre with {
                    AssertIntro = _intro, Integers = _ints, Floats = _floats, Random = _random.State,
                    Helpers = helpers, Root = Root with { Time = Root.Time + 1, Air = session.Advance(Root.Air) }
                };
            }

            internal bool Execute(int state)
            {
                foreach (var row in session.Image.States[state].Rows) {
                    if (row.Op == "null" || Eval(row.Guard) == 0) continue;
                    Events.Add(new(row.Site, Root));
                    switch (row.Op) {
                        case "integer": _ints = _ints.SetItem(row.Slot!.Value, Eval(row.Value!)); break;
                        case "float": _floats = _floats.SetItem(row.Slot!.Value, Eval(row.Value!)); break;
                        case "clearInt": _ints = _ints.Clear(); break;
                        case "clearFloat": _floats = _floats.Clear(); break;
                        case "assertspecial": _intro |= row.Arg == 1; break;
                        case "helper":
                            int id = row.Arg!.Value;
                            _helpers.Add(new(id, session._host.NextId + _helpers.Count, 0,
                                session.First(session.Image.Helpers[id])));
                            break;
                        case "changeanim": Root = Root with { Air = session.First(row.Arg!.Value) }; break;
                        case "changestate":
                            int target = row.Arg!.Value;
                            if (target < 0 || !session.Image.States.ContainsKey(target))
                                throw new InvalidDataException($"Unlinked opening target at {row.Site}.");
                            Root = Request(Root, target);
                            return true;
                        // Audio cues are observable events. All admitted velocity
                        // writes are zero and the only admitted defence factor is 1.
                        case "playsnd": case "stopsnd": case "velset": case "defencemulset": break;
                        default: throw new InvalidDataException($"Outside the opening domain at {row.Site}.");
                    }
                }
                return false;
            }

            private static int Bit(bool value) => value ? 1 : 0;
            private int Value(string symbol) => symbol switch {
                "roundno" => pre.Round, "roundsexisted" => pre.Round - 1, "roundstate" => pre.Phase,
                "stateno" => Root.Number, "time" => Root.Time, "facing" => pre.Facing,
                "anim" => Root.Air.Number, "animtime" => Root.Air.AnimTime,
                "life" => session.Image.Life, "teamside" => pre.Seat + 1, "random" => _random.Next(),
                "alive" or "numenemy" or "palno" => 1,
                "teammode" => 0, "turns" => 1,
                "hitpausetime" or "movehit" or "movecontact" or "moveguarded" or "projhit" or "ishelper"
                    or "vel x" or "vel y" or "numtarget" or "numpartner" or "winko" or "inguarddist" => 0,
                // The peer's 5900 immediately changes to 0 on its first action.
                "p2stateno" => pre.Frame == 0 && pre.Seat == 0 ? 5900 : 0,
                _ => throw new InvalidDataException($"Unsupported opening fact {symbol}.")
            };

            private string Text(Expr expr) => expr switch {
                { Kind: "symbol", Value: "movetype" or "p2movetype" } => "I",
                { Kind: "symbol", Value: "statetype" or "p2statetype" } => "S",
                { Kind: "redirect" } when expr.Args[0].Value is "enemy" or "enemynear" =>
                    expr.Args[1].Value switch {
                        "name" => session._host.Peer, "authorname" => "", "statetype" => "S", "movetype" => "I",
                        _ => throw new InvalidDataException("Unsupported peer text.")
                    },
                _ => throw new InvalidDataException("Unsupported string comparison.")
            };

            private int Redirect(Expr who, Expr what)
            {
                if (who.Value == "helper" && Eval(who.Args[0]) == 20000 &&
                    what.Value == "var" && Eval(what.Args[0]) == 59 && _helpers.Any(h => h.Id == 20000))
                    return 0; // No input to the AI switch or its parent.
                if (who.Value is not ("enemy" or "enemynear") || who.Args.Length > 0 && Eval(who.Args[0]) != 0)
                    throw new InvalidDataException("Unsupported intro redirect.");
                return what.Value switch {
                    "facing" => -pre.Facing, "roundsexisted" => pre.Round - 1, "life" => 1800,
                    "ctrl" => Bit(pre.Frame > 0 || pre.Seat == 1), "vel y" => 0,
                    _ => throw new InvalidDataException($"Unsupported peer read {what.Value}.")
                };
            }

            private int Eval(Expr e)
            {
                var a = e.Args;
                string op = e.Value;
                switch (e.Kind) {
                    case "number": return int.Parse(op, CultureInfo.InvariantCulture);
                    case "symbol": return Value(op);
                    case "redirect": return Redirect(a[0], a[1]);
                    case "call":
                        return op switch {
                            "var" => _ints.GetValueOrDefault(Eval(a[0])),
                            "numhelper" => HelperCount(Eval(a[0])),
                            "numexplod" or "numtarget" => 0, "projhittime" => -1,
                            "gethitvar" when a[0].Value == "damage" => 0,
                            "abs" => Math.Abs(Eval(a[0])),
                            _ => throw new InvalidDataException($"Unsupported opening call {op}.")
                        };
                    case "unary" when op == "!": return Bit(Eval(a[0]) == 0);
                    case "unary" when op == "-": return -Eval(a[0]);
                    case "legacy-animelem" when op == "=":
                        int start = session.Image.Air[Root.Air.Number].Take(Eval(a[0]) - 1).Sum();
                        return Bit(Root.Air.Tick - start == Eval(a[1]));
                    case "interval":
                        int x = Eval(a[0]), lo = Eval(a[1]), hi = Eval(a[2]);
                        bool inside = (op[^2] == '[' ? x >= lo : x > lo) && (op[^1] == ']' ? x <= hi : x < hi);
                        return Bit(op[0] == '!' ? !inside : inside);
                    case "group": case "binary":
                        if (op == "&&") return Bit(Eval(a[0]) != 0 && Eval(a[1]) != 0);
                        if (op == "||") return Bit(Eval(a[0]) != 0 || Eval(a[1]) != 0);
                        if (a[1].Kind == "string" && op is "=" or "!=") {
                            bool equal = a[0].Value != "command" &&
                                string.Equals(Text(a[0]), a[1].Value, StringComparison.OrdinalIgnoreCase);
                            return Bit(op == "=" ? equal : !equal);
                        }
                        // Only these bounds are read in the pinned idle arena.
                        // Neither spawn is within 10 units of its back edge.
                        if (op == "<=" && a[0].Kind == "redirect" && a[0].Args[1].Value == "backedgebodydist"
                            && a[1].Value is "5" or "10") return 0;
                        int left = Eval(a[0]), right = Eval(a[1]);
                        return op switch {
                            "=" => Bit(left == right), "!=" => Bit(left != right),
                            ">" => Bit(left > right), ">=" => Bit(left >= right),
                            "<" => Bit(left < right), "<=" => Bit(left <= right),
                            "*" => left * right, "%" => left % right,
                            _ => throw new InvalidDataException($"Unsupported opening operator {op}.")
                        };
                    default: throw new InvalidDataException($"Unsupported opening expression {e.Kind}.");
                }
            }
            private int HelperCount(int id) => _helpers.Count(h => h.Id == id);
        }
    }
}
