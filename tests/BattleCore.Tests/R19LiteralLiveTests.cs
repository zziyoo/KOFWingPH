using System.Diagnostics;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19LiteralLiveTests
{
    private static readonly string Repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
    private static readonly Lazy<JsonElement> Documents = new(() =>
    {
        var start = new ProcessStartInfo("python", "-B tools/R19E/literal_dispatch/live.py") {
            WorkingDirectory=Repo, RedirectStandardOutput=true, RedirectStandardError=true
        };
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(120000));
        Assert.True(process.ExitCode == 0, stderr.GetAwaiter().GetResult());
        using var json = JsonDocument.Parse(stdout.GetAwaiter().GetResult());
        return json.RootElement.Clone();
    });

    private static FightRoster Roster(string name, int seat)
    {
        var doc = Documents.Value.GetProperty(name);
        var actor = FighterDataLoader.Load(doc.GetProperty("fighter").GetRawText());
        var peer = FightRoster.CreateEmpty().Fighter(1-seat);
        return seat == 0 ? new(actor, peer) : new(peer, actor);
    }

    private static BattleState Birth() => new(0, [
        FighterState.Create(0,1000,-55,Facing.Right), FighterState.Create(1,1000,55,Facing.Left)
    ], BattleState.CurrentStateVersion);

    private static FrameInput Input(int frame, int seat) => frame != 8 ? FrameInput.Empty(frame) :
        new(frame,seat==0 ? InputBits.LightPunch : 0,seat==1 ? InputBits.LightPunch : 0);

    [Fact]
    public void SelectedRootInterruptsRealLaunchAtTimeOne()
    {
        var sim = new BattleSimulation(Roster("override",0));
        var state = Birth();
        for(int t=0;t<=8;t++)
            state=sim.Step(state,Input(t,0)).State;
        Assert.Equal("410",state.Fighter(0).MoveId);
        var next=sim.Step(state,Input(9,0)).State;
        Assert.Null(next.Fighter(0).MoveId);
    }
}
