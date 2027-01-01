using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;

namespace NewKOF.BattleCore.Simulation;

public sealed record SourceTrainingModeInput(K Left,K Right);
public sealed record SourceTrainingPreparationFrame(int Phase,SourceImportedRoundCursor After,IReadOnlyList<SourceImportedHelperSound> Sounds);
public sealed partial class SourceImportedRoundProgram
{
    /// <summary>A bounded training-mode preparation, not the native match intro.
    /// The five neutral pre-configuration ticks and explicit confirmation are host
    /// schedule choices; actual scripts, helper commands and RNG execute unchanged.
    /// The result enters the live metered host with that same exact dynamic world.</summary>
    public SourceImportedRoundCursor PrepareTrainingRound(float leftX,float rightX,int seed,int leftPalette,int rightPalette,
        IReadOnlyList<SourceTrainingModeInput> modeInputs,Action<SourceTrainingPreparationFrame>? observe=null)
    {
        Need(leftPalette is >=1 and <=12&&rightPalette is >=1 and <=12,"Invalid selected training palette.");
        Need(modeInputs is {Count:>=1 and <=300},"Invalid training mode input length.");
        const K allowed=K.Up|K.Down|K.Left|K.Right|K.Start;
        Need(modeInputs.All(x=>x!=null&&((x.Left|x.Right)&~allowed)==0)&&
            (modeInputs[^1].Left.HasFlag(K.Start)||modeInputs[^1].Right.HasFlag(K.Start))&&
            modeInputs.Take(modeInputs.Count-1).All(x=>!((x.Left|x.Right).HasFlag(K.Start))),"Invalid preparation command or confirmation.");
        var c=BeginWithPalettes(leftX,rightX,seed,0,0,leftPalette,rightPalette);
        void Advance(int phase,SourceTrainingModeInput raw)
        {
            var l=Actor(0,c.Left,c.Pair.Explods);var r=Actor(1,c.Right,c.Pair.Explods);
            var lf=LiveFacts(0,c) with{RoundState=phase,SharedRandom=c.Pair.Random};
            var rf=LiveFacts(1,c) with{RoundState=phase,SharedRandom=c.Pair.Random};
            var result=_pair.Step(c.Pair,l,r,new(raw.Left,c.Left.Action.Facing),new(raw.Right,c.Right.Action.Facing),lf,rf);
            Need(result.Status==SourceUnifiedRootStatus.Advanced,$"Training preparation phase {phase} frame {c.Left.Action.Frame}: {result.Reason}");
            var roots=new[]{result.Left!,result.Right!};
            // Some native command/AI helpers declare MoveType A but have no HitDef.
            // Admit their actual noncombat frame only, not active hits, transfers or projectiles.
            static bool Noncombat(SourceActionStep step)=>step.After.ActiveHit==null&&step.After.CurrentHit==null&&step.After.ActiveReversal==null&&
                step.Effects.All(e=>e.Kind is not ("projectile" or "reversaldef" or "targetstate" or "targetlifeadd" or "superpause" or "pause")&&
                    (e.Kind!="hitdef"||e.Values.GetValueOrDefault("attr").Text==""));
            Need(roots.All(root=>root.Positive is {} pos&&!pos.Destroyed&&pos.After.State==0&&pos.After.Y==0&&Noncombat(pos)&&pos.After.Execution.MoveType=="I")&&
                result.After.Left.Action.X==leftX&&result.After.Right.Action.X==rightX&&
                (result.After.Helpers?.Instances??[]).All(h=>h.Cursor.ActiveHit==null&&h.Cursor.CurrentHit==null&&h.Cursor.ActiveReversal==null)&&
                (result.HelperSteps??[]).All(h=>Noncombat(h.Action)), $"Unproved training preparation attack or movement phase={phase} frame={c.Left.Action.Frame} roots={string.Join(';',roots.Select(x=>$"{x.Positive?.After.State}/{x.Positive?.After.X}/{x.Positive?.After.Y}/{x.Positive?.After.Execution.MoveType}/{x.Positive?.After.CurrentHit!=null}/{x.Positive?.After.ActiveHit!=null}"))} helpers={string.Join(';',(result.After.Helpers?.Instances??[]).Select(h=>$"{h.Birth.SourceId}/{h.Cursor.State}/{h.Cursor.Execution.MoveType}/{h.Cursor.ActiveHit!=null}"))}.");
            IReadOnlyList<SourceCandidateHitBySlot>? Masks(int seat)=>SourceCandidateHitBySlot.Advance(seat==0?c.LeftHitBy:c.RightHitBy,
                (roots[seat].Negative?.HitByWrites??[]).Concat(roots[seat].Selection?.HitByWrites??[]).Concat(roots[seat].Positive!.Effects));
            c=c with{Pair=result.After,LeftHitBy=Masks(0),RightHitBy=Masks(1)};
            c.Validate();
            var sounds=(result.HelperSteps??[]).SelectMany(h=>h.Action.Effects.Where(e=>e.Kind=="playsnd").Select(e=>new SourceImportedHelperSound(h.Birth.Seat,h.Birth.NativeId,h.Birth.InstanceId,h.Birth.ActionOwner,e))).ToArray();
            observe?.Invoke(new(phase,c,sounds));
        }
        for(int n=0;n<5;n++)Advance(0,new(K.None,K.None));
        foreach(var raw in modeInputs)Advance(1,raw);
        Advance(1,new(K.None,K.None));
        Advance(2,new(K.None,K.None));Advance(2,new(K.None,K.None));
        Need(c.Left.Action.Control&&c.Right.Action.Control&&!c.Pair.MusicSuppressed,"Unproved prepared standing control.");
        c=c with{Continuity=new(_programs[0].Actions.Profile.Life,_programs[1].Actions.Profile.Life,[],default,default),
            Guard=new(new(false,false,false),new(false,false,false)),
            Directional=true,Pushing=true,CornerPushing=true,AirborneMovement=true,
            Meters=SourceImportedRoundMeters.Begin(c.Left.Action.Frame,_programs[0].Actions.Profile,_programs[1].Actions.Profile)};
        c.Validate();return c;
    }
}
