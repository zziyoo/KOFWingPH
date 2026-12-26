using System.Text.Json;
using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;

namespace AdaptiveLab;

internal static class PlayerTiming
{
    private sealed record Frame(float[] View, InputBits Keys);

    public static (PolicyDecision[][] Games, int Cadence, int Reaction) Extract(string directory, string fighter,
        string mode, bool sequence = false)
    {
        var matches = new Dictionary<string, List<List<Frame>>>(StringComparer.OrdinalIgnoreCase);
        foreach (string file in Dataset.Files(directory))
        {
            using var input = new StreamReader(file);
            var head = JsonSerializer.Deserialize<CaptureHeader>(input.ReadLine() ?? "")!;
            if (head.Fighter != fighter || head.Mode != mode) continue;
            if (head.Version != LocalRecorder.Version || head.Seat is not (0 or 1) ||
                head.Match != Path.GetFileNameWithoutExtension(file)) throw new InvalidDataException("Incompatible capture.");
            var segments = new List<List<Frame>>();
            int last = -1;
            while (input.ReadLine() is { } line)
            {
                var frame = JsonSerializer.Deserialize<CaptureFrame>(line)!;
                if (frame.Frame < 0 || frame.Observation.Length != Vision.Size ||
                    frame.Observation.Any(x => !float.IsFinite(x) || Math.Abs(x) > 1))
                    throw new InvalidDataException("Invalid player observation.");
                if (!Vision.IsLegal((InputBits)frame.Bits)) { last = -1; continue; }
                if (last < 0 || frame.SegmentStart || frame.Frame != last + 1) segments.Add([]);
                segments[^1].Add(new(frame.Observation, Vision.Mirror((InputBits)frame.Bits, head.Seat)));
                last = frame.Frame;
            }
            if (segments.Count != 0) matches.Add(head.Match, segments);
        }
        if (matches.Count < 3) throw new InvalidDataException("Need three or more complete matches.");
        var groups = matches.Values.ToArray();
        new Random(9821).Shuffle(groups);
        int n = groups.Length - 2 * Math.Max(1, groups.Length / 5);
        var profile = AiDifficultyProfile.For(AiDifficulty.Normal);
        var gaps = new List<int>();
        var reactions = new List<int>();
        // Estimate the player's input rhythm only on training matches. A response following a visible
        // attack is a proxy, not a claim that the particular key was caused by that attack.
        foreach (var segment in groups[..n].SelectMany(g => g))
        {
            int lastChange = -1, onset = -1;
            for (int i = 1; i < segment.Count; i++)
            {
                if (segment[i].View[30] > 0 && segment[i - 1].View[30] == 0) onset = i;
                if ((segment[i].Keys & ~segment[i - 1].Keys) == 0) continue;
                if (lastChange >= 0 && i - lastChange is >= 3 and <= 48) gaps.Add(i - lastChange);
                lastChange = i;
                if (onset < 0) continue;
                int latency = i - onset - profile.ObservationDelayFrames;
                if (latency is >= 4 and <= 30) reactions.Add(latency);
                onset = -1;
            }
        }
        int cadence = Math.Clamp(Median(gaps, profile.DecisionIntervalFrames), 2, 24);
        int reaction = Median(reactions, profile.ReactionDelayFrames);
        PolicyDecision[] ConvertGame(List<List<Frame>> segments)
        {
            var result = new List<PolicyDecision>();
            foreach (var segment in segments)
            {
                var memory = new TemporalMemory(profile, reaction);
                var history = sequence ? new SequenceMemory() : null;
                int next = memory.ObservationDelay + memory.ReactionDelay;
                for (int i = 0; i < segment.Count; i++)
                {
                    var f = segment[i];
                    var seen = memory.Observe(f.View);
                    history?.Advance(f.View);
                    if (seen == null || i < next) continue;
                    bool change = i == 0 || segment[i - 1].Keys != f.Keys;
                    if (!change && (i != next || (int)f.Keys >= 16)) continue;
                    if (i > 0 && (int)f.Keys >= 16 && ((int)(f.Keys & ~segment[i - 1].Keys) & 0xf0) == 0)
                        continue;
                    var (action, length) = Recognize(segment, i, sequence);
                    int hold = 2;
                    if (sequence && SequencePolicy.PrimitivePress(action))
                    {
                        int frames = 1;
                        while (frames < 4 && i + frames < segment.Count &&
                            ((int)(segment[i + frames].Keys ^ f.Keys) & 0xf0) == 0) frames++;
                        hold = SequencePolicy.Frames(SequencePolicy.Bucket(frames));
                    }
                    result.Add(new(history?.Extend(seen) ?? seen, action, 1, hold));
                    // A new edge may pre-empt a long hold. Never duplicate a held attack as a fresh press.
                    next = i + length;
                    if (length == 1)
                        while (next < Math.Min(segment.Count, i + cadence) && segment[next].Keys == f.Keys) next++;
                }
            }
            return result.ToArray();
        }
        return (groups.Select(ConvertGame).ToArray(), cadence, reaction);
    }

    private static int Median(List<int> values, int fallback)
    {
        if (values.Count == 0) return fallback;
        values.Sort();
        return values[values.Count / 2];
    }

    // Labels may look ahead within the same segment. Features always stop at the first key.
    private static (int Action, int Length) Recognize(List<Frame> frames, int start, bool sequence)
    {
        var first = frames[start];
        if (sequence)
        {
            // Recognize a complete physical link only when every intervening key agrees,
            // including the release. Never join across a gap or an opt-out segment.
            for (int action = 154; action >= 150; action--)
            {
                var plan = DrillTeacher.Sequence(action, first.View[6] > 0);
                if (start + plan.Length > frames.Count) continue;
                int k = 0;
                while (k < plan.Length && frames[start + k].Keys == plan[k]) k++;
                if (k == plan.Length) return (action, k);
            }
        }
        if (first.Keys is InputBits.Down or InputBits.Right or InputBits.Left)
        {
            for (int a = 149; a >= 144; a--)
            {
                var pattern = DrillTeacher.Sequence(a, first.View[6] > 0);
                int cursor = start;
                for (int i = 0; i < 3; i++)
                {
                    if (cursor == frames.Count || frames[cursor].Keys != pattern[i]) break;
                    int begin = cursor;
                    while (cursor < frames.Count && frames[cursor].Keys == pattern[i]) cursor++;
                    if (i == 2) return (a, cursor - start);
                    if (cursor - begin > 5) break;
                }
            }
        }
        return (TemporalPolicy.Encode(first.Keys), 1);
    }
}
