using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

/// <summary>First winning source command outside the linked human domain. The step is atomic.</summary>
public sealed class SourceDuelDeniedException(int seat, int state, int line)
    : InvalidOperationException($"Unsupported P{seat + 1} command at CMD@{line} ({state}).")
{
    public int Seat { get; } = seat;
    public int State { get; } = state;
    public int Line { get; } = line;
}

public sealed record DuelEvent(string Kind, int Seat, int Helper, int State, int Time,
    string Site, int Anim, int AnimOwner);

public sealed record DuelFrame(int Frame, int[] Input, bool Done, DuelEvent[] Events, DuelScene End);
public sealed record DuelScene(int Round, int Phase, int[] Wins, int Finish, int Winner, int Timer,
    int Seed, int MatchTime, int Intro, int Slow, int LastId, DuelActor[] Roots, DuelActor[] Helpers,
    DuelCamera Camera);
public sealed record DuelCamera(int XBits, int ScaleBits, int MinimumBits, int MaximumBits);
public sealed record DuelActor(int Seat, int Id, int Helper, int State, int Prev, int Time,
    bool Pending, int Owner, bool Ctrl, string Kind, string Move, string Physics, int Life, int Power,
    int Facing, float X, float Y, int[] PosBits, int[] VelBits, int Anim, int AnimOwner, int Elem, int Age,
    int Draw, int AnimTime, int AnimClock, int Loops, Dictionary<int, int> Vars,
    Dictionary<int, int> FloatBits, Dictionary<int, int> SysVars, string[] Commands, DuelBuffer Buffer,
    int Contact, int MoveHit, int MoveGuarded, int HitCount, int GuardCount, bool Counter,
    int PendingDamage, bool Guarded, bool Guard, int GivenPower, int EarnedPower, int DownTime,
    bool InGuardDist, bool KO, int Pause, bool HitPause, DuelHitDef HitDef, DuelGetHit GetHit, int[] Targets);
public sealed record DuelReader(bool[] SocdAllow, bool[] SocdFirst, bool[] ButtonAssistBuffer);
public sealed record DuelVariant(int Group, int Index, int Remaining, int Age, int StepAge, bool Complete,
    bool[] Completed, int[] Timers);
public sealed record DuelBuffer(int[] Ages, int[] Previous, DuelReader? Reader, DuelVariant[] Active);
public sealed record DuelHitDef(int Id, int Damage, int Chip, int Priority, int[] HitPause, int[] GuardPause,
    int P2State, int[] Targets);
public sealed record DuelGetHit(int Id, int HitTime, int Shake, int Slide, int CtrlTime,
    int[] VelocityBits, bool Fall, int Hits, int Guards, int Received);

/// <summary>
/// Two human roots on the pinned 320-unit stage. The only session inputs are physical keys and
/// opaque, same-session cuts. Neither linking nor stepping requires an engine, files or a trace.
/// </summary>
public sealed partial class SourceDuelProgram
{
    public const string ImageSha256 = "926588CADC06FA4F84F79DFF75F99321DAA3080567EA6A43BC3D01203A4129B7";
    private sealed record Expr(string Kind, string Value, Expr[] Args);
    private sealed record Row(string Site, string Op, Expr Guard, Dictionary<string, string> Fields,
        Dictionary<string, Expr> Args, bool Pause, bool Once);
    private sealed record Body(string Kind, string Move, string Physics, int? Ctrl, int? Anim,
        float[]? Velocity, bool Face, Row[] Rows);
    private sealed record Animation(int[] Ticks, int Loop, bool[] Flip, int[][][] Attack, int[][][] Hurt)
    {
        public int Total { get; } = Ticks[^1] == -1 ? -1 : Ticks.Sum();
        public int Start { get; } = Ticks.Take(Loop).Sum();
        private readonly int[] _starts = Ticks.Select((_, i) => Ticks.Take(i).Sum()).ToArray();
        public int ElementTime(int tick, int element) =>
            element < 1 || element > Ticks.Length ? int.MinValue : tick - _starts[element - 1];
    }
    private sealed record Image(int Version, bool Hidden, Dictionary<int, Body> States,
        Dictionary<int, Animation> Air, Dictionary<string, float> Constants, Command[] Commands);
    private readonly Image _data;
    private readonly SourceMotionProgram _motion;
    private SourceDuelProgram(Image data, SourceMotionProgram motion) => (_data, _motion) = (data, motion);

