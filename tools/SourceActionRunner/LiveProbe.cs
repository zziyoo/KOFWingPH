using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

// Compiled only by the optional differential test, outside the production Core.
// Both roots execute their own states. This controlled phase excludes collisions,
// pre-command global effects, implicit common dispatch and extra selections.
static class LiveProbe
{
    public static void Main(string[] args) => Program.RunLive(args);
}

static partial class Program
{
    private sealed record Physical(Case Initial, ushort[] Keys, int Seat);

    private static int[] Integers(SourceActionCursor c) =>
        Enumerable.Range(0, 60).Select(i => c.Execution.Variables[$"var({i})"]).ToArray();

    private static SourceActionOrigin BeforeSelection(SourceActionCursor c) =>
        new(c.Frame, c.State, c.Execution.StateType, c.Execution.MoveType, c.Physics, c.Control,
            c.Facing, c.X, c.Y, c.VelocityX, c.VelocityY, c.Power, c.PowerMax,
            Integers(c).Select((v, i) => (i, v)).ToDictionary(p => p.i, p => p.v),
            c.Floats, c.Animation, c.AirTime, c.Random, c.SpritePriority, c.Juggle, c.AirElement, c.HitState);

    private static SourceLiveRouteActor Actor(SourceActionBank b, int seat, SourceActionCursor c)
    {
        static uint Bits(float x) => BitConverter.SingleToUInt32Bits(x);
        var root = new SourceActualNeutralFrame(c.Identity, c.State, c.PreviousState, c.Time, c.Animation,
            c.AirTime, c.Facing, Bits(c.X), Bits(c.VelocityX), c.Power, Integers(c));
        var round = new SourceOwnedRound(Countdown: 0, Control: c.Control);
        // Unpaused input boundary. Width from the preceding tick has expired.
        var rect = b.PlayerBox(c.Execution.StateType);
        var air = b.ReadAir(c.Animation, c.AirTime, c.AirElement);
        SourceLiveRouteAir? inventory = b.OwnActions is { } actions
            ? new(actions, air.Durations, c.AirTime, air.TotalTime) : null;
        return SourceLiveRouteActor.FromHost(seat, b.Archive, new(root, c.Frame) { OwnedRound = round },
            new(c.Execution.StateType, c.Execution.MoveType, rect.Right, rect.Left, c.Y, c.VelocityY, 1,
                c.PowerMax, b.Profile.Life, 1, true, true)
                { Unbound = true, FlatGround = true, P2RootAuthority = true, CameraX = 0, MoveReversed = 0 },
            inventory, [], [], Enumerable.Range(0, 60).ToArray(),
            c.Floats.ToDictionary(kv => kv.Key, kv => Bits(kv.Value)));
    }

    private static SourceActionFacts LiveInputs(SourceActionBank b, int otherSeat, SourceActionCursor other,
        IReadOnlyCollection<string> active, int t)
    {
        var box = b.PlayerBox(other.Execution.StateType);
        var actor = BeforeSelection(other);
        var peer = new SourceActionSubject(otherSeat + 1, other.State, other.Time, other.Animation, actor.MoveType, actor.StateType,
            other.Control, other.Facing, b.Profile.Life, actor.Variables, other.Floats);
        return new(0, default, new(actor.X, actor.Y, actor.Facing, actor.State, actor.StateType, actor.MoveType,
            b.Profile.Life, box.Right, -box.Left), active, b.Profile.Life, b.Profile.Life, 2, 1, t, Alive: true,
            Subjects: new([], [peer], [peer], [], [], []));
    }

    private sealed record LiveResult(string Name, int? State, List<object> Rows, SourceActionIssue? Refusal);

