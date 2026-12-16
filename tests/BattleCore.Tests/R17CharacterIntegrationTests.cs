using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R17CharacterIntegrationTests
{
    public static TheoryData<string, string> Fighters => new() {
        {"Rugal2002", "rugal-2002"}, {"KyoOrochiType", "kyo-orochi"},
        {"Krizalid", "krizalid"}, {"CloneZero2000", "clone-zero-2000"} };

    private static string Json(string fighter) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
        "data", "fighters", "r17", fighter + ".json"));

    [Theory]
    [MemberData(nameof(Fighters))]
    public void IndependentDocumentsLoadThroughAllFormalAuthoringEntryPoints(string fighterId, string visualId)
    {
        string json = Json(fighterId);
        var result = FighterDataLoader.LoadDocument(json, fighterId);
        Assert.Equal(fighterId, result.FighterId);
        Assert.Equal(12, result.Definition.Moves.Count);
        Assert.All(result.Definition.Moves, move => Assert.StartsWith(fighterId, move.MoveId));
        var view = FighterAuthoring.Load(json);
        Assert.True(view.Ok, view.Diagnostic?.Reason);
        Assert.Equal(12, view.View!.AiMoves.Length);
        Assert.Equal(12, MoveListBuilder.Build(result.Definition).Count);
        Assert.All(MoveListBuilder.BuildRows(new FightRoster(result.Definition, result.Definition), 0), row =>
        {
            Assert.Equal(MoveListCategory.Normal, row.Entry.Category);
            Assert.Equal(11, row.Move.ActionBufferFrames);
            Assert.Equal(11, row.ActionBufferFrames);
        });
        var presentation = PresentationDataLoader.Load(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "data", "presentation", fighterId + ".json")), fighterId);
        Assert.Equal(visualId, presentation.VisualId);
        var binding = SpriteBinding.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "data", "r17", visualId + ".binding.json")), visualId);
        Assert.NotEmpty(binding.Clips);
        foreach (var move in result.Definition.Moves)
            Assert.StartsWith("move_", binding.ResolveClip("idle", move.MoveId, "Active"));
        if (fighterId == "CloneZero2000")
            Assert.Equal("#ff00ff", binding.Clips["crouch"].SilhouetteColor);
    }

    [Theory]
    [MemberData(nameof(Fighters))]
    public void AllTwelveSourceNormalActionsCanStartFromTheirActualStance(string fighterId, string visualId)
    {
        Assert.True(SpriteBinding.ValidId(visualId));
        var definition = FighterDataLoader.Load(Json(fighterId));
        var sim = new BattleSimulation(new FightRoster(definition, definition));
        foreach (var move in definition.Moves)
        {
            var command = definition.Commands.Single(c => c.CommandId == move.CommandId);
            bool crouch = command.CommandId.StartsWith('2');
            bool air = command.CommandId.StartsWith('j');
            for (int seat = 0; seat < 2; seat++)
            {
                var fighters = new[] {FighterState.Create(0, 1000, -100, Facing.Right),
                    FighterState.Create(1, 1000, 100, Facing.Left)};
                fighters[seat] = fighters[seat] with {
                    LogicState = air ? FighterLogicState.Airborne : crouch ? FighterLogicState.Crouching : FighterLogicState.Standing,
                    PositionY = air ? 90 : 0, VelocityY = air ? 1 : 0,
                    JumpKind = air ? JumpKind.HighJump : JumpKind.None };
                var state = new BattleState(0, fighters, BattleState.CurrentStateVersion);
                var input = command.RequiredButtons | (crouch ? InputBits.Down : InputBits.None);
                state = sim.Step(state, new FrameInput(0, seat == 0 ? input : InputBits.None,
                    seat == 1 ? input : InputBits.None)).State;
                Assert.Equal(move.MoveId, state.Fighter(seat).MoveId);
                for (int i = 0; i < 100; i++) state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
                Assert.Null(state.Fighter(seat).MoveId);
                Assert.Equal(1000, state.Fighter(1-seat).Health);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Fighters))]
    public void SharedAiAcceptsDistinctDefinitionsWithoutCharacterSpecificPolicy(string fighterId, string visualId)
    {
        Assert.True(SpriteBinding.ValidId(visualId));
        var definition = FighterDataLoader.Load(Json(fighterId));
        var other = FighterDataLoader.Load(Json(fighterId == "Krizalid" ? "Rugal2002" : "Krizalid"));
        var roster = new FightRoster(definition, other);
        var sim = new BattleSimulation(roster);
        var state = BattleState.CreateDefault();
        var ai = new AiController(AiDifficultyProfile.For(AiDifficulty.Normal));
        var policy = new AiPolicyState(0, 42, fighterId);
        for (int i = 0; i < 120; i++)
        {
            var decision = ai.Decide(new AiObservation(state, roster, 0), policy);
            policy = decision.State;
            state = sim.Step(state, new FrameInput(state.Frame, decision.Bits, InputBits.None)).State;
        }
        Assert.Equal(120, state.Frame);
        Assert.NotEqual(definition.FighterId, other.FighterId);
    }
}
