using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    public static SourceActualNeutralProgram ParseGroundSweepSession(
        byte[] battle,byte[] root,byte[] motion,byte[] mixed,byte[] peer,byte[] session,
        byte[] roll,byte[] match,byte[] knockout,byte[] victory,byte[] jump,byte[] air,
        byte[] ownedKnockout,byte[] peerVictory,byte[] commands,byte[] normals,byte[] crouch,
        byte[] special,byte[] grapple,byte[] recovery,byte[] rootThrow,byte[] flight,byte[] landing,
        byte[] exchange,byte[] sweeps,byte[] receiver)
    {
        var p=ParseGroundExchangeSession(battle,root,motion,mixed,peer,session,roll,match,knockout,
            victory,jump,air,ownedKnockout,peerVictory,commands,normals,crouch,special,grapple,recovery,
            rootThrow,flight,landing,exchange);
        var ground=p._session!.Ground!;
        ground.Moves.LinkSweeps(sweeps,receiver,ground.Targets);
        return p;
    }
}

internal sealed partial class SourceGroundNormals
{
    internal const string SweepDigest="9D5A7927281F16CBB2DF8BD000F91519B7B38FA2289F3CA296609E3982A2DC2D";
    private const string ReceiverDigest="CADFFD4312D9A1A551E9BF923C40019CE838C05A678F0E4086ABF904E702CF6B";
    internal string? SweepOwner {get;private set;}
    private readonly Dictionary<bool,SourceSweepReactionProgram> _sweepReactions=new();
    internal bool IsSweep(bool own,int state)=>_moves.TryGetValue((own,state),out var m)&&m.Sweep;
    internal SourceSweepReactionProgram SweepReaction(bool attackerOwned)=>_sweepReactions[attackerOwned];

    internal void LinkSweeps(byte[] wire,byte[] receiver,Dictionary<(bool,int),int> targets)
    {
        if(Identity!=ExchangeDigest||SweepOwner!=null||
           Convert.ToHexString(SHA256.HashData(wire))!=SweepDigest||
           Convert.ToHexString(SHA256.HashData(receiver))!=ReceiverDigest)
            throw new ArgumentException("Unproved sweep products.");
        var profiles=JsonSerializer.Deserialize<SourceSweepReactionProfile[]>(receiver)!;
        using var doc=JsonDocument.Parse(wire);
        foreach(var row in doc.RootElement.EnumerateArray())
        {
            bool own=Text(row,"archive")==Archive(true);
            if(!own&&Text(row,"archive")!=Archive(false))
                throw new ArgumentException("Unproved sweep owner.");
            int state=Int(row,"state"),action=int.Parse(Text(row.GetProperty("header"),"anim"));
            var air=new Track(row.GetProperty("track"));
            var profile=profiles.Single(v=>v.ReceiverArchive==Archive(!own));
            var move=new Move(own,row,action,air,own?_ownedDistance:_peerDistance,_attackMul,_receiveMul,ordered:!own,sweep:true);
            if(!targets.TryGetValue((own,move.Entry),out var target)||target!=state||move.Type!="C"||
               move.Return!=11||!move.Hit.Fall||move.Hit.P2State!=0||
               SparkDuration(own,move.Hit.Payment.Spark)<=0||!SparkComplete(own,move.Hit.Payment.GuardSpark))
                throw new ArgumentException("Unlinked sweep body, profile or cue.");
            if(BitConverter.SingleToUInt32Bits(move.Hit.AirX)!=profile.VelocityX||
               BitConverter.SingleToUInt32Bits(move.Hit.AirY)!=profile.VelocityY||
               BitConverter.SingleToUInt32Bits(move.Hit.Payment.YAccel)!=profile.Gravity||
               move.Hit.Payment.Shake!=profile.Shake||move.Hit.Payment.AirHitTime+1!=profile.Hit)
                throw new ArgumentException("Sweep receiver/body mismatch.");
            _tracks.Add((own,action),air);_moves.Add((own,state),move);
            _sweepReactions.Add(own,new(profile));
        }
        if(_sweepReactions.Count!=2)throw new ArgumentException("Both sweep owners required.");
        SweepOwner=SweepDigest;
    }
}
