using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;

static partial class Program
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string Digest(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    private sealed record Tick(int TickNo, int HitPause = 0, int Hit = 0, int Guarded = 0, int Reversed = 0,
        string[]? Commands = null, SourceActionHitCounts? Counts = null);
    private sealed record Case(string Name, int State, int Ticks, int Facing, float Gap, int Seed, int Previous,
        int Power, int MaxPower, int Life, float Front, float Back, int? Animation = null, bool? Control = null,
        Dictionary<int, int>? VariableWrites = null, Tick[]? Tape = null, int[]? Variables = null, float[]? Floats = null,
        float Velocity = 0, float InitialY = 0, float InitialVy = 0);

    private static SourceActionOrigin Origin(Case c) => new(0, c.Previous, c.Previous == 11 ? "C" : "S", "I",
        c.Previous == 11 ? "C" : "S", true, c.Facing, 0, c.InitialY, c.Velocity, c.InitialVy, c.Power, c.MaxPower,
        Enumerable.Range(0, 60).ToDictionary(i => i, i => c.Variables?[i] ?? 0),
        Enumerable.Range(0, 40).ToDictionary(i => i, i => c.Floats?[i] ?? 0f),
        c.Previous, 0, SourceRandomState.Begin(c.Seed));

    private static SourceActionFacts Facts(Case c, int t)
    {
        var tick = c.Tape?.SingleOrDefault(row => row.TickNo == t) ?? new(t);
        SourceActionSubject peer = new(2, State: 0, Time: 0, Animation: 0, StateType: "S", MoveType: "I",
            Control: true, Facing: -c.Facing, Life: c.Life);
        return new(tick.HitPause, new(tick.Hit, tick.Guarded, tick.Reversed),
            new(c.Gap * c.Facing, 0, -c.Facing, 0, "S", "I", c.Life, c.Front, c.Back),
            tick.Commands ?? [], c.Life, c.Life, 2, 1, t, Alive: true,
            Subjects: new([], [peer], [peer], [], [], []),
            HitCounts: tick.Counts ?? (t == 0 ? new SourceActionHitCounts(0, 0, 0) : null));
    }

    private static SourceActionSelection Selection(SourceActionBank b, Case c) =>
        new(b.Archive, b.CommandSource, c.State, c.Animation, c.Control, c.VariableWrites, b.Definition, b.DefinitionSource);

    private static object Project(SourceActionStep step)
    {
        var p = step.Display;
        var a = step.After;
        var f = p.Frame;
        var x = a.Execution;
        static uint Bits(float v) => BitConverter.SingleToUInt32Bits(v);
        static int[] Box(SourceActionBox v) => [v.Left, v.Top, v.Right, v.Bottom];
        static uint[] Local(SourceActionLocalBox v) => [Bits(v.Left), Bits(v.Top), Bits(v.Right), Bits(v.Bottom)];
        return new
        {
            state = a.State, prev = a.PreviousState, time = a.Time, air = p.Animation, clock = p.AirTime,
            animTime = p.AnimTime, elem = p.Element, elemTime = p.ElementTime, nextClock = a.AirTime, nextElem = a.AirElement,
            contact = new[] { step.Contact.Hit, step.Contact.Guarded, step.Contact.Reversed },
            counts = a.HitCounts is { } counts ? new[] { counts.Hits, counts.UniqueHits, counts.Guards } : null,
            frame = new[] { f.Group, f.Image, f.X, f.Y, f.Time, f.Flip.Contains('H') ? -1 : 1, f.Flip.Contains('V') ? -1 : 1 },
            appearance = new uint[] { (uint)f.Appearance.Blend, f.Appearance.SourceAlpha, f.Appearance.DestinationAlpha,
                Bits(f.Appearance.ScaleX), Bits(f.Appearance.ScaleY), Bits(f.Appearance.Angle) },
            attack = f.Attack.Select(Box), hurt = f.Hurt.Select(Box),
            localAttack = step.Local.Attack.Select(Local), localHurt = step.Local.Hurt.Select(Local), player = Local(step.Local.Player),
            face = a.Facing, ctrl = a.Control, physics = a.Physics, st = x.StateType, mt = x.MoveType,
            power = a.Power, priority = a.SpritePriority, juggle = a.Juggle,
            width = new[] { Bits(a.Width.PlayerFront), Bits(a.Width.PlayerBack), Bits(a.Width.EdgeFront), Bits(a.Width.EdgeBack) },
            attackDistance = new[] { Bits(a.AttackDistance.Front), Bits(a.AttackDistance.Back) },
            pos = new[] { Bits(a.X), Bits(a.Y), Bits(a.VelocityX), Bits(a.VelocityY) },
            ivars = Enumerable.Range(0, 60).Select(i => x.Variables[$"var({i})"]),
            fvars = Enumerable.Range(0, 40).Select(i => Bits(a.Floats[i])),
            seed = a.Random!.Value.Seed,
            hit = x.EvaluatedHitDef is { } h ? new[] { h.Damage, h.GuardDamage, h.HitPauseAttacker,
                h.HitPauseDefender, h.GuardPauseAttacker, h.GuardPauseDefender } : null
        };
    }

    private static object Trace(SourceActionBank b, Case c)
    {
        var origin = Origin(c);
        var selection = Selection(b, c);
        List<object> rows = [];
        SourceActionCursor? before = null;
        SourceActionIssue? refusal = null;
        if (c.Ticks < 1 || c.Ticks > 3600) throw new ArgumentException("Invalid trial length.");
        for (int i = 0; i < c.Ticks; i++)
        {
            var facts = Facts(c, i);
            try
            {
                var step = before == null ? b.BeginSelected(selection, origin, facts) : b.Step(before, facts);
                var air = b.ReadAir(step.Display.Animation, step.Display.AirTime, step.Display.Element);
                Check(air.Pose == step.Display && air.TotalTime == air.Pose.AirTime - air.Pose.AnimTime &&
                    air.Durations[air.Pose.Element - 1] == air.Pose.Frame.Time, "Live AIR and display disagree.");
                var saved = JsonSerializer.SerializeToUtf8Bytes(step.After, Json);
                var restored = JsonSerializer.Deserialize<SourceActionCursor>(saved, Json)!;
                b.ValidateCursor(restored);
                if (before != null)
                {
                    var replay = b.Step(JsonSerializer.Deserialize<SourceActionCursor>(
                        JsonSerializer.SerializeToUtf8Bytes(before, Json), Json)!, facts);
                    Check(JsonSerializer.Serialize(step, Json) == JsonSerializer.Serialize(replay, Json), "Replay diverged.");
                }
                rows.Add(Project(step));
                before = step.After;
            }
            catch (SourceActionRefusedException ex)
            {
                refusal = ex.Issue;
                break;
            }
        }
        return new { c.Name, rows, refusal };
    }

    private static void Check(bool test, string reason)
    {
        if (!test) throw new InvalidOperationException(reason);
    }

    private static T Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T e) { return e; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }

    private static void RejectWire(byte[] bytes, Action<JsonNode> mutate)
    {
        JsonNode node = JsonNode.Parse(bytes)!;
        mutate(node);
        byte[] wire = JsonSerializer.SerializeToUtf8Bytes(node);
        Throws<ArgumentException>(() => SourceActionBank.Parse(wire, Digest(wire)));
    }

    private static void Verify(byte[] bytes, SourceActionBank b, SourceActionBank other)
    {
        Check(!b.BattleAdmitted && !b.GlobalEffectsLinked && b.ExternalControllers.Any(r => r.State == -2) &&
            b.Guarded.Any(r => r.State == 91 && r.Kind == "helper") && b.Rejected.Any(r => r.State == 92),
            "An incomplete source was advertised as linked.");
        Throws<ArgumentException>(() => SourceActionBank.Parse(bytes, new string('0', 64)));
        void Reject(Action<JsonNode> mutate) => RejectWire(bytes, mutate);
        Reject(n => n["battleAdmitted"] = true);
        Reject(n => n["globalEffectsLinked"] = true);
        Reject(n => n["states"]![0]!["state"] = -1);
        Reject(n => n["states"]![0]!["header"]!["anim"] = JsonNode.Parse("""{"kind":"number","value":"999997","args":[]}"""));
        Reject(n => n["negativeStates"]![0]!["controllers"]![0]!["line"] = 0);
        Reject(n => n["rejected"]![0]!["file"] = "unknown");
        Reject(n => n["states"]![0]!["controllers"]![0]!["kind"] = "helper");
        Reject(n =>
        {
            var entry = n["states"]!.AsArray().Single(s => s!["state"]!.GetValue<int>() == 73)!;
            var hit = entry["controllers"]!.AsArray().Single(s => s!["kind"]!.GetValue<string>() == "hitdef")!;
            var fields = hit["values"]!.AsObject();
            var damage = fields["damage"]!.DeepClone();
            fields.Remove("damage");
            fields["damage"] = damage;
        });
        Reject(n => n["states"]![0]!["controllers"]![0]!["condition"]!["kind"] = "dropped");
        Reject(n => n["animations"]![0]!["elements"]![0]!["time"] = 0);
        Reject(n => n["animations"]![0]!["elements"]![0]!["appearance"]![0] = 4);
        Reject(n => n["animations"]![0]!["elements"]![0]!["appearance"]![1] = 256);
        Reject(n => n["animations"]![0]!["elements"]![0]!["appearance"]![3] = uint.MaxValue);
        Reject(n => n["movement"]!["yaccel"] = uint.MaxValue);
        Reject(n => n["profile"]!["standing"]![0] = uint.MaxValue);
        Reject(n => n["profile"]!["standing"]![2] = 0);
        Reject(n => n["engineFiles"]!["src/char.go"] = new string('1', 64));

        var c = new Case("test", 73, 20, 1, 40, 9191, 0, 100, 3000, 1000, 17, 13,
            VariableWrites: new() { [3] = 12 });
        var facts = Facts(c, 0);
        var origin = Origin(c);
        var select = Selection(b, c);
        SourceActionStep Start(int state) => b.BeginSelected(select with { State = state }, origin, facts);
        var first = Start(73);
        Check(b.OwnActions!.Contains(401) && b.ReadAir(401, 0).LoopElement == 2 &&
            b.ReadAir(402, 5).TotalTime == -1, "Missing host AIR inventory or duration.");
        Check(b.PlayerBox("C") == new SourceActionLocalBox(-11, -33, 15, 0), "Incorrect signed Clsn3.");
        Throws<ArgumentException>(() => b.ReadAir(401, 1, 3));
        Throws<ArgumentException>(() => b.ReadAir(999997, 0));
        Check(first.After.Time == 1 && first.After.Power == 112 && first.Display.Animation == 401 &&
            first.After.Execution.Variables["var(5)"] == 6, "Missing live header or distance.");
        Check(other.BeginSelected(Selection(other, c), origin, facts).Display.Animation == 901, "Cross-owner alias.");
        Throws<ArgumentException>(() => other.BeginSelected(select, origin, facts));
        Throws<ArgumentException>(() => other.Step(first.After, facts));
        Throws<ArgumentException>(() => b.Step(first.After with { AirTime = 100 }, facts));
        Throws<ArgumentException>(() => b.Step(first.After with { AirElement = 2 }, facts));
        Throws<ArgumentException>(() => b.Step(first.After with { AirElement = 0 }, facts));
        Throws<ArgumentException>(() => b.ValidateCursor(first.After with { HitCounts = null }));
        Throws<ArgumentException>(() => b.Step(first.After, facts with { HitCounts = new(-1, 1, 1) }));
        Check(first.Transfers is [{ From: 0, To: 73, Kind: SourceActionTransferKind.Selection, ControllerIndex: null }],
            "Missing selection transfer.");
        var carry = select with { State = 102, VariableWrites = new Dictionary<int, int> { [6] = 1, [7] = 1 } };
        var beforeCarry = b.BeginSelected(carry, origin, facts).After;
        var observed = facts with { Contact = new(0, 1, 0), HitCounts = new(5, 2, 1) };
        var kept = b.Step(beforeCarry, observed);
        Check(kept.Transfers is [{ From: 102, To: 103, Kind: SourceActionTransferKind.ChangeState,
            KeepHitCounts: true, KeepContact: true, ControllerIndex: 0, SourceLine: > 0 }] &&
            kept.After.Execution.Variables["var(34)"] == 100 && kept.After.HitCounts == observed.HitCounts &&
            kept.Contact == default, "StateDef order or MoveHitReset.");
        var chained = b.Step(beforeCarry, observed with { Contact = new(0, 0, 1) });
        Check(chained.Transfers is [{ From: 102, To: 103 }, { From: 103, To: 86, Kind: SourceActionTransferKind.SelfState }] &&
            chained.After.HitCounts == new SourceActionHitCounts(0, 0, 0) &&
            chained.After.Execution.Variables["var(34)"] == 10000, "Lost a same-tick transition or retained stale counts.");
        Throws<SourceActionRefusedException>(() => b.BeginSelected(carry with { State = 103 }, origin,
            facts with { HitCounts = null }));
        Throws<ArgumentException>(() => b.ValidateCursor(first.After with { Width = new(float.NaN, 0, 0, 0) }));
        Throws<ArgumentException>(() => b.Step(first.After with { Time = 8 }, facts));
        Throws<ArgumentException>(() => b.Step(first.After with { Time = 0 }, facts));
        Throws<ArgumentException>(() => b.Step(first.After with { Execution = first.After.Execution with { MoveId = "other" } }, facts));
        Throws<SourceActionRefusedException>(() => b.BeginSelected(select, origin with { Variables = new Dictionary<int, int>() }, facts));
        Throws<SourceActionRefusedException>(() => b.BeginSelected(select, origin, facts with { Opponent = null }));
        Throws<SourceActionRefusedException>(() => b.BeginSelected(select, origin, facts with { HitPause = 1 }));
        Throws<SourceActionRefusedException>(() => b.BeginSelected(select, origin with { Animation = 999997 }, facts));
        Throws<SourceActionRefusedException>(() => b.Step(first.After, facts with { OwnState = false }));
        Throws<SourceActionRefusedException>(() => b.Step(first.After, facts with { GlobalPaused = true }));
        Throws<SourceActionRefusedException>(() => Start(-1));
        Throws<SourceActionRefusedException>(() => Start(999999));
        Throws<SourceActionRefusedException>(() => Start(92));
        Throws<SourceActionRefusedException>(() => Start(93));
        var linked = select with { State = 95 };
        Throws<SourceActionRefusedException>(() => b.BeginSelected(linked, origin, facts with { Subjects = null }));
        SourceActionSubject helper = new(41, State: 55, Variables: new Dictionary<int, int> { [3] = 27 });
        var read = b.BeginSelected(linked, origin, facts with
            { Subjects = new(Helpers: [helper, helper with { State = 56 }]) });
        Check(read.After.Execution.Variables["var(7)"] == 27, "Helper creation order lost.");
        var writes = b.Step(read.After, facts with { PriorWrites = new(new Dictionary<int, int> { [7] = 43 },
            new Dictionary<int, float> { [9] = .875f }) });
        Check(writes.After.Execution.Variables["var(7)"] == 43 && writes.After.Floats[9] == .875f,
            "External register updates on nonselection ticks were dropped.");
        Throws<SourceActionRefusedException>(() => b.BeginSelected(select with { State = 90 }, origin with { Random = null }, facts));
        var chosen = b.Step(first.After, facts, select with { State = 86 });
        Check(chosen.After is { State: 86, PreviousState: 73, Time: 1 } && chosen.After.Execution.StartedFrame == 1,
            "External selection did not replace the current positive body.");
        var pending = Start(91).After;
        string unchanged = JsonSerializer.Serialize(pending);
        var rejected = Throws<SourceActionRefusedException>(() => b.Step(pending, facts with { Commands = ["jab"] }));
        Check(rejected.Issue.Kind == "helper" && rejected.Issue.Line > 0 &&
            JsonSerializer.Serialize(pending) == unchanged, "Partial tick leaked on refusal.");
        Throws<SourceActionRefusedException>(() => b.Step(pending, facts with { Commands = null }));
        var alternate = b.Step(pending, facts);
        Check(alternate is { Visits: 2, After.State: 11, After.Time: 1, After.Random.Draws: 1 },
            "Wrong competing route or RNG ownership.");
        Check(b.Guarded.Any(issue => issue.State == 99 && issue.Reason.Contains("gethitvar")),
            "Missing unresolved trigger diagnostic.");
        var guard = b.BeginSelected(select with { State = 99, VariableWrites = new Dictionary<int, int> { [9] = 1 } },
            origin, facts);
        Check(Throws<SourceActionRefusedException>(() => b.Step(guard.After, facts)).Issue.Reason.Contains("gethitvar"),
            "Missing guard silently fell through to a later transition.");
        Check(b.Step(guard.After, facts with { Commands = ["jab"] }).After.State == 11 &&
            b.Step(Start(99).After, facts).After.State == 0, "Numbered alternatives were not evaluated in order.");
        var repeat = Start(98).After;
        Check(repeat.MotionRepeatCounters is [3, 0], "Motion countdown missing.");
        Throws<ArgumentException>(() => b.Step(repeat with { MotionRepeatCounters = [4, 0] }, facts));
        Throws<ArgumentException>(() => b.Step(repeat with { MotionRepeatCounters = null }, facts));
        var hit = b.Step(b.Step(first.After, facts).After, facts);
        Check(hit.After.Execution.EvaluatedHitDef is { Damage: 12 } && hit.Display.Frame.Attack.Count == 1, "Missing HitDef.");
        Throws<ArgumentException>(() => b.ValidateCursor(hit.After with { ActiveHit = null }));
        var mix = new Dictionary<string, SourceActionValue>(hit.After.ActiveHit!.Values)
            { ["hitsound.bank"] = new(0, Text: "F") };
        Throws<ArgumentException>(() => b.ValidateCursor(hit.After with { ActiveHit = hit.After.ActiveHit with { Values = mix } }));
        var paused = b.Step(hit.After, facts with { HitPause = 2, Contact = new(1, 0, 0) });
        var again = b.Step(paused.After, facts with { HitPause = 1, Contact = new(1, 0, 0) });
        Check(again.After.Time == hit.After.Time && again.After.AirTime == hit.After.AirTime &&
            again.After.Execution.Variables["var(2)"] == 5, "HitPause or once-only controller.");
        var sized = facts with { Sizes = new(new(17, 13, -56, 0), new(17, 13, -33, 0), new(16, 12, -56, 0)) };
        var sequence = b.BeginSelected(select with { State = 96, VariableWrites = new Dictionary<int, int> { [6] = 1, [21] = 3 } },
            origin, sized with { PriorWrites = new(Floats: new Dictionary<int, float> { [7] = .75f }) });
        Check(sequence.Effects.Single().Kind == "nothitby", "Missing NotHitBy request.");
        var sound = b.Step(sequence.After, sized);
        Check(sound.Effects.Single().Values["value.number"].AsInt == 1, "PlaySnd value was not captured.");
        var attack = b.Step(sound.After, sized);
        Check(b.Step(sound.After, facts).After.Floats[9] == attack.After.Floats[9], "Missing static posture defaults.");
        var payload = attack.After.ActiveHit!.Values;
        Check(attack.After.Execution.EvaluatedHitDef is { Damage: 23, GuardPauseAttacker: 3, GuardPauseDefender: 4 }
            && attack.After.Width == new SourceActionWidth(6.25f, -4, 1, 2) && attack.After.Floats[9] == -2.25f
            && payload["ground.velocity"].AsFloat == -2.5f && payload["sparkno.bank"].Text == "S"
            && payload["guardsound.bank"].Text == "F", "Dynamic HitDef, distance or Width mismatch.");
        var freeze = b.Step(attack.After, sized with { HitPause = 1 });
        Check(freeze.After.Width == attack.After.Width, "HitPause reset Width.");
        var resume = b.Step(freeze.After, sized);
        Check(resume.After.Width == default && resume.Effects.Single().Kind == "attackdist" &&
            resume.After.AttackDistance.Front == 52, "Width did not reset or AttackDist not applied.");
        var idle = Start(0).After;
        for (int i = 0; i < 3700; i++) idle = b.Step(idle, facts).After;
        Check(idle.Time == 3701 && idle.Execution.MotionFiredTicks.Max() == 3700, "Long-running root was truncated.");
        Throws<ArgumentException>(() => idle.Execution.Validate()); // Legacy bounded move policy remains intact.
        var consumed = Start(90).After;
        Throws<ArgumentException>(() => b.Step(consumed, facts with { SharedRandom = origin.Random }));
        Throws<ArgumentException>(() => b.Step(consumed, facts with { SharedRandom = SourceRandomState.Begin(13) }));
        Console.WriteLine("Binding, mutation, replay, refusal, competing transitions and pause checks passed.");
    }

    private static void VerifyOwners(byte[] bytes, SourceActionBank a, SourceActionBank b)
    {
        Check(a.MultipleDefinitions && b.MultipleDefinitions && a.Archive == b.Archive &&
            a.CommandSource == b.CommandSource && a.DefinitionSource == b.DefinitionSource &&
            a.Definition != b.Definition && a.Identity != b.Identity, "Expected sibling DEFs sharing command bytes.");
        var c = new Case("sibling", 73, 20, 1, 40, 1, 0, 100, 3000, 1000, 17, 13);
        var selected = Selection(a, c);
        var facts = Facts(c, 0);
        var first = a.BeginSelected(selected, Origin(c), facts);
        var second = b.BeginSelected(Selection(b, c), Origin(c), facts);
        Check(first.Display.Animation == 401 && second.Display.Animation == 404, "DEF-relative state shadowed.");
        Throws<ArgumentException>(() => b.BeginSelected(selected, Origin(c), facts));
        Throws<ArgumentException>(() => a.BeginSelected(selected with { Definition = null }, Origin(c), facts));
        Throws<ArgumentException>(() => a.BeginSelected(selected with { DefinitionSource = null }, Origin(c), facts));
        Throws<ArgumentException>(() => a.BeginSelected(selected with { DefinitionSource = new string('0', 64) }, Origin(c), facts));
        Throws<ArgumentException>(() => b.Step(first.After, facts));
        Throws<ArgumentException>(() => a.Step(first.After, facts, Selection(b, c)));
        RejectWire(bytes, n => n["precedence"]!["suppressedDefinitions"]![0]!["selected"]!["line"] = 1);
        RejectWire(bytes, n => n["precedence"]!["compilerOrder"]![0] = "unknown");
        RejectWire(bytes, n => n["equivalentAir"]!["actions"]![0]!["suppressedLines"]![0] = 1);
        RejectWire(bytes, n => n["equivalentAir"]!["actions"]![0]!["action"] = 87654);
        Console.WriteLine("Sibling DEF path, source, dispatch and resume checks passed.");
    }

    public static void Main(string[] args)
    {
        if (args.Length < 3) throw new ArgumentException("Expected --run BANK DIGEST CASES OUT, --verify DIFFERENT COMBINED or --owners A B");
        byte[] wire = File.ReadAllBytes(args[1]);
        if (args[0] is "--verify" or "--owners")
        {
            byte[] other = File.ReadAllBytes(args[2]);
            var a = SourceActionBank.Parse(wire, Digest(wire));
            var b = SourceActionBank.Parse(other, Digest(other));
            if (args[0] == "--verify") Verify(wire, a, b);
            else VerifyOwners(wire, a, b);
            return;
        }
        if (args.Length != 5 || args[0] != "--run") throw new ArgumentException("Bad arguments");
        var bank = SourceActionBank.Parse(wire, args[2]);
        var cases = JsonSerializer.Deserialize<Case[]>(File.ReadAllBytes(args[3]), Json)!;
        using var output = File.Open(args[4], FileMode.CreateNew, FileAccess.Write);
        JsonSerializer.Serialize(output, cases.Select(c => Trace(bank, c)), Json);
    }
}
