using System.Globalization;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceDuelProgram
{
    private sealed partial class Stepper
    {
        // A request is observable immediately, but the type, velocity and
        // animation in the destination header take effect only at init.
        private void Request(Actor a, int state, int? ctrl = null, int? owner = null)
        {
            if (state < 0 || !_data.States.ContainsKey(state))
                throw new InvalidOperationException($"Unlinked state {state}.");
            if (ctrl.HasValue) a.Ctrl = ctrl != 0;
            a.Prev = a.State;
            a.State = state;
            a.Time = 0;
            a.Pending = true;
            a.Owner = owner ?? a.Owner;
            a.Once.Clear();
            Event(a, "request");
        }

        private void ChangeAnim(Actor a, int number, int owner)
        {
            if (!_data.Air.ContainsKey(number)) throw new InvalidOperationException($"Unlinked AIR {number}.");
            a.Anim = number;
            a.AnimOwner = owner;
            a.Clock = a.Index = a.Age = a.Draw = a.Loops = 0;
            // ChangeAnim2 updates the borrowed table but has no ChangeAnim callback.
            if (owner == a.Seat) Event(a, "anim");
        }

        private void Initialize(Actor a)
        {
            var body = _data.States[a.State];
            if (body.Kind != "U") a.Kind = body.Kind;
            if (body.Physics != "U") a.Physics = body.Physics;
            a.Move = body.Move;
            a.Contact = a.HitCount = a.GuardCount = 0;
            a.Used = a.Counter = false;
            a.Strike = null;
            a.AttackDist = Const("attack.dist");
            if (body.Velocity != null) (a.Vx, a.Vy) = (body.Velocity[0], body.Velocity[1]);
            if (body.Anim.HasValue) ChangeAnim(a, body.Anim.Value, a.Seat);
            if (body.Ctrl.HasValue) a.Ctrl = body.Ctrl != 0;
            a.Pending = false;
            if (a.Helper == 0 && a.Move == "A")
                Emit(BattleEventType.MoveStarted, a.Seat, a.Seat, Action(a));
            Event(a, "init");
        }

        private void Positive(Actor a)
        {
            for (int n = 0; n < 16; n++) {
                if (a.Pending && a.Pause == 0) Initialize(a);
                if (!Execute(a, a.State)) return;
            }
            throw new InvalidOperationException("Source state cycle.");
        }

        private void Spawn(Actor parent, Row row)
        {
            int id = (int)Eval(parent, row.Args["id"]);
            if (id is not (8000 or 20000 or 12000) || id != (int)Eval(parent, row.Args["stateno"]))
                throw new InvalidOperationException($"Unlinked helper {id}.");
            if (parent.Helper != 0) throw new InvalidOperationException("Nested helpers are not linked.");
            int slot = 1;
            while (_w.Helpers.Any(h => h.Seat == parent.Seat && h.Slot == slot)) ++slot;
            var child = new Actor {
                Slot = slot, RedLife = (int)Const("life"),
                PauseMove = int.Parse(row.Fields["pausemovetime"], CultureInfo.InvariantCulture),
                SuperMove = int.Parse(row.Fields["supermovetime"], CultureInfo.InvariantCulture),
                Seat = parent.Seat, Id = ++_w.LastId, Helper = id, Owner = parent.Seat,
                AnimOwner = parent.Seat, Life = (int)Const("life"), X = parent.X, Y = parent.Y,
                Facing = row.Fields.GetValueOrDefault("facing") == "-1" ? -parent.Facing : parent.Facing,
                Input = row.Fields.GetValueOrDefault("keyctrl") == "1" ? new(_data.Commands.Length) : null
            };
            _w.Helpers.Add(child);
            ChangeAnim(child, 0, child.Seat);
            Request(child, id, 1);
        }

        private bool Execute(Actor a, int state)
        {
            foreach (var r in _data.States[state].Rows) {
                if (r.Op == "null" || a.Pause > 0 && !r.Pause || r.Once && a.Once.Contains(r.Site)) continue;
                // Human palette 1 cannot enter either timed mode. GameTime
                // includes menu ticks, so only discard a provably false conjunction.
                if (r.Site is "ST1@373" or "ST1@395" && a.Vars.GetValueOrDefault(r.Site == "ST1@373" ? 12 : 13) == 0)
                    continue;
                if (Eval(a, r.Guard) == 0) continue;
                if (r.Once) a.Once.Add(r.Site);
                Event(a, "site", r.Site);

                int? ctrl = r.Fields.TryGetValue("ctrl", out var flag) ? int.Parse(flag, CultureInfo.InvariantCulture) : null;
                float Arg(string key) => Eval(a, r.Args[key]);
                int Integer(string key = "value") => checked((int)Arg(key));
                switch (r.Op) {
                    case "changestate":
                        Request(a, Integer(), ctrl);
                        return true;
                    case "selfstate":
                        Request(a, Integer(), ctrl, a.Seat);
                        return true;
                    case "changeanim": ChangeAnim(a, Integer(), a.Seat); break;
                    case "changeanim2": ChangeAnim(a, Integer(), a.Owner); break;
                    case "ctrlset": a.Ctrl = Integer() != 0; break;
                    case "statetypeset":
                        a.Kind = r.Fields.GetValueOrDefault("statetype", a.Kind).ToUpperInvariant();
                        a.Physics = r.Fields.GetValueOrDefault("physics", a.Physics).ToUpperInvariant();
                        a.Move = r.Fields.GetValueOrDefault("movetype", a.Move).ToUpperInvariant();
                        break;
                    case "assertspecial":
                        switch (r.Fields["flag"].ToLowerInvariant()) {
                            case "intro": _w.IntroHeld = true; break;
                            case "roundnotover": _w.HoldWin = true; break;
                            case "nowalk": a.NoWalk = true; break;
                            case "nobardisplay" or "noshadow" or "noairguard" or "nojugglecheck" or "noautoturn": break;
                            default: throw new InvalidOperationException($"Unlinked assertion at {r.Site}.");
                        }
                        break;
                    case "varrangeset":
                        if (r.Fields.ContainsKey("fvalue")) a.Floats.Clear();
                        else a.Vars.Clear();
                        break;
                    case "varrandom":
                        if (r.Fields["range"] != "0,1") throw new InvalidOperationException("Unknown random range.");
                        a.Vars[Integer("v")] = _random.NextRange(0, 1);
                        break;
                    case "varset": case "varadd":
                        int index = int.Parse(r.Fields["slot"], CultureInfo.InvariantCulture);
                        if (r.Fields["bank"] == "fvar") a.Floats[index] = Arg("value");
                        else {
                            var bank = r.Fields["bank"] == "sysvar" ? a.Sys : a.Vars;
                            int value = Integer() + (r.Op == "varadd" ? bank.GetValueOrDefault(index) : 0);
                            if (index == 59 && value != 0 && (a.Helper == 0 || value != -1))
                                throw new InvalidOperationException("Outside the human command library.");
                            bank[index] = value;
                        }
                        break;
                    case "velset":
                        if (r.Args.ContainsKey("x")) a.Vx = Arg("x");
                        if (r.Args.ContainsKey("y")) a.Vy = Arg("y");
                        break;
                    case "velmul": a.Vx *= Arg("x"); break;
                    case "veladd":
                        if (r.Args.ContainsKey("x")) a.Vx += Arg("x");
                        if (r.Args.ContainsKey("y")) a.Vy += Arg("y");
                        break;
                    case "posset": a.Y = Arg("y"); break;
                    case "posadd": a.X += a.Facing * Arg("x"); break;
                    case "posfreeze": a.Freeze = true; break;
                    case "width": a.Edge = Eval(a, r.Args["edge"].Args[0]); break;
                    case "attackdist": a.AttackDist = Arg("value"); break;
                    case "defencemulset": a.Defence = 1f / Arg("value"); break;
                    case "hitdef":
                        a.Strike = MakeAttack(a, r);
                        a.Used = false;
                        break;
                    case "hitvelset":
                        if (r.Fields.ContainsKey("x")) a.Vx = a.Hit.Vx * a.Facing;
                        if (r.Fields.ContainsKey("y")) a.Vy = a.Hit.Vy;
                        break;
                    case "hitfallvel": a.Vy = a.Hit.Bounce; break;
                    case "hitfallset": a.Hit.Fall = Integer() != 0; break;
                    case "nothitby":
                        // The only admitted attacks are NA. Throw-only masks cannot affect them.
                        if (r.Fields.GetValueOrDefault("value") == "SCA" || r.Fields.GetValueOrDefault("value2") == "SCA")
                            a.Immunity = r.Fields.ContainsKey("time") ? Integer("time") : 1;
                        break;
                    case "helper": Spawn(a, r); break;
                    case "destroyself" when a.Helper != 0: a.Destroyed = true; return false;
                    case "explod":
                        SpawnEffect(a, Integer("id"), Integer("anim"), Integer("removetime"),
                            r.Fields.ContainsKey("postype"));
                        break;
                    case "removeexplod":
                        RemoveEffects(a, Integer("id"));
                        break;
                    case "modifyexplod":
                        ScaleEffects(a, Integer("id"), r.Args["scale"].Args[0]);
                        break;
                    // No admitted definition has nonzero fall.damage. These
                    // effects have no combat writes. Preserve their dispatch sites.
                    case "hitfalldamage": case "fallenvshake": case "playsnd": case "stopsnd":
                    case "envcolor": case "afterimage": case "forcefeedback": case "makedust":
                    case "gamemakeanim": break;
                    default: throw new InvalidOperationException($"Unlinked {r.Op} at {r.Site}.");
                }
            }
            return false;
        }
    }
}
