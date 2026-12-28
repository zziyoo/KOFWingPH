using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.O2;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class Q162ReplayLayoutTests
{
    private static BattleStepResult OrdinaryStep() =>
        new(0, 1, FrameInput.Empty(0), BattleState.CreateDefault());

    private static object Owner(Type owner)
    {
        var step = OrdinaryStep();
        return owner == typeof(BattleState) ? step.State :
            owner == typeof(FighterState) ? step.State.Fighter(0) : step;
    }

    public static TheoryData<Type, string> NewExtensions => new()
    {
        { typeof(BattleState), "SourceOpeningGraph" },
        { typeof(FighterState), "SourceGuardReaction" },
        { typeof(FighterState), "SourceGroundHitReaction" },
        { typeof(FighterState), "SourceActualNeutralHost" },
        { typeof(FighterState), "SourceRugalOwnedHost" },
        { typeof(BattleStepResult), "OwnedSchedule" },
        { typeof(BattleStepResult), "PublicOpeningRequests" },
        { typeof(BattleStepResult), "RugalOwnedSchedule" },
        { typeof(BattleStepResult), "RugalOpeningSchedule" },
        { typeof(BattleStepResult), "RugalReactionGeometry" },
        { typeof(BattleStepResult), "OpeningGraphSchedule" }
    };

    [Theory]
    [MemberData(nameof(NewExtensions))]
    public void NewSourceFieldsAreAbsentWhenInactiveAndRejectedWhenPresent(Type owner, string name)
    {
        var value = Owner(owner);
        var fieldName = $"<{name}>k__BackingField";
        var field = owner.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.NotNull(field);
        Assert.Null(field.GetValue(value));
        foreach (var options in new[] { ReplayV29.Trace, ReplayV29.Fields })
        {
            using var json = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(value, options));
            Assert.False(json.RootElement.TryGetProperty(name, out _));
            Assert.False(json.RootElement.TryGetProperty(fieldName, out _));
        }

        // The codec must reject the presence itself, before reading any nested
        // payload. Even an empty diagnostic list is non-default, as is an
        // object whose nested fields are unusable. No live battle is forged.
        var active = field.FieldType.IsGenericType &&
                     field.FieldType.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)
            ? Array.CreateInstance(field.FieldType.GetGenericArguments()[0], 0)
            : RuntimeHelpers.GetUninitializedObject(field.FieldType);
        field.SetValue(value, active);
        foreach (var options in new[] { ReplayV29.Trace, ReplayV29.Fields })
        {
            var error = Assert.Throws<NotSupportedException>(() =>
                JsonSerializer.SerializeToUtf8Bytes(value, options));
            Assert.StartsWith($"Active {owner.Name}.{fieldName} has no v29 encoding.", error.Message);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NewEventPayloadsAreRejectedBeforeWriting(bool sound)
    {
        var e = new BattleEvent(0, 0, BattleEventType.Hit, 0, 1, "test", 1);
        var active = sound
            ? e with { ActualSound = new ActualSourceSoundCue(0, 0, 0, 0) }
            : e with { ActualAux = new ActualSourceAuxCue("test", 0, 0, 0, 0, 0) };
        var name = sound ? "ActualSound" : "ActualAux";
        foreach (var options in new[] { ReplayV29.Trace, ReplayV29.Fields })
        {
            using var json = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(e, options));
            Assert.False(json.RootElement.TryGetProperty(name, out _));
            Assert.False(json.RootElement.TryGetProperty($"<{name}>k__BackingField", out _));
            var error = Assert.Throws<NotSupportedException>(() =>
                JsonSerializer.SerializeToUtf8Bytes(active, options));
            Assert.StartsWith($"Active BattleEvent.<{name}>k__BackingField has no v29 encoding.", error.Message);
        }
    }

    [Theory]
    [InlineData(BattleEventType.SourceGuardDamage)]
    [InlineData(BattleEventType.SourceGroundHitDamage)]
    [InlineData(BattleEventType.SourceActualSoundRequested)]
    [InlineData(BattleEventType.SourceActualAuxRequested)]
    public void SourceOnlyEventsCannotBeWrittenAsLegacyEvents(BattleEventType kind)
    {
        var e = new BattleEvent(0, 0, kind, 0, 1, "test", 1);
        foreach (var options in new[] { ReplayV29.Trace, ReplayV29.Fields })
            Assert.Throws<NotSupportedException>(() => JsonSerializer.SerializeToUtf8Bytes(e, options));
    }

    [Fact]
    public void OrdinaryStepWorksInBothEncodingsWithFrozenVersion()
    {
        var step = OrdinaryStep();
        using var trace = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(step, ReplayV29.Trace));
        using var fields = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(step, ReplayV29.Fields));
        Assert.Equal(29, trace.RootElement.GetProperty("State").GetProperty("StateVersion").GetInt32());
        Assert.Equal(29, fields.RootElement.GetProperty("<State>k__BackingField")
            .GetProperty("<StateVersion>k__BackingField").GetInt32());
        Assert.Equal(30, step.State.StateVersion);
    }
}
