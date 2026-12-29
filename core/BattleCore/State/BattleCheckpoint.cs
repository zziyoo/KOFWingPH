using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>Trusted local replay checkpoints; requires the same roster/rules. Historical in-memory
/// states were never written in this format. Reject unknown versions and incomplete checkpoints.</summary>
public static partial class BattleCheckpoint
{
    private const int Format = 1, ObjectFormat = 2, ObjectInputFormat = 3, ObjectCombatFormat=4, ObjectGlobalsFormat=5, ObjectClockFormat=6, ObjectSpaceFormat=7, ObjectMachineFormat=8, SourceFloatFormat=9, WinnerOutroFormat=10, WinnerSelectorFormat=11, SupportedStateVersion = 30;
    private sealed record FighterWire(FighterState State, bool InputFollowUpLatched, FixedPoint FollowUpCarryX,
        int FollowUpCarryTicks, FixedPoint FollowUpCarryRetention)
    {
        public static FighterWire From(FighterState f) => new(f, f.InputFollowUpLatched,
            f.FollowUpCarryX, f.FollowUpCarryTicks, f.FollowUpCarryRetention);
        public FighterState Restore() => State with { InputFollowUpLatched = InputFollowUpLatched,
            FollowUpCarryX = FollowUpCarryX, FollowUpCarryTicks = FollowUpCarryTicks, FollowUpCarryRetention = FollowUpCarryRetention };
    }

