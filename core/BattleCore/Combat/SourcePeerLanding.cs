using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Public common recovery after a borrowed aerial state. The host
/// supplies the release boundary after VelAdd and before PosUpdate, with
/// the receiver already back in its own state library.</summary>
internal sealed class SourcePeerLanding
{
    internal const string Digest="29ED46F6A0EE5D2EA23F238E006DCEFDB0DD82503CF790154EA722249C3CF4A2";
    private readonly SourceOwnedKnockout _program;
    private readonly SourceLiveRecovery _body;
    internal string ArchiveSha256=>_body.ArchiveSha256;
    internal string AttackerArchiveSha256=>_body.AttackerArchiveSha256;
    internal uint FallDefense=>_body.FallDefense;
    internal int LieDownTime=>_body.LieDownTime;
    internal SourcePeerLanding(byte[] wire)
    {
        _program=SourceOwnedKnockout.ReadPeerLanding(wire);
        _body=new SourceLiveRecovery(_program);
    }

    internal int Duration(int animation)=>_body.Duration(animation);
    internal int Elements(int animation)=>_body.Elements(animation);
    internal int AnimTime(int animation,int tick)=>_body.AnimTime(animation,tick);
    internal int ElementTime(int animation,int tick,int element)=>_body.ElementTime(animation,tick,element);
    internal (int Current,int Drawn) ElementsAt(int animation,int tick)=>_body.ElementsAt(animation,tick);

    internal SourceLiveRecoveryFrame Enter(ref SourceActualNeutralFrame f,int seat,
        List<SourceActualRequest> requests,uint positionY,uint velocityY)
    {
        _program.CheckAirborneRelease(positionY,velocityY);
        return _body.Enter(ref f,seat,requests);
    }

    internal SourceLiveRecoveryFrame Step(ref SourceActualNeutralFrame f,SourceLiveRecoveryFrame cursor,
        int seat,List<SourceActualRequest> requests)=>_body.Step(ref f,cursor,seat,requests);

    internal void Validate(SourceActualNeutralFrame f,SourceLiveRecoveryFrame cursor)=>_body.Validate(f,cursor);
    internal SourceLiveRecoveryFrame End(SourceActualNeutralFrame entry)=>_program.EndOfLiveRecovery(entry);
}

internal sealed partial class SourceOwnedKnockout
{
    internal static SourceOwnedKnockout ReadPeerLanding(byte[] wire)
    {
        ArgumentNullException.ThrowIfNull(wire);
        if(Convert.ToHexString(SHA256.HashData(wire))!=SourcePeerLanding.Digest)
            throw new ArgumentException("Unproved public landing product.");
        using var doc=JsonDocument.Parse(wire);
        return new SourceOwnedKnockout(doc.RootElement,peer:true);
    }

    // Rebuild the transfer's vertical receipt from the private controller
    // constants. The borrowed state's pauses advance no motion or AIR. X
    // stays under host authority and can already be clamped at either wall.
    private Release AirborneRelease(JsonElement row)
    {
        int first=Duration(Int(row,"first")),anim=Int(row,"animation"),delay=Int(row,"delay");
        var velocity=row.GetProperty("velocity");
        uint y=0,vy=velocity[1].GetUInt32(),acceleration=row.GetProperty("acceleration").GetUInt32();
        if(first<1||Duration(anim)!=-1)throw new ArgumentException("Invalid pre-landing AIR.");
        for(int t=0;t<=600;t++)
        {
            if(t>delay)vy=Add(vy,acceleration);
            if(Float(vy)>0&&Float(y)>=0)
            {
                if(t<=first)break;
                return new(Int(row,"state"),Int(row,"previous"),anim,velocity[0].GetUInt32(),
                    true,t-first,y,vy,Int(row,"immune"));
            }
            y=Add(y,vy);
        }
        throw new ArgumentException("Unlinked aerial release branch.");
    }

    internal SourceLiveRecoveryFrame EndOfLiveRecovery(SourceActualNeutralFrame entry)
    {
        var runner=LiveEntry(entry);
        while(runner.State!=0&&runner.Age<=600)runner.Advance(0,null);
        if(runner.State!=0)throw new ArgumentException("Missing get-up handoff.");
        return runner.LiveCursor;
    }

    internal void CheckAirborneRelease(uint positionY,uint velocityY)
    {
        if(_release is not {Peer:true} release||release.PositionY!=positionY||release.VelocityY!=velocityY)
            throw new ArgumentException("Vertical release receipt drift.");
    }
}
