using System.Collections.Immutable;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceMotionProgram
{
    private sealed class ActionFrame : Conditions
    {
        private readonly SourceMotionProgram _program;
        private readonly int _raw;
        private MotionMoment Pre => Start!;
        private readonly ImmutableArray<MotionSite>.Builder _sites = ImmutableArray.CreateBuilder<MotionSite>();
        private readonly ImmutableArray<int>.Builder _requests = ImmutableArray.CreateBuilder<int>();
        private readonly int[] _scans = new int[3];
        private ImmutableSortedDictionary<int, int> _floats;
        private string _physics;
        private bool _noWalk, _noAirGuard;
        private int _frontEdge;
        private float _x;

        internal ActionFrame(SourceMotionProgram program, MotionMoment pre, int raw)
            : base(program._image, pre, raw)
        {
            (_program, _raw) = (program, raw);
            (_floats, _physics, _x) = (pre.Floats, pre.Physics, pre.X);
        }

        // Basic actions in char.actionPrepare precede all three negative states.
        // A request updates StateNo/Time now, but keeps type, Ctrl and AIR until init.
        private void Prepare()
        {
            if (Root.Ctrl) {
                if (Kind == "S" && Keys.U > 0) Request(40);
                else if (Kind == "S" && Keys.D > 0) {
                    if (Root.Number != 100) Vx = 0;
                    Request(10);
                } else if (Kind == "C" && Keys.D <= 0) Request(12);
                else if (!Pre.NoWalk && Kind == "S" && (Keys.F > 0) != (Keys.B > 0) && Root.Number != 20)
                    Request(20);
            }
            if (Root.Number == 20 && (Keys.B > 0) == (Keys.F > 0)) Request(0);
        }

        private void Request(int target, int? ctrl = null)
        {
            if (target < 0 || !Data.States.ContainsKey(target))
                throw new InvalidDataException($"Unlinked S1 target {target}.");
            _requests.Add(target);
            Root = new(target, Root.Number, 0, true, ctrl.HasValue ? ctrl != 0 : Root.Ctrl, Root.Air);
        }

        private void RunPositive()
        {
            while (true) {
                if (_requests.Count > 12) throw new InvalidDataException("State cycle.");
                if (Root.Pending) {
                    var body = Data.States[Root.Number];
                    Kind = body.Kind!;
                    _physics = body.Physics!;
                    if (body.Reset) Vx = Vy = 0;
                    Root = Root with {
                        Air = body.Anim.HasValue ? _program.First(body.Anim.Value) : Root.Air,
                        Ctrl = body.Ctrl.HasValue ? body.Ctrl != 0 : Root.Ctrl, Pending = false
                    };
                }
                if (!RunState(Root.Number)) break;
            }
        }

        private bool RunState(int n)
        {
            foreach (var r in Data.States[n].Rows) {
                if (n < 0) _scans[n + 3]++;
                if (r.Op == "null") continue;
                // The two pure palette effects use an external menu clock.
                // Both parities are inert while the associated timer is zero.
                if (r.Op == "palfx" && r.Site is "ST1@373" or "ST1@395" &&
                    Ints.GetValueOrDefault(r.Site == "ST1@373" ? 12 : 13) == 0) continue;
                if (Eval(r.Guard) == 0) continue;
                _sites.Add(new(0, r.Site, Root.Number, Root.Time, Ints.TryGetValue(59, out var v) ? v : null));
                int Value() => checked((int)Eval(r.Value!));
                switch (r.Op) {
                    case "changestate": Request(Value(), r.Ctrl); return true;
                    case "changeanim": Root = Root with { Air = _program.First(Value()) }; break;
                    case "ctrlset": Root = Root with { Ctrl = Value() != 0 }; break;
                    case "statetypeset":
                        Kind = r.Kind ?? Kind;
                        _physics = r.Physics ?? _physics;
                        break;
                    case "assertspecial":
                        if (r.Flag == "nowalk") _noWalk = true;
                        else if (r.Flag == "noairguard") _noAirGuard = true;
                        else if (r.Flag is not ("noautoturn" or "nojugglecheck"))
                            throw new InvalidDataException($"Unexpected flag at {r.Site}.");
                        break;
                    case "var": case "var+":
                        int key = r.Slot!.Value;
                        int next = Value() + (r.Op == "var+" ? Ints.GetValueOrDefault(key) : 0);
                        if (key == 59 && next != 0) throw new InvalidDataException("Outside human control.");
                        Ints = Ints.SetItem(key, next);
                        break;
                    case "sysvar": Sys = Sys.SetItem(r.Slot!.Value, Value()); break;
                    case "fvar" when Eval(r.Value!) == 1: _floats = _floats.SetItem(r.Slot!.Value, 1); break;
                    case "velset":
                        if (r.X != null) Vx = Eval(r.X);
                        if (r.Y != null) Vy = Eval(r.Y);
                        break;
                    case "velmul": Vx *= Eval(r.X!); break;
                    case "veladd": Vx += Eval(r.X!); Vy += Eval(r.Y!); break;
                    case "posset": Y = Eval(r.Y!); break;
                    case "width" when r.Site == "ST1@672": _frontEdge = 5; break;
                    case "defencemulset" when Eval(r.Value!) == 1: break;
                    case "playsnd": case "stopsnd": case "afterimage": break;
                    default: throw new InvalidDataException($"Outside the S1 domain at {r.Site}.");
                }
            }
            return false;
        }

        private void Physics()
        {
            _x += Vx * Pre.Facing;
            Y += Vy;
            switch (_physics) {
                case "S":
                    Vx *= Data.Constants["stand.friction"];
                    if (Math.Abs(Vx) < 1) Vx = 0;
                    break;
                case "C": Vx *= Data.Constants["crouch.friction"]; break;
                case "A":
                    Vy += Data.Constants["yaccel"];
                    if (Vy > 0 && Y >= 0 && Root.Number != 105) {
                        Request(52);
                        RunPositive();
                    }
                    break;
                case "N": break;
                default: throw new InvalidDataException("Unsupported physical mode.");
            }
            // Keep a 30-unit clearance from Peer, and stay within the
            // 320 - 15 - 15 usable stage span with Peer fixed at +95.
            float gap = 95 - _x * Pre.Facing;
            if (gap < 30 || gap > 290)
                throw new InvalidOperationException("Motion would require contact or stage boundaries.");
        }

        internal MotionTick Run()
        {
            Prepare();
            for (int n = -3; n <= -1; n++) RunState(n);
            RunPositive();
            Physics();
            var helpers = _program.StepHelpers(Pre.Helpers, Keys, _raw, Pre.Seat, Root.Number, Ints,
                (id, site, v59) => {
                    var h = Pre.Helpers.Single(h => h.Id == id);
                    _sites.Add(new(id, site, h.State, h.Time, v59));
                });
            Root = Root with { Time = Root.Time + 1, Air = _program.Advance(Root.Air) };
            var end = new MotionMoment(Pre.Seat, Pre.Frame + 1, Pre.Facing, Root, Kind, _physics,
                _x, Y, Vx, Vy, Random!.State, Ints, _floats, Sys, Keys, helpers, _noWalk, _noAirGuard, _frontEdge);
            return new(Pre, end, _sites.ToImmutable(), _requests.ToImmutable(), [.._scans]);
        }
    }
}
