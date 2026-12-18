using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R18FWing426Tests
{
    public static IEnumerable<object[]> Cases() =>
        from mode in new[] { "default", "mode1", "mode2" }
        from seat in new[] { 0, 1 }
        from strong in new[] { false, true }
        from motion in new[] { "426", "4126", "4236", "41236", "26", "486" }
        select new object[] { mode, seat, strong, motion };

    [Theory]
    [MemberData(nameof(Cases))]
    public void ActualPlayerMovesAcceptOptedInMotionsOnly(string mode, int seat, bool strong, string motion)
        => Check(mode,seat,strong,motion,false);

    [Theory]
    [InlineData("default",0)] [InlineData("default",1)]
    [InlineData("mode1",0)] [InlineData("mode1",1)]
    [InlineData("mode2",0)] [InlineData("mode2",1)]
    public void SimultaneousKicksDoNotBecomeASingleKickHalfCircle(string mode,int seat)
        => Check(mode,seat,false,"426",true);

    private static void Check(string mode,int seat,bool strong,string motion,bool bothKicks)
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../data/characters",
            $"terry98-mvp-d-{mode}", $"{mode}.fighter.json"));
        var fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter, usePlayerRecoveryRules: true));
        var state = new BattleState(0, [FighterState.Create(0, 1000, -120, Facing.Right),
            FighterState.Create(1, 1000, 120, Facing.Left)], BattleState.CurrentStateVersion);
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        var back = seat == 0 ? InputBits.Left : InputBits.Right;
        void Step(InputBits bits) => state = sim.Step(state,
            new FrameInput(state.Frame, seat == 0 ? bits : 0, seat == 1 ? bits : 0)).State;
        for (int i = 0; i < motion.Length; i++)
        {
            var bits = motion[i] switch {
                '4' => back, '1' => back | InputBits.Down, '2' => InputBits.Down,
                '3' => forward | InputBits.Down, '6' => forward, '8' => InputBits.Up,
                _ => throw new ArgumentException(motion)
            };
            if (i == motion.Length - 1) bits |= bothKicks ? InputBits.LightKick|InputBits.HeavyKick
                : strong ? InputBits.HeavyKick : InputBits.LightKick;
            Step(bits);
            if (motion == "426" && i < motion.Length - 1) Step(0);
        }
        string expected = mode switch {
            "default" => strong ? "TerryPowerCharge1510" : "TerryPowerCharge1500",
            "mode1" => strong ? "TerryFireKick1610" : "TerryFireKick1600",
            _ => strong ? "TerryMowCharge1560" : "TerryMowCharge1550"
        };
        Assert.Equal(!bothKicks && (motion is "426" or "4126" or "4236" or "41236"), state.Fighter(seat).MoveId == expected);
    }
}
