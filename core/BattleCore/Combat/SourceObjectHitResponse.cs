using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

internal sealed record SourceObjectHitResponse(SourceObjectGetHit Data,bool KeepState=false,int? OverrideState=null);
