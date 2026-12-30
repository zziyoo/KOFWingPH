// Offline cross-build comparison. Use the same executable with each target
// BattleCore DLL and cmp the complete output, not a projection of the state.
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.State;

static void Vector(ProjectileState[] shots)
{
    var state = new BattleState(1, BattleState.CreateDefault().Fighters, BattleState.CurrentStateVersion,
        projectiles: shots, nextProjectileId: shots.Length + 1);
    ulong hash = RollbackCheckpoint.ComputeHash(state);
    Console.WriteLine($"state {hash:X16}");
    foreach (var bytes in new[] { BattleCheckpoint.Write(state), BattleCheckpoint.WriteHistorical(state) })
    {
        var restored = BattleCheckpoint.Read(bytes);
        if (RollbackCheckpoint.ComputeHash(restored) != hash || !restored.Projectiles.SequenceEqual(shots))
            throw new InvalidDataException("Checkpoint round trip changed rollback state.");
        Console.WriteLine("checkpoint " + Convert.ToHexString(bytes));
    }
}

Vector([]);
for (int seat = 0; seat <= 1; seat++)
{
    foreach (var mode in new[] { DuelTransport.Reliable, DuelTransport.Redundant })
    {
        var hello = DuelPacket.Hello(seat, 0, 0, 2, 8, mode);
        byte[] bytes = hello.Encode();
        if (DuelPacket.Decode(bytes) != hello) throw new InvalidDataException("Hello round trip failed.");
        Console.WriteLine("hello " + Convert.ToHexString(bytes));
    }
    foreach ((int reflections, int? left) in new (int, int?)[] { (0, null), (0, 1), (1, 2), (1, 1) })
    {
        ProjectileState Shot(int id, int source) =>
            new(id, source ^ reflections, "wave", "move", source == 0 ? -10 : 10, 0,
                source == reflections ? 2 : -2, 0, 60,
                SpawnFacing: source == 0 ? Facing.Right : Facing.Left, DynamicDamagePayload: 17,
                DefinitionOwnerFighterId: source, RemainingClashHits: left, ReflectionCount: reflections);
        Vector([Shot(1, seat)]);
        Vector([Shot(1, seat), Shot(2, 1 - seat)]);
    }
}
