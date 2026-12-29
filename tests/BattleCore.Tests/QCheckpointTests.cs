using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class QCheckpointTests
{
    private static BattleState Restore(byte[] bytes, RealThrowProgram? image) =>
        image == null ? BattleCheckpoint.Read(bytes) : image.Restore(bytes);

    internal static void Check(BattleState state, string schema, Func<BattleState, BattleStepResult> step,
        RealThrowProgram? program = null, long? historicalFormat = null)
    {
        var old = BattleCheckpoint.WriteHistorical(state);
        var current = BattleCheckpoint.Write(state);
        Assert.Equal(schema, (string?)JsonNode.Parse(current)!["RootSchema"]);
        Assert.Null(JsonNode.Parse(old)!["RootSchema"]);
        if (historicalFormat.HasValue)
            Assert.Equal(historicalFormat.Value, (long)JsonNode.Parse(old)!["Format"]!);
        var straight = step(state);
        foreach (var bytes in new[] { old, current })
        {
            var restored = Restore(bytes, program);
            Assert.Equal(old, BattleCheckpoint.WriteHistorical(restored));
            Assert.Equal(current, BattleCheckpoint.Write(restored));
            var replay = step(restored);
            Assert.Equal(straight.Events.ToArray(), replay.Events.ToArray());
            Assert.Equal(BattleCheckpoint.Write(straight.State), BattleCheckpoint.Write(replay.State));
            Assert.Equal(BattleCheckpoint.WriteHistorical(straight.State), BattleCheckpoint.WriteHistorical(replay.State));
        }
        foreach (var marker in new string?[] { null, "Q2/D/RootReversal", "Q1/F/Unknown" })
        {
            var bad = JsonNode.Parse(current)!.AsObject();
            if (marker == null) bad.Remove("RootSchema"); else bad["RootSchema"] = marker;
            Assert.Throws<JsonException>(() => Restore(JsonSerializer.SerializeToUtf8Bytes(bad), program));
        }
        var wrong = JsonNode.Parse(old)!;
        wrong["Format"] = (long)wrong["Format"]! + 1;
        Assert.Throws<JsonException>(() => Restore(JsonSerializer.SerializeToUtf8Bytes(wrong), program));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task DispatchHistories(int seat)
    {
        var literal = new R19LiteralLiveTests();
        await literal.InitializeAsync();
        var roster = literal.Roster("override", seat);
        BattleStepResult Literal(BattleState s) => new BattleSimulation(roster, experimentalLiteralRoot:true)
            .Step(s, R19LiteralLiveTests.Input(s.Frame, seat));
        Check(Literal(R19LiteralLiveTests.Birth()).State, "Q1/D/LiteralRoot", Literal);
        var hit = new R19HitContextTests();
        await hit.InitializeAsync();
        BattleStepResult Hit(BattleState s) => new BattleSimulation(hit.Probe(seat,12), true)
            .Step(s, R19HitContextTests.Keys(seat, s.Frame));
        Check(Hit(R19HitContextTests.Birth()).State, "Q1/D/HitContext", Hit);
        foreach (var (plan, tag) in new[] {
            (R19RootReversalTests.Original(seat), "RootReversal"),
            (R19RootCommandHelperTests.Plan(seat), "RootReversal+RootCommandHelper"),
            (R19CommandBirthTests.Plan(seat), "RootReversal+SourceCommands") })
        {
            BattleStepResult Step(BattleState s) =>
                BattleSimulation.ForRootReversal(plan).Step(s,FrameInput.Empty(s.Frame));
            Check(Step(R19RootReversalTests.Birth()).State, "Q1/D/" + tag, Step);
        }
    }

    private static BattleStepResult Next(BattleSession session)
    {
        session.StepExact(1, t => FrameInput.Empty(t));
        return session.LastCommittedStep!;
    }

    [Fact]
    public void ThrowHistories()
    {
        var profile = new RootThrowContract("First", "Second");
        var pair = R19ImportedThrowTests.Load();
        Check(SourceRootThrowPair.OpenLive(true).CurrentState, "Q1/F/LiveThrow",
            s => Next(SourceRootThrowPair.OpenLive(true,restore:s)));
        Check(SourceRootThrowPair.OpenContract(true,profile).CurrentState, "Q1/F/LiveThrow+RootContract",
            s => Next(SourceRootThrowPair.OpenContract(true,profile,s)));
        Check(pair.Open(true).CurrentState, "Q1/F/ImportedThrow", s => Next(pair.Open(true,s)));
    }

    [R19RealThrowTests.ImageTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void LinkedHistoryNeedsOriginalProgram(int seat)
    {
        var image = RealThrowProgram.Link(File.ReadAllBytes(Environment.GetEnvironmentVariable("R19_REAL_PROGRAM")!));
        var profile = seat == 0 ? new RootThrowContract("First","Second") : new RootThrowContract("Second","First");
        var s = image.Open(true,profile).CurrentState;
        Check(s, "Q1/F/LiveThrow+RootContract+LinkedThrow", v => Next(image.Open(true,profile,v)), image);
        Assert.Throws<ArgumentException>(() => BattleCheckpoint.Read(BattleCheckpoint.WriteHistorical(s)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SameNumberDifferentOwnersAndPairedRollback(int seat)
    {
        var plan = R19RootReversalTests.Original(seat);
        var bank = R19ImportedThrowTests.Load();
        BattleStepResult D(BattleState s) => BattleSimulation.ForRootReversal(plan).Step(s,FrameInput.Empty(s.Frame));
        BattleStepResult F(BattleState s) => Next(bank.Open(true,s));
        var d = D(R19RootReversalTests.Birth()).State;
        var f = Next(bank.Open(true)).State;
        var oldD = JsonNode.Parse(BattleCheckpoint.WriteHistorical(d))!;
        var oldF = JsonNode.Parse(BattleCheckpoint.WriteHistorical(f))!;
        Assert.Equal(1342177280001L, (long)oldD["Format"]!);
        Assert.Equal((long)oldD["Format"]!, (long)oldF["Format"]!);
        var both = BattleCheckpoint.WritePair(d,f);
        var old = JsonNode.Parse(both)!;
        old["Dispatch"] = oldD;
        old["Throws"] = oldF;
        foreach (var bytes in new[] { both, JsonSerializer.SerializeToUtf8Bytes(old) })
        {
            var pair = BattleCheckpoint.ReadPair(bytes);
            Assert.Equal(BattleCheckpoint.WritePair(D(d).State,F(f).State),
                BattleCheckpoint.WritePair(D(pair.Dispatch).State,F(pair.Throws).State));
        }
        oldD["ImportedThrow"] = oldF["ImportedThrow"]!.DeepClone();
        Assert.Throws<JsonException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(oldD)));
        Assert.Throws<JsonException>(() => BattleCheckpoint.ReadPair(JsonSerializer.SerializeToUtf8Bytes(old)));
        Assert.Throws<JsonException>(() => BattleCheckpoint.WritePair(d,F(f).State));
        Assert.Throws<JsonException>(() => BattleCheckpoint.WritePair(f,d));
        oldD.AsObject().Remove("ImportedThrow");
        foreach (var fighter in oldD["Fighters"]!.AsArray()) fighter!["State"]!.AsObject().Remove("RootReversal");
        Assert.Throws<JsonException>(() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(oldD)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void K2ScalesNativeOnceBeforeLethalOrNonlethalClamp(int seat)
    {
        var pair = R19ImportedThrowTests.Load();
        var a = new FighterDefinition("issuer", [], [], outgoingDamageMultiplier:0.5m);
        var b = new FighterDefinition("receiver", [], [], incomingDamageMultiplier:0.5m);
        var roster = seat == 0 ? new FightRoster(a,b) : new FightRoster(b,a);
        var paid = RootLifePayment.Settle(1,30,-80,1f,roster,seat);
        Assert.Equal(20,paid.Damage);
        var contact = new RootThrowContact(1,2,1,seat,1-seat,0,0,30,0,0);
        var receiver = pair.Bank(1-seat) with { Defense=100 };
        var debit = new ThrowDebitOp(1,-80,false,0);
        Assert.Equal(20, ThrowPayment.Settle(contact,debit,receiver,roster).Applied);
        Assert.Equal(1, ThrowPayment.Settle(contact with { Before=10 },debit,receiver,roster).After);
        Assert.Equal(0, ThrowPayment.Settle(contact with { Before=10 },debit with { Kill=true },receiver,roster).After);
    }
}
