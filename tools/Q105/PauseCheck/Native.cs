using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Independent AIR clock projection from the same three private products.
// Current is the element after advance. Drawn is the element just consumed.
// A finite track wraps to its first element on its exact end tick.
internal sealed class AirChecks
{
    private readonly Dictionary<int, int[]> _tracks = new();
    internal AirChecks(byte[] action, byte[] flight, byte[] landing)
    {
        foreach (var (data, key) in new[] { (action, "animations"), (flight, "tracks"), (landing, "animations") })
        {
            using var doc = JsonDocument.Parse(data);
            foreach (var track in doc.RootElement.GetProperty(key).EnumerateArray())
            {
                int id = track.GetProperty("action").GetInt32();
                if (id == 0) continue; // Peer collision track only, not an idle clock for both actors.
                var durations = track.GetProperty("durations").Deserialize<int[]>()!;
                if (!_tracks.TryAdd(id, durations) && !_tracks[id].SequenceEqual(durations))
                    throw new InvalidDataException($"Inconsistent AIR {id} across products.");
            }
        }
    }

    internal (int Current, int Drawn, int Age, int AnimTime)? Read(int id, int tick)
    {
        if (!_tracks.TryGetValue(id, out var d)) return null;
        int duration = d[^1] < 0 ? -1 : d.Sum();
        if (tick < 1 || duration >= 0 && tick > duration)
            throw new InvalidDataException($"Invalid committed AIR {id} time {tick}.");
        (int Element, int Elapsed) At(int t)
        {
            if (t == duration) return (1, 0);
            int n = 0;
            while (n < d.Length - 1 && t >= d[n]) t -= d[n++];
            return (1 + n, t);
        }
        var cur = At(tick);
        return (cur.Element, At(tick - 1).Element, cur.Elapsed, tick - duration);
    }
}

// No trace field drives Step, movement, host authority, or input generation.
// A and D are archive roles (Zero, Krizalid), not permanent player numbers.
internal sealed class Native
{
    private readonly string[] _rows;
    private readonly string _name;
    private readonly int _z;
    private readonly AirChecks _air;
    private readonly bool _extended;
    private int _tick, _borrowed, _damage;
    private int _entry = -1, _origin = -1, _activation = -1, _acquired = -1, _paid = -1;
    private int _release = -1, _landing = -1, _returned = -1, _effect = -1;
    internal int Checks { get; private set; }
    internal int Sounds { get; private set; }
    internal int Requests { get; private set; }
    internal int Frozen { get; private set; }

    internal Native(string path, int z, AirChecks air, int frames, bool extended)
    {
        _name = Path.GetFileNameWithoutExtension(path);
        _z = z;
        _air = air;
        _extended = extended;
        var all = File.ReadAllLines(path);
        _rows = all.Where(line => line.StartsWith("Q80 ", StringComparison.Ordinal)).ToArray();
        if (_rows.Length != frames || all[^1] != "PASS")
            throw new InvalidDataException($"Incomplete native test {_name} ({_rows.Length}/{frames}).");
    }

    private void Check<T>(string field, T native, T core)
    {
        if (!EqualityComparer<T>.Default.Equals(native, core))
            throw new InvalidDataException($"Q105 {_name} frame {_tick} {field} native={native} core={core}");
        Checks++;
    }

    private static int Buttons(InputBits raw)
    {
        const InputBits directions = InputBits.Up | InputBits.Down | InputBits.Left | InputBits.Right;
        if ((raw & ~(directions | InputBits.LightKick | InputBits.HeavyKick | InputBits.LightPunch)) != 0)
            throw new InvalidDataException($"Unexpected input bits {raw}");
        return (int)(raw & directions) | (raw.HasFlag(InputBits.LightKick) ? 16 : 0) |
            (raw.HasFlag(InputBits.HeavyKick) ? 32 : 0) | (raw.HasFlag(InputBits.LightPunch) ? 128 : 0);
    }

