using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19RootThrowTests
{
    private static readonly string Evidence =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../docs/r19-root-throw-1500"));
    private static readonly RootThrowRoute Route = System.Text.Json.JsonSerializer.Deserialize<RootThrowRoute>(
        File.ReadAllBytes(Path.Combine(Evidence, "route.json")))!;

    [Theory]
    [InlineData(0, "hit")] [InlineData(1, "hit")]
    [InlineData(0, "poison")] [InlineData(1, "poison")]
    [InlineData(0, "repeat")] [InlineData(1, "repeat")]
    [InlineData(0, "lethal")] [InlineData(1, "lethal")]
    [InlineData(0, "ko")] [InlineData(1, "ko")]
    [InlineData(0, "cross")] [InlineData(1, "cross")]
    [InlineData(0, "guard")] [InlineData(1, "guard")]
    [InlineData(0, "shift")] [InlineData(1, "shift")]
    public void ReceiverMatchesNativeAcrossPauseAndRestores(int seat, string sample)
    {
        string path = Path.Combine(Evidence, $"{sample}{seat}.jsonl");
        var ends = File.ReadLines(path).Select(line => System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement[]>(line)!)
            .Where(r => r[1].GetString() == "end").ToArray();
        var rows = ends.Where(r => r[2].GetInt32() == 1-seat).ToArray();
        var issuer = ends.Where(r => r[2].GetInt32() == seat).ToArray();
        var program = Program(seat);
        var clone = Program(seat);
        CheckCapture(sample == "shift" ? 95 : 94);
        if (sample == "repeat") CheckCapture(516);

        void CheckCapture(int start)
        {
            var contact = Contact(seat, pair:program.Pair, firstFrame:start-2);
            var state = program.Start(contact, rows[start][28][1].GetInt32());
            var replay = clone.Read(program.Write(state));
            int last = start + (sample == "lethal" ? 186 : 198);
            for (int t = start; t <= last; t++)
            {
                // Only the host's descending floor crossing and round exit are supplied. Never input
                // an expected library, state number, pending flag, Time or Pause.
                if (t != start)
                {
                    bool floor = rows[t-1][12].GetDouble() >= 0 && rows[t-2][12].GetDouble() < 0;
                    bool ko = rows[t-1][23].GetInt32() == 2 && rows[t][23].GetInt32() == 3;
                    state = program.Advance(state, landed:floor, roundEnded:ko);
                    replay = clone.Advance(replay, landed:floor, roundEnded:ko);
                }
                var bytes = clone.Write(replay);
                Assert.Equal(program.Write(state), bytes);
                replay = clone.Read(bytes);
                var c = state.RootThrow;
                Assert.Equal(t+1, state.Frame);
                Assert.Equal(start, state.Target!.AcquiredFrame);
                Assert.Equal(rows[t][28][1].GetInt32(), c.ContactGameTime+c.Ticks);
                Assert.Equal(issuer[t][4].GetInt32(), c.IssuerState);
                Assert.Equal(issuer[t][6].GetInt32(), c.IssuerTime);
                Assert.Equal(issuer[t][18].GetBoolean(), c.Pending);
                Assert.Equal(rows[t][20].GetBoolean(), c.Pause > 0);
                Assert.Equal(rows[t][22].GetInt32(), c.Pause);
                Assert.Equal(rows[t][23].GetInt32() != 2, c.RoundOver);
                Assert.Equal(rows[t][4].GetInt32(), c.StateNumber);
                Assert.Equal(rows[t][5].GetInt32(), c.LibrarySeat);
                Assert.Equal(rows[t][6].GetInt32(), c.Time);
                Assert.Equal(rows[t][18].GetBoolean(), c.Pending);
                Assert.NotNull(state.Target);
            }
            Assert.True(state.RootThrow.Returned);
            if (sample == "repeat" && start == 94)
            {
                Assert.Single(issuer[344][16].EnumerateArray());
                Assert.Empty(issuer[345][16].EnumerateArray());
                Assert.Null(program.ExitHit(state).Target);
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ContactCheckpointCarriesPendingBorrowAcrossSeats(int seat)
    {
        var program = Program(seat);
        var hit = Contact(seat, pair:program.Pair);
        var wire = program.Write(program.Start(hit, 219));
        using var doc = System.Text.Json.JsonDocument.Parse(wire);
        Assert.True(doc.RootElement.TryGetProperty("RootThrow", out var root),
            "The root relation alone has no pending library or receiver state.");
        Assert.Equal(1502, root.GetProperty("StateNumber").GetInt32());
        Assert.Equal(seat, root.GetProperty("LibrarySeat").GetInt32());
        Assert.Equal(1-seat, root.GetProperty("ReceiverSeat").GetInt32());
        Assert.True(root.GetProperty("Pending").GetBoolean());
    }

    // A zero-damage settlement exercises the actual BattleCore throw resolver.
    // No acquisition, target ID or synthetic BattleEvent is supplied to the resolver.
    private static FightRoster Roster()
    {
        FighterDefinition Fighter(string name) => new(name,
            [new("grab", [], InputBits.HeavyKick)],
            [new("capture", "grab", 2, 2, 5, throws: [new("touch", 70, techable: false, targetStates: ThrowTargetStates.Standing)])]);
        return new FightRoster(Fighter("left"), Fighter("right"));
    }

    private static SourceRootThrowPair Pair() => new(Roster(), "capture", 1500, 7, hidden:true);

    private static SourceRootThrowProgram Program(int seat, int? self = null)
    {
        var donor = new Dictionary<int, RootThrowBody> {
            [1502]=RootThrowBody.Hold, [1406]=RootThrowBody.Fall, [5100]=RootThrowBody.Hold };
        var receiver = new Dictionary<int, RootThrowBody> {
            [1502]=RootThrowBody.OwnHit, [1406]=RootThrowBody.OwnHit, [5100]=RootThrowBody.OwnHit };
        return Pair().Link(self.HasValue ? Route with { Self = self.Value } : Route,
            seat == 0 ? donor : receiver, seat == 0 ? receiver : donor);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReturnUsesReceiverLibraryAndPreservesTheRelationship(int seat)
    {
        var program = Program(seat);
        var state = program.Start(Contact(seat, pair:program.Pair), 219);
        var link = state.Target;
        Assert.Throws<NotSupportedException>(() => program.Advance(state, issuerInterrupted:true));
        Assert.Throws<NotSupportedException>(() => program.Advance(state, landed:true));
        foreach (var wrong in new[] { Program(seat, 5101), Program(1-seat) })
            Assert.Throws<NotSupportedException>(() => wrong.Start(Contact(seat, pair:wrong.Pair), 219));
        for (int i = 1; i <= 151; i++) state = program.Advance(state);
        Assert.Equal(RootThrowBody.Hold, state.Body);
        state = program.Advance(state);
        Assert.Equal(RootThrowBody.Fall, state.Body);
        Assert.Equal(1, state.RootThrow.Time);
        var issued = program.Advance(state);
        Assert.Equal(2, issued.RootThrow.NextPause);
        var tampered = System.Text.Json.Nodes.JsonNode.Parse(program.Write(issued))!;
        tampered["RootThrow"]!["NextPause"] = 0;
        Assert.Throws<System.Text.Json.JsonException>(() =>
            program.Read(System.Text.Encoding.UTF8.GetBytes(tampered.ToJsonString())));
        var frozen = program.Advance(issued);
        Assert.Equal(2, frozen.RootThrow.Time);
        Assert.Throws<NotSupportedException>(() => program.Advance(frozen, landed:true));
        while (frozen.RootThrow.IssuerTime < 185) frozen = program.Advance(frozen);
        Assert.Throws<NotSupportedException>(() => program.Advance(frozen));
        var returned = program.Advance(frozen, landed:true);
        Assert.Equal(RootThrowBody.OwnHit, returned.Body);
        Assert.Equal(1-seat, returned.RootThrow.LibrarySeat);
        Assert.Equal(link, returned.Target);
        Assert.Null(program.ExitHit(returned).Target);
        Assert.Null(program.Read(program.Write(program.ExitHit(returned))).Target);
        Assert.Throws<InvalidOperationException>(() => program.ExitHit(state));
        var wire = program.Write(returned);
        Assert.Throws<System.Text.Json.JsonException>(() => Program(1-seat).Read(wire));
        var forged = System.Text.Json.Nodes.JsonNode.Parse(wire)!;
        forged["RootThrow"]!["LibrarySeat"] = seat;
        Assert.Throws<System.Text.Json.JsonException>(() =>
            program.Read(System.Text.Encoding.UTF8.GetBytes(forged.ToJsonString())));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RejectUnprovedAttackingReceiverAndUnrelatedSettlement(int seat)
    {
        var counter = Contact(seat, late:true);
        Assert.Null(counter.State.SourceTargets);
        Assert.DoesNotContain(counter.Events, e => e.Type == BattleEventType.ThrowHit);
        var unrelated = Contact(seat);
        Assert.Throws<ArgumentException>(() => Program(seat).Start(unrelated, 219));
        var program = Program(seat);
        var hit = Contact(seat, pair:program.Pair);
        Assert.Throws<ArgumentException>(() => program.Start(hit, -1));
        Assert.Throws<NotSupportedException>(() => program.Advance(program.Start(hit, 219), roundEnded:true));
        var shifted = program.Start(hit, 220);
        for (int i = 0; i <= Route.LifeTime; i++) shifted = program.Advance(shifted);
        Assert.Throws<NotSupportedException>(() => program.Advance(shifted, roundEnded:true));
    }

    private static RootThrowStep Contact(int seat, bool far = false, bool clash = false, bool late = false,
        SourceRootThrowPair? pair = null, int firstFrame = 0)
    {
        var sim = pair ?? Pair();
        var s = new BattleState(firstFrame, [FighterState.Create(0, 1000, 0, Facing.Right),
            FighterState.Create(1, 1000, far ? 110 : 38, Facing.Left)], BattleState.CurrentStateVersion);
        var first = new FrameInput(firstFrame, seat == 0 || clash ? InputBits.HeavyKick : 0,
            seat == 1 || clash ? InputBits.HeavyKick : 0);
        s = sim.StepToContact(s, first).State;
        s = sim.StepToContact(s, late ? new FrameInput(firstFrame+1, seat == 1 ? InputBits.HeavyKick : 0,
            seat == 0 ? InputBits.HeavyKick : 0) : FrameInput.Empty(firstFrame+1)).State;
        return sim.StepToContact(s, FrameInput.Empty(firstFrame+2));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SettledRootThrowAcquiresExactlyOneReceiver(int seat)
    {
        var hit = Contact(seat);
        Assert.Single(hit.Events, e => e.Type == BattleEventType.ThrowHit);
        Assert.DoesNotContain(Contact(seat, far: true).Events, e => e.Type == BattleEventType.ThrowHit);
        Assert.DoesNotContain(Contact(seat, clash: true).Events, e => e.Type == BattleEventType.ThrowHit);
        var relation = Assert.Single(hit.State.SourceTargets ?? []);
        Assert.Equal(seat, relation.AttackerSeat);
        Assert.Equal(1-seat, relation.TargetSeat);
        Assert.Equal(0, relation.TargetInstanceId);
        Assert.Equal(1500, relation.HitId);
        var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(hit.State));
        Assert.Equal(relation, Assert.Single(restored.SourceTargetedBy!));
        Assert.Equal(relation.Target, Assert.Single(SourceTargetRelations.SelectForController(restored, relation.Attacker, 1500)));
        Assert.Equal(7, relation.Target.RoundSerial);
        Assert.Null(Contact(seat, far:true).State.SourceTargets);
        Assert.Null(Contact(seat, clash:true).State.SourceTargets);
        Assert.Throws<NotSupportedException>(() => Pair().StepToContact(restored, FrameInput.Empty(restored.Frame)));
        Assert.Throws<ArgumentException>(() => new SourceRootThrowPair(Roster(), "capture", 1500, 7, hidden:false));
    }
}
