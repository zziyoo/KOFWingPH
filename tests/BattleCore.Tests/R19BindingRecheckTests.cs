using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19BindingRecheckTests
{
    [Theory]
    [InlineData("Rugal2002", "rugal-2002", false, 2, 3)]
    [InlineData("KyoOrochiType", "kyo-orochi", true, 2, 2)]
    [InlineData("Krizalid", "krizalid", true, 4, 0)]
    [InlineData("CloneZero2000", "clone-zero-2000", false, 1, 1)]
    public void ReactionsUseWholeSourceActions(string fighterId, string visualId, bool airGuard, int first, int second)
    {
        string Read(string folder, string file) =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", folder, file));
        var binding = SpriteBinding.Parse(Read("r17", visualId + ".binding.json"), visualId);
        var set = PresentationDataLoader.Load(Read("presentation", fighterId + ".json"), fighterId);
        Assert.Equal(visualId, set.VisualId);
        Assert.False(binding.Clips.ContainsKey("crouch_guard"));
        Assert.Null(set.FindClip("crouch_guard"));
        Assert.Equal(1, binding.Scale);
        Assert.Equal((0, 0), (binding.OffsetX, binding.OffsetY));

        void Check(string name, int action, params int[] durations)
        {
            Assert.NotNull(set.FindClip(name));
            var clip = binding.Clips[name];
            Assert.Equal(new SpriteClipBinding(action, true, 0, 0, null, false), clip);
            var timeline = new SpriteTimeline(durations, 0, clip.Loop);
            var indices = durations.SelectMany((d, i) => Enumerable.Repeat(i, d == -1 ? 1 : d)).ToArray();
            for (int tick = 0; tick <= indices.Length + 2; tick++)
                Assert.Equal(indices[Math.Min(tick, indices.Length - 1)], clip.FrameAt(timeline, tick, durations.Length));
        }

        string Resolve(FighterLogicState state) =>
            AnimationResolver.ResolveClipName(FighterState.Create(0, 1000, 0, Facing.Right) with { LogicState = state }, set);

        Assert.Equal("guard", Resolve(FighterLogicState.Blockstun));
        Check("guard_crouch", 151, -1);
        Assert.Equal("landing", Resolve(FighterLogicState.Landing));
        Check("landing", 47, fighterId == "CloneZero2000" ? [first, second, 1, 2] : second == 0 ? [first] : [first, second]);
        if (airGuard)
        {
            Assert.Equal("air_guard", Resolve(FighterLogicState.AirBlockstun));
            Check("air_guard", 152, -1);
        }
        else
        {
            // Both StateDefs 152 are crouching. AIR 152 is missing a sprite or explicitly blank.
            Assert.False(binding.Clips.ContainsKey("air_guard"));
            Assert.Null(set.FindClip("air_guard"));
            Assert.False(set.States.ContainsKey("AirBlockstun"));
        }
    }
}
