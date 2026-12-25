namespace NewKOF.BattleCore.Combat;

/// <summary>Immutable, explicitly imported DEF identity for one bound root.
/// This first domain admits ASCII comparisons within a two-root FightRoster;
/// it is not a display name or a dynamic P2/EnemyNear selector.</summary>
public sealed class SourceRootIdentity
{
    public string FighterId {get;}
    public string Name {get;}
    public string AuthorName {get;}
    public SourceRootIdentity(string fighterId,string name,string authorName)
    {
        if(!SourceObjectDefinition.ValidId(fighterId) || !ValidText(name) || !ValidText(authorName))
            throw new ArgumentException("Unproved source root identity.");
        FighterId=fighterId;Name=name;AuthorName=authorName;
    }
    internal static bool ValidText(string? value)=>value is not null && value.Length<=128 &&
        value.All(c=>c is >= ' ' and <= '~' && c is not ('"' or ';' or '\\'));
    internal static bool ValidSelector(string? value)=>value is "self.name" or "self.authorname" or "enemy.name" or "enemy.authorname";
    internal bool Matches(string selector,string literal)
    {
        if(!ValidSelector(selector) || !ValidText(literal))throw new InvalidOperationException("Unvalidated source identity predicate.");
        string actual=selector.EndsWith(".name",StringComparison.Ordinal)?Name:AuthorName;
        return string.Equals(actual,literal,StringComparison.OrdinalIgnoreCase);
    }
}
