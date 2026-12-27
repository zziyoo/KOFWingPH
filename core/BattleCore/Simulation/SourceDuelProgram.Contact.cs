using System.Globalization;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceDuelProgram
{
    private sealed record Attack(int Id, int Damage, int Priority, char Posture, string GuardFlag, int Pause, int Shake,
        int GuardPause, int GuardShake, int Time, int Slide, int GuardSlide, int GuardCtrl, int AirTime,
        float X, float Y, float AirX, float AirY, float GuardX, float Accel, int GroundType,
        int AnimType, int AirAnimType, bool Fall, bool AirFall, bool Recover, int P2State,
        int Earn, int GuardEarn, int Give, int GuardGive, int Spark, int GuardSpark)
    {
        public int Attr => 64 | (Posture switch {
            'S' => 1, 'C' => 2, 'A' => 4, _ => throw new InvalidDataException("Unknown attack posture.")
        });
        public int GuardMask => GuardFlag switch {
            "H" => 1, "L" => 2, "M" => 3, _ => throw new InvalidDataException("Unknown guard height.")
        };
    }

    private sealed class Injury
    {
        public int Id = -1, Time = -1, Down, Shake, Slide, Ctrl, Damage, Power, Received;
        public int AnimType, GroundType, AirType, FallTime, Hits, Guards;
        public float Vx, Vy, Accel, Bounce = -4.5f;
        public bool Fall, Guarded, Recover, Frame;
        public int Attr, Source = -1, Raw;
        public Injury Copy() => (Injury)MemberwiseClone();
    }

    private sealed partial class Stepper
    {
        private Attack MakeAttack(Actor a, Row row)
        {
            var fields = row.Fields;
            float Number(string key) => Eval(a, row.Args[key]);
            int Integer(string key) => (int)Number(key);
            (int, int) Pair(string key)
            {
                string[] numbers = fields[key].Split(',');
                return (int.Parse(numbers[0], CultureInfo.InvariantCulture),
                    int.Parse(numbers[1], CultureInfo.InvariantCulture));
            }
            (float, float) Velocity(string key)
            {
                if (!row.Args.TryGetValue(key, out var e)) return (0, 0);
                return e.Kind == "redirect" ? (Eval(a, e.Args[0]), Eval(a, e.Args[1])) : (Eval(a, e), 0);
            }
            static int Reaction(string value) => value switch {
                "Light" => 0, "Medium" => 1, "Hard" => 2, "Back" => 3, "Up" => 4,
                _ => throw new InvalidDataException("Unsupported reaction.")
            };
            int type = fields["ground.type"] switch {
                "High" => 1, "Low" => 2, "Trip" => 3,
                _ => throw new InvalidDataException("Unsupported hit type.")
            };
            var (pause, shake) = Pair("pausetime");
            var (guardPause, guardShake) = Pair("guard.pausetime");
            var (x, y) = Velocity("ground.velocity");
            var (airX, airY) = Velocity("air.velocity");
            var (earn, guardEarn) = Pair("getpower");
            var (give, guardGive) = Pair("givepower");
            int slide = Integer("ground.slidetime");
            int anim = Reaction(fields.GetValueOrDefault("animtype", "Light"));
            bool fall = fields.GetValueOrDefault("fall") == "1";
            return new(Integer("id"), Integer("damage"), fields["priority"][0] - '0',
                fields["attr"][0], fields["guardflag"],
                pause, shake, guardPause, guardShake, Integer("ground.hittime"), slide,
                fields.ContainsKey("guard.slidetime") ? Integer("guard.slidetime") : slide,
                Integer("guard.ctrltime"), Integer("air.hittime"), x, y, airX, airY,
                fields.ContainsKey("guard.velocity") ? Number("guard.velocity") : x, Number("yaccel"),
                type, anim, fields.TryGetValue("air.animtype", out var air) ? Reaction(air) : anim,
                fall, fields.GetValueOrDefault("air.fall") == "1" || fall,
                fields.GetValueOrDefault("fall.recover") != "0",
                fields.ContainsKey("p2stateno") ? Integer("p2stateno") : -1,
                earn, guardEarn, give, guardGive,
                int.Parse(fields["sparkno"].AsSpan(1), CultureInfo.InvariantCulture),
                int.Parse(fields["guard.sparkno"].AsSpan(1), CultureInfo.InvariantCulture));
        }

        private float Front(Actor a) => Const(a.Airborne ? "air.front" : "ground.front");
        private float Back(Actor a) => Const(a.Airborne ? "air.back" : "ground.back");
        private float BodyDistance(Actor a)
        {
            Actor b = Other(a);
            float gap = (b.X - a.X) * a.Facing;
            return (int)(gap - Front(a) - (gap >= 0 ? Front(b) : -Back(b)));
        }

        // WinMUGEN's P2BodyDist Y uses the truncated origin delta.
        private int VerticalDistance(Actor a) => (int)(Other(a).Y - a.Y);

        private void Push(Actor left, Actor right)
        {
            left.X = ClampX(left, left.X);
            right.X = ClampX(right, right.X);
            if (left.X >= right.X)
                throw new InvalidOperationException("Unlinked side exchange.");
            float overlap = Math.Min(left.X + Front(left), right.X + Back(right)) -
                Math.Max(left.X - Back(left), right.X - Front(right));
            if (Phase is not (1 or 2 or 3) || overlap <= 0 ||
                Math.Abs(left.Y - right.Y) > Const("height") || Intersection(left, right, false) == null) return;
            float x = left.X, y = right.X;
            left.X = ClampX(left, x - overlap * .5f);
            right.X = ClampX(right, y + overlap * .5f);
            if (x - left.X + .0001f < overlap * .5f) right.X = ClampX(right, y + overlap);
            else if (right.X - y + .0001f < overlap * .5f) left.X = ClampX(left, x - overlap);
        }

        private Overlap? Intersection(Actor actor, Actor other, bool attack)
        {
            var a = _data.Air[actor.Anim];
            var b = _data.Air[other.Anim];
            int af = a.Flip[actor.Draw] ? -actor.Facing : actor.Facing;
            int bf = b.Flip[other.Draw] ? -other.Facing : other.Facing;
            var boxes = (attack ? a.Attack : a.Hurt)[actor.Draw];
            for (int i = 0; i < boxes.Length; ++i) {
                int[] x = boxes[i];
                foreach (int[] y in b.Hurt[other.Draw]) {
                    if (actor.Y + x[1] > other.Y + y[3] || actor.Y + x[3] < other.Y + y[1]) continue;
                    float l = actor.X + (af > 0 ? x[0] : -x[2]), r = actor.X + (af > 0 ? x[2] : -x[0]);
                    float ol = other.X + (bf > 0 ? y[0] : -y[2]), right = other.X + (bf > 0 ? y[2] : -y[0]);
                    if (l > right || ol > r) continue; // source accepts a shared edge
                    return new Overlap(i, new(SourceDuelRoot.Units(l), SourceDuelRoot.Units(r),
                        SourceDuelRoot.Units(-(actor.Y + x[3])), SourceDuelRoot.Units(-(actor.Y + x[1]))));
                }
            }
            return null;
        }

        private static bool WithinGuardRange(Actor a, Actor b)
        {
            float dx = (b.X - a.X) * a.Facing;
            return a.Move == "A" && dx > 0 && dx < a.AttackDist;
        }

        private Overlap? Eligible(Actor a, Actor b)
        {
            if (a.Move != "A") return null;
            b.InGuardDist = WithinGuardRange(a, b);
            if (a.Strike == null || a.Used || b.Immunity != 0 || b.Kind == "L" || b.KO) return null;
            var overlap = Intersection(a, b, true);
            if (overlap is {} box) _contacts.Add(new(a.Seat, b.Seat, Action(a), box.Index));
            return overlap;
        }

        private void Collide(Actor first, Actor second)
        {
            Actor p = _w.Roots[0], q = _w.Roots[1];
            Push(p, q);
            foreach (var helper in _w.Helpers)
                helper.InGuardDist = WithinGuardRange(Other(helper), helper);
            // Sample both directions before changing either move type. Two
            // equal-priority Hit attacks trade even if one seat runs first.
            Active(p);
            Active(q);
            var l = Eligible(p, q);
            var r = Eligible(q, p);
            if (l.HasValue && r.HasValue) {
                int priority = p.Strike!.Priority.CompareTo(q.Strike!.Priority);
                if (priority < 0) l = null;
                if (priority > 0) r = null;
            }
            if (l.HasValue) Connect(p, q, l.Value);
            if (r.HasValue) Connect(q, p, r.Value);
            foreach (var a in new[] { first, second })
                if (a.Seat == 0 ? r.HasValue : l.HasValue) React(a, Other(a));
        }

        private void Connect(Actor a, Actor b, Overlap overlap)
        {
            var d = a.Strike!;
            float defence = Const("defence") * (b.Move == "H" ? b.Defence : 1f) * b.FallDefence / 100f;
            var verdict = SourceMotionProgram.ResolveContact(new(b.Kind, b.Guard, false, false, false,
                d.GuardFlag is "H" or "M", d.GuardFlag is "L" or "M", false,
                b.Life, d.Damage, 0, true, true, false, false, Const("attack") / 100f, defence, true));
            bool guard = verdict.Blocked;
            bool air = b.Airborne;
            var old = b.Hit;
            var hit = new Injury {
                Id = d.Id, Damage = verdict.Amount, Guarded = guard, Frame = true,
                Attr = d.Attr, Source = a.Id, Raw = d.Damage,
                GroundType = d.GroundType, AirType = d.GroundType, Accel = d.Accel,
                Down = (int)Const("liedown.time"), Power = guard ? d.GuardGive : d.Give,
                Shake = guard ? d.GuardShake : d.Shake, Slide = guard ? d.GuardSlide : d.Slide,
                Ctrl = guard ? d.GuardCtrl : air ? d.AirTime : d.Time,
                Vx = (guard ? d.GuardX : air ? d.AirX : d.X) * -a.Facing,
                Vy = guard ? 0 : air ? d.AirY : d.Y,
                Fall = !guard && (old.Fall || (air ? d.AirFall : d.Fall)),
                Recover = !guard && d.Recover, Guards = old.Guards + Bit(guard),
                Hits = guard ? old.Hits : b.Move == "H" && !old.Guarded ? old.Hits + 1 : 1,
                Received = old.Received
            };
            if (hit.Fall && !air && hit.Vy == 0) hit.Vy = -.001f;
            hit.Time = guard ? d.Slide : (air || hit.Vy != 0 ? d.AirTime : d.Time) + 1;
            if (hit.Damage >= b.Life) {
                hit.Fall = true;
                if (!air && hit.Vy == 0) hit.Vx *= .66f;
                if (hit.Vx != 0) hit.Vx += 2.5f * Math.Sign(hit.Vx);
                if (hit.Vy <= 0) hit.Vy = Math.Min(hit.Vy - 2f, air ? -3f : -6f);
            }
            hit.AnimType = hit.Fall ? (d.AirAnimType >= 4 ? d.AirAnimType : 3)
                : air ? d.AirAnimType : d.AnimType;
            a.Counter = b.Move == "A";
            a.Used = true;
            a.Target = b.Id;
            a.Pause = Math.Max(0, (guard ? d.GuardPause : d.Pause) - 1);
            a.ContactType = guard ? 2 : 1;
            a.Contact = 1;
            a.ContactFrame = true;
            SpawnEffect(a, -1, guard ? d.GuardSpark : d.Spark, -2, false);
            if (guard) ++a.GuardCount;
            else ++a.HitCount;
            a.EarnedPower = guard ? d.GuardEarn : d.Earn;
            b.Hit = hit;
            Contact(a, b, overlap, hit);
        }

        private void React(Actor b, Actor a)
        {
            var d = a.Strike!;
            var hit = b.Hit;
            var reaction = new BattleReaction(b.Kind, b.Y == 0, hit.GroundType == 3, hit.Guarded,
                hit.Damage >= b.Life, d.Y != 0, false);
            int state = SourceMotionProgram.ReactionState(reaction);
            b.Pause = 0;
            b.Move = "H";
            if (!hit.Guarded && d.P2State >= 0) {
                Request(b, d.P2State, 0, a.Seat);
                b.Prev = state;
            } else {
                if (!hit.Guarded && state != 5070 && reaction.ForceStand && b.Kind == "C") b.Kind = "S";
                Request(b, state, 0, b.Seat);
            }
        }
    }
}
