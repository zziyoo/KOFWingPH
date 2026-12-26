using System.Diagnostics;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19HitContextTests
{
    private static readonly string Repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
    private const int Start = 462;

    // Independent collision rig. No observations from the defender, native log or CSV are inputs.
    // Source elements 6..12,15..16,20..27,31..36 relative to attacker launch.
    private static readonly int[] Windows = [
        32,34,36,38,40,42,44,50,52,60,62,64,67,68,70,72,74,82,85,86,88,90,92
    ];

    private static FightRoster Roster(int seat)
    {
        var hits = Windows.Select((tick, i) =>
        {
            int scale = Math.Max(1,22 >> i);
            int raw = (scale * 1000 + 144) / 145;
            return new AttackDefinition(60,45,10,10,tick-32,tick-32,damage:(raw+1)/2,
                hitstunFrames:19,hitstopByOutcome:new(new(0,1),default),contactGroup:i+1,contactOnEdge:true);
        }).ToArray();
        var attacker = new FighterDefinition("contact-probe",
            [new CommandDefinition("start",[],InputBits.LightPunch,bufferLifetimeFrames:0)],
            [new MoveDefinition("pulse","start",32,61,1,attacks:hits)]);
        var recipient = FightRoster.CreateEmpty().Fighter(seat);
        return seat==0 ? new(recipient,attacker) : new(attacker,recipient);
    }

    private static BattleState Birth(int halfGap = 30) => new(0, [
        FighterState.Create(0,1000,-halfGap,Facing.Right),
        FighterState.Create(1,1000,halfGap,Facing.Left)
    ],BattleState.CurrentStateVersion);

    private static FrameInput Keys(int seat,int frame,InputBits recipient=0)
    {
        var attacker = frame==0 ? InputBits.LightPunch : 0;
        return seat==0 ? new(frame,recipient,attacker) : new(frame,attacker,recipient);
    }

    [Theory]
    [InlineData(549,20,801)]
    [InlineData(551,21,797)]
    public void UninitializedHitKeepsThePreGlobalLife(int t,int hits,int life)
    {
        var sim = new BattleSimulation(Roster(0));
        var s = Birth();
        for (int frame=0;frame<t-Start;frame++)
            s=sim.Step(s,Keys(0,frame)).State;
        var owner=BattleCheckpoint.Read(BattleCheckpoint.Write(s)).Fighter(0);
        Assert.Equal(hits,owner.Combo.Count);
        Assert.Equal(life,owner.Health);
        Assert.Equal(0,owner.HitstopRemainingFrames);
    }
}