    private static LiveResult RunTape(SourceActionBank b, SourceCommandBank commands,
        SourceOrderedSelection selector, Physical request)
    {
        var q = request.Initial;
        var rows = new List<object>();
        SourceActionSelection? entry = null;
        LiveResult Result(SourceActionIssue? refusal) => new(q.Name, entry?.State, rows, refusal);
        LiveResult Reject(string reason, int? line = null)
        {
            var source = b.ExternalControllers.FirstOrDefault(c => c.State == -1 && c.Line == line);
            return Result(new(-1, source?.File ?? b.Definition, line ?? 0, source?.Kind ?? "selection", reason));
        }
        try
        {
            return Run();
        }
        catch (SourceActionRefusedException ex)
        {
            return Result(ex.Issue);
        }

        LiveResult Run()
        {
            int seat = request.Seat;
            Check(seat is 0 or 1 && request.Keys.Length is >= 1 and <= 600, "Invalid physical input.");
            var opposite = q with { State = 0, Previous = 0, Facing = -q.Facing, Variables = null, Floats = null };
            var self = b.BeginSelected(Selection(b, q), Origin(q), Facts(q, 0)).After;
            var peer = b.BeginSelected(Selection(b, opposite), Origin(opposite) with { X = q.Gap * q.Facing },
                Facts(opposite with { Gap = 0 }, 0)).After;
            var clock = commands.Begin();
            int boundary = request.Keys.Length - 1;
            for (int t = 0; t < boundary + q.Ticks; t++)
            {
                var keys = t <= boundary ? (SourceCommandKeys)request.Keys[t] : SourceCommandKeys.None;
                clock = commands.Step(clock, new(keys, self.Facing));
                var active = commands.ActiveNames(clock);
                var facts = SourceLiveRouteFacts.Build(commands, Actor(b, seat, self), Actor(b, 1 - seat, peer), 2, false);
                var choice = selector.Select(commands, clock, facts);
                var now = LiveInputs(b, 1 - seat, peer, active, t) with { HitCounts = self.HitCounts };
                SourceActionSelection? selected = null;

                if (choice.Status == SourceRouteStatus.Selected)
                {
                    if (t != boundary)
                        return Reject($"Unexpected competing winner {choice.State} at tick {t}.", choice.SourceLine);
                    if (!(self.State is 0 or 11 && self.Control && self.X == 0 && self.Facing == q.Facing &&
                        peer.State == 0 && peer.X == q.Gap * q.Facing && peer.Y == 0 && peer.Facing == -q.Facing))
                        return Reject("Expected controlled neutral selection and a stationary peer.", choice.SourceLine);
                    selected = entry = new(commands.Archive, commands.CommandSource, choice.State!.Value,
                        choice.Animation, choice.Control, choice.VariableWrites, b.Definition, b.DefinitionSource);
                }
                else
                {
                    if (choice.Status != SourceRouteStatus.None)
                        return Reject($"Unresolved selection at tick {t}: {choice.Reason}", choice.SourceLine);
                    if (t == boundary) return Reject("No selection on final physical sample.");
                    now = now with { PriorWrites = new(choice.VariableWrites) };
                }
                var step = b.Step(self, now, selected);
                if (selected != null)
                {
                    var first = b.BeginSelected(selected, BeforeSelection(self), now);
                    Check(JsonSerializer.Serialize(step, Json) == JsonSerializer.Serialize(first, Json),
                        "Resume and selected entry diverged.");
                }
                var other = b.Step(peer, LiveInputs(b, seat, self, [], t));
                rows.Add(new { selected = selected?.State, commands = active.Order(StringComparer.Ordinal), step = Project(step) });
                (self, peer) = (step.After, other.After);
            }
            if (entry == null || rows.Count != boundary + q.Ticks)
                throw new InvalidOperationException("Incomplete live selection.");
            return Result(null);
        }
    }

    public static void RunLive(string[] args)
    {
        var folder = args.Single();
        byte[] FileBytes(string name) => File.ReadAllBytes(Path.Combine(folder, name));
        byte[] action = FileBytes("bank.json"), cmd = FileBytes("commands.json"), plan = FileBytes("selector.json");
        var b = SourceActionBank.Parse(action, Digest(action));
        var commands = SourceCommandBank.Parse(cmd, Digest(cmd));
        var selector = SourceOrderedSelection.Parse(plan, Digest(plan), commands);
        Check(commands.Archive == b.Archive && commands.CommandSource == b.CommandSource, "Unbound command source.");
        var requests = JsonSerializer.Deserialize<Physical[]>(FileBytes("physical.json"), Json)!;
        using var output = File.Open(Path.Combine(folder, "live.json"), FileMode.CreateNew, FileAccess.Write);
        JsonSerializer.Serialize(output, requests.Select(r => RunTape(b, commands, selector, r)), Json);
    }
}
