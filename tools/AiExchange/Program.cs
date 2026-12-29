using System.Globalization;

namespace NewKOF.AiExchange;

internal static class Program
{
    private const string Usage = """
        generate OUT [--p1 Kai|Rei] [--p2 Kai|Rei] [--seed UINT] [--seconds 5|15|99] [--valid-through YYYY-MM-DD]
        verify FILE
        import FILE NEW_FILE
        export FILE imitation|reinforcement 1|2 NEW_FILE
        """;

    public static int Main(string[] args)
    {
        try
        {
            VerifiedMatch game;
            switch (args)
            {
                case ["--help"]:
                    Console.WriteLine(Usage);
                    return 0;
                case ["generate", var output, .. var options]:
                    game = Generate(options);
                    Save(output, s => s.Write(game.Encode()));
                    break;
                case ["verify", var input]:
                    game = Load(input);
                    break;
                case ["import", var source, var destination]:
                    game = Load(source);
                    Save(destination, s => s.Write(game.Encode()));
                    break;
                case ["export", var file, "imitation" or "reinforcement", "1" or "2", var target]:
                    game = Load(file);
                    int seat = args[3] == "1" ? 0 : 1;
                    if (args[2] == "imitation")
                        Save(target, s => WriteRows(s, game.Imitation(seat)));
                    else
                        Save(target, s => WriteRows(s, game.Reinforcement(seat)));
                    break;
                default:
                    throw new ArgumentException();
            }
            Console.WriteLine(System.Text.Encoding.UTF8.GetString(Wire.Json(game.Result)));
            return 0;
        }
        catch (InvalidDataException error)
        {
            Console.Error.WriteLine(error.Message);
            return 2;
        }
        catch (Exception error) when (error is ArgumentException or FormatException or OverflowException)
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Console.Error.WriteLine("Local file unavailable or output already exists.");
            return 3;
        }
    }

    private static VerifiedMatch Generate(string[] args)
    {
        var options = new Dictionary<string, string>();
        for (int i = 0; i < args.Length; i += 2)
        {
            if (i + 1 >= args.Length ||
                args[i] is not ("--p1" or "--p2" or "--seed" or "--seconds" or "--valid-through") ||
                !options.TryAdd(args[i], args[i+1])) throw new ArgumentException();
        }
        var culture = CultureInfo.InvariantCulture;
        var duel = new Duel(options.GetValueOrDefault("--p1", "Kai"), options.GetValueOrDefault("--p2", "Kai"),
            int.Parse(options.GetValueOrDefault("--seconds", "15"), NumberStyles.None, culture),
            options.TryGetValue("--valid-through", out var date) ? DateOnly.ParseExact(date, "yyyy-MM-dd", culture) : null);
        return Exchange.Generate(duel, uint.Parse(options.GetValueOrDefault("--seed", "42"), NumberStyles.None, culture));
    }

    internal static string Local(string path)
    {
        if (path.StartsWith("//", StringComparison.Ordinal) || path.StartsWith(@"\\", StringComparison.Ordinal) ||
            path.Contains("://", StringComparison.Ordinal)) throw new ArgumentException();
        return Path.GetFullPath(path);
    }

    private static VerifiedMatch Load(string path)
    {
        using var file = File.OpenRead(Local(path));
        if (file.Length is <= 0 or > Wire.MaxBytes) throw new InvalidDataException("Invalid file length.");
        byte[] bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        if (file.ReadByte() != -1) throw new InvalidDataException("File changed during read.");
        return Exchange.Import(bytes);
    }

    private static void WriteRows<T>(Stream stream, IEnumerable<T> rows)
    {
        foreach (var row in rows)
        {
            stream.Write(Wire.Json(row));
            stream.WriteByte((byte)'\n');
        }
    }

    // Create privately in the same directory and publish only after successful completion.
    internal static void Save(string path, Action<Stream> write)
    {
        string output = Local(path);
        string temp = Path.Combine(Path.GetDirectoryName(output)!, Path.GetRandomFileName());
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        var file = new FileStream(temp, options);
        try
        {
            using (file) write(file);
            File.Move(temp, output, overwrite: false);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }
}