    private Dictionary<string, string[]> Row(int at)
    {
        var parts = _rows[at].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Check("tick", int.Parse(parts[1], CultureInfo.InvariantCulture), at);
        return parts.Skip(2).Select(w => w.Split('=', 2))
            .ToDictionary(p => p[0], p => p[1].Split('/'), StringComparer.Ordinal);
    }

    internal void Compare(BattleState before, BattleState state, IReadOnlyList<BattleEvent> events)
    {
        var data = Row(_tick);
        int I(string k, int n = 0) => int.Parse(data[k][n], CultureInfo.InvariantCulture);
        bool B(string k, int n = 0) => bool.Parse(data[k][n]);
        float F(string k, int n) => float.Parse(data[k][n], CultureInfo.InvariantCulture);
        static float Float(uint bits) => BitConverter.UInt32BitsToSingle(bits);
        static SourceMatchSeat Match(BattleState s, int seat) => s.Fighter(seat).SourceActualNeutralHost!.OwnedRound!.Match!;
        int z = _z, d = 1 - z;
        var actor = Match(state, z);
        var peer = Match(state, d);
        var cap = actor.Capture!;
        var victim = peer.Capture!;
        var owner = state.Fighter(z).SourceActualNeutralHost!;
        var prior = Match(before, z);
        var pause = actor.Clock.Pause!;
        var rng = state.SourceRandom!.Value;
        Check("game time", I("game"), before.Frame);
        Check("match time", I("match"), state.Frame);
        Check("committed frame", _tick + 1, state.Frame);
        Check("seed", I("seed"), rng.Seed);
        Check("calls", (long)I("calls"), rng.Draws - before.SourceRandom!.Value.Draws);
        Check("pause previous buffer", I("gp"), prior.Clock.Pause!.Buffer);
        Check("pause remaining", I("gp", 1), pause.Remaining);
        Check("pause next buffer", I("gp", 2), pause.Buffer);
        Check("pause issuer", I("gp", 3), pause.Issuer);
        Check("pause background", B("gp", 4), pause.Background);
        Check("shared pause", pause, peer.Clock.Pause);
        if (I("gp", 1) > 0) Frozen++;
        if (I("gp", 2) < 0) Requests++;
        Check("frozen ticks", Frozen, pause.Frozen);
        Check("pause count", Requests, pause.Requests);
        var issued = events.Where(e => e.ActualAux is { Kind: "pause" }).ToArray();
        Check("pause event count", I("gp", 2) < 0 ? 1 : 0, issued.Length);
        foreach (var e in issued)
        {
            Check("pause event seat", I("gp", 3), e.SourceFighterId);
            Check("pause event duration", ~I("gp", 2), e.ActualAux!.Value.A);
            Check("pause event background", B("gp", 4), e.ActualAux!.Value.C != 0);
        }
        Check("envcolor", I("envcolor"), events.Where(e => e.ActualAux is { Kind: "envcolor" })
            .Sum(e => e.ActualAux!.Value.D));
        if (_extended)
        {
            var c = cap.Input;
            Check("command visible", B("motion"), c.Buffer > 0);
            Check("a buffer", I("motion", 1), c.Button == InputBits.LightKick ? c.Buffer : 0);
            Check("b buffer", I("motion", 2), c.Button == InputBits.HeavyKick ? c.Buffer : 0);
            Check("peer hado_a", B("motion", 3), victim.Input.Buffer > 0 || peer.Special!.Command.Recognized);
            Check("A var(2)", I("motion", 4), owner.Root.Variables[2]);
            Check("projectiles", I("proj"), state.Projectiles.Count);
            Check("frozen projectiles", I("proj", 1), 0);
        }

        // Boundary probes also watch the slots immediately before actionRun.
        // Equal priority is broken by entity id. State time is advanced by
        // actionRun, but both animations wait for the collision/tick phase.
        if (data.ContainsKey("order") && _tick >= 209)
        {
            var previous = before.Fighter(z).SourceActualNeutralHost!.Root;
            var defender = before.Fighter(d).SourceActualNeutralHost!.Root;
            var current = state.Fighter(d).SourceActualNeutralHost!.Root;
            bool first = z == 0 || previous.Attack != null || previous.State is 1500 or 1501 ||
                defender.State is 1502 or 1406 or 5100 or 5101 or 5110;
            Check("root slot order", data["order"][0], first ? "AD" : "DA");
            if (defender.State == 5120)
            {
                var seen = first ? defender : current;
                Check("redirect state", I("seenA"), seen.State);
                Check("redirect state time", I("seenA", 1), seen.Time);
                Check("redirect AIR", I("seenA", 2), seen.Animation);
                if (seen.Animation == 5120)
                    Check("redirect AnimTime", I("seenA", 3), _air.Read(5120, defender.AirTime)!.Value.AnimTime);
            }
        }
        for (int i = 0; i < 2; i++)
        {
            int seat = i == 0 ? z : d;
            var fighter = state.Fighter(seat);
            var host = fighter.SourceActualNeutralHost!;
            var root = host.Root;
            var round = host.OwnedRound!;
            var match = round.Match!;
            var bank = match.Special!;
            var other = Match(state, 1 - seat).Special!;
            var clock = match.Clock;
            string k = i == 0 ? "A" : "D";
            string h = i == 0 ? "a" : "";
            Check(k + " round", I("r"), clock.Number);
            Check(k + " local tick", I("t"), _tick - clock.StartFrame);
            Check(k + " phase", I("round"), clock.Phase);
            Check(k + " intro", I("intro"), clock.Intro);
            Check(k + " play", I("play"), clock.PlayTime);
            Check(k + " input", I("input", i), Buttons(bank.Command.Raw));
            Check(k + " root pause allowance", I("gp", 5 + i), pause.Actor(0).MoveTime);
            if (_extended) Check(k + " frozen", B("frozen", i), pause.Actor(0).Frozen);
            Check(k + " pre", I(i == 0 ? "pre" : "pred"), before.Fighter(seat).SourceActualNeutralHost!.Root.State);
            Check(k + " state", I(k), root.State);
            Check(k + " previous", I("prev", i), root.PreviousState);
            Check(k + " time", I(k, 1), root.Time);
            Check(k + " state owner", I("owner" + k), bank.StateOwner);
            Check(k + " AIR", I(k, 2), root.Animation);
            Check(k + " AIR owner", I("owner" + k, 1), bank.AirOwner);
            Check(k + " sprite owner", I("owner" + k, 2), bank.Seat);
            Check(k + " bind X", I("bind" + k, 2), bank.BindX);
            Check(k + " bind Y", I("bind" + k, 3), bank.BindY);
            if (data.ContainsKey("hb" + k) && _tick >= 209)
            {
                int throws = match.Capture!.ThrowImmune;
                Check(k + " protection slot 0", I("hb" + k), throws > 0 ? throws : bank.AllImmune);
                Check(k + " protection slot 1", I("hb" + k, 1), throws > 0 ? bank.AllImmune : 0);
            }
            Check(k + " bound", B("bind" + k, 1), bank.Bound);
            Check(k + " target count", I("bind" + k, 5), bank.Target == -1 ? 0 : 1);
            Check(k + " target seat", I("bind" + k, 5) == 0 ? -1 : 1 - seat, bank.Target);
            Check(k + " targeted by", I("bind" + k, 6), other.Target == seat ? 1 : 0);
            if (_air.Read(root.Animation, root.AirTime) is {} track)
            {
                Check(k + " AIR cursor", I("clock" + k), root.AirTime);
                Check(k + " element age", I("clock" + k, 1), track.Age);
                Check(k + " AnimTime", I("clock" + k, 2), track.AnimTime);
                Check(k + " current element", I(k, 10), track.Current);
                Check(k + " drawn element", I(k, 11), track.Drawn);
            }
            Check(k + " control", B(k, 3), round.Control);
            string posture = round.GuardHit?.Reaction.Posture ?? round.Reaction?.Reaction.Posture
                ?? round.Guard?.Posture ?? (bank.Recovery != null ? "L" : root.State == 1406 ? "A" : match.Normals!.Posture);
            Check(k + " posture", I(k, 4), posture switch
            {
                "S" => 1, "C" => 2, "A" => 4, "L" => 8,
                _ => throw new InvalidDataException($"Unknown posture at {_tick}")
            });
            Check(k + " X", F(k, 5), Float(root.PositionX));
            Check(k + " VX", F(k, 6), Float(root.VelocityX));
            Check(k + " Y", F(k, 7), Float(bank.PositionY));
            Check(k + " VY", F(k, 8), Float(bank.VelocityY));
            Check(k + " facing", I(k, 9), root.Facing);
            Check(k + " life", I("life", i), fighter.Health);
            Check(k + " power", I("pow", i), root.Power);
            Check(k + " pause", I("pause", i), fighter.HitstopRemainingFrames);
            Check(k + " shake", I(h + "shake"), round.GuardHit?.Shake ?? round.Reaction?.Shake ?? bank.Shake);
            Check(k + " hit", I(h + "hit"), round.GuardHit?.Hit ?? round.Reaction?.Hit ?? bank.Hit);
            Check(k + " fall count", I(h + "ghv", 7), bank.Recovery?.FallCount ?? 0);
            Check(k + " in guard distance", i == 1 && B("guarddist", 1), round.InGuardDistance);
            Check(k + " payment", before.Fighter(seat).Health - fighter.Health,
                events.Where(e => e.TargetFighterId == seat && e.Type is BattleEventType.Hit or BattleEventType.Blocked)
                    .Sum(e => e.Amount));
        }

        // Cross-check receipt times against the native transitions and
        // target life deltas even when a prior normal made a separate debit.
        if (I("A") == 1500 && I("A", 1) == 1) { _entry = _tick; _origin = I("prev"); }
        if (I("hitdef") == 1500 && _activation == -1) _activation = _tick;
        if (I("D") == 1502 && I("D", 1) == 0) _acquired = _tick;
        if (I("pred") is 1502 or 1406 && I("gp", 1) == 0) _borrowed++;
        if (I("pred") == 1502 && before.Fighter(d).Health > I("life", 1))
        {
            Check("unique payment", -1, _paid);
            _paid = _tick;
            _damage = before.Fighter(d).Health - I("life", 1);
        }
        if (I("D") == 1406 && I("pred") == 1502) _release = _tick;
        if (I("D") == 5100 && I("pred") == 1406) _landing = _tick;
        if (I("A") == 0 && I("pre") is 1500 or 1501) _returned = _tick;
        if (!data["fxanimA"].Contains("1502")) _effect = -1;
        else if (_effect == -1) _effect = _tick;
        Check("throw active or completed", _entry >= 0, cap.Receipt != null);
        Check("receiver receipt absent", true, victim.Receipt == null);
        Check("borrowed actions", _borrowed, victim.BorrowedTicks);
        Check("landing", _landing, victim.Landing);
        Check("activation request", _activation == _tick ? 1 : 0,
            events.Count(e => e.Type == BattleEventType.AttackActive && e.MoveId == "source-state-1500"));
        if (cap.Receipt is {} r)
        {
            Check("entry", _entry, r.Entry);
            Check("origin", _origin, r.Origin);
            Check("activation", _activation, r.Activation);
            Check("acquired", _acquired, r.Acquired);
            Check("paid", _paid, r.Paid);
            Check("throw damage", _damage, r.Damage);
            Check("release", _release, r.Released);
            Check("returned", _returned, r.Returned);
            Check("effect", _effect, r.Effect);
        }

        int[] slots = [1, 14, 9, 17];
        for (int n = 0; n < slots.Length; n++)
            Check($"A var({slots[n]})", I("vars", n), owner.Root.Variables[slots[n]]);
        var meter = owner.Root.Owned!;
        Check("A var(5)", I("bonus"), owner.Root.Variables[5]);
        Check("A fvar(1)", F("bonus", 1), Float(meter.Float1));
        Check("A var(59)", I("bonus", 2), owner.Root.Variables[59]);
        Check("A MoveContact", I("contact"), owner.OwnedRound!.MoveContact);
        var children = data.Keys.Where(k => k.Length > 1 && k[0] == 'h' && k.Skip(1).All(char.IsAsciiDigit)).ToArray();
        Check("helpers", I("helpers"), meter.HelperId == 0 ? 0 : 1);
        Check("helper records", I("helpers"), children.Length);
        foreach (string child in children)
        {
            Check("helper role/clock/AIR", string.Join("/", data[child]),
                $"{meter.HelperId}/{meter.HelperId}/{meter.HelperTime}/8500");
            if (!_extended) continue;
            string k = "hf" + child[1..];
            Check("helper paused", B(k), pause.Actor(prior.Capture!.HelperAllowance).Frozen);
            Check("helper command table", B(k, 1), meter.HelperId != 0);
            Check("helper previous allowance", I(k, 2), prior.Capture.HelperAllowance);
            Check("helper allowance", I(k, 3), cap.HelperAllowance);
            Check("helper SuperPause allowance", I(k, 4), cap.HelperAllowance + pause.Frozen);
        }
        var ids = meter.DisplayIds.Concat(actor.Sparks.Select(_ => -1));
        var actions = meter.DisplayIds.Concat(actor.Sparks.Select(s => s.Action));
        if (cap.Receipt is { Effect: >= 0 }) { ids = ids.Append(0); actions = actions.Append(1502); }
        Check("A effects", string.Join("/", data["fxA"]), string.Join("/", ids));
        Check("A effect AIR", string.Join("/", data["fxanimA"]), string.Join("/", actions));
        Check("D effects", string.Join("/", data["fxD"]), string.Join("/", peer.Sparks.Select(_ => -1)));
        Check("D effect AIR", string.Join("/", data["fxanimD"]), string.Join("/", peer.Sparks.Select(s => s.Action)));
        CheckSounds(data["snd"], events);
        _tick++;
    }

