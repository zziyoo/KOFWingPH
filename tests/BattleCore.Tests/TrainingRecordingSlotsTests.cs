using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;
using NewKOF.Game;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class TrainingRecordingSlotsTests
{
    private static readonly InputBits ForwardA = InputBits.Right | InputBits.LightPunch;
    private static readonly InputBits MirroredA = InputBits.Left | InputBits.LightPunch;

    private static void Record(TrainingRecordings clips, params InputBits[] frames)
    {
        clips.StartRecording(100);
        foreach (InputBits frame in frames)
            clips.Current.Record(frame, Facing.Right);
        clips.StopRecording();
    }

    private static InputBits Next(TrainingRecordings clips, Facing facing = Facing.Right)
    {
        Assert.True(clips.TryNext(facing, out InputBits bits));
        return bits;
    }

    [Fact]
    public void SlotSelectionWrapsAndRetainsIndependentDirectionsDelaysAndContents()
    {
        var clips = new TrainingRecordings();
        Assert.Equal(8, TrainingRecordings.SlotCount);
        for (int i = 0; i < TrainingRecordings.SlotCount; i++)
        {
            clips.SelectSlot(i);
            clips.StartDelayFrames = i * 10;
            clips.Current.DirectionMode = i % 2 == 0 ? DummyRecordDirectionMode.Relative : DummyRecordDirectionMode.World;
            Record(clips, Enumerable.Repeat(ForwardA, i + 1).ToArray());
        }

        clips.SelectSlot(8);
        Assert.Equal(0, clips.SelectedSlot);
        clips.SelectSlot(-1);
        Assert.Equal(7, clips.SelectedSlot);
        for (int i = 0; i < TrainingRecordings.SlotCount; i++)
        {
            clips.SelectSlot(i);
            Assert.Same(clips.At(i), clips.Current);
            Assert.Equal(i + 1, clips.Current.FrameCount);
            Assert.Equal(i * 10, clips.StartDelayFrames);
            Assert.Equal(i % 2 == 0 ? MirroredA : ForwardA, clips.Preview(Facing.Left));
        }
    }

    [Fact]
    public void RerecordAndClearAffectOnlyTheActiveSlotAndStopItsOldPlayback()
    {
        var clips = new TrainingRecordings();
        clips.StartRecording(0);
        clips.Current.Record(ForwardA, Facing.Right);
        clips.SelectSlot(1);
        Assert.False(clips.At(0).Recording);
        Assert.False(clips.StartPlayback(false));
        Assert.False(clips.Seek(0));
        Assert.Equal(InputBits.None, clips.Preview(Facing.Right));
        Record(clips, InputBits.Down, InputBits.HeavyKick);
        Assert.True(clips.StartPlayback(true));
        clips.PlaybackPaused = true;
        clips.SelectSlot(0);
        Assert.False(clips.At(1).Playing);
        Assert.False(clips.PlaybackPaused);
        Assert.Equal(ForwardA, clips.Preview(Facing.Right));
        Record(clips, InputBits.HeavyPunch);
        Assert.Equal(1, clips.Current.FrameCount);
        Assert.Equal(InputBits.HeavyPunch, clips.Preview(Facing.Left));
        Assert.True(clips.StartPlayback(true));
        clips.Clear();
        Assert.False(clips.TryNext(Facing.Right, out _));
        Assert.False(clips.Current.HasRecording);
        Assert.Equal(2, clips.At(1).FrameCount);
    }

    [Fact]
    public void PauseFreezesBothTheDelayAndClipCursorAndDelayOccursOnlyOncePerStart()
    {
        var clips = new TrainingRecordings { StartDelayFrames = 2 };
        Record(clips, ForwardA, InputBits.Down);
        Assert.True(clips.StartPlayback(true));
        Assert.Equal(InputBits.None, Next(clips));
        clips.PlaybackPaused = true;
        Assert.Equal(InputBits.None, Next(clips));
        Assert.Equal(1, clips.RemainingDelayFrames);
        clips.PlaybackPaused = false;
        Assert.Equal(InputBits.None, Next(clips));
        Assert.Equal(0, clips.Current.Cursor);
        Assert.Equal(ForwardA, Next(clips));
        clips.PlaybackPaused = true;
        Assert.Equal(InputBits.None, Next(clips));
        Assert.Equal(1, clips.Current.Cursor);
        clips.PlaybackPaused = false;
        Assert.Equal(InputBits.Down, Next(clips));
        Assert.Equal(MirroredA, Next(clips, Facing.Left));
        Assert.Equal(InputBits.Down, Next(clips, Facing.Left));
        Assert.Equal(2, clips.Current.CompletedLoops);
        clips.StopPlayback();
        Assert.True(clips.StartPlayback(false));
        Assert.Equal(2, clips.RemainingDelayFrames);
    }

    [Theory]
    [InlineData(DummyRecordDirectionMode.Relative)]
    [InlineData(DummyRecordDirectionMode.World)]
    public void ReplayAndPreviewRespectRecordedAndCurrentFacingOnEveryFrame(DummyRecordDirectionMode mode)
    {
        var clips = new TrainingRecordings();
        clips.Current.DirectionMode = mode;
        clips.StartRecording(501);
        clips.Current.Record(ForwardA, Facing.Right);
        clips.Current.Record(MirroredA, Facing.Left);
        Assert.Equal(1, clips.PreviewIndex);
        Assert.False(clips.Seek(0));
        clips.StopRecording();

        for (int pass = 0; pass < 3; pass++)
        {
            Assert.Equal(0, clips.PreviewIndex);
            Assert.True(clips.StartPlayback(false, fromPreview: true));
            foreach (Facing facing in new[] { Facing.Left, Facing.Right })
            {
                bool relative = mode == DummyRecordDirectionMode.Relative;
                InputBits expected = (facing == Facing.Left) == relative ? MirroredA : ForwardA;
                Assert.Equal(expected, clips.Preview(facing));
                Assert.Equal(expected, Next(clips, facing));
            }
            Assert.False(clips.Current.Playing);
            Assert.False(clips.TryNext(Facing.Right, out _));
        }
    }

    [Fact]
    public void SeekClampsAndCanStartOrResumeFromAPausedPreviewWithoutMutatingTheClip()
    {
        var clips = new TrainingRecordings();
        Record(clips, InputBits.Down, ForwardA, InputBits.HeavyKick);
        Assert.True(clips.Seek(100));
        Assert.Equal(2, clips.PreviewIndex);
        Assert.False(clips.Current.Playing);
        Assert.Equal(InputBits.HeavyKick, clips.Preview(Facing.Left));
        Assert.True(clips.StartPlayback(false, fromPreview: true));
        Assert.Equal(InputBits.HeavyKick, Next(clips));
        Assert.False(clips.Current.Playing);

        Assert.True(clips.StartPlayback(true));
        clips.PlaybackPaused = true;
        Assert.True(clips.Seek(2));
        Assert.True(clips.Seek(1));
        Assert.True(clips.PlaybackPaused);
        Assert.Equal(MirroredA, clips.Preview(Facing.Left));
        Assert.Equal(InputBits.None, Next(clips));
        clips.PlaybackPaused = false;
        Assert.Equal(MirroredA, Next(clips, Facing.Left));
        Assert.Equal(InputBits.HeavyKick, Next(clips));
        Assert.True(clips.Current.Playing);
        Assert.True(clips.Seek(-1));
        Assert.Equal(0, clips.PreviewIndex);
        Assert.Equal(InputBits.Down, Next(clips));
        Assert.Equal(3, clips.Current.FrameCount);
    }

    [Fact]
    public void RestartAndClearCancelPendingDelayAndBoundaryValuesAreSafe()
    {
        var clips = new TrainingRecordings { StartDelayFrames = int.MaxValue };
        Assert.Equal(TrainingRecordings.MaxDelayFrames, clips.StartDelayFrames);
        Record(clips, ForwardA);
        Assert.True(clips.StartPlayback(true));
        clips.StartRecording(600);
        Assert.Equal(0, clips.RemainingDelayFrames);
        Assert.False(clips.Current.Playing);
        Assert.Equal(600, clips.Current.StartLogicFrame);
        Assert.Equal(0, clips.Current.FrameCount);
        clips.StartDelayFrames = -5;
        Assert.Equal(0, clips.StartDelayFrames);
        clips.Clear();
        Assert.False(clips.Current.Recording);
        Assert.False(clips.Current.HasRecording);
    }
}
