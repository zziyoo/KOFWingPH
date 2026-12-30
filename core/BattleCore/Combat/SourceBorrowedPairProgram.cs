using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceBorrowedPairEntry(uint PeerX,uint PeerY,uint PeerVX,int PeerFacing,
    int PeerState,int PeerAnimation,int PeerTime,int PeerClock,int PeerPause,int PeerMode,
    uint ReceiverX,uint ReceiverY,int ReceiverFacing,int ReceiverAnimation,int ReceiverClock,bool ReceiverAlive,
    uint HitX,int ReceiverShake);

public sealed record SourceBorrowedPeerCursor(int State,int Animation,int Time,int Clock,int Element,
    uint X,uint Y,uint VX,int Facing,int Pause);

public sealed record SourceBorrowedPairCursor(string Identity,SourceBorrowedPeerCursor Peer,
    BorrowedBodyCursor Receiver,int Ticks,int Pushes,uint Overlap);

public sealed class SourceBorrowedPairProgram
{
    private readonly string _identity,_bodyIdentity;
    private readonly SourceBorrowedBody _body;
    private readonly int _origin,_entry,_idle,_modeVar,_mode,_idleAction;
    private readonly Dictionary<int,SourcePushRect> _sizes;
    private readonly Dictionary<(string,int),Track> _tracks;
    private readonly Dictionary<int,JsonElement> _peer;
    private sealed record Track(int[] Durations,SourcePushRect[][] Hurt);
    private static uint B(float x)=>BitConverter.SingleToUInt32Bits(x);
    private static float F(uint x)=>BitConverter.UInt32BitsToSingle(x);
    private static string S(JsonElement x,string k)=>x.GetProperty(k).GetString()!;
    private static int I(JsonElement x,string k)=>x.GetProperty(k).GetInt32();
    private static SourcePushRect Rect(JsonElement x)=>new(x[0].GetInt32(),x[1].GetInt32(),x[2].GetInt32(),x[3].GetInt32());
    private static void Require(bool ok,string message){if(!ok)throw new ArgumentException(message);}
    private SourceBorrowedPairProgram(JsonElement d,string identity,SourceBorrowedBody body)
    {
        _identity=identity;_body=body;_bodyIdentity=S(d,"bodySha256").ToUpperInvariant();
        _origin=I(d,"origin");_entry=I(d,"entry");_idle=I(d,"idle");_modeVar=I(d,"modeVar");_mode=I(d,"mode");_idleAction=I(d,"idleAction");
        _sizes=d.GetProperty("states").EnumerateObject().ToDictionary(x=>int.Parse(x.Name,CultureInfo.InvariantCulture),x=>Rect(x.Value));
        _tracks=d.GetProperty("tracks").EnumerateArray().ToDictionary(x=>(S(x,"owner"),I(x,"action")),x=>
            new Track(x.GetProperty("durations").Deserialize<int[]>()!,x.GetProperty("hurt").EnumerateArray().Select(a=>a.EnumerateArray().Select(Rect).ToArray()).ToArray()));
        _peer=d.GetProperty("peer").EnumerateArray().ToDictionary(x=>I(x,"state"),x=>x.Clone());
        Require(_peer.Count==2&&_peer.ContainsKey(_origin)&&_peer.ContainsKey(_idle)&&_sizes.ContainsKey(_entry)&&
            _tracks.Values.All(t=>t.Durations.Length>0&&t.Durations.Length==t.Hurt.Length&&t.Durations.Take(t.Durations.Length-1).All(n=>n>0)&&t.Durations[^1]!=0&&t.Durations[^1]>=-1),"Invalid paired source program.");
    }

    public static SourceBorrowedPairProgram Parse(byte[] wire,string expectedDigest,byte[] bodyWire)
    {
        Require(Convert.ToHexString(SHA256.HashData(wire)).Equals(expectedDigest,StringComparison.OrdinalIgnoreCase),"Wrong source pair identity.");
        using var doc=JsonDocument.Parse(wire);var d=doc.RootElement;
        Require(S(d,"schema")=="source-borrowed-pair-v1","Wrong source pair schema.");
        return new(d,expectedDigest.ToUpperInvariant(),SourceBorrowedBody.Parse(bodyWire,S(d,"bodySha256")));
    }

