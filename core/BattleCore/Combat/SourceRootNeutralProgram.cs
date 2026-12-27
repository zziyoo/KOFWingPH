using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>The opt-in standing state is not a Move, input route, or empty native terminal.</summary>
public sealed class SourceRootNeutralProgram
{
    private sealed record Air(int Total,int? LoopStart,bool Held,int[] Starts,IReadOnlyList<FixedRect>[] Hurtboxes)
    {
        internal int Tick(int tick) => tick<Total ? tick : Held ? Total-1 :
            (LoopStart??0)+(tick-Total)%(Total-(LoopStart??0));
        internal IReadOnlyList<FixedRect> Shape(int tick) {
            int i=Array.BinarySearch(Starts,Tick(tick));
            return Hurtboxes[i>=0?i:~i-1];
        }
    }
    private readonly SourceControllerProgram? _program;
    internal SourceControllerProgram Program => _program ??
        throw new ArgumentException("An external standing root cannot act as a CNS controller bank.");
    private readonly SourceCommonStateProgram? _common;
    private readonly string? _owner;
    private readonly int _action;
    private readonly InputBits _button;
    internal bool IsCommon => _common != null;
    private readonly IReadOnlyDictionary<int,Air> _air;
    private readonly string _fingerprint;
    internal SourceRootAutomatic[] Automatic {get;}
    internal SourcePrefixCopy[] PrefixCopies {get;}
    internal IReadOnlyList<string> RootModeSlots {get;}
    internal SourcePaletteBootstrap? OpeningPalette {get;}
    private bool SourceAirClock {get;}
    internal bool HasFiniteSourceAirClock=>SourceAirClock;
    internal bool UsesNativeOpeningRandom {get;}
    // Strict final-controller proof, not a general ctrl or team-mode evaluator.
    internal sealed record StandingTurnGuard(int Slot,int EqualsValue,IReadOnlyList<string> TeamModes);
    internal StandingTurnGuard? NativeStandingTurn {get;}
    // A separate stationary intro shares actual AIR identities/geometry with
    // the authored State 0; a borrowed or retimed cursor cannot be admitted.
    internal bool AirIsContainedIn(SourceRootNeutralProgram other)=>_air.All(entry=>
        other._air.TryGetValue(entry.Key,out var a) && entry.Value.Total==a.Total &&
        entry.Value.LoopStart==a.LoopStart && entry.Value.Held==a.Held &&
        entry.Value.Starts.SequenceEqual(a.Starts) && entry.Value.Hurtboxes.Length==a.Hurtboxes.Length &&
        entry.Value.Hurtboxes.Zip(a.Hurtboxes).All(pair=>pair.First.SequenceEqual(pair.Second)));

