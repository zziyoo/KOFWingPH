using System.Globalization;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// First-round, human-operated normal helper. KeyCtrl 1 authorizes its
/// own -1 pass, never -3 or -2. The enclosing product authenticates the
/// controller source and the scheduler retains sole ownership of lifetime.
/// </summary>
internal sealed class SourceOwnedSwitch
{
    private readonly JsonElement _birth, _minusOne, _controllers;
    private readonly HashSet<string> _commands;
    internal int State { get; }

    internal SourceOwnedSwitch(JsonElement document)
    {
        State = document.GetProperty("state").GetInt32();
        _birth = document.GetProperty("birth").Clone();
        _minusOne = document.GetProperty("minusOne").Clone();
        _controllers = document.GetProperty("controllers").Clone();
        _commands = document.GetProperty("commands").EnumerateArray()
            .Select(c => c.GetProperty("name").GetString()!).ToHashSet(StringComparer.Ordinal);
        var effect = _birth.GetProperty("effect");
        var air = document.GetProperty("animation");
        if (State != 20000 || effect.GetProperty("state").GetInt32() != State ||
            effect.GetProperty("id").GetInt32() != State || !effect.GetProperty("normal").GetBoolean() ||
            effect.GetProperty("keyCtrl").GetInt32() != 1 || effect.GetProperty("persistent").GetInt32() != 0 ||
            document.GetProperty("header").GetProperty("ctrl").GetString() != "0" ||
            air.GetProperty("action").GetInt32() != 9999 || air.GetProperty("durations").GetArrayLength() != 1 ||
            air.GetProperty("durations")[0].GetInt32() != -1 || _commands.Count != 6 ||
            _minusOne.GetArrayLength() != 42 || _controllers.GetArrayLength() != 4)
            throw new ArgumentException("Unproved switch entry, AIR or command authority.");
    }

