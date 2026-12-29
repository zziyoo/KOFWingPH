using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;

namespace NewKOF.Game;

public enum DummyStance
{
    Stand,
    Crouch,
    Jump,
    WalkToward,
    WalkAway,
    Throw,
    Rush,
    RunToward,
    BackDash,
    NormalJump,
    Hop,
    HyperHop,
    SuperJump,
    Attack,
    Ai,
    Manual,
}

public enum DummyGuard
{
    Never,
    Always,
    AfterFirstHit,
    Crouch,
    Smart,
}

/// <summary>
/// Practice dummy policy. It produces ordinary <see cref="InputBits"/> for the second
/// seat; the authoritative simulation sees a normal input source and still performs all
/// command recognition, movement, guarding, hitstun and damage itself.
/// </summary>
public sealed class TrainingDirector
{
    private int _lastHealth = int.MaxValue;
    private bool _hasBeenHit;

    public DummyStance Stance { get; set; } = DummyStance.Stand;
    public DummyGuard Guard { get; set; } = DummyGuard.Never;
    public AiDifficulty AiDifficulty { get; set; } = AiDifficulty.Normal;
    public AiTactic AiTactic { get; set; } = AiTactic.Balanced;
    public FightRoster? Roster { get; set; }
    public TrainingRecordings Recordings { get; } = new();
    public DummyRecorder Recorder => Recordings.Current;

    public bool HasBeenHit => _hasBeenHit;

    public void Reset()
    {
        _lastHealth = int.MaxValue;
        _hasBeenHit = false;
        // Reset position/state stops any active recording/playback and rewinds the cursor,
        // but keeps the recorded clip usable for replay; leaving training creates a new director.
        Recordings.StopRecording();
        Recordings.StopPlayback();
    }

    public InputBits Build(BattleState state, InputBits manual)
    {
        FighterState dummy = state.Fighter(1);
        if (_lastHealth == int.MaxValue)
            _lastHealth = dummy.Health;
        else if (dummy.Health < _lastHealth)
            _hasBeenHit = true;
        _lastHealth = dummy.Health;

        if (Stance == DummyStance.Manual)
            return manual;
        if (Stance == DummyStance.Ai)
            return InputBits.None;

        InputBits bits = InputBits.None;
        bool guard = Guard switch
        {
            DummyGuard.Always => true,
            DummyGuard.Crouch => true,
            DummyGuard.AfterFirstHit => _hasBeenHit,
            DummyGuard.Smart => true,
            _ => false,
        };
        bool grounded = dummy.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching or
            FighterLogicState.Blockstun or FighterLogicState.Running or FighterLogicState.RunStop;
        // 跳跃 stance 必须在 PreJump 内继续按住 ↑，否则起跳窗口末帧会被判成小跳/小影跳。
        bool holdsJump = Stance is DummyStance.NormalJump or DummyStance.Hop
            or DummyStance.HyperHop or DummyStance.SuperJump;
        if (!grounded && !holdsJump)
            return bits;

        InputBits forward = dummy.Facing == Facing.Right ? InputBits.Right : InputBits.Left;
        InputBits back = dummy.Facing == Facing.Right ? InputBits.Left : InputBits.Right;

        if (guard)
        {
            bits |= back;
            bool low = Guard switch
            {
                DummyGuard.Crouch => true,
                DummyGuard.Smart => IsLowThreat(state, dummy),
                _ => Stance == DummyStance.Crouch,
            };
            if (low)
                bits |= InputBits.Down;
            return bits;
        }

        switch (Stance)
        {
            case DummyStance.Crouch:
                bits |= InputBits.Down;
                break;
            case DummyStance.Jump:
                // Pulse the jump edge instead of holding Up forever.
                if (state.Frame % 36 < 3)
                    bits |= InputBits.Up;
                break;
            case DummyStance.WalkToward:
                bits |= forward;
                break;
            case DummyStance.WalkAway:
                bits |= back;
                break;
            case DummyStance.Throw:
                {
                    FighterState player = state.Fighter(0);
                    double distance = Math.Abs(dummy.PositionX.ToDouble() - player.PositionX.ToDouble());
                    if (distance > 44)
                    {
                        bits |= forward;
                    }
                    else if ((state.Frame + 30) % 60 < 3)
                    {
                        bits |= forward;
                        bits |= state.Frame / 60 % 2 == 0 ? InputBits.HeavyPunch : InputBits.HeavyKick;
                    }
                    break;
                }
            case DummyStance.Rush:
                {
                    FighterState player = state.Fighter(0);
                    double distance = Math.Abs(dummy.PositionX.ToDouble() - player.PositionX.ToDouble());
                    if (distance > 34)
                    {
                        bits |= forward;
                    }
                    else if ((state.Frame + 20) % 45 < 3)
                    {
                        bits |= InputBits.HeavyPunch;
                    }
                    break;
                }
            case DummyStance.RunToward:
                {
                    // 正式输入：第一下前、松开、第二下前（双击），然后持续按住前方向。
                    int phase = state.Frame % 48;
                    if (dummy.LogicState is FighterLogicState.Running or FighterLogicState.RunStop)
                        bits |= phase < 26 ? forward : InputBits.None;
                    else if (phase is 2 or 4 || phase is > 4 and < 26)
                        bits |= forward;
                    break;
                }
            case DummyStance.BackDash:
                {
                    // 正式输入：后、松开、后再双击；其余时间站桩。
                    int phase = state.Frame % 40;
                    if (phase is 2 or 4)
                        bits |= back;
                    break;
                }
            case DummyStance.NormalJump:
                // 持续按住上通过起跳窗口 → 普通跳。
                if (state.Frame % 60 is >= 4 and <= 11)
                    bits |= InputBits.Up;
                break;
            case DummyStance.Hop:
                // 只在预备窗口内按下 → 小跳。
                if (state.Frame % 60 == 4)
                    bits |= InputBits.Up;
                break;
            case DummyStance.HyperHop:
                // 下预输入 + 短按上 → 小影跳。
                if (state.Frame % 70 == 4)
                    bits |= InputBits.Down;
                else if (state.Frame % 70 == 5)
                    bits |= InputBits.Up;
                break;
            case DummyStance.SuperJump:
                // 下预输入 + 持续按住上 → 大影跳。
                if (state.Frame % 70 == 4)
                    bits |= InputBits.Down;
                else if (state.Frame % 70 is >= 5 and <= 15)
                    bits |= InputBits.Up;
                break;
            case DummyStance.Attack:
                {
                    // 靠近到攻击距离后周期性出重拳；用于验证移动状态被命中后的受击切换。
                    FighterState player = state.Fighter(0);
                    double distance = Math.Abs(dummy.PositionX.ToDouble() - player.PositionX.ToDouble());
                    if (distance > 56)
                    {
                        bits |= forward;
                    }
                    else if ((state.Frame + 10) % 36 < 3)
                    {
                        bits |= InputBits.HeavyPunch;
                    }
                    break;
                }
        }
        return bits;
    }

