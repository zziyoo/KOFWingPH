using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Explicit isolated presentation selection, never a combat command or a native global RNG.</summary>
public sealed record SourceWinnerSelectorRow(string Branch,InputBits Button,bool Edge,
    int? RandomModulo=null,int? RandomEquals=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? Command=null);

public sealed class SourceWinnerSelector
{
    public int Seat { get; }
    public IReadOnlyList<RoundEndReason> FinishKinds { get; }
    public int InputOpenTick { get; }
    public int DecisionTick { get; }
    public string InitialBranch { get; }
    public IReadOnlyList<SourceWinnerSelectorRow> Rows { get; }
    internal InputBits Buttons { get; }
    internal bool UsesNamedCommands=>Rows.Any(r=>r.Command is not null);
    internal HashSet<string> Branches()=>Rows.Select(r=>r.Branch).Append(InitialBranch).ToHashSet(StringComparer.Ordinal);

    public SourceWinnerSelector(int seat,IEnumerable<RoundEndReason> finishKinds,int inputOpenTick,int decisionTick,
        string initialBranch,IEnumerable<SourceWinnerSelectorRow> rows)
    {
        var finishes=finishKinds.Take(3).Order().ToArray();
        var steps=rows.Take(17).ToArray();
        if(seat is not (0 or 1) || inputOpenTick<0 || decisionTick<inputOpenTick ||
            decisionTick>SourceObjectSpawnRule.MaxWinnerFrames-2 || !SourceObjectDefinition.ValidId(initialBranch) ||
            finishes.Length is <1 or >2 || finishes.Distinct().Count()!=finishes.Length ||
            finishes.Any(f=>f is not (RoundEndReason.Knockout or RoundEndReason.TimeOver)) ||
            steps.Length is <1 or >16 || steps.Any(r=>r is null || !SourceObjectDefinition.ValidId(r.Branch) ||
                r.Button is not (InputBits.LightPunch or InputBits.LightKick or InputBits.HeavyPunch or InputBits.HeavyKick) ||
                r.RandomModulo.HasValue!=r.RandomEquals.HasValue ||
                r.RandomModulo is int divisor && (divisor<2 || divisor>1000 || r.RandomEquals!.Value<0 || r.RandomEquals>=divisor)))
            throw new ArgumentException("Invalid winner selector shape, result, clock, input or random domain.");
        if(steps.Any(r=>r.Command is not null) && (inputOpenTick<1 ||
            finishes.Length!=1 || finishes[0]!=RoundEndReason.Knockout ||
            steps.Any(r=>r.Command is {} cmd && (r.Edge || cmd.Length is <1 or >64 ||
                string.IsNullOrWhiteSpace(cmd) || cmd!=cmd.Trim() || cmd.Any(c=>!char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.' or ' ')))) ||
            steps.Where(r=>r.Command is not null).GroupBy(r=>r.Command,StringComparer.Ordinal)
                .Any(g=>g.Select(r=>r.Button).Distinct().Count()!=1)))
            throw new ArgumentException("Named winner CMD requires a consistent physical hold after a closed KO prelude.");
        Seat=seat;FinishKinds=Array.AsReadOnly(finishes);InputOpenTick=inputOpenTick;DecisionTick=decisionTick;
        InitialBranch=initialBranch;Rows=Array.AsReadOnly(steps);
        foreach(var r in steps)Buttons|=r.Button;
    }

    internal WinnerBranchState Begin(int roundNumber,int finishFrame)
    {
        // The domain is separate from battle RNG and has no seed form on the wire.
        // The same round replay has identical context; changing seats/rounds shifts the initial stream.
        ulong seed=(ulong)roundNumber*104729+(ulong)finishFrame*8191+(uint)Seat*524287;
        return new(InitialBranch,1+(int)(seed%(int.MaxValue-1UL)),0,InputBits.None);
    }

    internal WinnerBranchState Advance(WinnerBranchState state,int tick,InputBits physical)
    {
        if(tick>DecisionTick)return state;
        InputBits held=tick>=InputOpenTick ? physical&Buttons : InputBits.None;
        InputBits edges=held&~state.HeldButtons;
        string branch=state.Branch;
        int random=state.RandomState,draws=state.Draws;
        foreach(var row in Rows) {
            bool go=((row.Edge?edges:held)&row.Button)!=0;
            if(!go && held==InputBits.None && row.RandomModulo is int divisor) {
                // Park–Miller transition and bounded 0..999 mapping. Only an evaluated
                // random trigger advances this private stream; do not eagerly pre-draw.
                random=(int)((long)random*16807%int.MaxValue);draws++;
                go=(random/(int.MaxValue/1000+1))%divisor==row.RandomEquals!.Value;
            }
            if(go)branch=row.Branch;
        }
        return new(branch,random,draws,held);
    }

    internal void Validate(WinnerBranchState value,int completed,int round,int finishFrame)
    {
        int bound=Math.Min(completed,DecisionTick+1)*Rows.Count(r=>r.RandomModulo.HasValue);
        if(value.RandomState is <=0 or int.MaxValue || value.Draws<0 || value.Draws>bound ||
            (value.HeldButtons&~Buttons)!=0 || !Branches().Contains(value.Branch) ||
            completed<=InputOpenTick && value.HeldButtons!=InputBits.None ||
            completed==0 && value!=Begin(round,finishFrame))
            throw new ArgumentException("Winner selector checkpoint is outside its authored phase.");
        // The RNG state is derivable from the committed draw count; no RNG is consumed during validation.
        int valueAtCount=Begin(round,finishFrame).RandomState;
        long factor=16807;int exponent=value.Draws;
        while(exponent>0) {
            if((exponent&1)!=0)valueAtCount=(int)(valueAtCount*factor%int.MaxValue);
            factor=factor*factor%int.MaxValue;
            exponent>>=1;
        }
        if(valueAtCount!=value.RandomState)throw new ArgumentException("Winner selector random state does not match its draw count.");
    }
}
