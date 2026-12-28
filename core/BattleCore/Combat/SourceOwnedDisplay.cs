using System.Globalization;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Ordered meter-helper requests for a single human root.
/// The parent admits the exact document and owns creation and retirement.
/// No sprite playback, collision or global effect ownership is inferred.</summary>
internal sealed class SourceOwnedDisplay
{
    private readonly JsonElement _controllers;
    private readonly int[][] _stable = new int[2][];
    internal int State { get; }

    internal SourceOwnedDisplay(JsonElement document)
    {
        var header = document.GetProperty("header");
        _controllers = document.GetProperty("controllers").Clone();
        State = document.GetProperty("state").GetInt32();
        if (State != 8000 || header.GetProperty("ctrl").GetString() != "0" ||
            header.GetProperty("movetype").GetString() != "I" || header.GetProperty("physics").GetString() != "N" ||
            _controllers.GetArrayLength() != 69)
            throw new ArgumentException("Unproved display helper.");

        // A continuing root has no gauge transitions. Derive the permitted
        // restore set for each seat by executing the authenticated program.
        int[] bank = new int[60];
        for (int seat = 0; seat < 2; seat++)
        {
            var ids = Run(seat, [], bank, 0, null, out _, out _);
            if (ids.Length != 2 || !ids.SequenceEqual(Run(seat, ids, bank, 0, null, out _, out _)))
                throw new ArgumentException("Unproved persistent display set.");
            _stable[seat] = ids;
        }
    }

