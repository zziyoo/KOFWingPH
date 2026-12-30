using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    public static SourceActualNeutralProgram ParseGroundBorrowedSession(
        byte[] battle,byte[] root,byte[] motion,byte[] mixed,byte[] peer,byte[] session,
        byte[] roll,byte[] match,byte[] knockout,byte[] victory,byte[] jump,byte[] air,
        byte[] ownedKnockout,byte[] peerVictory,byte[] commands,byte[] normals,byte[] crouch,
        byte[] special,byte[] grapple,byte[] recovery,byte[] rootThrow,byte[] flight,byte[] landing,
        byte[] exchange,byte[] sweeps,byte[] receiver,byte[] borrowed,byte[] globals)
    {
        var p=ParseGroundSweepSession(battle,root,motion,mixed,peer,session,roll,match,knockout,
            victory,jump,air,ownedKnockout,peerVictory,commands,normals,crouch,special,grapple,recovery,
            rootThrow,flight,landing,exchange,sweeps,receiver);
        var g=p._session!.Ground!;
        g.Moves.LinkBorrowed(borrowed,receiver,g.Targets,globals);
        return p;
    }
    public static SourceActualNeutralProgram ParseGroundGenericBorrowedSession(
        byte[] battle,byte[] root,byte[] motion,byte[] mixed,byte[] peer,byte[] session,
        byte[] roll,byte[] match,byte[] knockout,byte[] victory,byte[] jump,byte[] air,
        byte[] ownedKnockout,byte[] peerVictory,byte[] commands,byte[] normals,byte[] crouch,
        byte[] special,byte[] grapple,byte[] recovery,byte[] rootThrow,byte[] flight,byte[] landing,
        byte[] exchange,byte[] sweeps,byte[] receiver,byte[] borrowed,byte[] globals,byte[] body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var p=ParseGroundSweepSession(battle,root,motion,mixed,peer,session,roll,match,knockout,
            victory,jump,air,ownedKnockout,peerVictory,commands,normals,crouch,special,grapple,recovery,
            rootThrow,flight,landing,exchange,sweeps,receiver);
        var g=p._session!.Ground!;
        g.Moves.LinkBorrowed(borrowed,receiver,g.Targets,globals,body);
        return p;
    }

}

internal sealed partial class SourceGroundNormals
{
    internal const string BorrowDigest="EF1AF45BBFCB71790D8331B99DB10216806B7E5B400DC93D7D92A64D952B7665";
    // Q273 compiler independently generated this body for the exact Zero/Kriz
    // source pair and the admitted state transfer. Never accept a caller hash.
    internal const string GenericBorrowDigest="373D3B88AF0DD7C96753998DCBB189D92A359A758D33E8B837C0938793ABE5DA";
    internal static bool HasBorrowOwner(string? value)=>value is BorrowDigest or GenericBorrowDigest;
    private const string BorrowGlobalsDigest="33D5C3C52F2099DC187647C5C52381AC93C1B789F23AAF81C73283B00BB4ABC6";
    internal (int Group,int Sample,int Channel,bool LowPriority)? BorrowSlide {get;private set;}
    internal string? BorrowOwner {get;private set;}
    internal SourceBorrowedNormalReceiver? BorrowReceiver {get;private set;}
    internal bool IsBorrowed(bool own,int state)=>BorrowOwner!=null&&own&&state==230;
    internal void LinkBorrowed(byte[] wire,byte[] receiver,Dictionary<(bool,int),int> targets,byte[] globals,byte[]? genericBody=null)
    {
        if(SweepOwner!=SweepDigest||BorrowOwner!=null||Convert.ToHexString(SHA256.HashData(globals))!=BorrowGlobalsDigest||Convert.ToHexString(SHA256.HashData(wire))!=BorrowDigest)
            throw new ArgumentException("Unproved borrowed normal product.");
        using var doc=JsonDocument.Parse(wire);
        var row=doc.RootElement;
        if(Text(row,"owner")!=Archive(true)||Text(row,"target")!=Archive(false))
            throw new ArgumentException("Unproved borrowed normal owners.");
        var body=row.GetProperty("attack");
        int state=Int(body,"state"),action=int.Parse(Text(body.GetProperty("header"),"anim"));
        var air=new Track(body.GetProperty("track"));
        var move=new Move(true,body,action,air,_ownedDistance,_attackMul,_receiveMul,borrowed:true);
        if(state!=230||move.Type!="S"||move.Return!=0||!move.Hit.Fall||move.Hit.P2State!=231||
            move.Hit.GuardFlag!="m"||!targets.TryGetValue((true,move.Entry),out var dest)||dest!=state||
            SparkDuration(true,move.Hit.Payment.Spark)<=0||!SparkComplete(true,move.Hit.Payment.GuardSpark))
            throw new ArgumentException("Unlinked borrowed normal route.");
        using var globalDoc=JsonDocument.Parse(globals);
        var g=globalDoc.RootElement;
        if(Text(g,"owner")!=Archive(true))throw new ArgumentException("Foreign borrowed global.");
        var slide=g.GetProperty("slide").GetProperty("effect");
        BorrowSlide=(Int(slide,"group"),Int(slide,"sample"),Int(slide,"channel"),slide.GetProperty("lowPriority").GetBoolean());
        BorrowReceiver=genericBody==null?SourceBorrowedNormalReceiver.Parse(wire,receiver,-160,160):
            SourceBorrowedNormalReceiver.ParseGeneric(wire,receiver,genericBody,Archive(true),Archive(false),move.Hit.P2State);
        _tracks.Add((true,action),air);_moves.Add((true,state),move);
        BorrowOwner=genericBody==null?BorrowDigest:GenericBorrowDigest;
    }
}
