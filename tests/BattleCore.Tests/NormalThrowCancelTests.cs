using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class NormalThrowCancelTests
{
    private static FighterDefinition Profile(bool mode2)
    {
        string name = mode2 ? "mode2" : "default";
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "characters", $"terry98-mvp-d-{name}", $"{name}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static readonly string[] Throws = { "TerryHeavyPunchThrow800", "TerryHeavyKickThrow805" };

    public static IEnumerable<object[]> Directions()
    {
        foreach (bool mode2 in new[] { false, true })
        foreach (int max in new[] { 0, 1200 })
        foreach (var direction in new[] { InputBits.Right, InputBits.Left })
        foreach (var button in new[] { InputBits.HeavyPunch, InputBits.HeavyKick })
            yield return new object[] { mode2, max, direction, button };
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void NoStrikeOrCommandNormalCanCancelToGroundThrow(bool mode2, int max, InputBits direction,
        InputBits button)
    {
        var fighter = Profile(mode2);
        var expected = Throws[button == InputBits.HeavyPunch ? 0 : 1];
        var attack = direction | button;
        const int frame = 100;
        RecognitionState input = RecognitionState.Empty.Advance(attack, Facing.Right, frame, 0,
            fighter.Commands, useCommandPriority: fighter.UseCommandPriority);
        FighterActionTick Tick(FighterLogicState phase, string? move, int remaining, int elapsed,
            int confirm, RecognitionState buffer, InputBits keys, int tick = frame) =>
            FighterStateMachine.Tick(phase, move, remaining, DirectionResolver.Resolve(keys, Facing.Right),
                buffer, fighter, tick, moveStartedFrame: move == null ? -1 : tick - elapsed,
                hitConfirmFrame: confirm == 1 ? tick - 1 : -1, blockConfirmFrame: confirm == 2 ? tick - 1 : -1,
                moveElapsedFrames: elapsed, opponentGroundedNonHitstun: true,
                power: 3000, maxModeRemainingFrames: max);

        // Positive control: a real button edge at throw range against a throwable opponent.
        Assert.Equal(expected, Tick(FighterLogicState.Standing, null, 0, 0, 0, input, attack).MoveId);
        MoveDefinition[] starters = fighter.Moves.Where(m => m.GuardCancel is null && m.CommandId is
            "5A" or "5B" or "5C" or "5D" or "ForwardLightPunch" or "RisingUpper" or "GroundBlowback"
            or "AirA" or "AirB" or "AirC" or "AirD" or "AirCD").ToArray();
        Assert.Equal(20, starters.Length);
        foreach (MoveDefinition source in starters)
        {
            Assert.DoesNotContain(source.Cancels, c => Throws.Contains(c.TargetMoveId));
            Assert.DoesNotContain(source.ReservedCancels,
                rule => fighter.FindMoves(rule.CommandId).Any(m => Throws.Contains(m.MoveId)));
            int activeEnd = source.StartupFrames + source.ActiveFrames;
            for (int previous = 0; previous < source.TotalFrames - 1; previous++)
            {
                var (phase, end) = previous < source.StartupFrames ? (FighterLogicState.Startup, source.StartupFrames)
                    : previous < activeEnd ? (FighterLogicState.Active, activeEnd)
                    : (FighterLogicState.Recovery, source.TotalFrames);
                // Force the target to remain throwable: hitstun/range must not make this a false pass.
                for (int confirmation = 0; confirmation <= 2; confirmation++)
                {
                    var result = Tick(phase, source.MoveId, end - previous, previous + 1,
                        confirmation, input, attack);
                    Assert.DoesNotContain(result.MoveId, Throws);
                }
            }

            if (source.CommandId.StartsWith("Air", StringComparison.Ordinal))
                continue;

            // Release both keys on the first free frame. A buffered button without the
            // direction must not turn into a phantom throw; a fresh edge still works.
            var last = Tick(FighterLogicState.Recovery, source.MoveId, 2, source.TotalFrames - 1,
                1, input, attack);
            var released = last.Recognition.Advance(InputBits.None, Facing.Right, frame + 1, 0, fighter.Commands,
                useCommandPriority: fighter.UseCommandPriority);
            Assert.DoesNotContain(Tick(FighterLogicState.Recovery, source.MoveId, 1, source.TotalFrames,
                1, released, InputBits.None, frame + 1).MoveId, Throws);
            Assert.Equal(expected, Tick(FighterLogicState.Recovery, source.MoveId, 1, source.TotalFrames,
                1, input, attack).MoveId);
        }
    }
}
