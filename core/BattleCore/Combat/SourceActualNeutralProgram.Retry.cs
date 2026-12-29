using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    /// <summary>Run a second physical command after a paid living recovery.
    /// The original -1 program decides what action wins. Full stock retains
    /// the existing two-allocation session and its checkpoint ABI.</summary>
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseRetrySession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] product,int initialPower)
    {
        if(!SourceRecast.SupportsStock(initialPower))
            throw new ArgumentException("Unverified opening stock.");
        var (a,b)=ParseRecastSession(pair,subject,peer,cast,recovery,session,commands,product);
        a.CastPower=b.CastPower=initialPower;
        return (a,b);
    }

    private sealed partial class CastPass
    {
        private (HashSet<string>,HashSet<string>) SampleRetry(InputBits key,InputBits other,
            SourceActualNeutralFrame owner,SourceActualNeutralFrame peer)
        {
            var chain=Data.Chain!;
            var r=Data.Recovery!;
            if(r.RetiredFrame<0 || r.ReturnFrame<=r.RetiredFrame || chain.Forward<=r.ReturnFrame ||
               r.Cursor is not {ThrowImmune:0,AllImmune:0} || Data.Helper!=null || Data.Effects!=null ||
               Data.Contact is not {Paid:true,Guarded:false} || Data.Pause!=0 || Data.Tint!=0 ||
               Data.Protected!=0 || Data.MoveTime!=0 || owner.Power is <0 or >=1000 ||
               owner.State!=20 || owner.Time!=tick-chain.Forward || tick-chain.Forward>14 ||
               chain.Attempt==null && tick-chain.Forward!=1)
                throw new ArgumentException("Unsettled source command prefix.");

            // Do not mutate the paid cast's command, timing, or child identity.
            // Reuse its recognizer with a fresh input cursor. Even without
            // stock, both the authored command and the X edge must reach -1.
            var retry=chain.Attempt??new SourceCommandRetry(owner.Power);
            var cursor=new SourcePublicCast(Data.StartPower,chain.Forward,retry.Turn,retry.Press);
            var commands=Sample(key,owner.Facing,ref cursor);
            bool walking=other!=0;
            if(walking && (other!=(peer.Facing>0?InputBits.Right:InputBits.Left) ||
                    chain.PeerForward!=tick-1 || peer.State!=20 || cursor.Turn>=0) ||
               cursor.Press>=0 && (peer.State!=0 || peer.VelocityX!=0 || !commands.Contains(body.Command)))
                throw new ArgumentException("Unsupported movement during command release.");
            Data=Data with{Chain=chain with{
                Attempt=retry with{Turn=cursor.Turn,Press=cursor.Press},
                PeerForward=walking?tick:chain.PeerForward}};
            return (commands,walking?["holdfwd"]:[]);
        }

        private void CommitRetry(SourceActualNeutralFrame owner,SourceActualNeutralFrame peer)
        {
            var chain=Data.Chain!;
            var retry=chain.Attempt!;
            // Inspect the result of the real ordered controller pass. Never
            // synthesize a start request, a selected state or an attack.
            if(retry.Press!=tick || owner.Power!=retry.Meter || peer.State!=0 ||
               owner.Attack is not {HitDefActive:true} attack || attack.EntryFrame!=tick || attack.ActivatedFrame!=tick ||
               owner.State!=200 && !(chain.Close!=null && owner.State==205) || owner.Time!=1 || owner.PreviousState!=0 ||
               trace.requests.Count(r=>r.Seat==seat && r.Kind=="start" && r.State==owner.State)!=1 ||
               Data.Helper!=null || Data.Pause!=0 || Data.Effects!=null)
                throw new ArgumentException("Unproved result of the second source command.");
            Data=Data with{Chain=chain with{Ready=tick,
                Close=chain.Close==null?null:new(owner.State,owner.PositionX,peer.PositionX)}};
        }
    }
}
