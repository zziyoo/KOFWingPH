using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceDuelProgram
{
    private sealed partial class Stepper
    {
        // S2 blank stage, round.def and legacy fight-screen defaults.
        private const int StartWait = 30, Control = 4, OverWait = 45, HitTime = 10;
        private const int WinTime = 45, OverTime = 120, FadeOut = 30;
        private int Phase => PhaseOf(_w);
        private float _speed = 100;
        public static int PhaseOf(World w) => w.Intro > Control + 1 ? 0 : w.Intro > 0 ? 1 :
            w.Finish == 0 ? 2 : w.Intro < -OverWait ? 4 : 3;

        public void StartRound()
        {
            ++_w.Round;
            _w.Intro = StartWait + Control + 1;
            _w.Timer = 99 * 60;
            _w.Slow = 60;
            _w.Tick = 0;
            _w.TickTime = 0;
            _w.NextTime = 1;
            _w.Effects.Clear();
            _w.Finish = 0;
            _w.Winner = -1;
            _w.Pose = WinTime;
            _w.Wait = 900;
            _w.Camera = 0;
            _w.Scale = 1;
            _w.IntroHeld = _w.CallElapsed = _w.HoldWin = _w.RoundOver = false;
            var previous = _w.Roots;
            _w.Helpers.Clear();
            _w.Roots = new Actor[2];
            for (int i = 0; i < 2; i++) {
                Actor? old = previous.Length == 0 ? null : previous[i];
                var a = _w.Roots[i] = new Actor {
                    Seat = i, Id = 56 + i, Owner = i, AnimOwner = i, Life = (int)Const("life"),
                    RedLife = (int)Const("life"), Power = old?.Power ?? 0, Vars = old == null ? new() : new(old.Vars),
                    Facing = 1 - 2 * i, X = i == 0 ? -60 : 60, Input = new(_data.Commands.Length)
                };
                if (old != null) ChangeAnim(a, 0, i);
                Request(a, 5900);
            }
        }

        private void Round(int p1, int p2)
        {
            if (_w.RoundOver) StartRound();
            if (_w.Intro > 0) {
                if (_w.Intro > Control && ((p1 | p2) & ~15) != 0)
                    throw new InvalidOperationException("Skipping the introduction is not linked.");
                if (_w.Intro == Control && !_w.CallElapsed) _w.CallElapsed = true;
                else if (_w.Intro != Control + 1 || !_w.IntroHeld) --_w.Intro;
                if (_w.Intro == 0)
                    foreach (var a in _w.Roots) {
                        a.Ctrl = true;
                        if (a.State != 0) Request(a, 0, 1, a.Seat);
                    }
            }
            if (_w.Intro == 0 && _w.Finish == 0) {
                if (--_w.Timer <= 0) throw new InvalidOperationException("Time-over is not linked.");
                if (_w.Roots[0].KO && _w.Roots[1].KO)
                    throw new InvalidOperationException("Double KO is not linked.");
                if (_w.Roots[0].KO || _w.Roots[1].KO) {
                    _w.Winner = _w.Roots[0].KO ? 1 : 0;
                    _w.Finish = 1;
                    Emit(BattleEventType.Knockout, _w.Winner, 1 - _w.Winner, null);
                }
            }
            if (_w.Finish != 0) {
                --_w.Intro;
                if (_w.Intro == -HitTime) ++_w.Wins[_w.Winner];
                if (_w.Intro == -OverWait - 1) {
                    if (_w.Wait > 0 && _w.Roots.Any(a => a.State != 5150 && !(a.Ctrl && a.Move == "I" && a.Kind == "S")))
                        ++_w.Intro;
                    else foreach (var a in _w.Roots) a.Ctrl = false;
                }
                if (_w.Wait > 0) --_w.Wait;
                if (_w.Pose < 0 && ((p1 | p2) & ~15) != 0)
                    throw new InvalidOperationException("Skipping victory poses is not linked.");
                if (_w.Intro < -OverWait && --_w.Pose == 0)
                    Request(_w.Roots[_w.Winner], 180, null, _w.Winner);
                if (_w.HoldWin && _w.Intro == -OverWait - 2 - OverTime + FadeOut) ++_w.Intro;
                if (_w.Intro < -OverWait - OverTime) {
                    _w.RoundOver = true;
                    var outcome = _w.Winner == 0 ? RoundOutcome.P1Win : RoundOutcome.P2Win;
                    Emit(BattleEventType.RoundEnded, _w.Winner, -1, null, (int)outcome);
                    _w.Done = _w.Wins[_w.Winner] == 2;
                }
                if (_w.Slow > 0) {
                    float slow = .25f;
                    if (_w.Slow < 45) slow += (1 - slow) * ((45 - _w.Slow) / 45f);
                    _speed *= slow;
                    --_w.Slow;
                }
            }
            _w.IntroHeld = _w.HoldWin = false;
        }

        // Logic consumes the queued render increment only when the previous increment
        // has run out. At this fixed host speed every successful Step is a logic tick.
        private void AdvanceClock()
        {
            if ((int)_w.TickTime <= _w.Tick) {
                _w.TickTime += _w.NextTime;
                _w.NextTime = _speed;
            }
            if ((int)_w.TickTime <= _w.Tick) throw new InvalidOperationException("Unlinked sub-tick speed.");
            ++_w.Tick;
        }

        private void Sample(Actor a, int raw)
        {
            a.Flip = a.Facing < 0;
            if (a.Input == null) return;
            if (_w.Intro <= -OverWait && _w.Pose >= 0) a.Input = new(_data.Commands.Length);
            else a.Input.Sample(raw, a.Facing, a.Pause > 0, _data.Commands);
        }

        private void Prepare(Actor a)
        {
            if (a.Helper == 0) {
                var keys = a.Input!;
                if (a.Ctrl) {
                    if (a.Guard && a.InGuardDist && !a.InGuard && a.Kind != "L" && keys.Back)
                        Request(a, 120);
                    else if (a.Kind == "S" && keys.Up && _w.Intro >= 0 && a.State != 40) Request(a, 40);
                    else if (a.Kind == "S" && keys.Down && a.State != 10) {
                        if (a.State != 100) a.Vx = 0;
                        Request(a, 10);
                    } else if (a.Kind == "C" && !keys.Down && a.State != 12) Request(a, 12);
                    else if (!a.NoWalk && a.Kind == "S" && keys.Forward != (!a.InGuardDist && keys.Back) &&
                             a.State != 20) Request(a, 20);
                }
                if (a.State == 20 && keys.Forward == keys.Back) Request(a, 0);
            }
            if (a.Pause == 0) {
                a.Edge = 0;
                a.Freeze = a.NoWalk = false;
                if (a.Immunity > 0) --a.Immunity;
            }
        }

        private void Enter(Actor a, int state)
        {
            Request(a, state);
            Positive(a);
        }

        private void RunActor(Actor a)
        {
            if (a.Helper == 0) {
                if (a.Owner == a.Seat) Execute(a, -3);
                Execute(a, -2);
            }
            if (a.Owner == a.Seat && a.Input != null) Dispatch(a);
            Positive(a);
            if (a.Destroyed) return;

            a.Guard = ((a.Ctrl || a.State == 52) && a.Move == "I" || a.InGuard) &&
                a.Input?.Back == true && a.Kind is "S" or "C";
            if (a.Ctrl && a.Guard && a.InGuardDist && !a.InGuard) Enter(a, 120);
            if (a.Pause == 0) {
                if (a.State == 5110 && a.Time > 0 && a.Hit.Down <= 0 && !a.KO) Enter(a, 5120);
                if (a.State == 140 && a.Time >= _data.Air[a.Anim].Total) Enter(a, a.Kind == "C" ? 11 : 0);
                Physics(a);
                ++a.Time;
                if (a.Contact > 0) ++a.Contact;
                a.Draw = a.Index;
                if (a.InGuard) a.Guard = true;
                Settle(a);
            }
            a.Power = Math.Min((int)Const("power"), a.Power + a.Hit.Power + a.EarnedPower);
            a.Hit.Power = a.EarnedPower = 0;
        }

        private void Physics(Actor a)
        {
            if (!a.Freeze) {
                a.X += a.Vx * a.Facing;
                a.Y += a.Vy;
            }
            switch (a.Physics) {
                case "S":
                    a.Vx *= Const("stand.friction");
                    if (MathF.Abs(a.Vx) < 1) a.Vx = 0;
                    break;
                case "C": a.Vx *= Const("crouch.friction"); break;
                case "A":
                    a.Vy += Const("yaccel");
                    if (a.Vy > 0 && a.Y >= 0 && a.State != 105) Enter(a, 52);
                    break;
                case "N": break;
                default: throw new InvalidOperationException($"Unlinked physics {a.Physics}.");
            }
        }

        private void Settle(Actor a)
        {
            var h = a.Hit;
            if (a.Move == "H") {
                a.Life = Math.Max(0, a.Life - h.Damage);
                if (!h.Guarded) a.RedLife = a.Life == 0 ? 0 : Math.Max(a.Life, a.RedLife - (int)(h.Raw * .75f));
                h.Received = h.Guarded ? 0 : h.Received + h.Damage;
                if (h.Shake > 0) --h.Shake;
                if (h.Fall) ++h.FallTime;
                if (a.State is 5070 or 5100 && a.Time == 1)
                    a.FallDefence *= 1f + Const("fall.defence_up") / 100f;
            } else {
                h.Shake = h.Received = h.Guards = 0;
                a.FallDefence = 1;
                h.Fall = false;
                h.Id >>= 31;
                h.Down = (int)Const("liedown.time");
            }
            h.Raw = h.Damage = 0;
            if (h.Shake <= 0 && h.Time >= 0) --h.Time;
            if (h.Down > 0 && a.State == 5110) --h.Down;
        }

        private void Finish(Actor a)
        {
            // These flags describe the actor before this frame's contact pass.
            a.AttackFlag = Bit(a.Move != "I");
            a.HitFlag = a.Move == "H" ? (a.Hit.Fall ? 2 : 1) : 0;
            a.ContactFrame = a.Hit.Frame = false;
            a.InGuardDist = false;
            if (a.Pause > 0) {
                --a.Pause;
                return;
            }
            if (a.Life <= 0) {
                a.KO = true;
                a.Ctrl = false;
            }
            if (a.Helper == 0 && (a.Move != "H" || a.State == 5150) && Other(a).Target == a.Id)
                Other(a).Target = -1;
            var air = _data.Air[a.Anim];
            if (++a.Age == air.Ticks[a.Index]) {
                a.Age = 0;
                if (++a.Index == air.Ticks.Length) a.Index = air.Loop;
            }
            if (a.Clock == air.Total) {
                a.Clock = air.Start;
                ++a.Loops;
            }
            ++a.Clock;
        }

        private static int Priority(Actor a) => a.Move switch { "A" => 2, "I" => 1, _ => 0 };

        public void Run(int p1, int p2)
        {
            Round(p1, p2);
            var (first, second) = (_w.Roots[0], _w.Roots[1]);
            if (Priority(second) > Priority(first)) (first, second) = (second, first);

            Sample(_w.Roots[0], p1);
            Sample(_w.Roots[1], p2);
            foreach (var h in _w.Helpers) Sample(h, h.Seat == 0 ? p1 : p2);
            Prepare(first);
            Prepare(second);
            foreach (var h in _w.Helpers) Prepare(h);
            RunActor(first);
            RunActor(second);
            // New helpers also execute on their creation tick, but only
            // sample their own key buffers starting on the following tick.
            for (int i = 0; i < _w.Helpers.Count; ++i) RunActor(_w.Helpers[i]);
            _w.Helpers.RemoveAll(h => h.Destroyed);
            var tracking = Track();
            Finish(first);
            Finish(second);
            foreach (var h in _w.Helpers) Finish(h);
            Collide(first, second);
            UpdateEffects();
            UpdateCamera(tracking);
            AdvanceClock();
            ++_w.Frame;
            _w.Random = _random.State;
        }
    }
}
