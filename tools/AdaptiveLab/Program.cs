using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Adaptive;

namespace AdaptiveLab;

internal sealed partial class Program
{
    private readonly string _home, _fighter, _mode;
    private readonly string _root = Directory.GetCurrentDirectory();
    private readonly Dictionary<string, string> _options = new();
    private readonly Matches _arena;
    private readonly RulesFingerprint _rules;
    private readonly int _workers, _seconds;
    private readonly uint _offset;

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0) throw new ArgumentException(
                "Use follow, pressure, timing, trial, spacing, audit, diagnose, sequence, challenge, imitate, curriculum, benchmark, league, replay, gate, rollback, export, clear or gym. See docs/ADAPTIVE_AI.md.");
            new Program(args).Run(args[0]);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("AdaptiveLab: " + ex.GetBaseException().Message);
            return 1;
        }
    }

    private Program(string[] args)
    {
        for (int i = 1; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length || !args[i].StartsWith("--")) throw new ArgumentException("Expected --option value.");
            _options.Add(args[i][2..], args[i + 1]);
        }
        string perCommand = args[0] switch
        {
            "imitate" => "games records epochs compare",
            "sequence" => "games records epochs",
            "spacing" or "timing" => "games epochs",
            "follow" => "games epochs init shuffle",
            "pressure" => "pairs frozen4 frozen5",
            "audit" or "diagnose" => "pairs",
            "trial" => "pairs reference detail",
            "challenge" => "pairs previous suite",
            "curriculum" => "from history batches batch-size algorithm",
            "benchmark" => "pairs previous historical candidate",
            "generate" => "games", "clone" => "records epochs attack-weight",
            "rl" => "from history opponent batches batch-size", "eval" => "pairs",
            "league" => "a b pairs replay", "replay" => "file", "gym" => "seat",
            "gate" => "candidate check-only", "export" => "records out", "clear" => "records confirm", _ => ""
        };
        var allowed = ("lab fighter series seconds workers " + perCommand).Split(' ');
        foreach (string name in _options.Keys)
            if (name.Length == 0 || !allowed.Contains(name)) throw new ArgumentException($"Unknown option --{name}.");
        _home = Local(Option("lab", args[0] is "spacing" or "audit" or "diagnose" or "timing" or "trial" or "follow" or "pressure"
            ? @"D:\KOF-M4\lab" : @"D:\KOF-M\lab"));
        _offset = (uint)Number("series", 0, 0, 9999) * 200000;
        _workers = Number("workers", 4, 1, 16);
        _seconds = Number("seconds", 15, 1, 99);
        string fighterJson = "";
        var roster = TrainingArena.Load(_root, _options.GetValueOrDefault("fighter"), onP1Loaded: s => fighterJson = s);
        _fighter = roster.Player1.FighterId;
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(_root, "data", "roster.json")));
        var entry = json.RootElement.GetProperty("characters").EnumerateArray()
            .Single(e => e.GetProperty("fighterId").GetString() == _fighter);
        _mode = entry.GetProperty("mode").GetString()!;
        _rules = RulesFingerprint.FromJson(fighterJson, roster.AirTechAnimationFramesFor(0), roster.ActionBufferFramesFor(0));
        _arena = new Matches(roster, _workers, _seconds);
    }

    private static string Local(string path)
    {
        string dir = Path.GetFullPath(path);
        if (OperatingSystem.IsWindows() && !dir.StartsWith(@"D:\", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Use a local D: path.");
        return dir;
    }

    private string Option(string name, string fallback) => _options.GetValueOrDefault(name, fallback);
    private int Number(string name, int fallback, int min, int max)
    {
        if (!_options.TryGetValue(name, out var value)) return fallback;
        if (int.TryParse(value, out int n) && n >= min && n <= max) return n;
        throw new ArgumentException($"--{name} must be in [{min},{max}].");
    }
    private string PathOf(string file) => Local(Path.Combine(_home, file));
    private string Records => PathOf(Option("records", "records"));
    private ModelPackage Load(string name) => ModelPackage.Load(PathOf(name), _fighter, _mode, _rules);
    private void Save(ModelPackage model, string name)
    {
        Directory.CreateDirectory(_home);
        model.Save(PathOf(name));
    }
    private void Run(string command)
    {
        if (command == "gym")
        {
            GymBridge.Run(_arena.Roster, Number("seat", 0, 0, 1), _seconds);
            return;
        }
        object data = command switch
        {
            "imitate" => Imitate(),
            "sequence" => Sequence(),
            "spacing" => Sequence(spacing: true),
            "timing" => Sequence(champion: LegacyReference()),
            "trial" => TimingTrial(),
            "follow" => TrainFollow(),
            "pressure" => PressureTrial(),
            "audit" => Audit(),
            "diagnose" => Audit(diagnose: true),
            "challenge" => Challenge(),
            "curriculum" => Curriculum(),
            "benchmark" => Benchmark(),
            "generate" => Generate(),
            "clone" => Clone(),
            "rl" => Reinforce(),
            "eval" => Evaluate(),
            "league" => League(),
            "replay" => DuelReplay.Verify(PathOf(Option("file", "league.nkreplay")), _arena.Roster),
            "gate" => Gate(),
            "rollback" => Rollback(),
            "export" => Manage(false),
            "clear" => Manage(true),
            _ => throw new ArgumentException("Unknown command.")
        };
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            command, offset = _offset, fighter = _fighter, mode = _mode, workers = _workers, seconds = _seconds,
            frames = _arena.Frames, simulationSeconds = _arena.Elapsed.TotalSeconds,
            fps = _arena.Frames / Math.Max(.001, _arena.Elapsed.TotalSeconds), data
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private object Generate()
    {
        int count = Number("games", 24, 5, 500);
        string dir = PathOf("synthetic");
        var trials = Enumerable.Range(0, count).Select(i =>
        {
            uint seed = _offset + 1000u + (uint)i;
            string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{_fighter}/{seed}/{_seconds}")))[..32];
            return new Trial(i % 4 == 2 ? Bot.Rule : Bot.Teacher, i % 3 == 0 ? Bot.Teacher : Bot.Rule,
                i % 2, seed, ArenaStage.Galaxy, Capture: new LocalRecorder(dir, i % 2, _fighter, _mode, id));
        }).ToArray();
        Round[] rounds;
        try { rounds = _arena.Play(trials); }
        finally { foreach (var trial in trials) trial.Capture!.Dispose(); }
        foreach (var t in trials)
            if (t.Capture!.Error != null) throw new IOException(t.Capture.Error);
        return Matches.Summary(rounds);
    }

    private object Clone()
    {
        var data = Dataset.Read(Records, _fighter, _mode);
        var initial = Trainer.Initial(_fighter, _mode);
        var trainer = new Trainer(initial);
        int epochs = Number("epochs", 8, 1, 100);
        int attackWeight = Number("attack-weight", 1, 1, 20);
        var clone = trainer.Clone(data.Train, data.Valid, epochs, attackWeight);
        Save(initial, "initial.nkai");
        Save(clone, "clone.nkai");
        return new
        {
            data.Games, data.Skipped, attackWeight, trainFrames = data.Train.Length, epochs, trainer.Updates,
            examples = epochs * (long)data.Train.Length,
            validation = Trainer.Score(clone, data.Valid), initial = Trainer.Score(initial, data.Test),
            test = Trainer.Score(clone, data.Test), clone.Checksum
        };
    }

    private object Manage(bool clear)
    {
        if (clear && Option("confirm", "") != "DELETE-RECORDINGS") throw new ArgumentException("Use --confirm DELETE-RECORDINGS.");
        var files = Dataset.Files(Records).Where(path =>
        {
            using var reader = new StreamReader(path);
            var meta = JsonSerializer.Deserialize<CaptureHeader>(reader.ReadLine() ?? "");
            return meta?.Version.StartsWith("NKLOG", StringComparison.Ordinal) == true &&
                meta.Match == Path.GetFileNameWithoutExtension(path);
        }).ToArray();
        if (clear)
        {
            foreach (string file in files) File.Delete(file);
        }
        else
        {
            using var archive = ZipFile.Open(PathOf(Option("out", "private-recordings.zip")), ZipArchiveMode.Create);
            foreach (var file in files) archive.CreateEntryFromFile(file, Path.GetFileName(file));
        }
        return new { matches = files.Length };
    }
}
