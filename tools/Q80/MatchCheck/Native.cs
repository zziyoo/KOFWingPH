using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.State;

// A trace is consumed only after a step has committed. No observation
// supplies input, damage, reset data, randomness or control to the host.
internal sealed class Native
{
    private readonly string[] _rows;
    private readonly int _seat;
    private readonly Dictionary<int,(int[] Times,int Loop)> _tracks=new();
    private int _tick;
    private readonly int _length;
    private long _draws;
    public int Checks { get; private set; }

    internal Native(string path, int ownedSeat, int length, string products,bool airMode)
    {
        if (ownedSeat is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(ownedSeat));
        _seat = ownedSeat;
        _length = length;
        if(airMode)
        {
            using var src=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(products,"air.json")));
            var track=src.RootElement.GetProperty("air");
            _tracks.Add(600,(track.GetProperty("durations").Deserialize<int[]>()!,0));
        }
        foreach(var file in new[]{"jump","knockout","victory"})
        {
            using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(products,file+".json")));
            foreach(var air in doc.RootElement.GetProperty(file=="victory"?"actions":"animations").EnumerateArray())
            {
                int id=air.GetProperty("action").GetInt32();
                int loop=air.TryGetProperty("loop",out var pos)&&pos.ValueKind==JsonValueKind.Number?pos.GetInt32():0;
                _tracks.Add(id,(air.GetProperty("durations").Deserialize<int[]>()!,loop));
            }
        }
        _rows = File.ReadLines(path).Where(line => line.StartsWith("Q80 ", StringComparison.Ordinal)).ToArray();
    }

    private void Check<T>(string field, T native, T core)
    {
        if (!EqualityComparer<T>.Default.Equals(native, core))
            throw new InvalidDataException(FormattableString.Invariant(
                $"Q80 seat {_seat} frame {_tick} {field} native={native} core={core}"));
        Checks++;
    }

    private int Element(int animation,int ticks)
    {
        var (times,loop)=_tracks[animation];
        int index=0;
        while(times[index]>0&&ticks>=times[index])
        {
            ticks-=times[index++];
            if(index==times.Length)index=loop;
        }
        return index+1;
    }

    internal void Compare(BattleState state)
    {
        if (_tick >= _rows.Length)
            throw new InvalidDataException($"Q80 seat {_seat} frame {_tick} native=EOF core={state.Frame}");
        string[] words = _rows[_tick].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var data = words.Skip(2).Select(w => w.Split('=', 2))
            .ToDictionary(pair => pair[0], pair => pair[1].Split('/'), StringComparer.Ordinal);
        static int Parse(string v) => int.Parse(v, CultureInfo.InvariantCulture);
        int I(string key, int n = 0) => Parse(data[key][n]);
        bool B(string key, int n = 0) => bool.Parse(data[key][n]);
        float F(string key, int n) => float.Parse(data[key][n], CultureInfo.InvariantCulture);
        static float Float(uint bits) => BitConverter.UInt32BitsToSingle(bits);

        Check("trace tick", Parse(words[1]), _tick);
        Check("match tick", I("match"), state.Frame);
        Check("committed frame", _tick + 1, state.Frame);
        var rng = state.SourceRandom ?? throw new InvalidDataException($"Missing random state at {_tick}");
        Check("seed", I("seed"), rng.Seed);
        Check("draws this tick", (long)I("calls"), rng.Draws - _draws);
        _draws = rng.Draws;

        var own = state.Fighter(_seat).SourceActualNeutralHost!;
        var peer = state.Fighter(1 - _seat).SourceActualNeutralHost!;
        var match = own.OwnedRound!.Match!;
        var clock = match.Clock;
        Check("round number", I("r"), clock.Number);
        Check("round tick", I("t"), _tick - clock.StartFrame);
        Check("phase", I("round"), clock.Phase);
        Check("intro", I("intro"), clock.Intro);
        Check("play", I("play"), clock.PlayTime);
        Check("slow", I("speed"), clock.SlowTime);
        Check("fade", I("fade"), clock.FadeTime);
        Check("win wait", I("wait"), clock.WinWait);
        Check("win pose", I("wait", 1), clock.WinPose);
        Check("round not over", B("notover"), clock.RoundNotOver);
        Check("A wins", I("wins"), clock.Wins);
        Check("D wins", I("wins", 1), 0);
        Check("winner team", I("winner"), clock.Phase >= 3 ? _seat : -1);
        Check("finish type", I("finish"), clock.Phase >= 3 ? 1 : 0);
        Check("round over", B("over"), clock.Over);
        Check("match won", B("over", 1), clock.Wins >= 2);

        var ko = peer.OwnedRound!.Match!.Knockout;
        for (int i = 0; i < 2; i++)
        {
            var actor = state.Fighter(i == 0 ? _seat : 1 - _seat);
            var host = i == 0 ? own : peer;
            var root = host.Root;
            var round = host.OwnedRound!;
            var key = i == 0 ? "A" : "D";
            var fall = i == 0 ? null : ko;
            var jump = round.Match!.Jump;
            int posture = (jump?.Posture ?? fall?.Posture ?? "S") switch
            {
                "S" => 1, "C" => 2, "A" => 4, "L" => 8,
                _ => throw new InvalidDataException($"Unknown posture at {_tick}")
            };
            int input = (host.LastDirection * root.Facing) switch { -1 => 4, 1 => 8, _ => 0 };
            if (jump is { Released: false }) input |= 1;
            if (host.Punch!.Held) input |= 128;
            Check(key + " input", I("input", i), input);
            Check(key + " state", I(key), root.State);
            Check(key + " previous", I("prev", i), root.PreviousState);
            Check(key + " time", I(key, 1), root.Time);
            Check(key + " AIR", I(key, 2), root.Animation);
            if(jump!=null||fall?.ActiveTicks>0||root.State is 181 or 182)
            {
                Check(key + " current element", I(key,10), Element(root.Animation,root.AirTime));
                Check(key + " draw element", I(key,11), Element(root.Animation,root.AirTime-1));
            }
            Check(key + " control", B(key, 3), round.Control);
            Check(key + " posture", I(key, 4), posture);
            Check(key + " X", F(key, 5), Float(root.PositionX));
            Check(key + " VX", F(key, 6), Float(root.VelocityX));
            Check(key + " Y", F(key, 7), Float(jump?.PositionY ?? fall?.PositionY ?? 0));
            Check(key + " VY", F(key, 8), Float(jump?.VelocityY ?? fall?.VelocityY ?? 0));
            Check(key + " facing", I(key, 9), root.Facing);
            Check(key + " life", I("life", i), actor.Health);
            Check(key + " power", I("pow", i), root.Power);
            Check(key + " pause", I("pause", i), actor.HitstopRemainingFrames);
        }
        var reaction = peer.OwnedRound.Reaction;
        Check("D shake", I("shake"), ko?.Shake ?? peer.OwnedRound.GuardHit?.Shake ?? reaction?.Shake ?? 0);
        Check("D hit", I("hit"), ko?.Hit ?? peer.OwnedRound.GuardHit?.Hit ?? reaction?.Hit ?? -1);
        if (ko != null) Check("D lethal age", I("ghv", 6), ko.ActiveTicks);

        if (data.ContainsKey("ashake"))
        {
            Check("A shake", I("ashake"), own.OwnedRound.GuardHit?.Shake ?? own.OwnedRound.Reaction?.Shake ?? 0);
            Check("A hit", I("ahit"), own.OwnedRound.GuardHit?.Hit ?? own.OwnedRound.Reaction?.Hit ?? -1);
        }
        if (data.ContainsKey("jump"))
        {
            Check("A var(3)", I("jump"), own.Root.Variables[3]);
            Check("A var(4)", I("jump",1), own.Root.Variables[4]);
            Check("A sysvar(1)", I("jump",2), match.Jump?.SysVar1 ?? 0);
        }
        if(own.Root.State==600)
        {
            var air=match.Jump!.Air!;
            Check("air id",I("hitdef"),air.HitId);
            Check("air attribute",I("hitdef",1),air.Attribute);
            Check("air atktmp",I("hitdef",2),air.HitDefActive||air.Consumed?1:0);
            Check("air ClsnCheck",I("hitdef",3),air.P2ClsnCheck);
            Check("air raw damage",I("hitdef",4),air.RawDamage);
            Check("air guard damage",I("hitdef",5),0);
            Check("air Clsn1",I("activebox"),air.HasClsn1?1:0);
            Check("air target hurt",I("activebox",1)>0,true);
            Check("air guard distance",F("guarddist",0),(float)air.GuardDistance);
            Check("air threat",B("guarddist",1),peer.OwnedRound.InGuardDistance);
        }
        int[] slots = [1, 14, 9, 17];
        for (int n = 0; n < slots.Length; n++)
            Check($"A var({slots[n]})", I("vars", n), own.Root.Variables[slots[n]]);

        // The engine assigns transient entity numbers. Compare role, state
        // and lifetime independently of those numbers or traversal order.
        var meter = own.Root.Owned!;
        var helpers = data.Where(p => p.Key.Length > 1 && p.Key[0] == 'h' && p.Key.Skip(1).All(char.IsAsciiDigit))
            .ToDictionary(p => Parse(p.Value[0]), p => p.Value);
        int count = (meter.HelperId == 0 ? 0 : 1) + (match.FlashTime < 0 ? 0 : 1);
        Check("helper count", I("helpers"), count);
        Check("helper records", helpers.Count, count);
        void Child(int role, int age, int air)
        {
            string observed = helpers.TryGetValue(role, out var child) ? string.Join("/", child) : "missing";
            Check($"helper {role}", observed, $"{role}/{role}/{age}/{air}");
        }
        if (meter.HelperId != 0) Child(meter.HelperId, meter.HelperTime, 8500);
        if (match.FlashTime >= 0) Child(12000, match.FlashTime, 9999);

        // -1 is an anonymous impact spark. The owned bank retains only
        // the distinct named meter objects, in controller creation order.
        string Named(string key) => string.Join("/", data[key].Where(v => v != "" && v != "-1"));
        if(match.Jump?.Connected==true)
            Check("aerial impact lifetime",data["fxA"].Count(v=>v=="-1"),match.Sparks.Count);
        Check("A named Explods", Named("fxA"), string.Join("/", meter.DisplayIds));
        Check("D named Explods", Named("fxD"), "");
        _tick++;
    }

    internal void Done()
    {
        Check("consumed rows", _rows.Length, _tick);
        Check("two full rounds", _length, _tick);
        Console.WriteLine($"Q80 seat {_seat} compared {_tick} frames, {Checks} checks, {_draws} draws");
    }
}
