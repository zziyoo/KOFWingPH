using System.Text.Json;
using NewKOF.BattleCore.Simulation;

if (args.Length is < 1 or > 2 || args.Length == 2 && args[1] != "--check")
    throw new ArgumentException("Expected the private S3 image path, optionally --check.");
var program = SourceDuelProgram.Link(File.ReadAllBytes(args[0]), hidden: true);
var session = program.Open();
var slots = new SourceDuelProgram.Checkpoint?[8];

if (args.Length == 2) {
    for (int i = 0; i < 130; i++) session.Step(0, 0);
    var neutral = session.Save();
    for (int seat = 0; seat < 2; seat++) {
        session.Restore(neutral);
        for (int i = 0; i < 27; i++) session.Step(seat == 0 ? 8 : 0, seat == 1 ? 4 : 0);
        session.Step(0, 0);
        var cut = session.Save();
        session.Step(seat == 0 ? 128 : 0, seat == 1 ? 128 : 0);
        for (int i = 0; i < 4; i++) session.Step(0, 0);
        var fighters = session.Current.Roots;
        if (fighters[seat].Power != 62 || fighters[1 - seat].Life != 1444)
            throw new InvalidOperationException("Failed live light hit.");
        session.Restore(cut);
        var branch = session.Step(seat == 0 ? 16 : 0, seat == 1 ? 16 : 0);
        if (branch.End.Roots[seat].State != 225) throw new InvalidOperationException("Failed live kick branch.");
    }
    Write(new { Hidden = true, Seats = 2, LightHit = 56, KickState = 225 });
    return;
}

Write(new { Hidden = true, Program = SourceDuelProgram.ImageSha256 });
while (Console.ReadLine() is { } input) {
    var parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    if (parts is ["quit"]) break;
    try {
        if (parts is ["step", var left, var right] && int.TryParse(left, out int a) && int.TryParse(right, out int b))
            Write(session.Step(a, b));
        else if (parts is ["save" or "load", var text] && int.TryParse(text, out int slot) && slot is >= 0 and < 8) {
            if (parts[0] == "save") slots[slot] = session.Save();
            else session.Restore(slots[slot] ?? throw new ArgumentException("Empty slot."));
            Write(Status());
        } else if (parts is ["status"]) Write(Status());
        else if (parts is ["reset"]) {
            session = program.Open();
            Array.Clear(slots);
            Write(Status());
        } else throw new ArgumentException("Unknown input.");
    } catch (SourceDuelDeniedException e) {
        Write(new { Reject = "command", e.Seat, e.State, e.Line, session.Frame });
    } catch (Exception e) when (e is ArgumentException or InvalidOperationException) {
        Write(new { Reject = e.Message, session.Frame });
    }
}

object Status() => new { session.Frame, session.Done, session.Save().Fingerprint, End = session.Current };
static void Write(object data) => Console.WriteLine(JsonSerializer.Serialize(data));
