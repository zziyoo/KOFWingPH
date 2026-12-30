namespace NewKOF.BattleCore.Combat;

public sealed record SourceTerryGroundRootCursor(int Subject,SourceTerryGroundPostureCursor Motion,SourceTerryGroundDetectorCursor Detector,
    SourceCrouchRootBankChain.QuietCarry[] Banks,int Seed);
public sealed record SourceTerryGroundRootReceipt(SourceCrouchRootBankFacts Facts,SourceCrouchRootBankReceipt Negative,SourceCrouchRootBankChain.QuietCarry Carry);
public sealed record SourceTerryGroundRootStep(SourceTerryGroundPostureStep Motion,SourceTerryGroundRootReceipt[] Roots,SourceTerryGroundRootCursor? Next);

/// <summary>Compose the original grounded motion, physical detector, and quiet
/// negative banks in native seat order. Only the original F308 initial frontier
/// is exterior; unknown bank slots stay masked. Opt-in evidence domain only.</summary>
public sealed class SourceTerryGroundRootProgram
{
    readonly SourceTerryGroundDetector _detector;
    readonly SourceTerryGroundPostureProgram _motion;
    readonly SourceCrouchRootBankChain _bank;
    readonly byte[] _opening;
    static void Need(bool v,string why)=>SourceOrderedActorQueue.Require(v,why);
    public SourceTerryGroundRootProgram(SourceTerryGroundDetector detector,SourceTerryGroundPostureProgram motion,SourceCrouchRootBankChain bank,byte[] opening,byte[] posture)
    {
        _detector=detector;_motion=motion;_bank=bank;_opening=opening.ToArray();
        _bank.ProveQuietContinuation(_opening);
        // The pinned posture authority admits only velocity, animation and
        // state transitions. Its state 12 goes to state 0 with no bank writer.
        _=SourceAuthoredPostureBodyProgram.Parse(posture);
    }
    public SourceTerryGroundRootCursor Begin(SourceTerryGroundDetectorCursor detector,int subject,SourceTerryJumpPose seat0,SourceTerryJumpPose seat1,
        SourceCrouchRootBankChain.QuietCarry bank0,SourceCrouchRootBankChain.QuietCarry bank1,int seed)
    {
        Need(subject is 0 or 1&&seat0.Facing==1&&seat1.Facing==-1&&detector.Commands.Tick==309&&detector.Queue.Tick==309&&
            bank0.Vars.Length==60&&bank1.Vars.Length==60&&bank0.Floats.Length==40&&bank1.Floats.Length==40&&
            bank0.Vars.All(v=>v.HasValue)&&bank1.Vars.All(v=>v.HasValue)&&bank0.Floats.All(v=>v.HasValue)&&bank1.Floats.All(v=>v.HasValue)&&
            bank0.Seed==seed&&bank1.Seed==seed&&seed>0&&seed<int.MaxValue,"Unproved initial ground root frontier");
        return new(subject,_motion.Begin(subject==0?seat0:seat1,subject==0?seat1:seat0),detector,[bank0,bank1],seed);
    }
    static SourceCrouchOpeningInput Domain(int physical,int human)=>new(physical,human,0,0,6,2);
    static SourceCrouchOpeningInput Proven(int physical,SourceCrouchRootBankChain.QuietCarry c)
    {
        Need(c.Vars[59] is -1 or 0&&c.Vars[55]==0&&c.Vars[10]==0&&c.Vars[57]==6,"Unproved computed motion bank values");
        return new(physical,c.Vars[59]!.Value,c.Vars[55]!.Value,c.Vars[10]!.Value,c.Vars[57]!.Value,2);
    }
    static SourceCrouchRootBankFacts Facts(SourceTerryJumpPose a,SourceTerryJumpPose p,SourceCrouchRootBankChain.QuietCarry prior,int seed,string[] commands)
        =>new(a.State,a.Previous,a.Time,a.Animation,a.AnimTime,a.Type,a.Move,a.Control,a.Facing,a.X,a.Y,a.Vx,a.Vy,a.Life,a.Power,seed,
            prior.Vars.Select(v=>v??0).ToArray(),prior.Floats.Select(v=>v??0).ToArray(),p.State,p.Time,p.Type,p.Move,p.Control,p.Life,p.X,p.Y,p.Vy,commands,
            prior.Vars.Select(v=>v.HasValue).ToArray(),prior.Floats.Select(v=>v.HasValue).ToArray());
    public SourceTerryGroundRootStep Step(SourceTerryGroundRootCursor c,int keys0,int keys1)
    {
        Need(c.Subject is 0 or 1&&c.Motion.InitialActor.Facing==(c.Subject==0?1:-1)&&c.Motion.InitialPeer.Facing==-c.Motion.InitialActor.Facing&&c.Banks.Length==2&&c.Detector.Commands.Tick==309+c.Motion.Elapsed&&
            c.Banks.All(x=>x.Vars.Length==60&&x.Floats.Length==40&&x.Vars[59] is -1 or 0)&&
            c.Seed==c.Banks[1].Seed,"Unproved ground root carry");
        int[] keys=[keys0,keys1];var d=_detector.Step(c.Detector,keys0,keys1,2);
        Need(c.Subject==0?keys1==0:keys0==0,"Unproved moving peer");
        // Source domain preview yields chronological poses without native observations.
        // Independently computed banks below must prove every preview operand.
        var proposed=new SourceTerryGroundPostureInput(Domain(keys[c.Subject],d.Seats[c.Subject].Human),Domain(keys[1-c.Subject],d.Seats[1-c.Subject].Human));
        var preview=_motion.Step(c.Motion,proposed);
        SourceTerryGroundPostureActorStep[] motion=c.Subject==0?[preview.Actor,preview.Peer]:[preview.Peer,preview.Actor];
        var receipts=new SourceTerryGroundRootReceipt[2];
        var carries=new SourceCrouchRootBankChain.QuietCarry[2];
        int seed=c.Seed;
        for(int seat=0;seat<2;seat++){
            var prior=c.Banks[seat];
            Need(prior.Vars[59]==d.Seats[seat].PriorHuman,"Computed root human latch disagrees");
            // Seat 0 reads last committed seat 1, seat 1 reads this tick's
            // computed seat 0 action before pair collision/end.
            var peer=seat==0?motion[1].Command:motion[0].Action;
            var facts=Facts(motion[seat].Prepared,peer,prior,seed,d.Seats[seat].Commands);
            var neg=_bank.ExecuteGroundPosture(facts,seat==0?c.Banks[1]:carries[0]);
            var carry=_bank.ContinueQuietBank(facts,neg,d.Seats[seat].Write,_opening);
            Need(carry.Vars[59]==d.Seats[seat].Human&&neg.Life==facts.Life&&neg.Power==facts.Power,$"Root quiet bank disagrees F{309+c.Motion.Elapsed} seat {seat}: human {carry.Vars[59]}/{d.Seats[seat].Human}, life {neg.Life}/{facts.Life}, power {neg.Power}/{facts.Power}, maybe3 {string.Join(',',neg.Maybe3)}, maybe2 {string.Join(',',neg.Maybe2)}");
            seed=carry.Seed;receipts[seat]=new(facts,neg,carry);carries[seat]=carry;
        }
        var input=new SourceTerryGroundPostureInput(Proven(keys[c.Subject],carries[c.Subject]),Proven(keys[1-c.Subject],carries[1-c.Subject]));
        Need(input==proposed,"Ground preview and verified banks disagree");
        var result=_motion.Step(c.Motion,input);
        return new(result,receipts,result.Next==null?null:new(c.Subject,result.Next,d.Next,carries,seed));
    }
}
