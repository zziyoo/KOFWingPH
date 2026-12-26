using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class AdaptiveTeacherTests
{
    private static readonly Lazy<FightRoster> Roster = new(() => TrainingArena.Load(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"))));

    [Fact]
    public void PlansAreShortMirroredControllerInputsWithRelease()
    {
        for (int action = 144; action < DrillTeacher.ActionCount; action++)
        {
            var right = DrillTeacher.Sequence(action, true);
            var left = DrillTeacher.Sequence(action, false);
            Assert.InRange(right.Length, 3, 32);
            Assert.Equal(right.Select(k => Vision.Mirror(k, 1)), left);
            Assert.All(right, keys => Assert.True(Vision.IsLegal(keys)));
            Assert.Equal(0, (int)right[^1] >> 4);
            right[0] = Taunt;
            Assert.NotEqual(Taunt, DrillTeacher.Sequence(action, true)[0]);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => DrillTeacher.Sequence(143, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => DrillTeacher.Sequence(DrillTeacher.ActionCount, true));
    }

    [Theory]
    [InlineData(144, "TerryPowerWave1000")]
    [InlineData(145, "TerryPowerWave1010")]
    [InlineData(146, "TerryBurnKnuckle1100")]
    [InlineData(147, "TerryBurnKnuckle1110")]
    [InlineData(148, "TerryRisingTackle1200")]
    [InlineData(149, "TerryRisingTackle1210")]
    [InlineData(150, "TerryRisingUpper310", 2)]
    [InlineData(151, "TerryStandLightKick235", 2)]
    [InlineData(152, "TerryBurnKnuckle1100", 3)]
    public void ReleasedTerryRecognizesInputOnBothSeats(int action, string move, int expectedHits = 1)
    {
        for (int seat = 0; seat < 2; seat++)
        {
            var arena = new TrainingArena(Roster.Value, 3);
            int hits = 0;
            var starts = new List<string>();
            void Feed(InputBits canonical)
            {
                if (seat == 0) arena.Step(canonical, None);
                else arena.Step(None, Vision.Mirror(canonical, 1));
                foreach (var e in arena.Events)
                    if (e.SourceFighterId == seat && e.Type == BattleEventType.MoveStarted)
                        starts.Add(e.MoveId!);
                hits = Math.Max(hits, arena.State.Fighter(1 - seat).Combo.Count);
            }
            if (action >= 148)
                for (int i = 0; i < 40; i++) Feed(Right);
            foreach (InputBits keys in DrillTeacher.Sequence(action, arena.Observe(seat)[6] > 0)) Feed(keys);
            for (int i = 0; i < 75; i++) Feed(None);
            Assert.Contains(move, starts);
            Assert.True(hits >= expectedHits);
            Assert.True(arena.State.Fighter(1 - seat).Health < 1000);
        }
    }

    [Fact]
    public void LessonsHaveDistinctOpeningsAndReproducibleChoices()
    {
        var arena = new TrainingArena(Roster.Value);
        var view = arena.Observe(0);
        var mirrored = arena.Observe(1);
        for (int drill = 0; drill <= 5; drill++)
        {
            uint a = 379, b = 379;
            for (int i = 0; i < 50; i++)
            {
                int action = DrillTeacher.Decide(view, drill, ref a);
                Assert.Equal(action, DrillTeacher.Decide(mirrored, drill, ref b));
                Assert.InRange(action, 0, DrillTeacher.ActionCount - 1);
                if (drill == 2) Assert.Equal(7 * 16, action); // Forward jump.
                if (drill == 4) Assert.Equal(6 * 16, action); // Approach on foot.
            }
        }
        Assert.True(view.SequenceEqual(arena.Observe(0)));
    }
}
