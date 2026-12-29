using System.Text;
using System.Text.Json;
using NewKOF.BattleCore;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Training;

namespace NewKOF.Game;

public sealed class TrainingRecordingException(string reason, Exception? inner = null) : Exception(reason, inner)
{
    public string Reason { get; } = reason;
}

/// <summary>
/// One named P2 input clip per local file. No battle snapshots or transport state.
/// Both fighter IDs are ordered and include the form, even when two forms share art.
/// </summary>
public sealed class TrainingRecordingLibrary(string directory, string playerId, string dummyId)
{
    internal const string UserDirectory = "user://training_recordings";
    private const string Format = "NewKOF.TrainingRecording";
    private const int SchemaVersion = 1;
    private const int MaxBytes = 128 * 1024;
    private const int InputMaskV1 = 0x0fff; // InputBits.Up through InputBits.SourceZ.

    // Only a short stem can come from the UI. Keep the same rules across Linux and Windows.
    private static bool ValidStem(string name)
    {
        if (name.Length == 0 || name != name.Trim(' ')) return false;
        int count = 0;
        foreach (var rune in name.EnumerateRunes())
            if (++count > 24 || !Rune.IsLetterOrDigit(rune) && rune.Value is not (' ' or '-' or '_'))
                return false;
        string upper = name.ToUpperInvariant();
        if (upper is "CON" or "NUL" or "AUX" or "PRN") return false;
        return !(upper.Length == 4 && (upper[..3] is "COM" or "LPT") && char.IsAsciiDigit(upper[3]));
    }

    private static string CheckedName(string name)
    {
        name = name.Trim(' ');
        if (!ValidStem(name)) throw new TrainingRecordingException("InvalidName");
        return name;
    }

    private static void CheckLocal(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new TrainingRecordingException("Io");
    }

    // Enumeration never parses a save. Broken and incompatible files still occupy their names.
    private string[] Files()
    {
        try
        {
            CheckLocal(directory);
            return Directory.EnumerateFiles(directory)
                .Where(path => path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                    && ValidStem(Path.GetFileNameWithoutExtension(path)))
                .Order(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch (Exception ex) when (ex is DirectoryNotFoundException or FileNotFoundException) { return []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new TrainingRecordingException("Io", ex);
        }
    }

    public string[] ListNames() => Files().Select(path => Path.GetFileNameWithoutExtension(path)).ToArray();

    private string? Find(string name)
    {
        // A user may have copied case-distinct names onto a case-sensitive volume.
        var files = Files();
        return files.FirstOrDefault(path => Path.GetFileNameWithoutExtension(path) == name)
            ?? files.FirstOrDefault(path =>
                string.Equals(Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase));
    }

    private static void RequireStopped(TrainingRecordings clips)
    {
        if (clips.Current.Recording || clips.Current.Playing) throw new TrainingRecordingException("Busy");
    }

    public void Save(string name, TrainingRecordings clips)
    {
        name = CheckedName(name);
        RequireStopped(clips);
        var clip = clips.Current;
        if (!clip.HasRecording) throw new TrainingRecordingException("Empty");
        if (Find(name) != null) throw new TrainingRecordingException("Exists");

        byte[] data = JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = Format, schemaVersion = SchemaVersion,
            coreVersion = BattleCoreInfo.CoreVersion, logicFrameRate = BattleCoreInfo.LogicFrameRate,
            playerId, dummyId, startLogicFrame = clip.StartLogicFrame,
            startDelayFrames = clips.StartDelayFrames, directionMode = clip.DirectionMode.ToString(),
            frameCount = clip.FrameCount,
            frames = clip.Frames.Select(f => new[] { f.RawBits, f.RelativeBits, (int)f.Facing })
        });
        Decode(data); // Never publish a clip the reader would reject.
        string destination = Path.Combine(directory, name + ".json");
        string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            Directory.CreateDirectory(directory);
            CheckLocal(directory);
            try
            {
                File.WriteAllBytes(temporary, data);
                // A name claimed after the initial scan must also be protected.
                File.Move(temporary, destination, overwrite: false);
            }
            finally { File.Delete(temporary); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new TrainingRecordingException(File.Exists(destination) ? "Exists" : "Io", ex);
        }
    }

