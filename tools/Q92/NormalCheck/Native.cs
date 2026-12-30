using System.Globalization;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Read native observations only after BattleSimulation has committed a step.
// A and D in the Q80 wire are library identities, independent of attacker and seat.
internal sealed class Native(string path, int z, bool zeroAttack, string key, int gap, string guard,
    string[]? observations = null, Func<int,int,int>? orderedSite = null, string? sequence = null)
{
    private readonly string[] _rows = observations ?? File.ReadLines(Directory.Exists(path)
        ? Path.Combine(path, $"{(zeroAttack ? "zero" : "kriz")}-{z}-{key}-{gap}-{guard}.log") : path)
        .Where(s => s.StartsWith("Q80 ", StringComparison.Ordinal)).ToArray();
    private readonly string _label = $"{(zeroAttack ? "zero" : "kriz")}-{z}-{key}-{gap}-{guard}";
    private int _source = zeroAttack ? z : 1 - z;
    private readonly List<SourceNormalContact>[] _receipts = [[], []];
    private readonly int[] _life = [1500,1200];
    private int _tick, _action, _activation = -1, _entry = -1, _contact = -1;
    private int _site, _lastBodyTime;
    private long _draws;
    private bool _blocked;
    internal int Hits => _receipts.Sum(x => x.Count(r => !r.Guarded));
    internal int Blocks => _receipts.Sum(x => x.Count(r => r.Guarded));
    internal int Checks { get; private set; }
    // Native playSound includes requests that have no typed volume or sound
    // bank in the host event model. Keep these diagnostics outside Checks.
    internal int NativeSounds { get; private set; }
    internal int CoreSounds { get; private set; }
    internal int SoundDifferences { get; private set; }
    internal string? FirstSoundDifference { get; private set; }

    private void Check<T>(string field, T native, T core)
    {
        if (!EqualityComparer<T>.Default.Equals(native, core))
            throw new InvalidDataException(FormattableString.Invariant(
                $"Q92 {_label} frame {_tick} {field} native={native} core={core}"));
        Checks++;
    }

    internal void Compare(BattleState state, IReadOnlyList<BattleEvent> events)
    {
        if (_tick >= _rows.Length)
            throw new InvalidDataException($"Q92 {_label} frame {_tick} native=EOF core={state.Frame}");
        bool owns = zeroAttack;
        if (sequence != null)
        {
            int turn = _tick < 209 ? 0 : (_tick - 209) / 80;
            owns = char.IsUpper(sequence[turn]);
            if (_tick == 209 + turn * 80)
            {
                _source = owns ? z : 1 - z;
                _activation = _entry = _contact = -1;
                _blocked = false;
                _lastBodyTime = _site = 0;
            }
        }
        else if (key == "series")
        {
            int turn = _tick < 209 ? 0 : (_tick - 209) / 72;
            owns = turn % 2 == 0;
            if (_tick == 209 + turn * 72)
            {
                _source = owns ? z : 1 - z;
                _activation = _entry = _contact = -1;
                _blocked = false;
            }
        }
        var words = _rows[_tick].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var data = words.Skip(2).Select(w => w.Split('=', 2))
            .ToDictionary(pair => pair[0], pair => pair[1].Split('/'), StringComparer.Ordinal);
        static int Parse(string v) => int.Parse(v, CultureInfo.InvariantCulture);
        int I(string k, int n = 0) => Parse(data[k][n]);
        bool B(string k, int n = 0) => bool.Parse(data[k][n]);
        float F(string k, int n = 0) => float.Parse(data[k][n], CultureInfo.InvariantCulture);
        static float Float(uint bits) => BitConverter.UInt32BitsToSingle(bits);

        Check("trace tick", Parse(words[1]), _tick);
        Check("match tick", I("match"), state.Frame);
        Check("committed frame", _tick + 1, state.Frame);
        var rng = state.SourceRandom ?? throw new InvalidDataException($"Missing random state at {_tick}");
        Check("seed", I("seed"), rng.Seed);
        Check("draws", (long)I("calls"), rng.Draws - _draws);
        _draws = rng.Draws;
        for (int i = 0; i < 2; i++)
        {
            var actor = state.Fighter(i == 0 ? z : 1 - z);
            var host = actor.SourceActualNeutralHost!;
            var root = host.Root;
            var round = host.OwnedRound!;
            var match = round.Match!;
            var clock = match.Clock;
            var normals = match.Normals!;
            var k = i == 0 ? "A" : "D";
            var h = i == 0 ? "a" : "";
            Check(k + " round", I("r"), clock.Number);
            Check(k + " tick", I("t"), _tick - clock.StartFrame);
            Check(k + " phase", I("round"), clock.Phase);
            Check(k + " intro", I("intro"), clock.Intro);
            Check(k + " play", I("play"), clock.PlayTime);
            int input = (host.LastDirection * root.Facing) switch { -1 => 4, 1 => 8, _ => 0 };
            if (round.Duel!.Down) input |= 2;
            input |= normals.Button switch
            {
                null => 0, "a" => 16, "b" => 32, "x" => 128, "y" => 256,
                _ => throw new InvalidDataException($"Unknown normal button at {_tick}")
            };
            Check(k + " input", I("input", i), input);
            Check(k + " state", I(k), root.State);
            Check(k + " previous", I("prev", i), root.PreviousState);
            Check(k + " time", I(k, 1), root.Time);
            Check(k + " AIR", I(k, 2), root.Animation);
            Check(k + " control", B(k, 3), round.Control);
            string posture = round.GuardHit?.Reaction.Posture ?? round.Reaction?.Reaction.Posture
                ?? round.Guard?.Posture ?? normals.Posture;
            Check(k + " posture", I(k, 4), posture switch
            {
                "S" => 1, "C" => 2, _ => throw new InvalidDataException($"Unknown ground posture at {_tick}")
            });
            Check(k + " X", F(k, 5), Float(root.PositionX));
            Check(k + " VX", F(k, 6), Float(root.VelocityX));
            Check(k + " Y", F(k, 7), 0f);
            Check(k + " VY", F(k, 8), 0f);
            Check(k + " facing", I(k, 9), root.Facing);
            Check(k + " life", I("life", i), actor.Health);
            Check(k + " power", I("pow", i), root.Power);
            Check(k + " pause", I("pause", i), actor.HitstopRemainingFrames);
            Check(k + " shake", I(h + "shake"), round.GuardHit?.Shake ?? round.Reaction?.Shake ?? 0);
            Check(k + " hit", I(h + "hit"), round.GuardHit?.Hit ?? round.Reaction?.Hit ?? -1);
            if (round.Reaction is {} rx)
                Check(k + " hit velocity", F(h + "ghv"), Float(rx.Reaction.Contact.WorldVelocityX));
            if (round.GuardHit is {} block)
                Check(k + " block velocity", F(h + "ghv"), Float(block.Reaction.Contact.GroundHitVelocityX));
            Check(k + " threat", actor.Id != _source && B("guarddist", 1), round.InGuardDistance);
            Check(k + " spark lifetime", data["fx" + k].Count(v => v == "-1"), match.Sparks.Count);
        }

        var own = state.Fighter(z).SourceActualNeutralHost!.Root;
        int[] slots = [1, 14, 9, 17];
        for (int n = 0; n < slots.Length; n++)
            Check($"A var({slots[n]})", I("vars", n), own.Variables[slots[n]]);
        var meter = own.Owned!;
        var children = data.Where(p => p.Key.Length > 1 && p.Key[0] == 'h' && p.Key.Skip(1).All(char.IsAsciiDigit))
            .Select(p => string.Join("/", p.Value)).ToArray();
        Check("helpers", I("helpers"), meter.HelperId == 0 ? 0 : 1);
        Check("helper role/clock/AIR", string.Join(",", children),
            meter.HelperId == 0 ? "" : $"{meter.HelperId}/{meter.HelperId}/{meter.HelperTime}/8500");
        Check("meter display", string.Join("/", data["fxA"].Where(x => x != "" && x != "-1")),
            string.Join("/", meter.DisplayIds));

        var src = owns ? "A" : "D";
        var dst = owns ? "D" : "A";
        var rootAttack = state.Fighter(_source).SourceActualNeutralHost!.Root.Attack;
        bool attacking = I(src) is >= 200 and < 500;
        bool start = attacking && _entry < 0;
        if (start)
        {
            _entry = _tick;
            _action = I(src);
        }
        bool active = attacking && I("hitdef", 1) != 0 && I("hitdef", 2) != 0;
        int time = I(src, 1);
        int next = !owns && attacking && orderedSite != null ? orderedSite(_action, time) : 0;
        bool fire = next > 0 ? time != _lastBodyTime : active && _activation < 0;
        _lastBodyTime = time;
        if (fire)
        {
            _activation = _tick;
            _site = next;
        }
        bool contact = I(dst, 1) == 0 && I(dst) is 5000 or 5010 or 150 or 152;
        if (contact)
        {
            _contact = _tick;
            _blocked = I(dst) is 150 or 152;
            _receipts[_source].Add(new(_action, _contact, _blocked)
                { Site = _site == 0 ? null : new SourceNormalSite(_entry, _site, _activation) });
        }
        var source = state.Fighter(_source).SourceActualNeutralHost!.OwnedRound!;
        var contacts = source.Match!.Normals!.Contacts;
        var expected = _receipts[_source];
        Check("last contact", expected.Count == 0 ? -1 : expected[^1].Frame, source.LastContact);
        Check("normal receipts", true, expected.SequenceEqual(contacts));
        Check("attack", attacking, rootAttack != null);
        if (rootAttack != null)
        {
            Check("attack entry", _entry, rootAttack.EntryFrame);
            Check("activation", _activation, rootAttack.ActivatedFrame ?? -1);
            // The native HitDef is still visible after the target was struck.
            if (_site != 0) Check("authored HitDef line", _site, rootAttack.HitDefSite);
            Check("available HitDef", active && (_contact < 0 || _site > 0 && _contact < _activation), rootAttack.HitDefActive);
        }
        int victimLife = I("life", owns ? 1 : 0);
        bool payment = _contact == _tick - 1 && _contact >= 0;
        Check("start event", start ? 1 : 0, events.Count(e => e.Type == BattleEventType.MoveStarted));
        Check("activation event", fire ? 1 : 0, events.Count(e => e.Type == BattleEventType.AttackActive));
        foreach (var action in events.Where(e => e.Type is BattleEventType.MoveStarted or BattleEventType.AttackActive))
        {
            Check("action event frame", _tick, action.Frame);
            Check("action event source", _source, action.SourceFighterId);
            Check("action event move", "source-state-" + _action, action.MoveId);
        }
        var payments = events.Where(e => e.Type is BattleEventType.Hit or BattleEventType.Blocked).ToArray();
        Check("payment event", payment ? 1 : 0, payments.Length);
        if (payment)
        {
            var e = payments[0];
            Check("payment frame", _tick, e.Frame);
            Check("payment kind", _blocked ? BattleEventType.Blocked : BattleEventType.Hit, e.Type);
            Check("payment source", _source, e.SourceFighterId);
            Check("payment target", 1 - _source, e.TargetFighterId);
            Check("payment amount", _life[owns ? 1 : 0] - victimLife, e.Amount);
        }
        _life[owns ? 1 : 0] = victimLife;

        var observed = data["snd"].Where(v => v.Length > 0).Select(v => v.Split(':')).ToArray();
        var projected = events.Where(e => e.ActualSound != null).Select(e =>
        {
            var s = e.ActualSound!.Value;
            return $"{(e.SourceFighterId == z ? "A" : "D")}:{s.Group}:{s.Sample}:{s.Channel}";
        }).ToArray();
        NativeSounds += observed.Length;
        CoreSounds += projected.Length;
        if (!observed.Select(s => $"{s[0]}:{s[2]}:{s[3]}:{s[4]}").SequenceEqual(projected))
        {
            SoundDifferences++;
            FirstSoundDifference ??= $"{_label} {_tick} native={string.Join("/", data["snd"])} core={string.Join("/", projected)}";
        }
        _tick++;
    }

    internal void Done()
    {
        Check("consumed rows", _rows.Length, _tick);
        Check("probe duration", sequence!=null?209+sequence.Length*80:key == "series" ? 497 : 320, _tick);
    }
}
