using System.Text.Json.Nodes;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;
using NewKOF.Game;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class TrainingRecordingLibraryTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("NewKOF-clips-").FullName;
    private const string P1 = "TerryStrongRisingTackle";
    private const string P2 = "TerryStrongRisingTackleMode2";
    private const string Name = "特瑞 236A";
    private const InputBits Chord = InputBits.Down | InputBits.LightPunch | InputBits.LightKick;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static TrainingRecordings Record()
    {
        var clips = new TrainingRecordings { StartDelayFrames = 1 };
        clips.StartRecording(81);
        clips.Current.Record(Chord | InputBits.Left, Facing.Left);
        clips.Current.Record(Chord | InputBits.Right, Facing.Right);
        clips.Current.Record(InputBits.None, Facing.Right);
        clips.StopRecording();
        return clips;
    }

    private TrainingRecordingLibrary Library(string player = P1, string dummy = P2) =>
        new(_directory, player, dummy);
    private string FilePath => Path.Combine(_directory, Name + ".json");
    private static void Reject(string reason, Action action) =>
        Assert.Equal(reason, Assert.Throws<TrainingRecordingException>(action).Reason);

    [Theory]
    [InlineData(DummyRecordDirectionMode.Relative, InputBits.Right, InputBits.Left)]
    [InlineData(DummyRecordDirectionMode.World, InputBits.Left, InputBits.Right)]
    public void NewSessionReplaysSavedChordsWithOriginalDelayAndFacingPolicy(
        DummyRecordDirectionMode direction, InputBits first, InputBits second)
    {
        var source = Record();
        source.Current.DirectionMode = direction;
        source.Seek(2);
        Library().Save(Name, source);
        Assert.Equal(2, source.PreviewIndex);
        var target = new TrainingRecordings();
        target.SelectSlot(7);
        Library().Load(Name, target);
        Assert.Equal(7, target.SelectedSlot);
        Assert.Equal(3, target.Current.FrameCount);
        Assert.Equal(source.Current.Frames.ToArray(), target.Current.Frames.ToArray());
        Assert.Equal(81, target.Current.StartLogicFrame);
        Assert.Equal(direction, target.Current.DirectionMode);
        Assert.Equal(1, target.StartDelayFrames);
        Assert.False(target.Current.Recording || target.Current.Playing);
        Assert.Equal(0, target.PreviewIndex);

        InputBits Next(Facing facing)
        {
            Assert.True(target.TryNext(facing, out var bits));
            return bits;
        }
        for (int i = 0; i < 2; i++)
        {
            Assert.True(target.StartPlayback(loop: false, fromPreview: true));
            Assert.Equal(InputBits.None, Next(Facing.Right));
            Assert.Equal(Chord | first, Next(Facing.Right));
            target.PlaybackPaused = true;
            Assert.Equal(InputBits.None, Next(Facing.Left));
            Assert.Equal(1, target.Current.Cursor);
            target.PlaybackPaused = false;
            Assert.Equal(Chord | second, Next(Facing.Left));
            Assert.Equal(InputBits.None, Next(Facing.Left));
            Assert.False(target.TryNext(Facing.Right, out _));
        }
    }

    [Fact]
    public void FullLengthClipAndDelayRoundTripWithoutTruncation()
    {
        var source = new TrainingRecordings { StartDelayFrames = 600 };
        source.StartRecording(0);
        for (int i = 0; i < 3600; i++)
            source.Current.Record((InputBits)4095, Facing.Left);
        source.StopRecording();
        Library().Save(Name, source);
        var target = new TrainingRecordings();
        Library().Load(Name, target);
        Assert.Equal(600, target.StartDelayFrames);
        Assert.Equal(3600, target.Current.FrameCount);
        Assert.Equal((ushort)4095, target.Current.Frames[^1].RawBits);
    }

    [Fact]
    public void ListSelectsNamesAndNeverOverwritesFilesEvenIfTheyAppearAfterListing()
    {
        var library = Library();
        var source = Record();
        Assert.Empty(library.ListNames());
        library.Save(" z-2 ", source);
        library.Save("A_1", source);
        Assert.Equal(new[] { "A_1", "z-2" }, library.ListNames());
        Reject("Exists", () => library.Save("a_1", source));
        File.WriteAllText(FilePath, "{");
        Reject("Exists", () => library.Save(Name, source));
        Assert.Equal("{", File.ReadAllText(FilePath));
        Assert.Contains(Name, library.ListNames());
        string chinese = new('拳', 24);
        library.Save(chinese, source);
        Assert.Contains(chinese, library.ListNames());
        Reject("InvalidName", () => library.Save(chinese + "招", source));
        Assert.Empty(Directory.EnumerateFiles(_directory, "*.tmp"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("../a")]
    [InlineData("a\\b")]
    [InlineData("C:drive")]
    [InlineData(".")]
    [InlineData("a.json")]
    [InlineData("COM1")]
    [InlineData("nul")]
    [InlineData("A\nB")]
    public void NameCannotBecomeAPathOrDevice(string name)
    {
        Reject("InvalidName", () => Library().Save(name, Record()));
        Reject("InvalidName", () => Library().Load(name, new TrainingRecordings()));
        Assert.Empty(Directory.EnumerateFiles(_directory));
    }

    [Fact]
    public void SaveAndLoadRespectTransportStateAndNeverReplaceOccupiedSlots()
    {
        var clips = new TrainingRecordings();
        var library = Library();
        Reject("Empty", () => library.Save(Name, clips));
        Reject("Missing", () => library.Load(Name, clips));
        clips.StartRecording(66);
        clips.Current.Record(InputBits.HeavyPunch, Facing.Right);
        Reject("Busy", () => library.Save(Name, clips));
        library.Save(Name, Record());
        Reject("Busy", () => library.Load(Name, clips));
        Assert.True(clips.Current.Recording);
        clips.StopRecording();
        clips.StartPlayback(loop: true);
        clips.PlaybackPaused = true;
        Reject("Busy", () => library.Load(Name, clips));
        Reject("Busy", () => library.Save("other", clips));
        Assert.True(clips.Current.Playing && clips.PlaybackPaused);
        clips.StopPlayback();
        Reject("Occupied", () => library.Load(Name, clips));
        clips.SelectSlot(1);
        library.Load(Name, clips);
        Assert.Equal(3, clips.Current.FrameCount);
        Assert.Equal((ushort)InputBits.HeavyPunch, Assert.Single(clips.At(0).Frames).RawBits);
    }

    [Fact]
    public void EitherSeatChangingFormRefusesLoadAndLeavesTargetIntact()
    {
        const string rb2 = "TerryStrongRisingTackleMode1";
        Library().Save(Name, Record());
        var target = new TrainingRecordings();
        foreach (var other in new[] { Library(P1, rb2), Library(rb2, P2), Library(P2, P1) })
            Reject("Fighters", () => other.Load(Name, target));
        Assert.False(target.Current.HasRecording);
    }

    [Theory]
    [InlineData("format", "\"Snapshot\"", "Version")]
    [InlineData("schemaVersion", "0", "Version")]
    [InlineData("schemaVersion", "2", "Version")]
    [InlineData("coreVersion", "0", "Version")]
    [InlineData("logicFrameRate", "30", "Version")]
    [InlineData("startLogicFrame", "-1")]
    [InlineData("startDelayFrames", "601")]
    [InlineData("startDelayFrames", "-1")]
    [InlineData("directionMode", "\"1\"")]
    [InlineData("directionMode", "\"Other\"")]
    [InlineData("extra", "true")]
    [InlineData("frameCount", "0")]
    [InlineData("frameCount", "3601")]
    [InlineData("frameCount", "2")]
    [InlineData("frameCount", "3.5")]
    [InlineData("frames", "[]")]
    [InlineData("frames", "[[4,8,-1],[0,0,1],[0,0,0]]")]
    [InlineData("frames", "[[4,8,-1],[0,0,1],[4,4,-1]]")]
    [InlineData("frames", "[[4,8,-1],[0,0,1],[4096,4096,1]]")]
    [InlineData("frames", "[[4,8,-1],[0,0,1],[-1,-1,1]]")]
    [InlineData("frames", "[[4,8,-1],[0,0,1],[0,0]]")]
    public void IncompatibleOrMalformedPayloadCannotPartiallyApply(string key, string value, string reason = "Invalid")
    {
        Library().Save(Name, Record());
        var payload = JsonNode.Parse(File.ReadAllBytes(FilePath))!;
        payload[key] = JsonNode.Parse(value);
        string text = payload.ToJsonString();
        File.WriteAllText(FilePath, text);
        var target = new TrainingRecordings { StartDelayFrames = 42 };
        target.Current.DirectionMode = DummyRecordDirectionMode.World;
        Reject(reason, () => Library().Load(Name, target));
        Assert.Equal(text, File.ReadAllText(FilePath));
        Assert.False(target.Current.Recording || target.Current.HasRecording);
        Assert.Equal(42, target.StartDelayFrames);
        Assert.Equal(DummyRecordDirectionMode.World, target.Current.DirectionMode);
    }

    [Fact]
    public void TruncatedDuplicateMissingAndOversizeFilesFailWithoutRepairOrOverwrite()
    {
        Library().Save(Name, Record());
        var json = File.ReadAllText(FilePath);
        var missing = JsonNode.Parse(json)!.AsObject();
        missing.Remove("startDelayFrames");
        foreach (var invalid in new[] { "", json[..^1], json.Insert(1, "\"frameCount\":3,"),
                     missing.ToJsonString(), json.PadRight(128 * 1024 + 1) })
        {
            File.WriteAllText(FilePath, invalid);
            Reject("Invalid", () => Library().Load(Name, new TrainingRecordings()));
            Reject("Exists", () => Library().Save(Name, Record()));
            Assert.Equal(invalid, File.ReadAllText(FilePath));
        }
    }

    [Fact]
    public void InvalidSourceCannotCreateAnUnreadableSave()
    {
        var clips = new TrainingRecordings();
        clips.StartRecording(0);
        clips.Current.Record((InputBits)4096, Facing.Left);
        clips.StopRecording();
        Reject("Invalid", () => Library().Save(Name, clips));
        Assert.Empty(Directory.EnumerateFiles(_directory));
    }

    [Fact]
    public void InaccessibleDirectoryReportsIoAndDoesNotChangeTheClip()
    {
        File.WriteAllText(FilePath, "preserve");
        var library = new TrainingRecordingLibrary(FilePath, P1, P2);
        var clips = Record();
        Reject("Io", () => library.Save(Name, clips));
        Assert.Equal("preserve", File.ReadAllText(FilePath));
        Assert.Equal(3, clips.Current.FrameCount);
    }

    [Fact]
    public void LinkedJsonOutsideTheLibraryIsNeverReadOrOverwritten()
    {
        if (OperatingSystem.IsWindows()) return; // Windows symlink creation requires privileges.
        Library().Save(Name, Record());
        string nested = Path.Combine(_directory, "nested");
        Directory.CreateDirectory(nested);
        File.CreateSymbolicLink(Path.Combine(nested, "linked.json"), FilePath);
        var library = new TrainingRecordingLibrary(nested, P1, P2);
        Reject("Io", () => library.Load("linked", new TrainingRecordings()));
        Reject("Exists", () => library.Save("linked", Record()));
    }

    [Fact]
    public void UnsupportedOldSchemaRejectsBeforeInspectingObsoleteFields()
    {
        const string legacy = """{"schemaVersion":0,"replay":[1,2]}""";
        File.WriteAllText(FilePath, legacy);
        Reject("Version", () => Library().Load(Name, new TrainingRecordings()));
        Reject("Exists", () => Library().Save(Name, Record()));
        Assert.Equal(legacy, File.ReadAllText(FilePath));
    }

    [Fact]
    public void ExplicitSelectionCannotLoadAnotherFileThatOnlyDiffersInCase()
    {
        Library().Save("take", Record());
        string alias = Path.Combine(_directory, "Take.json");
        if (File.Exists(alias)) return; // Case-insensitive volume.
        var other = Record();
        other.StartDelayFrames = 9;
        Library().Save("second", other);
        File.Move(Path.Combine(_directory, "second.json"), alias);
        var names = Library().ListNames();
        Assert.Equal(2, names.Length);
        foreach (var name in names)
        {
            var target = new TrainingRecordings();
            Library().Load(name, target);
            Assert.Equal(name == "take" ? 1 : 9, target.StartDelayFrames);
        }
    }
}
