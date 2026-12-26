using System.Text.Json;
using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.Input;

namespace AdaptiveLab;

internal sealed record Dataset(Sample[] Train, Sample[] Valid, Sample[] Test, int[] Games, int Skipped)
{
    public static IEnumerable<string> Files(string dir) =>
        Directory.EnumerateFiles(dir, "*.nklog").Where(p => Guid.TryParseExact(Path.GetFileNameWithoutExtension(p), "N", out _))
            .OrderBy(p => p, StringComparer.Ordinal);

    public static Dataset Read(string directory, string fighter, string mode)
    {
        var games = new SortedDictionary<string, List<Sample>>(StringComparer.Ordinal);
        int skipped = 0;
        foreach (var file in Files(directory))
        {
            using var input = new StreamReader(file);
            var head = JsonSerializer.Deserialize<CaptureHeader>(input.ReadLine() ?? "")!;
            if (head.Fighter != fighter || head.Mode != mode) continue;
            if (head.Version != LocalRecorder.Version || head.Seat is not (0 or 1) ||
                head.Match != Path.GetFileNameWithoutExtension(file)) throw new InvalidDataException("Incompatible match.");
            var game = new List<Sample>();
            var context = new ReactionWindow();
            int last = -1;
            while (input.ReadLine() is { } line)
            {
                var frame = JsonSerializer.Deserialize<CaptureFrame>(line)!;
                if (frame.Frame < 0 || frame.Observation.Length != Vision.Size ||
                    frame.Observation.Any(x => !float.IsFinite(x) || x < -1 || x > 1))
                    throw new InvalidDataException("Bad frame data.");
                if (frame.SegmentStart || frame.Frame != last + 1) context = new ReactionWindow();
                var keys = Vision.Mirror((InputBits)frame.Bits, head.Seat);
                if (context.Seen is { } observed && Vision.IsLegal(keys)) game.Add(new Sample(observed, keys));
                else skipped++;
                context.Commit(frame.Observation);
                last = frame.Frame;
            }
            if (game.Count != 0) games.Add(head.Match, game);
        }
        if (games.Count < 3) throw new InvalidDataException("Need at least three compatible matches for train, validation and test.");
        // All rounds, seats and resumed segments of a match share its split.
        var groups = games.Values.ToArray();
        new Random(9821).Shuffle(groups);
        int hold = Math.Max(1, groups.Length / 5);
        Sample[] Flatten(int start, int count) => groups.Skip(start).Take(count).SelectMany(g => g).ToArray();
        int n = groups.Length - hold * 2;
        return new Dataset(Flatten(0, n), Flatten(n, hold), Flatten(n + hold, hold), [n, hold, hold], skipped);
    }
}
