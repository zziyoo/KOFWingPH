using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R18GFrameDataTests
{
    [Theory]
    [InlineData("default")]
    [InlineData("mode1")]
    [InlineData("mode2")]
    public void NonAttackingActionDisplaysActualControlRecoveryAndRetainsVisualDuration(string mode)
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string path=Path.Combine(root,$"data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json");
        var fighter=FighterDataLoader.LoadDocument(File.ReadAllText(path),path).Definition;
        var row=Assert.Single(MoveListBuilder.BuildRows(new FightRoster(fighter,fighter),0),
            r=>r.Move.MoveId=="TerryTaunt160");
        Assert.Equal(33,row.Move.ControlReturnsAt);
        Assert.Equal(53,row.FrameData.TotalFrames);
        Assert.Equal(33,row.RecoveryFrames);
        Assert.False(row.FrameData.HasOffense);
        Assert.Equal(53,row.Move.RecoveryFrames);
    }
}
