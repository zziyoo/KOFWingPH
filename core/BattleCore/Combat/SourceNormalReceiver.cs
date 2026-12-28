using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Non-falling standing contact. The match owns the live HitDef,
/// globals, settlement and application of the returned displacement.</summary>
internal sealed class SourceNormalReceiver
{
    internal const string Digest=SourceCrouch.Digest;
    private readonly SourceCommonGroundHitProgram _public;
    private readonly SourceOwnedReceiver _owned;
    private readonly Dictionary<(bool,int),int[]> _air=new();
    private readonly Dictionary<bool,(uint Stand,uint Low)> _friction=new();

    internal SourceNormalReceiver(byte[] wire)
    {
        using var source=SourceCrouch.Open(wire);
        var owned=source.RootElement.GetProperty("owned");
        var peer=source.RootElement.GetProperty("peer");
        _public=SourceCommonGroundHitProgram.Parse(peer.GetProperty("receiver"));
        _owned=new SourceOwnedReceiver(owned.GetProperty("receiver"),owned.GetProperty("reactions"));
        foreach(bool foreign in new[]{false,true})
        {
            var role=foreign ? peer : owned;
            var friction=role.GetProperty("friction");
            _friction.Add(foreign,(friction.GetProperty("stand.friction").GetUInt32(),
                                   friction.GetProperty("crouch.friction").GetUInt32()));
            foreach(var row in role.GetProperty("reactions").EnumerateArray())
                _air.Add((foreign,row.GetProperty("action").GetInt32()),row.GetProperty("durations").Deserialize<int[]>()!);
        }
    }

    private int[] Track(bool foreign,int animation)=>_air.TryGetValue((foreign,animation),out var times) ? times :
        throw new ArgumentException("Unknown ground hit AIR.");
    internal int Duration(bool foreign,int animation)
    {
        var t=Track(foreign,animation);
        return t[^1]==-1 ? -1 : t.Sum();
    }
    internal int Elements(bool foreign,int animation)=>Track(foreign,animation).Length;
    internal int AnimTime(bool foreign,int animation,int tick)
    {
        int duration=Duration(foreign,animation);
        if(tick<0 || tick>128 || duration>0 && tick>duration)
            throw new ArgumentException("Unproved ground hit AIR age.");
        return tick-duration;
    }
    internal int ElementTime(bool foreign,int animation,int tick,int element)
    {
        _=AnimTime(foreign,animation,tick);
        var times=Track(foreign,animation);
        if(element<1 || element>times.Length) throw new ArgumentException("Unknown hit AIR element.");
        return tick-times.Take(element-1).Sum();
    }

    private SourceGroundHitClockFrame Bind(bool foreign,int facing,SourceGroundHit hit,out SourceGroundHitClock? clock)
    {
        ArgumentNullException.ThrowIfNull(hit);
        var h=hit.Payment;
        if(facing is not (-1 or 1) || hit.Fall || hit.P2State!=0 ||
           h.Pause is <0 or >44 || h.Shake is <1 or >44 || h.GroundHitTime is <1 or >60 ||
           h.Slide is <1 or >60 || !float.IsFinite(h.Velocity) || h.Velocity is < -32 or >=0)
            throw new ArgumentException("Unlinked falling, redirected or out-of-range normal hit.");
        int ground=hit.GroundType switch
        {
            "high"=>1, "low"=>2, _=>throw new ArgumentException("Unknown hit height.")
        };
        int strength=hit.AnimType switch
        {
            "light"=>0, "medium"=>1, "hard"=>2, _=>throw new ArgumentException("Unknown reaction type.")
        };
        var friction=_friction[foreign];
        var contact=new SourceGroundHitContact(ground,strength,BitConverter.SingleToUInt32Bits(h.Velocity*facing),
            facing,h.Slide,friction.Stand,friction.Low);
        var owner=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new {Digest,foreign,contact,hit})));
        // The native gethit clock adds one to hittime and decrements it on
        // the same action that takes hitshaketime down to zero.
        if(foreign)
        {
            clock=new SourceGroundHitClock(_public,contact,h.Shake,h.GroundHitTime+1,h.Pause,owner);
            return clock.Enter(false);
        }
        clock=null;
        var reaction=new SourceGroundHitFrame(5000,0,"S","N",0,0,false,0,contact,owner);
        return new(reaction,0,h.Shake,h.GroundHitTime+1,owner);
    }

    internal SourceGroundHitClockFrame Enter(bool foreign,int facing,SourceGroundHit hit)=>
        Bind(foreign,facing,hit,out _);

    private SourceGroundHitClockStep Advance(SourceGroundHitClockFrame cursor,SourceGroundHitClock? clock)=>
        clock==null ? _owned.AdvanceNormal(cursor) : clock.Step(cursor,false);

    private SourceGroundHitClock? Restore(bool foreign,SourceGroundHitClockFrame cursor,SourceGroundHit hit)
    {
        var expected=Bind(foreign,cursor.Reaction.Contact.Facing,hit,out var clock);
        if(cursor.ActiveTicks<0 || cursor.ActiveTicks>expected.Shake+expected.Hit ||
           cursor.Reaction.TerminalRequested || expected.Owner!=cursor.Owner)
            throw new ArgumentException("Invalid normal reaction age or contact identity.");
        for(int i=0;i<cursor.ActiveTicks;i++)
        {
            var step=Advance(expected,clock);
            if(step.Reaction.ReturnState.HasValue) throw new ArgumentException("Expired normal reaction.");
            expected=step.After;
        }
        if(expected!=cursor) throw new ArgumentException("Normal reaction trajectory drift.");
        return clock;
    }

    internal void Validate(bool foreign,SourceGroundHitClockFrame cursor,SourceGroundHit hit)=>
        _=Restore(foreign,cursor,hit);

    internal SourceGroundHitClockStep Step(bool foreign,SourceGroundHitClockFrame cursor,SourceGroundHit hit)=>
        Advance(cursor,Restore(foreign,cursor,hit));
}
