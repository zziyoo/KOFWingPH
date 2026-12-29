using System.Globalization;
using System.Text;
using System.Text.Json;
using NewKOF.AiExchange;
using LocalFile = NewKOF.AiExchange.Program;

namespace NewKOF.AiPolicies;

internal static class Program
{
    private const string Usage = """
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
