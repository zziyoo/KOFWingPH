namespace NewKOF.BattleCore.State;

/// <summary>Retained effects of the admitted own-root opening LifeSet pass.
/// This domain does not supply combat-period native GetHitVar or WinType.</summary>
public sealed record SourceEntryLifeState(int RedLife,bool KnockedOut,int GetHitPlayerNo,int WinType,int LastHitter,bool RedLifeEnabled,bool LifeShare)
{
    internal static SourceEntryLifeState Birth(int life,bool red,bool share)=>new(life,false,-2,0,-1,red,share);
    internal void Validate(int maximum){
        if(RedLife<0 || RedLife>maximum || KnockedOut || GetHitPlayerNo!=-2 || WinType is not (0 or 6) || LastHitter is not (-2 or -1))
            throw new ArgumentException("Invalid bounded opening life effects.");
    }
    internal static void ValidateRound(BattleState state){
        if(!state.Fighters.Any(f=>f.SourceEntryLife is not null))return;
        if(state.Fighters.Any(f=>f.SourceEntryLife is null) ||
            state.Fighters.Select(f=>(f.SourceEntryLife!.RedLifeEnabled,f.SourceEntryLife.LifeShare)).Distinct().Count()!=1)
            throw new ArgumentException("Incomplete or inconsistent indexed opening life effects.");
        foreach(var f in state.Fighters)f.SourceEntryLife!.Validate(f.MaxHealth);
        bool pending=state.Fighters.Any(f=>f.PendingNativeRoundAir.HasValue);
        if(state.Fighter(1).SourceEntryLife!.LastHitter!=-1 ||
            pending && state.Fighters.Any(f=>f.SourceEntryLife!.WinType!=0 || f.SourceEntryLife.LastHitter!=-1 || f.SourceEntryLife.RedLife!=f.Health))
            throw new ArgumentException("Impossible indexed opening life history.");
    }
}
