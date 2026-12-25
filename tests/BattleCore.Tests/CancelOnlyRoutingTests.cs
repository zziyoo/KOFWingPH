using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CancelOnlyRoutingTests
{
    private static AttackDefinition Strike() => new(
        FixedPoint.FromInt(45), FixedPoint.FromInt(60), FixedPoint.FromInt(20), FixedPoint.FromInt(20),
        firstActiveFrame: 0, lastActiveFrame: 3, AttackHeight.Mid, damage: 10, hitstunFrames: 20,
        blockstunFrames: 10, hitstopFrames: 0);

    private static BattleState Duel(int p2X = 0) => new(0, new[]
    {
        FighterState.Create(0, 1000, -60, Facing.Right),
        FighterState.Create(1, 1000, p2X, Facing.Left),
    }, BattleState.CreateDefault().StateVersion);

    private static BattleState Step(BattleSimulation sim, BattleState state, InputBits p1, InputBits p2 = InputBits.None) =>
        sim.Step(state, new FrameInput(state.Frame, p1, p2)).State;

    private static FighterDefinition Build(bool cancelOnlyTarget = true, bool followUp = false,
        bool referenceTarget = true)
    {
        var commands = new[]
        {
            new CommandDefinition("Shared", Array.Empty<CommandDirection>(), InputBits.LightPunch, priority: 5,
                bufferLifetimeFrames: 8),
            new CommandDefinition("Source", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 5,
                bufferLifetimeFrames: 8),
        };
        var cancel = new CancelDefinition("CancelTarget", 0, 20,
            MoveCancelPhases.Active | MoveCancelPhases.Recovery, requiresHitConfirm: true);
        var source = new MoveDefinition("Source", "Source", 1, 4, 8, attacks: [Strike()],
            cancels: referenceTarget ? [cancel] : []);
        var neutral = new MoveDefinition("Neutral", "Shared", 1, 4, 4, attacks: [Strike()]);
        var target = new MoveDefinition("CancelTarget", "Shared", 1, 4, 4, attacks: [Strike()],
            isFollowUp: followUp, cancelOnly: cancelOnlyTarget);
        return new FighterDefinition("CancelOnlyProbe", commands, [source, neutral, target]);
    }

    [Fact]
    public void NeutralCommandSelectsOrdinaryMoveWhileCancelMatchingAcceptsCancelOnlyTarget()
    {
        var fighter = Build();
        Assert.Equal(["Neutral"], fighter.FindMoves("Shared").Select(m => m.MoveId));
        Assert.Equal(["Neutral", "CancelTarget"], fighter.FindCancelMoves("Shared").Select(m => m.MoveId));
        Assert.True(fighter.FindMoveById("CancelTarget")!.CancelOnly);
        Assert.False(fighter.FindMoveById("CancelTarget")!.IsFollowUp);

        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Duel();
        state = Step(sim, state, InputBits.LightPunch);
        Assert.Equal("Neutral", state.Fighter(0).MoveId);
        for (int i = 0; i < 14; i++) state = Step(sim, state, InputBits.None);
        Assert.Null(state.Fighter(0).MoveId);

        // Hit-confirmed source can cancel into the cancelOnly target through the shared command.
        state = Step(sim, state, InputBits.HeavyPunch);
        Assert.Equal("Source", state.Fighter(0).MoveId);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 10)
            state = Step(sim, state, InputBits.None);
        Assert.True(state.Fighter(0).HitConfirmFrame >= 0);
        state = Step(sim, state, InputBits.None); // contact age 1
        state = Step(sim, state, InputBits.LightPunch);
        Assert.Equal("CancelTarget", state.Fighter(0).MoveId);
    }

    [Fact]
    public void CancelOnlyTargetIsNotSelectedOnWhiffOrFromNeutral()
    {
        var fighter = Build();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Duel(p2X: 400);
        state = Step(sim, state, InputBits.LightPunch);
        Assert.Equal("Neutral", state.Fighter(0).MoveId);
        for (int i = 0; i < 14; i++) state = Step(sim, state, InputBits.None);
        Assert.Null(state.Fighter(0).MoveId);

        // Whiffed source: pressing the shared command cannot cancel into the hit-confirmed target.
        state = Step(sim, state, InputBits.HeavyPunch);
        Assert.Equal("Source", state.Fighter(0).MoveId);
        state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.LightPunch);
        Assert.NotEqual("CancelTarget", state.Fighter(0).MoveId);
        for (int i = 0; i < 20; i++) state = Step(sim, state, InputBits.None);
        Assert.NotEqual("CancelTarget", state.Fighter(0).MoveId);
        Assert.Null(state.Fighter(0).MoveId);
    }

    [Fact]
    public void CancelOnlyCannotBeCombinedWithFollowUpOrLeftUnreferenced()
    {
        Assert.Throws<ArgumentException>(() => Build(cancelOnlyTarget: true, followUp: true));
        Assert.Throws<ArgumentException>(() => Build(referenceTarget: false));
        // The old IsFollowUp workaround is not selectable from neutral or cancel matching.
        var followUp = Build(cancelOnlyTarget: false, followUp: true);
        Assert.DoesNotContain(followUp.FindMoves("Shared"), m => m.MoveId == "CancelTarget");
        Assert.DoesNotContain(followUp.FindCancelMoves("Shared"), m => m.MoveId == "CancelTarget");
    }

    [Fact]
    public void CancelOnlyRejectsGuardCancelAndMaxActivationOrMaxOnlyCommands()
    {
        Assert.Throws<ArgumentException>(() => new MoveDefinition("X", "Shared", 1, 4, 4,
            cancelOnly: true, guardCancel: new GuardCancelDefinition("Shared", 100)));
        Assert.Throws<ArgumentException>(() => new MoveDefinition("X", "Shared", 1, 4, 4,
            cancelOnly: true, maxMode: new MaxModeDefinition(1000, 0, 60)));
        Assert.Throws<ArgumentException>(() => new MoveDefinition("X", "Shared", 1, 4, 4,
            cancelOnly: true, maxModeCommandIds: ["Other"]));
    }

    [Fact]
    public void ReservedCancelCommandWithCancelOnlyVariantIsRejectedInsteadOfArrayOrderPick()
    {
        var commands = new[]
        {
            new CommandDefinition("Reserved", [CommandDirection.Forward], InputBits.LightPunch, priority: 5,
                buttonToleranceFrames: 0, reserveGroundInput: true,
                groundReservationTarget: new GroundReservationTarget(FixedPoint.FromInt(80), false)),
            new CommandDefinition("Source", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 5),
        };
        var cancel = new CancelDefinition("CancelTarget", 0, 20,
            MoveCancelPhases.Active | MoveCancelPhases.Recovery, requiresHitConfirm: true);
        var source = new MoveDefinition("Source", "Source", 1, 4, 8, attacks: [Strike()], cancels: [cancel]);
        var ordinary = new MoveDefinition("Ordinary", "Reserved", 1, 4, 4, attacks: [Strike()]);
        var cancelOnly = new MoveDefinition("CancelTarget", "Reserved", 1, 4, 4, attacks: [Strike()],
            cancelOnly: true);
        Assert.Throws<ArgumentException>(() => new FighterDefinition("ReservedAmbiguity", commands,
            [source, cancelOnly, ordinary], useCommandPriority: true));
    }

    [Fact]
    public void AliasResolvesCancelOnlyForCancelMatchingButNeverForNeutralSelection()
    {
        var commands = new[]
        {
            new CommandDefinition("Shared", Array.Empty<CommandDirection>(), InputBits.LightPunch, priority: 5),
            new CommandDefinition("Alias", Array.Empty<CommandDirection>(), InputBits.LightKick, priority: 5,
                aliasOf: "Shared"),
            new CommandDefinition("Source", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 5),
        };
        var cancel = new CancelDefinition("CancelTarget", 0, 20,
            MoveCancelPhases.Active | MoveCancelPhases.Recovery, requiresHitConfirm: true);
        var source = new MoveDefinition("Source", "Source", 1, 4, 8, attacks: [Strike()], cancels: [cancel]);
        var neutral = new MoveDefinition("Neutral", "Shared", 1, 4, 4, attacks: [Strike()]);
        var target = new MoveDefinition("CancelTarget", "Shared", 1, 4, 4, attacks: [Strike()], cancelOnly: true);
        var fighter = new FighterDefinition("AliasCancelOnly", commands, [source, target, neutral]);
        Assert.Equal(["Neutral"], fighter.FindMoves("Alias").Select(m => m.MoveId));
        Assert.Equal(["CancelTarget", "Neutral"], fighter.FindCancelMoves("Alias").Select(m => m.MoveId));

        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Duel();
        state = Step(sim, state, InputBits.LightKick);
        Assert.Equal("Neutral", state.Fighter(0).MoveId);
        for (int i = 0; i < 14; i++) state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.HeavyPunch);
        Assert.Equal("Source", state.Fighter(0).MoveId);
        int guard = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guard++ < 10)
            state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.LightKick);
        Assert.Equal("CancelTarget", state.Fighter(0).MoveId);
    }

    [Fact]
    public void GuardCancelAndCancelOnlySharingACommandStaySeparatedByContext()
    {
        var commands = new[]
        {
            new CommandDefinition("Shared", Array.Empty<CommandDirection>(), InputBits.LightPunch, priority: 5),
            new CommandDefinition("Source", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 5),
        };
        var cancel = new CancelDefinition("CancelTarget", 0, 20,
            MoveCancelPhases.Active | MoveCancelPhases.Recovery, requiresHitConfirm: true);
        var source = new MoveDefinition("Source", "Source", 1, 4, 8, attacks: [Strike()], cancels: [cancel]);
        var guard = new MoveDefinition("GuardMove", "Shared", 1, 4, 4, attacks: [Strike()],
            guardCancel: new GuardCancelDefinition("Shared", 100));
        var cancelOnly = new MoveDefinition("CancelTarget", "Shared", 1, 4, 4, attacks: [Strike()], cancelOnly: true);
        var fighter = new FighterDefinition("GuardCancelCancelOnly", commands, [source, cancelOnly, guard]);

        // Neutral never picks either contextual target.
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState neutral = Duel();
        neutral = Step(sim, neutral, InputBits.LightPunch);
        Assert.Null(neutral.Fighter(0).MoveId);

        // Blockstun guard-cancel picks the real GuardCancel move, never the cancelOnly move.
        BattleState blocking = new(0, new[]
        {
            FighterState.Create(0, 1000, -60, Facing.Right) with
            {
                LogicState = FighterLogicState.Blockstun, StunRemainingFrames = 10, Power = 1000,
            },
            FighterState.Create(1, 1000, 0, Facing.Left),
        }, BattleState.CurrentStateVersion);
        blocking = Step(sim, blocking, InputBits.LightPunch);
        Assert.Equal("GuardMove", blocking.Fighter(0).MoveId);
        Assert.Equal(900, blocking.Fighter(0).Power);

        // Source hit-confirm cancel picks the explicit cancelOnly target.
        BattleState state = Duel();
        state = Step(sim, state, InputBits.HeavyPunch);
        Assert.Equal("Source", state.Fighter(0).MoveId);
        int guardFrames = 0;
        while (state.Fighter(0).HitConfirmFrame < 0 && guardFrames++ < 10)
            state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.LightPunch);
        Assert.Equal("CancelTarget", state.Fighter(0).MoveId);
    }
}
