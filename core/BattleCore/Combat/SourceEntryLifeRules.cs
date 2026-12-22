namespace NewKOF.BattleCore.Combat;

/// <summary>Ordinary 1v1 opening options. Team hosts cannot manufacture this context.</summary>
public sealed record SourceEntryLifeRules(bool RedLifeEnabled=false,bool LifeShare=false);
