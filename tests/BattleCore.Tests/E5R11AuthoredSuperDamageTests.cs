using NewKOF.BattleCore.Data;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class E5R11AuthoredSuperDamageTests
{
    [Theory]
    [InlineData("default", "TerryPowerHighAngleGeyser3100", 13, 23)]
    [InlineData("mode2", "TerryPowerHighAngleGeyser3110", 13, 23)]
    [InlineData("default", "TerryMaxHighAngleGeyser3150", 8, 16)]
    [InlineData("mode2", "TerryMaxHighAngleGeyser3150", 8, 16)]
    public void HighAngleHelpers_DoNotTreatCounterAsNormalBase(string mode, string id, int normal, int counter)
    {
        var fighter = Load(mode);
        var move = fighter.Moves.Single(m => m.MoveId == id);
        foreach (var attack in move.Attacks)
        {
            Assert.Equal(1, attack.DynamicGuardDamage?.NormalBase);
            Assert.Equal(attack.ContactGroup == 1 ? 0 : 10.5, attack.BlockKnockback.ToDouble());
            if (attack.ContactGroup == 2)
                Assert.Equal(11, attack.HitstopByOutcome?.Block.AttackerFrames);
        }
        foreach (var entity in move.Projectiles)
        foreach (var span in entity.Timeline!.HitSpans)
        {
            Assert.Equal(normal, span.DynamicDamage!.NormalBase);
            Assert.Equal(counter, span.DynamicDamage.CounterBase);
            // CNS3120/3160 explicitly declare fall.yvelocity=-3.5.
            Assert.Equal(3.5, span.LaunchReaction!.BounceVerticalVelocity.ToDouble());
            Assert.Equal(3.5, span.AirLaunchReaction!.BounceVerticalVelocity.ToDouble());
        }
    }

    [Theory]
    [InlineData("default")]
    [InlineData("mode2")]
    public void MaxBuster_PlayerTwoStageBranchUses34Normal42Counter(string mode)
    {
        var attack = Assert.Single(Load(mode).Moves.Single(m => m.MoveId == "TerryMaxBusterWolf3250").Attacks);
        Assert.Equal(34, attack.DynamicDamage!.NormalBase);
        Assert.Equal(42, attack.DynamicDamage.CounterBase);
    }

    private static NewKOF.BattleCore.Combat.FighterDefinition Load(string mode)
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            $"../../../../../data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json"));
        return FighterDataLoader.Load(File.ReadAllText(path), path);
    }
}
