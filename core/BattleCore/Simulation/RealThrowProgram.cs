using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

/// <summary>One audited compiler image. No name lookup, roster registration, host clock or replay-supplied code.</summary>
public sealed partial class RealThrowProgram
{
    // Pin the entire deterministic output, including the source identities, fall defaults,
    // all generated instructions and AIR. A copied provenance header cannot authorize edits.
    public const string ImageSha256 = "71F42B8F73B2FB64F542B816AE0B2F75DAE926597BDC69BFC8794B65106F605E";
    private sealed record Entry(int State, int Attr, string HitFlag, int Priority, bool Miss, int Damage,
        int Element, int ExcludedLow, int ExcludedHigh, bool P2GetP1State, int P2Facing, bool Fall,
        bool FallRecover, int GuardDistance, int NumHits, int[] Attack, int[][] Standing);
    private sealed record Motion(int Life, int Defense, int Walk256, int Back256, int Front, float FallY,
        int GravityAfter, int PauseRound, int PauseModulus, int PauseRemainder);
    private sealed record Input(int Time, int Buffer, bool ReleaseDown, int[] Directions, int Button);
    private sealed record Band(int MinLife, int Percent);
    private sealed record Debit(int Element, int Base, int IntSlot, int FloatSlot, int Numerator,
        int Divisor, int Bonus, float Scale, bool Kill, bool Absolute, Band[] Defense);
    private sealed record Sequence(int BindAt, int BindDuration, int BindY, int BindId, int BindIndex,
        int TargetElement, int Entry, int Issuer, int Borrowed, int BorrowedNext, int BorrowedAt,
        int Flight, int Landing, int Bounce, int Impact, int Down, int Rise, int Knockout);
    private sealed record Air(int Number, int[] Ticks);
    private sealed record Signal(int State, int Ordinal, string Kind, int At, int[] Args);
    private sealed record Graph(int Hit, int Startup, int Active, int Range256, int Action, int Borrowed,
        int Recovery, int Transfer, int Own, int Width, int Offset, int PaymentTick, int TransferTick,
        int EndTick, float FlightSpeed, float Launch, float Gravity, int PauseWindow, int PauseLength,
        int Idle, RootRecovery RecoveryBody);
    private sealed record Image(int Format, bool Hidden, Graph Route, Entry Entry, Motion Motion,
        Input Command, Debit Payment, Sequence Sequence, Air[] Animations, Signal[] Events);

    private readonly Image _image;
    private readonly Dictionary<int,int[]> _air;
    internal RootThrowRoute Route { get; }
    internal int Health => _image.Motion.Life;
    internal int Separation => 2*_image.Motion.Front;
    internal int BindAt => _image.Sequence.BindAt;
    internal RootBindSchedule BindSchedule { get; }
    internal FixedPoint WalkBack => FixedPoint.FromFraction(-_image.Motion.Back256,256);
    public int EntryState => _image.Entry.State;

    public static RealThrowProgram Link(ReadOnlySpan<byte> image)
    {
        if (Convert.ToHexString(SHA256.HashData(image))!=ImageSha256)
            throw new InvalidDataException("Unverified real throw image. Recompile the pinned archive.");
        return new(JsonSerializer.Deserialize<Image>(image) ?? throw new InvalidDataException("Missing program."));
    }

    private RealThrowProgram(Image image)
    {
        _image=image;
        _air=image.Animations.ToDictionary(x=>x.Number,x=>x.Ticks);
        var (g,h,m,s)=(image.Route,image.Entry,image.Motion,image.Sequence);
        var b=g.RecoveryBody;
        var d=image.Payment;
        int Edge(int action,int element) => _air[action].Take(element-1).Sum();
        int start=Edge(s.Entry,h.Element), active=_air[s.Entry][h.Element-1];
        int payment=Edge(s.Issuer,d.Element), transfer=Edge(s.Issuer,s.TargetElement);
        int end=_air[s.Issuer].Sum();
        var range=FixedPoint.FromFraction(g.Range256,256);
        if (!image.Hidden || image.Format!=1 || h is not { Attr:1025, HitFlag:"M", Priority:7, Miss:true,
            Damage:0, P2GetP1State:true, P2Facing:1, Fall:true, FallRecover:false, GuardDistance:0, NumHits:0 } ||
            h.State!=g.Hit || g.Idle>=h.ExcludedLow && g.Idle<=h.ExcludedHigh ||
            s is not { BindAt:0, BindDuration:1, BindY:0, BindId:-1, BindIndex:-1 } ||
            m is not { PauseRound:2, PauseRemainder:0 } || d is not { IntSlot:5, FloatSlot:1, Kill:true, Absolute:false } ||
            g.Startup!=start || g.Active!=active || g.Recovery!=_air[s.Entry].Sum()-start-active ||
            range!=h.Attack[2]+h.Standing.Max(box=>box[2]) ||
            g.PaymentTick!=payment || g.TransferTick!=transfer || g.EndTick!=end ||
            b.FloorTicks!=_air[s.Landing].Sum() || b.DeadTicks!=_air[s.Impact].Sum() ||
            b.RiseTicks!=_air[s.Rise].Sum() || b.BounceSpeed!=m.FallY+b.BounceGravity)
            throw new InvalidDataException("Incompatible HitDef, AIR, source transitions or payment.");

        BindSchedule=new(g.Action,g.Borrowed,end,[new(s.BindIndex<0?0:s.BindIndex,s.BindAt,s.BindAt+s.BindDuration,g.Offset,s.BindY)]);
        Route=new(g.Hit,start,range,g.Action,g.Borrowed,g.Recovery,g.Transfer,g.Own,
            g.Width,g.Offset,payment,transfer,end,g.FlightSpeed,g.Launch,g.Gravity,
            g.PauseWindow,g.PauseLength,b) {
            Source=this, Active=active, Idle=g.Idle, GravityAfter=m.GravityAfter,
            PausePeriod=m.PauseModulus, WalkStep=FixedPoint.FromFraction(m.Walk256,256)
        };
    }

