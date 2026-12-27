using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class R19CommandBranchTests
{
    private const int Opening = 385;
    private static byte[] Slice(string folder, string file) => File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "../../../../../docs", "r19-root-command-" + folder, file + ".json"));
    private static bool Training(string name) => name is "pause" or "super" or "control";
    private static string Center(string name) => name.Replace("Wall", "");
    private static bool Near(string name) => Center(name) is "near" or "nearGuard";
    private static int End(string name) => Center(name) switch {
        "near" or "nearGuard" => 36, "pause" or "super" => 61, "control" => 54, "miss" => 60,
        _ => throw new ArgumentException()
    };

    // Identical rosters, physical positions, key edges and assertions are
    // compiled against both assemblies. Only the opt-in argument differs.
    private static RootReversalPlan Plan(int seat, string name)
    {
        var birth = new SourceObjectPlan.CommandBirth(Slice("helper-source-birth", "slice"), 30, 356,
            Slice("projectile", "shot"), Slice("impact", "impact"), branch: Near(name) ? CommandBranch.Near :
                Training(name) ? CommandBranch.Training : CommandBranch.Jump);
        bool close = Near(name);
        int move = close ? 205 : 200;
        var jab = new MoveDefinition("Jab", "jab", close ? 3 : 6, 1, close ? 11 : 13, MoveAllowedStates.Standing,
            [new AttackDefinition(close ? 44 : 60, close ? 70 : 40, close ? 15 : 32, close ? 20 : 30,
                damage: 78, hitstopFrames: 10, hitstunFrames: 12,
                groundKnockback: FixedPoint.FromFraction(15, 2), groundKnockbackFriction: 1)]);
        var peer = new MoveDefinition("Peer", "peer", 6, 1, 14, MoveAllowedStates.Standing,
            [new AttackDefinition(60, 40, 32, 30, damage: 10)]);
        var a = new FighterDefinition("North", [
            new CommandDefinition("jab", [], InputBits.LightPunch), birth.Command()], [jab], groundBodyWidths: new(15, 16));
        var b = new FighterDefinition("South", [new CommandDefinition("peer", [], InputBits.HeavyPunch)], [peer],
            movement: new MovementDefinition(2, FixedPoint.FromFraction(24,10), 3, 5,
                FixedPoint.FromFraction(83,10), FixedPoint.FromFraction(46,100), 4, velocityBeforeGravity: true),
            groundBodyWidths: Training(name) ? new(12, 12) : new(18, 18));
        var bank = new RootBank(12, [new("Jab", move, move)], [new(1100, false, 1100)],
            minus1: [new RootBufferedRoute(19, 1100)], sourceBirth: birth);
        var other = new RootBank(1, [new("Peer", 100, 100)], []);
        return seat == 0 ? new(new(a, b), bank, other) : new(new(b, a), other, bank);
    }

    private static BattleState Start(int seat, string name)
    {
        int hp = Training(name) ? 1800 : 1200;
        bool wall = name.EndsWith("Wall", StringComparison.Ordinal);
        int left = wall ? seat == 0 ? 95 : -145 : -60;
        int right = wall ? seat == 0 ? 145 : -95 : Near(name) ? -10 : 20;
        return new(0, [FighterState.Create(0, seat == 0 ? 1000 : hp, left, Facing.Right),
            FighterState.Create(1, seat == 1 ? 1000 : hp, right, Facing.Left)],
            BattleState.CurrentStateVersion);
    }

    private static FrameInput Input(int seat, string name, int i)
    {
        int t = i - Opening;
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        var actor = t switch {
            8 or 18 => InputBits.LightPunch, 15 => InputBits.Down, 16 => InputBits.Down | forward,
            17 => forward, _ => InputBits.None
        };
        var peer = t switch {
            15 when !Training(name) => InputBits.HeavyKick,
            >= 33 when Center(name) == "nearGuard" => forward,
            51 when name == "pause" => InputBits.LightKick,
            51 when name == "super" => InputBits.HeavyKick,
            >= 40 and <= 47 when name == "miss" => InputBits.Up,
            _ => InputBits.None
        };
        return seat == 0 ? new(i, actor, peer) : new(i, peer, actor);
    }

    internal static BattleState Through(int seat, string name)
    {
        var sim = BattleSimulation.ForRootReversal(Plan(seat, name));
        var state = Start(seat, name);
        for (int i = 0; i <= Opening + End(name); ++i)
            state = sim.Step(state, Input(seat, name, i)).State;
        return state;
    }

    [Theory]
    [InlineData(0, "near")]
    [InlineData(1, "near")]
    [InlineData(0, "nearGuard")]
    [InlineData(1, "nearGuard")]
    [InlineData(0, "control")]
    [InlineData(1, "control")]
    [InlineData(0, "pause")]
    [InlineData(1, "pause")]
    [InlineData(0, "super")]
    [InlineData(1, "super")]
    [InlineData(0, "miss")]
    [InlineData(1, "miss")]
    [InlineData(0, "nearWall")]
    [InlineData(1, "nearWall")]
    [InlineData(0, "nearGuardWall")]
    [InlineData(1, "nearGuardWall")]
    public void FirstOutcome(int seat, string name)
    {
        var state = Through(seat, name);
        var peer = state.Fighter(1-seat);
        var owner = state.Fighter(seat);
        var cmd = owner.RootReversal!.SourceCommands!;
        var receipt = cmd.Impact!.Receipt;
        int shot = Near(name) ? 35 : name is "pause" or "super" ? 59 : 52;
        Assert.Equal(Opening + shot, cmd.Launch!.Projectile.Born);
        Assert.Equal(Near(name) ? 106 : 117, cmd.Impact.Payload!.Hit);
        if (name == "miss")
        {
            Assert.Null(receipt);
            Assert.True(peer.IsAirborne);
            Assert.Equal((1125, 15, 1), (peer.Health, peer.Power, cmd.Launch.Projectile.RemainingHits));
            return;
        }
        Assert.Equal(Opening + End(name) - 1, receipt!.Frame);
        Assert.Equal((seat, 1-seat, 1, 8111), (receipt.Owner, receipt.Target, receipt.Time, receipt.Action));
        Assert.Equal(Center(name) == "nearGuard" ? 1 : 0, receipt.Type);
        Assert.Equal(Near(name) ? Center(name) == "near" ? 1014 : 1110 : 1609, peer.Health);
        Assert.Equal(Near(name) ? 187 : name == "control" ? 205 : 203, owner.Power);
        Assert.Equal((30, 0), (peer.Power, cmd.Launch.Projectile.RemainingHits));
    }
}
