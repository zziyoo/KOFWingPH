using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>
/// 移动指令所需的相对方向边沿记录（MVP-D-Patch2）：最近一次前/后/下方向
/// <b>按下边沿</b>的逻辑帧，以及上一帧的电平。它随权威快照携带，
/// 使 66/44 双击与下方向预输入可确定重放。
/// </summary>
public readonly record struct MovementInputState(
    int ForwardPressFrame,
    int BackPressFrame,
    int DownPressFrame,
    bool ForwardHeld,
    bool BackHeld,
    bool DownHeld,
    bool UpHeld = false)
{
    /// <summary>尚未观察到任何输入（三个边沿帧均为 -1）。</summary>
    public static readonly MovementInputState Initial = new(-1, -1, -1, false, false, false);

    /// <summary>Committed ground walk uses directional intent, including at a
    /// clamped wall; contact pushing a stationary root is not a walk.</summary>
    public bool HasStandingWalkIntent(FighterLogicState before,FighterLogicState after,FixedPoint height) =>
        after==FighterLogicState.Standing && height==FixedPoint.Zero && !before.IsAirborneLike() && ForwardHeld!=BackHeld;

    /// <summary>推进一帧：电平整体替换，只有 0→1 才刷新按下边沿帧。</summary>
    public MovementInputState Advance(RelativeInput input, int frame) => new(
        input.Forward && !ForwardHeld ? frame : ForwardPressFrame,
        input.Back && !BackHeld ? frame : BackPressFrame,
        input.Down && !DownHeld ? frame : DownPressFrame,
        input.Forward,
        input.Back,
        input.Down,
        input.Up);

    /// <summary>本帧是否构成前方向双击（第二次按下边沿，且与上一次间隔不超过窗口）。</summary>
    public bool IsForwardDoubleTap(bool forwardHeldNow, int frame, int windowFrames) =>
        forwardHeldNow && !ForwardHeld && ForwardPressFrame >= 0 &&
        frame - ForwardPressFrame <= windowFrames;

    /// <summary>本帧是否构成后方向双击。</summary>
    public bool IsBackDoubleTap(bool backHeldNow, int frame, int windowFrames) =>
        backHeldNow && !BackHeld && BackPressFrame >= 0 &&
        frame - BackPressFrame <= windowFrames;

    /// <summary>下方向是否在窗口内作为预输入出现（含上一帧仍按住下）。</summary>
    public bool HasDownPrefix(int frame, int windowFrames) =>
        DownHeld || (DownPressFrame >= 0 && frame - DownPressFrame <= windowFrames);
}
