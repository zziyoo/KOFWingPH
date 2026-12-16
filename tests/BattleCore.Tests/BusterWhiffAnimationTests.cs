using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class BusterWhiffAnimationTests
{
    private static readonly InputBits[] Prefix =
    {
        InputBits.Down, InputBits.Down | InputBits.Right, InputBits.Right,
        InputBits.Down, InputBits.Down | InputBits.Right,
    };

    public static IEnumerable<object[]> Entries()
    {
        foreach (string mode in new[] { "default", "mode2" })
        foreach (bool maximum in new[] { false, true })
        foreach (var button in new[] { InputBits.LightPunch, InputBits.HeavyPunch })
        foreach (string scenario in new[] { "both-miss", "second-hit", "second-guard", "first-hit", "first-guard" })
            yield return new object[] { mode, maximum, button, scenario };
    }

    [Theory]
    [MemberData(nameof(Entries))]
    public void FinisherHasOwnContactEvenWhenRushMissed(string mode, bool maximum, InputBits button, string scenario)
    {
        string folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "data", "characters", $"terry98-mvp-d-{mode}"));
        string Read(string name) => File.ReadAllText(Path.Combine(folder, name));
        var fighter = FighterDataLoader.Load(Read($"{mode}.fighter.json"));
        var binding = SpriteBinding.Parse(Read("binding.json"), $"terry98-mvp-d-{mode}");
        using var manifest = JsonDocument.Parse(Read("manifest.json"));
        var action = manifest.RootElement.GetProperty("actions").EnumerateArray()
            .Single(a => a.GetProperty("action").GetInt32() == 3205);
        var frames = action.GetProperty("frames").EnumerateArray().ToArray();
        var native = new SpriteTimeline(frames.Select(f => f.GetProperty("time").GetInt32()), 0, false);

        string rush = maximum ? "TerryMaxBusterWolf3250" : "TerryPowerBusterWolf3200";
        string finish = maximum ? "TerryMaxBusterWolf3255" : "TerryPowerBusterWolf3205";
        string first = maximum ? "state3250" : "state3200";
        bool inRushReach = scenario.StartsWith("first", StringComparison.Ordinal);
        bool inFinishReach = scenario != "both-miss";
        bool guard = scenario.EndsWith("guard", StringComparison.Ordinal);
        int spacing = inRushReach ? 30 : inFinishReach ? 110 : 160;
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0, new[]
        {
            FighterState.Create(0, 1000, -spacing, Facing.Right) with { Power = 3000, MaxModeRemainingFrames = maximum ? 1200 : 0 },
            FighterState.Create(1, 1000, spacing, Facing.Left),
        }, BattleState.CurrentStateVersion);
        var seen = new List<FighterState>();
        var events = new List<BattleEvent>();

        foreach (InputBits input in Prefix.Append(InputBits.Right | button).Concat(Enumerable.Repeat(InputBits.None, 220)))
        {
            BattleStepResult result = sim.Step(state, new FrameInput(state.Frame, input, guard ? InputBits.Down | InputBits.Right : 0));
            state = result.State;
            seen.Add(state.Fighter(0));
            events.AddRange(result.Events);
            Assert.Empty(state.Projectiles);
        }
        var committed = seen.Where(f => f.MoveId == rush).ToArray();
        Assert.NotEmpty(committed);
        Assert.Equal(2000, committed[0].Power);
        Assert.Equal(0, committed[0].MaxModeRemainingFrames);
        Assert.Contains(seen, f => f.MoveId == finish);
        var followup = seen.Where(f => f.MoveId == finish).ToArray();
        Assert.Single(followup, f => f.MoveStartedFrame == followup[0].MoveStartedFrame &&
            f.MoveElapsedFrames == 0);
        Assert.All(followup, f => Assert.Equal(2000, f.Power));
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);

        if (!inRushReach)
        {
            Assert.Equal(Enumerable.Range(0, 47), committed.Select(f => f.MoveElapsedFrames));
            Assert.Equal(47, followup[0].MoveStartedFrame - committed[0].MoveStartedFrame);
            Assert.InRange((followup[0].PositionX - committed[0].PositionX).ToDouble(), 103.63, 103.66);
        }
        else
            Assert.True(followup[0].MoveStartedFrame - committed[^1].MoveStartedFrame > 35);

        var contacts = events.Where(e => e.Type is BattleEventType.Hit or BattleEventType.Blocked).ToArray();
        Assert.Equal((inRushReach ? 1 : 0) + (inFinishReach ? 1 : 0), contacts.Length);
        if (inRushReach)
            Assert.Single(contacts, e => e.MoveId == rush);
        if (inFinishReach)
        {
            var contact = Assert.Single(contacts, e => e.MoveId == finish);
            Assert.Equal(guard ? BattleEventType.Blocked : BattleEventType.Hit, contact.Type);
            Assert.True(contact.Amount > 0);
            Assert.True(state.Fighter(1).Health < 1000);
        }
        else
        {
            Assert.Equal(1000, state.Fighter(1).Health);
            Assert.All(followup, f => Assert.Equal(0, f.HitstopRemainingFrames));
        }

        int totalFinish = maximum ? 32 : 65;
        Assert.Equal(Enumerable.Range(0, totalFinish),
            followup.Select(f => f.MoveElapsedFrames).Distinct());
        if (!inFinishReach)
            Assert.Equal(47 + totalFinish, committed.Length + followup.Length);
        Assert.All(committed, f =>
        {
            var (clip, tick) = binding.ResolveMoveClip("idle", rush, f.LogicState.ToString(), f.MoveElapsedFrames);
            Assert.Equal(first, clip);
            Assert.Equal(f.MoveElapsedFrames, tick);
        });
        var poses = followup.Select(f =>
        {
            var (clip, tick) = binding.ResolveMoveClip("idle", finish, f.LogicState.ToString(), f.MoveElapsedFrames);
            var mapped = binding.Clips[clip];
            Assert.Equal(3205, mapped.Action);
            return mapped.FrameAt(native, tick, frames.Length);
        }).ToArray();
        Assert.Equal(Enumerable.Range(0, frames.Length), poses.Distinct());
        Assert.Equal(0, frames[poses[^1]].GetProperty("group").GetInt32());
        Assert.DoesNotContain(binding.SoundsFor(rush), sound => sound.Original is "10,50" or "12,10");
        Assert.Single(binding.SoundsFor(finish), sound => sound.Original == "12,10");
        Assert.Single(binding.EffectsFor(finish), fx => fx.Clip == "buster_explosion");
    }
}
