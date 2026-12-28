using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.O2;

/// <summary>Checked v29 output for the O2 offline witnesses only. No simulation
/// or save/load path uses this codec. Reject every non-representable extension.</summary>
internal static class ReplayV29
{
    private const BindingFlags Stored = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    // Ordinal owner, value/reference kind, stored name and type of all 348 fields
    // reachable from eefc11b BattleStepResult, including the 310 state fields.
    private const string Layout = "A41ED508706507F2452690DBE5542CB9D15F27325F133A0C51F3567ECE4B4D72";

    private static readonly Dictionary<Type, string[]> Extensions = new()
    {
        [typeof(BattleState)] = [
            "RootThrow", "ImportedThrow", "NormalThrow", "SourceObjects", "SourceOpening", "SourceRandom",
            "SourceGameTimeBase", "TargetAcquisitions", "SourceTargets", "SourceTargetedBy",
            "SourceTargetRoundSerial", "SourceTargetSelection", "SourceOpeningGraph"],
        [typeof(LaunchReactionProfile)] = ["GroundSlam"],
        [typeof(ProjectileState)] = ["IsHelperReturn"],
        [typeof(FighterState)] = [
            "ReflectionHelper", "PendingReturn", "StrikeSequence", "SequenceReaction", "Var9Latch",
            "HitContext", "RootReversal", "SourceLiteral", "SourceAction", "SourceAttackSamples",
            "SourceCommandClock", "SourceEntryLife", "SourceLocalPaletteFx", "SourceNeutral",
            "PendingNativeRoundAir", "PendingNativeRoundContext", "LastHitContactEpoch",
            "SourceVelocityX", "SourceVelocityY", "SourceVelocitySet",
            "SourceGuardReaction", "SourceGroundHitReaction", "SourceActualNeutralHost", "SourceRugalOwnedHost"],
        [typeof(RecognitionState)] = ["_stepCommandGate"],
        [typeof(RoundOutroState)] = [
            "WinnerTick", "WinnerBranch", "SelectorRound", "KnockoutWaitSourceId", "SourceExit"],
        [typeof(ScriptedPauseState)] = ["BufferSourceCommandsThisTick"],
        [typeof(SuperPauseState)] = ["EndCommandBufferFrames"],
        [typeof(BattleStepResult)] = [
            "RootTraces", "ReceiverObservation", "ObjectContacts", "TargetAcquisitions",
            "OwnedSchedule", "PublicOpeningRequests", "RugalOwnedSchedule", "RugalOpeningSchedule",
            "RugalReactionGeometry", "OpeningGraphSchedule"],
        [typeof(BattleEvent)] = ["SourceObjectId", "CounterPhase", "ActualSound", "ActualAux"],
        [typeof(AttackContactBox)] = ["SourceObjectId"],
        [typeof(EventAnchor)] = ["SourceObjectId"]
    };

    private static string Storage(string name) => name.StartsWith('_') ? name : $"<{name}>k__BackingField";
    private static readonly Dictionary<Type, FieldInfo[]> Checks = VerifyLayout();
    internal static readonly JsonSerializerOptions Trace = Options(storedFields: false);
    internal static readonly JsonSerializerOptions Fields = Options(storedFields: true);

    // When neither side has an attack, Q opens an empty melee target domain
    // for the entire round. Its only possible v29 representation is implicit:
    // recover the exact two empty lists and generation 1 from the same roster.
    private static readonly JsonSerializerOptions PassiveFields = Options(storedFields: true, passivePair: true);

    internal static JsonSerializerOptions ForRoster(FightRoster roster)
    {
        static bool Passive(FighterDefinition fighter) => fighter.SourceNeutral == null &&
            fighter.Moves.All(m => m.Attacks.Count == 0 && m.Throws.Count == 0 &&
                m.Projectiles.Count == 0 && m.Reversals.Count == 0 && m.StrikeCapture == null &&
                m.SourceProgram == null);
        return Passive(roster.Player1) && Passive(roster.Player2) ? PassiveFields : Fields;
    }

