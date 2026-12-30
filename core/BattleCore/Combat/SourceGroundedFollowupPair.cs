using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceGroundedReceiver(int State,int Time,int Animation,int Clock,int Element,int DrawElement,
    int Shake,int HitTime,uint X,uint VX,int Facing);
public sealed record SourceGroundedFollowupFrame(SourceFollowupCursor Attacker,SourceGroundedReceiver Receiver,uint Overlap);

/// <summary>Bounded source-pair projection: a quiet standing receiver, one
/// nonlaunching hit, and shared push before collision. Later hit contacts,
/// corner effects, active defense and unproved state transitions are excluded.</summary>
public sealed class SourceGroundedFollowupPair
{
    private sealed record Track(int[] Durations,SourcePushRect[][] Hurt,SourcePushRect[][] Attack);
    private readonly Dictionary<int,Track> _tracks=new();
    private readonly SourceFollowupProgram _chain;
    private readonly SourcePushRect _size;
    private readonly float _friction,_velocity;
    private readonly int _shake,_slide,_hitTime,_firstStart,_firstEnd,_secondStart,_secondEnd;
    private readonly uint _minX,_maxX;
    private static uint B(float x)=>BitConverter.SingleToUInt32Bits(x);
    private static float F(uint x)=>BitConverter.UInt32BitsToSingle(x);
    private static void Need(bool ok,string reason){if(!ok)throw new ArgumentException(reason);}
    private static string Digest(byte[] data)=>Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
    private static SourcePushRect Rect(JsonElement q)=>new(q[0].GetInt32(),q[1].GetInt32(),q[2].GetInt32(),q[3].GetInt32());
    public SourceGroundedFollowupPair(byte[] wire,string digest,byte[] chain,string chainDigest,uint minX,uint maxX)
    {
        Need(Digest(wire)==digest&&Digest(chain)==chainDigest,"Source pair digest mismatch.");
        using var doc=JsonDocument.Parse(wire);var p=doc.RootElement;
        Need(p.GetProperty("schema").GetString()=="source-grounded-followup-pair-v1"&&
            p.GetProperty("chainSha256").GetString()==chainDigest&&
            p.GetProperty("receiverControllers").GetString()=="a012aea82e9179b94aca184f1f07fa03c2c7613ba685e8625256324ebc14c683"&&
            p.GetProperty("native").GetString()=="57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed","Unproved standing receiver source.");
        _chain=SourceFollowupProgram.Parse(chain,chainDigest);
        _size=Rect(p.GetProperty("size"));_friction=p.GetProperty("friction").GetSingle();_velocity=p.GetProperty("velocity").GetSingle();
        _shake=p.GetProperty("shake").GetInt32();_slide=p.GetProperty("slide").GetInt32();_hitTime=p.GetProperty("hitTime").GetInt32();
        Need(float.IsFinite(_velocity)&&_velocity<0&&_friction>0&&_friction<=1&&_shake>0&&_slide>0&&_hitTime>0&&
            float.IsFinite(F(minX))&&float.IsFinite(F(maxX))&&F(minX)<F(maxX),"Invalid pair constants.");
        _minX=minX;_maxX=maxX;
        _firstStart=p.GetProperty("firstWindow")[0].GetInt32();_firstEnd=p.GetProperty("firstWindow")[1].GetInt32();
        _secondStart=p.GetProperty("secondWindow")[0].GetInt32();_secondEnd=p.GetProperty("secondWindow")[1].GetInt32();
        Need(_firstStart>=0&&_firstEnd>_firstStart&&_secondStart>=0&&_secondEnd>_secondStart,"Invalid first contact window.");
        foreach(var t in p.GetProperty("tracks").EnumerateArray())
        {
            int[] durations=t.GetProperty("durations").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            var hurt=t.GetProperty("hurt").EnumerateArray().Select(v=>v.EnumerateArray().Select(Rect).ToArray()).ToArray();
            var attack=t.GetProperty("attack").EnumerateArray().Select(v=>v.EnumerateArray().Select(Rect).ToArray()).ToArray();
            Need(durations.Length==attack.Length&&durations.Length==hurt.Length&&durations.Length>0&&durations[..^1].All(n=>n>0)&&
                (durations[^1]>0||durations[^1]==-1),"Invalid pair AIR track.");
            _tracks.Add(t.GetProperty("action").GetInt32(),new(durations,hurt,attack));
        }
        Need(_tracks.Keys.Order().SequenceEqual(new[]{0,1550,1551,1552,5002,5007}),"Missing standing pair AIR track.");
    }
    private int Element(int animation,int clock)
    {
        var t=_tracks[animation].Durations;
        if(t[^1]>0)clock%=t.Sum();
        for(int i=0;i<t.Length;i++){if(t[i]==-1||clock<t[i])return i+1;clock-=t[i];}
        throw new ArgumentException("Unproved AIR clock.");
    }
    public SourceGroundedFollowupFrame Enter(int facing,IReadOnlyList<int> prefix,uint attackerX,uint receiverX,int receiverTime)
    {
        Need(receiverTime>=1&&receiverTime<=600&&float.IsFinite(F(receiverX))&&
            (F(receiverX)-F(attackerX))*facing>0,"Unproved quiet opposite-facing receiver entry.");
        return new(_chain.EnterFromPhysical(facing,prefix,attackerX,true,2),
            new(0,receiverTime,0,receiverTime,Element(0,receiverTime),Element(0,receiverTime-1),0,-1,receiverX,0,-facing),0);
    }
    public SourceGroundedFollowupFrame Step(SourceGroundedFollowupFrame frame,int raw,int? contactId=null)
    {
        Need(contactId==null||contactId==0||contactId==30&&frame.Attacker.State==1550&&frame.Receiver.State==0,
            "Later or unsupported contact must use a different host.");
        var a=frame.Attacker.Time==0?_chain.AdvanceEntered(frame.Attacker,0):_chain.Step(frame.Attacker,raw,0);
        var d=frame.Receiver;
        Need(a.State is 1550 or 1551,"Beyond standing prefix.");
        Need(d.State is 0 or 5000 or 5001&&d.Facing==-a.Input.Facing&&
            (F(d.X)-F(frame.Attacker.X))*a.Input.Facing>0,"Unproved receiver topology.");
        int animation=d.Animation,clock=d.Clock,state=d.State,time=d.Time+1,shake=d.Shake,hit=d.HitTime;
        float dx=0,vx=F(d.VX);
        if(state==0){vx=0;}
        else if(state==5000)
        {
            animation=5002;clock=0;vx=0;
            if(shake==0){state=5001;time=1;hit--;vx=_velocity;dx=vx;vx*= _friction;}
            else {shake--;if(shake==0)hit--;}
        }
        else
        {
            if(d.Animation==5002&&d.Clock==_tracks[5002].Durations.Sum()){animation=5007;clock=0;}
            Need(d.Time<_slide&&hit>0,"Grounded recovery return/slide boundary not admitted.");
            dx=vx;vx*= _friction;if(MathF.Abs(vx)<1)vx=0;hit--;
        }
        var receiver=new SourceGroundedReceiver(state,time,animation,clock+1,Element(animation,clock+1),Element(animation,clock),
            shake,hit,B(F(d.X)+dx*d.Facing),B(vx),d.Facing);
        var push=SourcePushGeometry.Resolve(
            new(a.X,0,a.Input.Facing,_size,_tracks[a.Animation].Hurt[a.DrawElement-1]),
            new(receiver.X,0,receiver.Facing,_size,_tracks[receiver.Animation].Hurt[receiver.DrawElement-1]),_minX,_maxX);
        a=a with{X=push.FirstX};receiver=receiver with{X=push.SecondX};
        bool touching=!frame.Attacker.Contacted&&frame.Attacker.Pause==0&&a.Attacking&&
            _tracks[a.Animation].Attack[a.DrawElement-1].Any(u=>_tracks[receiver.Animation].Hurt[receiver.DrawElement-1].Any(v=>
                Overlap(u,F(a.X),a.Input.Facing,v,F(receiver.X),receiver.Facing)));
        bool first=a.State==1550&&a.Time-1>=_firstStart&&a.Time-1<_firstEnd&&receiver.State==0&&touching;
        Need(!(a.State==1551&&a.Time-1>=_secondStart&&a.Time-1<_secondEnd&&touching),"Second source contact requires launching receiver host.");
        Need(contactId==null||contactId==(first?30:0),"Collision witness differs from independently evaluated first contact.");
        if(first)
        {
            var contacted=frame.Attacker.Time==0?_chain.AdvanceEntered(frame.Attacker,30):_chain.Step(frame.Attacker,raw,30);
            a=contacted with{X=push.FirstX};
        }
        if(first)receiver=receiver with{State=5000,Time=0,Shake=_shake,HitTime=_hitTime};
        return new(a,receiver,push.Overlap);
    }
    private static bool Overlap(SourcePushRect a,float x,int af,SourcePushRect d,float y,int df)
    {
        float al=x+(af==1?a.Left:-a.Right),ar=x+(af==1?a.Right:-a.Left);
        float dl=y+(df==1?d.Left:-d.Right),dr=y+(df==1?d.Right:-d.Left);
        return MathF.Min(ar,dr)>=MathF.Max(al,dl)&&Math.Min(a.Bottom,d.Bottom)>=Math.Max(a.Top,d.Top);
    }
    public SourceGroundedFollowupFrame VerifyReplay(int facing,IReadOnlyList<int> prefix,uint attackerX,uint receiverX,int receiverTime,
        IReadOnlyList<SourceFollowupSample> history,SourceGroundedFollowupFrame receipt)
    {
        Need(history is {Count:>=1 and <=600}&&history[0].Raw==prefix[^1],"Unlinked pair history.");
        var f=Enter(facing,prefix,attackerX,receiverX,receiverTime);
        foreach(var s in history)f=Step(f,s.Raw,s.ContactId);
        Need(f==receipt,"Pair receipt replay mismatch.");
        return f;
    }
}
