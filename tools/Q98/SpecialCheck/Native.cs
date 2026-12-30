using System.Globalization;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Only read the native trace after the corresponding Core step has committed.
// A is Zero, D is Krizalid. The command and result never feed back into Step.
internal sealed class Native(string path, int z, string[]? observations = null)
{
    private readonly string[] _rows = observations ?? File.ReadLines(path)
        .Where(line => line.StartsWith("Q80 ", StringComparison.Ordinal)).ToArray();
    private readonly string _case = Path.GetFileNameWithoutExtension(path);
    private int _tick;
    private long _draws;
    internal int Checks { get; private set; }
    internal int NativeSounds { get; private set; }
    internal int CoreSounds { get; private set; }
    internal int SoundDifferences { get; private set; }
    internal string? FirstSoundDifference { get; private set; }

    private void Check<T>(string field, T native, T core)
    {
        if (!EqualityComparer<T>.Default.Equals(native, core))
            throw new InvalidDataException(FormattableString.Invariant(
                $"Q98 {_case} frame {_tick} {field} native={native} core={core}"));
        Checks++;
    }

    private static int Buttons(InputBits raw)
    {
        const InputBits directions = InputBits.Up | InputBits.Down | InputBits.Left | InputBits.Right;
        if ((raw & ~(directions | InputBits.LightKick | InputBits.LightPunch)) != 0)
            throw new InvalidDataException($"Unexpected input bits {raw}");
        return (int)(raw & directions) | (raw.HasFlag(InputBits.LightKick) ? 16 : 0) | (raw.HasFlag(InputBits.LightPunch) ? 128 : 0);
    }

