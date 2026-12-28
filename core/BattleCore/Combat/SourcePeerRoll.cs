using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Optional positive body for a human ground roll. The caller owns the
/// command pass and state transfer, the two world positions, turn checks,
/// hit permission and the one post-body movement phase. No hidden clock.
/// </summary>
internal sealed class SourcePeerRoll
{
    internal const string Digest = "977BC78C43C462AF07D9B1089DE077A82E796C4D21E1DF0EB7CA69AEF451E1E0";
    private readonly JsonElement _controllers;
    private readonly int[] _roll, _ownTurn, _peerTurn;
    private readonly uint _friction;
    internal int Duration { get; }
    internal int OwnTurnDuration { get; }
    internal int PeerTurnDuration { get; }
    internal int State { get; }
    internal int EntryLine { get; }
    internal string OwnArchive { get; }
    internal string PeerArchive { get; }

    internal SourcePeerRoll(byte[] wire)
    {
        if (wire==null || Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unknown peer roll source.");
        using var doc=JsonDocument.Parse(wire);
        var root=doc.RootElement;
        var peer=root.GetProperty("peer");
        var own=root.GetProperty("own");
        var entry=peer.GetProperty("entry");
        var body=peer.GetProperty("body");
        var header=body.GetProperty("header");
        OwnArchive=own.GetProperty("identity").GetProperty("archiveSha256").GetString()!;
        PeerArchive=peer.GetProperty("identity").GetProperty("archiveSha256").GetString()!;
        State=Int(body,"state");
        EntryLine=Int(entry,"line");
        _friction=peer.GetProperty("friction").GetUInt32();
        _controllers=body.GetProperty("controllers").Clone();
        _roll=Times(body.GetProperty("air"),State);
        _ownTurn=Times(own.GetProperty("turn"),5);
        _peerTurn=Times(peer.GetProperty("turn"),5);
        Duration=_roll.Sum();
        OwnTurnDuration=_ownTurn.Sum();
        PeerTurnDuration=_peerTurn.Sum();
        if (Int(entry,"target")!=State || header.GetProperty("ctrl").GetString()!="0" ||
            header.GetProperty("velset").GetString()!="0" || header.GetProperty("physics").GetString()!="S" ||
            _controllers.GetArrayLength()!=7)
            throw new ArgumentException("Unverified roll header or command transfer.");
    }

    private static int Int(JsonElement obj,string key)=>obj.GetProperty(key).GetInt32();
    private static int[] Times(JsonElement air,int expected)
    {
        var durations=air.GetProperty("durations").Deserialize<int[]>()!;
        if (Int(air,"action")!=expected || durations.Length==0 || durations.Any(d=>d<=0) ||
            durations.Length!=air.GetProperty("frames").GetArrayLength())
            throw new ArgumentException("Unproved roll AIR.");
        return durations;
    }

    // The controller clock is zero-based. The draw element is the one
    // just committed, so a duration boundary still draws the prior element.
    internal int AnimTime(int tick)=>tick>=0 && tick<=Duration ? tick-Duration :
        throw new ArgumentException("Invalid roll clock.");

    private static int Element(int[] times,int committed)
    {
        if (committed>0)
            for (int i=0;i<times.Length;i++)
                if ((committed-=times[i])<=0) return i+1;
        throw new ArgumentException("Invalid committed roll or turn AIR clock.");
    }

    internal int DrawElement(int tick)=>Element(_roll,tick);
    internal int TurnElement(bool foreign,int tick)=>Element(foreign?_peerTurn:_ownTurn,tick);

    private int ElementTime(int tick,int element)
    {
        if (element<1 || element>_roll.Length) throw new ArgumentException("Unowned roll element.");
        return tick-_roll.Take(element-1).Sum();
    }

    private int Eval(JsonElement node,int tick)
    {
        string token=node.GetProperty("value").GetString()!;
        var args=node.GetProperty("args");
        int A(int i)=>Eval(args[i],tick);
        int Compare(int left,int right)=>token switch
        {
            "="=>left==right?1:0, "<"=>left<right?1:0, ">="=>left>=right?1:0,
            _=>throw new ArgumentException("Unsupported roll comparison.")
        };
        return node.GetProperty("kind").GetString() switch
        {
            "number"=>int.Parse(token,CultureInfo.InvariantCulture),
            "symbol" when token=="time"=>tick,
            "symbol" when token=="animtime"=>AnimTime(tick),
            "legacy-animelem"=>Compare(ElementTime(tick,A(0)),A(1)),
            "binary" when token=="&&"=>A(0)!=0 && A(1)!=0 ? 1 : 0,
            "binary"=>Compare(A(0),A(1)),
            _=>throw new ArgumentException("Unsupported roll guard.")
        };
    }

    // char.go:10127-10133, unit origin scale. Use the incoming velocity
    // for displacement before applying this standing cutoff.
    internal float AfterFriction(float velocity)
    {
        uint value=SourceFloat32.Multiply(BitConverter.SingleToUInt32Bits(velocity),_friction);
        return SourceFloat32.Compare(value&0x7fffffffu,0x3f800000u)<0 ? 0f : BitConverter.UInt32BitsToSingle(value);
    }

    internal (float PosAddX,float Velocity,bool NoPush,bool Return) Step(int tick,int seat,
        List<SourceActualRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        if (seat is not (0 or 1)) throw new ArgumentException("Invalid roll participant.");
        _=AnimTime(tick);
        // VelSet in the header starts at zero. The proved VelAdd falls
        // below the cutoff on its own tick. Reject a nonzero carried speed.
        uint add=0, velocity=0;
        bool noPush=false;
        foreach (var c in _controllers.EnumerateArray())
        {
            if (Eval(c.GetProperty("guard"),tick)==0) continue;
            var e=c.GetProperty("effect");
            int line=Int(c,"line");
            void Aux(string name,int a,int b=0,int d=0,int w=0) =>
                requests.Add(new(seat,State,line,"aux") {Aux=new(name,line,a,b,d,w)});
            switch (c.GetProperty("kind").GetString())
            {
                case "playsnd":
                    requests.Add(new(seat,State,line,"sound",Int(e,"group"),Int(e,"sample"),Int(e,"channel")));
                    break;
                case "nothitby":
                    Aux("nothitby",Int(e,"time"),Int(e,"mask"),Int(e,"slot"));
                    break;
                case "afterimage":
                    Aux("afterimage",Int(e,"time"),Int(e,"length"),Int(e,"framegap"),Int(e,"timegap"));
                    if (e.GetProperty("trans").GetString()!="none")
                        throw new ArgumentException("Unlinked roll afterimage blend.");
                    var alpha=e.GetProperty("alpha");
                    Aux("afterimage-trans-none",alpha[0].GetInt32(),alpha[1].GetInt32());
                    foreach (string key in new[]{"palmul","palcontrast","palbright","paladd"})
                    {
                        var rgb=e.GetProperty(key);
                        Aux("afterimage-"+key,rgb[0].GetInt32(),rgb[1].GetInt32(),rgb[2].GetInt32());
                    }
                    break;
                case "playerpush":
                    noPush=Int(e,"value")==0;
                    Aux("playerpush",Int(e,"value"));
                    break;
                case "posadd":
                    add=SourceFloat32.Add(add,e.GetProperty("x").GetUInt32());
                    break;
                case "veladd":
                    velocity=SourceFloat32.Add(velocity,e.GetProperty("x").GetUInt32());
                    break;
                case "changestate":
                    if (tick!=Duration || Int(e,"target")!=0 || !e.GetProperty("control").GetBoolean() ||
                        add!=0 || velocity!=0 || noPush)
                        throw new ArgumentException("Unproved roll exit.");
                    return (0f,0f,false,true);
                default: throw new ArgumentException("Unlinked roll controller.");
            }
        }
        float speed=BitConverter.UInt32BitsToSingle(velocity);
        if (tick==Duration || AfterFriction(speed)!=0f)
            throw new ArgumentException("Roll exit or carried velocity drift.");
        return (BitConverter.UInt32BitsToSingle(add),speed,noPush,false);
    }
}