    public BattleSession Open(bool hidden, RootThrowContract profile, BattleState? restore=null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.ProgramId!=null) throw new ArgumentException("Supply the original session settings.");
        return SourceRootThrowPair.OpenContract(hidden,profile with { ProgramId=ImageSha256, Route=Route },restore);
    }

    public BattleState Restore(ReadOnlySpan<byte> checkpoint) => BattleCheckpoint.ReadLinked(checkpoint,this);

    internal RootThrowRound Attach(RootThrowRound? round)
    {
        if (round?.Ledger is not {} ledger || ledger.Contract?.ProgramId!=ImageSha256)
            throw new ArgumentException("Expected the linked source checkpoint.");
        return round with {
            Ledger=ledger with { Contract=ledger.Contract with { Route=Route } },
            Execution=round.Execution is {} e ? e with { Route=Route } : null
        };
    }

    internal CommandDefinition Command()
    {
        var cmd=_image.Command;
        if (!cmd.ReleaseDown || cmd.Button!=(int)InputBits.LightPunch)
            throw new InvalidDataException("Unverified command variant.");
        var directions=cmd.Directions.Select(x=>(InputBits)x switch {
            InputBits.Down => CommandDirection.Down,
            InputBits.Down|InputBits.Left => CommandDirection.DownBack,
            InputBits.Left => CommandDirection.Back,
            _ => throw new InvalidDataException("Unmapped relative input.")
        });
        return new("orbit",directions,(InputBits)cmd.Button,cmd.Time,bufferLifetimeFrames:cmd.Buffer);
    }

    // Fixed Ikemen RectIntersectAABB includes shared edges. Local Y is positive down.
    // Only the certified standing Clsn2 set is invariant across all idle elements.
    internal bool Touches(FighterState actor, FighterState receiver)
    {
        if (receiver.LogicState is FighterLogicState.Knockdown or FighterLogicState.Wakeup)
            return false;
        if (receiver.LogicState!=FighterLogicState.Standing || receiver.IsAirborne || receiver.PositionY!=0 ||
            actor.IsAirborne || actor.PositionY!=0 || actor.Facing==receiver.Facing)
            throw new NotSupportedException("Only a stationary, facing root has a linked receiver action.");
        // Prior acquisition is always first-active on these inputs. A late
        // second capture is terminal for dispatch. Its own recovery reads
        // the actual contact ledger through Wakeup, never start + startup.
        if (receiver.LastThrowStartFrame>=0 && RootWakeupMask.At(Route,
            receiver.LastThrowStartFrame+Route.Startup,
            actor.MoveStartedFrame+actor.MoveElapsedFrames).BlocksThrow)
            return false;
        return StandingOverlap(actor.PositionX,receiver.PositionX,actor.Facing);
    }

    internal bool StandingOverlap(FixedPoint actor,FixedPoint receiver,Facing facing)
    {
        static FixedRect Box(FixedPoint x,bool right,int[] rect) => new(
            x+(right ? rect[0] : -rect[2]),x+(right ? rect[2] : -rect[0]),rect[1],rect[3]);
        var attack=Box(actor,facing==Facing.Right,_image.Entry.Attack);
        return _image.Entry.Standing.Any(r=>attack.IntersectsOrTouches(Box(receiver,facing==Facing.Left,r)));
    }

    internal RootLifePayment Pay(int frame,int life, Combat.FightRoster? roster = null, int issuer = 0)
    {
        var p=_image.Payment;
        int request=checked(-(int)MathF.Ceiling((p.Base+p.Bonus)*p.Scale*p.Numerator/p.Divisor));
        var band=p.Defense.First(b=>life>=b.MinLife);
        float defense=_image.Motion.Defense*(1f/(band.Percent/100f))/100f;
        return RootLifePayment.Settle(frame,life,request,defense,roster,issuer);
    }
}
