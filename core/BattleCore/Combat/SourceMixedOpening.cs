using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Positive bodies after the caller's ordered global pass. Both previous
/// state and AIR clock are carried by the snapshot. No hidden playback cursor.
/// </summary>
internal sealed class SourceMixedOpening
{
    private readonly JsonElement _entry, _selection;
    private readonly string _enemy;
    private readonly Dictionary<int, (JsonElement Body, int[] Starts)> _bodies = new();

    internal const string PublicDigest="8A545CC535180339EE23C97F780EAC81E27EABCA35BDADDC8EBA080B8A91026D";
    private readonly Dictionary<(int,int),JsonElement> _contactCues=new();
    private readonly bool _delayed;
    private readonly int _overlayDuration, _meterDuration;
    internal int NoBarSite { get; }
    internal SourceMixedOpening(JsonElement document, bool delayed=false)
    {
        if (!Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(document.GetRawText()))).Equals(
                delayed?PublicDigest:"84725b1b0db4f2640463ce2eac6ed790f3e481b9597acd03a7e7ed9227ff4974", StringComparison.OrdinalIgnoreCase)
            || document.GetProperty("p4Present").GetBoolean() || Int(document,"palNo") != 1
            || Int(document,"roundNo") != 1 || Int(document,"roundsExisted") != 0)
            throw new ArgumentException("Unverified single first-round opening.");
        _delayed=delayed;
        if (delayed)
        {
            foreach(var cue in document.GetProperty("contacts").EnumerateArray())
                _contactCues.Add((Int(cue,"state"),Int(cue,"line")),cue.Clone());
            NoBarSite=Int(document,"noBarSite");
            _overlayDuration=document.GetProperty("overlay").EnumerateArray().Sum(x=>x.GetInt32());
            _meterDuration=document.GetProperty("meter").EnumerateArray().Sum(x=>x.GetInt32());
        }
        _enemy = document.GetProperty("host").GetProperty("name").GetString()!;
        _entry = document.GetProperty("entry").GetProperty("controllers").Clone();
        _selection = document.GetProperty("peerSwitch").Clone();
        foreach (var body in document.GetProperty("bodies").EnumerateArray())
        {
            var starts = new List<int> { 0 };
            foreach (var duration in body.GetProperty("durations").EnumerateArray())
                starts.Add(checked(starts[^1] + duration.GetInt32()));
            _bodies.Add(Int(body,"state"), (body.Clone(), starts.ToArray()));
        }
    }

    internal int Duration(int state) => _bodies[state].Starts[^1];

    internal SourceActualRequest ContactSound(SourceActualContactBoundary contact, int state)
    {
        if(!_contactCues.TryGetValue((state,contact.SourceSite),out var cue))
            throw new ArgumentException("Unlinked contact cue.");
        return new(contact.Attacker,state,contact.SourceSite,"sound",
            Int(cue,"group"),Int(cue,"sample"),Int(cue,"channel"));
    }

    internal SourcePublicRound Commit(SourcePublicRound prior,int countdown,bool hidden,int seat,
        List<SourceActualRequest> requests)
    {
        bool intro=false;
        int age=prior.OverlayAge>0 && prior.OverlayAge<_overlayDuration?prior.OverlayAge+1:0;
        int meters=0;
        foreach(var r in requests)
        {
            if(r.Seat!=seat || r.Aux is not {} cue)continue;
            if(cue.Kind=="intro")intro=cue.A==1;
            if(cue.Kind=="intro-explod")
            {
                if(age!=0 || cue.B!=-1 || cue.D!=1)throw new ArgumentException("Invalid entry effect.");
                age=1;
            }
            if(cue.Kind=="explod")meters++;
        }
        if(meters!=1)throw new ArgumentException("Missing or duplicated global display.");
        return new(countdown,intro,hidden,age,Math.Min(_meterDuration,prior.MeterCount+meters));
    }

    private static int Int(JsonElement row, string key) => row.GetProperty(key).GetInt32();

    // bytecode.go 1894-1907 and 3082-3103. Missing P4 is undefined,
    // never an empty string or a second reference to P2. Inputs are ASCII.
    private static bool Equal(string? actual, string expected) =>
        actual != null && actual.Equals(expected, StringComparison.OrdinalIgnoreCase);

    private bool Matches(JsonElement test, int time, int[] starts) => test.GetProperty("test").GetString() switch
    {
        "always" => true,
        "time" => time == Int(test,"value"),
        "animtime" => time - starts[^1] == Int(test,"value"),
        "animelem" => time == starts[Int(test,"value") - 1],
        "names" => Equal(_enemy, test.GetProperty("p2").GetString()!) |
                   Equal(null, test.GetProperty("p4").GetString()!),
        _ => throw new ArgumentException("Unproved rival or intro clock.")
    };

    internal SourceActualNeutralFrame Step(SourceActualNeutralFrame f, int seat, bool peer,
        List<SourceActualRequest> requests)
    {
        if (seat is not (0 or 1) || f.Time < 0 || f.Variables.Count != 60 ||
            f.Facing is not (-1 or 1) || f.Hit != null || f.Attack != null || f.ContactFreeze != 0 ||
            (_delayed ? !peer || f.State!=5900 && !_bodies.ContainsKey(f.State) :
                peer ? f.State is not (5900 or 192) : f.State != 193))
            throw new ArgumentException("Unverified mixed opening root.");

        void Aux(int line, string kind, int a, int b=0, int c=0, int d=0) =>
            requests.Add(new(seat, f.State, line, "aux") { Aux = new(kind,line,a,b,c,d) });

        if (f.State == 5900)
        {
            if (f.Time != 0) throw new ArgumentException("Late first-round entry.");
            foreach (var c in _entry.EnumerateArray())
            {
                int line = Int(c,"line");
                switch (c.GetProperty("kind").GetString())
                {
                    case "varrangeset":
                        // This route has no float writes or reads. The float
                        // bank remains identically zero through both resets.
                        int bank = Int(c,"bank");
                        if (bank == 0) f = f with { Variables = Array.AsReadOnly(new int[60]) };
                        Aux(line,"varrangeset",bank);
                        break;
                    case "remappal":
                        var src = c.GetProperty("source");
                        var dst = c.GetProperty("dest");
                        Aux(line,"remappal",src[0].GetInt32(),src[1].GetInt32(),dst[0].GetInt32(),dst[1].GetInt32());
                        break;
                    case "changestate":
                        f = f with { PreviousState=f.State, State=Int(c,"target"), Time=0 };
                        break;
                    default: throw new ArgumentException("Unlinked public entry.");
                }
            }
        }

        // State 190 can transfer again before a single AIR tick elapses.
        for (int pass=0; pass<2; pass++)
        {
            var (body, starts) = _bodies[f.State];
            int anim = Int(body,"animation");
            if (f.Time == 0) f = f with { Animation=anim, AirTime=0, VelocityX=0 };
            if (f.Animation != anim || f.AirTime != f.Time || f.Time > starts[^1] || f.VelocityX != 0)
                throw new ArgumentException("Unverified intro clock.");
            int time = f.AirTime;
            bool Test(JsonElement test) => Matches(test,time,starts);
            bool changed = false;
            foreach (var site in body.GetProperty("controllers").EnumerateArray())
            {
                if (!site.GetProperty("all").EnumerateArray().All(Test)) continue;
                int index=0;
                bool hit=false;
                foreach (var group in site.GetProperty("groups").EnumerateArray())
                {
                    index++;
                    if (group.EnumerateArray().All(Test)) { hit=true; break; }
                }
                if (!hit) continue;
                var effect = site.GetProperty("effect");
                int line = Int(site,"line");
                switch (site.GetProperty("kind").GetString())
                {
                    case "assertspecial":
                        Aux(line,"intro",effect.GetProperty("intro").GetBoolean()?1:0,
                            effect.GetProperty("hideBar").GetBoolean()?1:0);
                        break;
                    case "explod" when _delayed:
                        Aux(line,"intro-explod",Int(effect,"animation"),Int(effect,"bind"),
                            Int(effect,"priority"),effect.GetProperty("ownPal").GetBoolean()?1:0);
                        break;
                    case "playsnd":
                        requests.Add(new(seat,f.State,line,"sound",Int(effect,"group"),Int(effect,"sample"),Int(effect,"channel")));
                        if (effect.TryGetProperty("volume",out var volume))
                        {
                            // sound.go:1468, bytecode.go:5660. Preserve both
                            // the raw field and pre-mixer PlaySnd parameter.
                            int raw = volume.GetInt32();
                            Aux(line,"sound-volume",raw,100 + raw * 25 / 128);
                        }
                        break;
                    case "changestate":
                        int target = Int(effect,"target");
                        if (f.State==190 ? (line!=Int(_selection,"line") || index!=Int(_selection,"group") ||
                            target!=Int(_selection,"target")) : target!=0)
                            throw new ArgumentException("Unproved mixed transfer.");
                        f = f with { PreviousState=f.State, State=target, Time=0 };
                        // The caller executes the real state 0 at this same
                        // tick, with the old animation still available.
                        if (target==0) return f;
                        changed=true;
                        break;
                    default: throw new ArgumentException("Unknown mixed intro effect.");
                }
                if (changed) break;
            }
            if (changed) continue;
            if (f.State==190 && !_delayed || time>=starts[^1]) throw new ArgumentException("Missing intro transfer.");
            return f with { Time=time+1, AirTime=time+1 };
        }
        throw new ArgumentException("Unproved intro cycle.");
    }
}
