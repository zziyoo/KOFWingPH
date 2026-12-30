using System.Security.Cryptography;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOwnedWakeEntry(SourceBorrowedPairEntry Pair,int ReceiverMode,int WakeSysvar);
public sealed record SourceOwnedWakeCursor(int State,int Animation,int Clock,int Time,int Element,int Facing,int Posture,
    uint X,uint Y,bool Control,int Mask0,int Time0,int Mask1,int Time1,bool Complete);
public sealed record SourceOwnedRecoveryCursor(string Identity,SourceBorrowedPairCursor Pair,SourceBorrowedPeerCursor Peer,
    SourceOwnedWakeCursor? Owned,int Ticks,int Pushes,uint Overlap);

public sealed class SourceOwnedWakeProgram
{
    private readonly SourceBorrowedPairProgram _pair;
    private readonly string _identity;
    private readonly ConditionalWeakTable<SourceOwnedRecoveryCursor,SourceOwnedWakeEntry> _authenticated=new();
    private readonly int _wake,_idle,_prior,_mode,_sysvar,_wakeAnim,_idleAnim,_wakePosture,_idlePosture,
        _bodyMask,_bodyTime,_exitBodyTime,_throwMask,_throwTime;
    private readonly SourcePushRect _size;
    private readonly Dictionary<int,Track> _tracks;
    private sealed record Track(int[] Durations,SourcePushRect[][] Hurt);
    private static uint B(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static float F(uint b)=>BitConverter.UInt32BitsToSingle(b);
    private static int I(JsonElement d,string k)=>d.GetProperty(k).GetInt32();
    private static string S(JsonElement d,string k)=>d.GetProperty(k).GetString()!;
    private static SourcePushRect Rect(JsonElement x)=>new(x[0].GetInt32(),x[1].GetInt32(),x[2].GetInt32(),x[3].GetInt32());
    private static void Need(bool ok,string message){if(!ok)throw new ArgumentException(message);}
    private SourceOwnedWakeProgram(JsonElement d,string identity,SourceBorrowedPairProgram pair)
    {
        _identity=identity;_pair=pair;
        _wake=I(d,"wake");_idle=I(d,"idle");_prior=I(d,"prior");_mode=I(d,"mode");_sysvar=I(d,"sysvar");
        _wakeAnim=I(d,"wakeAnimation");_idleAnim=I(d,"idleAnimation");_wakePosture=I(d,"wakePosture");_idlePosture=I(d,"idlePosture");
        _bodyMask=I(d,"wakeBodyMask");_bodyTime=I(d,"wakeBodyTime");_exitBodyTime=I(d,"exitBodyTime");
        _throwMask=I(d,"exitThrowMask");_throwTime=I(d,"exitThrowTime");_size=Rect(d.GetProperty("size"));
        _tracks=d.GetProperty("tracks").EnumerateArray().ToDictionary(x=>I(x,"action"),x=>new Track(
            x.GetProperty("durations").Deserialize<int[]>()!,x.GetProperty("hurt").EnumerateArray().Select(a=>a.EnumerateArray().Select(Rect).ToArray()).ToArray()));
        Need(d.GetProperty("root").GetBoolean()&&d.GetProperty("alive").GetBoolean()&&_wake!=_idle&&_tracks.ContainsKey(_wakeAnim)&&_tracks.ContainsKey(_idleAnim)&&
            _tracks.Values.All(t=>t.Durations.Length>0&&t.Durations.Length==t.Hurt.Length&&t.Durations.All(n=>n is >0 and <=600))&&
            _bodyMask>0&&_throwMask>0&&_bodyTime is >0 and <=120&&_exitBodyTime is >0 and <=120&&_throwTime is >0 and <=120,"Unproved owned wake product.");
    }
    public static SourceOwnedWakeProgram Parse(byte[] wire,string expectedDigest,byte[] pairWire,byte[] bodyWire)
    {
        Need(Convert.ToHexString(SHA256.HashData(wire)).Equals(expectedDigest,StringComparison.OrdinalIgnoreCase),"Wrong owned wake identity.");
        using var doc=JsonDocument.Parse(wire);var d=doc.RootElement;
        Need(S(d,"schema")=="source-owned-wake-v1","Wrong owned wake schema.");
        return new(d,expectedDigest.ToUpperInvariant(),SourceBorrowedPairProgram.Parse(pairWire,S(d,"pairSha256"),bodyWire));
    }
    private static int Element(Track track,int clock)
    {
        for(int i=0;i<track.Durations.Length;i++){if(clock<track.Durations[i])return i+1;clock-=track.Durations[i];}
        return 1;
    }
    private SourceOwnedWakeCursor Begin(BorrowedBodyCursor body)
    {
        Need(body.Returned&&body.State==_wake&&body.Animation==_prior&&body.AnimationOwner=="receiver"&&body.Alive&&
            body.Y==0&&body.VX==0&&body.VY==0&&body.ReturnControl is null or 0,"Unproved recipient SelfState handoff.");
        return new(_wake,_wakeAnim,1,1,Element(_tracks[_wakeAnim],1),body.Facing,_wakePosture,body.X,body.Y,false,_bodyMask,_bodyTime,0,0,false);
    }
    private SourceOwnedWakeCursor AdvanceOwned(SourceOwnedWakeCursor c)
    {
        Need(!c.Complete&&c.Y==0,"Invalid live wake body.");
        int t0=Math.Max(0,c.Time0-1),t1=Math.Max(0,c.Time1-1);
        c=c with{Time0=t0,Mask0=t0==0?0:c.Mask0,Time1=t1,Mask1=t1==0?0:c.Mask1};
        if(c.State==_wake)
        {
            c=c with{Mask0=_bodyMask,Time0=_bodyTime};
            if(c.Clock==_tracks[_wakeAnim].Durations.Sum())
                return c with{State=_idle,Animation=_idleAnim,Posture=_idlePosture,Clock=1,Time=1,Element=Element(_tracks[_idleAnim],1),
                    Control=true,Mask0=_bodyMask,Time0=_exitBodyTime,Mask1=_throwMask,Time1=_throwTime};
        }
        else Need(c.State==_idle&&c.Control,"Unsupported owned common state.");
        var t=_tracks[c.Animation];
        int clock=c.Clock>=t.Durations.Sum()?1:c.Clock+1;
        return c with{Time=c.Time+1,Clock=clock,Element=Element(t,clock),Complete=c.State==_idle&&c.Time0==0&&c.Time1==0};
    }
    public SourceOwnedRecoveryCursor Enter(SourceOwnedWakeEntry e)
    {
        ArgumentNullException.ThrowIfNull(e);
        Need(e.ReceiverMode==_mode&&e.WakeSysvar==_sysvar&&e.Pair.ReceiverAlive,"Unproved receiver owner mode/branch.");
        var pair=_pair.Enter(e.Pair);
        return Certify(e,new(_identity,pair,pair.Peer,null,0,0,0));
    }
    private SourceOwnedRecoveryCursor Advance(SourceOwnedRecoveryCursor c)
    {
        SourceBorrowedPairCursor pair=c.Pair;
        SourceBorrowedPeerCursor peer;
        SourceOwnedWakeCursor owned;
        if(c.Owned==null)
        {
            pair=_pair.AdvanceAuthenticated(pair);peer=pair.Peer;
            if(!pair.Receiver.Returned)return c with{Pair=pair,Peer=peer,Ticks=c.Ticks+1,Pushes=pair.Pushes,Overlap=pair.Overlap};
            owned=Begin(pair.Receiver);
        }
        else
        {
            peer=_pair.AdvancePeerAuthenticated(c.Peer);
            owned=AdvanceOwned(c.Owned);
        }
        Need((F(owned.X)-F(peer.X))*peer.Facing>0,"Unproved owned crossover or turn.");
        var shape=new SourcePushActor(owned.X,owned.Y,owned.Facing,_size,_tracks[owned.Animation].Hurt[owned.Element-1]);
        var push=SourcePushGeometry.Resolve(_pair.PeerShape(peer),shape,B(-160),B(160));
        return c with{Pair=pair,Peer=peer with{X=push.FirstX},Owned=owned with{X=push.SecondX},Ticks=c.Ticks+1,
            Pushes=c.Pushes+(push.Overlap!=0?1:0),Overlap=push.Overlap};
    }
    private SourceOwnedRecoveryCursor Certify(SourceOwnedWakeEntry entry,SourceOwnedRecoveryCursor cursor)
    {
        // All reachable cursor/entry records have scalar or immutable record
        // fields. Only exact object identity, not structural equality, is
        // memoized. The key is weak and the value never refers to that key.
        _authenticated.Add(cursor,entry);
        return cursor;
    }
    public SourceOwnedRecoveryCursor Step(SourceOwnedWakeEntry trustedEntry,SourceOwnedRecoveryCursor receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        Need(receipt.Identity==_identity&&receipt.Owned?.Complete!=true&&receipt.Ticks is >=0 and <600,"Invalid owned recovery receipt.");
        if(_authenticated.TryGetValue(receipt,out var entry)&&entry==trustedEntry)
            return Certify(trustedEntry,Advance(receipt));
        var expected=Enter(trustedEntry);
        for(int i=0;i<receipt.Ticks;i++)
        {
            Need(expected.Owned?.Complete!=true,"Owned recovery exceeds boundary.");
            expected=Advance(expected);
        }
        Need(expected==receipt,"Owned recovery replay mismatch.");
        return Certify(trustedEntry,Advance(expected));
    }
}