    private Track GetTrack(string owner,int animation)=>_tracks.TryGetValue((owner,animation),out var t)?t:throw new ArgumentException("Unproved paired AIR.");
    private static int Element(Track t,int clock)
    {
        for(int i=0;i<t.Durations.Length;i++){if(t.Durations[i]<0||clock<t.Durations[i])return i+1;clock-=t.Durations[i];}
        return 1;
    }
    private int AnimTime(SourceBorrowedPeerCursor a)
    {
        var t=GetTrack("issuer",a.Animation);
        return a.Clock-(t.Durations[^1]<0?-1:t.Durations.Sum());
    }
    private float Eval(JsonElement expr,SourceBorrowedPeerCursor a)
    {
        string k=S(expr,"kind"),v=S(expr,"value");var args=expr.GetProperty("args");
        float A(int n)=>Eval(args[n],a);float Bool(bool x)=>x?1:0;
        float ElemTime(int n)
        {
            var t=GetTrack("issuer",a.Animation);
            Require(n>0&&n<=t.Durations.Length,"Unproved peer element.");
            return a.Clock-t.Durations.Take(n-1).Sum();
        }
        return k switch
        {
            "number"=>float.Parse(v,CultureInfo.InvariantCulture),
            "symbol"=>v switch{"animtime"=>AnimTime(a),"anim"=>a.Animation,"time"=>a.Time,"alive"=>1,_=>throw new ArgumentException("Unsupported peer symbol.")},
            "call"=>v switch{"animelemtime"=>ElemTime((int)A(0)),"var" when A(0)==_modeVar=>_mode,"ifelse"=>A(0)!=0?A(1):A(2),_=>throw new ArgumentException("Unsupported peer call.")},
            "legacy-animelem" when v=="="=>Bool(ElemTime((int)A(0))==A(1)),
            "unary" when v=="!"=>Bool(A(0)==0),
            "interval"=>v switch{"!=[]"=>Bool(A(0)<A(1)||A(0)>A(2)),"=[]"=>Bool(A(0)>=A(1)&&A(0)<=A(2)),_=>throw new ArgumentException("Unsupported interval.")},
            "binary" or "group"=>v switch{"="=>Bool(A(0)==A(1)),"!="=>Bool(A(0)!=A(1)),">="=>Bool(A(0)>=A(1)),"<"=>Bool(A(0)<A(1)),"&&"=>Bool(A(0)!=0&&A(1)!=0),"||"=>Bool(A(0)!=0||A(1)!=0),_=>throw new ArgumentException("Unsupported peer operator.")},
            _=>throw new ArgumentException("Unsupported peer expression.")
        };
    }

    private SourceBorrowedPeerCursor AdvancePeer(SourceBorrowedPeerCursor a)
    {
        if(a.Pause>0)return a with{Pause=a.Pause-1};
        for(int hops=0;hops<4;hops++)
        {
            bool changed=false;
            foreach(var c in _peer[a.State].GetProperty("controllers").EnumerateArray())
            {
                if(Eval(c.GetProperty("condition"),a)==0)continue;
                var values=c.GetProperty("expressions").EnumerateArray().ToDictionary(x=>S(x,"field"),x=>x.GetProperty("ast"));
                float Value(string name)=>Eval(values[name],a);
                string kind=S(c,"kind");
                switch(kind)
                {
                    case "velset":case "velmul":case "veladd":
                        if(values.ContainsKey("y"))Require(Value("y")==0&&kind=="velset","Unproved peer vertical motion.");
                        if(values.ContainsKey("x"))
                        {
                            float value=Value("x");uint bits=B(value);
                            Require(SourceFloat32.Finite(bits),"Nonfinite peer velocity.");
                            a=a with{VX=kind=="velset"?bits:kind=="velmul"?SourceFloat32.Multiply(a.VX,bits):SourceFloat32.Add(a.VX,bits)};
                        }
                        break;
                    case "changeanim":
                        int animation=(int)Value("value");
                        Require(a.State==_idle&&animation==_idleAction,"Unproved neutral animation admission.");
                        a=a with{Animation=animation,Clock=0,Element=1};break;
                    case "changestate":
                        int dst=(int)Value("value");Require(a.State==_origin&&dst==_idle,"Unproved peer transition.");
                        a=a with{State=dst,Time=0};changed=true;break;
                    default:throw new ArgumentException("Unsupported peer controller.");
                }
                if(changed)break;
            }
            if(changed)continue;
            Require(a.State!=_idle||a.VX==0,"Unproved neutral friction.");
            uint x=SourceFloat32.Add(a.X,a.Facing==1?a.VX:SourceFloat32.Negate(a.VX));
            x=B(Math.Clamp(F(x),-160,160));
            var track=GetTrack("issuer",a.Animation);
            int clock=track.Durations[^1]>0&&a.Clock>=track.Durations.Sum()?0:a.Clock;
            return a with{X=x,Clock=clock+1,Time=a.Time+1,Element=Element(track,clock+1)};
        }
        throw new ArgumentException("Peer state transition budget exceeded.");
    }