    /// <summary>Smart guard reads the opponent's committed move/projectile height only.</summary>
    private bool IsLowThreat(BattleState state, FighterState dummy)
    {
        if (Roster is null)
            return false;
        FighterState player = state.Fighter(0);
        if (player.IsInMove && player.MoveId is { } moveId &&
            Roster.Fighter(0).FindMoveById(moveId) is { } move)
        {
            foreach (AttackDefinition attack in move.Attacks)
                if (attack.Height == AttackHeight.Low)
                    return true;
            foreach (ProjectileDefinition projectile in move.Projectiles)
                if (projectile.Hit.Height == AttackHeight.Low && player.MoveElapsedFrames < move.TotalFrames)
                    return true;
        }
        foreach (ProjectileState projectile in state.Projectiles)
        {
            if (projectile.OwnerFighterId != 0) continue;
            if (Roster.Fighter(projectile.DefinitionOwner).FindMoveById(projectile.SourceMoveId) is not { } source) continue;
            foreach (ProjectileDefinition definition in source.Projectiles)
                if (definition.ProjectileTypeId == projectile.TypeId &&
                    definition.Hit.Height == AttackHeight.Low &&
                    Math.Abs(projectile.PositionX.ToDouble() - dummy.PositionX.ToDouble()) < 420)
                    return true;
        }
        return false;
    }

    public static string StanceName(DummyStance stance) => stance switch
    {
        DummyStance.Stand => L10n.T("stance.stand"),
        DummyStance.Crouch => L10n.T("stance.crouch"),
        DummyStance.Jump => L10n.T("stance.jump"),
        DummyStance.WalkToward => L10n.T("stance.walkToward"),
        DummyStance.WalkAway => L10n.T("stance.walkAway"),
        DummyStance.Throw => L10n.T("stance.throw"),
        DummyStance.Rush => L10n.T("stance.rush"),
        DummyStance.RunToward => L10n.T("stance.runToward"),
        DummyStance.BackDash => L10n.T("stance.backDash"),
        DummyStance.NormalJump => L10n.T("stance.normalJump"),
        DummyStance.Hop => L10n.T("stance.hop"),
        DummyStance.HyperHop => L10n.T("stance.hyperHop"),
        DummyStance.SuperJump => L10n.T("stance.superJump"),
        DummyStance.Attack => L10n.T("stance.attack"),
        DummyStance.Ai => L10n.T("stance.ai"),
        _ => L10n.T("stance.manual"),
    };

