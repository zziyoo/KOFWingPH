using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Training;

public enum DummyRecordDirectionMode
{
    /// <summary>Forward/back are relative to the dummy's facing while recording and playback.</summary>
    Relative,
    /// <summary>Physical left/right bits are replayed unchanged.</summary>
    World,
}

/// <summary>
/// Logical-frame recording of the dummy seat's effective input bits.
/// Every committed logic frame stores both raw world bits and facing-normalized bits,
/// so hold durations, chords and multi-frame motions replay deterministically.
/// </summary>
public sealed class DummyRecorder
{
    public const int MaxFrames = 3600;

    public readonly record struct RecordedFrame(ushort RawBits, ushort RelativeBits, Facing Facing);

    private readonly List<RecordedFrame> _frames = new();

    public bool Recording { get; private set; }
    public bool Playing { get; private set; }
    public bool Loop { get; private set; }
    public DummyRecordDirectionMode DirectionMode { get; set; } = DummyRecordDirectionMode.Relative;
    public int FrameCount => _frames.Count;
    public int Cursor { get; private set; }
    public int StartLogicFrame { get; private set; }
    public int CompletedLoops { get; private set; }
    public bool HasRecording => _frames.Count > 0;
    public bool RecordingFull { get; private set; }
    public IReadOnlyList<RecordedFrame> Frames => _frames;

    public void StartRecording(int logicFrame)
    {
        Recording = true;
        Playing = false;
        Loop = false;
        RecordingFull = false;
        StartLogicFrame = Math.Max(0, logicFrame);
        Cursor = 0;
        CompletedLoops = 0;
        _frames.Clear();
    }

    public void StopRecording() => Recording = false;

    public void Record(InputBits bits, Facing facing)
    {
        if (!Recording) return;
        if (_frames.Count >= MaxFrames)
        {
            Recording = false;
            RecordingFull = true;
            return;
        }
        _frames.Add(new RecordedFrame((ushort)bits, (ushort)Normalize(bits, facing), facing));
    }

    public bool StartPlayback(bool loop)
    {
        if (_frames.Count == 0) return false;
        Recording = false;
        Playing = true;
        Loop = loop;
        Cursor = 0;
        CompletedLoops = 0;
        return true;
    }

    public void StopPlayback()
    {
        Playing = false;
        Loop = false;
        Cursor = 0;
    }

    /// <summary>Returns the next recorded frame's physical bits; false when stopped or finished.</summary>
    public bool TryNext(Facing facing, out InputBits bits)
    {
        bits = InputBits.None;
        if (!Playing) return false;
        if (_frames.Count == 0 || Cursor >= _frames.Count)
        {
            Playing = false;
            return false;
        }
        RecordedFrame frame = _frames[Cursor++];
        bits = DirectionMode == DummyRecordDirectionMode.World
            ? (InputBits)frame.RawBits
            : Resolve((InputBits)frame.RelativeBits, facing);
        if (Cursor >= _frames.Count)
        {
            if (Loop)
            {
                Cursor = 0;
                CompletedLoops++;
            }
            else
            {
                Playing = false;
                Loop = false;
            }
        }
        return true;
    }

    public void Clear()
    {
        Recording = false;
        Playing = false;
        Loop = false;
        RecordingFull = false;
        Cursor = 0;
        StartLogicFrame = 0;
        CompletedLoops = 0;
        _frames.Clear();
    }

    /// <summary>Normalize raw bits into facing-relative storage (Right = forward, Left = back).</summary>
    public static InputBits Normalize(InputBits bits, Facing facing) =>
        facing == Facing.Right ? bits : SwapHorizontal(bits);

    /// <summary>Convert stored relative bits back into physical bits for the current facing.</summary>
    public static InputBits Resolve(InputBits relativeBits, Facing facing) =>
        facing == Facing.Right ? relativeBits : SwapHorizontal(relativeBits);

    private static InputBits SwapHorizontal(InputBits bits)
    {
        InputBits result = bits & ~(InputBits.Left | InputBits.Right);
        if ((bits & InputBits.Left) != 0) result |= InputBits.Right;
        if ((bits & InputBits.Right) != 0) result |= InputBits.Left;
        return result;
    }
}
