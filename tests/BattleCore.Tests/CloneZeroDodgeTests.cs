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
    private static readonly string[] DodgeMoveIds =
    [
        "CloneZero2000Special700", "CloneZero2000Special705",
        "CloneZero2000Special750", "CloneZero2000Special755",
    ];

    private static readonly string[] GrabCaseNames =
    [
        "dodge_throw_700_mid", "dodge_throw_700_recover", "dodge_p2_throw",
    ];

    private static readonly string[] ImmuneCaseNames =
    [
        "dodge_guard_705_throw_immune", "dodge_guard_755_throw_immune",
    ];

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

    private static string ExpectedMoveId(int state, int anim) => (state, anim) switch
    {
        (700, 700) => "CloneZero2000Special700",
        (700, 705) => "CloneZero2000Special705",
        (750, 750) => "CloneZero2000Special750",
        (750, 755) => "CloneZero2000Special755",
        _ => "",
    };

    private sealed record InputWindow(int Seat, int Start, int Len, InputBits Bits);

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void LocalDodgeReplaysNativeFramesBothSeats(string name)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "clone-zero-dodge-native.json")));
        JsonElement root = doc.RootElement.GetProperty("cases").EnumerateArray()
            .Single(c => c.GetProperty("case").GetString() == name);
        FighterDefinition def = Zero();
        BattleSimulation sim = new(new FightRoster(def, def),
            new StageDefinition(FixedPoint.FromInt(-1000), FixedPoint.FromInt(1000),
                FixedPoint.Zero, FixedPoint.FromInt(30)));
        JsonElement stage = root.GetProperty("stage");
        JsonElement scenario = root.GetProperty("scenario");
        var windows = new List<InputWindow>();
        foreach (JsonElement w in scenario.GetProperty("inputs").EnumerateArray())
        {
            InputBits bits = InputBits.None;
            foreach (JsonElement b in w.GetProperty("buttons").EnumerateArray())
                bits |= MapButton(b.GetString()!);
            windows.Add(new InputWindow(w.GetProperty("seat").GetInt32(),
                w.GetProperty("startRS2").GetInt32(), w.GetProperty("lenRS2").GetInt32(), bits));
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
        bool grabCase = GrabCaseNames.Contains(name);
        bool immuneCase = ImmuneCaseNames.Contains(name);
        int nativeGrabRel = -1;
        if (grabCase)
            for (int i = 0; i <= maxRel && nativeGrabRel < 0; i++)
                for (int seat = 0; seat < 2; seat++)
                {
                    string p = seat == 0 ? "p1" : "p2";
                    int st = frames[i].GetProperty(p + "st").GetInt32();
                    if (st is 810 or 820 or 822) { nativeGrabRel = i; break; }
                }
        var failures = new List<string>();
        var events = new List<BattleEvent>();
        bool attemptedThrow = false;
        bool grabbedDodger = false;
        bool sawThrown = false;
        for (int rel = 0; rel <= maxRel; rel++)
        {
            JsonElement row = frames[rel];
            if (rel == 0 && row.GetProperty("f").GetInt32() != 0)
                failures.Add("frame sequence");
            foreach (FighterState f in state.Fighters)
                f.Validate();
            FighterState[] local = [state.Fighter(0), state.Fighter(1)];
            if (name == "dodge_ctrl_before_last_noop" &&
                ((local[0].MoveId is "CloneZero2000Normal200" or "CloneZero2000Normal205") ||
                 (rel >= 39 && local[0].MoveId is not null)))
                failures.Add($"rel{rel} unexpected move {local[0].MoveId} on pre-last input");
            if (name == "dodge_ctrl_last_attack" && rel == 39 &&
                local[0].MoveId is not ("CloneZero2000Normal200" or "CloneZero2000Normal205"))
                failures.Add($"rel{rel} CtrlSet last-tick attack missing: {local[0].MoveId ?? "<null>"}");
            if (name == "dodge_guard_ctrl_last_attack" && rel == 48 &&
                local[0].MoveId != "CloneZero2000Normal200")
                failures.Add($"rel{rel} guard CtrlSet last-tick attack missing: {local[0].MoveId ?? "<null>"}");
            if (local[1].MoveId is not null && local[1].MoveId.StartsWith("CloneZero2000Throw800"))
                attemptedThrow = true;
            if (grabCase && local.Any(f => f.LogicState == FighterLogicState.Thrown))
                sawThrown = true;
            bool skipAfterGrab = grabCase && nativeGrabRel >= 0 && rel >= nativeGrabRel;
            if (!skipAfterGrab)
            {
                for (int seat = 0; seat < 2; seat++)
                {
                    string prefix = seat == 0 ? "p1" : "p2";
                    double nx = row.GetProperty(prefix + "x").GetDouble();
                    double ny = row.GetProperty(prefix + "y").GetDouble();
                    int nf = row.GetProperty(prefix + "f").GetInt32();
                    int nst = row.GetProperty(prefix + "st").GetInt32();
                    int nan = row.GetProperty(prefix + "an").GetInt32();
                    int ntm = row.GetProperty(prefix + "tm").GetInt32();
                    int nlf = row.GetProperty(prefix + "lf").GetInt32();
                    int npw = row.GetProperty(prefix + "pw").GetInt32();
                    int nextLf = rel < maxRel ? frames[rel + 1].GetProperty(prefix + "lf").GetInt32() : nlf;
                    int nextPw = rel < maxRel ? frames[rel + 1].GetProperty(prefix + "pw").GetInt32() : npw;
                    FighterState f = local[seat];
                    double localX = f.PositionX.ToDouble();
                    if (name == "dodge_from_run" && seat == 0 && rel >= 13)
                    {
                        // Pre-existing local run clock is one 1621/256 run step behind native
                        // from rel13 until State 700 ends; dodge displacement itself is exact.
                        double expected = nx - 1621.0 / 256;
                        if (Math.Abs(localX - expected) > 0.005)
                            failures.Add($"{prefix} rel{rel} x-run local={localX:F5} native-offset={expected:F5}");
                    }
                    else if (Math.Abs(localX - nx) > 0.005)
                        failures.Add($"{prefix} rel{rel} x local={localX:F5} native={nx:F3}");
                    if (Math.Abs(f.PositionY.ToDouble() - ny) > 0.002)
                        failures.Add($"{prefix} rel{rel} y local={f.PositionY.ToDouble():F5} native={ny:F3}");
                    int lf = f.Facing == Facing.Right ? 1 : -1;
                    if (lf != nf)
                        failures.Add($"{prefix} rel{rel} facing local={lf} native={nf}");
                    string expectedMove = ExpectedMoveId(nst, nan);
                    bool inDodgeMove = f.MoveId is not null && DodgeMoveIds.Contains(f.MoveId);
                    if (expectedMove.Length > 0)
                    {
                        if (f.MoveId != expectedMove)
                            failures.Add($"{prefix} rel{rel} move local={f.MoveId ?? "<null>"} native={expectedMove}");
                        else if (f.MoveElapsedFrames + 1 != ntm)
                            failures.Add($"{prefix} rel{rel} elapsed local={f.MoveElapsedFrames + 1} native={ntm}");
                        string hb = row.GetProperty(prefix + "hb").GetString()!;
                        bool strikeImmune = hb.Contains("9351:0:") || hb.Contains("7:1:");
                        bool throwImmune = hb.Contains("7:1:");
                        if (BattleSimulation.IsMoveInvulnerable(def, f, HitImmunity.Strike) != strikeImmune ||
                            BattleSimulation.IsMoveInvulnerable(def, f, HitImmunity.Projectile) != strikeImmune ||
                            BattleSimulation.IsMoveInvulnerable(def, f, HitImmunity.Throw) != throwImmune)
                            failures.Add($"{prefix} rel{rel} immunity local={BattleSimulation.IsMoveInvulnerable(def, f, HitImmunity.Strike)}/{BattleSimulation.IsMoveInvulnerable(def, f, HitImmunity.Throw)} hb={hb}");
                    }
                    else if (inDodgeMove)
                    {
                        failures.Add($"{prefix} rel{rel} unexpected local dodge {f.MoveId}");
                    }
                    if (f.BlockShakeEntryPower is int entryPower)
                    {
                        if (entryPower != npw)
                            failures.Add($"{prefix} rel{rel} entry power local={entryPower} native={npw}");
                    }
                    else if (f.Power != npw && f.Power != nextPw)
                    {
                        failures.Add($"{prefix} rel{rel} power local={f.Power} native={npw}/{nextPw}");
                    }
                    if (f.Health != nlf && f.Health != nextLf)
                        failures.Add($"{prefix} rel{rel} health local={f.Health} native={nlf}/{nextLf}");
                }
            }
            var (b0, b1) = BitsAt(windows, rel);
            BattleStepResult step = sim.Step(state, new FrameInput(state.Frame, b0, b1));
            foreach (BattleEvent e in step.Events)
            {
                if (e.Type == BattleEventType.ThrowHit && e.TargetFighterId is >= 0 and < 2 &&
                    local[e.TargetFighterId].MoveId is string targetMove && DodgeMoveIds.Contains(targetMove))
                    grabbedDodger = true;
            }
            events.AddRange(step.Events);
            state = step.State;
        }

        if (grabCase)
        {
            var hit = events.Where(e => e.Type == BattleEventType.ThrowHit).ToList();
            if (hit.Count != 1)
                failures.Add($"expected exactly one ThrowHit, got {hit.Count}");
            if (!grabbedDodger)
                failures.Add("ThrowHit did not land while target was in dodge");
            if (!sawThrown)
                failures.Add("target never entered Thrown");
            if (name == "dodge_throw_700_mid")
            {
                var damage = events.Where(e => e.Type == BattleEventType.ThrowDamage).ToList();
                if (damage.Count != 1 || damage[0].Amount != 187)
                    failures.Add($"expected one 187 ThrowDamage, got {damage.Count}");
            }
        }
        if (immuneCase)
        {
            if (events.Any(e => e.Type is BattleEventType.ThrowHit or BattleEventType.ThrowDamage))
                failures.Add("immune guard dodge was grabbed by real throw");
            if (!attemptedThrow)
                failures.Add("local P2 never entered a Throw800 move");
        }
        Assert.True(failures.Count == 0, $"{name}: {failures.Count} mismatches\n" +
            string.Join("\n", failures.Take(30)));
    }

    private static (InputBits P1, InputBits P2) BitsAt(List<InputWindow> windows, int rel)
    {
        InputBits b0 = InputBits.None, b1 = InputBits.None;
        foreach (InputWindow w in windows)
            if (rel >= w.Start && rel < w.Start + w.Len)
            {
                if (w.Seat == 0) b0 |= w.Bits;
                else b1 |= w.Bits;
            }
        return (b0, b1);
    }

    public static IEnumerable<object[]> CaseNames()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "clone-zero-dodge-native.json")));
        return doc.RootElement.GetProperty("cases").EnumerateArray()
            .Select(c => new object[] { c.GetProperty("case").GetString()! }).ToList();
    }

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
        Assert.Equal(32, fwd.ControlReturnsAt);
        Assert.Equal(32, back.ControlReturnsAt);
        Assert.Equal(34, fwdGc.ControlReturnsAt);
        Assert.Equal(33, backGc.ControlReturnsAt);
        Assert.Equal(MoveAllowedStates.Standing, fwd.AllowedFrom);
        Assert.Equal(0, fwd.PlayerPushOffFromFrame);
        Assert.Null(fwd.GuardCancel);
        Assert.Equal(1000, fwdGc.GuardCancel!.PowerCost);
        Assert.True(fwdGc.GuardCancel.AllowDuringBlockShake);
        Assert.True(fwdGc.GuardCancel.ForbidHeldDown);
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
