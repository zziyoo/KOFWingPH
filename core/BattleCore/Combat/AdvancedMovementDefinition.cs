using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// 一帧急退物理积分结果（不可变）。
/// </summary>
/// <param name="PositionX">积分后的 X 坐标。</param>
/// <param name="PositionY">积分后的 Y 坐标；落地时修正为 0。</param>
/// <param name="VelocityX">积分后的水平速度（逐帧按保留比例衰减）。</param>
/// <param name="VelocityY">积分后的垂直速度（向上为正）。</param>
/// <param name="Landed">本帧是否触地。</param>
public readonly record struct BackDashTick(
    FixedPoint PositionX,
    FixedPoint PositionY,
    FixedPoint VelocityX,
    FixedPoint VelocityY,
    bool Landed);

/// <summary>
/// 原版 Terry 的奔跑与急退参数（阶段 MVP-D-Patch2）。纯数据、按角色配置；
/// 缺省（<c>null</c>）表示该角色保持 Patch1 的步行/跳跃合同，历史配置逐位不变。
///
/// <para><b>数据来源（固定原版 B1.5 泰利 98 版）</b>：</para>
/// <list type="bullet">
/// <item><c>Constants.cns [Velocity]</c>：<c>run.fwd = 6.14453125, 0</c>；
///       <c>run.back = -10, -4.2</c>；<c>yaccel = .56</c>；<c>jump.fwd = 3.5</c>。</item>
/// <item><c>Terry.cmd</c>：<c>FF</c>/<c>BB</c> 均为 <c>time = 10</c>；<c>jump = D, $U</c>，<c>time = 12</c>。</item>
/// <item><c>common_kof.cns</c>：State 100 在 <c>AnimElemTime(2) &gt;= 0</c> 时设置奔跑速度，
///       <c>time &gt;= 14</c> 且不再按住前方向时转 State 101；State 105 在
///       <c>AnimElem = 2</c> 设置 <c>VelSet(-10, -4.2)</c>，随后逐帧
///       <c>VelAdd y = .62</c>、<c>VelMul x = .9</c>，<c>Vel Y &gt; 0 &amp;&amp; Pos Y &gt;= 0</c> 落地。</item>
/// </list>
///
/// <para><b>坐标转换</b>：原版 Y 向下为正；NewKOF 世界 Y 向上为正。急退垂直初速取
/// <see cref="BackDashVerticalSpeed"/> 的绝对值向上，重力向下积分，落地条件改为
/// <c>Y &lt;= 0 &amp;&amp; Vy &lt; 0</c>。</para>
/// </summary>
public sealed class AdvancedMovementDefinition
{
    public const int MaxRunSpeedPerFrameUnits = 48;
    public const int MaxBackDashSpeedUnits = 64;

    public AdvancedMovementDefinition(
        FixedPoint runForwardSpeed,
        int runStartupFrames,
        int runStopFrames,
        int runMinimumFrames,
        int doubleTapWindowFrames,
        FixedPoint backDashHorizontalSpeed,
        FixedPoint backDashVerticalSpeed,
        FixedPoint backDashGravity,
        FixedPoint backDashHorizontalRetention,
        int backDashStartupFrames,
        int backDashLandingFrames,
        int downPrefixWindowFrames,
        FixedPoint hyperJumpHorizontalMultiplier,
        int jumpDirectionBufferFrames = 0)
    {
        ValidateSpeed(runForwardSpeed, nameof(runForwardSpeed), MaxRunSpeedPerFrameUnits);
        ValidateSpeed(backDashHorizontalSpeed, nameof(backDashHorizontalSpeed), MaxBackDashSpeedUnits);
        ValidateSpeed(backDashVerticalSpeed, nameof(backDashVerticalSpeed), MaxBackDashSpeedUnits);
        ValidateSpeed(backDashGravity, nameof(backDashGravity), MovementDefinition.MaxGravityUnits);
        if (backDashHorizontalRetention <= FixedPoint.Zero || backDashHorizontalRetention >= FixedPoint.One)
            throw new ArgumentOutOfRangeException(nameof(backDashHorizontalRetention), backDashHorizontalRetention,
                "急退水平速度保留比例必须在 (0, 1) 内。");
        if (hyperJumpHorizontalMultiplier <= FixedPoint.Zero ||
            hyperJumpHorizontalMultiplier > FixedPoint.FromInt(4))
            throw new ArgumentOutOfRangeException(nameof(hyperJumpHorizontalMultiplier),
                hyperJumpHorizontalMultiplier, "影跳水平倍率必须在 (0, 4] 内。");
        ValidateFrames(runStartupFrames, nameof(runStartupFrames), 0, 30);
        ValidateFrames(runStopFrames, nameof(runStopFrames), 1, 30);
        ValidateFrames(runMinimumFrames, nameof(runMinimumFrames), 0, 120);
        ValidateFrames(doubleTapWindowFrames, nameof(doubleTapWindowFrames), 1, 30);
        ValidateFrames(backDashStartupFrames, nameof(backDashStartupFrames), 0, 30);
        ValidateFrames(backDashLandingFrames, nameof(backDashLandingFrames), 1, 30);
        ValidateFrames(downPrefixWindowFrames, nameof(downPrefixWindowFrames), 0, 30);
        ValidateFrames(jumpDirectionBufferFrames, nameof(jumpDirectionBufferFrames), 0, 30);

        RunForwardSpeed = runForwardSpeed;
        RunStartupFrames = runStartupFrames;
        RunStopFrames = runStopFrames;
        RunMinimumFrames = runMinimumFrames;
        DoubleTapWindowFrames = doubleTapWindowFrames;
        BackDashHorizontalSpeed = backDashHorizontalSpeed;
        BackDashVerticalSpeed = backDashVerticalSpeed;
        BackDashGravity = backDashGravity;
        BackDashHorizontalRetention = backDashHorizontalRetention;
        BackDashStartupFrames = backDashStartupFrames;
        BackDashLandingFrames = backDashLandingFrames;
        DownPrefixWindowFrames = downPrefixWindowFrames;
        HyperJumpHorizontalMultiplier = hyperJumpHorizontalMultiplier;
        JumpDirectionBufferFrames = jumpDirectionBufferFrames;
    }