    public SourceBorrowedPairCursor Enter(SourceBorrowedPairEntry e)
    {
        ArgumentNullException.ThrowIfNull(e);
        Require(e.PeerState==_origin&&e.PeerAnimation==I(_peer[_origin],"animation")&&e.PeerMode==_mode&&
            e.PeerFacing is -1 or 1&&e.ReceiverFacing==-e.PeerFacing&&e.PeerY==0&&e.PeerTime==e.PeerClock&&
            e.PeerTime>=0&&e.PeerTime<=GetTrack("issuer",e.PeerAnimation).Durations.Sum()&&e.PeerPause is >=0 and <=120&&
            SourceFloat32.Finite(e.PeerX)&&SourceFloat32.Finite(e.PeerVX)&&F(e.PeerX)>=-160&&F(e.PeerX)<=160,"Invalid pair contact boundary.");
        var body=_body.Enter(e.ReceiverX,e.ReceiverY,e.ReceiverFacing,e.ReceiverAnimation,e.ReceiverClock,e.ReceiverAlive,e.HitX,e.ReceiverShake);
        Require(body.Identity==_bodyIdentity&&body.State==_entry,"Unproved receiver entry.");
        var peer=new SourceBorrowedPeerCursor(e.PeerState,e.PeerAnimation,e.PeerTime,e.PeerClock,
            Element(GetTrack("issuer",e.PeerAnimation),e.PeerClock),e.PeerX,e.PeerY,e.PeerVX,e.PeerFacing,e.PeerPause);
        Require((F(body.X)-F(peer.X))*peer.Facing>0,"Unproved pair facing.");
        return new(_identity,peer,body,0,0,0);
    }

    private SourceBorrowedPairCursor Advance(SourceBorrowedPairCursor c)
    {
        var peer=AdvancePeer(c.Peer);
        var body=_body.AdvanceAuthenticated(c.Receiver);
        // Explicit SelfState is the host handoff boundary, not the recipient common program.
        if(body.Returned)return c with{Peer=peer,Receiver=body,Ticks=c.Ticks+1,Overlap=0};
        Require((F(body.X)-F(peer.X))*peer.Facing>0,"Unproved crossover or turn.");
        var t=GetTrack("issuer",peer.Animation);
        var u=GetTrack(body.AnimationOwner,body.Animation);
        var push=SourcePushGeometry.Resolve(new(peer.X,peer.Y,peer.Facing,_sizes[peer.State],t.Hurt[peer.Element-1]),
            new(body.X,body.Y,body.Facing,_sizes[body.State],u.Hurt[body.Element-1]),B(-160),B(160));
        return c with{Peer=peer with{X=push.FirstX},Receiver=body with{X=push.SecondX},Ticks=c.Ticks+1,
            Pushes=c.Pushes+(push.Overlap!=0?1:0),Overlap=push.Overlap};
    }

    internal SourceBorrowedPairCursor AdvanceAuthenticated(SourceBorrowedPairCursor cursor)=>Advance(cursor);
    internal SourceBorrowedPeerCursor AdvancePeerAuthenticated(SourceBorrowedPeerCursor cursor)=>AdvancePeer(cursor);
    internal SourcePushActor PeerShape(SourceBorrowedPeerCursor cursor)
    {
        var track=GetTrack("issuer",cursor.Animation);
        return new(cursor.X,cursor.Y,cursor.Facing,_sizes[cursor.State],track.Hurt[cursor.Element-1]);
    }

    public SourceBorrowedPairCursor Step(SourceBorrowedPairEntry trustedEntry,SourceBorrowedPairCursor receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        Require(receipt.Identity==_identity&&!receipt.Receiver.Returned&&receipt.Ticks is >=0 and <600,"Invalid pair cursor.");
        var expected=Enter(trustedEntry);
        for(int i=0;i<receipt.Ticks;i++)
        {
            Require(!expected.Receiver.Returned,"Pair cursor beyond handoff.");
            expected=Advance(expected);
        }
        Require(expected==receipt,"Paired source receipt replay mismatch.");
        return Advance(receipt);
    }
}
