namespace NewKOF.BattleCore.Combat;

/// <summary>Explicit HitDef identity and controller execution ticks on the effective move clock.</summary>
public sealed class HitDefExecution
{
    public HitDefExecution(string identity, IReadOnlyList<int> ticks, bool onlyWhileUnconfirmed = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identity);
        ArgumentNullException.ThrowIfNull(ticks);
        if (ticks.Count == 0 || ticks.Any(t => t < 0) || ticks.Distinct().Count() != ticks.Count)
            throw new ArgumentException("HitDef execution requires unique nonnegative ticks.", nameof(ticks));
        Identity = identity;
        OnlyWhileUnconfirmed = onlyWhileUnconfirmed;
        Ticks = Array.AsReadOnly(ticks.Order().ToArray());
    }
    public string Identity { get; }
    public bool OnlyWhileUnconfirmed { get; }
    public IReadOnlyList<int> Ticks { get; }
}
