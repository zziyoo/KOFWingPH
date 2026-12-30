using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceBorrowedContactCandidate(string Issuer,string Receiver,int Origin,int Animation,int PreClock,int CollisionElement,int HitId,
    uint PeerX,uint PeerY,int PeerFacing,int PeerMode,int ReceiverState,int ReceiverAnimation,int ReceiverElement,int ReceiverPosture,
    uint ReceiverX,uint ReceiverY,int ReceiverFacing,bool ReceiverAlive,bool Eligible,bool Guarded,bool Contacted,bool Reversed,int AttackVar12,int MaxVar,int PauseHelper);

public sealed class SourceBorrowedContactGate
{
    private sealed record ReceiverTrack(int Posture,SourcePushRect[][] Hurt);
    private readonly string _archive;
    private readonly int _origin,_entry,_attackAnimation,_hitId,_begin,_end,_peerPause,_receiverPause,_mode;
    private readonly uint _peerVX,_hitX;
    private readonly int[] _durations;
    private readonly SourcePushRect[][] _attack;
    private readonly Dictionary<(int,int),ReceiverTrack> _receivers;
    private static uint B(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static float F(uint f)=>BitConverter.UInt32BitsToSingle(f);
    private static int I(JsonElement x,string k)=>x.GetProperty(k).GetInt32();
    private static string S(JsonElement x,string k)=>x.GetProperty(k).GetString()!;
    private static void Need(bool ok,string msg){if(!ok)throw new ArgumentException(msg);}
    private static SourcePushRect[][] Boxes(JsonElement x)=>x.EnumerateArray().Select(a=>a.EnumerateArray().Select(r=>
        new SourcePushRect(r[0].GetInt32(),r[1].GetInt32(),r[2].GetInt32(),r[3].GetInt32())).ToArray()).ToArray();
    private SourceBorrowedContactGate(JsonElement d,int mode)
    {
        _mode=mode;_archive=S(d,"archive");_origin=I(d,"origin");_entry=I(d,"entry");_hitId=I(d,"hitId");
        _attackAnimation=I(d,"attackAnimation");_begin=I(d,"begin");_end=I(d,"end");
        _peerPause=I(d,"peerPause");_receiverPause=I(d,"receiverPause");
        _peerVX=B(d.GetProperty("peerVX").GetSingle());_hitX=B(d.GetProperty("hitX").GetSingle());
        _durations=d.GetProperty("durations").Deserialize<int[]>()!;_attack=Boxes(d.GetProperty("attack"));
        _receivers=d.GetProperty("receivers").EnumerateArray().ToDictionary(x=>(I(x,"state"),I(x,"animation")),x=>new ReceiverTrack(I(x,"posture"),Boxes(x.GetProperty("hurt"))));
        Need(_entry>=0&&_begin>=0&&_end>_begin&&_end<=_durations.Sum()&&_durations.Length==_attack.Length&&_durations.All(t=>t>0)&&
            _peerPause is >=0 and <=120&&_receiverPause is >=0 and <=120&&SourceFloat32.Finite(_peerVX)&&SourceFloat32.Finite(_hitX),"Unproved contact gate.");
    }
    public static SourceBorrowedContactGate Parse(byte[] wire,string expectedDigest,byte[] pairWire,byte[] contactWire)
    {
        Need(Convert.ToHexString(SHA256.HashData(wire)).Equals(expectedDigest,StringComparison.OrdinalIgnoreCase),"Wrong gate source identity.");
        using var doc=JsonDocument.Parse(wire);var d=doc.RootElement;
        Need(S(d,"schema")=="source-borrow-contact-gate-v1"&&Convert.ToHexString(SHA256.HashData(pairWire)).Equals(S(d,"pairSha256"),StringComparison.OrdinalIgnoreCase)&&
            Convert.ToHexString(SHA256.HashData(contactWire)).Equals(S(d,"contactSha256"),StringComparison.OrdinalIgnoreCase),"Unlinked contact gate.");
        using var pair=JsonDocument.Parse(pairWire);
        Need(I(pair.RootElement,"origin")==I(d,"origin")&&I(pair.RootElement,"entry")==I(d,"entry"),"Unlinked pair contact state.");
        return new(d,I(pair.RootElement,"mode"));
    }
    private int Element(int t)
    {
        for(int i=0;i<_durations.Length;i++){if(t<_durations[i])return i+1;t-=_durations[i];}
        return 1;
    }
    private static (float L,float T,float R,float B) World(uint xb,uint yb,int facing,SourcePushRect r)
    {
        float x=F(xb),y=F(yb);
        return facing==1?(x+r.Left,y+r.Top,x+r.Right,y+r.Bottom):(x-r.Right,y+r.Top,x-r.Left,y+r.Bottom);
    }
    private static bool Touch((float L,float T,float R,float B) a,(float L,float T,float R,float B) b)=>
        MathF.Min(a.R,b.R)>=MathF.Max(a.L,b.L)&&MathF.Min(a.B,b.B)>=MathF.Max(a.T,b.T);
    public SourceBorrowedPairEntry Admit(SourceBorrowedContactCandidate c)
    {
        ArgumentNullException.ThrowIfNull(c);
        Need(c.Issuer==_archive&&c.Receiver==_archive&&c.Origin==_origin&&c.Animation==_attackAnimation&&c.HitId==_hitId&&
            c.PreClock==_begin&&c.PreClock<_end&&c.CollisionElement==Element(c.PreClock)&&c.PeerMode==_mode&&
            c.PeerFacing is -1 or 1&&c.ReceiverFacing==-c.PeerFacing&&c.PeerY==0&&c.ReceiverAlive&&c.Eligible&&!c.Guarded&&!c.Contacted&&!c.Reversed&&
            c.AttackVar12==0&&c.MaxVar==0&&c.PauseHelper==0&&SourceFloat32.Finite(c.PeerX)&&SourceFloat32.Finite(c.ReceiverX)&&SourceFloat32.Finite(c.ReceiverY)&&
            F(c.PeerX)>=-160&&F(c.PeerX)<=160&&F(c.ReceiverX)>=-160&&F(c.ReceiverX)<=160,"Rejected contact authority.");
        Need(_receivers.TryGetValue((c.ReceiverState,c.ReceiverAnimation),out var r)&&r.Posture==c.ReceiverPosture&&c.ReceiverElement>0&&c.ReceiverElement<=r.Hurt.Length,"Unproved recipient contact AIR.");
        Need(_attack[c.CollisionElement-1].Any(a=>r!.Hurt[c.ReceiverElement-1].Any(b=>Touch(World(c.PeerX,c.PeerY,c.PeerFacing,a),World(c.ReceiverX,c.ReceiverY,c.ReceiverFacing,b)))),"Source HitDef geometry does not contact recipient.");
        uint hitX=c.PeerFacing==1?SourceFloat32.Negate(_hitX):_hitX;
        return new(c.PeerX,c.PeerY,_peerVX,c.PeerFacing,_origin,_attackAnimation,c.PreClock+1,c.PreClock+1,_peerPause,c.PeerMode,
            c.ReceiverX,c.ReceiverY,c.ReceiverFacing,c.ReceiverAnimation,0,true,hitX,_receiverPause);
    }
}
