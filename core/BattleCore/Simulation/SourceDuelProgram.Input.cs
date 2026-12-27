namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceDuelProgram
{
    // One independent progress mask for each CMD variant. A release can be
    // followed by a new direction, and a direction by a button, on one sample.
    private sealed record Command(string Name, string Pattern, int Time, int Buffer)
    {
        public string[] Steps { get; } = Pattern switch {
            "F,F" => ["F", "~F", "F"], "B,B" => ["B", "~B", "B"], _ => Pattern.Split(',')
        };
        public int[] Order { get; } = EvaluationOrder(Pattern);
        public bool Tap => Pattern is "F,F" or "B,B";

        private static int[] EvaluationOrder(string pattern)
        {
            if (pattern is "F,F" or "B,B") return [2, 1, 0];
            var steps = pattern.Split(',');
            var result = new List<int>();
            static bool SameTick(string left, string right) =>
                left.TrimStart('~') != right && (left.StartsWith('~') || char.IsLower(right[0]));
            for (int end = steps.Length - 1; end >= 0;) {
                int start = end;
                while (start > 0 && SameTick(steps[start - 1], steps[start])) --start;
                for (int i = start; i <= end; i++) result.Add(i);
                end = start - 1;
            }
            return result.ToArray();
        }
    }

    private struct Progress
    {
        public int Mask, Age, Remaining;
        public int[]? Timers;
        public readonly Progress Copy() => new() {
            Mask = Mask, Age = Age, Remaining = Remaining, Timers = Timers == null ? null : [.. Timers]
        };

        public void Clear()
        {
            Mask = Age = 0;
            Timers = null;
        }

        public void Remove(int step)
        {
            Mask &= ~(1 << step);
            Timers![step] = 0;
        }
    }

    private sealed class Keys(int count)
    {
        // U D L R F B neutral a b c x y z s d w m
        public int[] Ages = new int[17], Previous = new int[17];
        public Progress[] Variants = new Progress[count];
        public string[] Names = [];
        public bool Vertical, Horizontal;
        public bool Up => Ages[0] > 0;
        public bool Down => Ages[1] > 0;
        public bool Forward => Ages[4] > 0;
        public bool Back => Ages[5] > 0;

        public Keys Copy() => new(Variants.Length) {
            Ages = [.. Ages], Previous = [.. Previous], Variants = Array.ConvertAll(Variants, x => x.Copy()),
            Names = Names, Vertical = Vertical, Horizontal = Horizontal
        };

        public DuelBuffer View(Command[] commands)
        {
            var active = new List<DuelVariant>();
            // The compiler verifies the contiguous time-zero AI0..AI50 groups.
            int group = 50, variant = 0;
            for (int i = 0; i < commands.Length; ++i) {
                var cmd = commands[i];
                if (i == 0 || cmd.Name != commands[i - 1].Name) {
                    ++group;
                    variant = 0;
                } else ++variant;
                ref Progress p = ref Variants[i];
                if (p.Mask == 0 && p.Remaining == 0 && p.Age == 0) continue;
                var flags = new bool[cmd.Steps.Length];
                for (int j = 0; j < flags.Length; ++j) flags[j] = (p.Mask & (1 << j)) != 0;
                active.Add(new(group, variant, p.Remaining, p.Age, 0, false, flags,
                    p.Timers == null ? new int[flags.Length] : [.. p.Timers]));
            }
            return new([.. Ages], [.. Previous], new([Vertical, Vertical, Horizontal, Horizontal],
                new bool[4], new bool[9]), [.. active]);
        }

        private bool Direction(string step)
        {
            bool release = step[0] == '~';
            var key = step.AsSpan(release ? 1 : 0);
            int state = int.MaxValue;
            foreach (int i in DirectionIndices) {
                bool required = key.Contains("UDLRFB"[i]);
                if (release && required && Ages[i] > 0 && Previous[i] <= 0) return false;
                state = Math.Min(state, required ? Ages[i] : -Ages[i]);
            }
            return state == (release ? -1 : 1);
        }

        private static readonly int[] DirectionIndices = [0, 1, 4, 5];
        private static int Button(char key) => key switch {
            'a' => 7, 'b' => 8, 'c' => 9, 'x' => 10, 'y' => 11, 'z' => 12, 's' => 13,
            _ => throw new InvalidDataException($"Unknown button {key}.")
        };

        private bool Match(string step)
        {
            if (step.StartsWith("/$", StringComparison.Ordinal)) {
                return step[2] switch {
                    'F' => Forward, 'B' => Back, 'U' => Up, 'D' => Down, var k => Ages[Button(k)] > 0
                };
            }
            if (step == "$U") return Up && DirectionIndices.Any(i => Math.Abs(Ages[i]) == 1);
            if (!char.IsLower(step[0])) return Direction(step);
            foreach (char key in step)
                if (key != '+' && Ages[Button(key)] != 1) return false;
            return true;
        }

        public void Sample(int raw, int facing, bool paused, Command[] commands)
        {
            // SOCD 4 resolves each opposed pair to neutral.
            Vertical = (raw & 3) != 3;
            Horizontal = (raw & 12) != 12;
            if (!Vertical) raw &= ~3;
            if (!Horizontal) raw &= ~12;
            (Previous, Ages) = (Ages, Previous);
            for (int i = 0; i < Ages.Length; ++i) {
                bool held = i switch {
                    < 4 => (raw & (1 << i)) != 0,
                    4 => (raw & (facing > 0 ? 8 : 4)) != 0,
                    5 => (raw & (facing > 0 ? 4 : 8)) != 0,
                    6 => (raw & 15) == 0,
                    _ => (raw & (1 << (i - 3))) != 0
                };
                Ages[i] = held ? Math.Max(0, Previous[i]) + 1 : Math.Min(0, Previous[i]) - 1;
            }

            HashSet<string>? completed = null;
            var names = new SortedSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < commands.Length; ++i) {
                var cmd = commands[i];
                ref Progress p = ref Variants[i];
                if (!paused && p.Remaining > 0) --p.Remaining;
                if (p.Mask != 0) {
                    ++p.Age;
                    for (int j = 0; j < cmd.Steps.Length; j++)
                        if ((p.Mask & (1 << j)) != 0) ++p.Timers![j];
                } else p.Clear();
                foreach (int j in cmd.Order) {
                    if (j > 0 && (p.Mask & (1 << (j - 1))) == 0) continue;
                    if (cmd.Tap && j != 0 && (Up || Down || (cmd.Steps[0] == "F" ? Back : Forward)
                        || Ages.AsSpan(7).Contains(1) || Ages.AsSpan(7).Contains(-1))) {
                        p.Remove(j - 1);
                        continue;
                    }
                    if (!Match(cmd.Steps[j])) continue;
                    p.Mask |= 1 << j;
                    if (cmd.Steps.Length > 1) {
                        p.Timers ??= new int[cmd.Steps.Length];
                        p.Timers[j] = 0;
                    }
                    if (j > 0) p.Remove(j - 1);
                    else p.Age = 0;
                }
                if ((p.Mask & (1 << (cmd.Steps.Length - 1))) != 0) {
                    // Legacy input buffers include the first normal frame and
                    // one additional frame when completed during hitpause.
                    p.Remaining = Math.Max(p.Remaining, cmd.Buffer + (paused ? 2 : 0));
                    (completed ??= new()).Add(cmd.Name);
                }
                if (p.Age >= cmd.Time) p.Clear();
                if (p.Remaining > 0) names.Add(cmd.Name);
            }
            if (completed != null)
                for (int i = 0; i < commands.Length; ++i)
                    if (completed.Contains(commands[i].Name))
                        Variants[i].Clear();
            Names = [.. names];
        }
    }

    private sealed partial class Stepper
    {
        private void Dispatch(Actor a)
        {
            var times = new int[20];
            var air = _data.Air[a.Anim];
            for (int i = 1; i < times.Length; ++i) times[i] = air.ElementTime(a.Clock, i);
            var choice = SourceMotionProgram.Decide(new(a.Seat, a.State, a.Kind, a.Ctrl, Phase,
                Root(a).Power, a.Contact, BodyDistance(a), a.Vx, 0, a.Pause > 0, a.Vars,
                a.Input!.Names, times), _data.Dispatch);
            if (!choice.Allowed) throw new SourceDuelDeniedException(a.Seat, choice.State, choice.Line);
            if (choice.State == -1) return;
            if (a.Helper != 0) throw new InvalidOperationException("Unsupported helper command.");
            Event(a, "site", $"CMD@{choice.Line}");
            Request(a, choice.State);
        }
    }
}
