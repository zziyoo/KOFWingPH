using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>Opt-in, real ZIP output only. No generated root move or installation shortcut.</summary>
public sealed class Q7BirthTests
{
    static readonly string Work = Environment.GetEnvironmentVariable("Q7_EVIDENCE")
        ?? throw new InvalidOperationException("Q7_EVIDENCE must contain verified private output.");
    static string Input(int slot, string file) => File.ReadAllText(Path.Combine(Work, slot.ToString(), file));
    static (SourceObjectPlan Plan, FightRoster Roster) Load(int slot, int seat, string? source = null)
    {
        var fighter = FighterDataLoader.Load(Input(slot, "fighter.json"));
        Assert.Empty(fighter.Commands);
        Assert.Empty(fighter.Moves);
        var isolated = new SourceObjectPlanDocument(fighter, source ?? Input(slot, "unlinked.json"), "Q7 generated body");
        var roster = new FightRoster(fighter, fighter);
        var plan = SourceObjectPlanLoader.Load(seat == 0 ? isolated : null, seat == 1 ? isolated : null)!;
        return (plan.ForRoster(roster), roster);
    }

    [Fact]
    public void ActualProgramsMustParseYetFailAnUnresolvedCreatorLink()
    {
        foreach (var slot in new[] { 1, 2, 4, 12 })
        foreach (var seat in new[] { 0, 1 })
        {
            var (plan, roster) = Load(slot, seat);
            var error = Assert.Throws<ArgumentException>(() => new BattleSimulation(roster, sourceObjects: plan));
            Assert.Contains("Unresolved root move", error.Message);
        }
    }

    [Fact]
    public void RejectInvalidOrUnboundSelection()
    {
        var changes = new Action<JsonNode>[] {
            r => r.AsObject().Remove("birthClock"),
            r => r["birthClock"]!["durations"]![0] = 0,
            r => r["birthClock"]!["durations"]![0] = -1,
            r => r["birthClock"]!["durations"]![0] = 3601,
            r => r["birthClock"]!["x"] = 1000001,
            r => r["birthClock"]!["state"] = -1,
            r => r["birthClock"]!["ignoreHitPause"] = 1,
            r => r["birthPalette"]!["slot"] = 0,
            r => r["birthPalette"]!["slot"] = 13,
            r => r["birthPalette"]!["slot"] = true,
            r => r["birthPalette"]!["slot"] = "4",
            r => r["birthPalette"]!["slot"] = 1, // same ACT, inconsistent seat
            r => r["birthPalette"]!["actSha256"] = new string('f', 64),
            r => r["birthPalette"]!["sffSha256"] = new string('z', 64),
            r => r["birthPalette"]!["remap"] = true,
            r => r["paletteOwnership"] = "shared",
            r => r.AsObject().Remove("paletteOwnership"),
            r => r.AsObject().Remove("birthPalette"),
            r => r["space"]!["x"] = 1,
            r => r["pauseClock"]!["pauseMoveTime"] = 1,
        };
        foreach (var mutation in changes)
        {
            var root = JsonNode.Parse(Input(4, "unlinked.json"))!;
            mutation(root["spawnRules"]![0]!);
            Assert.Throws<ArgumentException>(() => Load(4, 0, root.ToJsonString()));
        }
    }

    // The external boundary is a selected stationary root branch. No event,
    // target state, offset, birth frame or post-birth pose is supplied here.
    static (BattleState Start, SourceActionCreation Trigger) Start(JsonElement stream, SourceObjectPlan plan, int seat)
    {
        int owner = stream.GetProperty("owner").GetInt32();
        int animation = stream.GetProperty("animation").GetInt32();
        var root = stream.GetProperty("root");
        var fighters = BattleState.CreateDefault().Fighters.ToArray();
        fighters[seat] = fighters[seat] with { PositionX = root[0].GetInt32(), PositionY = root[1].GetInt32(),
            Facing = (Facing)root[2].GetInt32() };
        var start = new BattleState(0, fighters, BattleState.CurrentStateVersion);
        SourceActionCreation[] Events(int tick, bool frozen, bool fired, int anim) =>
            plan.ProjectSelectedBirths(seat, fighters[seat], owner, anim, tick, frozen, fired).ToArray();
        var creation = Assert.Single(Enumerable.Range(0, 412).SelectMany(t =>
            Events(t, false, false, animation)));
        var call = creation.Invocation!.Value;
        Assert.Equal(owner == 181 ? 32 : 50, call.Tick);
        Assert.Equal(creation, Assert.Single(Events(call.Tick, true, false, animation))); // ignorehitpause
        Assert.Empty(Events(call.Tick, false, true, animation)); // persistent = 0
        Assert.Empty(Events(call.Tick, false, false, animation + 1));
        Assert.Empty(plan.ProjectSelectedBirths(1 - seat, fighters[1-seat], owner, animation, call.Tick, false, false));
        return (start, creation);
    }

    static BattleState Step(SourceObjectPlan plan, StageDefinition stage, BattleState s, SourceActionCreation birth)
    {
        var objects = plan.Advance(s, s.Fighters, new FrameInput(s.Frame, 0, 0),
            stage: stage, actionCreations: s.Frame == 0 ? [birth] : []);
        return new BattleState(s.Frame + 1, s.Fighters, objects.SnapshotVersion, sourceObjects: objects);
    }

