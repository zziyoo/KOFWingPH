using System.Diagnostics;
using System.Security.Cryptography;

// Diagnostic only. Re-emit a completed proof with the same StreamWriter(path)
// as RecordFrame. Observe externally visible EOF without flushing the writer.
// A growth boundary is not proof of disk latency during the original game.
internal static class FrameWriteProbe
{
    public static void Run(string source, string destination)
    {
        string input = Path.Combine(source, "p1/frames.csv");
        byte[] digest = SHA256.HashData(File.ReadAllBytes(input));
        if (!digest.SequenceEqual(SHA256.HashData(File.ReadAllBytes(Path.Combine(source, "p2/frames.csv")))))
            throw new InvalidDataException("Seats differ.");
        if (Directory.Exists(destination)) throw new IOException("Use a fresh evidence directory.");
        Directory.CreateDirectory(destination);
        string[] rows = File.ReadAllLines(input);
        var changes = new List<(int Index, long Before, long After, double WriteMs)>();
        string path = Path.Combine(destination, "frames.csv");
        using (var writer = new StreamWriter(path))
        using (var observer = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            long before = RandomAccess.GetLength(observer);
            for (int i = 0; i < rows.Length; i++)
            {
                long start = Stopwatch.GetTimestamp();
                writer.WriteLine(rows[i]);
                double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                long after = RandomAccess.GetLength(observer);
                if (before != after || ms >= 16.67) changes.Add((i, before, after, ms));
                before = after;
            }
        }
        if (!digest.SequenceEqual(SHA256.HashData(File.ReadAllBytes(path))))
            throw new InvalidDataException("Rewritten bytes differ. Use the same platform and line endings.");
        var runtime = typeof(StreamWriter).Assembly.Location;
        Console.WriteLine($"runtime={FileVersionInfo.GetVersionInfo(runtime).FileVersion} source={Path.GetFileName(source)} " +
            $"sha256={Convert.ToHexString(digest)} compressed={File.GetAttributes(path).HasFlag(FileAttributes.Compressed)}");
        using var output = new StreamWriter(Path.Combine(destination, "growth.csv"));
        output.WriteLine("round,frame,visibleBefore,visibleAfter,rewriteMs");
        foreach (var c in changes)
        {
            var parts = rows[c.Index].Split(',');
            output.WriteLine(FormattableString.Invariant($"{parts[0]},{parts[1]},{c.Before},{c.After},{c.WriteMs:F6}"));
        }
        var first = changes.First(c => c.After > c.Before);
        var fields = rows[first.Index].Split(',');
        Console.WriteLine(FormattableString.Invariant(
            $"first=R{fields[0]} F{fields[1]} length={first.After} ms={first.WriteMs:F6} over={changes.Count(c => c.WriteMs >= 16.67)}"));
    }
}
