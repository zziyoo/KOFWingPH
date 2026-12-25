using System.IO;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// CD chord exclusivity (24CD/3CD must not be read as 24C/3C) and PreJump CD -> air CD (jCD).
/// </summary>
public sealed class CdChordRegressionTests
{
    private const InputBits C = InputBits.HeavyPunch;
    private const InputBits D = InputBits.HeavyKick;
    private const InputBits CD = C | D;

    private static string Root => Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..");

    public static TheoryData<string> Profiles => new()
    {
        Path.Combine("data", "characters", "terry98-mvp-d-default", "default.fighter.json"),
        Path.Combine("data", "characters", "terry98-mvp-d-mode1", "mode1.fighter.json"),
        Path.Combine("data", "characters", "terry98-mvp-d-mode2", "mode2.fighter.json"),
    };

    private static FighterDefinition Load(string relative)
    {
        string path = Path.GetFullPath(Path.Combine(Root, relative));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }

    private static InputBits Rel(Facing facing, bool forward = false, bool back = false,
        bool down = false, bool up = false)
    {
        InputBits bits = InputBits.None;
        if (forward) bits |= facing == Facing.Right ? InputBits.Right : InputBits.Left;
        if (back) bits |= facing == Facing.Right ? InputBits.Left : InputBits.Right;
        if (down) bits |= InputBits.Down;
        if (up) bits |= InputBits.Up;
        return bits;
    }

    private static string? FirstMoveInSequence(FighterDefinition fighter, int seat, params InputBits[] frames)
    {
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        Facing facing = seat == 0 ? Facing.Right : Facing.Left;
        var state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -120, Facing.Right),
            FighterState.Create(1, 1000, 120, Facing.Left),
        }, BattleState.CreateDefault().StateVersion);
        for (int f = 0; f < frames.Length + 6; f++)
        {
            InputBits input = f < frames.Length ? frames[f] : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame,
                seat == 0 ? input : InputBits.None, seat == 1 ? input : InputBits.None)).State;
            if (state.Fighter(seat).MoveId is string id)
                return id;
        }
        return null;
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void CdAddedToCOrDMotionNeverBecomesLoneCOrD(string relative)
    {
        FighterDefinition fighter = Load(relative);
        foreach (int seat in new[] { 0, 1 })
        {
            Facing facing = seat == 0 ? Facing.Right : Facing.Left;
            // 214CD / 24CD (2 -> 1 -> 4 then CD): must not become 24C (BurnKnuckle1110).
            InputBits[] qcbCd =
            {
                Rel(facing, down: true), Rel(facing, back: true, down: true), Rel(facing, back: true),
                Rel(facing, back: true) | CD,
            };
            Assert.Equal("TerryGroundBlowback250", FirstMoveInSequence(fighter, seat, qcbCd));

            // 2 -> 4 without diagonal then CD.
            InputBits[] downBackCd =
            {
                Rel(facing, down: true), Rel(facing, back: true, down: true), Rel(facing, back: true),
                Rel(facing, back: true) | CD,
            };
            Assert.Equal("TerryGroundBlowback250", FirstMoveInSequence(fighter, seat, downBackCd));

            // 236CD: must not become 236C (PowerWave).
            InputBits[] qcfCd =
            {
                Rel(facing, down: true), Rel(facing, forward: true, down: true), Rel(facing, forward: true),
                Rel(facing, forward: true) | CD,
            };
            Assert.Equal("TerryGroundBlowback250", FirstMoveInSequence(fighter, seat, qcfCd));

            // 3CD (DownForward + CD): must not become 3C (RisingUpper310) or 5C/5D.
            InputBits[] threeCd =
            {
                Rel(facing, forward: true, down: true), Rel(facing, forward: true, down: true) | CD,
            };
            Assert.Null(FirstMoveInSequence(fighter, seat, threeCd));
        }
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void LoneCCommandsStillWorkAfterCdExclusivityRule(string relative)
    {
        FighterDefinition fighter = Load(relative);
        foreach (int seat in new[] { 0, 1 })
        {
            Facing facing = seat == 0 ? Facing.Right : Facing.Left;
            InputBits[] qcbC =
            {
                Rel(facing, down: true), Rel(facing, back: true, down: true), Rel(facing, back: true),
                Rel(facing, back: true) | C,
            };
            Assert.Equal("TerryBurnKnuckle1110", FirstMoveInSequence(fighter, seat, qcbC));

            InputBits[] threeC =
            {
                Rel(facing, forward: true, down: true), Rel(facing, forward: true, down: true) | C,
            };
            Assert.Equal("TerryRisingUpper310", FirstMoveInSequence(fighter, seat, threeC));

            // Neutral / forward CD without motion still gives ground blowback CD.
            Assert.Equal("TerryGroundBlowback250",
                FirstMoveInSequence(fighter, seat, new[] { CD }));
            Assert.Equal("TerryGroundBlowback250",
                FirstMoveInSequence(fighter, seat, new[] { Rel(facing, forward: true), Rel(facing, forward: true) | CD }));
        }
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void PreJumpCdProducesAirCdInsteadOfAirCOrAirDOrNothing(string relative)
    {
        FighterDefinition fighter = Load(relative);
        foreach (int seat in new[] { 0, 1 })
        {
            Facing facing = seat == 0 ? Facing.Right : Facing.Left;
            foreach (int preFrame in new[] { 1, 2, 3, 4, 5 })
            {
                foreach (bool stagger in new[] { false, true })
                {
                    var sim = new BattleSimulation(new FightRoster(fighter, fighter));
                    var state = new BattleState(0, new[]
                    {
                        FighterState.Create(0, 1000, -120, Facing.Right),
                        FighterState.Create(1, 1000, 120, Facing.Left),
                    }, BattleState.CreateDefault().StateVersion);

                    string? firstAirMove = null;
                    int firstAirFrame = -1;
                    int liftoffFrame = -1;
                    bool sawPreJump = false;
                    for (int f = 0; f < 24; f++)
                    {
                        // f=0 Down, f>=1 Up+Forward: small forward hyper jump.
                        InputBits input = f == 0 ? InputBits.Down
                            : f >= 1 && f < 14 ? Rel(facing, forward: true, up: true)
                            : Rel(facing, forward: true);
                        if (f == preFrame) input |= stagger ? C : CD;
                        if (stagger && f == preFrame + 1) input |= CD;

                        state = sim.Step(state, new FrameInput(state.Frame,
                            seat == 0 ? input : InputBits.None, seat == 1 ? input : InputBits.None)).State;
                        FighterState p = state.Fighter(seat);
                        if (p.LogicState == FighterLogicState.PreJump)
                            sawPreJump = true;
                        if (liftoffFrame < 0 && p.LogicState == FighterLogicState.Airborne)
                            liftoffFrame = f;
                        if (p.LogicState == FighterLogicState.AirAttack && firstAirMove is null)
                        {
                            firstAirMove = p.MoveId;
                            firstAirFrame = f;
                        }
                    }

                    string label = $"seat={seat} preFrame={preFrame} stagger={stagger}";
                    Assert.True(sawPreJump, $"never entered PreJump ({label})");
                    Assert.True(liftoffFrame >= 0, $"never liftoff ({label})");
                    Assert.True(firstAirMove is not null, $"no air attack after PreJump CD ({label})");
                    Assert.True(firstAirFrame >= liftoffFrame, $"air attack started before liftoff ({label})");
                    Assert.Equal("TerryAirBlowback650", firstAirMove);
                }
            }
        }
    }
}