    internal bool RequiresRootProvider=>Automatic.Length>0 || RootModeSlots.Count>0;
    internal string AutomaticIdentity=>_fingerprint;
    public int State {get;}
    public int InitialAnimation {get;}
    public bool InheritAnimation {get;}
    internal bool UsesImmobileStandingPhysics => IsCommon || Program.InitialPhysics=="S";
    internal bool HasAnimation(int animation)=>_air.ContainsKey(animation);
    private SourceRootNeutralProgram(JsonElement row,bool allowNativeOpeningRandom)
    {
        bool automatic=row.TryGetProperty("automaticEntries",out var entries);
        bool prefix=row.TryGetProperty("minusOnePrefix",out var copies);
        bool stationary=row.TryGetProperty("immobileStandFriction",out var friction);
        bool airClock=row.TryGetProperty("sourceAirClock",out var finite);
        bool opening=row.TryGetProperty("openingPaletteProvider",out var openingProvider);
        bool random=row.TryGetProperty("openingOwnRandom",out var randomMarker);
        bool standingTurn=row.TryGetProperty("nativeStandingTurn",out var turn);
        if(random&&(!allowNativeOpeningRandom||randomMarker.ValueKind!=JsonValueKind.True))
            throw new ArgumentException("Own random is scoped to the actual initial native opening state.");
        UsesNativeOpeningRandom=random;
        var fields=new List<string> {"state","initialAnimation","inheritAnimation","program","animations"};
        if(automatic)fields.Add("automaticEntries");
        if(prefix && automatic)fields.Add("minusOnePrefix");
        if(stationary)fields.Add("immobileStandFriction");
        if(airClock)fields.Add("sourceAirClock");
        if(opening)fields.Add("openingPaletteProvider");
        if(random)fields.Add("openingOwnRandom");
        if(standingTurn)fields.Add("nativeStandingTurn");
        Fields(row,fields.ToArray());
        OpeningPalette=opening?SourcePaletteBootstrap.Read(openingProvider):null;
        State=row.GetProperty("state").GetInt32();InitialAnimation=row.GetProperty("initialAnimation").GetInt32();
        if(standingTurn){
            Fields(turn,"slot","equals","teamModes","requiresCtrlFalse");
            int slot=turn.GetProperty("slot").GetInt32(),value=turn.GetProperty("equals").GetInt32();
            var modes=turn.GetProperty("teamModes").EnumerateArray().Take(3).Select(m=>m.GetString()).ToArray();
            if(State!=0||slot is <0 or >=60||value is <0 or >9_999_999||turn.GetProperty("requiresCtrlFalse").ValueKind!=JsonValueKind.True||
                modes.Length is <1 or >2||modes.Any(m=>m is not ("single" or "turns"))||!modes.SequenceEqual(modes.Distinct(StringComparer.Ordinal).OrderBy(m=>m,StringComparer.Ordinal)))
                throw new ArgumentException("Invalid owned native standing Turn guard.");
            NativeStandingTurn=new(slot,value,Array.AsReadOnly(modes.Select(m=>m!).ToArray()));
        }
        PrefixCopies=prefix?SourcePrefixCopy.Read(copies):[];
        Automatic=automatic?SourceRootAutomatic.Read(entries,State):[];
        InheritAnimation=row.GetProperty("inheritAnimation").GetBoolean();
        SourceAirClock=airClock && finite.ValueKind==JsonValueKind.True;
        _program=SourceControllerProgram.ParseNeutral(row.GetProperty("program"),SourceAirClock,UsesNativeOpeningRandom);
        RootModeSlots=Array.AsReadOnly(Program.NeutralModeSlots.Concat(Program.NeutralRandomSlots)
            .Concat(NativeStandingTurn is {} sg?new[]{SourceRootIntegerBank.Key(sg.Slot)}:Array.Empty<string>()).Distinct(StringComparer.Ordinal).ToArray());
        if(NativeStandingTurn is not null&&(!SourceAirClock||!UsesImmobileStandingPhysics||Program.Controllers.Count>=64))
            throw new ArgumentException("Native standing Turn requires finite stationary source State 0 and a bounded final controller.");
        if(UsesNativeOpeningRandom!=Program.UsesRandom || UsesNativeOpeningRandom&&(!SourceAirClock||!Program.NeutralRandomSlots.Any()))
            throw new ArgumentException("Missing exact native opening random controller proof.");
        if(OpeningPalette is {} openingSpec && !RootModeSlots.Contains(SourceRootIntegerBank.Key(openingSpec.ModeSlot)))
            throw new ArgumentException("Opening palette metadata requires the real owned mode selector.");
        if(airClock!=SourceAirClock || SourceAirClock!=(RootModeSlots.Count>0 || Program.NeutralReadsAirClock))
            throw new ArgumentException("Inconsistent finite root-neutral clock proof.");
        if(State is <0 or >9_999_999 || InitialAnimation<0 || Program.State!=State || Program.Animation!=InitialAnimation ||
            Program.InitialStateType!="S" || Program.InitialMoveType!="I" || Program.InitialPhysics is not ("N" or "S") ||
            stationary!=UsesImmobileStandingPhysics || Program.StandingRetention is not null ||
            Program.HasMotion || Program.FrameStarts.Count!=1 || Program.InitialVariables.Count!=0)
            throw new ArgumentException("Inconsistent root-neutral state program.");
        if(stationary) {
            Fields(friction,"numerator","denominator");
            int n=friction.GetProperty("numerator").GetInt32(),d=friction.GetProperty("denominator").GetInt32();
            if(d is <1 or >1_000_000_000 || n<0 || n>d)
                throw new ArgumentException("Immobile source standing needs finite proved friction.");
        }
        var air=ReadAir(row);
        if(!air.ContainsKey(InitialAnimation) || Program.NeutralAnimations.Any(a=>!air.ContainsKey(a)) ||
            InheritAnimation && !Program.NeutralAnimations.Any())
            throw new ArgumentException("Root-neutral animation assignments are not closed.");
        _air=new ReadOnlyDictionary<int,Air>(air);
        _fingerprint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(row))));
    }
    private Dictionary<int,Air> ReadAir(JsonElement row)
    {
        var air=new Dictionary<int,Air>();
        foreach(var a in row.GetProperty("animations").EnumerateArray()) {
            Fields(a,"animation","total","loopStart","held","starts","hurtboxes");
            int animation=a.GetProperty("animation").GetInt32(),total=a.GetProperty("total").GetInt32();
            bool held=a.GetProperty("held").GetBoolean();
            if(held && SourceAirClock)throw new ArgumentException("Root-neutral AIR clock needs finite animations.");
            var loop=a.GetProperty("loopStart");int? start=loop.ValueKind==JsonValueKind.Null?null:loop.GetInt32();
            var starts=a.GetProperty("starts").EnumerateArray().Take(129).Select(i=>i.GetInt32()).ToArray();
            var boxes=a.GetProperty("hurtboxes").EnumerateArray().Take(129).Select(e=>(IReadOnlyList<FixedRect>)Array.AsReadOnly(
                e.EnumerateArray().Take(17).Select(b=>FighterDataLoader.SourceHurtbox(b,"sourceNeutral","authored AIR")).ToArray())).ToArray();
            if(animation<0 || total is <1 or >3600 || starts.Length is <1 or >128 || starts.Length!=boxes.Length ||
                starts[0]!=0 || starts[^1]>=total || starts.Zip(starts.Skip(1)).Any(p=>p.First>=p.Second) ||
                start.HasValue && (held || !starts.Contains(start.Value)) || held && starts[^1]!=total-1 ||
                boxes.Any(e=>e.Count>16 || e.Any(b=>b.MinX>=b.MaxX || b.MinY>=b.MaxY)) ||
                air.Count>=128 || !air.TryAdd(animation,new(total,start,held,starts,boxes)))
                throw new ArgumentException("Missing or invalid root-neutral AIR geometry.");
        }
        return air;
    }

    // Disjoint wire dialect. The ZSS body itself executes, with no fabricated
    // neutral CNS instructions or fallback when an external transfer fails.
    private SourceRootNeutralProgram(JsonElement row, JsonElement common)
    {
        Fields(row, "state", "initialAnimation", "inheritAnimation", "sourceAirClock", "animations",
            "commonProgram", "commonHost", "commonOwner", "commonEntry");
        _common = SourceCommonStateProgram.Parse(common);
        _owner = row.GetProperty("commonOwner").GetString();
        var entry = row.GetProperty("commonEntry");
        Fields(entry, "state", "button");
        _action = entry.GetProperty("state").GetInt32();
        _button = entry.GetProperty("button").GetString() switch {
            "LightPunch" => InputBits.LightPunch, "HeavyPunch" => InputBits.HeavyPunch,
            "LightKick" => InputBits.LightKick, "HeavyKick" => InputBits.HeavyKick,
            _ => throw new ArgumentException("Invalid common root button.")
        };
        State = row.GetProperty("state").GetInt32();
        InitialAnimation = row.GetProperty("initialAnimation").GetInt32();
        InheritAnimation = row.GetProperty("inheritAnimation").GetBoolean();
        SourceAirClock = row.GetProperty("sourceAirClock").GetBoolean();
        if (row.GetProperty("commonHost").GetString() != "controlled-standing-v1" ||
            string.IsNullOrEmpty(_owner) || _action is <= 0 or > 9_999_999 or 5900 ||
            State != 0 || _common.State != State || InitialAnimation is not (0 or 5) ||
            !InheritAnimation || !SourceAirClock)
            throw new ArgumentException("Unsupported external root host or entry.");
        RootModeSlots = [];
        Automatic = [];
        PrefixCopies = [];
        var air = ReadAir(row);
        foreach (var a in common.GetProperty("animations").EnumerateArray())
        {
            int id = a.GetProperty("action").GetInt32();
            var times = a.GetProperty("durations");
            if (!air.TryGetValue(id, out var timeline) || timeline.LoopStart.HasValue ||
                times.GetArrayLength() != timeline.Starts.Length)
                throw new ArgumentException("Missing or borrowed common AIR.");
            int tick = 0;
            for (int i = 0; i < timeline.Starts.Length; i++)
            {
                if (timeline.Starts[i] != tick) throw new ArgumentException("Common AIR element drift.");
                tick += times[i].GetInt32();
            }
            if (tick != timeline.Total) throw new ArgumentException("Common AIR length drift.");
        }
        _air = new ReadOnlyDictionary<int, Air>(air);
        _fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(row))));
    }

    internal static SourceRootNeutralProgram Parse(JsonElement row,bool allowNativeOpeningRandom=false) =>
        !allowNativeOpeningRandom && row.TryGetProperty("commonProgram", out var common)
            ? new(row, common) : new(row, allowNativeOpeningRandom);

    internal void ValidateCommonOwner(string fighterId, IReadOnlyList<CommandDefinition> commands,
        IReadOnlyList<MoveDefinition> moves)
    {
        if (!IsCommon) return;
        if (_owner != fighterId || moves.Count != 1 || commands.Count != 1)
            throw new ArgumentException("Common root must have one owned action and command.");
        var move = moves[0];
        var cmd = commands[0];
        if (move.SourceProgram is not {} p || p.State != _action || p.RootNeutralReturn != State ||
            p.InitialMoveType != "A" || p.InitialPhysics != "N" || p.InitialStateType != "S" ||
            p.Controllers.Any(c => c.Kind is not ("hitdef" or "null")) || move.Attacks.Count == 0 ||
            !_air.TryGetValue(p.Animation, out var action) || action.Total != move.TotalFrames ||
            !p.FrameStarts.SequenceEqual(action.Starts) || action.LoopStart.HasValue ||
            _air.Count != (p.Animation is 0 or 5 ? 2 : 3) ||
            move.MoveId != fighterId + "State" + _action.ToString(System.Globalization.CultureInfo.InvariantCulture) ||
            move.AllowedFrom != MoveAllowedStates.Standing || move.CommandId != move.MoveId ||
            move.Cancels.Count != 0 || move.ReservedCancels.Count != 0 || move.IsFollowUp ||
            move.ControlReturnsAt.HasValue || move.ContactTransition != null || move.InputFollowUp != null ||
            move.GuardCancel != null || move.SuperPause != null || move.AirMotion != null ||
            move.Throws.Count != 0 || move.Projectiles.Count != 0 || move.Reversals.Count != 0 ||
            !move.ExcludeFromActionBuffer || move.ActionBufferFrames.HasValue ||
            cmd.CommandId != move.CommandId || cmd.AliasOf != null || cmd.RequiredButtons != _button ||
            !cmd.ExactButtons || cmd.DirectionSequence.Count != 0 || cmd.MatchHeldChord ||
            cmd.MaxSequenceFrames != 1 || cmd.BufferLifetimeFrames != 0 || cmd.ButtonToleranceFrames != 0 ||
            cmd.BufferPolicy != null || cmd.ReserveGroundInput)
            throw new ArgumentException("Unproved external root action, input permission or return.");
    }

    // Check permission before the FSM advances recovery. A button pressed on
    // the outgoing action's final boundary cannot steal the returning Time=0.
    internal bool AllowsCommonInput(FighterState fighter, int frame, InputBits bits) =>
        bits == _button && (frame == 0 || fighter.SourceNeutral is { Ticks: > 0 }) &&
        fighter.LogicState == FighterLogicState.Standing && fighter.MoveId == null && AdmitsMotion(fighter);

    internal (SourceRootNeutralState State,bool StopVelocity) StepCommon(SourceRootNeutralState current, FighterState actor)
    {
        Validate(current);
        if (_common == null || !AdmitsMotion(actor) || !current.AirControlTick.HasValue)
            throw new ArgumentException("Common entry outside the live stationary root host.");
        int raw = current.AirControlTick.Value;
        var frame = new SourceCommonFrame(current.Ticks, current.Animation, raw - _air[current.Animation].Total,
            SourceFloat32.FromFixed(actor.VelocityX), SourceFloat32.FromFixed(actor.VelocityY),
            Control: true, Alive: actor.Health > 0, SystemVariable1: 0);
        var tick = _common.Execute(frame);
        if (tick.RequestedState.HasValue || !tick.After.Control || tick.After.VelocityX != 0 || tick.After.VelocityY != 0)
            throw new InvalidOperationException("Unlinked common root transfer or motion.");
        bool changed = tick.After.Animation != current.Animation;
        return CommitPreparedFinite(current, new(tick.After.Animation,
            changed ? 0 : current.AnimationTick, changed ? 0 : raw, true));
    }
    private static void Fields(JsonElement row,params string[] keys)
    {
        if(row.ValueKind!=JsonValueKind.Object || row.EnumerateObject().Count()!=keys.Length ||
            !row.EnumerateObject().Select(v=>v.Name).ToHashSet(StringComparer.Ordinal).SetEquals(keys))
            throw new ArgumentException("Invalid root-neutral fields.");
    }
    // A caller supplies the proven host's control phase and actual ordinary
    // topology. This is not inferred from sprite pose or the last auto-turn.
    internal bool ShouldNativeStandingTurn(bool effectiveCtrl,string teamMode,IReadOnlyDictionary<string,int>? bank,
        FighterState actor,FighterState opponent)
    {
        if(NativeStandingTurn is not {} guard)return false;
        if(teamMode!="single")throw new NotSupportedException("Native standing Turn requires the authoritative ordinary two-root host.");
        if(effectiveCtrl||!guard.TeamModes.Contains(teamMode))return false;
        if(bank is null||!bank.TryGetValue(SourceRootIntegerBank.Key(guard.Slot),out int value))
            throw new ArgumentException("Native standing Turn requires its initialized own root integer bank.");
        if(value!=guard.EqualsValue)return false;
        if(actor.Health<=0||opponent.Health<=0||!AdmitsMotion(actor)||actor.PositionY!=FixedPoint.Zero||opponent.PositionY!=FixedPoint.Zero)
            throw new NotSupportedException("Native standing Turn cannot infer a missing or unproved moving P2.");
        return SourceFloat32.RelativeXBehind(SourceFloat32.FromFixed(actor.PositionX),SourceFloat32.FromFixed(opponent.PositionX),
            actor.Facing==Facing.Right?1:-1);
    }
    internal bool AdmitsMotion(FighterState fighter) =>
        !UsesImmobileStandingPhysics || (!IsCommon || fighter.Health > 0) && fighter.PositionY==FixedPoint.Zero &&
        fighter.VelocityX==FixedPoint.Zero && fighter.VelocityY==FixedPoint.Zero &&
        fighter.SourceVelocityX==FixedPoint.Zero && fighter.SourceVelocityY==FixedPoint.Zero &&
        !fighter.SourceVelocitySet;

    internal void Validate(SourceRootNeutralState active)
    {
        if(active.Fingerprint!=_fingerprint || active.State!=State ||
            IsCommon && (active.NativeOpeningExitReceipt != null || active.NativeOpeningBranchReceipt != null ||
                active.Ticks > 0 && active.Animation is not (0 or 5)) ||
            !_air.TryGetValue(active.Animation,out var air) || active.AnimationTick<0 || active.AnimationTick>=air.Total ||
            SourceAirClock!=active.AirControlTick.HasValue || active.AirControlTick is int clock &&
                (clock<0 || clock>air.Total || clock!=active.AnimationTick+1 &&
                    !(active.Ticks==0 && clock==0 && active.AnimationTick==0)))
            throw new ArgumentException("Checkpoint root-neutral state does not match its authored program.");
    }
    // Native reset selected this AIR, but no action/draw tick has elapsed: the
    // target state executes its own Time=0 controllers in the very same actionRun.
    internal SourceRootNeutralState SeedAfterEntryAnimation(int frame,int active) {
        if(!HasAnimation(active))throw new ArgumentException("Missing root entry AIR.");
        int animation=InheritAnimation?active:InitialAnimation;
        return new(_fingerprint,State,0,animation,0,frame){AirControlTick=SourceAirClock?0:null};
    }
    internal SourceRootNeutralState Seed(int frame,int? previousAnimation,int previousAnimationTick)
    {
        bool inherit=InheritAnimation && previousAnimation.HasValue && HasAnimation(previousAnimation.Value);
        int animation=inherit?previousAnimation!.Value:InitialAnimation;
        int displayed=_air[animation].Tick(inherit?previousAnimationTick:0);
        return new(_fingerprint,State,0,animation,displayed,frame)
            {AirControlTick=SourceAirClock?(inherit?displayed+1:0):null};
    }
    // Execute the existing ordered controllers before advancing/rendering AIR.
    // A terminating source ChangeState transfers this exact prepared cursor
    // instead of drawing/advancing both the old and new state in one actor tick.
    internal readonly record struct PreparedFiniteAir(int Animation,int DisplayedTick,int ControlTick,bool StopVelocity);
    internal PreparedFiniteAir PrepareFinite(SourceRootNeutralState current,IReadOnlyDictionary<string,int>? bank,
        SourceRandomFrame? random=null,Action<string,int>? writeRoot=null)
    {
        Validate(current);
        int raw=current.AirControlTick??throw new ArgumentException("Opening transfer requires its exact finite AIR cursor.");
        var (next,reset,clear)=Program.AdvanceNeutral(current.Ticks,current.Animation,bank,a=>_air[a].Total,raw,random,writeRoot);
        return new(next,reset?0:current.AnimationTick,reset?0:raw,clear);
    }

    internal bool IsExactAnimEnd(int animation,int rawClock)=>SourceAirClock &&
        _air.TryGetValue(animation,out var air) && !air.Held && rawClock==air.Total;

    internal SourceRootNeutralState SeedAfterNativeOpeningTransfer(int frame,PreparedFiniteAir active,
        NativeOpeningAnimExitReceipt? receipt=null)
    {
        if(!SourceAirClock || !HasAnimation(active.Animation))throw new ArgumentException("Missing exact opening transfer AIR.");
        var seed=InheritAnimation
            ?new SourceRootNeutralState(_fingerprint,State,0,active.Animation,active.DisplayedTick,frame){AirControlTick=active.ControlTick}
            :SeedAfterEntryAnimation(frame,active.Animation);
        seed=seed with {NativeOpeningExitReceipt=receipt};Validate(seed);seed.Validate();return seed;
    }

    internal (SourceRootNeutralState State,bool StopVelocity) CommitPreparedFinite(SourceRootNeutralState current,PreparedFiniteAir prepared)
    {
        Validate(current);
        if(!_air.TryGetValue(prepared.Animation,out var air) || !SourceAirClock || prepared.ControlTick<0 || prepared.ControlTick>air.Total ||
            prepared.DisplayedTick<0 || prepared.DisplayedTick>=air.Total ||
            prepared.ControlTick!=prepared.DisplayedTick+1 && !(prepared.ControlTick==0&&prepared.DisplayedTick==0))
            throw new ArgumentException("Invalid prepared finite AIR cursor.");
        int draw=air.Tick(prepared.ControlTick);
        return (current with {Ticks=checked(current.Ticks+1),Animation=prepared.Animation,
            AnimationTick=draw,AirControlTick=draw+1},prepared.StopVelocity);
    }

    internal (SourceRootNeutralState State,bool StopVelocity) Step(SourceRootNeutralState current,IReadOnlyDictionary<string,int>? bank,
        SourceRandomFrame? random=null,Action<string,int>? writeRoot=null)
    {
        if(current.AirControlTick.HasValue) {
            var prepared=PrepareFinite(current,bank,random,writeRoot);
            // The engine presents this element before advancing. At a finite
            // boundary the control clock reaches Total once, then wraps/increments.
            return CommitPreparedFinite(current,prepared);
        }
        Validate(current);
        var (animation,changed,stop)=Program.AdvanceNeutral(current.Ticks,current.Animation);
        int tick=changed?0:current.AnimationTick+(current.Ticks==0?0:1);
        return (current with {Ticks=checked(current.Ticks+1),Animation=animation,
            AnimationTick=_air[animation].Tick(tick)},stop);
    }
    internal IReadOnlyList<FixedRect> Hurtboxes(SourceRootNeutralState state)=>_air[state.Animation].Shape(state.AnimationTick);
}
