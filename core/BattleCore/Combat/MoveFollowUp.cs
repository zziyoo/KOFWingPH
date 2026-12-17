using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Optional input-policy rule. Combat still requires the ordinary player gesture.</summary>
public enum AiFollowUpCondition
{
    None,
    Always,
    GroundedHit,
    AirborneHit,
    AirborneContact,
}

/// <summary>State-local, hitstop-aware double-forward or same-tick chord follow-up. This is not a move's general pre-input buffer.</summary>
public sealed record MoveFollowUp
{
    public MoveFollowUp(string targetMoveId, InputBits button, int motionTicks,
        int captureFirst, int executeFirst, int last, int carryTicks = 0, FixedPoint carryRetention = default, AiFollowUpCondition ai = AiFollowUpCondition.None)
    {
        const InputBits attack = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch | InputBits.HeavyKick;
        int key = (int)button;
        bool chord = motionTicks == 1 && (key & (key-1)) != 0;
        if (string.IsNullOrWhiteSpace(targetMoveId) || (button & attack) != button || key == 0 ||
            (!chord && ((key & (key-1)) != 0 || motionTicks is < 2 or > 30)) || captureFirst < 1 || executeFirst < captureFirst || last < executeFirst ||
            !Enum.IsDefined(ai) || (ai != AiFollowUpCondition.None && !chord && executeFirst < 3) ||
            carryTicks < 0 || (carryTicks == 0 && carryRetention != FixedPoint.Zero) ||
            (carryTicks > 0 && (carryRetention <= FixedPoint.Zero || carryRetention >= FixedPoint.One)))
            throw new ArgumentException("Invalid authored follow-up capture, execution or carry.");
        TargetMoveId = targetMoveId;
        Button = button;
        MotionTicks = motionTicks;
        CaptureFirst = captureFirst;
        ExecuteFirst = executeFirst;
        Last = last;
        CarryTicks = carryTicks;
        CarryRetention = carryRetention;
        Ai = ai;
    }

    public string TargetMoveId { get; }
    public InputBits Button { get; }
    public int MotionTicks { get; }
    public int CaptureFirst { get; }
    public int ExecuteFirst { get; }
    public int Last { get; }
    public int CarryTicks { get; }
    public FixedPoint CarryRetention { get; }
    public AiFollowUpCondition Ai { get; }
    public string Notation => MotionTicks == 1 ? string.Concat(new[] { InputBits.LightPunch, InputBits.LightKick,
        InputBits.HeavyPunch, InputBits.HeavyKick }.Where(b => (Button & b) != 0).Select(ButtonName)) : "66" + ButtonName(Button);

    private static string ButtonName(InputBits button) => button switch
    {
        InputBits.LightPunch => "A", InputBits.LightKick => "B",
        InputBits.HeavyPunch => "C", _ => "D"
    };

    internal bool Captures(RecognitionState previous, RecognitionState current, int frame, int elapsed, int started)
    {
        if (elapsed < CaptureFirst || elapsed > Last || (current.HeldAttacks & Button) != Button ||
            (previous.HeldAttacks & Button) != 0)
            return false;
        if (MotionTicks == 1) return true; // Source declares two independent 1-tick commands.
        if (current.Directions.Count < 3) return false;
        var dirs = current.Directions;
        var end = dirs[^1];
        if (end.Direction != CommandDirection.Forward || end.Frame <= started || frame - end.Frame >= MotionTicks)
            return false;

        // A direction that stayed held cannot act as the first and second tap. Empty and other
        // non-forward directions release F. Do not borrow either tap from earlier states.
        int oldest = Math.Max(started + 1, frame - (MotionTicks - 1));
        for (int index = dirs.Count - 3; index >= 0 && dirs[index].EndFrame >= oldest; index--)
            if (dirs[index].Direction == CommandDirection.Forward)
                return true;
        return false;
    }
}

/// <summary>Optional source-state landing slide instead of an unrelated bounce animation.</summary>
public sealed record LaunchSlide
{
    public LaunchSlide(FixedPoint speed, FixedPoint retention, int stopTick, int duration,
        bool protectsFlight = true, bool protectsSlide = true)
    {
        if (speed <= FixedPoint.Zero || speed > FixedPoint.FromInt(AttackDefinition.MaxLaunchUnits) ||
            retention <= FixedPoint.Zero || retention >= FixedPoint.One || stopTick is < 1 or > 600 ||
            duration <= stopTick || duration > 600)
            throw new ArgumentException("Invalid launch slide.");
        Speed = speed; Retention = retention; StopTick = stopTick; Duration = duration;
        ProtectsFlight = protectsFlight; ProtectsSlide = protectsSlide;
    }
    public FixedPoint Speed { get; }
    public FixedPoint Retention { get; }
    public int StopTick { get; }
    public int Duration { get; }
    public bool ProtectsFlight { get; }
    public bool ProtectsSlide { get; }
}
