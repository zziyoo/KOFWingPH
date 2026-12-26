using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CloneZeroDodgeTests
{
    private static FighterDefinition Zero() => FighterDataLoader.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "r17",
            "CloneZero2000.json")), "CloneZero2000");

    private static InputBits MapButton(string b) => b switch
    {
        "x" => InputBits.LightPunch,
        "y" => InputBits.HeavyPunch,
        "a" => InputBits.LightKick,
        "b" => InputBits.HeavyKick,
        "left" => InputBits.Left,
        "right" => InputBits.Right,
        "up" => InputBits.Up,
        "down" => InputBits.Down,
        _ => throw new InvalidOperationException($"Unknown probe button {b}"),
    };

    private static string ExpectedMoveId(JsonElement row)
    {
        int state = row.GetProperty("p1st").GetInt32();
        int anim = row.GetProperty("p1an").GetInt32();
        return (state, anim) switch
        {
            (700, 700) => "CloneZero2000Special700",
            (700, 705) => "CloneZero2000Special705",
            (750, 750) => "CloneZero2000Special750",
            (750, 755) => "CloneZero2000Special755",
            _ => "",
        };
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void LocalDodgeReplaysNativeFramesAndInvulnerabilityWindows(string name)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "clone-zero-dodge-native.json")));
        JsonElement root = doc.RootElement.GetProperty("cases").EnumerateArray()
            .Single(c => c.GetProperty("case").GetString() == name);
        FighterDefinition def = Zero();
        BattleSimulation sim = new(new FightRoster(def, def),
            new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000),
                FixedPoint.Zero, FixedPoint.Zero));
        JsonElement stage = root.GetProperty("stage");
        JsonElement scenario = root.GetProperty("scenario");
        var windows = new List<(int Seat, int Start, int Len, InputBits Bits)>();
        foreach (JsonElement w in scenario.GetProperty("inputs").EnumerateArray())
        {
            InputBits bits = InputBits.None;
            foreach (JsonElement b in w.GetProperty("buttons").EnumerateArray())
                bits |= MapButton(b.GetString()!);
            windows.Add((w.GetProperty("seat").GetInt32(), w.GetProperty("startRS2").GetInt32(),
                w.GetProperty("lenRS2").GetInt32(), bits));
        }
        int p1X = (int)Math.Round(stage.GetProperty("p1_x").GetDouble());
        int p2X = (int)Math.Round(stage.GetProperty("p2_x").GetDouble());
        int initPower = scenario.TryGetProperty("p1Power", out var pw) ? pw.GetInt32() : 0;
        BattleState state = new(0,
            [FighterState.Create(0, 1500, p1X, Facing.Right) with { Power = initPower },
             FighterState.Create(1, 1500, p2X, Facing.Left)],
            BattleState.CurrentStateVersion);
        JsonElement frames = root.GetProperty("frames");
        int maxRel = frames.GetArrayLength() - 1;
        bool everDodge = false;
        double? runOffset = null;
        for (int rel = 0; rel <= maxRel; rel++)
        {
            JsonElement row = frames[rel];
            Assert.Equal(rel, row.GetProperty("f").GetInt32());
            foreach (FighterState f in state.Fighters)
                f.Validate();
            FighterState p1 = state.Fighter(0);
            string expectedMove = ExpectedMoveId(row);
            if (expectedMove.Length > 0)
            {
                everDodge = true;
                Assert.Equal(expectedMove, p1.MoveId);
                Assert.Equal(row.GetProperty("p1tm").GetInt32(), p1.MoveElapsedFrames + 1);
                double nativeX = row.GetProperty("p1x").GetDouble();
                if (name == "dodge_from_run")
                {
                    // Pre-existing local run clock lags native by one 1621/256 run step before 700 begins;
                    // dodge displacement itself is checked relative to the entry snapshot.
                    runOffset ??= p1.PositionX.ToDouble() - nativeX;
                    Assert.Equal(-1621.0 / 256, runOffset.Value, 3);
                    Assert.True(Math.Abs(p1.PositionX.ToDouble() - runOffset.Value - nativeX) < 0.0002,
                        $"{name} rel {rel}: relative x mismatch {p1.PositionX.ToDouble()} - {runOffset} vs {nativeX}");
                }
                else
                {
                    Assert.True(Math.Abs(p1.PositionX.ToDouble() - nativeX) < 0.0002,
                        $"{name} rel {rel}: x {p1.PositionX.ToDouble()} != {nativeX}");
                }
                Assert.Equal(row.GetProperty("p1pw").GetInt32(), p1.Power);
                int facing = p1.Facing == Facing.Right ? 1 : -1;
                Assert.Equal(row.GetProperty("p1f").GetInt32(), facing);
                string nativeHitBy = row.GetProperty("p1hb").GetString()!;
                if (nativeHitBy.Contains("9351:0:"))
                {
                    // HitBy SCA,AT allows only throws: strikes/projectiles miss, throws remain legal.
                    Assert.True(BattleSimulation.IsMoveInvulnerable(def, p1, HitImmunity.Strike));
                    Assert.True(BattleSimulation.IsMoveInvulnerable(def, p1, HitImmunity.Projectile));
                    Assert.False(BattleSimulation.IsMoveInvulnerable(def, p1, HitImmunity.Throw));
                }
                else if (nativeHitBy.Contains("7:1:"))
                {
                    // Guard-cancel dodge carries NotHitBy SCA for its full action.
                    Assert.True(BattleSimulation.IsMoveInvulnerable(def, p1, HitImmunity.All));
                }
                else
                {
                    Assert.False(BattleSimulation.IsMoveInvulnerable(def, p1, HitImmunity.Strike));
                    Assert.False(BattleSimulation.IsMoveInvulnerable(def, p1, HitImmunity.Projectile));
                    Assert.False(BattleSimulation.IsMoveInvulnerable(def, p1, HitImmunity.Throw));
                }
            }
            else
            {
                Assert.DoesNotContain(p1.MoveId, new[]
                {
                    "CloneZero2000Special700", "CloneZero2000Special705",
                    "CloneZero2000Special750", "CloneZero2000Special755",
                });
                if (name != "dodge_fwd_after_window_hit")
                    Assert.Equal(1500, p1.Health);
            }
            Assert.Equal(row.GetProperty("p1spt").GetInt32(), state.SuperPause.RemainingFrames);
            Assert.Equal(row.GetProperty("p1pm").GetInt32(), state.SuperPause.MovetimeRemaining);
            var (b0, b1) = BitsAt(windows, rel);
            state = sim.Step(state, new FrameInput(state.Frame, b0, b1)).State;
        }
        if (name is not ("dodge_guard_low_power_reject" or "dodge_crouch_reject"))
            Assert.True(everDodge, $"{name}: expected dodge move entry");
        if (name == "dodge_fwd_after_window_hit")
        {
            Assert.Equal(1382, state.Fighter(0).Health);
            Assert.Equal(5000, frames[33].GetProperty("p1st").GetInt32());
        }
        if (name == "dodge_guard_low_power_reject")
            Assert.Equal(920, state.Fighter(0).Power);
        if (name.StartsWith("dodge_guard_") && name != "dodge_guard_low_power_reject")
            Assert.Equal(1020, state.Fighter(0).Power);
    }

    private static (InputBits P1, InputBits P2) BitsAt(
        List<(int Seat, int Start, int Len, InputBits Bits)> windows, int rel)
    {
        InputBits b0 = InputBits.None, b1 = InputBits.None;
        foreach (var (seat, start, len, bits) in windows)
            if (rel >= start && rel < start + len)
            {
                if (seat == 0) b0 |= bits;
                else b1 |= bits;
            }
        return (b0, b1);
    }

    public static IEnumerable<object[]> CaseNames() => new[]
    {
        "dodge_fwd", "dodge_fwd_mirror", "dodge_back", "dodge_from_run",
        "dodge_crouch_reject", "dodge_guard_back755", "dodge_guard_fwd705",
        "dodge_guard_back755_mirror", "dodge_guard_low_power_reject",
        "dodge_fwd_vs_strike", "dodge_fwd_after_window_hit",
    }.Select(name => new object[] { name });

    [Fact]
    public void DodgeMovesExposeSourceDataAndCommands()
    {
        FighterDefinition fighter = Zero();
        MoveDefinition fwd = fighter.FindMoveById("CloneZero2000Special700")!;
        MoveDefinition back = fighter.FindMoveById("CloneZero2000Special750")!;
        MoveDefinition fwdGc = fighter.FindMoveById("CloneZero2000Special705")!;
        MoveDefinition backGc = fighter.FindMoveById("CloneZero2000Special755")!;
        Assert.Equal((8, 17, 8), (fwd.StartupFrames, fwd.ActiveFrames, fwd.RecoveryFrames));
        Assert.Equal((8, 17, 8), (back.StartupFrames, back.ActiveFrames, back.RecoveryFrames));
        Assert.Equal((5, 24, 6), (fwdGc.StartupFrames, fwdGc.ActiveFrames, fwdGc.RecoveryFrames));
        Assert.Equal((5, 23, 6), (backGc.StartupFrames, backGc.ActiveFrames, backGc.RecoveryFrames));
        Assert.Equal(MoveAllowedStates.Standing, fwd.AllowedFrom);
        Assert.Equal(0, fwd.PlayerPushOffFromFrame);
        Assert.Null(fwd.GuardCancel);
        Assert.Equal(1000, fwdGc.GuardCancel!.PowerCost);
        Assert.True(fwdGc.GuardCancel.AllowDuringBlockShake);
        Assert.Equal(10, fwdGc.SuperPause!.TimeFrames);
        Assert.Equal(10, fwdGc.SuperPause.MoveTimeFrames);
        Assert.Equal(18, fwd.PositionSteps.Count);
        Assert.Equal(5.5, fwd.PositionSteps[0].X.ToDouble(), 4);
        Assert.Equal(4.675, fwd.PositionSteps[^1].X.ToDouble(), 4);
        Assert.Equal(23, fwd.InvulnerabilityWindows[0].LastFrame);
        Assert.Equal(HitImmunity.Strike | HitImmunity.Projectile, fwd.InvulnerabilityWindows[0].Immunity);
        Assert.Equal(34, fwdGc.InvulnerabilityWindows[0].LastFrame);
        Assert.Equal(HitImmunity.All, fwdGc.InvulnerabilityWindows[0].Immunity);
        Assert.Equal(["CloneZero2000Special700"],
            fighter.FindMoves("DodgeForward").Select(m => m.MoveId));
        Assert.Equal(["CloneZero2000Special705"],
            fighter.FindMoves("DodgeGuardForward").Select(m => m.MoveId));
        Assert.Equal(["CloneZero2000Special750"],
            fighter.FindMoves("DodgeBack").Select(m => m.MoveId));
        Assert.Equal(["CloneZero2000Special755"],
            fighter.FindMoves("DodgeGuardBack").Select(m => m.MoveId));
    }
}
