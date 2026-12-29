using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class Q6AdmissionTests
{
    // D10 5d3a3083 SourceCommands{seat}-1.before.json, using the original writer.
    [Theory]
    [InlineData(0, "240BEF1D1983A6B7E007335617C5DB81B0B2B8933473FE8561E002EBBE293695")]
    [InlineData(1, "E6B8E56AB88AEB1564C76EFB7D9DE1D6BF02460DF76EA7E8D98CF737EDA4CD1C")]
    public void OldCommandFingerprint(int seat, string key) =>
        Assert.Equal(key, R19CommandBirthTests.Plan(seat).Key);

    [Fact]
    public void CopiedMovesCannotInstallHiddenControllers()
    {
        var zero = HiddenRuntime.Zero;
        var action = zero.FindMoveById(HiddenRuntime.Special)!;
        var copy = new FighterDefinition("unverified", zero.Commands.Where(c => c.CommandId == action.CommandId).ToArray(),
            [action], zero.Movement,
            damageRules: zero.DamageRules, useCommandPriority: zero.UseCommandPriority);
        var stage = new StageDefinition(-160, 160, 0, 30);
        Assert.Throws<NotSupportedException>(() => new BattleSimulation(new FightRoster(copy, copy), stage));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CannotDetachWhiffOrRoundingFromTheHiddenLink(bool whiff)
    {
        var zero = HiddenRuntime.Zero;
        var cancel = zero.Moves.SelectMany(m => m.Cancels).First(c => c.RequiresWhiff);
        var source = new MoveDefinition("normal", "p", 1, 1, 60, cancels: whiff ? [cancel] : []);
        var target = new MoveDefinition(cancel.TargetMoveId, "k", 1, 1, 2);
        var copy = new FighterDefinition("ordinary",
            [new("p", [], InputBits.LightPunch), new("k", [], InputBits.LightKick)], [source, target],
            damageRules: whiff ? null : zero.DamageRules);
        Assert.Throws<NotSupportedException>(() => new BattleSimulation(new FightRoster(copy, copy)));
    }

    [Theory]
    [InlineData("joint_p1")]
    [InlineData("joint_p2")]
    public void CannotAddEffectsToAnOtherwiseIdenticalShot(string name)
    {
        var shot = new ProjectileDefinition("8100",
            new AttackDefinition(-155,125,5,5,damage:43,hitstopFrames:2,hitstunFrames:10,getPowerHit:99),
            10,lifetimeFrames:48,interaction:new(reflectable:true,clashesWithProjectiles:false));
        var peer = ReflectionHelperTests.WithOpponent(name, HiddenRuntime.Zero, inputShot:shot);
        Assert.Throws<NotSupportedException>(() => ReflectionHelperTests.Sim(peer.Roster));
    }
}
