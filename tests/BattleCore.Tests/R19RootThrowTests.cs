using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19RootThrowTests
{
    [Theory]
    [InlineData(0, "hit")] [InlineData(1, "hit")]
    [InlineData(0, "poison")] [InlineData(1, "poison")]
    [InlineData(0, "repeat")] [InlineData(1, "repeat")]
    public void ReceiverMatchesNativeAcrossPauseAndRestores(int seat, string sample)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        string path = Path.Combine(root, "docs/r19-root-throw-1500", $"{sample}{seat}.jsonl");
        var rows = File.ReadLines(path).Select(line => System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement[]>(line)!)
            .Where(r => r[1].GetString() == "end" && r[2].GetInt32() == 1-seat).ToArray();
        var program = Program(seat);
        var clone = Program(seat);
        int start = sample == "repeat" ? 516 : 94;
        var state = program.Start(Contact(seat), 217);
        for (int t = start; t <= start+198; t++)
        {
            // Only the host's descending floor crossing is supplied. Never input
            // an expected library, state number, pending flag, Time or Pause.
            if (t != start)
            {
                bool floor = rows[t-1][12].GetDouble() >= 0 && rows[t-2][12].GetDouble() < 0;
                var restored = clone.Read(program.Write(state));
                state = program.Advance(state, landed:floor);
                Assert.Equal(program.Write(state), clone.Write(clone.Advance(restored, landed:floor)));
            }
            var c = state.RootThrow;
            Assert.Equal(rows[t][4].GetInt32(), c.StateNumber);
            Assert.Equal(rows[t][5].GetInt32(), c.LibrarySeat);
            Assert.Equal(rows[t][6].GetInt32(), c.Time);
            Assert.Equal(rows[t][18].GetBoolean(), c.Pending);
            Assert.NotNull(state.Target);
        }
        Assert.True(state.RootThrow.Returned);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ContactCheckpointCarriesPendingBorrowAcrossSeats(int seat)
    {
        var hit = Contact(seat);
        var program = Program(seat);
        var wire = program.Write(program.Start(hit, 217));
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
            [new("capture", "grab", 2, 2, 5, throws: [new("touch", 70, techable: false)])]);
        return new FightRoster(Fighter("left"), Fighter("right"));
    }

    private static SourceRootThrowPair Pair() => new(Roster(), "capture", 1500, 7, hidden:true);

    private static SourceRootThrowProgram Program(int seat, int self = 5100)
    {
        var donor = new Dictionary<int, RootThrowBody> {
            [1502]=RootThrowBody.Hold, [1406]=RootThrowBody.Fall, [5100]=RootThrowBody.Hold };
        var receiver = new Dictionary<int, RootThrowBody> {
            [1502]=RootThrowBody.OwnHit, [1406]=RootThrowBody.OwnHit, [5100]=RootThrowBody.OwnHit };
        return Pair().Link(new(1501,1502,101,151,185,1406,self),
            seat == 0 ? donor : receiver, seat == 0 ? receiver : donor);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReturnUsesReceiverLibraryAndPreservesTheRelationship(int seat)
    {
        var program = Program(seat);
        var state = program.Start(Contact(seat), 217);
        var link = state.Target;
        Assert.Throws<NotSupportedException>(() => program.Advance(state, issuerInterrupted:true));
        Assert.Throws<NotSupportedException>(() => program.Advance(state, landed:true));
        Assert.Throws<NotSupportedException>(() => Program(seat, 5101).Start(Contact(seat), 217));
        Assert.Throws<NotSupportedException>(() => Program(1-seat).Start(Contact(seat), 217));
        for (int i = 1; i <= 151; i++) state = program.Advance(state);
        Assert.Equal(RootThrowBody.Hold, state.Body);
        state = program.Advance(state);
        Assert.Equal(RootThrowBody.Fall, state.Body);
        Assert.Equal(1, state.RootThrow.Time);
        var issued = program.Advance(state);
        Assert.Equal(2, issued.RootThrow.NextPause);
        var frozen = program.Advance(issued);
        Assert.Equal(2, frozen.RootThrow.Time);
        Assert.Throws<NotSupportedException>(() => program.Advance(frozen, landed:true));
        while (frozen.RootThrow.IssuerTime < 185) frozen = program.Advance(frozen);
        var returned = program.Advance(frozen, landed:true);
        Assert.Equal(RootThrowBody.OwnHit, returned.Body);
        Assert.Equal(1-seat, returned.RootThrow.LibrarySeat);
        Assert.Equal(link, returned.Target);
        Assert.Null(program.ExitHit(returned).Target);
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
        Assert.Throws<ArgumentException>(() => Program(seat).Start(unrelated, 217));
    }

    private static BattleStepResult Contact(int seat, bool far = false, bool clash = false, bool late = false)
    {
        var sim = Pair();
        var s = new BattleState(0, [FighterState.Create(0, 1000, 0, Facing.Right),
            FighterState.Create(1, 1000, far ? 110 : 38, Facing.Left)], BattleState.CurrentStateVersion);
        var first = new FrameInput(0, seat == 0 || clash ? InputBits.HeavyKick : 0,
            seat == 1 || clash ? InputBits.HeavyKick : 0);
        s = sim.StepToContact(s, first).State;
        s = sim.StepToContact(s, late ? new FrameInput(1, seat == 1 ? InputBits.HeavyKick : 0,
            seat == 0 ? InputBits.HeavyKick : 0) : FrameInput.Empty(1)).State;
        return sim.StepToContact(s, FrameInput.Empty(2));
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
