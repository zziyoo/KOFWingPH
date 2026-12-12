using System.IO;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// MVP-E5-r8：超必杀取消最终合同（仅普通拳脚/特殊技）、HitStop 输入年龄、
/// 生成器输出完整性。正式配置缺失时测试直接失败，不回退到旧构建。
/// </summary>
public sealed class E5R8CancelContractTests
{
    private const string Light = "Light";
    private const string Super = "Super";

    private static string Profile(string folder, string file) => Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..",
        "data", "characters", folder, file));

    private static FighterDefinition Load(string folder, string file)
    {
        string path = Profile(folder, file);
        Assert.True(File.Exists(path), $"missing formal profile: {path}");
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static IEnumerable<FighterDefinition> Profiles()
    {
        yield return Load("terry98-mvp-d-default", "default.fighter.json");
        yield return Load("terry98-mvp-d-mode2", "mode2.fighter.json");
    }

    private static bool IsSuper(MoveDefinition move) =>
        move.PowerCost > 0 || move.PowerCostInMaxMode is not null ||
        move.MaxMode is not null || move.RequiresMaxMode;

    private static readonly string[] SpecialSources =
    {
        "TerryPowerWave1000", "TerryPowerWave1050",
        "TerryRisingTackle1200", "TerryRisingTackle1210",
    };

    private static readonly string[] AllowedSources =
    {
        "TerryStandLightPunch205", "TerryStandLightPunch200", "TerryCrouchLightPunch400",
        "TerryStandHeavyPunch215", "TerryStandHeavyPunch210", "TerryCrouchHeavyPunch410",
        "TerryStandLightKick235", "TerryStandLightKick230", "TerryCrouchLightKick430",
        "TerryStandHeavyKick245", "TerryStandHeavyKick240", "TerryCrouchHeavyKick440",
        "TerryBackKnuckle300", "TerryRisingUpper310", "TerryGroundBlowback250",
    };

    private static HashSet<string> SuperTargets(FighterDefinition fighter) =>
        fighter.Moves.Where(move => IsSuper(move))
            .Select(move => move.MoveId)
            .Where(id => id != "TerryMaxActivate750" && id != "TerryMaxBusterWolf3255")
            .ToHashSet();

    [Fact]
    public void FormalProfiles_OnlyNormalsAndSpecialsCancelSupers()
    {
        foreach (FighterDefinition fighter in Profiles())
        {
            var superIds = SuperTargets(fighter);
            foreach (MoveDefinition move in fighter.Moves)
            {
                foreach (CancelDefinition cancel in move.Cancels)
                {
                    if (!superIds.Contains(cancel.TargetMoveId))
                        continue;
                    Assert.True(AllowedSources.Contains(move.MoveId),
                        $"{fighter.FighterId}: {move.MoveId} 不允许取消超必杀 {cancel.TargetMoveId}");
                }
            }
        }
    }

    [Fact]
    public void FormalProfiles_OrdinarySpecialsHaveNoSuperCancels()
    {
        foreach (FighterDefinition fighter in Profiles())
        {
            var superIds = SuperTargets(fighter);
            foreach (string sourceId in SpecialSources)
            {
                MoveDefinition? source = fighter.FindMoveById(sourceId);
                if (source is null)
                    continue;
                Assert.DoesNotContain(source.Cancels, cancel => superIds.Contains(cancel.TargetMoveId));
            }
        }
    }

    [Fact]
    public void FormalProfiles_AllowedSourcesUseCanonicalConfirmedRules()
    {
        foreach (FighterDefinition fighter in Profiles())
        {
            var superIds = SuperTargets(fighter);
            foreach (string sourceId in AllowedSources)
            {
                MoveDefinition? source = fighter.FindMoveById(sourceId);
                if (source is null)
                    continue;
                var rules = source.Cancels.Where(cancel => superIds.Contains(cancel.TargetMoveId)).ToArray();
                Assert.Equal(superIds.Count, rules.Length);
                Assert.All(rules, rule =>
                {
                    Assert.True(rule.RequiresHitConfirm);
                    Assert.True(rule.RequiresBlockConfirm);
                    Assert.False(rule.AllowWhiff);
                    Assert.Equal(24, rule.MaximumInputAge);
                    Assert.Equal(1, rule.WindowFirstFrame);
                    Assert.Equal(source.StartupFrames + source.ActiveFrames + source.RecoveryFrames - 1,
                        rule.WindowLastFrame);
                });
            }
        }
    }

    [Fact]
    public void FormalProfiles_AliasesAndAbcShortcutUseCompleteConfiguration()
    {
        foreach (FighterDefinition fighter in Profiles())
        {
            foreach (string single in new[]
                     {
                         "HighAngleGeyserB", "HighAngleGeyserD",
                         "BusterWolfA", "BusterWolfC",
                     })
            {
                CommandDefinition command = Assert.Single(fighter.Commands, c => c.CommandId == single);
                Assert.NotNull(command.BufferPolicy);
                Assert.Equal(48, command.MaxSequenceFrames);
                Assert.Equal(8, command.ButtonToleranceFrames);
                Assert.Equal(8, command.TransitionGapFrames);
                Assert.Equal(12, command.NeutralGapFrames);
                Assert.True(command.ExactButtons);
            }

            // R9：AC/BD 原始组合必须精确匹配，避免 A/B 单键被超集抢走。
            foreach (string chord in new[] { "MaxPowerGeyser", "MaxHighAngleGeyser", "MaxBusterWolf" })
            {
                CommandDefinition command = Assert.Single(fighter.Commands, c => c.CommandId == chord);
                Assert.True(command.ExactButtons, $"{chord} must use exact chord buttons");
            }

            CommandDefinition activate = Assert.Single(fighter.Commands, c => c.CommandId == "MaxActivate");
            Assert.Equal(0, activate.ChordWindowFrames);
            Assert.Equal(4, activate.RollingChordFrames);
        }
    }

    [Fact]
    public void FormalProfiles_ShortcutAndNormalRecognitionLatency()
    {
        foreach (FighterDefinition fighter in Profiles())
        {
            RecognitionState state = RecognitionState.Empty.Advance(
                InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch,
                Facing.Right, 0, 0, fighter.Commands, useCommandPriority: fighter.UseCommandPriority);
            Assert.Contains(state.Buffer, entry =>
                entry.Match.CommandId == "MaxActivate" && entry.Match.RecognizedFrame == 0);

            // 普通拳脚仍保留 2 帧让路窗口（给 A→B→C 滚动 ABC 留第三键），
            // 这是本轮明确的响应性/组合识别取舍；不是输入系统额外延迟。
            state = RecognitionState.Empty.Advance(InputBits.LightPunch, Facing.Right, 0, 0,
                fighter.Commands, useCommandPriority: fighter.UseCommandPriority);
            state = state.Advance(InputBits.None, Facing.Right, 1, 0, fighter.Commands,
                useCommandPriority: fighter.UseCommandPriority);
            Assert.DoesNotContain(state.Buffer, entry => entry.Match.CommandId == "5A");
            state = state.Advance(InputBits.None, Facing.Right, 2, 0, fighter.Commands,
                useCommandPriority: fighter.UseCommandPriority);
            Assert.Contains(state.Buffer, entry =>
                entry.Match.CommandId == "5A" && entry.Match.RecognizedFrame == 2);
        }
    }

    private static FighterDefinition ChordFighter(bool reverse)
    {
        var commands = new List<CommandDefinition>
        {
            new("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch, priority: 1,
                bufferLifetimeFrames: 2, exactButtons: true, chordWindowFrames: 2),
            new("5B", Array.Empty<CommandDirection>(), InputBits.LightKick, priority: 1,
                bufferLifetimeFrames: 2, exactButtons: true, chordWindowFrames: 2),
            new("5C", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 1,
                bufferLifetimeFrames: 2, exactButtons: true, chordWindowFrames: 2),
            new("DodgeNeutral", Array.Empty<CommandDirection>(),
                InputBits.LightPunch | InputBits.LightKick, priority: 10,
                bufferLifetimeFrames: 2, exactButtons: true, matchHeldChord: true, chordWindowFrames: 4),
            new("MaxActivate", Array.Empty<CommandDirection>(),
                InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch, priority: 30,
                bufferLifetimeFrames: 2, exactButtons: true, matchHeldChord: true,
                chordWindowFrames: 0, rollingChordFrames: 4),
        };
        if (reverse)
            commands.Reverse();
        return new FighterDefinition("Chord",
            commands,
            new[]
            {
                new MoveDefinition("Jab", "5A", 1, 2, 2),
                new MoveDefinition("Kick", "5B", 1, 2, 2),
                new MoveDefinition("Punch", "5C", 1, 2, 2),
                new MoveDefinition("Dodge", "DodgeNeutral", 1, 2, 2),
                new MoveDefinition("Burst", "MaxActivate", 1, 2, 2),
            },
            MovementDefinition.CreateDefault(),
            useCommandPriority: true);
    }

    [Fact]
    public void CandidateOrderDoesNotChangeChordSelection()
    {
        InputBits all = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch;
        RecognitionState forward = RecognitionState.Empty.Advance(all, Facing.Right, 0, 0,
            ChordFighter(false).Commands, useCommandPriority: true);
        RecognitionState reversed = RecognitionState.Empty.Advance(all, Facing.Right, 0, 0,
            ChordFighter(true).Commands, useCommandPriority: true);

        string[] Ids(RecognitionState state) => state.Buffer
            .Select(entry => $"{entry.Match.CommandId}@{entry.Match.RecognizedFrame}@{entry.Match.ButtonFrame}")
            .OrderBy(text => text, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(Ids(forward), Ids(reversed));
        Assert.Contains(forward.Buffer, entry => entry.Match.CommandId == "MaxActivate");
        Assert.DoesNotContain(forward.Buffer, entry => entry.Match.CommandId is "DodgeNeutral" or "5A" or "5B");
    }

    [Fact]
    public void AbSubsetWaitsForTheAbcRollingWindow()
    {
        FighterDefinition fighter = ChordFighter(false);
        InputBits ab = InputBits.LightPunch | InputBits.LightKick;
        RecognitionState state = RecognitionState.Empty.Advance(ab, Facing.Right, 0, 0,
            fighter.Commands, useCommandPriority: true);
        for (int frame = 1; frame < 4; frame++)
            state = state.Advance(ab, Facing.Right, frame, 0, fighter.Commands, useCommandPriority: true);
        Assert.DoesNotContain(state.Buffer, entry => entry.Match.CommandId == "DodgeNeutral");
        state = state.Advance(ab, Facing.Right, 4, 0, fighter.Commands, useCommandPriority: true);
        Assert.Contains(state.Buffer, entry => entry.Match.CommandId == "DodgeNeutral");
    }

    [Fact]
    public void FormalProfile_NormalCancelsSuperButOrdinarySpecialCannot()
    {
        FighterDefinition fighter = Load("terry98-mvp-d-default", "default.fighter.json");
        RecognitionState recognition = RecognitionState.Empty;
        InputBits[] motion =
        {
            InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right,
            InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right | InputBits.LightPunch,
        };
        for (int frame = 0; frame < motion.Length; frame++)
            recognition = recognition.Advance(motion[frame], Facing.Right, frame, 0, fighter.Commands,
                useCommandPriority: fighter.UseCommandPriority);
        Assert.Contains(recognition.Buffer, entry => entry.Match.CommandId == "BusterWolfA");

        FighterActionTick normal = FighterStateMachine.Tick(FighterLogicState.Active,
            "TerryStandLightPunch205", phaseRemainingFrames: 4,
            DirectionResolver.Resolve(InputBits.None, Facing.Right), recognition, fighter, frame: 10,
            moveStartedFrame: 0, hitConfirmFrame: 1, moveElapsedFrames: 3, power: 3000);
        Assert.Equal("TerryPowerBusterWolf3200", normal.MoveId);

        FighterActionTick special = FighterStateMachine.Tick(FighterLogicState.Active,
            "TerryPowerWave1000", phaseRemainingFrames: 4,
            DirectionResolver.Resolve(InputBits.None, Facing.Right), recognition, fighter, frame: 10,
            moveStartedFrame: 0, hitConfirmFrame: 1, moveElapsedFrames: 3, power: 3000);
        Assert.NotEqual("TerryPowerBusterWolf3200", special.MoveId);
    }

    private static FighterDefinition AgeFighter() => new(
        "Age",
        new[]
        {
            new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch,
                priority: 1, bufferLifetimeFrames: 2),
            new CommandDefinition("236A",
                new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward },
                InputBits.LightPunch, maxSequenceFrames: 20, buttonToleranceFrames: 0, priority: 5,
                bufferLifetimeFrames: 2, matchHeldMotion: true,
                bufferPolicy: new CommandBufferPolicy(true, 12, 1, 4)),
        },
        new[]
        {
            new MoveDefinition(Light, "5A", 1, 4, 6, cancels: new[]
            {
                new CancelDefinition(Super, 1, 60, allowWhiff: true, maximumInputAge: 5),
            }),
            new MoveDefinition(Super, "236A", 3, 2, 4),
        },
        MovementDefinition.CreateDefault(),
        useCommandPriority: true);

    private static readonly InputBits[] Motion =
    {
        InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right,
        InputBits.Right | InputBits.LightPunch,
    };

    private static RecognitionState Advance(FighterDefinition fighter, IEnumerable<InputBits> inputs,
        int first, bool frozen, RecognitionState? prior = null)
    {
        RecognitionState state = prior ?? RecognitionState.Empty;
        int frame = first;
        foreach (InputBits bits in inputs)
            state = state.Advance(bits, Facing.Right, frame++, 0, fighter.Commands,
                useCommandPriority: fighter.UseCommandPriority, inHitPause: frozen);
        return state;
    }

    private static FighterActionTick Tick(FighterDefinition fighter, RecognitionState recognition, int frame) =>
        FighterStateMachine.Tick(FighterLogicState.Active, Light, phaseRemainingFrames: 4,
            DirectionResolver.Resolve(InputBits.None, Facing.Right), recognition, fighter, frame,
            moveStartedFrame: 0, moveElapsedFrames: 3);

    [Fact]
    public void LongHitstop_DoesNotExpirePreservedCancelInput()
    {
        FighterDefinition fighter = AgeFighter();
        RecognitionState recognized = Advance(fighter, Motion, first: 0, frozen: false);
        Assert.Contains(recognized.Buffer, entry => entry.Match.CommandId == "236A" && !entry.Consumed);

        // 20 帧 HitStop：识别结果保留，输入年龄冻结。
        int frame = 4;
        for (int i = 0; i < 20; i++)
            recognized = recognized.Advance(InputBits.None, Facing.Right, frame++, 0, fighter.Commands,
                useCommandPriority: fighter.UseCommandPriority, inHitPause: true);
        RecognitionState thawed = recognized.Advance(InputBits.None, Facing.Right, frame, 0, fighter.Commands,
            useCommandPriority: fighter.UseCommandPriority, inHitPause: false);

        BufferedResult entry = Assert.Single(thawed.Buffer, result => result.Match.CommandId == "236A");
        Assert.False(entry.Consumed);
        Assert.True(entry.HasScopedClock);
        Assert.Equal(1, entry.InputAge);

        FighterActionTick action = Tick(fighter, thawed, frame);
        Assert.Equal(Super, action.MoveId);
    }

    [Fact]
    public void StaleInputOutsideHitstop_IsRejected()
    {
        FighterDefinition fighter = AgeFighter();
        RecognitionState recognized = Advance(fighter, Motion, first: 0, frozen: false);
        int frame = 4;
        for (int i = 0; i < 10; i++)
            recognized = recognized.Advance(InputBits.None, Facing.Right, frame++, 0, fighter.Commands,
                useCommandPriority: fighter.UseCommandPriority, inHitPause: false);
        RecognitionState thawed = recognized.Advance(InputBits.None, Facing.Right, frame, 0, fighter.Commands,
            useCommandPriority: fighter.UseCommandPriority, inHitPause: false);

        FighterActionTick action = Tick(fighter, thawed, frame);
        Assert.NotEqual(Super, action.MoveId);
    }

    [Fact]
    public void ScopedInputAge_FreezesOnlyForPreservePolicy()
    {
        var match = new CommandMatch("236A", 0, recognizedFrame: 3, sequenceStartFrame: 0,
            sequenceEndFrame: 3, buttonFrame: 3, priority: 5, sequenceLength: 3,
            expiresAtFrame: 10, directionFrames: new[] { 0, 1, 2 });
        var preserve = new CommandDefinition("236A",
            new[] { CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward },
            InputBits.LightPunch, bufferLifetimeFrames: 2,
            bufferPolicy: new CommandBufferPolicy(true, 12, 1, 4));
        BufferedResult result = BufferedResult.Recognized(match, preserve,
            inHitPause: false, globalPaused: false, qualifiesForHelper: true, frame: 3);
        Assert.Equal(0, result.InputAge);
        for (int i = 0; i < 10; i++)
            result = result.AdvanceClock(InputBits.None, inHitPause: true, globalPaused: false);
        Assert.Equal(0, result.InputAge);
        result = result.AdvanceClock(InputBits.None, inHitPause: false, globalPaused: false);
        Assert.Equal(1, result.InputAge);

        var legacy = new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch);
        BufferedResult unscoped = BufferedResult.Recognized(match, legacy,
            inHitPause: false, globalPaused: false, qualifiesForHelper: true, frame: 3);
        Assert.False(unscoped.HasScopedClock);
        Assert.True(result.HasScopedClock);
    }
}