    private sealed record Wire(long Format, int StateVersion, int Frame, FighterWire[] Fighters, RoundState Round,
        ProjectileState[] Projectiles, int NextProjectileId, int? RoundTimerRemainingFrames, PendingThrow? PendingThrow,
        ScriptedPauseState ScriptedPause, ThrowLock? ThrowLock, SuperPauseState SuperPause, RoundOutroState RoundOutro,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceObjectsState? SourceObjects,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] TargetAcquisitionState? TargetAcquisitions,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SourceTargetRelation>? SourceTargets,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SourceTargetRelation>? SourceTargetedBy,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? SourceTargetRoundSerial,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] bool? SourceTargetSelection,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningTimeline? SourceOpening,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceRandomState? SourceRandom,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? SourceGameTimeBase,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] Simulation.RootThrowRound? RootThrow,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] Simulation.ImportedThrowRound? ImportedThrow,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] Simulation.NormalThrowRound? NormalThrow,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? RootSchema);

    private sealed record MatchWire(string CommandId, int PlayerIndex, int RecognizedFrame, int SequenceStartFrame,
        int SequenceEndFrame, int ButtonFrame, int Priority, int SequenceLength, int ExpiresAtFrame, int[] DirectionFrames,
        [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] bool? AirInputUnlocked);
    private sealed class Adapter<T, U>(Func<T,U> capture, Func<U,T> restore) : JsonConverter<T>
    {
        public override T Read(ref Utf8JsonReader reader, Type t, JsonSerializerOptions options) =>
            restore(JsonSerializer.Deserialize<U>(ref reader, options) ?? throw new JsonException("Null checkpoint value."));
        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, capture(value), options);
    }
    private static readonly JsonSerializerOptions Options = CreateOptions();
    private static JsonSerializerOptions CreateOptions()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info => {
            if (info.Type != typeof(FighterState)) return;
            // Public init-only storage is authoritative. Convenience views (Combo, Movement, etc.)
            // would duplicate input, collapse null/default distinctions, or be ignored on read.
            for (int i = info.Properties.Count - 1; i >= 0; i--)
                if (info.Properties[i].Set == null) info.Properties.RemoveAt(i);
        });
        var options = new JsonSerializerOptions { TypeInfoResolver = resolver, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
        options.Converters.Add(new Adapter<FixedPoint,long>(v => v.RawValue, FixedPoint.FromRaw));
        options.Converters.Add(new Adapter<CommandMatch,MatchWire>(
            m => new(m.CommandId, m.PlayerIndex, m.RecognizedFrame, m.SequenceStartFrame, m.SequenceEndFrame,
                m.ButtonFrame, m.Priority, m.SequenceLength, m.ExpiresAtFrame, m.DirectionFrames.ToArray(), m.AirInputUnlocked),
            m => new(m.CommandId, m.PlayerIndex, m.RecognizedFrame, m.SequenceStartFrame, m.SequenceEndFrame,
                m.ButtonFrame, m.Priority, m.SequenceLength, m.ExpiresAtFrame, m.DirectionFrames, m.AirInputUnlocked)));
        options.Converters.Add(new Adapter<BufferedResult,BufferedResult.Checkpoint>(b => b.Capture(), BufferedResult.Restore));
        options.Converters.Add(new Adapter<RecognitionState,RecognitionState.Checkpoint>(r => r.Capture(), RecognitionState.Restore));
        return options;
    }

    // Buffered CMD is orthogonal to the object/outro domain. Offset retains strict
    // validation of its nested state version; old formats/JSON remain byte-identical.
    // Common base codes occupy 1..14. Tag P1 and P2 independently below the
    // existing hundreds digit so removal of either segment mask fails recapture.
    private const int SegmentSeatOffset = 20;
    private const int SourceEdgeFormatOffset=100;
    private const int AcquisitionFormatOffset = 10000;
    private const int SourceOpeningFormatOffset=2560000, GlobalBarsFormatOffset=5120000, HeldExplodFormatOffset=10240000, ScreenExplodFormatOffset=20480000;
    private const int SourceRandomFormatOffset=40960000, NativeRootBirthFormatOffset=81920000, SparseRootFormatOffset=163840000, EntryLifeFormatOffset=327680000, LocalPaletteFormatOffset=655360000;
    private const long SourceGameTimeFormatOffset=1310720000L, NativeOpeningHostFormatOffset=2621440000L, DistinctOpeningStateFormatOffset=5242880000L, AuthoredOpeningExitFormatOffset=10485760000L, AnimationEndExitFormatOffset=20971520000L, PositiveOpeningSuccessorFormatOffset=41943040000L, OpeningBranchFormatOffset=83886080000L, OpeningBranchReturnFormatOffset=167772160000L;
    private static long FormatFor(BattleState state) => BaseFormat(state)+
        (state.Fighter(0).SettledContactSegments.HasValue ? SegmentSeatOffset : 0)+
        (state.Fighter(1).SettledContactSegments.HasValue ? 2 * SegmentSeatOffset : 0)+
        state.SourceAttackSampleMask*SourceEdgeFormatOffset+state.SourceClockMask*1000+
        (state.TargetAcquisitions is null ? 0 : AcquisitionFormatOffset)+(state.SourceTargets is null?0:20000)+(state.SourceTargetRoundSerial is null?0:40000)+(state.SourceTargetSelection is null?0:80000)+
        (state.SourceObjects?.Instances.Any(i=>i.PendingTransfer is not null || i.Flow?.BorrowedCorpus is not null)==true?160000:0)+
        (state.SourceObjects?.Instances.Any(i=>i.Flow is not null && i.Combat is not null && i.Execution.MoveType=="A")==true?320000:0)+(state.SourceObjects?.Instances.Any(i=>i.TargetBinding is not null)==true?640000:0)+(state.Fighters.Any(f=>f.SourceNeutral is not null)?1280000:0)+
        (state.SourceOpening is null?0:SourceOpeningFormatOffset)+(state.SourceObjects?.Instances.Any(i=>i.LastBarEmissionFrame.HasValue)==true?GlobalBarsFormatOffset:0)+
        (state.SourceObjects?.Explods?.Instances.Any(e=>e.TerminalHold)==true?HeldExplodFormatOffset:0)+
        (state.SourceObjects?.Explods?.Instances.Any(e=>e.ScreenLeftTop!=null)==true?ScreenExplodFormatOffset:0)+
        (state.SourceRandom.HasValue?SourceRandomFormatOffset:0)+(state.Fighters.Any(f=>f.PendingNativeRoundAir.HasValue)?NativeRootBirthFormatOffset:0)+(state.SourceObjects?.RootPresence is not null?SparseRootFormatOffset:0)+
        (state.Fighters.Any(f=>f.SourceEntryLife is not null)?EntryLifeFormatOffset:0)+
        (state.Fighters.Any(f=>f.SourceLocalPaletteFx is not null)?LocalPaletteFormatOffset:0)+(state.SourceGameTimeBase.HasValue?SourceGameTimeFormatOffset:0)+
        (state.SourceOpening?.NativeRootExecution==true?NativeOpeningHostFormatOffset:0)+
        (state.SourceOpening?.DistinctNativeState==true?DistinctOpeningStateFormatOffset:0)+
        (state.SourceOpening?.HasAuthoredEarlyExit==true?AuthoredOpeningExitFormatOffset:0)+
        (state.SourceOpening?.HasAnimationEndExit==true?AnimationEndExitFormatOffset:0)+
        (state.SourceOpening?.HasPositiveSuccessor==true?PositiveOpeningSuccessorFormatOffset:0)+
        (state.SourceOpening?.HasNativeBranches==true?OpeningBranchFormatOffset:0)+
        (state.SourceOpening?.HasNativeBranchReturns==true?OpeningBranchReturnFormatOffset:0);
    private static int BaseFormat(BattleState state) =>
        state.StateVersion == BattleState.StrikeSequenceVersion ? 14 : state.SourceObjects?.PhaseModel==true ? 13 : state.SourceObjects?.Explods is not null ? 12 : state.RoundOutro.SelectorDomain? WinnerSelectorFormat :
        state.RoundOutro.WinnerTick.HasValue ? WinnerOutroFormat : state.SourceObjects switch {
        {FloatMotionModel:true}=>SourceFloatFormat,{MachineModel:true}=>ObjectMachineFormat,{SpaceModel:true}=>ObjectSpaceFormat,{PauseClockModel:true}=>ObjectClockFormat,{RootVariables:not null}=>ObjectGlobalsFormat,{CombatModel:true}=>ObjectCombatFormat,{InputModel:true}=>ObjectInputFormat,
        not null=>ObjectFormat,_=>Format };
    private static Wire Capture(BattleState s) => new(FormatFor(s), s.StateVersion, s.Frame,
        s.Fighters.Select(FighterWire.From).ToArray(), s.Round, s.Projectiles.ToArray(), s.NextProjectileId,
            s.RoundTimerRemainingFrames, s.PendingThrow, s.ScriptedPause, s.ThrowLock, s.SuperPause, s.RoundOutro, s.SourceObjects, s.TargetAcquisitions,s.SourceTargets,s.SourceTargetedBy,s.SourceTargetRoundSerial,s.SourceTargetSelection,s.SourceOpening,s.SourceRandom,s.SourceGameTimeBase,s.RootThrow,s.ImportedThrow,s.NormalThrow,SchemaFor(s));

    public static byte[] Write(BattleState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.RequireExclusiveSequence();
        state.NormalThrow?.Validate(state);
        state.ImportedThrow?.Validate(state);
        state.RootThrow?.Validate(state);
        state.SourceRandom?.Validate();
        state.ValidateSourceGameTime();
        state.TargetAcquisitions?.Validate(state.Frame);
        SourceTargetRelations.Validate(state);
        ValidateBindings(state);
        ValidateOpening(state);
        CheckVersion(FormatFor(state), state.StateVersion);
        return JsonSerializer.SerializeToUtf8Bytes(Tagged(Capture(state)), Options);
    }

    public static BattleState Read(ReadOnlySpan<byte> bytes) => ReadLinked(bytes,null);

    internal static BattleState ReadLinked(ReadOnlySpan<byte> bytes, Simulation.RealThrowProgram? program,
        Simulation.NormalThrowProgram? normal = null)
    {
        var tree = JsonNode.Parse(bytes) ?? throw new JsonException("Empty battle checkpoint.");
        // The two untagged branches used overlapping format ranges. Never guess
        // their meaning from the magnitude. Check the base version independently.
        bool tagged = tree.AsObject().ContainsKey("RootSchema");
        long? format = (long?)tree["Format"];
        if (!tagged && format is < 0) throw new JsonException("Missing Q root schema.");
        if (!tagged && (format is null or < LegacyUnit))
            CheckVersion(format, (int?)tree["StateVersion"]);
        var c = tree.Deserialize<Wire>(Options) ?? throw new JsonException("Empty battle checkpoint.");
        if (c.Fighters is not { Length: 2 } || c.Fighters.Any(f => f?.State == null))
            throw new JsonException("Missing checkpoint fighters.");
        var schema = SchemaFor(c.Fighters.Select(f => f.State), c.RootThrow, c.ImportedThrow, c.NormalThrow, c.StateVersion);
        if (tagged && (schema is null || schema != c.RootSchema))
            throw new JsonException("Missing, unknown or inconsistent Q root schema.");
        if (!tagged && schema != null && c.Format < LegacyUnit)
            throw new JsonException("A root extension requires a schema or a matching historical format.");
        if (!tagged && schema == null && c.Format >= LegacyUnit)
            throw new JsonException("Historical root format without an owner.");
        if ((c.NormalThrow == null) != (normal == null))
            throw new ArgumentException("Expected a matching normal throw program.");
        if (program!=null) c=c with { RootThrow=program.Attach(c.RootThrow) };
        var state = new BattleState(c.Frame, c.Fighters.Select(f => f.Restore()).ToArray(), c.StateVersion,
            c.Round, c.Projectiles, c.NextProjectileId, c.RoundTimerRemainingFrames, c.PendingThrow,
            c.ScriptedPause, c.ThrowLock, c.SuperPause, c.RoundOutro, c.SourceObjects) { TargetAcquisitions = c.TargetAcquisitions,
                SourceTargets=c.SourceTargets is null?null:Array.AsReadOnly(c.SourceTargets.ToArray()),
                SourceTargetedBy=c.SourceTargetedBy is null?null:Array.AsReadOnly(c.SourceTargetedBy.ToArray()),SourceTargetRoundSerial=c.SourceTargetRoundSerial,SourceTargetSelection=c.SourceTargetSelection,SourceOpening=c.SourceOpening,SourceRandom=c.SourceRandom,SourceGameTimeBase=c.SourceGameTimeBase,RootThrow=c.RootThrow,ImportedThrow=c.ImportedThrow };
        state.RequireExclusiveSequence();
        if (normal != null) state = normal.Attach(state, c.NormalThrow!, tree);
        state.ImportedThrow?.Validate(state);
        state.RootThrow?.Validate(state);
        state.SourceRandom?.Validate();
        state.ValidateSourceGameTime();
        state.TargetAcquisitions?.Validate(state.Frame);
        SourceTargetRelations.Validate(state);
        ValidateBindings(state);
        ValidateOpening(state);
        // Do not quietly accept missing snapshot fields (and their implicit defaults). Only used
        // on explicit restores, never in Step; comparison ignores property ordering.
        var canonical = Capture(state);
        CheckVersion(canonical.Format, canonical.StateVersion);
        canonical = tagged ? Tagged(canonical) : schema != null ? Historical(canonical) : canonical;
        if (!JsonNode.DeepEquals(tree, JsonSerializer.SerializeToNode(canonical, Options)))
            throw new JsonException("Incomplete or inconsistent battle checkpoint.");
        return state;
    }

    internal static void ValidateBindings(BattleState state)
    {
        foreach(var item in state.SourceObjects?.Instances??[]) if(item.TargetBinding is {} binding &&
            (SourceTargetRelations.Resolve(state,binding.Issuer) is not {Fighter:not null} ||
             state.SourceTargets?.Any(r=>r.Attacker==binding.Issuer &&
                r.Target==SourceTargetIdentity.Object(item,state.SourceTargetRoundSerial??1))!=true))
            throw new ArgumentException("TargetBind checkpoint must reference one live retained target.");
    }

    private static void ValidateOpening(BattleState state)
    {
        if (state.Fighter(0).RootReversal != null || state.Fighter(1).RootReversal != null)
            RootReversalState.Validate(state);
        if (state.Fighter(0).HitContext!=null || state.Fighter(1).HitContext!=null)
            SourceHitContext.Validate(state);
        SourceEntryLifeState.ValidateRound(state);
        if(state.Fighters.Any(f=>f.PendingNativeRoundAir.HasValue!=(f.PendingNativeRoundContext is not null) ||
            f.PendingNativeRoundContext is {} k && !k.IsValid) ||
            state.Fighters.Where(f=>f.PendingNativeRoundContext is not null).Select(f=>f.PendingNativeRoundContext).Distinct().Count()>1)
            throw new ArgumentException("Missing or inconsistent native round birth key.");
        if(state.Fighters.Any(f=>f.PendingNativeRoundAir.HasValue) && (state.Frame!=0 || state.Round.IsFinished || state.SourceObjects?.RootVariables is null ||
            state.Fighters.Any(f=>f.PendingNativeRoundAir is <0 || f.PendingNativeRoundAir.HasValue && (f.MoveId is not null || f.SourceNeutral is not null || f.LogicState!=NewKOF.BattleCore.Combat.FighterLogicState.Standing))))
            throw new ArgumentException("Invalid native positive-state selection checkpoint.");
        if(state.SourceOpening?.NativeRootExecution!=true && state.Fighters.Any(f=>f.SourceNeutral?.NativeOpeningExitReceipt is not null||f.SourceNeutral?.NativeOpeningBranchReceipt is not null))
            throw new ArgumentException("Native opening transfer receipt requires its actual opening timeline.");
        state.SourceOpening?.Validate(state);
        if(state.SourceObjects?.Instances.Any(i=>i.Input?.HeldNativeStart==true)==true &&
           state.SourceOpening?.OrderedRetirement!=true)
            throw new ArgumentException("Native Start input needs its own ordered opening timeline.");
    }

    private static void CheckVersion(long? format, int? stateVersion)
    {
        if (format is > 0)
        {
            long seats = format.Value % SourceEdgeFormatOffset / SegmentSeatOffset;
            if (seats is >= 1 and <= 3) format -= seats * SegmentSeatOffset;
        }
        if (format == 14 && stateVersion == BattleState.StrikeSequenceVersion) return;
        if(format is >=167772160001L and <=335544313313L)format-=OpeningBranchReturnFormatOffset;
        if(format is >=83886080001L and <=167772153313L)format-=OpeningBranchFormatOffset;
        if(format is >=41943040001L and <=83886073313L)format-=PositiveOpeningSuccessorFormatOffset;
        if(format is >=20971520001L and <=41943033313L)format-=AnimationEndExitFormatOffset;
        if(format is >=10485760001L and <=20971513313L)format-=AuthoredOpeningExitFormatOffset;
        if(format is >=5242880001L and <=10485753313L)format-=DistinctOpeningStateFormatOffset;
        if(format is >=2621440001L and <=5242873313L)format-=NativeOpeningHostFormatOffset;
        if(format is >=1310720001L and <=2621433313L)format-=SourceGameTimeFormatOffset;
        if(format is >=655360001 and <=1310713313)format-=LocalPaletteFormatOffset;
        if(format is >=327680001 and <=655353313)format-=EntryLifeFormatOffset;
        if(format is >=163840001 and <=327673313)format-=SparseRootFormatOffset;
        if(format is >=81920001 and <=163833313)format-=NativeRootBirthFormatOffset;
        if(format is >=40960001 and <=81913313)format-=SourceRandomFormatOffset;
        if(format is >=20480001 and <=40953313)format-=ScreenExplodFormatOffset;
        if(format is >=10240001 and <=20473313)format-=HeldExplodFormatOffset;
        if(format is >=5120001 and <=10233313)format-=GlobalBarsFormatOffset;
        if(format is >=2560001 and <=5113313)format-=SourceOpeningFormatOffset;
        if(format is >=1280001 and <=2553313)format-=1280000;
        if(format is >=640001 and <=1273313)format-=640000;
        if(format is >=320001 and <=633313)format-=320000;
        if(format is >=160001 and <=313313)format-=160000;
        if(format is >=80001 and <=153313)format-=80000;
        if(format is >=40001 and <=73313)format-=40000;
        if(format is >=20001 and <=33313)format-=20000;
        if(format is >=10001 and <=13313)format-=AcquisitionFormatOffset;
        if(format is >=1000 and <4000)format%=1000; // Exact masks are verified by recapture on restore.
        if(format is >=101 and <=113 or >=201 and <=213 or >=301 and <=313)format%=SourceEdgeFormatOffset;
        if (!((format == 13 && stateVersion == BattleState.SourceObjectPhasesVersion) ||
              (format == 12 && stateVersion == BattleState.SourceExplodsVersion) ||
              (format == Format && stateVersion == SupportedStateVersion) ||
              (format == ObjectFormat && stateVersion == BattleState.SourceObjectsStateVersion) ||
              (format == ObjectInputFormat && stateVersion == BattleState.SourceObjectInputStateVersion) ||
              (format == WinnerOutroFormat && stateVersion == BattleState.WinnerOutroStateVersion) ||
              (format == WinnerSelectorFormat && stateVersion == BattleState.WinnerSelectorStateVersion) ||
              (format == SourceFloatFormat && stateVersion == BattleState.SourceFloatMotionVersion) ||
              (format == ObjectMachineFormat && stateVersion == BattleState.SourceObjectMachineVersion) ||
              (format == ObjectSpaceFormat && stateVersion == BattleState.SourceObjectSpaceStateVersion) ||
              (format == ObjectClockFormat && stateVersion == BattleState.SourcePauseClockStateVersion) ||
              (format == ObjectGlobalsFormat && stateVersion == BattleState.SourceGlobalsStateVersion) ||
              (format == ObjectCombatFormat && stateVersion == BattleState.SourceObjectCombatStateVersion)))
            throw new NotSupportedException($"Unsupported battle checkpoint: format {format}, state {stateVersion}.");
    }
}
