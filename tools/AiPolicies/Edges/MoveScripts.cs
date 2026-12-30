using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.AiPolicies;

internal static class MoveScripts
{
    public const int Count = 10;
    public const int Keys = 48;
    public static readonly string[] Names = ["neutral", "advance", "retreat", "lowGuard",
        "5C", "5D", "236A", "623A", "214B", "5A"];
    private static readonly Script?[][] Book = Load();

    internal sealed record Script(string MoveId, AiCommandStep[] Steps);

    private static Script?[][] Load()
    {
        var roster = Setup.Create(new("Kai", "Rei", 5), null).Roster;
        Script?[] For(FighterDefinition def)
        {
            var scripts = new Script?[Count];
            foreach (var cmd in def.Commands)
            {
                int code = Array.IndexOf(Names, cmd.CommandId);
                var steps = AiCommandPlanner.Plan(cmd).ToArray();
                if (code < 4 || steps.Length is < 3 or > 6 || def.FindMove(cmd.CommandId) is not { } move)
                    throw new InvalidDataException("Unsupported command definition.");
                scripts[code] = new(move.MoveId, steps);
            }
            return scripts;
        }
        return [For(roster.Player1), For(roster.Player2)];
    }

    private static int Fighter(Observation o) => o.Self.Fighter switch
    {
        "Kai" => 0, "Rei" => 1, _ => throw new InvalidDataException()
    };

    public static Script? Get(Observation o, int code) => Book[Fighter(o)][code];

    public static int Mask(Observation o)
    {
        if (!Availability.Ready(o)) return 0;
        int mask = 15;
        for (int a = 4; a < Count; a++)
            if (Get(o, a) != null && (a != 4 || o.Self.Projectiles == 0) &&
                (a != 5 || Availability.CanThrow(o))) mask |= 1 << a;
        return mask;
    }

    public static int Key(Observation o)
    {
        long dx = Math.Abs(o.Self.X - o.Opponent.X);
        int range = dx <= (70L << 16) ? 0 : dx <= (140L << 16) ? 1 : 2;
        int danger = (FighterLogicState)o.Opponent.LogicState is
            FighterLogicState.Startup or FighterLogicState.Active or FighterLogicState.AirAttack ? 1 : 0;
        return (Fighter(o) * 3 + range) * 8 + danger * 4 +
            (o.Self.Projectiles > 0 ? 2 : 0) + (o.Opponent.Projectiles > 0 ? 1 : 0);
    }

    public static InputBits At(Observation o, int code, int phase)
    {
        if (phase < 0) throw new ArgumentOutOfRangeException(nameof(phase));
        if (code < 4) return Actions.At(code, phase, o.Self.Facing);
        var script = Get(o, code) ?? throw new InvalidDataException("Command absent for this fighter.");
        return phase < script.Steps.Length
            ? AiCommandPlanner.ToInput(script.Steps[phase], (Facing)o.Self.Facing) : InputBits.None;
    }
}