    public static SourceDuelProgram Link(ReadOnlySpan<byte> image, SourceMotionProgram motion, bool hidden)
    {
        ArgumentNullException.ThrowIfNull(motion);
        if (!hidden || image.Length != 634666 || Convert.ToHexString(SHA256.HashData(image)) != ImageSha256)
            throw new InvalidDataException("Expected the private hidden duel program.");
        var data = JsonSerializer.Deserialize<Image>(image, new JsonSerializerOptions {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase, MaxDepth = 256
        });
        return data is { Version: 3, Hidden: true } ? new(data, motion)
            : throw new InvalidDataException("Invalid duel program.");
    }

    public Session Open() => new(this);

    // Worlds are detached before writing. A cut only holds one immutable-by-ownership world.
    // The diagnostic digest covers command progress, pending effects and internal clocks too.
    public sealed class Checkpoint
    {
        private static readonly JsonSerializerOptions FingerprintOptions = new() { IncludeFields = true };
        internal object Owner { get; }
        internal object Data { get; }
        internal Checkpoint(object owner, object data) => (Owner, Data) = (owner, data);
        public string Fingerprint => Convert.ToHexString(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(Data, Data.GetType(), FingerprintOptions)));
    }

    public sealed class Session
    {
        private readonly SourceDuelProgram _program;
        private readonly object _identity = new();
        private World _world;

        internal Session(SourceDuelProgram program)
        {
            _program = program;
            _world = new World();
            new Stepper(program, _world).StartRound();
        }

        public Checkpoint Save() => new(_identity, _world);
        public void Restore(Checkpoint cut)
        {
            ArgumentNullException.ThrowIfNull(cut);
            if (cut.Owner != _identity || cut.Data is not World world)
                throw new ArgumentException("Foreign duel checkpoint.", nameof(cut));
            _world = world;
        }

        public int Frame => _world.Frame;
        public bool Done => _world.Done;
        public DuelScene Current => new Stepper(_program, _world).Scene();

        public DuelFrame Step(int p1, int p2)
        {
            if ((p1 & ~1471) != 0) throw new ArgumentOutOfRangeException(nameof(p1));
            if ((p2 & ~1471) != 0) throw new ArgumentOutOfRangeException(nameof(p2));
            if (Done) throw new InvalidOperationException("The match has ended.");
            var next = _world.Copy();
            var result = new Stepper(_program, next).Run(p1, p2);
            _world = next;
            return result;
        }
    }

    private sealed class World
    {
        public int Frame, Round, Intro, Timer, Finish, Winner, Slow;
        public int LastId = 57;
        public int[] Wins = [0, 0];
        public bool IntroHeld, CallElapsed, HoldWin, RoundOver, Done;
        public int Pose, Wait;
        public float Camera, Scale = 1;
        public SourceRandomState Random = SourceRandomState.Begin(191702);
        public Actor[] Roots = [];
        public List<Actor> Helpers = [];

        public World Copy()
        {
            var clone = (World)MemberwiseClone();
            clone.Wins = [.. Wins];
            clone.Roots = [Roots[0].Copy(), Roots[1].Copy()];
            clone.Helpers = Helpers.ConvertAll(h => h.Copy());
            return clone;
        }
    }

    private sealed class Actor
    {
        public int Seat, Id, Helper, State, Prev, Time, Owner, Life, Power, Facing;
        public bool Pending, Ctrl, KO, NoWalk, Destroyed, Freeze, Guard, InGuardDist, Counter;
        public string Kind = "S", Move = "I", Physics = "N";
        public float X, Y, Vx, Vy, Edge, AttackDist;
        public float Defence = 1, FallDefence = 1;
        public int Anim, AnimOwner, Index, Age, Draw, Clock, Loops;
        public int Contact, ContactType, HitCount, GuardCount, Pause, EarnedPower, Immunity;
        public int Target = -1;
        public Attack? Strike;
        public bool Used;
        public Injury Hit = new();
        public Dictionary<int, int> Vars = new(), Sys = new();
        public Dictionary<int, float> Floats = new();
        public Dictionary<int, Gauge> Effects = new();
        public HashSet<string> Once = new();
        public Keys? Input;

        public int MoveHit => ContactType == 1 ? Contact : 0;
        public int MoveGuarded => ContactType == 2 ? Contact : 0;
        public bool InGuard => State is 120 or 130 or 131 or 140 or 150 or 151 or 152 or 153;
        public bool Airborne => Kind == "A";

        public Actor Copy()
        {
            var c = (Actor)MemberwiseClone();
            c.Hit = Hit.Copy();
            c.Vars = new(Vars);
            c.Floats = new(Floats);
            c.Sys = new(Sys);
            c.Effects = new(Effects);
            c.Once = new(Once);
            c.Input = Input?.Copy();
            return c;
        }
    }

    private readonly record struct Gauge(int Time, float Scale, int Remove);
    private sealed partial class Stepper
    {
        private readonly World _w;
        private readonly Image _data;
        private readonly SourceMotionProgram _motion;
        private readonly SourceRandomFrame _random;
        private readonly List<DuelEvent> _events = new();

        public Stepper(SourceDuelProgram program, World world)
        {
            _w = world;
            _data = program._data;
            _motion = program._motion;
            _random = new(world.Random);
        }

        private float Const(string key) => _data.Constants[key];
        private Actor Root(Actor a) => _w.Roots[a.Seat];
        private Actor Other(Actor a) => _w.Roots[1 - a.Seat];
        private int AnimTime(Actor a) => a.Clock - _data.Air[a.Anim].Total;
        private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);
        private static int Bit(bool value) => value ? 1 : 0;
        private void Event(Actor a, string kind, string site = "") =>
            _events.Add(new(kind, a.Seat, a.Helper, a.State, a.Time, site, a.Anim, a.AnimOwner));

        public DuelScene Scene() => new(_w.Round, Phase, [.. _w.Wins], _w.Finish, _w.Winner, _w.Timer,
            _w.Random.Seed, _w.Frame, _w.Intro, _w.Slow, _w.LastId,
            Array.ConvertAll(_w.Roots, View), _w.Helpers.OrderBy(h => h.Seat).Select(View).ToArray(),
            new(Bits(_w.Camera), Bits(_w.Scale), Bits(MinX), Bits(MaxX)));

        private DuelActor View(Actor a)
        {
            var h = a.Hit;
            var d = a.Strike;
            return new(a.Seat, a.Id, a.Helper, a.State, a.Prev, a.Time, a.Pending, a.Owner, a.Ctrl,
                a.Kind, a.Move, a.Physics, a.Life, Root(a).Power, a.Facing, a.X, a.Y,
                [Bits(a.X), Bits(a.Y), 0], [Bits(a.Vx), Bits(a.Vy), 0], a.Anim, a.AnimOwner,
                a.Index + 1, a.Age, a.Draw + 1, AnimTime(a), a.Clock, a.Loops, new(a.Vars),
                a.Floats.ToDictionary(x => x.Key, x => Bits(x.Value)), new(a.Sys),
                a.Input == null ? [] : [.. a.Input.Names],
                a.Input?.View(_data.Commands) ?? new([], [], null, []),
                a.Contact, a.MoveHit, a.MoveGuarded, a.HitCount, a.GuardCount, a.Counter,
                h.Damage, h.Guarded, a.Guard, h.Power, a.EarnedPower, h.Down, a.InGuardDist,
                a.KO, a.Pause, a.Pause > 0,
                new(d?.Id ?? 0, d?.Damage ?? 0, 0, d?.Priority ?? 4, [d?.Pause ?? 0, d?.Shake ?? 0],
                    [d?.GuardPause ?? int.MinValue, d?.GuardShake ?? int.MinValue],
                    d?.P2State ?? -1, a.Used ? [Other(a).Id] : []),
                new(h.Id, h.Time, h.Shake, h.Slide, h.Ctrl, [Bits(h.Vx), Bits(h.Vy)], h.Fall,
                    h.Hits, h.Guards, h.Received), a.Target < 0 ? [] : [a.Target]);
        }
    }
}