    // A new helper is born after commandUpdate. Its own CMD copy and empty
    // buffer are initialized at tick. Outside of pauses and facing changes,
    // the first isolated edge in live play reaches both human command banks.
    // No held-only continuation is possible after that edge retires the child.
    internal (bool Alive, int Var59, int MinusOne, int Body) Step(bool firstTick, int roundState,
        string[] rootCommands, string[] helperCommands, int rootVar59, float bodyDistance)
    {
        ArgumentNullException.ThrowIfNull(rootCommands);
        ArgumentNullException.ThrowIfNull(helperCommands);
        var parent = rootCommands.ToHashSet(StringComparer.Ordinal);
        var child = helperCommands.ToHashSet(StringComparer.Ordinal);
        if (roundState is < 0 or > 2 || rootVar59 != 0 || !float.IsFinite(bodyDistance) ||
            parent.Count != rootCommands.Length || child.Count != helperCommands.Length ||
            !child.SetEquals(parent) || !child.IsSubsetOf(_commands) ||
            child.Count != 0 && (firstTick || roundState != 2 ||
                !child.SetEquals(["fwd", "holdfwd"]) && !child.SetEquals(["back", "holdback"]) &&
                !child.SetEquals(["x", "holdx"])))
            throw new ArgumentException("Unproved switch command history.");

        int var59 = 0, minus = 0, body = 0;
        static float Flag(bool x) => x ? 1f : 0f;
        static float Num(object x) => x is float f ? f : throw new ArgumentException("Expected switch number.");
        static bool Root(JsonElement e) => e.GetProperty("kind").GetString() == "symbol" &&
            e.GetProperty("value").GetString() == "root";
        object Eval(JsonElement e, bool root)
        {
            string kind = e.GetProperty("kind").GetString()!, op = e.GetProperty("value").GetString()!;
            var args = e.GetProperty("args");
            object Arg(int n) => Eval(args[n], root);
            if (kind == "number") return float.Parse(op, CultureInfo.InvariantCulture);
            if (kind == "string") return op;
            if (kind == "redirect" && !root && Root(args[0])) return Eval(args[1], true);
            if (kind == "symbol") return op switch
            {
                "roundsexisted" when root && firstTick => 0f,
                "ishelper" => Flag(!root),
                "roundstate" => (float)roundState,
                "stateno" when !root => (float)State,
                "statetype" when !root => "S",
                "ctrl" when !root && !firstTick => 0f,
                "movecontact" when !root => 0f,
                "p2bodydist x" when !root => MathF.Truncate(bodyDistance), // legacy CNS distance
                _ => throw new ArgumentException("Unproved switch symbol.")
            };
            if (kind == "call")
            {
                if (op == "numhelper" && root && firstTick && Num(Arg(0)) == State) return 0f;
                if (op == "var") return Num(Arg(0)) switch
                {
                    2 when !root => 0f,
                    59 => (float)(root ? rootVar59 : var59),
                    _ => throw new ArgumentException("Unproved switch variable.")
                };
            }
            if (kind == "unary" && op == "!") return Flag(Num(Arg(0)) == 0);
            if (kind == "unary" && op == "-") return -Num(Arg(0));
            if (kind == "interval" && op == "=[]")
            {
                float value = Num(Arg(0)), low = Num(Arg(1)), high = Num(Arg(2));
                return Flag(low <= value && value <= high);
            }
            // The owner AIR has one indefinite element. Out-of-bounds
            // AnimElemTime is undefined even on an eager cancellation guard.
            if (kind == "legacy-animelem" && !root && Num(Arg(0)) > 1) return 0f;
            if (kind is "binary" or "group")
            {
                if (op is "=" or "!=" && args[1].GetProperty("kind").GetString() == "string")
                {
                    var lhs = args[0];
                    bool fromRoot = lhs.GetProperty("kind").GetString() == "redirect";
                    if (fromRoot && Root(lhs.GetProperty("args")[0])) lhs = lhs.GetProperty("args")[1];
                    if (lhs.GetProperty("kind").GetString() == "symbol" && lhs.GetProperty("value").GetString() == "command")
                    {
                        var commands = fromRoot || root ? parent : child;
                        return Flag(commands.Contains(args[1].GetProperty("value").GetString()!) == (op == "="));
                    }
                }
                // CNS boolean operators evaluate both sides. Distinct fields
                // and numbered trigger groups short-circuit separately.
                object x = Arg(0), y = Arg(1);
                return op switch
                {
                    "=" => Flag(Equals(x, y)), "!=" => Flag(!Equals(x, y)),
                    "&&" => Flag((Num(x) != 0) & (Num(y) != 0)), "||" => Flag((Num(x) != 0) | (Num(y) != 0)),
                    ">=" => Flag(Num(x) >= Num(y)), "<" => Flag(Num(x) < Num(y)),
                    _ => throw new ArgumentException("Unproved switch comparison.")
                };
            }
            throw new ArgumentException("Reached unproved switch expression.");
        }
        bool Fires(JsonElement site, bool root = false)
        {
            bool All(JsonElement fields)
            {
                foreach (var guard in fields.EnumerateArray())
                    if (Num(Eval(guard, root)) == 0) return false;
                return true;
            }
            return All(site.GetProperty("all")) && site.GetProperty("groups").EnumerateArray().Any(All);
        }
        if (firstTick && !Fires(_birth, true)) throw new ArgumentException("Unproved switch birth guard.");
        foreach (var site in _minusOne.EnumerateArray())
        {
            minus++;
            if (Fires(site)) throw new ArgumentException("Unlinked switch -1 transfer.");
        }
        foreach (var site in _controllers.EnumerateArray())
        {
            body++;
            if (!Fires(site)) continue;
            var effect = site.GetProperty("effect");
            switch (site.GetProperty("kind").GetString())
            {
                case "varset" when effect.GetProperty("slot").GetInt32() == 59:
                    var59 = effect.GetProperty("value").GetInt32();
                    break;
                case "destroyself" when var59 == -1 && child.Count != 0:
                    // DestroySelf ends this state immediately. Never run the
                    // trailing root-only AI detection or write the root bank.
                    return (false, var59, minus, body);
                default:
                    throw new ArgumentException("Unproved switch effect or AI branch.");
            }
        }
        if (var59 != 0 || child.Count != 0) throw new ArgumentException("Unproved continuing switch.");
        return (true, var59, minus, body);
    }
}
