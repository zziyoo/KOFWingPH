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
    internal const string PairDigest="74B6FCBD1A4A9AE50E5BB046709A43416BE7303E4CBAFAC6A581240FC6554963";
    internal const string FirstRoot="54E3FE508B7F995EEC1CD782AE499BEB63F19CA7091AFB603030E69EA7E0991B";
    internal const string SecondRoot="3CDE6F245A271BE519F34C405A2DFB181C6951D7D2832F06C8E52589B9C4CF3F";
    internal SourcePublicBirth? Birth {get;}
    internal int Palette => Birth?.Slot??1;
    private readonly int _resetLine,_resetSlot;
    private readonly int _spark, _sparkDuration, _sparkX, _sparkY;
    private readonly HashSet<(int,int)> _absent=new();

    internal SourceMixedOpening(JsonElement document, bool delayed=false, string? opponent=null,
        int slot=1, string? owner=null, JsonElement? normalCue=null)
    {
        bool paired=owner!=null;
        if(paired)
        {
            if(!delayed || owner is not (FirstRoot or SecondRoot) || string.IsNullOrEmpty(opponent))
                throw new ArgumentException("Unverified public opponents.");
            var options=document.GetProperty("palettes");
            if(slot<1 || slot>options.GetArrayLength() || Int(options[slot-1],"slot")!=slot)
                throw new ArgumentException("Unproved public palette.");
            if(document.TryGetProperty("preResetWrite",out var transient))
            {
                _resetLine=Int(transient,"line");
                _resetSlot=Int(transient,"slot");
            }
            if(document.TryGetProperty("missingSounds",out var absent))
                foreach(var cue in absent.EnumerateArray()) _absent.Add((cue[0].GetInt32(),cue[1].GetInt32()));
            var spark=document.GetProperty("spark");
            _spark=Int(spark,"animation");
            _sparkDuration=spark.GetProperty("durations").EnumerateArray().Sum(t=>t.GetInt32());
            Birth=new(slot,options[slot-1].GetProperty("rgbaSha256").GetString()!,_sparkDuration);
            _sparkX=Int(spark,"x");
            _sparkY=Int(spark,"y");
        }
        if (!Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(document.GetRawText()))).Equals(
                owner??(delayed?PublicDigest:"84725b1b0db4f2640463ce2eac6ed790f3e481b9597acd03a7e7ed9227ff4974"), StringComparison.OrdinalIgnoreCase)
            || document.GetProperty("p4Present").GetBoolean() || !paired && Int(document,"palNo") != 1
            || Int(document,"roundNo") != 1 || Int(document,"roundsExisted") != 0)
            throw new ArgumentException("Unverified single first-round opening.");
        _delayed=delayed;
        if (delayed)
        {
            foreach(var cue in document.GetProperty("contacts").EnumerateArray())
                _contactCues.Add((Int(cue,"state"),Int(cue,"line")),cue.Clone());
            if(normalCue is {} contact)
            {
                _contactCues.Add((Int(contact,"state"),Int(contact,"line")),contact.Clone());
                _sparkX=Int(contact,"x");
                _sparkY=Int(contact,"y");
            }
            NoBarSite=Int(document,"noBarSite");
            _overlayDuration=document.GetProperty("overlay").EnumerateArray().Sum(x=>x.GetInt32());
            _meterDuration=document.GetProperty("meter").EnumerateArray().Sum(x=>x.GetInt32());
        }
        _enemy = opponent??document.GetProperty("host").GetProperty("name").GetString()!;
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

    internal bool PreResetWrite(int line,int slot)=>_resetLine!=0 && line==_resetLine && slot==_resetSlot;

    internal bool MissingSound(int group,int sample)=>_absent.Contains((group,sample));

    internal SourceActualRequest ContactSpark(SourceActualContactBoundary c,int state) =>
        new(c.Attacker,state,c.SourceSite,"aux")
            {Aux=new("hit-spark",c.SourceSite,_spark,_sparkX,_sparkY,_sparkDuration)};

    internal SourcePublicRound AdvanceDisplay(SourcePublicRound before,int seat,IReadOnlyList<SourceActualRequest> requests)
    {
        int duration=before.BlockSparkDuration;
        int previous=before.PriorSparkAge>0 && before.PriorSparkAge<_sparkDuration?before.PriorSparkAge+1:0;
        int age=before.SparkAge>0 && before.SparkAge<(duration>0?duration:_sparkDuration)?before.SparkAge+1:0;
        if(age==0)duration=0;
        int meters=0;
        foreach(var r in requests)
        {
            if(r.Seat!=seat || r.Aux is not {} cue)continue;
            if(cue.Kind=="guard-spark" || cue.Kind=="launch-spark" && before.Cast?.Chain?.Sequence?.Launch!=null)
            {
                if(age!=0 || !before.Cast!.AfterRise)throw new ArgumentException("Unexpected block spark.");
                duration=cue.D;
                age=1;
            }
            if(cue.Kind=="hit-spark")
            {
                if(cue.A!=_spark || age!=0 && (before.Cast?.Chain?.Sequence is not
                    {CanInterruptReaction:true,Wall:not null,Last.RecoveringFrom:not null} ||
                    duration!=0 || previous!=0 || age!=_sparkDuration))
                    throw new ArgumentException("Competing spark.");
                previous=age;
                age=1;
            }
            if(cue.Kind=="explod")meters++;
        }
        if(before.Cast is {AfterRise:false} cast && _meterDuration==2)
        {
            bool pause=cast.Buffer==~1;
            if(meters!=(pause?0:1))throw new ArgumentException("Unproved paused meter.");
            return before with{MeterCount=(cast.Pause==1 && cast.Buffer==1?0:1)+meters};
        }
        if(meters!=(_meterDuration>0?1:0)) throw new ArgumentException("Lost public display.");
        return before with{SparkAge=age,PriorSparkAge=previous,BlockSparkDuration=duration,MeterCount=Math.Min(_meterDuration,before.MeterCount+meters)};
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
        if(meters!=(_meterDuration>0?1:0))throw new ArgumentException("Missing or duplicated global display.");
        return new(countdown,intro,hidden,age,Math.Min(_meterDuration,prior.MeterCount+meters)){Birth=Birth,Cast=prior.Cast};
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
                        Aux(line,"remappal",src[0].GetInt32(),src[1].GetInt32(),dst[0].GetInt32(),Birth!=null?Palette:dst[1].GetInt32());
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
