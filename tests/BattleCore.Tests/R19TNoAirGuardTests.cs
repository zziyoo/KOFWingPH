using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19TNoAirGuardTests
{
    private static string DefenderJson(bool? noAirGuard, bool hopGuard = true, int version = 2)
    {
        JsonObject Ratio(int n, int d = 1) => new() { ["numerator"] = n, ["denominator"] = d };
        var movement = new JsonObject {
            ["walkForwardSpeed"] = Ratio(2), ["walkBackwardSpeed"] = Ratio(3, 2),
            ["preJumpFrames"] = Ratio(3), ["shortHopInitialVelocity"] = Ratio(4),
            ["highJumpInitialVelocity"] = Ratio(13, 2), ["jumpGravity"] = Ratio(1, 2),
            ["horizontalJumpSpeed"] = Ratio(3), ["shortHopCanGuard"] = hopGuard
        };
        if (noAirGuard.HasValue) movement["noAirGuard"] = noAirGuard.Value;
        return new JsonObject {
            ["schemaVersion"] = version, ["fighterId"] = "AirRuleProbe", ["displayName"] = "AirRuleProbe",
            ["movement"] = movement, ["commands"] = new JsonArray(), ["moves"] = new JsonArray()
        }.ToJsonString();
    }

    private static FighterDefinition Defender(bool? noAirGuard, bool hopGuard = true) =>
        FighterDataLoader.Load(DefenderJson(noAirGuard, hopGuard));

    private static AttackDefinition Hit(AttackHeight height = AttackHeight.Mid, bool groundGuardOnly = false) =>
        new(30, 50, 40, 50, 0, 4, height, damage: 25, hitstunFrames: 8,
            blockstunFrames: 6, hitstopFrames: 2, groundGuardOnly: groundGuardOnly);

    private static FighterDefinition Attacker(AttackDefinition hit, string source = "melee")
    {
        var move = source == "melee" ? new MoveDefinition("Strike", "Strike", 1, 5, 4, attacks: [hit])
            : new MoveDefinition("Strike", "Strike", 1, 5, 4, projectiles: [
                new ProjectileDefinition("Wave", hit, FixedPoint.One, lifetimeFrames: 20,
                    timeline: source == "span" ? new ProjectileTimeline(12,
                        [new ProjectileHitSpan(1, 10, new FixedRect(-40,40,-40,40), hit)]) : null)]);
        return new FighterDefinition("Attacker", [new CommandDefinition("Strike", [], InputBits.LightPunch)], [move]);
    }

    private static BattleState Duel(int owner, JumpKind kind, bool attacking = true, bool crouch = false)
    {
        int sign = owner == 0 ? 1 : -1;
        var f = new FighterState[2];
        f[owner] = FighterState.Create(owner, 1000, 0, sign > 0 ? Facing.Right : Facing.Left);
        if (attacking) f[owner] = f[owner] with { LogicState = FighterLogicState.Active,
            MoveId = "Strike", MoveStartedFrame = 0, MoveElapsedFrames = 1, PhaseRemainingFrames = 5 };
        f[1-owner] = FighterState.Create(1-owner, 1000, sign * 48, sign > 0 ? Facing.Left : Facing.Right);
        if (kind != JumpKind.None) f[1-owner] = f[1-owner] with { LogicState = FighterLogicState.Airborne,
            JumpKind = kind, PositionY = 20, VelocityY = 1 };
        else if (crouch) f[1-owner] = f[1-owner] with { LogicState = FighterLogicState.Crouching };
        return new BattleState(0, f, BattleState.CurrentStateVersion);
    }

    private static FightRoster Roster(int owner, FighterDefinition attacker, FighterDefinition defender) =>
        owner == 0 ? new(attacker, defender) : new(defender, attacker);
    private static FrameInput Input(BattleState state, int owner, bool down = false) =>
        new(state.Frame, owner == 1 ? InputBits.Left | (down ? InputBits.Down : 0) : 0,
            owner == 0 ? InputBits.Right | (down ? InputBits.Down : 0) : 0);

    private static BattleStepResult ReplayStep(BattleSimulation sim, BattleState state, int owner, bool down = false)
    {
        var input = Input(state, owner, down);
        var result = sim.Step(state, input);
        var replay = sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)), input);
        Assert.Equal(BattleCheckpoint.Write(result.State), BattleCheckpoint.Write(replay.State));
        Assert.Equal(result.Events, replay.Events);
        Assert.Equal(result.ObjectContacts, replay.ObjectContacts);
        Assert.Equal(result.EventAnchors, replay.EventAnchors);
        return result;
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void SourceGeneratedNoAirGuardFixtureUsesActualRootGuardPath(int owner)
    {
        var path = Path.Combine(AppContext.BaseDirectory,
            "../../../../../tests/fixtures/r19t-constant-noairguard/fighter.json");
        var json = File.ReadAllText(path);
        var source = FighterDataLoader.Load(json);
        var attacker = Attacker(Hit());
        var actual = ReplayStep(new BattleSimulation(Roster(owner, attacker, source)),
            Duel(owner, JumpKind.HighJump), owner);
        Assert.Equal(25, Assert.Single(actual.Events, e => e.Type == BattleEventType.Hit).Amount);
        Assert.Equal(975, actual.State.Fighter(1-owner).Health);
        Assert.Equal(FighterLogicState.AirHitstun, actual.State.Fighter(1-owner).LogicState);
        var ground = ReplayStep(new BattleSimulation(Roster(owner, attacker, source)),
            Duel(owner, JumpKind.None), owner);
        Assert.Single(ground.Events, e => e.Type == BattleEventType.Blocked);
        var controlJson = JsonNode.Parse(json)!.AsObject();
        Assert.True(controlJson["movement"]!.AsObject().Remove("noAirGuard"));
        var control = ReplayStep(new BattleSimulation(Roster(owner, attacker,
            FighterDataLoader.Load(controlJson.ToJsonString()))), Duel(owner, JumpKind.HighJump), owner);
        Assert.Single(control.Events, e => e.Type == BattleEventType.Blocked);
        Assert.Equal(1000, control.State.Fighter(1-owner).Health);
    }

    [Theory]
    [InlineData(0, JumpKind.ShortHop)] [InlineData(0, JumpKind.HighJump)]
    [InlineData(0, JumpKind.HyperHop)] [InlineData(0, JumpKind.SuperJump)]
    [InlineData(1, JumpKind.ShortHop)] [InlineData(1, JumpKind.HighJump)]
    [InlineData(1, JumpKind.HyperHop)] [InlineData(1, JumpKind.SuperJump)]
    public void ExplicitNoAirGuardRejectsAllJumpKindsOnlyForConfiguredDefender(int owner, JumpKind kind)
    {
        var attack = Attacker(Hit());
        var state = Duel(owner, kind);
        var disabled = ReplayStep(new BattleSimulation(Roster(owner, attack, Defender(true))), state, owner);
        Assert.Equal(25, Assert.Single(disabled.Events, e => e.Type == BattleEventType.Hit).Amount);
        Assert.Equal(975, disabled.State.Fighter(1-owner).Health);
        Assert.Equal(FighterLogicState.AirHitstun, disabled.State.Fighter(1-owner).LogicState);
        Assert.DoesNotContain(disabled.Events, e => e.Type == BattleEventType.Blocked);
        foreach (bool? flag in new bool?[] { null, false }) {
            var enabled = ReplayStep(new BattleSimulation(Roster(owner, attack, Defender(flag))), state, owner);
            Assert.Single(enabled.Events, e => e.Type == BattleEventType.Blocked);
            Assert.Equal(FighterLogicState.AirBlockstun, enabled.State.Fighter(1-owner).LogicState);
            Assert.Equal(1000, enabled.State.Fighter(1-owner).Health);
        }
    }

    [Theory]
    [InlineData(AttackHeight.High, JumpKind.HighJump, true, false, true)]
    [InlineData(AttackHeight.Mid, JumpKind.ShortHop, false, false, false)]
    [InlineData(AttackHeight.Mid, JumpKind.HyperHop, false, false, false)]
    [InlineData(AttackHeight.Mid, JumpKind.SuperJump, false, false, true)]
    [InlineData(AttackHeight.Mid, JumpKind.HighJump, true, true, false)]
    [InlineData(AttackHeight.Low, JumpKind.HighJump, true, false, false)]
    public void ExistingAttackAndHopRestrictionsStillCompose(AttackHeight height, JumpKind kind,
        bool hopGuard, bool groundOnly, bool blocks)
    {
        foreach (bool noAir in new[]{false,true}) {
            var sim = new BattleSimulation(Roster(0, Attacker(Hit(height, groundOnly)), Defender(noAir, hopGuard)));
            var result = ReplayStep(sim, Duel(0, kind), 0);
            Assert.Equal(blocks && !noAir, result.Events.Any(e => e.Type == BattleEventType.Blocked));
            Assert.Equal(blocks && !noAir ? 1000 : 975, result.State.Fighter(1).Health);
        }
    }

    [Theory]
    [InlineData(0, AttackHeight.High, false)] [InlineData(0, AttackHeight.Low, true)]
    [InlineData(1, AttackHeight.Mid, false)] [InlineData(1, AttackHeight.High, false)]
    public void GroundGuardAndHitstopRemainIdentical(int owner, AttackHeight height, bool crouch)
    {
        var attacker = Attacker(Hit(height, groundGuardOnly:true));
        var state = Duel(owner, JumpKind.None, crouch:crouch);
        var control = ReplayStep(new BattleSimulation(Roster(owner, attacker, Defender(false))), state, owner, crouch);
        var test = ReplayStep(new BattleSimulation(Roster(owner, attacker, Defender(true))), state, owner, crouch);
        Assert.Single(test.Events, e => e.Type == BattleEventType.Blocked);
        Assert.Equal(BattleCheckpoint.Write(control.State), BattleCheckpoint.Write(test.State));
        Assert.Equal(2, test.State.Fighter(1-owner).HitstopRemainingFrames);
    }

    [Theory]
    [InlineData(0, "projectile")] [InlineData(1, "projectile")]
    [InlineData(0, "span")] [InlineData(1, "span")]
    public void ProjectileAndTimelineUseDefenderFlag(int owner, string source)
    {
        var initial = Duel(owner, JumpKind.HighJump, attacking:false);
        var target = initial.Fighter(1-owner);
        var projectile = new ProjectileState(1, owner, "Wave", "Strike", target.PositionX,
            30, owner == 0 ? 1 : -1, 0, 15,
            SpawnFacing: source == "span" ? initial.Fighter(owner).Facing : null);
        var state = new BattleState(0, initial.Fighters, initial.StateVersion, projectiles:[projectile], nextProjectileId:2);
        foreach (bool noAir in new[]{false,true}) {
            var sim = new BattleSimulation(Roster(owner, Attacker(Hit(), source), Defender(noAir)));
            var result = ReplayStep(sim, state, owner);
            Assert.Single(result.Events, e => e.Type == (noAir ? BattleEventType.ProjectileHit : BattleEventType.ProjectileBlocked));
            Assert.Equal(noAir ? 975 : 1000, result.State.Fighter(1-owner).Health);
            Assert.Equal(noAir ? FighterLogicState.AirHitstun : FighterLogicState.AirBlockstun,
                result.State.Fighter(1-owner).LogicState);
        }
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void SourceOwnedMeleeUsesRootDefenderFlagAndContactReceipt(int owner)
    {
        var program = SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new {
            format=1,state=80,animation=100,frameStarts=new[]{0},initialStateType="S",initialMoveType="I",
            attackOwners=Array.Empty<int>(),initialVariables=new Dictionary<string,int>(),controllers=Array.Empty<object>()
        }),18);
        var body = new SourceObjectCombatProfile(40,
            [new(0,80,100,[new(-12,12,0,40)],[Hit()])]);
        var plan = new SourceObjectPlan([new("body",711,program,combat:body)],
            [SourceObjectSpawnRule.OnRoundStart(owner,"body")]);
        foreach (bool noAir in new[]{false,true}) {
            var sim = new BattleSimulation(Roster(owner, Defender(true), Defender(noAir)),
                new StageDefinition(-640,640,0,1),sourceObjects:plan);
            var state = Duel(owner, JumpKind.HighJump, attacking:false);
            BattleStepResult? result=null;
            for(int i=0;i<8;i++) {
                result=ReplayStep(sim,state,owner);state=result.State;
                if(result.ObjectContacts.Count!=0)break;
            }
            Assert.NotNull(result);
            var contact=Assert.Single(result!.ObjectContacts);
            Assert.Equal(!noAir,contact.Blocked);
            Assert.Equal(noAir?975:1000,state.Fighter(1-owner).Health);
            Assert.Single(result.Events,e=>e.Type==(noAir?BattleEventType.Hit:BattleEventType.Blocked));
        }
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void AiDoesNotChooseAirGuardWhenItIsDisabled(int owner)
    {
        int seat=1-owner;
        foreach(bool noAir in new[]{false,true}) {
            var roster=Roster(owner,Attacker(Hit()),Defender(noAir));
            var start=Duel(owner,JumpKind.HighJump);
            var current=new BattleState(1,start.Fighters,start.StateVersion);
            var observation=new AiObservation(start,roster,seat);
            var committed=new AiPolicyState(1,5,roster.Fighter(seat).FighterId,observations:[observation]);
            var policy=new AiController(new AiDifficultyProfile(1,0,1,1000,0,0,0,0,2,85,1000,1));
            var decision=policy.Decide(new AiObservation(current,roster,seat),committed);
            Assert.Equal(noAir ? InputBits.None : owner==0?InputBits.Right:InputBits.Left,decision.Bits);
            Assert.Equal(!noAir,decision.State.Action=="AirGuard");
        }
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void HeldBackWithoutContactMustNotDisplayAnUnavailableAirGuard(int owner)
    {
        var initial=Duel(owner,JumpKind.HighJump,attacking:false);
        int seat=1-owner;
        var def=Defender(null);
        var sim=new BattleSimulation(Roster(owner,Attacker(Hit()),def));
        var after=ReplayStep(sim,initial,owner).State.Fighter(seat);
        Assert.Equal(FighterLogicState.Airborne,after.LogicState);
        var frame=new PoseFrame(40,70,0,0,0,"#ffffff");
        var set=new AnimationSet("AirRuleProbe",[new("jump",[frame],true),
            new("air_guard",[frame],true),new("guard_hurt",[frame],true)],
            new Dictionary<string,string>{{"Airborne","jump"},{"AirBlockstun","guard_hurt"}});
        Assert.Equal("air_guard",AnimationResolver.ResolveClipName(after,set));
        bool disabled=Defender(true).Movement.NoAirGuard;
        Assert.Equal("jump",AnimationResolver.ResolveClipName(after,set,noAirGuard:disabled));
        Assert.Equal("jump",AnimationResolver.Resolve(after,set,0,noAirGuard:disabled).ClipName);
        Assert.Equal("air_guard",AnimationResolver.ResolveClipName(after,set,noAirGuard:false));
        Assert.Equal("guard_hurt",AnimationResolver.ResolveClipName(
            after with{LogicState=FighterLogicState.AirBlockstun},set,noAirGuard:disabled));
    }

    [Theory]
    [InlineData(1)] [InlineData(2)]
    public void TypedJsonAndAuthoringProjectionAreBackwardCompatible(int version)
    {
        foreach(bool? noAir in new bool?[]{null,false,true}) {
            string json=DefenderJson(noAir,version:version);
            var loaded=FighterAuthoring.Load(json,"air-rule.json");
            Assert.True(loaded.Ok,loaded.Diagnostic?.Reason);
            var view=JsonNode.Parse(loaded.View!.ToJson())!;
            Assert.Equal(noAir==true,view["movement"]!["noAirGuard"]?.GetValue<bool>()??false);
        }
        var invalid=JsonNode.Parse(DefenderJson(true,version:version))!;
        invalid["movement"]!["noAirGuard"]="true";
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(invalid.ToJsonString()));
        invalid["movement"]!["noAirGuard"]=null;
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(invalid.ToJsonString()));
    }
}
