using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class Task3CancelTests
{
    private const InputBits A = InputBits.LightPunch;
    private const InputBits C = InputBits.HeavyPunch;
    private const InputBits Down = InputBits.Down;

    private static readonly IReadOnlyDictionary<string, FighterDefinition> Fighters =
        new[] { "default", "mode1", "mode2" }.ToDictionary(mode => mode, mode =>
        {
            string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                $"../../../../../data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json"));
            return FighterDataLoader.Load(File.ReadAllText(path), path);
        });

    private sealed class Duel
    {
        private readonly FightRoster _roster;
        private readonly BattleSimulation _simulation;
        private readonly int _seat;
        public readonly TrainingMeterHistory Meter = new();
        public BattleState State { get; private set; }
        public FighterState Actor => State.Fighter(_seat);
        public FighterState Target => State.Fighter(1 - _seat);
        public InputBits Forward => _seat == 0 ? InputBits.Right : InputBits.Left;
        public InputBits Back => _seat == 0 ? InputBits.Left : InputBits.Right;

        public Duel(string mode, int seat, int separation = 44, int power = 0, int max = 0)
        {
            var fighter = Fighters[mode];
            _roster = new FightRoster(fighter, fighter, usePlayerRecoveryRules: true);
            _simulation = new BattleSimulation(_roster);
            _seat = seat;
            FighterState Create(int index) => FighterState.Create(index, 1000,
                index == 0 ? -separation / 2 : separation / 2, index == 0 ? Facing.Right : Facing.Left)
                with { Power = index == seat ? power : 0, MaxModeRemainingFrames = index == seat ? max : 0 };
            State = new BattleState(0, [Create(0), Create(1)], BattleState.CurrentStateVersion);
        }

        public void Tick(InputBits keys = 0, InputBits opponent = 0)
        {
            var input = new FrameInput(State.Frame, _seat == 0 ? keys : opponent, _seat == 0 ? opponent : keys);
            var step = _simulation.Step(State, input);
            Meter.Observe(new PresentationFrame(1, State.Frame, State, step.State, step.Events), _roster);
            State = step.State;
        }
    }

    public static IEnumerable<object[]> Profiles() =>
        from mode in Fighters.Keys
        from seat in new[] { 0, 1 }
        select new object[] { mode, seat };

    public static IEnumerable<object[]> Movement() =>
        from profile in Profiles()
        from motion in new[] { FighterLogicState.PreJump, FighterLogicState.Running, FighterLogicState.BackDash }
        select new object[] { profile[0], profile[1], motion };

    [Theory]
    [MemberData(nameof(Movement))]
    public void AdvantageUsesFirstFreeTickEvenWhenBufferedMovementStartsImmediately(
        string mode, int seat, FighterLogicState motion)
    {
        var duel = new Duel(mode, seat);
        duel.Tick(A);
        for (int i = 0; i < 12 && duel.Actor.HitConfirmFrame < 0; i++) duel.Tick();
        Assert.True(duel.Actor.HitConfirmFrame >= 0);
        Assert.True(duel.Meter.Latest.Side(seat).Has(MeterMark.Contact));
        int? first = null, second = null;
        for (int i = 0; i < 80; i++)
        {
            var old = duel.Actor;
            int remaining = old.LogicState == FighterLogicState.Recovery ? old.PhaseRemainingFrames : 0;
            InputBits direction = motion == FighterLogicState.Running ? duel.Forward : duel.Back;
            InputBits keys = motion == FighterLogicState.PreJump
                ? (remaining == 2 ? InputBits.Up : 0)
                : (remaining is 4 or 2 or 1 ? direction : 0);
            int frame = duel.State.Frame;
            duel.Tick(keys);
            if (remaining == 1)
            {
                Assert.Equal(motion, duel.Actor.LogicState);
                first = frame;
            }
            if (duel.Target.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching)
                second ??= frame;
        }
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(4, second - first);
        Assert.Equal(seat == 0 ? second - first : first - second, duel.Meter.AdvantageP1);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void GuardCancelIsNotAFreeReturnFromBlockstun(string mode, int seat)
    {
        var duel = new Duel(mode, seat, power: 1000);
        duel.Tick(duel.Back, A);
        for (int i = 0; i < 30 && (duel.Actor.LogicState != FighterLogicState.Blockstun ||
            duel.Actor.HitstopRemainingFrames > 0); i++)
            duel.Tick(duel.Back);
        Assert.Equal(FighterLogicState.Blockstun, duel.Actor.LogicState);
        Assert.True(duel.Meter.Measuring);
        int power = duel.Actor.Power;
        duel.Tick(duel.Back | A | InputBits.LightKick);
        for (int i = 0; i < 4 && duel.Actor.MoveId == null; i++) duel.Tick(duel.Back);
        Assert.Equal("TerryGuardCancelBack710", duel.Actor.MoveId);
        Assert.Equal(power - 1000, duel.Actor.Power);
        Assert.False(duel.Meter.Measuring);
        Assert.Null(duel.Meter.AdvantageP1);
    }

    public static IEnumerable<object[]> SuperCases() =>
        from profile in Profiles()
        from gate in new (bool Guard, bool Chord, bool Max, int Power)[]
        {
            (false, false, false, 999), (false, false, false, 1000), (true, false, false, 1000),
            (false, true, false, 2999), (true, true, false, 3000),
            (false, false, true, 999), (false, false, true, 1000), (true, true, true, 1000),
        }
        select new object[] { profile[0], profile[1], gate.Guard, gate.Chord, gate.Max, gate.Power };

    [Theory]
    [MemberData(nameof(SuperCases))]
    public void SixAIntoGeyserChecksConfirmationAndExactPowerOnThaw(
        string mode, int seat, bool guard, bool chord, bool max, int power)
    {
        const string source = "TerryBackKnuckle300";
        // The formal 6A grants 62 power on both hit and guard.
        var duel = new Duel(mode, seat, power: power - 62, max: max ? 300 : 0);
        duel.Tick(duel.Forward);
        duel.Tick(duel.Forward | A);
        for (int i = 0; i < 26 && duel.Actor.HitstopRemainingFrames == 0; i++)
            duel.Tick(0, guard ? duel.Forward : 0);
        Assert.Equal(source, duel.Actor.MoveId);
        Assert.Equal(guard, duel.Actor.BlockConfirmFrame >= 0);
        Assert.Equal(!guard, duel.Actor.HitConfirmFrame >= 0);
        Assert.Equal(power, duel.Actor.Power);
        int tick = duel.Actor.MoveElapsedFrames;
        foreach (var keys in new[] { Down, duel.Back, duel.Forward | A | (chord ? C : 0) })
        {
            duel.Tick(keys);
            Assert.Equal(tick, duel.Actor.MoveElapsedFrames);
            Assert.True(duel.Meter.Latest.Side(seat).Has(MeterMark.HitPause));
        }
        for (int i = 0; i < 20 && duel.Actor.HitstopRemainingFrames > 0; i++) duel.Tick();
        Assert.Equal(source, duel.Actor.MoveId);
        duel.Tick();
        Assert.True(duel.Meter.Latest.Side(seat).Has(MeterMark.Cancel));
        int cost = chord && !max ? 3000 : 1000;
        if (power < cost)
        {
            Assert.Equal(source, duel.Actor.MoveId);
            Assert.Equal(power, duel.Actor.Power);
            return;
        }
        string prefix = mode == "mode1" ? "TerryArranged" : "Terry";
        string expected = chord ? "MaxPowerGeyser3050" : max ? "MaxPowerGeyser3050Weak" : "PowerGeyserWeak3000";
        Assert.Equal(prefix + expected, duel.Actor.MoveId);
        Assert.Equal(0, duel.Actor.MoveElapsedFrames);
        Assert.Equal(power - cost, duel.Actor.Power);
        Assert.Equal(0, duel.Actor.MaxModeRemainingFrames);
        Assert.False(duel.Meter.Measuring);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void WhiffCannotBypassSuperConfirmOrOpenSidewaysCancels(string mode, int seat)
    {
        var duel = new Duel(mode, seat, separation: 480, power: 3000);
        duel.Tick(duel.Forward);
        duel.Tick(duel.Forward | A);
        for (int i = 0; i < 18; i++) duel.Tick();
        Assert.Equal("TerryBackKnuckle300", duel.Actor.MoveId);
        Assert.Equal(-1, duel.Actor.HitConfirmFrame);
        Assert.Equal(-1, duel.Actor.BlockConfirmFrame);
        int started = duel.Actor.MoveStartedFrame;
        InputBits[] attempts = [Down | duel.Forward | C, 0, 0, Down, duel.Back, duel.Forward | A | C, 0, 0, 0, 0];
        foreach (var keys in attempts)
        {
            duel.Tick(keys);
            Assert.Equal(started, duel.Actor.MoveStartedFrame);
            Assert.Equal(3000, duel.Actor.Power);
        }
        duel.Tick(Down);
        duel.Tick(Down | duel.Back);
        duel.Tick(duel.Back | A);
        Assert.Equal("TerryBurnKnuckle1100", duel.Actor.MoveId);
        started = duel.Actor.MoveStartedFrame;
        foreach (var keys in new InputBits[] { 0, Down, Down | duel.Back, duel.Back | C, 0, 0, 0, 0 })
        {
            duel.Tick(keys);
            Assert.Equal(started, duel.Actor.MoveStartedFrame);
        }
    }

    [Theory]
    [InlineData("default")]
    [InlineData("mode1")]
    [InlineData("mode2")]
    public void OnlyAuthoredLightChainsAndTackleExceptionsGoSideways(string mode)
    {
        var fighter = Fighters[mode];
        MoveCancelTier Tier(MoveDefinition move) => MoveCancelTiers.Classify(move,
            fighter.Commands.FirstOrDefault(c => c.CommandId == move.CommandId));
        foreach (var source in fighter.Moves)
        {
            var targets = source.Cancels.Select(c => fighter.FindMoveById(c.TargetMoveId)!)
                .Concat(source.ReservedCancels.SelectMany(c => fighter.FindMoves(c.CommandId)));
            foreach (var target in targets)
            {
                // R18-C and R18-F allow specific Rising Tackle routes in addition to ordinary light chains.
                bool tackle = target.MoveId is "TerryRisingTackle1200" or "TerryRisingTackle1210";
                if (tackle && source.MoveId is "TerryPowerCharge1500" or "TerryPowerCharge1510"
                    or "TerryFireKick1601" or "TerryFireKick1611") continue;
                var from = Tier(source);
                var to = Tier(target);
                Assert.True(from is MoveCancelTier.LightAttack or MoveCancelTier.HeavyAttack or MoveCancelTier.CommandNormal
                    && (to > from || from == to && to == MoveCancelTier.LightAttack),
                    $"{mode}: {source.MoveId} -> {target.MoveId}");
            }
        }
    }
}