    public static string GuardName(DummyGuard guard) => guard switch
    {
        DummyGuard.AfterFirstHit => L10n.T("guard.afterFirstHit"),
        DummyGuard.Always => L10n.T("guard.always"),
        DummyGuard.Crouch => L10n.T("guard.crouch"),
        DummyGuard.Smart => L10n.T("guard.smart"),
        _ => L10n.T("guard.never"),
    };

    public static string DifficultyName(AiDifficulty difficulty) => difficulty switch
    {
        AiDifficulty.Easy => L10n.T("ai.easy"),
        AiDifficulty.Normal => L10n.T("ai.normal"),
        AiDifficulty.Hard => L10n.T("ai.hard"),
        _ => L10n.T("ai.expert"),
    };

    public static string TacticName(AiTactic tactic) => tactic switch
    {
        AiTactic.Offensive => L10n.T("tactic.offensive"),
        AiTactic.Defensive => L10n.T("tactic.defensive"),
        _ => L10n.T("tactic.balanced"),
    };
}

/// <summary>Two-phase input source that replaces only the dummy seat after sampling.</summary>
public sealed class TrainingInputSource : IInputSource
{
    private readonly InputBuffer _base;
    private readonly TrainingDirector _director;
    private readonly Func<BattleState?> _state;
    private readonly FightRoster? _roster;
    private readonly List<FrameInput> _history = new();
    private FrameInput _baseInput;
    private FrameInput _effective;
    private int _preparedFrame = -1;
    private TrainingDummyAiDriver? _aiDriver;
    private AiDifficulty _driverDifficulty;
    private AiTactic _driverTactic;
    private InputBits _pendingDummyBits;
    private Facing _pendingDummyFacing;
    private bool _hasPendingRecord;
    private bool _aiPreparedThisFrame;

    public TrainingInputSource(InputBuffer baseBuffer, TrainingDirector director,
        Func<BattleState?> state, FightRoster? roster = null)
    {
        _base = baseBuffer;
        _director = director;
        _state = state;
        _roster = roster;
        if (_roster is not null)
            director.Roster = _roster;
    }

    internal Func<FrameInput, FrameInput>? LessonInput { get; set; }
    public FrameInput LastEffective => _effective;
    public IReadOnlyList<FrameInput> History => _history;
    public bool DummyAiActive => _director.Stance == DummyStance.Ai && _aiDriver is not null;
    public string? DummyAiAction => _aiDriver?.Action;
    public string? DummyAiTarget => _aiDriver?.TargetMove;

    public FrameInput Prepare(int frame)
    {
        if (_preparedFrame == frame)
            return _effective;
        _baseInput = _base.Prepare(frame);
        BattleState? state = _state();
        InputBits dummy;
        _hasPendingRecord = false;
        _aiPreparedThisFrame = false;
        if (LessonInput is not null)
        {
            _effective = LessonInput(_baseInput);
            _preparedFrame = frame;
            return _effective;
        }
        if (state is null)
        {
            dummy = _baseInput.Player2;
        }
        else
        {
            Facing facing = state.Fighter(1).Facing;
            _pendingDummyFacing = facing;
            bool playing = _director.Recordings.TryNext(facing, out InputBits replay);
            if (playing)
                dummy = replay;
            else if (_director.Stance == DummyStance.Ai)
                dummy = PrepareDummyAi(state);
            else
                dummy = _director.Build(state, _baseInput.Player2);
            if (_director.Recorder.Recording)
            {
                _pendingDummyBits = dummy;
                _hasPendingRecord = true;
            }
        }
        _effective = new FrameInput(frame, _baseInput.Player1, dummy);
        _preparedFrame = frame;
        return _effective;
    }

    private InputBits PrepareDummyAi(BattleState state)
    {
        if (_roster is null)
            return InputBits.None;
        if (_aiDriver is null || _driverDifficulty != _director.AiDifficulty ||
            _driverTactic != _director.AiTactic || _aiDriver.NextFrame != state.Frame)
        {
            _aiDriver = new TrainingDummyAiDriver(_director.AiDifficulty, _director.AiTactic, 1,
                state.Frame, _roster.Fighter(1).FighterId);
            _driverDifficulty = _director.AiDifficulty;
            _driverTactic = _director.AiTactic;
        }
        _aiPreparedThisFrame = true;
        return _aiDriver.Prepare(state, _roster);
    }

    public void Commit(FrameInput input)
    {
        if (input != _effective)
            throw new InvalidOperationException("Committed training input does not match the prepared frame.");
        _base.Commit(_baseInput);
        _history.Add(input);
        if (_history.Count > 240)
            _history.RemoveRange(0, _history.Count - 240);
        if (_hasPendingRecord && _director.Recorder.Recording)
            _director.Recorder.Record(_pendingDummyBits, _pendingDummyFacing);
        if (_aiPreparedThisFrame)
            _aiDriver?.Commit();
        _aiPreparedThisFrame = false;
        _hasPendingRecord = false;
        _preparedFrame = -1;
    }
}
