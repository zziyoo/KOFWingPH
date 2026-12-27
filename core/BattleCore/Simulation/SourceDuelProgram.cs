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
    DuelCamera Camera, int Tick, int TickBits, int NextBits, int Pause, int SuperPause, int Draws,
    int[] Combo, int[] Projectiles, DuelExplod[] Explods);
public sealed record DuelExplod(int Seat, int Owner, int Id, int Time, int Anim, int AnimOwner,
    int[] PosBits, int ScaleXBits, int ScaleYBits);
public sealed record DuelCamera(int XBits, int ScaleBits, int MinimumBits, int MaximumBits);
public sealed record DuelActor(int Seat, int Id, int Helper, int State, int Prev, int Time,
    bool Pending, int Owner, bool Ctrl, string Kind, string Move, string Physics, int Life, int Power,
    int Facing, float X, float Y, int[] PosBits, int[] VelBits, int Anim, int AnimOwner, int Elem, int Age,
    int Draw, int AnimTime, int AnimClock, int Loops, Dictionary<int, int> Vars,
    Dictionary<int, int> FloatBits, Dictionary<int, int> SysVars, string[] Commands, DuelBuffer Buffer,
    int Contact, int MoveHit, int MoveGuarded, int HitCount, int GuardCount, bool Counter,
    int PendingDamage, bool Guarded, bool Guard, int GivenPower, int EarnedPower, int DownTime,
    bool InGuardDist, bool KO, int Pause, bool HitPause, DuelHitDef HitDef, DuelGetHit GetHit, int[] Targets,
    int Attack, int Hit, bool ContactFrame, int ContactTime, int ContactType, bool Flip, int Index, int Parent,
    int[] Children, bool[] KeyCtrl, int LifeMax, int RedLife, int PauseMove, int SuperMove, int ScaleBits,
    int[] Bind, int[] BindBits, Dictionary<int, int> SysFloatBits, int NumProj);
public sealed record DuelReader(bool[] SocdAllow, bool[] SocdFirst, bool[] ButtonAssistBuffer);
public sealed record DuelVariant(int Group, int Index, int Remaining, int Age, int StepAge, bool Complete,
    bool[] Completed, int[] Timers);
public sealed record DuelBuffer(int[] Ages, int[] Previous, DuelReader? Reader, DuelVariant[] Active);
public sealed record DuelHitDef(int Id, int Damage, int Chip, int Priority, int[] HitPause, int[] GuardPause,
    int P2State, int[] Targets, int Attr, bool Contact, int GuardFlag, int HitFlag, int P1State, bool P2GetP1State);
public sealed record DuelGetHit(int Id, int HitTime, int Shake, int Slide, int CtrlTime,
    int[] VelocityBits, bool Fall, int Hits, int Guards, int Received, int Attr, int Chip, int Damage,
    bool Frame, bool Kill, int Source, int[][] TargetedBy);

/// <summary>
/// Two human roots on the pinned 320-unit stage. The only session inputs are physical keys and
/// opaque, same-session cuts. Neither linking nor stepping requires an engine, files or a trace.
/// </summary>
public sealed partial class SourceDuelProgram
{
    public const string ImageSha256 = "AE9FFEABD01F17252DC0A07BE8B4696227C2D4A13DEFCEAD80CA78BBFFF34073";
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
        Dictionary<int, Animation> Air, Dictionary<string, float> Constants, Command[] Commands,
        Dictionary<int, int[]> EffectTicks, SourceMotionProgram.Row[] Dispatch);
    private readonly Image _data;
    private SourceDuelProgram(Image data) => _data = data;

    public static SourceDuelProgram Link(ReadOnlySpan<byte> image, bool hidden)
    {
        if (!hidden || image.Length != 814949 || Convert.ToHexString(SHA256.HashData(image)) != ImageSha256)
            throw new InvalidDataException("Expected the private hidden duel program.");
        var data = JsonSerializer.Deserialize<Image>(image, new JsonSerializerOptions {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase, MaxDepth = 256
        });
        return data is { Version: 3, Hidden: true, Dispatch.Length: 42 } ? new(data)
            : throw new InvalidDataException("Invalid duel program.");
    }

    public Session Open() => new(this);

    private sealed class World
    {
        public int Frame, Round, Intro, Timer, Finish, Winner, Slow;
        public int LastId = 57, Tick;
        public float TickTime, NextTime = 1;
        public List<Effect> Effects = [];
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
            clone.Effects = [.. Effects];
            clone.Roots = [Roots[0].Copy(), Roots[1].Copy()];
            clone.Helpers = Helpers.ConvertAll(h => h.Copy());
            return clone;
        }
    }

    private sealed class Actor
    {
        public int Seat, Id, Helper, State, Prev, Time, Owner, Life, Power, Facing;
        public int RedLife, Slot, PauseMove, SuperMove, AttackFlag, HitFlag;
        public bool Flip, ContactFrame;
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
            c.Once = new(Once);
            c.Input = Input?.Copy();
            return c;
        }
    }

    private sealed partial class Stepper
    {
        private readonly World _w;
        private readonly Image _data;
        private readonly SourceRandomFrame _random;
        private readonly List<DuelEvent> _events = new();

        public Stepper(SourceDuelProgram program, World world)
        {
            _w = world;
            _data = program._data;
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
            new(Bits(_w.Camera), Bits(_w.Scale), Bits(MinX), Bits(MaxX)),
            _w.Tick, Bits(_w.TickTime), Bits(_w.NextTime), 0, 0, 0,
            Array.ConvertAll(_w.Roots, Combo), [], _w.Effects.OrderBy(e => e.Seat).Select(EffectView).ToArray());

        private int Combo(Actor a) => a.Target >= 0 && !Other(a).Hit.Guarded ? Other(a).Hit.Hits : 0;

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
                    d?.P2State ?? -1, a.Used ? [Other(a).Id] : [], d?.Attr ?? 0, false, d?.GuardMask ?? 0,
                    23, -1, d?.P2State >= 0),
                new(h.Id, h.Time, h.Shake, h.Slide, h.Ctrl, [Bits(h.Vx), Bits(h.Vy)], h.Fall,
                    h.Hits, h.Guards, h.Received, h.Attr, 0, h.Raw, h.Frame, h.Source >= 0, h.Source,
                    Other(a).Target == a.Id ? [[Other(a).Id, 1]] : []), a.Target < 0 ? [] : [a.Target],
                a.AttackFlag, a.HitFlag, a.ContactFrame, a.Contact, Bit(a.ContactType == 2),
                a.Flip, a.Slot, a.Helper == 0 ? -1 : Root(a).Id,
                a.Helper == 0 ? _w.Helpers.Where(c => c.Seat == a.Seat).Select(c => c.Id).ToArray() : [],
                [a.Input != null, a.Helper == 0, a.Helper == 0, true], (int)Const("life"), a.RedLife,
                a.PauseMove, a.SuperMove, Bits(Const("xscale")), [-1, 0], [0, 0, 0], new(), 0);
        }
    }
}
