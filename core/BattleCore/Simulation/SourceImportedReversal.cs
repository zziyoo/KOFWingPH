using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.Simulation;

/// <summary>A zero-damage root ReversalDef contact against an active authored
/// HitDef. Both source actors retain their states and receive native hitpause.</summary>
public sealed record SourceImportedReversalReceipt(int Frame,int CounterSeat,string CounterOwner,string TargetOwner,
    int CounterStarted,SourceActionEffect Counter,int TargetStarted,SourceActionEffect Target,int CounterFreeze,int TargetFreeze)
{
    internal bool Valid=>Frame>=0&&CounterSeat is 0 or 1&&CounterOwner.Length==64&&TargetOwner.Length==64&&
        CounterStarted>=0&&TargetStarted>=0&&CounterStarted<=Frame&&TargetStarted<=Frame&&
        Counter is {Kind:"reversaldef",State:>=0,Site:>=0,Time:>=0}&&Target is {Kind:"hitdef",State:>=0,Site:>=0,Time:>=0}&&
        CounterFreeze is >=0 and <=3600&&TargetFreeze is >=0 and <=3600;
    internal int Freeze(int seat,int frame)=>Math.Max(0,(seat==CounterSeat?CounterFreeze:TargetFreeze)-(frame-Frame-1));
    internal static bool Matches(SourceActionEffect counter,SourceActionEffect target)
    {
        if(!counter.Values.TryGetValue("reversal.attr",out var mask)||!target.Values.TryGetValue("attr",out var attr)||
            mask.Text is not string maskText||attr.Text is not string targetText)return false;
        var m=maskText.Split(',');var a=targetText.Split(',');
        return m.Length>=2&&a.Length==2&&a[0].Any(m[0].Contains)&&a[1].Length==2&&m.Skip(1).Any(x=>x.Length==2&&x[1]==a[1][1]&&(x[0]=='A'||x[0]==a[1][0]));
    }
}

/// <summary>Root HitDef with P flag cancelled an enemy projectile against its
/// Clsn2. This is cancellation, not reflection, and awards no MoveContact.</summary>
public sealed record SourceImportedRootProjectileCancel(int Frame,int Seat,string Owner,int ProjectileInstance,int ProjectileSeat,
    SourceActionEffect Hit,int Started)
{
    internal bool Valid=>Frame>=0&&Seat is 0 or 1&&ProjectileSeat==1-Seat&&Owner.Length==64&&ProjectileInstance>0&&
        Started>=0&&Started<=Frame&&Hit is {Kind:"hitdef",State:>=0,Site:>=0,Time:>=0}&&
        Hit.Values.TryGetValue("hitflag",out var flag)&&flag.Text?.Contains('P')==true;
}