    private void CheckSounds(string[] observed, IReadOnlyList<BattleEvent> events)
    {
        // PlaySnd emits a regular cue plus a site-local optional volume
        // override. The common bank is explicitly routed through an Aux.
        var projected = new List<string>();
        foreach (var e in events)
        {
            string who = e.SourceFighterId == _z ? "A" : "D";
            if (e.ActualSound is {} s)
            {
                int volume = events.Where(v => v.SourceFighterId == e.SourceFighterId &&
                    v.ActualAux is { Kind: "sound-volume" } a && a.ControllerLine == s.ControllerLine)
                    .Select(v => v.ActualAux!.Value.B).DefaultIfEmpty(100).Single();
                projected.Add($"{who}:s:{s.Group}:{s.Sample}:{s.Channel}:{volume}");
            }
            else if (e.ActualAux is { Kind: "commonsound" } c)
                projected.Add($"{who}:f:{c.A}:{c.B}:{c.C}:100");
        }
        Check("sounds", string.Join("/", observed), string.Join("/", projected));
        Sounds += projected.Count;
    }

    internal void Done(int entry, bool hit)
    {
        Check("consumed rows", _rows.Length, _tick);
        Check("1500 entry", entry, _entry);
        Check("HitDef activation", entry + 40, _activation);
        Check("1502 acquisition", hit ? entry + 40 : -1, _acquired);
        Check("payment tick", hit ? entry + 142 : -1, _paid);
        Check("debit", hit ? 221 : 0, _damage);
        Check("1406 release", hit ? entry + 192 : -1, _release);
        Check("5100 landing", hit ? entry + 238 : -1, _landing);
        Check("1500/1501 completion", true, _returned >= 0);
        Check("pause requests", hit ? 6 : 0, Requests);
        Check("frozen ticks", hit ? 12 : 0, Frozen);
    }
}