    internal void Compare(BattleState state, IReadOnlyList<BattleEvent> events)
    {
        if (_tick >= _rows.Length)
            throw new InvalidDataException($"Q98 {_case} frame {_tick} native=EOF core={state.Frame}");
        var items = _rows[_tick].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var data = items.Skip(2).Select(w => w.Split('=', 2))
            .ToDictionary(p => p[0], p => p[1].Split('/'), StringComparer.Ordinal);
        static int Parse(string s) => int.Parse(s, CultureInfo.InvariantCulture);
        int I(string k, int n = 0) => Parse(data[k][n]);
        bool B(string k, int n = 0) => bool.Parse(data[k][n]);
        float F(string k, int n) => float.Parse(data[k][n], CultureInfo.InvariantCulture);
        static float Float(uint bits) => BitConverter.UInt32BitsToSingle(bits);

        Check("tick", Parse(items[1]), _tick);
        Check("match", I("match"), state.Frame);
        Check("committed frame", _tick + 1, state.Frame);
        var rng = state.SourceRandom ?? throw new InvalidDataException($"Missing RNG at {_tick}");
        Check("seed", I("seed"), rng.Seed);
        Check("calls", (long)I("calls"), rng.Draws - _draws);
        _draws = rng.Draws;

        for (int i = 0; i < 2; i++)
        {
            int seat = i == 0 ? z : 1 - z;
            var fighter = state.Fighter(seat);
            var host = fighter.SourceActualNeutralHost!;
            var root = host.Root;
            var round = host.OwnedRound!;
            var match = round.Match!;
            var bank = match.Special!;
            var clock = match.Clock;
            string k = i == 0 ? "A" : "D";
            string h = i == 0 ? "a" : "";
            Check(k + " round", I("r"), clock.Number);
            Check(k + " local tick", I("t"), _tick - clock.StartFrame);
            Check(k + " phase", I("round"), clock.Phase);
            Check(k + " intro", I("intro"), clock.Intro);
            Check(k + " play", I("play"), clock.PlayTime);
            Check(k + " input", I("input", i), Buttons(bank.Command.Raw));
            Check(k + " hado_a", i == 1 && B("hado"), bank.Command.Recognized);
            Check(k + " state", I(k), root.State);
            Check(k + " previous", I("prev", i), root.PreviousState);
            Check(k + " time", I(k, 1), root.Time);
            Check(k + " state owner", I("owner" + k), bank.StateOwner);
            Check(k + " AIR", I(k, 2), root.Animation);
            Check(k + " AIR owner", I("owner" + k, 1), bank.AirOwner);
            Check(k + " sprite owner", I("owner" + k, 2), bank.Seat);
            Check(k + " bind X", I("bind" + k, 2), bank.BindX);
            Check(k + " bind Y", I("bind" + k, 3), bank.BindY);
            if (i == 1)
            {
                var actions = match.Sparks.Select(effect => effect.Action);
                if (bank.Attack is {Explod: >= 0}) actions = actions.Concat(new[] {7040, 7045});
                Check(k + " effects", string.Join("/", data["fxanimD"]), string.Join("/", actions));
            }
            // These actions have one finite, non-looping execution in the
            // measured scope. On the collision frame the previous AIR persists.
            if (root.Animation is 1010 or 1012 or 1013 or 5100 or 5120 or 5170)
                Check(k + " AIR cursor", I("clock" + k), root.AirTime);
            Check(k + " control", B(k, 3), round.Control);
            string posture = round.GuardHit?.Reaction.Posture ?? round.Reaction?.Reaction.Posture
                ?? round.Guard?.Posture ?? (bank.Recovery != null ? "L" : match.Normals!.Posture);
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
            Check(k + " in guard distance", i == 0 && B("guarddist", 1), round.InGuardDistance);
            Check(k + " target count", I("bind" + k, 5), bank.Target == -1 ? 0 : 1);
            Check(k + " target seat", I("bind" + k, 5) == 0 ? -1 : 1 - seat, bank.Target);
            Check(k + " bound", B("bind" + k, 1), bank.Bound);
            Check(k + " landing effect", data["fx" + k].Contains("7300") ? 7300 : 0,
                bank.Recovery?.ExplodId ?? 0);
        }

        var owner = state.Fighter(z).SourceActualNeutralHost!.Root;
        var peer = state.Fighter(1 - z).SourceActualNeutralHost!.Root;
        Check("D AI switch", I("var20"), peer.Variables[20]);
        int[] slots = [1, 14, 9, 17];
        for (int n = 0; n < slots.Length; n++)
            Check($"A var({slots[n]})", I("vars", n), owner.Variables[slots[n]]);
        var meter = owner.Owned!;
        var children = data.Where(p => p.Key.Length > 1 && p.Key[0] == 'h' && p.Key.Skip(1).All(char.IsAsciiDigit))
            .Select(p => string.Join("/", p.Value));
        Check("helpers", I("helpers"), meter.HelperId == 0 ? 0 : 1);
        Check("helper role/clock/AIR", string.Join(",", children),
            meter.HelperId == 0 ? "" : $"{meter.HelperId}/{meter.HelperId}/{meter.HelperTime}/8500");
        Check("meter", string.Join("/", data["fxA"].Where(v => v != "" && v != "-1" && v != "7300")),
            string.Join("/", meter.DisplayIds));

        // The sound channel carries no bank or volume in BattleEvent. Keep
        // cue diagnostics separate from the authoritative comparison count.
        var observed = data["snd"].Where(v => v.Length > 0).Select(v => v.Split(':')).ToArray();
        var projected = events.Where(e => e.ActualSound != null).Select(e =>
        {
            var sound = e.ActualSound!.Value;
            return $"{(e.SourceFighterId == z ? "A" : "D")}:{sound.Group}:{sound.Sample}:{sound.Channel}";
        }).ToArray();
        NativeSounds += observed.Length;
        CoreSounds += projected.Length;
        if (!observed.Select(s => $"{s[0]}:{s[2]}:{s[3]}:{s[4]}").SequenceEqual(projected))
        {
            SoundDifferences++;
            FirstSoundDifference ??= $"{_case} {_tick} native={string.Join("/", data["snd"])} core={string.Join("/", projected)}";
        }
        _tick++;
    }

    internal void Done(int frames)
    {
        Check("consumed rows", _rows.Length, _tick);
        Check("complete probe", frames, _tick);
    }
}