    public void Load(string name, TrainingRecordings clips)
    {
        name = CheckedName(name);
        RequireStopped(clips);
        if (clips.Current.HasRecording) throw new TrainingRecordingException("Occupied");
        string path = Find(name) ?? throw new TrainingRecordingException("Missing");
        byte[] data;
        try
        {
            CheckLocal(path);
            using var file = File.OpenRead(path);
            long length = file.Length;
            if (length is <= 0 or > MaxBytes) throw new TrainingRecordingException("Invalid");
            data = new byte[length];
            file.ReadExactly(data);
        }
        catch (Exception ex) when (ex is DirectoryNotFoundException or FileNotFoundException)
        {
            throw new TrainingRecordingException("Missing", ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new TrainingRecordingException("Io", ex);
        }

        // Validate and reconstruct on a detached recorder. Even a bad final frame leaves
        // the selected slot, delay, preview and all other slots untouched.
        var (recorder, delay) = Decode(data);
        clips.Restore(recorder, delay);
    }

    private (DummyRecorder Recorder, int Delay) Decode(byte[] data)
    {
        if (data.Length is <= 0 or > MaxBytes) throw new TrainingRecordingException("Invalid");
        try
        {
            using var doc = JsonDocument.Parse(data, new JsonDocumentOptions { MaxDepth = 3 });
            var root = doc.RootElement;
            if (root.GetProperty("schemaVersion").GetInt32() != SchemaVersion ||
                root.GetProperty("format").GetString() != Format ||
                root.GetProperty("coreVersion").GetInt32() != BattleCoreInfo.CoreVersion ||
                root.GetProperty("logicFrameRate").GetInt32() != BattleCoreInfo.LogicFrameRate)
                throw new TrainingRecordingException("Version");
            var keys = new HashSet<string> { "format", "schemaVersion", "coreVersion", "logicFrameRate",
                "playerId", "dummyId", "startLogicFrame", "startDelayFrames", "directionMode", "frameCount", "frames" };
            foreach (var field in root.EnumerateObject())
                if (!keys.Remove(field.Name)) throw new TrainingRecordingException("Invalid");
            if (keys.Count != 0) throw new TrainingRecordingException("Invalid");
            if (root.GetProperty("playerId").GetString() != playerId ||
                root.GetProperty("dummyId").GetString() != dummyId)
                throw new TrainingRecordingException("Fighters");

            int start = root.GetProperty("startLogicFrame").GetInt32();
            int delay = root.GetProperty("startDelayFrames").GetInt32();
            int count = root.GetProperty("frameCount").GetInt32();
            var frames = root.GetProperty("frames");
            if (count is < 1 or > DummyRecorder.MaxFrames || count != frames.GetArrayLength() ||
                start < 0 || start > int.MaxValue - count || delay is < 0 or > TrainingRecordings.MaxDelayFrames)
                throw new TrainingRecordingException("Invalid");
            var recorder = new DummyRecorder();
            recorder.DirectionMode = root.GetProperty("directionMode").GetString() switch
            {
                "Relative" => DummyRecordDirectionMode.Relative,
                "World" => DummyRecordDirectionMode.World,
                _ => throw new TrainingRecordingException("Invalid")
            };
            recorder.StartRecording(start);
            foreach (var frame in frames.EnumerateArray())
            {
                if (frame.GetArrayLength() != 3) throw new TrainingRecordingException("Invalid");
                int raw = frame[0].GetInt32();
                int relative = frame[1].GetInt32();
                var facing = (Facing)frame[2].GetInt32();
                if ((raw & ~InputMaskV1) != 0 || facing is not (Facing.Left or Facing.Right) ||
                    relative != (int)DummyRecorder.Normalize((InputBits)raw, facing))
                    throw new TrainingRecordingException("Invalid");
                recorder.Record((InputBits)raw, facing);
            }
            recorder.StopRecording();
            return (recorder, delay);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or KeyNotFoundException)
        {
            throw new TrainingRecordingException("Invalid", ex);
        }
    }
}
