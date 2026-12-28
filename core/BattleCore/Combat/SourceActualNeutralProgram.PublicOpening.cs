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

    internal SourceActualNeutralHostState PublicStart(int facing,float x)
    {
        if (!HasPublicEntry) throw new ArgumentException("Missing public opening.");
        var root=new SourceActualNeutralFrame(Owner,5900,0,0,0,0,facing,Bits(x),0,0,new int[60]);
        return new(root,0) { PublicRound=new(),Punch=new(),AttackProfile=AttackProfile,
            QuietSource=HasQuietSource,QuietWalk=HasQuietWalk,QuietAttack=HasQuietAttack,
            ContactGeometry=HasContactGeometry,ContactSettlement=HasContactSettlement,
            ContactRecovery=HasContactRecovery,ContactSession=HasContactSession };
    }

    private sealed class EntryPass(SourceMixedOpening body, SourcePublicRound prior)
    {
        internal readonly SourceMixedOpening Body=body;
        // system.go stepRoundState precedes the ordered action queue.
        internal readonly int Countdown=prior.Countdown>2 && prior.Intro ? Math.Max(3,prior.Countdown-1) :
            Math.Max(0,prior.Countdown-1);
        internal float Phase => Countdown>3?0:Countdown>0?1:2;
        internal bool Hidden;
        internal bool Control => Countdown==0;
    }

    internal SourceActualNeutralStep OpenPair(SourceActualNeutralPair pair,SourcePublicRound prior,
        out SourcePublicRound next)
    {
        if (_publicEntry==null || prior.Countdown==0 || pair.Frame>=600)
            throw new ArgumentException("Unproved public opening phase.");
        var random=new SourceRandomFrame(pair.Random);
        var trace=new ActualRunTrace();
        SourceActualNeutralFrame Run(SourceActualNeutralFrame f, SourceActualNeutralFrame peer, int seat,
            out SourcePublicRound after)
        {
            var pass=new EntryPass(_publicEntry,prior);
            var frame=ActRoot(f,peer,[],seat,pair.Frame,null,SourceFront,random,trace,entry:pass);
            after=_publicEntry.Commit(prior,pass.Countdown,pass.Hidden,seat,trace.requests);
            return frame;
        }
        var a=Run(pair.P1,pair.P2,0,out next);
        var b=Run(pair.P2,a,1,out var other);
        if (next!=other) throw new ArgumentException("Unproved asymmetric intro.");
        return new(new(a,b,random.State,pair.Frame+1),trace.sites,trace.reads,trace.writes,
            trace.draws,trace.transfers,trace.animWrites) {Requests=trace.requests.AsReadOnly()};
    }
}
