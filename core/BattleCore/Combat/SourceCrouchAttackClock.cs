namespace NewKOF.BattleCore.Combat;

/// <summary>Committed authored attack cursor; no native observation is an input to its clock.</summary>
public sealed record SourceCrouchAttackCursor(int State,int Time,int Anim,int Air,string Move,int Facing,int[] Once);
/// <summary>Remaining external boundaries: ordered negative bank/RNG, input owner,
/// peer move, hit/contact and pause. Not a collision/payment scheduler.</summary>
public sealed record SourceCrouchAttackExternal(int Seed,SourceOpeningBank Bank,int Config0,int RoundState,string PeerMove,
    bool Hitpause,int Contact,int Hit,int Guarded,int Reversed);
public sealed record SourceCrouchAttackStep(SourceCrouchAttackCursor? Attack,SourceAuthoredPostureCursor? Posture,
    SourceGroundNormalResult Body);

/// <summary>Scoped crouching normal positive-state attack clock. Starts only
/// from Q192's admitted owned selection, preserves body-local persistence and
/// distinct frozen ticks, and hands a real source return into authored posture.</summary>
public sealed class SourceCrouchAttackClock(SourceCrouchNormalSelector selector,SourceGroundNormalBodyProgram body,SourceAuthoredPostureHost posture)
{
    private static void Require(bool condition,string why)=>SourceOrderedActorQueue.Require(condition,why);
    public SourceCrouchAttackCursor? Begin(SourceCrouchSelectorFacts facts,int facing)
    {
        Require(facing is -1 or 1,"Unproved entry facing");
        var picked=selector.Select(facts);
        if(picked==null)return null;
        var result=new SourceCrouchAttackCursor(picked.State,0,picked.State,0,"A",facing,[]);
        Validate(result);
        return result;
    }
    public void Validate(SourceCrouchAttackCursor c)
    {
        Require(c.State is 400 or 410 or 430 or 440&&c.Anim==c.State&&c.Time>=0&&c.Time==c.Air&&c.Move is "A" or "I"&&
            c.Facing is -1 or 1&&c.Once!=null&&c.Once.Distinct().Count()==c.Once.Length&&c.Once.All(x=>x is 4 or 5),
            "Unproved authored normal cursor");
        _=body.AnimTime(c.Anim,c.Air);
        Require(c.Time!=0||c.Move=="A"&&c.Once!.Length==0,"Unproved source attack entry cursor");
    }
    public SourceCrouchAttackStep Step(SourceCrouchAttackCursor c,SourceCrouchAttackExternal f)
    {
        Validate(c);
        var input=new SourceGroundNormalInput(c.State,c.Time,c.Anim,c.Air,c.Move,c.Facing,
            f.Seed,f.Bank,f.Config0,f.RoundState,f.PeerMove,f.Hitpause,f.Contact,f.Hit,f.Guarded,f.Reversed,c.Once);
        var result=body.Run(input);
        if(result.ReturnRequested)
        {
            Require(!f.Hitpause&&result.State==11&&result.Move=="I","Unproved source posture handoff");
            return new(null,posture.ResumeCrouchAttack(result,c.Facing),result);
        }
        Require(result.State==c.State&&result.Anim==c.Anim&&result.Air==c.Air,"Unproved intra-attack transition");
        // The collision may install a pause at the end of an otherwise active
        // tick. Whether this body's clocks advance is the entry pause, not an
        // observed post-collision pause counter.
        int advance=f.Hitpause?0:1;
        var next=new SourceCrouchAttackCursor(result.State,checked(c.Time+advance),result.Anim,
            checked(result.Air+advance),result.Move,c.Facing,result.Once);
        Validate(next);
        return new(next,null,result);
    }
}
