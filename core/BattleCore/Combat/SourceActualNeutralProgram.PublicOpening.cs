using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private SourceMixedOpening? _publicEntry;
    internal bool HasPublicEntry => _publicEntry!=null;

    public static SourceActualNeutralProgram ParsePublicOpening(byte[] entry, byte[] session)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(session);
        if (Convert.ToHexString(SHA256.HashData(entry))!=SourceMixedOpening.PublicDigest)
            throw new ArgumentException("Unproved public opening product.");
        using var doc=JsonDocument.Parse(entry);
        var d=doc.RootElement;
        if (d.GetProperty("sessionSha256").GetString()!=Convert.ToHexString(SHA256.HashData(session)).ToLowerInvariant())
            throw new ArgumentException("Foreign common state session.");
        using var bodies=JsonDocument.Parse(session);
        var p=Parse(bodies.RootElement);
        var host=d.GetProperty("host");
        if (p.AttackProfile!=57 || host.GetProperty("archiveSha256").GetString()!=p._archiveSha256 ||
            host.GetProperty("definitionSha256").GetString()!=bodies.RootElement.GetProperty("profiles")[0].GetProperty("definitionSha256").GetString())
            throw new ArgumentException("Mismatched public opening owner.");
        var opening=new SourceMixedOpening(d,true);
        foreach (var profile in p._profiles!.Values)
        {
            profile._publicEntry=opening;
            profile._owner=SourceMixedOpening.PublicDigest;
        }
        return p;
    }

    internal SourcePublicBirth? PublicBirth => _publicEntry?.Birth;

    /// <summary>Bind the two actors before seat selection. The first argument
    /// contains both opening owners, each with its own public-state reference.</summary>
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParsePublicPair(byte[] pair, byte[] subject, byte[] peer, int subjectSlot, int peerSlot)
    {
        ArgumentNullException.ThrowIfNull(pair);
        if(Convert.ToHexString(SHA256.HashData(pair))!=SourceMixedOpening.PairDigest)
            throw new ArgumentException("Unverified public pair product.");
        using var doc=JsonDocument.Parse(pair);
        var roots=doc.RootElement.GetProperty("roots");
        SourceActualNeutralProgram Bind(int index, byte[] session,int slot,string owner)
        {
            ArgumentNullException.ThrowIfNull(session);
            var d=roots[index];
            if(!Convert.ToHexString(SHA256.HashData(session)).Equals(d.GetProperty("sessionSha256").GetString(),
                StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Unlinked public session.");
            using var states=JsonDocument.Parse(session);
            var p=Parse(states.RootElement);
            var host=d.GetProperty("host");
            if(p._archiveSha256!=host.GetProperty("archiveSha256").GetString() ||
                states.RootElement.GetProperty("definitionSha256").GetString()!=host.GetProperty("definitionSha256").GetString())
                throw new ArgumentException("Wrong public owner.");
            var enemy=roots[1-index].GetProperty("host").GetProperty("name").GetString();
            p._publicEntry=new SourceMixedOpening(d,true,enemy,slot,owner);
            p._owner=owner;
            return p;
        }
        var a=Bind(0,subject,subjectSlot,SourceMixedOpening.FirstRoot);
        var b=Bind(1,peer,peerSlot,SourceMixedOpening.SecondRoot);
        RequireMixedNeutralOwners(a,b,true,true,true,true,true);
        return (a,b);
    }

    internal SourceActualNeutralHostState PublicStart(int facing,float x)
    {
        if (!HasPublicEntry) throw new ArgumentException("Missing public opening.");
        var root=new SourceActualNeutralFrame(Owner,5900,0,0,0,0,facing,Bits(x),0,HasQuietSource?CastPower??0:0,new int[60]);
        bool mixed=PublicBirth!=null;
        return new(root,0) { PublicRound=new(){Birth=PublicBirth,Cast=CastPower is int power?new(power){Recovery=HasCastRecovery?new():null,ContinueSession=HasCastSession,Continuous=HasContinuous,Chain=HasRecast?new(){Funding=HasHitFunding?new(){Window=HasFundedPause?new(){ContinueSlots=HasRecoverySlots}:null}:null,Interlude=HasWhiffRecast?new():null,Close=HasClose?new():null,Sequence=HasReselect?new(){Release=HasRelease,CanLaunch=HasLaunch,CanRoute=HasRoutes,CanExit=HasCrouchExit,CanLow=HasLowNormal,CanChangeGuard=HasGuardEdges,CanReverse=HasReversal,CanStandReverse=HasStandingReversal,CanContactRelease=HasContactRelease,CanGuardStart=HasGuardStart,CanGuardRetake=HasGuardRetake,CanGuardWalk=HasGuardWalk,CanGuardMotion=HasGuardMotion,CanNeutralRetreat=HasNeutralRetreat,CanPursue=HasPursuit,CanChoosePursuit=HasPursuitChoices,CanReplyInAir=HasAirReply,CanIntercept=HasAirIntercept,CanAirPush=HasAirPush,CanAirBrake=HasAirBrake,CanRunWhiff=HasRunWhiff,CanWalkIntercept=HasWalkIntercept,CanThirdScan=HasThirdScan,CanActiveIntercept=HasActiveIntercept,CanRunBrake=HasRunBrake,CanPushRecheck=HasPushRecheck,CanGroundSeparation=HasGroundSeparation,CanWallWalk=HasWallWalk,CanPartialWall=HasPartialWall,CanLateWall=HasLateWall,CanRecoveryOverlap=HasRecoveryOverlap,CanInterruptReaction=HasInterruptReaction,CanReactionWhiff=HasReactionWhiff,CanAfterWhiff=HasAfterWhiff,CanBufferRestart=HasBufferRestart,CanReenter=HasReentry}:null}:null}:null},Punch=new(),AttackProfile=AttackProfile,
            MixedNeutral=mixed,MixedWhiff=mixed,MixedContact=mixed,MixedPayment=mixed,MixedRecovery=mixed,MixedSession=mixed,
            QuietSource=HasQuietSource,QuietWalk=HasQuietWalk,QuietAttack=HasQuietAttack,
            ContactGeometry=HasContactGeometry,ContactSettlement=HasContactSettlement,
            ContactRecovery=HasContactRecovery,ContactSession=HasContactSession };
    }

    internal SourcePublicRound AdvancePublicDisplay(SourcePublicRound prior,int seat,IReadOnlyList<SourceActualRequest> requests)
        => _publicEntry!.AdvanceDisplay(prior,seat,requests);

    private sealed class EntryPass(SourceMixedOpening body, int countdown)
    {
        internal readonly SourceMixedOpening Body=body;
        internal float Phase => countdown>3?0:countdown>0?1:2;
        internal bool Hidden;
        internal bool Control => countdown==0;
    }

    internal SourceActualNeutralStep OpenPair(SourceActualNeutralProgram other,SourceActualNeutralPair pair,
        SourcePublicRound left,SourcePublicRound right,out SourcePublicRound nextA,out SourcePublicRound nextB)
    {
        if (_publicEntry==null || other._publicEntry==null || left.Countdown==0 ||
            left.Countdown!=right.Countdown || pair.Frame>=600)
            throw new ArgumentException("Unproved public opening phase.");
        // system.go consumes the previous tick's shared Intro assertion
        // before either actor runs. The shorter body can already be in 0.
        int countdown=left.Countdown;
        if(countdown!=3 || !(left.Intro||right.Intro))countdown--;
        var random=new SourceRandomFrame(pair.Random);
        var trace=new ActualRunTrace();
        SourceActualNeutralFrame Run(SourceActualNeutralProgram actor,SourceActualNeutralFrame f,
            SourceActualNeutralFrame peer,int peerFront,int seat,SourcePublicRound prior,out SourcePublicRound after)
        {
            var body=actor._publicEntry!;
            var pass=new EntryPass(body,countdown);
            var frame=actor.ActRoot(f,peer,[],seat,pair.Frame,null,peerFront,random,trace,entry:pass);
            after=body.Commit(prior,countdown,pass.Hidden,seat,trace.requests);
            return frame;
        }
        var a=Run(this,pair.P1,pair.P2,other.SourceFront,0,left,out nextA);
        var b=Run(other,pair.P2,a,SourceFront,1,right,out nextB);
        if (PublicBirth==null && nextA!=nextB) throw new ArgumentException("Unproved asymmetric intro.");
        return new(new(a,b,random.State,pair.Frame+1),trace.sites,trace.reads,trace.writes,
            trace.draws,trace.transfers,trace.animWrites) {Requests=trace.requests.AsReadOnly()};
    }
}
