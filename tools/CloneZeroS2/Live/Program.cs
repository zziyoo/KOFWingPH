using System.Text;
using System.Text.Json;
using NewKOF.CloneZeroS2;

Console.OutputEncoding = new UTF8Encoding(false);
if (args.Length != 2 || args[1] is not ("play" or "pipe" or "check"))
    throw new ArgumentException("Live <private S2 directory> play|pipe|check");
bool play = args[1] == "play";
using var game = HiddenDuel.Open(args[0], hidden: true, keyboard: play);
if (args[1] == "check") {
    game.CheckBindings();
    Console.WriteLine("Verified 18 SDL bindings, both punches and both restores.");
    return;
}
if (play) {
    try {
        while (!game.Done) {
            var keys = game.Keyboard();
            game.Step(keys[0], keys[1]);
        }
        var winner = JsonSerializer.Deserialize<JsonElement>(game.Current!).GetProperty("Winner").GetInt32();
        Console.WriteLine($"P{winner+1} wins");
    } catch (EndOfStreamException) { Console.WriteLine("Window closed."); }
    return;
}
Console.WriteLine(JsonSerializer.Serialize(new { game.Hidden, game.Orders }));
while (Console.ReadLine() is { } line) {
    var words = line.Split(' ');
    if (words[0] == "quit") break;
    try {
        Console.WriteLine(words[0] switch {
            "step" when words.Length == 3 => game.Step(int.Parse(words[1]), int.Parse(words[2])),
            "save" when words.Length == 2 => game.Save(int.Parse(words[1])),
            "load" when words.Length == 2 => game.Restore(int.Parse(words[1])),
            "stats" => JsonSerializer.Serialize(new { game.Frame, game.Done, game.Queries, game.Contacts, game.Reactions }),
            _ => throw new ArgumentException("Unknown operation.")
        });
    }
    catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException or FormatException or OverflowException) {
        Console.WriteLine(JsonSerializer.Serialize(new { Reject = ex.Message }));
    }
}
