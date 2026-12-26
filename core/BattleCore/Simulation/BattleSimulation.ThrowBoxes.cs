using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

internal enum FixtureGrabKind { Normal, Command, Air }

// Test-only configuration. The two authored roots use the same local rectangles.
// No fighter DTO, roster selector, source controller or ordinary constructor accepts this.
internal sealed record ThrowBoxFixture(FixtureGrabKind Kind, FixedRect Reach, FixedRect? Receiver,
    bool AllowStun = false, bool WithBodyWidths = true)
{
    internal bool Touches(FighterState actor, FighterState victim, ThrowDefinition definition)
    {
        if (Receiver is not {} receptor) return false;
        if (Kind == FixtureGrabKind.Air)
        {
            if (!actor.IsAirborne || actor.PositionY <= 0 || victim.PositionY <= 0 ||
                victim.LogicState != FighterLogicState.Airborne) return false;
        }
        else if (actor.IsAirborne || victim.IsAirborne || actor.PositionY != 0 || victim.PositionY != 0 ||
                 (!definition.AllowsTarget(victim.LogicState) && victim.LogicState != FighterLogicState.Landing))
            return false;

        return World(actor, Reach).Overlaps(World(victim, receptor));
    }

    private static FixedRect World(FighterState root, FixedRect local) =>
        new(root.PositionX + (root.Facing == Facing.Right ? local.MinX : -local.MaxX),
            root.PositionX + (root.Facing == Facing.Right ? local.MaxX : -local.MinX),
            root.PositionY + local.MinY, root.PositionY + local.MaxY);

    internal FightRoster Roster()
    {
        static bool Valid(FixedRect b) => b.MinX >= -240 && b.MaxX <= 240 && b.MinY >= -240 &&
            b.MaxY <= 240 && b.MaxX > b.MinX && b.MaxY > b.MinY;
        if (!Valid(Reach) || Receiver is {} r && !Valid(r) ||
            !Enum.IsDefined(Kind) || AllowStun && Kind != FixtureGrabKind.Command)
            throw new ArgumentException("Invalid fixture grab rectangles or stun policy.");
        bool air = Kind == FixtureGrabKind.Air, command = Kind == FixtureGrabKind.Command;
        int ticks = air ? 1 : 2;
        ThrowTimeline? bind = Kind == FixtureGrabKind.Normal ? null :
            new(ticks, 0, [new(0, ticks-1, 18, 44)], [], new(3, 3, 2, 4, 3), "held", "launch", "hold");
        var hook = new MoveDefinition("hook", "close", 2, 1, 4,
            air ? MoveAllowedStates.Airborne : MoveAllowedStates.GroundIdle,
            throws: [new("grip", 70, techable:bind is null, timeline:bind,
                targetStates:AllowStun ? ThrowTargetStates.All : ThrowTargetStates.Standing | ThrowTargetStates.Attacking)]);
        FighterDefinition Body(string id) => new(id,
            [new("close", command ? [CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward] : [],
                InputBits.HeavyKick), new("jab", [], InputBits.LightPunch), new("slip", [], InputBits.HeavyPunch),
                new("shield", [], InputBits.LightKick)],
            [hook, new("jab", "jab", 2, 4, 6, attacks:[new(45,60,30,30,0,0,damage:9,hitstunFrames:20,blockstunFrames:15)],
                cancels:command ? [new("hook", 2, 8, requiresHitConfirm:true)] : null),
             new("slip", "slip", 1, 2, 6, playerPushOffFromFrame:0),
             new("shield", "shield", 1, 2, 6, invulnerabilityWindows:[new(0,5,HitImmunity.Throw)])],
            groundBodyWidths:WithBodyWidths ? new(30,30) : null,
            airBodyWidths:WithBodyWidths ? new(30,30) : null,
            originalPush:WithBodyWidths ? new(120) : null);
        return new FightRoster(Body("Quartz"), Body("Slate"));
    }
}

public sealed partial class BattleSimulation
{
    private ThrowBoxFixture? _boxFixture { get; init; }

    internal static BattleSimulation OpenBoxFixture(ThrowBoxFixture fixture, bool hidden)
    {
        if (!hidden) throw new ArgumentException("Fixture must remain hidden.");
        return new BattleSimulation(fixture.Roster()) { _boxFixture = fixture };
    }

    // A dedicated envelope prevents reusing the same ordinary checkpoint with
    // different contact geometry. The normal checkpoint wire format is unchanged.
    private sealed record BoxWire(ThrowBoxFixture Fixture, byte[] State);
    internal byte[] WriteBoxFixture(BattleState s) => JsonSerializer.SerializeToUtf8Bytes(
        new BoxWire(_boxFixture ?? throw new InvalidOperationException(), BattleCheckpoint.Write(s)));

    internal BattleState ReadBoxFixture(ReadOnlySpan<byte> bytes)
    {
        var wire = JsonSerializer.Deserialize<BoxWire>(bytes) ?? throw new JsonException();
        if (_boxFixture is null || !bytes.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(
                new BoxWire(_boxFixture, wire.State))))
            throw new JsonException("Throw fixture mismatch.");
        return BattleCheckpoint.Read(wire.State);
    }
}
