namespace NewKOF.BattleCore.Combat;

/// <summary>Explicit HitDef identity and controller execution ticks on the effective move clock.</summary>
public sealed class HitDefExecution
{
    public HitDefExecution(string identity, IReadOnlyList<int> ticks, bool onlyWhileUnconfirmed = false,
        bool counterUsesPreviousState = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identity);
        ArgumentNullException.ThrowIfNull(ticks);
        if (ticks.Count == 0 || ticks.Any(t => t < 0) || ticks.Distinct().Count() != ticks.Count)
            throw new ArgumentException("HitDef execution requires unique nonnegative ticks.", nameof(ticks));
        Identity = identity;
        OnlyWhileUnconfirmed = onlyWhileUnconfirmed;
        CounterUsesPreviousState = counterUsesPreviousState;
        Ticks = Array.AsReadOnly(ticks.Order().ToArray());
    }
    public string Identity { get; }
    public bool OnlyWhileUnconfirmed { get; }
    /// <summary>
    /// Source State -2 runs before the pending state change, so a tick-0 HitDef sees the previous
    /// state's counter bonus (var(5)) until the next tick. Opt-in only; false keeps prior behavior.
    /// </summary>
    public bool CounterUsesPreviousState { get; }
    public IReadOnlyList<int> Ticks { get; }
}