    static uint Clean(uint value) => value == 0x80000000u ? 0 : value;

    [Fact]
    public void NoBirthForTheObservedThirdBranch()
    {
        using var input = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Work, "negative.json")));
        var witness = input.RootElement;
        var (plan, _) = Load(witness.GetProperty("slot").GetInt32(), 1);
        var fighter = BattleState.CreateDefault().Fighters[1];
        for (int t = 0; t < witness.GetProperty("ticks").GetInt32(); t++)
            Assert.Empty(plan.ProjectSelectedBirths(1, fighter, witness.GetProperty("owner").GetInt32(),
                witness.GetProperty("animation").GetInt32(), t, false, false));
    }

    [Fact]
    public void EveryFrameMatchesBothAuthoredBodiesAndRestoresWithoutNativePlayback()
    {
        var stage = StageDefinition.CreateDefault();
        using var streams = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Work, "streams.json")));
        var receipts = new List<object>();
        int compared = 0, replayed = 0;
        foreach (var stream in streams.RootElement.EnumerateArray())
        {
            string name = stream.GetProperty("case").GetString()!;
            int slot = stream.GetProperty("slot").GetInt32(), seat = stream.GetProperty("seat").GetInt32();
            var (plan, _) = Load(slot, seat);
            var (wrong, _) = Load(slot == 4 ? 1 : 4, seat);
            var (state, trigger) = Start(stream, plan, seat);
            var call = trigger.Invocation!.Value;
            foreach (var bad in new[] { call with { Tick = call.Tick - 1 }, call with { Tick = call.Tick + 1 },
                                        call with { X = call.X + 1 }, call with { Facing = -1 } })
                Assert.Throws<ArgumentException>(() => Step(plan, stage, state, trigger with { Invocation = bad }));
            Assert.Throws<ArgumentException>(() => Step(plan, stage, state, trigger with { Invocation = null }));
            var images = new List<byte[]> { BattleCheckpoint.Write(state) };
            var frames = new List<(SourceObjectPose Pose, SourceObjectFloatMotion Motion)>();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            int ticks = stream.GetProperty("ticks").GetInt32();
            for (int i = 0; i < ticks; i++)
            {
                state = Step(plan, stage, state, trigger);
                var image = BattleCheckpoint.Write(state);
                var restored = BattleCheckpoint.Read(image);
                Assert.Equal(image, BattleCheckpoint.Write(restored));
                var item = Assert.Single(restored.SourceObjects!.Instances);
                var pose = Assert.Single(plan.VisualPoses(restored));
                Assert.Equal(slot, pose.BirthPalette!.Slot);
                Assert.Equal(seat, pose.OwnerSeat);
                Assert.Equal(trigger.Creator.Facing, pose.Facing);
                Assert.Equal(item.StateTicks - 1, pose.AnimationTick);
                Assert.Equal(180, item.SourceId);
                Assert.Null(item.Input);
                Assert.Null(item.Combat);
                Assert.Equal(item.Space, item.FloatMotion!.Value.Project());
                frames.Add((pose, item.FloatMotion.Value));
                images.Add(image);
                hash.AppendData(image);
            }
            int landing = frames.FindIndex(f => f.Pose.SourceState == 187);
            Assert.True(landing > 5);
            foreach (int cut in new[] { 0, 1, 5, landing, landing + 2 })
            {
                var restored = BattleCheckpoint.Read(images[cut]);
                if (cut > 0)
                    Assert.Contains("fingerprint", Assert.Throws<ArgumentException>(() => wrong.VisualPoses(restored)).Message);
                for (int i = cut; i < frames.Count; i++)
                {
                    restored = Step(plan, stage, restored, trigger);
                    Assert.Equal(images[i + 1], BattleCheckpoint.Write(restored));
                    replayed++;
                }
            }
            // Open the distinct native trace only after autonomous execution and replay.
            var expected = JsonSerializer.Deserialize<uint[][]>(File.ReadAllBytes(Path.Combine(Work, name + ".expected.json")))!;
            Assert.Equal(frames.Count, expected.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                var (pose, motion) = frames[i];
                var e = expected[i];
                uint[] got = [(uint)pose.SourceState, (uint)(pose.AnimationTick + 1), (uint)pose.Animation,
                    Clean(motion.X), Clean(motion.Y), Clean(motion.VelocityX), Clean(motion.VelocityY)];
                uint[] want = [..e.Take(3), ..e.Skip(5)];
                Assert.True(got.SequenceEqual(want), $"{name} frame {i + 1}: {string.Join(',', got)} vs {string.Join(',', want)}");
                compared++;
            }
            using var file = new BinaryWriter(File.Create(Path.Combine(Work, name + ".checkpoints")));
            foreach (var image in images.Skip(1)) { file.Write(image.Length); file.Write(image); }
            receipts.Add(new { name, seat, slot, ticks, landing = landing + 1,
                checkpointDigest = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant() });
        }
        Assert.Equal(4072, compared);
        Assert.Equal(11, receipts.Count);
        File.WriteAllText(Path.Combine(Work, "core.json"), JsonSerializer.Serialize(new {
            compared, replayed, streams = receipts, restores = 5 * receipts.Count, mismatchesRejected = 4 * receipts.Count
        }));
    }
}
