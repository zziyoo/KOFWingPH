using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Standalone red test. Stop at the first differing frame, before any collision.
var zero = FighterDataLoader.Load(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Zero.json")));
var sim = new BattleSimulation(new FightRoster(zero, zero), new StageDefinition(-1000, 1000, 0, 30));
BattleState Replay(bool motion)
{
    var state = new BattleState(0, [
        FighterState.Create(0, 1500, -70, Facing.Right),
        FighterState.Create(1, 1500, -30, Facing.Left)
    ], BattleState.CurrentStateVersion);
    for (int t = 0; t <= 12; t++)
    {
        InputBits input = t switch
        {
            8 or 9 when motion => InputBits.Down,
            10 or 11 when motion => InputBits.Down | InputBits.Right,
            12 => InputBits.Right | InputBits.LightPunch,
            _ => InputBits.None
        };
        state = sim.Step(state, new FrameInput(t, input, InputBits.None)).State;
    }
    return state;
}

var control = Replay(false).Fighter(0);
if (control.MoveId != "CloneZero2000Special260" || control.Power != 0)
    throw new InvalidOperationException($"6A control failed at rel13 ({control.MoveId}, {control.Power})");
var attack = Replay(true).Fighter(0);
Console.WriteLine($"rel13 6A = {control.MoveId}/{control.Power}, 236A = {attack.MoveId}/{attack.Power}");
if (attack.MoveId?.EndsWith("1000", StringComparison.Ordinal) == true && attack.Power == 208)
    return 0;
Console.Error.WriteLine("FAIL rel13 236A expected State 1000 and power 208");
return 1;
