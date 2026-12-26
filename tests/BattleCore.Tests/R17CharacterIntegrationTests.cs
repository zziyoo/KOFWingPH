using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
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
        bool cloneZero = fighterId == "CloneZero2000";
        Assert.Equal(cloneZero ? 27 : 12, result.Definition.Moves.Count);
        Assert.All(result.Definition.Moves, move => Assert.StartsWith(fighterId, move.MoveId));
        var view = FighterAuthoring.Load(json);
        Assert.True(view.Ok, view.Diagnostic?.Reason);
        Assert.Equal(cloneZero ? 27 : 12, view.View!.AiMoves.Length);
        var entries = MoveListBuilder.Build(result.Definition);
        Assert.Equal(cloneZero ? 22 : 12, entries.Count);
        var rows = MoveListBuilder.BuildRows(new FightRoster(result.Definition, result.Definition), 0);
        if (cloneZero)
        {
            Assert.Equal(16, rows.Count(row => row.Entry.Category == MoveListCategory.Normal));
            // 250 is a two-button CD normal variant (Special display group); 255 has SuperPause
            // and is grouped under Super alongside its guard-cancel power cost.
            Assert.Equal(6, rows.Count(row => row.Entry.Category == MoveListCategory.Special));
            Assert.Equal(3, rows.Count(row => row.Entry.Category == MoveListCategory.Super));
            Assert.Equal(2, rows.Count(row => row.Entry.Category == MoveListCategory.Throw));
            Assert.Equal(0, rows.Count(row => row.Entry.Category == MoveListCategory.FollowUp));
            Assert.All(rows.Where(row => row.Entry.Category is MoveListCategory.Normal or MoveListCategory.Special), row =>
            {
                Assert.Equal(11, row.Move.ActionBufferFrames);
                Assert.Equal(11, row.ActionBufferFrames);
            });
            Assert.All(rows.Where(row => row.Entry.Category is MoveListCategory.Throw),
                row => Assert.Equal(0, row.ActionBufferFrames));
        }
        else
        {
            Assert.All(rows, row =>
            {
                Assert.Equal(MoveListCategory.Normal, row.Entry.Category);
                Assert.Equal(11, row.Move.ActionBufferFrames);
                Assert.Equal(11, row.ActionBufferFrames);
            });
        }
        var presentation = PresentationDataLoader.Load(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "data", "presentation", fighterId + ".json")), fighterId);
        Assert.Equal(visualId, presentation.VisualId);
        var binding = SpriteBinding.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "data", "r17", visualId + ".binding.json")), visualId);
        Assert.NotEmpty(binding.Clips);
        foreach (var move in result.Definition.Moves)
            Assert.StartsWith("move_", binding.ResolveClip("idle", move.MoveId, "Active"));
        if (cloneZero)
        {
            Assert.Equal(11, binding.Clips["crouch"].Action);
            Assert.Null(binding.Clips["crouch"].SilhouetteColor);
            Assert.Equal(130, binding.Clips["guard"].Action);
            Assert.Equal(150, binding.Clips["block_hit"].Action);
            Assert.Equal(151, binding.Clips["guard_crouch"].Action);
            Assert.Equal("block_hit", presentation.States["Blockstun"]);
        }
    }

    [Theory]
    [MemberData(nameof(Fighters))]
    public void AllTwelveSourceNormalActionsCanStartFromTheirActualStance(string fighterId, string visualId)
    {
        Assert.True(SpriteBinding.ValidId(visualId));
        var definition = FighterDataLoader.Load(Json(fighterId));
        var sim = new BattleSimulation(new FightRoster(definition, definition));
        bool cloneZero = fighterId == "CloneZero2000";
        foreach (var move in definition.Moves)
        {
            if (cloneZero && (move.Throws.Count > 0 || move.CancelOnly || move.GuardCancel is not null))
                continue; // Guard-cancel 255 is exercised through its 150/152 shake window tests.
            if (cloneZero && move.MaximumStartBodyDistance is not null)
                continue; // near variants are exercised separately at close range
            var command = definition.Commands.Single(c => c.CommandId == move.CommandId);
            bool crouch = command.CommandId.StartsWith('2');
            bool air = (move.AllowedFrom & MoveAllowedStates.Airborne) != 0 &&
                       (move.AllowedFrom & (MoveAllowedStates.Standing | MoveAllowedStates.Crouching)) == 0;
            bool forward = command.DirectionSequence.Contains(CommandDirection.Forward);
            bool backward = command.DirectionSequence.Contains(CommandDirection.Back);
            for (int seat = 0; seat < 2; seat++)
            {
                var fighters = new[] {FighterState.Create(0, 1000, -100, Facing.Right),
                    FighterState.Create(1, 1000, 100, Facing.Left)};
                fighters[seat] = fighters[seat] with {
                    LogicState = air ? FighterLogicState.Airborne : crouch ? FighterLogicState.Crouching : FighterLogicState.Standing,
                    PositionY = air ? 90 : 0, VelocityY = air ? 1 : 0,
                    JumpKind = air ? JumpKind.HighJump : JumpKind.None };
                var state = new BattleState(0, fighters, BattleState.CurrentStateVersion);
                InputBits direction = crouch ? InputBits.Down
                    : forward ? (seat == 0 ? InputBits.Right : InputBits.Left)
                    : backward ? (seat == 0 ? InputBits.Left : InputBits.Right) : InputBits.None;
                var input = command.RequiredButtons | direction;
                state = sim.Step(state, new FrameInput(0, seat == 0 ? input : InputBits.None,
                    seat == 1 ? input : InputBits.None)).State;
                Assert.Equal(move.MoveId, state.Fighter(seat).MoveId);
                for (int i = 0; i < 100; i++) state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
                Assert.Null(state.Fighter(seat).MoveId);
                Assert.Equal(1000, state.Fighter(1-seat).Health);
            }
        }
    }

    [Fact]
    public void CloneZeroNearStandingVariantsStartAtCloseRange()
    {
        var definition = FighterDataLoader.Load(Json("CloneZero2000"));
        var sim = new BattleSimulation(new FightRoster(definition, definition));
        foreach (var move in definition.Moves.Where(m => m.MaximumStartBodyDistance is not null))
        {
            var command = definition.Commands.Single(c => c.CommandId == move.CommandId);
            for (int seat = 0; seat < 2; seat++)
            {
                var fighters = new[] {FighterState.Create(0, 1000, -20, Facing.Right),
                    FighterState.Create(1, 1000, 20, Facing.Left)};
                fighters[seat] = fighters[seat] with { LogicState = FighterLogicState.Standing };
                var state = new BattleState(0, fighters, BattleState.CurrentStateVersion);
                var input = command.RequiredButtons;
                state = sim.Step(state, new FrameInput(0, seat == 0 ? input : InputBits.None,
                    seat == 1 ? input : InputBits.None)).State;
                Assert.Equal(move.MoveId, state.Fighter(seat).MoveId);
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
