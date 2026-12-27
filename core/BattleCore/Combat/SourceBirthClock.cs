using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Exact non-repeating AnimElem = N controller in a stationary root StateDef.
/// Durations are the original AIR prefix up to and including that element.
/// The owning branch, global clock and asset lifetime must link separately.
/// </summary>
public sealed class SourceBirthClock
{
    public int State { get; }
    public int Animation { get; }
    public IReadOnlyList<int> Durations { get; }
    public int X { get; }
    public int Y { get; }
    public bool IgnoreHitPause { get; }
    [JsonIgnore] internal int Tick { get; }

    internal SourceBirthClock(int state, int animation, int[] durations, int x, int y, bool ignoreHitPause)
    {
        if (state is < 0 or > 999999999 || animation is < 0 or > 999999999 ||
            durations.Length is < 1 or > 1024 || x is < -1000000 or > 1000000 || y is < -1000000 or > 1000000)
            throw new ArgumentException("Invalid Helper birth clock or offset.");
        for (int i = 0; i < durations.Length; i++)
        {
            if (i == durations.Length - 1 && durations[i] == -1) break;
            if (durations[i] is < 1 or > 3600) throw new ArgumentException("Invalid Helper birth AIR prefix.");
            if (i < durations.Length - 1) Tick += durations[i];
        }
        State = state;
        Animation = animation;
        Durations = Array.AsReadOnly((int[])durations.Clone());
        X = x;
        Y = y;
        IgnoreHitPause = ignoreHitPause;
    }

    internal bool Accepts(SourceBirthInvocation call) =>
        call.State == State && call.Animation == Animation && call.Tick == Tick &&
        call.X == X && call.Y == Y && call.Facing == 1;

    internal void ValidateLink(SourceControllerProgram program, int site)
    {
        // A coincidentally identical site number in another branch is insufficient.
        if (State != program.State || Animation != program.Animation || program.FrameStarts.Count < Durations.Count)
            throw new ArgumentException("Birth clock refers to another root AIR.");
        int start = 0;
        for (int i = 0; i < Durations.Count; i++)
        {
            if (program.FrameStarts[i] != start) throw new ArgumentException("Root AIR prefix changed.");
            start += Durations[i];
        }

        static bool Token(JsonElement e, string kind, string value) =>
            e.GetProperty("kind").GetString() == kind && e.GetProperty("value").GetString() == value;
        static bool Number(JsonElement e, int value) => Token(e, "number", value.ToString(CultureInfo.InvariantCulture));
        var controllers = program.Controllers.Where(c => c.Kind == "helper" && Number(c.Values["site"], site)).ToArray();
        if (controllers is not [var c] || c.Persistent != 0 || c.IgnoreHitPause != IgnoreHitPause ||
            !Number(c.Values["x"], X) || !Number(c.Values["y"], Y) || !Number(c.Values["facing"], 1) ||
            !Token(c.Condition, "binary", "=") ||
            c.Condition.GetProperty("args").EnumerateArray().ToArray() is not [var left, var right] ||
            !Token(left, "symbol", FormattableString.Invariant($"animelemtime({Durations.Count})")) || !Number(right, 0))
            throw new ArgumentException("Root Helper trigger or operands differ from the selected birth.");
    }
}

internal readonly record struct SourceBirthInvocation(int State, int Animation, int Tick, int X, int Y, int Facing);

public sealed partial class SourceObjectPlan
{
    // Project only the exact site reached in an already selected branch. This
    // does not dispatch state 180, construct a move or make a roster executable.
    internal IEnumerable<SourceActionCreation> ProjectSelectedBirths(int seat, FighterState owner, int state,
        int animation, int tick, bool hitPause, bool fired)
    {
        if (fired) yield break;
        foreach (var rule in _rules)
        {
            if (rule.OwnerSeat != seat || rule.BirthClock is not { } clock ||
                hitPause && !clock.IgnoreHitPause) continue;
            var call = new SourceBirthInvocation(state, animation, tick, clock.X, clock.Y, 1);
            if (clock.Accepts(call))
                yield return SourceActionCreation.AtSite(seat, rule.RootMoveId!, rule.ControllerSite!.Value,
                    owner, 0, 0, call);
        }
    }
}
