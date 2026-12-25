using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CommandNormalCancelTierTests
{
    private const string Knuckle6A = "TerryBackKnuckle300";
    private const string Upper3C = "TerryRisingUpper310";

    private static readonly string[] ProfilePaths =
    {
        "terry98-mvp-d-default/default.fighter.json",
        "terry98-mvp-d-mode1/mode1.fighter.json",
        "terry98-mvp-d-mode2/mode2.fighter.json",
    };

    public static IEnumerable<object[]> ProfilesAndSeats()
    {
        for (int i = 0; i < ProfilePaths.Length; i++)
        foreach (int seat in new[] { 0, 1 })
            yield return new object[] { i, seat };
    }

    private static FighterDefinition Load(int profileIndex)
    {
        string rel = ProfilePaths[profileIndex];
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "characters", rel));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    [Fact]
    public void CancelTierPriorityOrderAndPotentialSlotAreExplicit()
    {
        Assert.True(MoveCancelTier.LightAttack < MoveCancelTier.HeavyAttack);
        Assert.True(MoveCancelTier.HeavyAttack < MoveCancelTier.CommandNormal);
        Assert.True(MoveCancelTier.CommandNormal < MoveCancelTier.Special);
        Assert.True(MoveCancelTier.Special < MoveCancelTier.Super);
        Assert.True(MoveCancelTier.Super < MoveCancelTier.PotentialSuper);

        var latent = new MoveDefinition("latent", "latentCmd", 1, 1, 1, superTier: SuperTier.Potential);
        Assert.Equal(MoveCancelTier.PotentialSuper, MoveCancelTiers.Classify(latent, null));
    }

    [Fact]
    public void ProfileMovesClassifyIntoExpectedTiers()
    {
        foreach (string rel in ProfilePaths)
        {
            FighterDefinition fighter = Load(Array.IndexOf(ProfilePaths, rel));
            MoveDefinition Move(string id) => fighter.FindMoveById(id)!;
            CommandDefinition? Cmd(MoveDefinition m) => fighter.Commands.FirstOrDefault(c => c.CommandId == m.CommandId);

            Assert.Equal(MoveCancelTier.CommandNormal, MoveCancelTiers.Classify(Move(Knuckle6A), Cmd(Move(Knuckle6A))));
            Assert.Equal(MoveCancelTier.CommandNormal, MoveCancelTiers.Classify(Move(Upper3C), Cmd(Move(Upper3C))));
            Assert.Equal(MoveCancelTier.Special, MoveCancelTiers.Classify(Move("TerryBurnKnuckle1110"), Cmd(Move("TerryBurnKnuckle1110"))));
            Assert.Equal(MoveCancelTier.Special, MoveCancelTiers.Classify(Move("TerryBurnKnuckle1100"), Cmd(Move("TerryBurnKnuckle1100"))));
            Assert.Equal(MoveCancelTier.LightAttack, MoveCancelTiers.Classify(Move("TerryStandLightPunch205"), Cmd(Move("TerryStandLightPunch205"))));
            Assert.Equal(MoveCancelTier.HeavyAttack, MoveCancelTiers.Classify(Move("TerryStandHeavyPunch215"), Cmd(Move("TerryStandHeavyPunch215"))));
            Assert.Equal(MoveCancelTier.HeavyAttack, MoveCancelTiers.Classify(Move("TerryGroundBlowback250"), Cmd(Move("TerryGroundBlowback250"))));
        }
    }

    [Fact]
    public void SpecialTechsHaveFullWindowWhiffCancelsIntoAllSpecialsAndMoveListShowsFullCancel()
    {
        foreach (string rel in ProfilePaths)
        {
            FighterDefinition fighter = Load(Array.IndexOf(ProfilePaths, rel));
            var roster = new FightRoster(fighter, fighter);
            var rows = MoveListBuilder.BuildRows(roster, 0);

            for (int seat = 0; seat < 2; seat++)
                foreach (MoveListRow row in MoveListBuilder.BuildRows(roster, seat).Where(r => r.Move.MoveId is Knuckle6A or Upper3C))
                {
                    Assert.True(row.CancelCoversWholeMove, $"{fighter.FighterId} seat={seat} {row.Move.MoveId}");
                    Assert.Equal(new[] { new MoveFrameWindow(1, row.Move.StartupFrames + row.Move.ActiveFrames + row.Move.RecoveryFrames) },
                        row.CancelWindows);
                }

            foreach (string sourceId in new[] { Knuckle6A, Upper3C })
            {
                MoveDefinition source = fighter.FindMoveById(sourceId)!;
                int total = source.StartupFrames + source.ActiveFrames + source.RecoveryFrames;
                var specialTargets = fighter.Moves.Where(m =>
                    !m.IsFollowUp && m.GuardCancel is null &&
                    MoveCancelTiers.Classify(m, fighter.Commands.FirstOrDefault(c => c.CommandId == m.CommandId)) == MoveCancelTier.Special).ToArray();

                foreach (MoveDefinition target in specialTargets)
                {
                    var rule = Assert.Single(source.Cancels, c => c.TargetMoveId == target.MoveId);
                    Assert.Equal(0, rule.WindowFirstFrame);
                    Assert.Equal(total - 1, rule.WindowLastFrame);
                    Assert.Equal(MoveCancelPhases.Startup | MoveCancelPhases.Active | MoveCancelPhases.Recovery, rule.Phases);
                    Assert.True(rule.AllowWhiff);
                    Assert.False(rule.RequiresHitConfirm);
                    Assert.False(rule.RequiresBlockConfirm);
                    Assert.Null(rule.MaximumContactAge);
                    Assert.Null(rule.MaximumInputAge);
                }

                // Reserved commands for specials must not have narrow legacy windows intercepting them.
                foreach (ReservedCancelDefinition reserved in source.ReservedCancels)
                {
                    Assert.Equal(0, reserved.WindowFirstFrame);
                    Assert.Equal(total - 1, reserved.WindowLastFrame);
                    Assert.Equal(MoveCancelPhases.Startup | MoveCancelPhases.Active | MoveCancelPhases.Recovery, reserved.Phases);
                    Assert.False(reserved.RequiresHitConfirm);
                    Assert.False(reserved.RequiresBlockConfirm);
                    Assert.Null(reserved.MaximumContactAge);
                }

                // New free cancels never point sideways into other command normals or down into normals.
                Assert.DoesNotContain(source.Cancels, c => c.TargetMoveId == source.MoveId ||
                    MoveCancelTiers.Classify(fighter.FindMoveById(c.TargetMoveId)!,
                        fighter.Commands.FirstOrDefault(cmd => cmd.CommandId == fighter.FindMoveById(c.TargetMoveId)!.CommandId)) < MoveCancelTier.Special);

                // Rows without full cancel still report their own effective windows (or none).
                MoveListRow burnRow = rows.Single(r => r.Move.MoveId == "TerryBurnKnuckle1110");
                Assert.False(burnRow.CancelCoversWholeMove);
                Assert.Empty(burnRow.CancelWindows);
            }
        }
    }

    [Fact]
    public void PotentialTierUsesItsOwnConditionAndCancelSummaryIntersectsPhases()
    {
        var latentCmd = new CommandDefinition("latent", Array.Empty<CommandDirection>(), InputBits.LightPunch | InputBits.HeavyPunch | InputBits.HeavyKick);
        var latentMove = new MoveDefinition("latent", "latent", 1, 1, 1, powerCost: 3000, superTier: SuperTier.Potential);
        var normalSuper = new MoveDefinition("super", "superCmd", 1, 1, 1, powerCost: 1000, superTier: SuperTier.Max);
        var fighter = new FighterDefinition("t", new[] { latentCmd, new CommandDefinition("superCmd", Array.Empty<CommandDirection>(), InputBits.LightPunch) },
            new[] { latentMove, normalSuper });
        var latentRow = MoveListBuilder.BuildRows(new FightRoster(fighter, fighter), 0).Single(r => r.Move.MoveId == "latent");
        Assert.True(latentRow.Entry.Conditions.HasFlag(MoveListCondition.PotentialTier));
        Assert.False(latentRow.Entry.Conditions.HasFlag(MoveListCondition.MaxTier));

        var ruleMove = new MoveDefinition("m", "latent", 3, 6, 21, cancels: new[]
        {
            new CancelDefinition("super", 2, 8, MoveCancelPhases.Active, allowWhiff: true),
            new CancelDefinition("normalSuper", 0, 10, MoveCancelPhases.Startup, allowWhiff: true),
        }, reservedCancels: new[]
        {
            new ReservedCancelDefinition("latent", 0, 29, MoveCancelPhases.Recovery),
        });
        // Reserved window 29 must be < total (30): valid. Recovery covers elapsed 9..29 -> F10..F30.
        var windows = MoveCancelSummary.EffectiveWindows(ruleMove);
        Assert.Equal(new[] { new MoveFrameWindow(1, 30) }, windows);
        Assert.True(MoveCancelSummary.CoversWholeMove(ruleMove, windows));
    }

    [Theory]
    [MemberData(nameof(ProfilesAndSeats))]
    public void StartupPress214CDoesWhiffCancelBeforeActiveStarts(int profileIndex, int seat)
    {
        FighterDefinition fighter = Load(profileIndex);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = CreateDuelState(seat, power: 0);

        // Start 6A or 3C, and immediately input 214C during startup with opponent far away (whiff).
        string source = Knuckle6A;
        RunSourceStarter(sim, ref state, seat, Knuckle6A);
        Assert.Equal(source, state.Fighter(seat).MoveId);
        Assert.Equal(FighterLogicState.Startup, state.Fighter(seat).LogicState);

        InputBits back = state.Fighter(seat).Facing == Facing.Right ? InputBits.Left : InputBits.Right;
        InputBits[] seq = { InputBits.Down, InputBits.Down | back, back | InputBits.HeavyPunch, back | InputBits.HeavyPunch };
        bool sawActiveOfSource = false;
        for (int i = 0; i < 20; i++)
        {
            Step(sim, ref state, seat, i < seq.Length ? seq[i] : InputBits.None);
            var f = state.Fighter(seat);
            if (f.MoveId == Knuckle6A && f.LogicState == FighterLogicState.Active) sawActiveOfSource = true;
            if (f.MoveId == "TerryBurnKnuckle1110")
            {
                Assert.False(sawActiveOfSource, "214C should cancel 6A in Startup before its Active frames");
                Assert.True(f.LogicState is FighterLogicState.Startup or FighterLogicState.Active);
                return;
            }
        }
        Assert.Fail($"Expected whiff Startup cancel into BurnKnuckle1110, ended as {state.Fighter(seat).MoveId}");
    }

    [Theory]
    [MemberData(nameof(ProfilesAndSeats))]
    public void BothSpecialTechsCancelFreelyAtStartupActiveAndRecoveryOnBothSides(int profileIndex, int seat)
    {
        foreach (string source in new[] { Knuckle6A, Upper3C })
        foreach (string timing in new[] { "Startup", "Active", "Recovery" })
        {
            FighterDefinition fighter = Load(profileIndex);
            var sim = new BattleSimulation(new FightRoster(fighter, fighter));
            var state = CreateDuelState(seat, power: 0);
            RunSourceStarter(sim, ref state, seat, source);
            Assert.Equal(source, state.Fighter(seat).MoveId);

            MoveDefinition srcMove = fighter.FindMoveById(source)!;
            int total = srcMove.StartupFrames + srcMove.ActiveFrames + srcMove.RecoveryFrames;

            // Advance to the target phase on a whiff (opponent is far away).
            for (int guard = 0; guard < 120; guard++)
            {
                var f = state.Fighter(seat);
                bool reached = timing switch
                {
                    "Startup" => f.LogicState == FighterLogicState.Startup,
                    "Active" => f.LogicState == FighterLogicState.Active,
                    _ => f.LogicState == FighterLogicState.Recovery && f.MoveElapsedFrames >= total - 18,
                };
                if (reached) break;
                Step(sim, ref state, seat, InputBits.None);
            }
            // Release directional hold past the 4-frame transition gap so starter 6->2->3 cannot bridge into 623.
            for (int n = 0; n < 6; n++)
                Step(sim, ref state, seat, InputBits.None);
            var atStart = state.Fighter(seat);
            Assert.Equal(source, atStart.MoveId);
            Assert.Equal(-1, atStart.HitConfirmFrame);
            Assert.Equal(-1, atStart.BlockConfirmFrame);

            // Use 236A (Power Wave) — available on non-reserved or reserved commands across all profiles.
            InputBits forward = atStart.Facing == Facing.Right ? InputBits.Right : InputBits.Left;
            InputBits[] motion = { InputBits.Down, InputBits.Down | forward, forward | InputBits.LightPunch };

            string? cancelledTo = null;
            for (int i = 0; i < 16; i++)
            {
                InputBits input = i < motion.Length ? motion[i] : InputBits.None;
                // Keep pressing motion direction on later frames only if needed; release after 6 frames so 236A completes cleanly.
                Step(sim, ref state, seat, input);
                var f = state.Fighter(seat);
                if (f.MoveId != source)
                {
                    cancelledTo = f.MoveId;
                    break;
                }
            }

            Assert.NotNull(cancelledTo);
            var resultMove = fighter.FindMoveById(cancelledTo!)!;
            Assert.Equal(MoveCancelTier.Special, MoveCancelTiers.Classify(resultMove,
                fighter.Commands.FirstOrDefault(c => c.CommandId == resultMove.CommandId)));
        }
    }


    [Theory]
    [MemberData(nameof(ProfilesAndSeats))]
    public void LastRecoveryFrameStillCancelsIntoSpecial(int profileIndex, int seat)
    {
        FighterDefinition fighter = Load(profileIndex);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = CreateDuelState(seat, power: 0);
        RunSourceStarter(sim, ref state, seat, Knuckle6A);

        MoveDefinition src = fighter.FindMoveById(Knuckle6A)!;
        int lastElapsed = src.StartupFrames + src.ActiveFrames + src.RecoveryFrames - 1;
        // Land the 214C button edge on the final recovery elapsed frame (lastElapsed = total - 1).
        for (int guard = 0; guard < 120 && state.Fighter(seat).MoveElapsedFrames < lastElapsed - 2; guard++)
            Step(sim, ref state, seat, InputBits.None);
        Assert.Equal(Knuckle6A, state.Fighter(seat).MoveId);
        Assert.Equal(lastElapsed - 2, state.Fighter(seat).MoveElapsedFrames);

        InputBits back = state.Fighter(seat).Facing == Facing.Right ? InputBits.Left : InputBits.Right;
        InputBits[] seq = { InputBits.Down, InputBits.Down | back, back | InputBits.HeavyPunch, back | InputBits.HeavyPunch };
        for (int i = 0; i < 4 && state.Fighter(seat).MoveId == Knuckle6A; i++)
            Step(sim, ref state, seat, seq[i]);
        Assert.Equal("TerryBurnKnuckle1110", state.Fighter(seat).MoveId);
    }

    private static BattleState CreateDuelState(int seat, int power)
    {
        bool p1 = seat == 0;
        var f0 = FighterState.Create(0, 1000, p1 ? 0 : -500, p1 ? Facing.Right : Facing.Left) with { Power = p1 ? power : 0 };
        var f1 = FighterState.Create(1, 1000, p1 ? 500 : 0, p1 ? Facing.Left : Facing.Right) with { Power = p1 ? 0 : power };
        return new BattleState(0, new[] { f0, f1 }, BattleState.CurrentStateVersion);
    }

    private static void RunSourceStarter(BattleSimulation sim, ref BattleState state, int seat, string source)
    {
        for (int i = 0; i < 40 && state.Fighter(seat).MoveId != source; i++)
        {
            var f = state.Fighter(seat);
            InputBits forward = f.Facing == Facing.Right ? InputBits.Right : InputBits.Left;
            bool sixA = source == Knuckle6A;
            InputBits direction = sixA ? forward : InputBits.Down | forward;
            InputBits button = sixA ? InputBits.LightPunch : InputBits.HeavyPunch;
            InputBits input = i switch
            {
                0 => direction,
                1 => direction | button,
                _ => direction,
            };
            Step(sim, ref state, seat, input);
        }
    }

    private static void Step(BattleSimulation sim, ref BattleState state, int seat, InputBits bits) =>
        state = sim.Step(state, new FrameInput(state.Frame, seat == 0 ? bits : InputBits.None,
            seat == 1 ? bits : InputBits.None)).State;
}
