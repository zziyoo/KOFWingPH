using System.Globalization;
using System.Text;
using System.Text.Json;
using NewKOF.AiExchange;
using LocalFile = NewKOF.AiExchange.Program;

namespace NewKOF.AiPolicies;

internal static class Program
{
    private const string Usage = """
        dataset-index MANIFEST.json [EXPECTED_INDEX_SHA256]
        read-recording FILE.nkmr [WEIGHTS_JSON]
        reward-study [WEIGHTS_JSON]
        reward-ledger V1_EXCHANGE [WEIGHTS_JSON]
        reflection-credit
        audit-credit V1_EXCHANGE
        credit-control
        train-v3 NEW_MODEL
        study-v3 V2_MODEL V3_MODEL development|final
        duel-v3 V2_MODEL V3_MODEL development|final INDEX MODE NEW_EXCHANGE
        train-v2 NEW_MODEL
        study-v2 V1_MODEL V2_MODEL development|final
        duel-v2 V1_MODEL V2_MODEL development|final INDEX MODE NEW_EXCHANGE
        train NEW_MODEL
        evaluate MODEL
        development MODEL
        duration MODEL
        duel MODEL imitation|majority|reinforcement|rules|untrained|random|head-to-head Kai|Rei 1|2 SEED NEW_EXCHANGE
        """;

    public static int Main(string[] args)
    {
        try
        {
            object report;
            switch (args)
            {
                case ["--help"]:
                    Console.WriteLine(Usage);
                    return 0;
                case ["dataset-index", _] or ["dataset-index", _, _]:
                    report = RecordingDataset.Open(args[1], args.ElementAtOrDefault(2)).Index;
                    break;
                case ["read-recording", _] or ["read-recording", _, _]:
                    var recordingWeights = RewardStudy.Weights(args.ElementAtOrDefault(2));
                    report = RecordingEvaluation.Open(args[1]).Evaluate(recordingWeights);
                    break;
                case ["reward-study"] or ["reward-study", _]:
                    report = RewardStudy.Run(RewardStudy.Weights(args.ElementAtOrDefault(1)));
                    break;
                case ["reward-ledger", _] or ["reward-ledger", _, _]:
                    var parameters = RewardStudy.Weights(args.ElementAtOrDefault(2));
                    report = RewardLedger.ReadOwned(CreditAudit.ReadLocal(args[1], Wire.MaxBytes)).Evaluate(parameters);
                    break;
                case ["reflection-credit"]:
                    report = ReflectionStudy.Run();
                    break;
                case ["audit-credit", var exchangePath]:
                    report = CreditAudit.Load(exchangePath);
                    break;
                case ["credit-control"]:
                    report = CreditAudit.Control();
                    break;
                case ["study-v3", var v2path, var v3path, "development" or "final"]:
                    report = EdgeStudy.Study(v2path, v3path, args[3] == "development");
                    break;
                case ["duel-v3", var oldPath, var newPath, "development" or "final", var item, var kind, var file]:
                    report = EdgeStudy.Duel(oldPath, newPath, args[3] == "development",
                        int.Parse(item, NumberStyles.None, CultureInfo.InvariantCulture), kind, file);
                    break;
                case ["train-v3", var targetV3]:
                    report = EdgeArena.Train(targetV3);
                    break;
                case ["train-v2", var destination]:
                    if (File.Exists(LocalFile.Local(destination))) throw new IOException();
                    var (weights, training) = Trials.Train();
                    byte[] v2 = PolicyFile.Encode(weights);
                    PolicyFile.Decode(v2);
                    LocalFile.Save(destination, file => file.Write(v2));
                    if (!v2.AsSpan().SequenceEqual(PolicyFile.Encode(PolicyFile.Load(destination))))
                        throw new InvalidDataException();
                    report = training;
                    break;
                case ["study-v2", var original, var learned, "development" or "final"]:
                    report = Trials.Study(PolicyFile.Baseline(original), PolicyFile.Load(learned), args[3] == "development");
                    break;
                case ["duel-v2", var reference, var revised, "development" or "final", var index, var strategy, var replay]:
                    int n = int.Parse(index, NumberStyles.None, CultureInfo.InvariantCulture);
                    var fixture = Plan.Fixtures(args[3] == "development").ElementAt(n);
                    var audit = new Diagnostics();
                    var match = Trials.Play(fixture, strategy, PolicyFile.Baseline(reference), PolicyFile.Load(revised), audit);
                    var tape = match.Encode();
                    LocalFile.Save(replay, file => file.Write(tape));
                    report = new { index = n, strategy, match.Result, sha256 = Wire.Hash(tape) };
                    break;
                case ["train", var target]:
                    if (File.Exists(LocalFile.Local(target))) throw new IOException();
                    var (tables, summary) = Experiment.Train();
                    byte[] bytes = Model.Encode(tables);
                    Model.Decode(bytes);
                    LocalFile.Save(target, file => file.Write(bytes));
                    if (!bytes.AsSpan().SequenceEqual(Model.Encode(Model.Load(target))))
                        throw new InvalidDataException();
                    report = summary;
                    break;
                case ["evaluate" or "development", var model]:
                    report = Experiment.Evaluate(Model.Load(model), args[0] == "development");
                    break;
                case ["duration", var frozen]:
                    report = Experiment.DurationCheck(Model.Load(frozen));
                    break;
                case ["duel", var path, var mode, "Kai" or "Rei", "1" or "2", var raw, var output]:
                    uint seed = uint.Parse(raw, NumberStyles.None, CultureInfo.InvariantCulture);
                    var game = Arena.Duel(Model.Load(path), mode, args[3], args[4] == "1" ? 0 : 1, seed);
                    var exchange = game.Encode();
                    LocalFile.Save(output, s => s.Write(exchange));
                    report = new { mode, fighter = args[3], seat = args[4], seed, game.Result, sha256 = Wire.Hash(exchange) };
                    break;
                default:
                    throw new ArgumentException();
            }
            Console.WriteLine(Encoding.UTF8.GetString(Wire.Json(report)));
            return 0;
        }
        catch (DatasetConflictException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
        catch (Exception e) when (e is InvalidDataException or JsonException or ArgumentException
                                   or FormatException or OverflowException)
        {
            Console.Error.WriteLine("Invalid arguments, model or replay.");
            return 2;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Console.Error.WriteLine("Local file unavailable or output already exists.");
            return 3;
        }
    }
}
