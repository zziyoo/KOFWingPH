using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // Observed movement domain in input samples. These are neither CMD
    // windows nor distances. The previous push must be independently valid.
    private const int ConcurrentSamples=2;
    private const int ShortestWithdrawal=9,LongestWithdrawal=20;

    internal static bool ValidWithdrawal(SourceBackRun run,int walk,int frame)=>
        run.Earlier==null && run.Press>walk && run.Press<frame &&
        (run.Release==-1 ? frame-run.Press<=LongestWithdrawal :
            run.Release<frame && run.Release-run.Press is >=ShortestWithdrawal and <=LongestWithdrawal);

    // Capture only the physical edges after validation of the previous
    // state. Do not use the following pose, distance or eventual hit.
    internal SourcePublicCast SampleWithdrawal(SourcePublicCast cast,SourceActualNeutralFrame left,
        SourceActualNeutralFrame right,FrameInput keys)
    {
        var chain=cast.Chain!;
        var sequence=chain.Sequence!;
        var run=sequence.Withdrawal;
        int start=sequence.Neutral!.End;
        var walker=HasQuietSource?left:right;
        var peer=HasQuietSource?right:left;
        var forward=walker.Facing==1?InputBits.Right:InputBits.Left;
        var key=HasQuietSource?keys.Player1:keys.Player2;
        var other=HasQuietSource?keys.Player2:keys.Player1;
        int t=keys.Frame;
        bool held=other==forward;
        if(!held && run==null)return cast;
        if(sequence.Last!.Frame>=start || run is {Release:>=0})
        {
            if(held)throw new ArgumentException("Repeated post-push withdrawal.");
            return cast;
        }
        if(!sequence.CanGroundSeparation || sequence.Push==null && run==null ||
           walker.Pursuit?.Run is not {Far.ActiveTick:>0,Impact:null,Body.Previous:101} ||
           run==null && (walker.State!=20 || peer is not {State:0,VelocityX:0}) ||
           run!=null && peer is not {State:20,Animation:21} ||
           key!=0 && (key!=forward || run!=null && t-run.Press>=ConcurrentSamples) ||
           other!=0 && !held)
            throw new ArgumentException("Unlinked competing ground motion.");
        run??=new(t,-1,null);
        if(!held)run=run with{Release=t};
        if(!ValidWithdrawal(run,start,t+1))
            throw new ArgumentException("Outside measured withdrawal interval.");
        return cast with{Chain=chain with{Sequence=sequence with{Withdrawal=run}}};
    }
}
