using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class MoveListPageTests
{
    [Theory]
    [InlineData("default")]
    [InlineData("mode2")]
    public void PauseList_OrdersAllVariantsByButtonAndStance(string mode)
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "../../../../../data/characters", $"terry98-mvp-d-{mode}", $"{mode}.fighter.json"));
        var fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
        var rows = MoveListBuilder.BuildRows(new FightRoster(fighter, fighter), 0, _ => "同名招式");
        Assert.Equal(fighter.Moves.Select(m => m.MoveId).Order(), rows.Select(r => r.Move.MoveId).Order());
        string[] normal =
        {
            "StandLightPunch205", "StandLightPunch200", "CrouchLightPunch400", "AirLightPunch600",
            "StandLightKick235", "StandLightKick230", "CrouchLightKick430", "AirLightKick630",
            "StandHeavyPunch215", "StandHeavyPunch210", "CrouchHeavyPunch410", "AirHeavyPunch610",
            "StandHeavyKick245", "StandHeavyKick240", "CrouchHeavyKick440", "AirHeavyKick640",
            "GroundBlowback250", "AirBlowback650", "GuardCancelBlowback255",
            "DodgeForward700N", "DodgeForward700", "DodgeBack710", "GuardCancelForward700", "GuardCancelBack710",
            "MaxActivate750", "HeavyPunchThrow800", "HeavyKickThrow805"
        };
        Assert.Equal(Enum.GetValues<MoveListPage>(), rows.Select(row => row.Page).Distinct());
        Assert.Equal(normal.Select(id => "Terry" + id), rows.Where(r => r.Page == MoveListPage.Normal).Select(r => r.Move.MoveId));
        Assert.Equal(new[] { "→A", "↘C" }, rows.Where(r => r.Page == MoveListPage.CommandNormal).Select(r => r.Entry.Notation));
        var specials = rows.Where(r => r.Page == MoveListPage.Special).ToArray();
        Assert.Equal(mode == "default" ? 12 : 14, specials.Length);
        Assert.Equal(mode == "default" ? 2 : 0, specials.Count(r => r.Move.MoveId is "TerryPowerCharge1500" or "TerryPowerCharge1510"));
        Assert.All(specials.Where(r=>!r.Move.IsFollowUp), r => Assert.Equal(MoveListCategory.Special, r.Entry.Category));
        Assert.Equal(mode == "default" ? 0 : 4,specials.Count(r=>r.Entry.Category==MoveListCategory.FollowUp));
        var supers = rows.Where(r => r.Page == MoveListPage.Super).ToArray();
        Assert.Equal(12, supers.Length);
        Assert.Equal(2, supers.Count(r => r.Entry.IsFollowUp));
        Assert.All(supers, r => Assert.True(r.Entry.Category == MoveListCategory.Super ||
            r.Entry.IsFollowUp && supers.Any(p => p.Move.MoveId == r.Entry.ParentMoveId)));
        Assert.Contains(supers, row => row.Entry.Notation == "↓↘→↓↘→A/C");
    }
}