    private static Dictionary<Type, FieldInfo[]> VerifyLayout()
    {
        var checks = new Dictionary<Type, FieldInfo[]>();
        var seen = new HashSet<Type>();
        var layout = new List<string>();
        void Visit(Type type)
        {
            if (type.IsPrimitive || type.IsEnum || type == typeof(string)) return;
            if (Nullable.GetUnderlyingType(type) is { } underlying) { Visit(underlying); return; }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
            {
                Visit(type.GetGenericArguments()[0]);
                return;
            }
            if (type.Assembly != typeof(BattleState).Assembly || !type.IsSealed)
                throw new NotSupportedException($"Non-O2 field type {type}");
            if (!seen.Add(type)) return;
            if (Extensions.TryGetValue(type, out var names))
                checks[type] = names.Select(name => type.GetField(Storage(name), Stored)
                    ?? throw new MissingFieldException(type.FullName, name)).ToArray();
            foreach (var field in type.GetFields(Stored))
            {
                if (checks.TryGetValue(type, out var extra) && extra.Contains(field)) continue;
                layout.Add($"{type.FullName}|{type.IsValueType}|{field.Name}|{field.FieldType}");
                Visit(field.FieldType);
            }
        }

        Visit(typeof(BattleStepResult));
        var bytes = Encoding.UTF8.GetBytes(string.Join("\n", layout.Order(StringComparer.Ordinal)));
        if (checks.Count != Extensions.Count || Convert.ToHexString(SHA256.HashData(bytes)) != Layout)
            throw new NotSupportedException("Unexpected O2 field layout. Review the schema before replay.");
        return checks;
    }

    private static void RequireRepresentable(object value, FieldInfo[] checks, bool passivePair)
    {
        if (value is BattleState state && state.StateVersion != 30)
            throw new NotSupportedException($"O2 expects the ordinary Q state, got v{state.StateVersion}.");
        // Source-only settlement and presentation events have no historical
        // event kind, even when a caller supplies no auxiliary payload.
        if (value is BattleEvent { Type: BattleEventType.SourceGuardDamage or
            BattleEventType.SourceGroundHitDamage or BattleEventType.SourceActualSoundRequested or
            BattleEventType.SourceActualAuxRequested })
            throw new NotSupportedException("Source-only battle event has no v29 encoding.");
        foreach (var field in checks)
        {
            var extension = field.GetValue(value);
            bool inactive = field.Name switch
            {
                // Phase is new feedback on an existing event. Never remove an event,
                // amount or state field. Verify phases independently on both paths.
                "<CounterPhase>k__BackingField" when value is BattleEvent e =>
                    extension is CounterHitPhase.None ||
                    (e.Type is BattleEventType.Hit or BattleEventType.ProjectileHit &&
                     extension is CounterHitPhase.Startup or CounterHitPhase.Active),
                "<SourceTargets>k__BackingField" or "<SourceTargetedBy>k__BackingField" when passivePair =>
                    extension is IReadOnlyList<SourceTargetRelation> { Count: 0 },
                "<SourceTargetRoundSerial>k__BackingField" when passivePair => extension is 1,
                "<ObjectContacts>k__BackingField" => extension is IReadOnlyList<SourceObjectContact> { Count: 0 },
                "<TargetAcquisitions>k__BackingField" when value is BattleStepResult =>
                    extension is IReadOnlyList<TargetAcquisition> { Count: 0 },
                "<IsHelperReturn>k__BackingField" or "<Var9Latch>k__BackingField" or
                "<BufferSourceCommandsThisTick>k__BackingField" or "<SourceVelocitySet>k__BackingField" =>
                    extension is false,
                "<EndCommandBufferFrames>k__BackingField" or "<LastHitContactEpoch>k__BackingField" =>
                    extension is 0,
                "<SourceVelocityX>k__BackingField" or "<SourceVelocityY>k__BackingField" =>
                    extension is FixedPoint { RawValue: 0 },
                _ => extension is null
            };
            if (!inactive)
                throw new NotSupportedException($"Active {value.GetType().Name}.{field.Name} has no v29 encoding.");
        }
    }

    private static JsonSerializerOptions Options(bool storedFields, bool passivePair = false)
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            var type = info.Type;
            if (info.Kind != JsonTypeInfoKind.Object || type.Assembly != typeof(BattleState).Assembly) return;
            if (Checks.TryGetValue(type, out var extra))
                info.OnSerializing = value => RequireRepresentable(value, extra, passivePair);
            if (storedFields)
            {
                // K writes private fields in ordinal order. N2 transfers these same
                // fields to the pinned checksum visitor in its own assembly.
                info.Properties.Clear();
                foreach (var field in type.GetFields(Stored).OrderBy(f => f.Name, StringComparer.Ordinal))
                {
                    if (extra != null && extra.Contains(field)) continue;
                    var property = info.CreateJsonPropertyInfo(field.FieldType, field.Name);
                    property.Get = field.GetValue;
                    info.Properties.Add(property);
                }
            }
            else if (extra != null)
            {
                // N and N2 use the public JSON surface in declaration order.
                for (int i = info.Properties.Count - 1; i >= 0; --i)
                    if (Extensions[type].Contains(info.Properties[i].Name)) info.Properties.RemoveAt(i);
            }
            if (type == typeof(BattleState))
            {
                string name = storedFields ? Storage(nameof(BattleState.StateVersion)) : nameof(BattleState.StateVersion);
                info.Properties.Single(p => p.Name == name).Get = _ => 29;
            }
        });
        return new JsonSerializerOptions { TypeInfoResolver = resolver };
    }
}