    /// <summary>原版 <c>velocity.run.fwd.x</c>（世界单位/帧）。</summary>
    public FixedPoint RunForwardSpeed { get; }

    /// <summary>起跑动画第一元素帧数：此前原地，之后按奔跑速度位移（State 100 AnimElemTime(2)）。</summary>
    public int RunStartupFrames { get; }

    /// <summary>停止奔跑动画帧数（State 101）。</summary>
    public int RunStopFrames { get; }

    /// <summary>允许停止/跳跃/攻击取消的最早帧（State 100 <c>time &gt;= 14</c>）。</summary>
    public int RunMinimumFrames { get; }

    /// <summary>66/44 双击有效窗口（Terry.cmd <c>time = 10</c>）。</summary>
    public int DoubleTapWindowFrames { get; }

    /// <summary>急退水平初速大小（原版 -10，方向由朝向决定）。</summary>
    public FixedPoint BackDashHorizontalSpeed { get; }

    /// <summary>急退垂直初速大小（原版 -4.2，转换为世界 Y 向上为正）。</summary>
    public FixedPoint BackDashVerticalSpeed { get; }

    /// <summary>急退逐帧垂直加速度大小（原版 VelAdd y = .62）。</summary>
    public FixedPoint BackDashGravity { get; }

    /// <summary>急退逐帧水平速度保留比例（原版 VelMul x = .9）。</summary>
    public FixedPoint BackDashHorizontalRetention { get; }

    /// <summary>急退起跳前的地面帧数（State 105 第一元素）。</summary>
    public int BackDashStartupFrames { get; }

    /// <summary>急退落地恢复帧数（State 106）。</summary>
    public int BackDashLandingFrames { get; }

    /// <summary>下方向预输入到上方向的有效窗口（Terry.cmd <c>jump time = 12</c>）。</summary>
    public int DownPrefixWindowFrames { get; }

    /// <summary>影跳（下预输入或奔跑衔接）的水平速度倍率（原版 1.5）。</summary>
    public FixedPoint HyperJumpHorizontalMultiplier { get; }

    /// <summary>
    /// 起跳方向意图保留窗口（玩家兼容扩展）：快输入 268/248 时，水平键可能在
    /// 起跳帧之前已经松开；窗口内的最后一次前/后按下边沿仍作为起跳水平方向。
    /// 0 = 关闭，只读取起跳帧当前方向（原版研究配置行为）。
    /// </summary>
    public int JumpDirectionBufferFrames { get; }

    /// <summary>起跑启动帧内是否已经产生位移。</summary>
    public FixedPoint RunSpeedAt(int ticks) =>
        ticks >= RunStartupFrames ? RunForwardSpeed : FixedPoint.Zero;

    /// <summary>
    /// 急退单帧积分。调用方传入帧开始位置/速度，以及该状态已完成的帧数
    /// （进入帧为 0）。<paramref name="facingSign"/> = +1 朝右、-1 朝左。
    /// </summary>
    public BackDashTick StepBackDash(FixedPoint positionX, FixedPoint positionY,
        FixedPoint velocityX, FixedPoint velocityY, int ticks, int facingSign)
    {
        if (ticks < BackDashStartupFrames)
            return new BackDashTick(positionX, positionY, FixedPoint.Zero, FixedPoint.Zero, false);

        FixedPoint vx;
        FixedPoint vy;
        if (ticks == BackDashStartupFrames)
        {
            vx = -facingSign * BackDashHorizontalSpeed;
            vy = BackDashVerticalSpeed;
        }
        else
        {
            vx = velocityX * BackDashHorizontalRetention;
            vy = velocityY - BackDashGravity;
        }

        FixedPoint x = positionX + vx;
        FixedPoint y = positionY + vy;
        if (vy < FixedPoint.Zero && y <= FixedPoint.Zero)
            return new BackDashTick(x, FixedPoint.Zero, FixedPoint.Zero, FixedPoint.Zero, true);
        return new BackDashTick(x, y, vx, vy, false);
    }

    private static void ValidateSpeed(FixedPoint value, string name, int maxUnits)
    {
        if (value <= FixedPoint.Zero)
            throw new ArgumentOutOfRangeException(name, value, "移动速度必须为正（大小）。");
        if (value > FixedPoint.FromInt(maxUnits))
            throw new ArgumentOutOfRangeException(name, value, $"移动速度超过每帧上限 {maxUnits}。");
    }

    private static void ValidateFrames(int value, string name, int min, int max)
    {
        if (value < min || value > max)
            throw new ArgumentOutOfRangeException(name, value, $"{name} 必须在 {min}..{max} 帧。");
    }
}
