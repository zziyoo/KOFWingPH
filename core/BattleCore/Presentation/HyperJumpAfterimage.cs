using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Presentation;

/// <summary>One sampled pose for a hyper-jump afterimage. Presentation-only metadata.</summary>
public readonly record struct AfterimageSample(
    int Serial,
    int Seat,
    int SpawnFrame,
    double PositionX,
    double PositionY,
    Facing Facing,
    JumpKind JumpKind,
    string Clip,
    int VisualFrame);

/// <summary>
/// Presentation-only timing for the hyper-jump afterimage trail.
///
/// <para>Only small/large hyper jumps (<see cref="JumpKind.HyperHop"/>,
/// <see cref="JumpKind.SuperJump"/>) in the <see cref="FighterLogicState.Airborne"/> or
/// <see cref="FighterLogicState.AirAttack"/> state emit samples. Ordinary short/high
/// jumps and hitstun never emit. The controller never writes battle state; it only
/// decides when to capture a pose and how long a captured pose stays visible.</para>
/// </summary>
public sealed class HyperJumpAfterimageController
{
    public const int LifetimeFrames = 12;
    public const double LifetimeSeconds = LifetimeFrames / 60d;
    public const int SpawnIntervalFrames = 4;
    public const int MaxPerSeat = 3;
    public const float NewestOpacity = 0.75f;
    public const float MiddleOpacity = 0.50f;
    public const float OldestOpacity = 0.25f;

    private readonly List<AfterimageSample> _samples = new();
    private readonly List<double> _ageSeconds = new();
    private readonly bool[] _active = new bool[2];
    private readonly int[] _nextSpawnFrame = { int.MinValue, int.MinValue };
    private readonly int[] _lastSeenFrame = { -1, -1 };
    private int _nextSerial = 1;

    public int GhostCount => _samples.Count;
    public AfterimageSample SampleAt(int index) => _samples[index];
    public double AgeSecondsAt(int index) => _ageSeconds[index];

    public double OpacityAt(int index)
    {
        AfterimageSample target = _samples[index];
        int newerCount = 0;
        for (int i = 0; i < _samples.Count; i++)
            if (i != index && _samples[i].Seat == target.Seat && _samples[i].Serial > target.Serial)
                newerCount++;
        return newerCount switch
        {
            0 => NewestOpacity,
            1 => MiddleOpacity,
            _ => OldestOpacity,
        };
    }

    public static bool IsHyperJump(FighterState fighter) =>
        fighter.HitstopRemainingFrames == 0 &&
        (fighter.LogicState == FighterLogicState.Airborne || fighter.LogicState == FighterLogicState.AirAttack) &&
        fighter.JumpKind is JumpKind.HyperHop or JumpKind.SuperJump;

    /// <summary>Call once per observed logic frame for a seat. True means capture this pose.</summary>
    public bool ShouldSample(int seat, int logicFrame, FighterState fighter)
    {
        if ((uint)seat > 1)
            throw new ArgumentOutOfRangeException(nameof(seat));
        if (logicFrame < _lastSeenFrame[seat])
            ResetSeat(seat);
        if (logicFrame == _lastSeenFrame[seat])
            return false;
        _lastSeenFrame[seat] = logicFrame;

        if (!IsHyperJump(fighter))
        {
            _active[seat] = false;
            return false;
        }

        if (!_active[seat])
        {
            _active[seat] = true;
            _nextSpawnFrame[seat] = logicFrame;
        }
        if (logicFrame < _nextSpawnFrame[seat])
            return false;
        _nextSpawnFrame[seat] = logicFrame + SpawnIntervalFrames;
        return true;
    }

    public AfterimageSample AddSample(int seat, int logicFrame, double positionX, double positionY,
        Facing facing, JumpKind jumpKind, string clip, int visualFrame)
    {
        var sample = new AfterimageSample(_nextSerial++, seat, logicFrame, positionX, positionY,
            facing, jumpKind, clip ?? string.Empty, visualFrame);
        _samples.Add(sample);
        _ageSeconds.Add(0d);
        int seatCount = 0;
        foreach (AfterimageSample existing in _samples)
            if (existing.Seat == seat) seatCount++;
        while (seatCount > MaxPerSeat)
        {
            int oldest = _samples.FindIndex(s => s.Seat == seat);
            _samples.RemoveAt(oldest);
            _ageSeconds.RemoveAt(oldest);
            seatCount--;
        }
        return sample;
    }

    /// <summary>Age all ghosts by real render time; expired samples disappear.</summary>
    public void Advance(double deltaSeconds)
    {
        if (deltaSeconds <= 0 || !double.IsFinite(deltaSeconds))
            return;
        for (int i = _samples.Count - 1; i >= 0; i--)
        {
            double age = _ageSeconds[i] + deltaSeconds;
            if (age >= LifetimeSeconds)
            {
                _samples.RemoveAt(i);
                _ageSeconds.RemoveAt(i);
            }
            else
            {
                _ageSeconds[i] = age;
            }
        }
    }

    public void Reset()
    {
        _samples.Clear();
        _ageSeconds.Clear();
        _nextSerial = 1;
        for (int seat = 0; seat < 2; seat++)
            ResetSeat(seat);
    }

    private void ResetSeat(int seat)
    {
        _active[seat] = false;
        _nextSpawnFrame[seat] = int.MinValue;
        _lastSeenFrame[seat] = -1;
        for (int i = _samples.Count - 1; i >= 0; i--)
        {
            if (_samples[i].Seat != seat) continue;
            _samples.RemoveAt(i);
            _ageSeconds.RemoveAt(i);
        }
    }
}
