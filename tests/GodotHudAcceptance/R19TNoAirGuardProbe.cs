using Godot;
using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Actual geometric FighterVisual in Godot, with original probe poses only.
public partial class R19TNoAirGuardProbe : Node
{
    public override void _Ready()
    {
        try
        {
            int samples = 0;
            foreach (int seat in new[] { 0, 1 })
            foreach (bool disabled in new[] { false, true })
            {
                var movement = new MovementDefinition(2, 1, 3, 4, 7, 1, 3, noAirGuard: disabled);
                var fighter = new FighterDefinition("AirGuardProbe", [], [], movement);
                var other = new FighterDefinition("AirGuardControl", [], []);
                var roster = seat == 0 ? new FightRoster(fighter, other) : new FightRoster(other, fighter);
                var sim = new BattleSimulation(roster);
                var fighters = new[] { FighterState.Create(0,1000,-120,Facing.Right),
                    FighterState.Create(1,1000,120,Facing.Left) };
                fighters[seat] = fighters[seat] with { LogicState = FighterLogicState.Airborne,
                    PositionY = 30, VelocityY = 2, JumpKind = JumpKind.HighJump };
                var state = new BattleState(0, fighters, BattleState.CurrentStateVersion);

                var root = new Node2D(); AddChild(root);
                var body = new ColorRect(); root.AddChild(body);
                var set = new AnimationSet("air-guard-probe", [
                    new("jump",[new PoseFrame(40,70,0,0,0,"#00ff00")],true),
                    new("air_guard",[new PoseFrame(50,65,0,0,0,"#ff0000")],true)
                ], new Dictionary<string,string>{{"Airborne","jump"}});
                var visual = new FighterVisual(root,body,set);
                for (int tick = 0; tick < 3; tick++)
                {
                    var outcome = sim.Step(state,new FrameInput(state.Frame,
                        seat == 0 ? InputBits.Left : InputBits.None, seat == 1 ? InputBits.Right : InputBits.None));
                    var frame = new PresentationFrame(1,state.Frame,state,outcome.State,outcome.Events);
                    bool noAirGuard = roster.Fighter(seat).Movement.NoAirGuard;
                    visual.ObserveFrame(frame,seat,noAirGuard:noAirGuard);
                    visual.Apply(outcome.State.Fighter(seat),state.Frame,noAirGuard:noAirGuard);
                    string clip = disabled ? "jump" : "air_guard";
                    if (outcome.State.Fighter(seat).LogicState != FighterLogicState.Airborne ||
                        visual.CurrentClip != $"{clip}#{tick}" || body.Size != (disabled ? new Vector2(40,70) : new Vector2(50,65)) ||
                        body.Color != (disabled ? Colors.Lime : Colors.Red))
                        throw new InvalidOperationException($"Wrong live pose: seat={seat}, disabled={disabled}, {visual.CurrentClip}, {body.Size}, {body.Color}");
                    state = outcome.State;
                    samples++;
                }
                root.QueueFree();
            }
            GD.Print($"R19T_NO_AIR_GUARD_PASS samples={samples} seats=2 policies=2");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError("R19T_NO_AIR_GUARD_FAIL " + ex);
            GetTree().Quit(1);
        }
    }
}
