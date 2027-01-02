using System.Text.Json;

namespace NewKOF.Game;

/// <summary>Read-only adapter to the independent FriendRoom --net-proof format.</summary>
internal sealed record NetworkProof(NetworkProof.Peer? P1, NetworkProof.Peer? P2)
{
    internal sealed record Round(int Match, int Verified, int Events, string Hash,
        int Rollbacks, int Replayed, int Longest);

    internal sealed record Peer(int Delay, int Window, string Transport, int? Wire, int? Snapshot,
        int Confirmed, double? MeanRtt, double? P95Rtt, Round[] Rounds);

    public int Count => Math.Max(P1?.Rounds.Length ?? 0, P2?.Rounds.Length ?? 0);

    // Rollback lengths and RTT can legitimately differ. Compare the settings and
    // the confirmed round summaries only. This is not a replay verification.
    public bool? Match => P1 is null || P2 is null ? null :
        P1.Delay == P2.Delay && P1.Window == P2.Window && P1.Transport == P2.Transport &&
        P1.Wire == P2.Wire && P1.Snapshot == P2.Snapshot &&
        P1.Rounds.Select(Summary).SequenceEqual(P2.Rounds.Select(Summary));

    private static (int, int, int, string) Summary(Round round) =>
        (round.Match, round.Verified, round.Events, round.Hash);

    public static string RoomArguments(int delay, int window, bool redundant)
    {
        if (delay is < 0 or > 8 || window is < 1 or > 24)
            throw new ArgumentOutOfRangeException();
        string transport = redundant ? "redundant" : "reliable";
        return FormattableString.Invariant($"--netplay --net-delay={delay} --net-window={window} --net-transport={transport}");
    }

    public static NetworkProof Read(string folder)
    {
        if (!Path.IsPathFullyQualified(folder) || Path.GetFullPath(folder).StartsWith(@"\\", StringComparison.Ordinal))
            throw new InvalidDataException();
        var pair = new NetworkProof(ReadSeat(0), ReadSeat(1));
        if (pair.Count == 0) throw new FileNotFoundException();
        return pair;

        Peer? ReadSeat(int seat)
        {
            string path = Path.Combine(folder, seat == 0 ? "p1" : "p2", "report.json");
            if (!File.Exists(path)) return null;
            using var file = File.OpenRead(path);
            long size = file.Length;
            if (size is <= 0 or > 262144) throw new InvalidDataException();
            byte[] bytes = new byte[size];
            file.ReadExactly(bytes);
            return Parse(bytes, seat);
        }
    }

    internal static Peer Parse(ReadOnlyMemory<byte> bytes, int seat)
    {
        try
        {
            using var doc = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 16 });
            var root = doc.RootElement;
            int delay = CountOf(root, "Delay"), window = CountOf(root, "Window");
            string? transport = root.GetProperty("transport").GetString();
            int? wire = root.TryGetProperty("wireVersion", out var w) ? w.GetInt32() : null;
            int? snapshot = root.TryGetProperty("snapshotProtocol", out var s) ? s.GetInt32() : null;
            if (CountOf(root, "Seat") != seat || delay > 8 || window is < 1 or > 24 ||
                transport is not ("Reliable" or "Redundant") || wire is < 1 or > 3 ||
                snapshot is < 1 or > 3 || wire == 3 && snapshot is not (2 or 3) || snapshot == 3 && wire != 3)
                throw new InvalidDataException();

            int confirmed = CountOf(root, "confirmed"), samples = CountOf(root, "samples");
            var rounds = root.GetProperty("rounds");
            if (rounds.GetArrayLength() is < 1 or > 250) throw new InvalidDataException();
            var result = new List<Round>();
            int match = 0;
            foreach (var item in rounds.EnumerateArray())
            {
                int nextMatch = CountOf(item, "match"), verified = CountOf(item, "verified");
                int rollbacks = CountOf(item, "RollbackCount"), replayed = CountOf(item, "ReplayedFrames");
                int longest = CountOf(item, "MaxRollbackLength");
                string? hash = item.GetProperty("hash").GetString();
                if (CountOf(item, "round") != result.Count + 1 ||
                    nextMatch < 1 || nextMatch < match || nextMatch > match + 1 ||
                    verified is < 1 or > 1_000_001 || wire == 3 && CountOf(item, "reliable") != verified ||
                    hash is not { Length: 16 } || !hash.All(char.IsAsciiHexDigit) ||
                    longest > window || longest > replayed || replayed > (long)rollbacks * longest ||
                    replayed < rollbacks || (rollbacks == 0) != (longest == 0))
                    throw new InvalidDataException();
                match = nextMatch;
                result.Add(new(match, verified, CountOf(item, "events"), hash.ToUpperInvariant(),
                    rollbacks, replayed, longest));
            }
            if (result.Sum(r => (long)r.Verified) != confirmed ||
                result.Sum(r => (long)r.Events) != CountOf(root, "events") || match != CountOf(root, "matches"))
                throw new InvalidDataException();

            return new(delay, window, transport, wire, snapshot, confirmed,
                Rtt("rttMeanMs"), Rtt("rttP95Ms"), result.ToArray());

            double? Rtt(string key)
            {
                double ms = root.GetProperty(key).GetDouble();
                if (!double.IsFinite(ms) || ms < 0) throw new InvalidDataException();
                return samples == 0 ? null : ms;
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or
            KeyNotFoundException or FormatException)
        {
            throw new InvalidDataException("Invalid FriendRoom report.", ex);
        }

        static int CountOf(JsonElement element, string key)
        {
            int value = element.GetProperty(key).GetInt32();
            return value >= 0 ? value : throw new InvalidDataException();
        }
    }
}
