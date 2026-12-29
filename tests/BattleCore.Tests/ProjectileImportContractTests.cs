using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class ProjectileImportContractTests
{
    private const int RespondAt = 15;
    private const int Frames = 60;

    private static async Task<FighterDefinition> Import(bool useAttackBox = false, bool unitDamage = false,
        bool fixedBounds = false, bool timedPair = false, bool retry = false)
    {
        var temp = Directory.CreateTempSubdirectory("projectile-import-");
        try
        {
            return await CompileAndLoad(temp.FullName, useAttackBox, unitDamage, fixedBounds, timedPair, retry);
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    private static async Task<FighterDefinition> CompileAndLoad(string directory, bool useAttackBox, bool unitDamage,
        bool fixedBounds, bool timedPair, bool retry)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        string fixture = Path.Combine(root, "tests/fixtures/generic-import/interactions");
        string policyPath = Path.Combine(directory, "policy.json");
        string output = Path.Combine(directory, "generated");
        var policy = JsonNode.Parse(File.ReadAllText(Path.Combine(fixture, "policy.json")))!;
        var rules = policy["projectileInteractions"]!;
        if (useAttackBox) rules["projectiles"]![0]!["clashBoxSource"] = "attack";
        if (unitDamage) rules["responses"]![0]!.AsObject().Remove("reflectionDamageMultiplier");
        string source = Path.Combine(fixture, "sample.cns");
        string air = Path.Combine(fixture, "sample.air");
        if (fixedBounds || timedPair || retry)
        {
            // Let the shot clear both fighters vertically, so its entire lifetime is observable.
            string script = File.ReadAllText(source).ReplaceLineEndings("\n")
                .Replace("offset = 39,-60", "offset = 39,-150");
            if (fixedBounds)
            {
                script = script.Replace("edgebound = 40", "projedgebound = 40\nprojstagebound = 40");
                rules["projectiles"]![0]!["edgeBoundSource"] = "matchedFixedBounds";
            }
            if (timedPair)
            {
                int startWave = script.IndexOf("[State 200, wave]", StringComparison.Ordinal);
                int finish = script.IndexOf("[State 200, finish]", StringComparison.Ordinal);
                string wave = script[startWave..finish].Replace("projremovetime = 90", "projremovetime = 12");
                const string trigger = "trigger1 = animelem = 2";
                string first = wave.Replace(trigger,
                    "triggerall = time = 7\ntrigger1 = AnimElem = 3, = 1\ntrigger2 = AnimElemTime(3) = 1");
                string second = wave.Replace(trigger, "trigger1 = AnimElem = 3, 4").Replace("projid = 9", "projid = 10");
                script = script[..startWave] + first + second + script[finish..];
                var selected = rules["projectiles"]!.AsArray();
                var copy = selected[0]!.DeepClone();
                copy["projId"] = 10;
                selected.Add(copy);
            }
            if (retry)
            {
                script = script.Replace("type = Projectile\ntrigger1 = animelem = 2",
                    "type = Projectile\ntriggerall = NumProjID(9) = 0\ntrigger1 = AnimElem = 3, >= 1")
                    .Replace("projremovetime = 90", "projremovetime = 3");
                rules["projectiles"]![0]!["countSource"] = "ownerAtFrameStart";
                policy["projectileMaxAlive"] = 2;
            }
            source = Path.Combine(directory, "shot.cns");
            File.WriteAllText(source, script);
            var reviewed = JsonSerializer.SerializeToUtf8Bytes(new[] { script, File.ReadAllText(air).ReplaceLineEndings("\n") },
                new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            rules["reviewedSourceSha256"] = Convert.ToHexString(SHA256.HashData(reviewed)).ToLowerInvariant();
        }
        File.WriteAllText(policyPath, policy.ToJsonString());

        var (json, bindingJson) = await RunCompiler(root, source, air, policyPath, output);
        var fighter = FighterDataLoader.LoadDocument(json, "WaveProbe").Definition;
        Assert.True(FighterAuthoring.Load(json, "WaveProbe").Ok);
        var binding = SpriteBinding.Parse(bindingJson, "wave-probe");
        Assert.Equal(2, fighter.Moves.Count);
        var cast = Assert.Single(fighter.Moves, move => move.Projectiles.Count != 0);
        var respond = Assert.Single(fighter.Moves, move => move.Reversals.Count != 0);
        Assert.Equal(200, binding.Clips[binding.ResolveClip("idle", cast.MoveId, "Active")].Action);
        Assert.Equal(210, binding.Clips[binding.ResolveClip("idle", respond.MoveId, "Active")].Action);
        if (retry)
        {
            Assert.Equal(17, cast.TotalFrames);
            Assert.False(cast.RequiresNoActiveProjectiles);
        }
        else
            Assert.Equal(timedPair ? (7, 4, 6) : (5, 1, 11), (cast.StartupFrames, cast.ActiveFrames, cast.RecoveryFrames));
        Assert.Equal(timedPair ? new[] { 0, 3 } : new[] { 0 }, cast.Projectiles.Select(p => p.SpawnAtActiveFrame));
        Assert.Empty(respond.Attacks);
        var reversal = Assert.Single(respond.Reversals);
        Assert.Equal((1, 8, ProjectileResponse.Reflect), (reversal.FirstFrame, reversal.LastFrame, reversal.ProjectileResponse));
        Assert.Equal(unitDamage ? 1m : 1.5m, reversal.ReflectionDamageMultiplier);
        foreach (var wave in cast.Projectiles)
        {
            Assert.Equal(FixedPoint.FromInt(40), wave.EdgeBound);
            Assert.Equal(300, binding.Clips["projectile_" + wave.ProjectileTypeId].Action);
            Assert.Equal(2, wave.Interaction!.MaxReflections);
            if (retry)
            {
                Assert.Equal((3, 2), (wave.LifetimeFrames, wave.MaxAlive));
                var span = Assert.Single(wave.Timeline!.HitSpans);
                Assert.Equal((1, 2), (span.FirstFrame, span.LastFrame));
                continue;
            }
            Assert.Equal(timedPair ? 12 : 90, wave.LifetimeFrames);
            if (useAttackBox) continue;
            var spans = wave.Timeline!.HitSpans;
            Assert.Equal(2, spans.Count);
            Assert.Equal((1, 9, 10, timedPair ? 11 : 89), (spans[0].FirstFrame, spans[0].LastFrame, spans[1].FirstFrame, spans[1].LastFrame));
            Assert.All(spans, s => Assert.Equal(new FixedRect(-14, 14, -14, 14), s.LocalHitbox));
            Assert.Equal(new FixedRect(-8, 16, -8, 8), spans[0].ClashHitbox ?? wave.Interaction.ClashHitbox);
            Assert.Equal(new FixedRect(-8, 36, -8, 8), spans[1].ClashHitbox ?? wave.Interaction.ClashHitbox);
        }
        return fighter;
    }

    internal static async Task<(string Fighter, string Binding)> RunCompiler(
        string root, string source, string air, string policyPath, string output)
    {
        var start = new ProcessStartInfo("python")
        {
            WorkingDirectory = Path.Combine(root, "tools/MugenImporter"),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            ArgumentList =
            {
                "-B", "-m", "mugen_importer.combat", "--source", source,
                "--air", air, "--policy", policyPath,
                "--fighter-id", "WaveProbe", "--visual-id", "wave-probe", "--output", output
            }
        };
        using var cli = Process.Start(start)!;
        var stdout = cli.StandardOutput.ReadToEndAsync();
        var stderr = cli.StandardError.ReadToEndAsync();
        await cli.WaitForExitAsync();
        Assert.True(cli.ExitCode == 0, (await stdout) + (await stderr));

        string Read(string file) => File.ReadAllText(Path.Combine(output, file));
        var report = JsonNode.Parse(Read("import-report.json"))!;
        Assert.True(report["gaps"]!.AsArray().Count == 0, report["gaps"]!.ToJsonString());
        Assert.Empty(report["unroutedStates"]!.AsArray());
        return (Read("fighter.json"), Read("binding.json"));
    }

    private static FrameInput Input(int frame, int caster)
    {
        var cast = frame == 0 ? LightKick : None;
        var response = frame == RespondAt ? HeavyPunch : None;
        return caster == 0 ? new(frame, cast, response) : new(frame, response, cast);
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, false, false)]
    [InlineData(0, false, true)]
    [InlineData(0, true, false)]
    public async Task ImportedBoxesDetermineWhetherTheResponseCanReachTheWave(int caster, bool useAttackBox, bool unitDamage)
    {
        var fighter = await Import(useAttackBox, unitDamage);
        var roster = new FightRoster(fighter, fighter, usePlayerRecoveryRules: true);
        var match = new MatchSession(new MatchRules(), (_, _) => roster);
        match.StartMatch();
        var initial = BattleCheckpoint.Write(match.CurrentBattleState!);
        var live = new List<BattleStepResult>();
        for (int frame = 0; frame < Frames; frame++)
        {
            var input = Input(frame, caster);
            match.RoundInputBuffer.Sample(input.Player1, input.Player2);
            match.StepExact(1, match.RoundInputBuffer);
            live.Add(match.CurrentRound!.LastCommittedStep!);
        }
        Assert.True(match.IsFrameSyncIntact);
        int defender = 1 - caster;
        int owner = useAttackBox ? caster : defender;
        int damage = useAttackBox || unitDamage ? 40 : 60;
        var events = live.SelectMany(step => step.Events).ToArray();
        var hit = Assert.Single(events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal((owner, 1 - owner, damage), (hit.SourceFighterId, hit.TargetFighterId, hit.Amount));
        var impact = live[hit.Frame].State;
        Assert.Equal(0, impact.Fighter(owner).HitstopRemainingFrames);
        Assert.Equal(3, impact.Fighter(1 - owner).HitstopRemainingFrames);
        Assert.True(Assert.Single(impact.Projectiles).HasContact);
        Assert.Empty(live[hit.Frame + 1].State.Projectiles);
        var final = live[^1].State;
        Assert.Equal(1000, final.Fighter(owner).Health);
        Assert.Equal(1000 - damage, final.Fighter(1 - owner).Health);
        Assert.Equal(useAttackBox ? 50 : 32, final.Fighter(caster).Power);
        Assert.Equal(useAttackBox ? 12 : 30, final.Fighter(defender).Power);
        Assert.Empty(final.Projectiles);
        if (useAttackBox)
        {
            // Clsn1 reaches the response area only after the active window closes.
            Assert.DoesNotContain(events, e => e.Type == BattleEventType.ProjectileReflected);
            return;
        }

        var reflect = Assert.Single(events, e => e.Type == BattleEventType.ProjectileReflected);
        Assert.Equal((defender, caster, 0), (reflect.SourceFighterId, reflect.TargetFighterId, reflect.Amount));
        var returned = live[reflect.Frame].State;
        Assert.Equal((20, 0), (returned.Fighter(caster).Power, returned.Fighter(defender).Power));
        var shot = Assert.Single(returned.Projectiles);
        Assert.Equal((defender, caster, 1), (shot.OwnerFighterId, shot.DefinitionOwner, shot.ReflectionCount));
        Assert.Equal(FixedPoint.FromInt(caster == 0 ? -6 : 6), shot.VelocityX);
        Assert.Equal(defender == 0 ? Facing.Right : Facing.Left, shot.SpawnFacing);
        Assert.Equal(unitDamage ? (int?)null : 1_500_000, shot.ReflectionDamageUnits);
        if (!unitDamage)
            ReplayCorrectedAndRestored(roster, live, returned, caster);

        match.RestartMatch();
        match.StepExact(returned.Frame, frame => Input(frame, caster));
        Assert.Equal(BattleCheckpoint.Write(returned), BattleCheckpoint.Write(match.CurrentBattleState!));
        match.RestartMatch();
        Assert.Empty(match.RoundInputBuffer.History);
        Assert.Equal(initial, BattleCheckpoint.Write(match.CurrentBattleState!));
    }

    private static void ReplayCorrectedAndRestored(FightRoster roster, List<BattleStepResult> live,
        BattleState returned, int caster)
    {
        var before = BattleCheckpoint.Write(live[RespondAt - 1].State);
        var prediction = BattleCheckpoint.Read(before);
        var sim = new BattleSimulation(roster);
        while (prediction.Frame < Frames)
            prediction = sim.Step(prediction, FrameInput.Empty(prediction.Frame)).State;
        Assert.Equal((1000, 960), (prediction.Fighter(caster).Health, prediction.Fighter(1 - caster).Health));
        Assert.Equal((50, 12), (prediction.Fighter(caster).Power, prediction.Fighter(1 - caster).Power));

        ReplaySuffix(roster, live, before);
        ReplaySuffix(roster, live, BattleCheckpoint.Write(returned));
        ReplaySuffix(roster, live, BattleCheckpoint.WriteHistorical(returned));
    }

    private static void ReplaySuffix(FightRoster roster, IReadOnlyList<BattleStepResult> live, byte[] bytes)
    {
        var state = BattleCheckpoint.Read(bytes);
        Assert.Equal(BattleCheckpoint.Write(live[state.Frame - 1].State), BattleCheckpoint.Write(state));
        var replay = new BattleSimulation(roster);
        while (state.Frame < live.Count)
        {
            var expected = live[state.Frame];
            var actual = replay.Step(state, expected.Input);
            Assert.Equal(expected.Events, actual.Events);
            Assert.Equal(expected.EventAnchors, actual.EventAnchors);
            Assert.Equal(expected.Contacts, actual.Contacts);
            Assert.Equal(expected.ContactBoxes, actual.ContactBoxes);
            Assert.Equal(BattleCheckpoint.Write(expected.State), BattleCheckpoint.Write(actual.State));
            state = actual.State;
        }
    }

    private static BattleState PauseAfterLaunch(BattleState state, int caster, int freeze, bool ownerOnly)
    {
        var fighters = state.Fighters.ToArray();
        if (ownerOnly)
            fighters[caster] = fighters[caster] with { HitstopRemainingFrames = freeze };
        return new BattleState(state.Frame, fighters, state.StateVersion, state.Round, state.Projectiles,
            state.NextProjectileId, superPause: ownerOnly ? default : new SuperPauseState(1 - caster, freeze, 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task CountedRetryReadsFrameStartAndWaitsForAnUnfrozenOwner(int caster)
    {
        var fighter = await Import(retry: true);
        var roster = new FightRoster(fighter, fighter);
        int direction = caster == 0 ? 1 : -1;
        // A three-tick shot still counts on its retirement tick. Personal hitstop
        // leaves the shot moving, so the first free trial follows the thaw at 12.
        foreach (var (freeze, ownerOnly, births) in new[]
        {
            (0, false, new[] { 7, 11, 15 }),
            (4, true,  new[] { 7, 12, 16, 20 }),
            (4, false, new[] { 7, 15, 19 })
        })
        {
            var sim = new BattleSimulation(roster);
            var state = new BattleState(0, [FighterState.Create(0, 1000, -48, Facing.Right),
                FighterState.Create(1, 1000, 48, Facing.Left)], BattleState.CurrentStateVersion);
            var live = new List<BattleStepResult>();
            for (int frame = 0; frame <= 20 + freeze; frame++)
            {
                if (freeze > 0 && frame == 8)
                    state = PauseAfterLaunch(state, caster, freeze, ownerOnly);
                var step = sim.Step(state, frame == 0 ? Input(0, caster) : FrameInput.Empty(frame));
                live.Add(step);
                state = step.State;
                int started = births.Count(b => b <= frame);
                int moveTick = frame - Math.Clamp(frame - 7, 0, freeze);
                var actor = state.Fighter(caster);
                Assert.Equal(moveTick < 17, actor.IsInMove);
                Assert.Equal(moveTick is >= 7 and < 17 ? 1 : 0, actor.ProjectileSpawnMask);
                Assert.Equal(1 + started, state.NextProjectileId);
                Assert.Equal((20, 0), (actor.Power, state.Fighter(1 - caster).Power));
                Assert.All(state.Fighters, f => Assert.Equal(1000, f.Health));
                Assert.Empty(step.ContactBoxes);

                int age = started == 0 ? -1 : frame - births[started - 1];
                if (started == 1 && !ownerOnly)
                    age = moveTick - 7;
                if (age is < 0 or >= 3)
                {
                    Assert.Empty(state.Projectiles);
                    continue;
                }
                var wave = Assert.Single(state.Projectiles);
                Assert.Equal((started, caster, "WaveProbeProjectile9", 3 - age),
                    (wave.ProjectileId, wave.OwnerFighterId, wave.TypeId, wave.RemainingLifetime));
                Assert.Equal(FixedPoint.FromInt(direction * (-3 + 6 * age)), wave.PositionX);
                Assert.False(wave.HasContact);
            }

            // The empty tick immediately before the second shot retains the
            // registration bit. Restoring it must still permit the next trial.
            foreach (int frame in new[] { 8, births[1] - 1, births[^1] - 1, 16 + freeze })
            {
                ReplaySuffix(roster, live, BattleCheckpoint.Write(live[frame].State));
                ReplaySuffix(roster, live, BattleCheckpoint.WriteHistorical(live[frame].State));
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task TimedPairFiresOncePerControllerAndExpiresOnEntityTicks(int caster)
    {
        var fighter = await Import(timedPair: true);
        var roster = new FightRoster(fighter, fighter);
        int direction = caster == 0 ? 1 : -1;
        foreach (var (freeze, ownerOnly) in new[] { (0, false), (2, false), (2, true) })
        {
            var sim = new BattleSimulation(roster);
            var state = new BattleState(0, [FighterState.Create(0, 1000, -48, Facing.Right),
                FighterState.Create(1, 1000, 48, Facing.Left)], BattleState.CurrentStateVersion);
            var live = new List<BattleStepResult>();
            for (int frame = 0; frame <= 22 + freeze; frame++)
            {
                // Pause immediately after the first launch, while its slot is still active.
                if (freeze > 0 && frame == 8)
                    state = PauseAfterLaunch(state, caster, freeze, ownerOnly);
                var step = sim.Step(state, frame == 0 ? Input(0, caster) : FrameInput.Empty(frame));
                live.Add(step);
                state = step.State;
                int tick = frame - Math.Clamp(frame - 7, 0, freeze);
                int emitted = tick < 7 ? 0 : tick < 10 ? 1 : 2;
                Assert.Equal(1 + emitted, state.NextProjectileId);
                Assert.Equal(tick < 17 ? (1 << emitted) - 1 : 0, state.Fighter(caster).ProjectileSpawnMask);
                Assert.Equal((20, 0), (state.Fighter(caster).Power, state.Fighter(1 - caster).Power));
                Assert.All(state.Fighters, f => Assert.Equal(1000, f.Health));
                Assert.Empty(step.ContactBoxes);
                int alive = 0;
                foreach (var (id, birth) in new[] { (1, 7), (2, 10) })
                {
                    // An existing projectile advances through its caster's personal
                    // hitstop. The second launch still waits for the move clock.
                    int age = (ownerOnly && id == 1 ? frame : tick) - birth;
                    if (age is < 0 or >= 12) continue;
                    alive++;
                    var shot = Assert.Single(state.Projectiles, p => p.ProjectileId == id);
                    Assert.Equal(("WaveProbeProjectile" + (8 + id), caster, 12 - age),
                        (shot.TypeId, shot.OwnerFighterId, shot.RemainingLifetime));
                    Assert.Equal(FixedPoint.FromInt(direction * (-3 + 6 * age)), shot.PositionX);
                    Assert.Equal(FixedPoint.FromInt(150), shot.PositionY);
                    Assert.False(shot.HasContact);
                }
                Assert.Equal(alive, state.Projectiles.Count);
            }

            // Replay from the first flight (inside SuperPause in the frozen case)
            // and each wave's last living tick with both checkpoint encodings.
            foreach (int frame in new[] { 8, ownerOnly ? 18 : 18 + freeze, 21 + freeze })
            {
                ReplaySuffix(roster, live, BattleCheckpoint.Write(live[frame].State));
                ReplaySuffix(roster, live, BattleCheckpoint.WriteHistorical(live[frame].State));
            }
        }
    }

    [Fact]
    public async Task MatchedFixedBoundsRemoveOnlyAfterCrossingOnEitherSeat()
    {
        var fighter = await Import(fixedBounds: true);
        var roster = new FightRoster(fighter, fighter);
        var stage = new StageDefinition(-160, 160, 0, 30);
        foreach (int caster in new[] { 0, 1 })
        {
            var sim = new BattleSimulation(roster, stage);
            var state = new BattleState(0, [FighterState.Create(0, 1000, -61, Facing.Right),
                FighterState.Create(1, 1000, 61, Facing.Left)], BattleState.CurrentStateVersion);
            int sign = caster == 0 ? 1 : -1;
            state = sim.Step(state, Input(0, caster)).State;
            BattleState Advance(BattleState before) => sim.Step(before, FrameInput.Empty(before.Frame)).State;
            while (state.Frame < 50 && !state.Projectiles.Any(p => p.PositionX == FixedPoint.FromInt(sign * 200)))
                state = Advance(state);
            Assert.Equal(FixedPoint.FromInt(sign * 200), Assert.Single(state.Projectiles).PositionX);
            var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            var crossed = Advance(state);
            Assert.Equal(FixedPoint.FromInt(sign * 206), Assert.Single(crossed.Projectiles).PositionX);
            var gone = Advance(crossed);
            Assert.Empty(gone.Projectiles);
            Assert.Equal(BattleCheckpoint.Write(gone), BattleCheckpoint.Write(Advance(Advance(restored))));
            Assert.All(gone.Fighters, f => Assert.Equal(1000, f.Health));
        }
    }

    [Fact]
    public async Task ImportedTimelineDetectsCrossingBetweenDisjointEndpoints()
    {
        var fighter = await Import();
        var roster = new FightRoster(fighter, fighter);
        var match = new MatchSession(new MatchRules(), (_, _) => roster);
        match.StartMatch();
        match.StepExact(7, frame => frame == 0 ? new FrameInput(0, LightKick, LightKick) : FrameInput.Empty(frame));
        var live = match.CurrentBattleState!;
        Assert.Equal(2, live.Projectiles.Count);
        // Keep the imported definitions, clocks and identities. Cross from ±17 to ∓15
        // in one tick so neither endpoint alone has positive-area overlap.
        var fast = live.Projectiles.Select(p => p with
        {
            PositionX = p.OwnerFighterId == 0 ? -17 : 17,
            VelocityX = p.OwnerFighterId == 0 ? 32 : -32
        }).ToArray();
        var state = new BattleState(live.Frame, live.Fighters, BattleState.CurrentStateVersion,
            projectiles: fast, nextProjectileId: live.NextProjectileId);
        var step = new BattleSimulation(roster).Step(state, FrameInput.Empty(state.Frame));
        Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileClash);
        Assert.Empty(step.State.Projectiles);
        Assert.Empty(step.ContactBoxes);
        Assert.All(step.State.Fighters, f => Assert.Equal((1000, 20), (f.Health, f.Power)));
    }
}
