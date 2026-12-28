namespace NewKOF.BattleCore.State;

// The engine stores a pending Pause as the bitwise complement of the
// requested duration. When applied the buffer keeps its non-negative value.
// The match timer reads the previous Remaining before action preparation.
public sealed record SourceGlobalPause(int Remaining=0,int Buffer=0,int Issuer=0,bool Background=false,
    int Frozen=0,int Requests=0)
{
    public SourceGlobalPause Prepare()
    {
        int next=Buffer<0?~Buffer:Math.Max(0,Remaining-1);
        return this with{Remaining=next,Buffer=Buffer<0?next:Buffer,Frozen=Frozen+(next>0?1:0)};
    }

    public SourceGlobalPause Schedule(int player,int stateOwner,int duration,bool background=true)
    {
        if(player is not(0 or 1)||stateOwner is not(0 or 1)||duration<0)
            throw new ArgumentException("Invalid source pause request.");
        if(~duration>=Buffer&&player!=Issuer&&player==stateOwner)return this;
        return this with{Issuer=player,Buffer=~duration,Background=background,Requests=checked(Requests+1)};
    }

    // Actor allowances count down only during global pause. Helpers born
    // without an initial command list have a separate first action slot.
    public (bool Frozen,int MoveTime) Actor(int moveTime,bool prepared=true)
    {
        if(!prepared||Remaining==0)return (false,moveTime);
        return (moveTime==0,moveTime>0?moveTime-1:moveTime);
    }
}

// Projectile.tick consumes positive allowances on every active motion
// tick, unlike Char.actionPrepare. A global freeze also suspends hitpause.
// No projectile is fabricated for a state which does not emit one.
public readonly record struct SourceProjectileClock(int Time,int RemoveTime,int MissTime,int PauseMoveTime,int HitPause)
{
    public bool FreezeFlag { get; init; }
    public bool Frozen(SourceGlobalPause pause)=>pause.Remaining>0&&PauseMoveTime is 0 or < -1;

    // Projectile.update decides motion before Projectile.tick clears the
    // previous hitpause flag. The first active tick can advance time in place.
    public bool CanMove(SourceGlobalPause pause)=>!Frozen(pause)&&HitPause<=0&&!FreezeFlag;

    public SourceProjectileClock Step(SourceGlobalPause pause)
    {
        if(Frozen(pause))return this;
        if(HitPause>0)return this with{HitPause=HitPause-1,FreezeFlag=true};
        static int Tick(int value)=>value>0?value-1:value;
        return this with{Time=checked(Time+1),RemoveTime=Tick(RemoveTime),
            MissTime=Tick(MissTime),PauseMoveTime=Tick(PauseMoveTime),FreezeFlag=false};
    }
}
