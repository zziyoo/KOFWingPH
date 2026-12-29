using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;

namespace NewKOF.Game;

/// <summary>
/// Session-local dummy clips. Each slot retains its input, facing policy and start delay.
/// Only the selected slot can be active. The ordinary recorder still owns all playback frames.
/// </summary>
public sealed class TrainingRecordings
{
    public const int SlotCount = 8;
    public const int MaxDelayFrames = 600;

    private readonly DummyRecorder[] _clips = Enumerable.Range(0, SlotCount).Select(_ => new DummyRecorder()).ToArray();
    private readonly int[] _delays = new int[SlotCount];
    private int _preview;

    public int SelectedSlot { get; private set; }
    public DummyRecorder At(int slot) => _clips[slot];
    public DummyRecorder Current => At(SelectedSlot);

    public int StartDelayFrames
    {
        get => _delays[SelectedSlot];
        set => _delays[SelectedSlot] = Math.Clamp(value, 0, MaxDelayFrames);
    }

    public int RemainingDelayFrames { get; private set; }
    public bool PlaybackPaused { get; set; }

    /// <summary>Zero-based frame ready to be played, or the last captured frame while recording.</summary>
    public int PreviewIndex => Current.Recording ? Math.Max(Current.FrameCount - 1, 0)
        : Current.Playing ? Current.Cursor : Math.Min(_preview, Math.Max(Current.FrameCount - 1, 0));

    public void SelectSlot(int slot)
    {
        int next = ((slot % SlotCount) + SlotCount) % SlotCount;
        if (next == SelectedSlot)
            return;
        StopRecording();
        StopPlayback();
        SelectedSlot = next;
    }

    internal void Restore(DummyRecorder validated, int delay)
    {
        StopPlayback();
        _clips[SelectedSlot] = validated;
        StartDelayFrames = delay;
    }

    public void StartRecording(int logicFrame)
    {
        StopPlayback();
        Current.StartRecording(logicFrame);
    }

    public void StopRecording() => Current.StopRecording();

    public void Clear()
    {
        StopPlayback();
        Current.Clear();
    }

    public bool StartPlayback(bool loop, bool fromPreview = false)
    {
        int start = fromPreview ? PreviewIndex : 0;
        if (!Current.StartPlayback(loop))
            return false;
        PlaybackPaused = false;
        RemainingDelayFrames = StartDelayFrames;
        AdvanceTo(start);
        return true;
    }

    public void StopPlayback()
    {
        Current.StopPlayback();
        PlaybackPaused = false;
        RemainingDelayFrames = 0;
        _preview = 0;
    }

    public InputBits Preview(Facing facing)
    {
        if (!Current.HasRecording)
            return InputBits.None;
        DummyRecorder.RecordedFrame frame = Current.Frames[PreviewIndex];
        return Current.DirectionMode == DummyRecordDirectionMode.World
            ? (InputBits)frame.RawBits
            : DummyRecorder.Resolve((InputBits)frame.RelativeBits, facing);
    }

    public bool Seek(int index)
    {
        if (!Current.HasRecording || Current.Recording)
            return false;
        _preview = Math.Clamp(index, 0, Current.FrameCount - 1);
        if (Current.Playing)
        {
            // Repositioning a running clip skips the lead-in, preserving a paused preview.
            if (_preview < Current.Cursor)
                Current.StartPlayback(Current.Loop);
            AdvanceTo(_preview);
            RemainingDelayFrames = 0;
        }
        return true;
    }

    private void AdvanceTo(int index)
    {
        // The recorder owns its cursor. Discard skipped frames without feeding the simulator.
        for (int i = Current.Cursor; i < index; i++)
            Current.TryNext(Facing.Right, out _);
    }

    /// <summary>
    /// Called once per sampled logic frame. Silence during a delay or playback pause prevents
    /// the fallback dummy policy from moving the fighter. A loop does not repeat the lead-in.
    /// </summary>
    public bool TryNext(Facing facing, out InputBits bits)
    {
        bits = InputBits.None;
        if (!Current.Playing)
            return false;
        if (PlaybackPaused)
            return true;
        if (RemainingDelayFrames > 0)
        {
            RemainingDelayFrames--;
            return true;
        }
        bool played = Current.TryNext(facing, out bits);
        if (!Current.Playing)
            _preview = 0; // A second Play Once starts a full run unless the player seeks again.
        return played;
    }
}
