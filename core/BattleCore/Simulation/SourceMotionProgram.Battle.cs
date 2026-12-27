using System.Globalization;

namespace NewKOF.BattleCore.Simulation;

/// <summary>
/// Facts at the root's -1 dispatch point, after -3 and -2. Commands contain
/// active names with each source byte preserved as its Latin-1 character.
/// ElemTimes is one-based. An unavailable element is represented by int.MinValue.
/// </summary>
public sealed record BattleQuery(int Seat, int State, string Kind, bool Ctrl, int RoundState,
    int Power, int Contact, float Dist, float Vx, int NumProj, bool HitPause,
    Dictionary<int, int> Vars, string[] Commands, int[] ElemTimes);

/// <summary>First passing CMD row. State -1 and line 0 mean no request.</summary>
public sealed record BattleChoice(int State, int Line, bool Allowed);

public sealed partial class SourceMotionProgram
{
    private static readonly BattleChoice NoRequest = new(-1, 0, true);

    /// <summary>
    /// Evaluate the pinned -1 guards in file order. The host owns eligibility
    /// (root, own library, key control, pause) and the physical command buffers.
    /// An unsupported winner stops dispatch even if a later normal could run.
    /// </summary>
    public BattleChoice Decide(BattleQuery query) => Decide(query, _image.States[-1].Rows);

    // S3 links the same ordered -1 rows directly, without creating an S0/S1 session.
    internal static BattleChoice Decide(BattleQuery query, ReadOnlySpan<Row> rows)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Seat is not (0 or 1) || query.State < 0 ||
            query.Kind is not ("S" or "C" or "A" or "L") || query.RoundState is < 0 or > 4 ||
            query.Power < 0 || query.Contact < 0 || query.NumProj < 0 ||
            !float.IsFinite(query.Dist) || !float.IsFinite(query.Vx) ||
            query.Vars == null || query.ElemTimes is not { Length: 20 } || query.Commands == null ||
            query.Commands.Any(s => string.IsNullOrEmpty(s) || s.Any(c => c > byte.MaxValue)))
            throw new ArgumentException("Invalid root command facts.", nameof(query));

        // None of the 42 controllers opts into IgnoreHitPause.
        if (query.HitPause) return NoRequest;

        var facts = new CommandConditions(query);
        foreach (var row in rows) {
            if (!facts.Test(row.Guard)) continue;
            if (row is not { Op: "changestate", Value: { Kind: "number" } } ||
                !row.Site.StartsWith("CMD@", StringComparison.Ordinal))
                throw new InvalidDataException($"Unexpected command action at {row.Site}.");

            int target = int.Parse(row.Value.Value, CultureInfo.InvariantCulture);
            int line = int.Parse(row.Site.AsSpan(4), CultureInfo.InvariantCulture);
            bool allowed = target is 40 or 100 or 105 or 195 or 260 or 265
                or 200 or 205 or 210 or 215 or 220 or 225 or 230 or 235
                or 400 or 410 or 420 or 430
                or 600 or 605 or 610 or 615 or 620 or 625 or 630 or 635;
            return new(target, line, allowed);
        }
        return NoRequest;
    }

    // This evaluator needs no idle-opponent assumptions. Its only inputs
    // are the current root facts and the expression tree linked by S1.
    private sealed class CommandConditions(BattleQuery q)
    {
        private static int Literal(Expr e) => e.Kind == "number"
            ? int.Parse(e.Value, CultureInfo.InvariantCulture)
            : throw new InvalidDataException("Expected a literal command operand.");

        private double Value(Expr e) => (e.Kind, e.Value) switch {
            ("number", _) => Literal(e),
            ("call", "var") => q.Vars.GetValueOrDefault(Literal(e.Args[0])),
            ("symbol", "ctrl") => q.Ctrl ? 1 : 0,
            ("symbol", "stateno") => q.State,
            ("symbol", "roundstate") => q.RoundState,
            ("symbol", "power") => q.Power,
            ("symbol", "movecontact") => q.Contact,
            ("symbol", "p2bodydist x") => q.Dist,
            ("symbol", "vel x") => q.Vx,
            ("symbol", "numproj") => q.NumProj,
            _ => throw new InvalidDataException($"Unsupported command operand {e.Kind}/{e.Value}.")
        };

        private static bool Compare(double x, string op, double y) => op switch {
            "=" => x == y, "!=" => x != y, ">=" => x >= y, "<=" => x <= y, "<" => x < y,
            _ => throw new InvalidDataException($"Unsupported command comparison {op}.")
        };

        internal bool Test(Expr e)
        {
            var a = e.Args;
            string op = e.Value;
            switch (e.Kind) {
                case "number": case "symbol": case "call": return Value(e) != 0;
                case "unary" when op == "!": return !Test(a[0]);
                case "interval" when op == "=[]":
                    double x = Value(a[0]);
                    return x >= Value(a[1]) && x <= Value(a[2]);
                case "legacy-animelem":
                    int time = q.ElemTimes[Literal(a[0])];
                    // Undefined must also fail a '< 0' test.
                    return time != int.MinValue && Compare(time, op, Value(a[1]));
                case "group": case "binary":
                    if (op == "&&") return Test(a[0]) && Test(a[1]);
                    if (op == "||") return Test(a[0]) || Test(a[1]);
                    if (a[1].Kind == "string" && op is "=" or "!=") {
                        bool equal = a[0].Value switch {
                            "command" => q.Commands.Contains(a[1].Value, StringComparer.Ordinal),
                            "statetype" => q.Kind == a[1].Value,
                            _ => throw new InvalidDataException($"Unsupported command text {a[0].Value}.")
                        };
                        return op == "=" ? equal : !equal;
                    }
                    return Compare(Value(a[0]), op, Value(a[1]));
                default: throw new InvalidDataException($"Unsupported command expression {e.Kind}/{op}.");
            }
        }
    }
}
