using System.Diagnostics;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19LiteralLiveTests : IAsyncLifetime
{
    private static readonly string Repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
    private JsonElement _documents;
    public async Task InitializeAsync() => _documents = await Documents.Value;
    public Task DisposeAsync() => Task.CompletedTask;

    // Drain the pipes while the generator runs, even when xUnit's worker slots are full.
    private static readonly Lazy<Task<JsonElement>> Documents = new(async () =>
    {
        var start = new ProcessStartInfo("python", "-B tools/R19E/literal_dispatch/live.py") {
            WorkingDirectory=Repo, RedirectStandardOutput=true, RedirectStandardError=true
        };
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree:true);
            throw new TimeoutException("Literal fixture generation exceeded 120 seconds.");
        }
        Assert.True(process.ExitCode == 0, await stderr);
        using var json = JsonDocument.Parse(await stdout);
        return json.RootElement.Clone();
    });

    internal FightRoster Roster(string name, int seat)
    {
        var doc = _documents.GetProperty(name);
        var actor = FighterDataLoader.LoadExperimentalLiteralRoot(doc.GetRawText(),name).Definition;
        var peer = FightRoster.CreateEmpty().Fighter(1-seat);
        return seat == 0 ? new(actor, peer) : new(peer, actor);
    }

    internal static BattleState Birth() => new(0, [
        FighterState.Create(0,1000,-55,Facing.Right), FighterState.Create(1,1000,55,Facing.Left)
    ], BattleState.CurrentStateVersion);

    internal static FrameInput Input(int frame, int seat) => frame != 8 ? FrameInput.Empty(frame) :
        new(frame,seat==0 ? InputBits.LightPunch : 0,seat==1 ? InputBits.LightPunch : 0);

    [Fact]
    public void SelectedRootInterruptsRealLaunchAtTimeOne()
    {
        var sim = new BattleSimulation(Roster("override",0),experimentalLiteralRoot:true);
        var state = Birth();
        for(int t=0;t<=8;t++)
            state=sim.Step(state,Input(t,0)).State;
        Assert.Equal("410",state.Fighter(0).MoveId);
        var next=sim.Step(state,Input(9,0)).State;
        Assert.Null(next.Fighter(0).MoveId);
        Assert.Equal(19,next.Fighter(0).SourceLiteral!.State);
    }

    private BattleSimulation Live(string name, int seat) =>
        new(Roster(name,seat),experimentalLiteralRoot:true);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LiveAndRestoredDuelMatchEveryNativeTick(int seat)
    {
        var csv=File.ReadAllLines(Path.Combine(Repo,"docs/r19-global-literal-dispatch/frames.csv"));
        var header=csv[0].Split(',');
        foreach(var name in new[]{"first","reverse","fallback","miss","override"})
        {
            var rows=csv.Skip(1).Select(line=>line.Split(','))
                .Where(r=>r[0]==name && int.Parse(r[1])==seat+1)
                .Select(r=>header.Zip(r).ToDictionary(p=>p.First,p=>p.Second)).ToArray();
            Assert.Equal(11,rows.Length);
            var sim=Live(name,seat);
            var state=Birth();
            for(int t=0;t<=18;t++)
            {
                var bytes=BattleCheckpoint.Write(state);
                var input=Input(t,seat);
                var observed=sim.Step(state,input);
                var replay=Live(name,seat).Step(BattleCheckpoint.Read(bytes),input);
                Assert.Equal(bytes,BattleCheckpoint.Write(state));
                Assert.Equal(BattleCheckpoint.Write(observed.State),BattleCheckpoint.Write(replay.State));
                Assert.Equal(input,observed.Input);
                Assert.Empty(observed.Contacts);
                var before=state.Fighter(seat).SourceLiteral;
                state=observed.State;
                Assert.Null(state.Fighter(1-seat).SourceLiteral);
                Assert.Empty(state.Fighter(1-seat).RecognitionState.Presses);
                var f=state.Fighter(seat);
                var root=Assert.IsType<SourceLiteralState>(f.SourceLiteral);
                Assert.Equal(seat,root.Seat);
                if(t<8)
                {
                    Assert.True(root.Ctrl);
                    Assert.Equal(0,root.State);
                    Assert.Equal(36+t,root.Time);
                    Assert.Null(f.MoveId);
                    continue;
                }
                var row=rows[t-8];
                Assert.Equal(t,int.Parse(row["t"]));
                Assert.Equal(int.Parse(row["start"]),before!.State);
                Assert.Equal(int.Parse(row["time"]),before.Time);
                Assert.Equal(int.Parse(row["end"]),root.State);
                Assert.Equal(int.Parse(row["endTime"]),root.Time);
                Assert.Equal(root.State==410 ? "410" : null,f.MoveId);
                Assert.Equal(8,root.LaunchFrame);
                if(t==8)
                {
                    var press=Assert.Single(f.RecognitionState.Presses);
                    Assert.Equal(InputBits.LightPunch,press.Bits);
                    Assert.True(press.Consumed && press.UsedByMove);
                    Assert.Equal("launch",f.RecognitionState.Last!.CommandId);
                }
                var path=row["path"].Split('|');
                Assert.Contains($"-2({before.State}/{before.Time}/{(before.Ctrl?1:0)}/0)",path);
                Assert.Contains($"-10({root.State}/{root.Time-1}/{(root.Ctrl?1:0)}/0)",path);
                var selections=path.Where(p=>p.StartsWith('S') && !p.StartsWith("ST@")).ToArray();
                int? Number(string? token) => token==null ? null : int.Parse(token[1..]);
                Assert.Equal(t==8 ? null : Number(selections.FirstOrDefault()),root.MinusTwo);
                Assert.Equal(Number(selections.LastOrDefault()),root.MinusOne ?? root.MinusTwo);
                Assert.Equal(Number(path.SingleOrDefault(p=>p.StartsWith('I'))),root.Initialized);
                foreach(var key in header.Where(k=>k.StartsWith('v')))
                    Assert.Equal(row[key],root.Bank.TryGetValue(key,out int value) ? value.ToString() : "");
            }
            Assert.Throws<ArgumentException>(()=>sim.Step(state,FrameInput.Empty(state.Frame)));
        }
    }

    [Fact]
    public void AnotherPhysicalPressCannotReenterLaunchFromCtrlTarget()
    {
        var sim=Live("override",1);
        var s=Birth();
        for(int t=0;t<10;t++) s=sim.Step(s,Input(t,1)).State;
        var press=new FrameInput(10,0,InputBits.LightPunch);
        var result=sim.Step(s,press).State;
        Assert.Equal(BattleCheckpoint.Write(result),BattleCheckpoint.Write(
            Live("override",1).Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),press).State));
        var f=result.Fighter(1);
        Assert.Contains(f.RecognitionState.Presses,p=>p.Frame==10 && p.Consumed && !p.UsedByMove);
        Assert.Null(f.MoveId);
        Assert.True(f.SourceLiteral!.Ctrl);
        Assert.Equal(19,f.SourceLiteral.State);
        Assert.Equal(2,f.SourceLiteral.Time);
        Assert.Null(f.SourceLiteral.Initialized);
        Assert.Equal(42,f.SourceLiteral.Bank["v25"]);
    }

    [Fact]
    public void RejectUnprovedDocumentsAndHostBeforeSimulation()
    {
        var json=_documents.GetProperty("first").GetRawText();
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(json));
        foreach(var (key,value) in new[]{
            ("\"single\"","\"turns\""),("\"1.0\"","\"1.1\""),("\"Target\":17","\"Target\":\"var(0)\""),
            ("\"Target\":18","\"Target\":88"),("\"18\":[","\"17\":["),("\"Origin\":410","\"Origin\":0"),
            ("\"LightPunch\"","\"HeavyPunch\"")})
        {
            Assert.Contains(key,json);
            Assert.Throws<FighterDataException>(()=>FighterDataLoader.LoadExperimentalLiteralRoot(json.Replace(key,value),"fault"));
        }
        var roster=Roster("first",0);
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(roster));
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(experimentalLiteralRoot:true));
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(roster,sourceMatch:new(1,0,0,2,5),experimentalLiteralRoot:true));
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(new(roster.Player1,roster.Player1),experimentalLiteralRoot:true));
    }

    [Fact]
    public void RefusePauseDeathCloseRangeAndWrongCheckpointAtDecision()
    {
        var sim=Live("first",0);
        var s=Birth();
        for(int t=0;t<9;t++) s=sim.Step(s,Input(t,0)).State;
        var before=BattleCheckpoint.Write(s);
        var input=FrameInput.Empty(9);
        var f=s.Fighter(0);
        BattleState Replace(FighterState owner, ScriptedPauseState pause=default, SuperPauseState super=default) =>
            new(s.Frame,[owner,s.Fighter(1)],s.StateVersion,scriptedPause:pause,superPause:super);
        foreach(var invalid in new[]{Replace(f with {Health=0}),Replace(f with {HitstopRemainingFrames=1}),
            Replace(f with {Recognition=null}),Replace(f with {PositionX=20}),Replace(f,new(1,0,true)),Replace(f,super:new(0,4,1)),
            Replace(f,super:new(1,4,0)),Replace(f with {SourceLiteral=null})})
            Assert.Throws<ArgumentException>(()=>sim.Step(invalid,input));
        foreach(var wrong in new[]{new BattleSimulation(),Live("reverse",0),Live("first",1)})
            Assert.Throws<ArgumentException>(()=>wrong.Step(BattleCheckpoint.Read(before),input));
        Assert.Throws<ArgumentException>(()=>sim.Step(s,new(9,InputBits.Up,0)));
        Assert.Throws<ArgumentException>(()=>sim.Step(s,new(9,0,InputBits.LightPunch)));
        Assert.Equal(before,BattleCheckpoint.Write(s));
        var next=sim.Step(s,input).State;
        Assert.Equal(17,next.Fighter(0).SourceLiteral!.Initialized);
        var node=System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(next))!;
        var root=node["Fighters"]![0]!["State"]!["SourceLiteral"]!;
        BattleState Restore() => BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(node));
        var resumed=FrameInput.Empty(next.Frame);
        root["Bank"]!["v22"]=999;
        Assert.Throws<ArgumentException>(()=>sim.Step(Restore(),resumed));
        root["Bank"]!["v22"]=1;
        string fingerprint=root["Fingerprint"]!.GetValue<string>();
        var miss=Live("miss",0);
        root["Fingerprint"]=miss.Step(Birth(),FrameInput.Empty(0)).State.Fighter(0).SourceLiteral!.Fingerprint;
        Assert.Throws<ArgumentException>(()=>miss.Step(Restore(),resumed));
        root["Fingerprint"]=fingerprint;
        Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(Restore()));
        root["Time"]=2;
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(node)));
        root["Time"]=1;
        root["Bank"]!.AsObject().Remove("v23");
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(node)));
        root["Bank"]!["v23"]=42;
        root["Seat"]=1;
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(node)));
    }
}
