namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Isolated single-root scheduling experiment. No roster loader, BattleSimulation
/// hook or saved-state extension. Only the audit adapter supplies a proved
/// post-launch slice. Its S/I/N bodies all start AIR 0 and write integers only.
/// </summary>
internal static class SourceRootLiteralDispatch
{
    internal const string Engine = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0";

    internal sealed record Host(string Revision, string Version, string Team, bool OwnPlayerRoot,
        bool KeyControl, int Life, int HitPause, int Pause, int SuperPause, bool Pending);

    internal sealed record Test(string Key, int Low, int High);
    internal sealed record Row(Test[] When, int? Target, string? Slot, string? Source, int Offset, bool Add);
    internal sealed record Slice(int Origin, Dictionary<int,Row[]> Blocks);
    internal sealed record Root(int Seat, int State, int Time, bool Ctrl, IReadOnlyDictionary<string,int> Bank);
    internal sealed record Result(Root Next, int? MinusTwo, int? MinusOne, int? Initialized);

    // Called after -3. Never queue a missed change or infer a movable frame.
    internal static Result Step(bool enabled, Host host, Slice program, Root root)
    {
        if (!enabled || host is not {Revision:Engine, Version:"1.0", Team:"single", OwnPlayerRoot:true,
                KeyControl:true, Life:>0, HitPause:0, Pause:0, SuperPause:0, Pending:false})
            throw new ArgumentException("Outside the witnessed active root domain.");
        var blocks = program.Blocks;
        if (root.Seat is not (0 or 1) || root.Time is < 1 or > 10 || root.State <= 0 ||
            !blocks.ContainsKey(root.State) || root.Ctrl != (root.State != program.Origin) ||
            program.Origin <= 0 || !blocks.ContainsKey(program.Origin) ||
            !blocks.ContainsKey(-2) || !blocks.ContainsKey(-1) || blocks.Count != 6 ||
            root.Bank.Keys.Any(k => !Cell(k)))
            throw new ArgumentException("Unowned root, phase or clock.");
        // Validate every target, including the unvisited second choice.
        var targets = new HashSet<int>();
        foreach (var (phase, rows) in blocks)
        {
            if (phase <= 0 && phase is not (-2 or -1) || rows.Length is <1 or >4)
                throw new ArgumentException("Unsupported block.");
            foreach (var row in rows)
            {
                if (row.When.Length is <1 or >4 ||
                    row.When.Any(t => t.Low > t.High || !Cell(t.Key) &&
                        t.Key is not ("alive" or "time" or "stateno" or "ctrl" or "true")))
                    throw new ArgumentException("Unsupported predicate.");
                if (row.Target is int target)
                {
                    if (phase > 0 || target <= 0 || target == program.Origin ||
                        !targets.Add(target) || !blocks.ContainsKey(target) ||
                        phase == -2 && (!row.When.Contains(new Test("alive",1,1)) ||
                            !row.When.Contains(new Test("stateno",program.Origin,program.Origin)) ||
                            !row.When.Contains(new Test("time",1,1))) ||
                        row.Slot != null || row.Source != null || row.Offset != 0 || row.Add)
                        throw new ArgumentException("Unclosed or nonterminal literal target.");
                }
                else if (!Cell(row.Slot) || row.Source != null && !Cell(row.Source))
                    throw new ArgumentException("Unproved variable.");
            }
        }

        if (targets.Count != 3 || blocks[-2].Count(r => r.Target.HasValue) != 2 ||
            targets.Any(t => blocks[t].Length != 1 || !blocks[t][0].When.Contains(new Test("time",0,0))))
            throw new ArgumentException("Unproved target first tick.");

        var bank = new Dictionary<string,int>(root.Bank, StringComparer.Ordinal);
        int state = root.State, time = root.Time;
        bool ctrl = root.Ctrl;
        int Read(string key) => key switch
        {
            "stateno" => state, "time" => time, "ctrl" => ctrl ? 1 : 0,
            "alive" or "true" => 1, _ => bank.GetValueOrDefault(key)
        };
        bool Matches(Test test)
        {
            int n = Read(test.Key);
            return n >= test.Low && n <= test.High;
        }

        int? Run(int phase)
        {
            foreach (var row in blocks[phase])
            {
                if (!row.When.All(Matches)) continue;
                if (row.Target is int target)
                {
                    state = target;
                    time = 0;
                    ctrl = true; // Only explicit ctrl=1 is lowered.
                    return target;
                }
                var slot = row.Slot!;
                bank[slot] = checked((row.Add ? Read(slot) : 0) +
                    (row.Source == null ? 0 : Read(row.Source)) + row.Offset);
            }
            return null;
        }

        int? minusTwo = Run(-2);
        int? minusOne = Run(-1);
        // Selection only changes the pending state. Initialize and run the
        // final body exactly once, even if -1 replaced the -2 selection.
        int? initialized = minusOne ?? minusTwo;
        Run(state);
        return new(new(root.Seat, state, checked(time+1), ctrl, bank.AsReadOnly()),
            minusTwo, minusOne, initialized);
    }

    private static bool Cell(string? name) => name is { Length: 2 or 3 } && name[0] == 'v' &&
        char.IsAsciiDigit(name[1]) && (name.Length == 2 ||
            name[1] is >= '1' and <= '5' && char.IsAsciiDigit(name[2]));
}