    internal int[] Step(int seat, int[] prior, int[] bank, int power, Action<int,string,int,int,int,int> request,
        out int visits, out int fired)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (seat is not (0 or 1) || bank is not { Length: 60 } || power != 0 ||
            bank[12] != 0 || bank[13] != 0 || bank[14] != 0 || prior == null ||
            prior.Length != 0 && !prior.SequenceEqual(_stable[seat]))
            throw new ArgumentException("Unproved owner, display snapshot or power mode.");
        return Run(seat, prior, bank, power, request, out visits, out fired);
    }

    // The intro begins with no owned effects. During battle the first bar
    // threshold is still out of reach, including eight admitted payments of at most 62.
    internal int[] StepRound(int seat, int[] prior, int[] bank, int power, int roundState, int rootState,
        Action<int,string,int,int,int,int> request, out int visits, out int fired)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (seat is not (0 or 1) || bank is not { Length: 60 } || prior == null ||
            roundState is < 0 or > 2 || rootState is < 0 or 900 or 950 ||
            power is < 0 or > 496 || bank[12] != 0 || bank[13] != 0 || bank[14] != 0 ||
            roundState < 2 && (power != 0 || prior.Length != 0) ||
            prior.Length != 0 && !prior.SequenceEqual(_stable[seat]))
            throw new ArgumentException("Unproved round display or gauge mode.");
        var ids = Run(seat, prior, bank, power, request, out visits, out fired, roundState, rootState);
        if (roundState == 2 ? !ids.SequenceEqual(_stable[seat]) : ids.Length != 0)
            throw new ArgumentException("Unproved round display transition.");
        return ids;
    }

    private int[] Run(int seat, int[] prior, int[] bank, int power, Action<int,string,int,int,int,int>? request,
        out int visits, out int fired, int roundState = 2, int? rootState = null)
    {
        // Native NumExplod, RemoveExplod and ModifyExplod match the executing
        // helper's owner ID. Neither the root nor its opponent shares this set.
        var live = prior.ToHashSet();
        static int Number(JsonElement node) =>
            node.GetProperty("kind").GetString() == "number" &&
            int.TryParse(node.GetProperty("value").GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out int n)
                ? n : throw new ArgumentException("Expected literal display operand.");
        static bool RedirectsRoot(JsonElement target) =>
            target.GetProperty("kind").GetString() == "symbol" && target.GetProperty("value").GetString() == "root";
        static int Flag(bool b) => b ? 1 : 0;
        float Eval(JsonElement node, bool root = false)
        {
            string kind = node.GetProperty("kind").GetString()!, op = node.GetProperty("value").GetString()!;
            var args = node.GetProperty("args");
            float Arg(int index) => Eval(args[index], root);
            if (kind == "number") return float.Parse(op, CultureInfo.InvariantCulture);
            if (kind == "redirect" && !root && RedirectsRoot(args[0])) return Eval(args[1], true);
            if (kind == "symbol") return op switch
            {
                "power" => power, // char.go powerOwner returns the root in singles.
                "roundstate" => roundState,
                "stateno" when root && rootState.HasValue => rootState.Value,
                "teamside" => seat + 1,
                _ => throw new ArgumentException("Unproved display symbol.")
            };
            if (kind == "call")
            {
                if (op == "var" && root && Number(args[0]) is 12 or 13 or 14) return bank[Number(args[0])];
                if (op == "numexplod" && !root) return Flag(live.Contains(Number(args[0])));
                if (op == "ifelse")
                {
                    float condition = Arg(0), yes = Arg(1), no = Arg(2);
                    return condition != 0 ? yes : no;
                }
            }
            if (kind == "unary" && op == "!") return Flag(Arg(0) == 0);
            if (kind == "binary")
            {
                // Fold only comparisons with identical outcomes for both
                // possible root states. A reachable AnimElem would need the
                // actual root AIR cursor and remains an explicit rejection.
                if (rootState == null && op == "=" && args[0].GetProperty("kind").GetString() == "redirect")
                {
                    var pair = args[0].GetProperty("args");
                    if (RedirectsRoot(pair[0]) && pair[1].GetProperty("kind").GetString() == "symbol" &&
                        pair[1].GetProperty("value").GetString() == "stateno" && Number(args[1]) is not (0 or 20))
                        return 0;
                }
                float x = Arg(0), y = Arg(1);
                return op switch
                {
                    "=" => Flag(x == y), "!=" => Flag(x != y), "<" => Flag(x < y), ">=" => Flag(x >= y),
                    "&&" => Flag(x != 0 && y != 0), "||" => Flag(x != 0 || y != 0),
                    "%" when y != 0 => x % y, "/" when y != 0 => x / y,
                    _ => throw new ArgumentException("Unproved display operator.")
                };
            }
            throw new ArgumentException("Reached unproved display expression.");
        }
        bool All(JsonElement group)
        {
            foreach (var guard in group.EnumerateArray())
                if (Eval(guard) == 0) return false;
            return true;
        }
        visits = fired = 0;
        foreach (var c in _controllers.EnumerateArray())
        {
            visits++;
            if (!All(c.GetProperty("all")) || !c.GetProperty("groups").EnumerateArray().Any(All)) continue;
            fired++;
            if (c.GetProperty("persistent").GetInt32() != 1)
                throw new ArgumentException("Display requires an unproved one-shot cursor.");
            int line = c.GetProperty("line").GetInt32();
            var effect = c.GetProperty("effect");
            string kind = c.GetProperty("kind").GetString()!;
            int id = kind == "assertspecial" ? 0 : effect.GetProperty("id").GetInt32();
            switch (kind)
            {
                case "assertspecial":
                    request?.Invoke(line, kind, Flag(effect.GetProperty("noShadow").GetBoolean()),
                        Flag(effect.GetProperty("invisible").GetBoolean()), 0, 0);
                    break;
                case "explod":
                    if (effect.GetProperty("removeTime").GetInt32() != -1 ||
                        effect.GetProperty("anchor").GetString() != (seat == 0 ? "left" : "right") || !live.Add(id))
                        throw new ArgumentException("Unproved display ownership or lifetime.");
                    var pos = effect.GetProperty("position");
                    request?.Invoke(line, kind, id, effect.GetProperty("animation").GetInt32(),
                        pos[0].GetInt32(), pos[1].GetInt32());
                    break;
                case "removeexplod":
                    if (live.Remove(id)) request?.Invoke(line, kind, id, 0, 0, 0);
                    break;
                case "modifyexplod":
                    // bytecode.go resolves matches before evaluating scale.
                    if (!live.Contains(id)) break;
                    var scale = effect.GetProperty("scale");
                    float sx = Eval(scale[0]), sy = Eval(scale[1]);
                    // Only the separate match entry admits earned stocks.
                    // The source bar fills again after each whole thousand.
                    if (power >= 1000)
                    {
                        if (power >= 3000 || sx != (power % 1000) / 1000f || sy != 1)
                            throw new ArgumentException("Unproved remaining gauge scale.");
                        request?.Invoke(line, "modifyexplod-f32", id,
                            BitConverter.SingleToInt32Bits(sx), BitConverter.SingleToInt32Bits(sy), 0);
                        break;
                    }
                    if (sx != power / 1000f || sy != 1) throw new ArgumentException("Unproved gauge scale.");
                    if (power == 0) request?.Invoke(line, kind, id, (int)sx, (int)sy, 0);
                    else request?.Invoke(line, "modifyexplod-f32", id,
                        BitConverter.SingleToInt32Bits(sx), BitConverter.SingleToInt32Bits(sy), 0);
                    break;
                default:
                    throw new ArgumentException("Unproved reached display effect.");
            }
        }
        return live.Order().ToArray();
    }

    // The match owner binds the private product and verifies the exact
    // previous IDs and committed result. Old entry points keep their limits.
    internal int[] RunMatch(int seat, int[] prior, int[] bank, int power, int phase, int rootState,
        Action<int,string,int,int,int,int>? request, out int visits, out int fired)
    {
        if (seat is not (0 or 1) || prior==null || bank is not {Length:60} ||
            power is <0 or >=3000 || phase is <0 or >4 || rootState is <0 or 900 or 950 ||
            bank[12]!=0 || bank[13]!=0 || bank[14]!=0)
            throw new ArgumentException("Unproved normal-mode match display.");
        return Run(seat,prior,bank,power,request,out visits,out fired,phase,rootState);
    }
}
