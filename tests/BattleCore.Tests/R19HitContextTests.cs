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

public sealed class R19HitContextTests : IAsyncLifetime
{
    private static readonly string Repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
    private const int Start = 462;

    // Independent collision rig. No observations from the defender, native log or CSV are inputs.
    // Source elements 6..12,15..16,20..27,31..36 relative to attacker launch.
    private static readonly int[] Windows = [
        32,34,36,38,40,42,44,50,52,60,62,64,67,68,70,72,74,82,85,86,88,90,92
    ];

    private sealed record Strike(int tick, int[] box);
    private sealed record Geometry(Strike[] strikes, Dictionary<int,int[][][]> hurt);
    private static readonly Lazy<Task<Geometry?>> Private = new(async () =>
    {
        if (Environment.GetEnvironmentVariable("R19_D6_ARCHIVES") is not { Length: >0 } directory) return null;
        var start = new ProcessStartInfo("python") {
            WorkingDirectory=Repo, RedirectStandardOutput=true, RedirectStandardError=true,
            ArgumentList = { "-B","tools/R19E/literal_dispatch/hit_source.py","--archives",directory }
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree:true);
            throw new TimeoutException("Private extraction timed out.");
        }
        Assert.True(process.ExitCode==0,await error);
        var geometry = JsonSerializer.Deserialize<Geometry>(await output)!;
        Assert.Equal(Windows,geometry.strikes.Select(s=>s.tick));
        return geometry;
    });
    private Geometry? _source;
    public async Task InitializeAsync() => _source=await Private.Value;
    public Task DisposeAsync() => Task.CompletedTask;

    private FightRoster Roster(int seat)
    {
        var strikes = _source?.strikes ?? Windows.Select(t=>new Strike(t,[50,-55,70,-35])).ToArray();
        var hits = strikes.Select((strike, i) =>
        {
            int scale = Math.Max(1,22 >> i);
            int raw = (scale * 1000 + 144) / 145;
            int tick=strike.tick;
            int[] b=strike.box;
            FixedPoint Half(int value) => FixedPoint.FromFraction(value,2);
            return new AttackDefinition(Half(b[0]+b[2]),-Half(b[1]+b[3]),Half(b[2]-b[0]),Half(b[3]-b[1]),
                tick-32,tick-32,damage:(raw+1)/2,
                hitstunFrames:19,hitstopByOutcome:new(new(0,1),default),contactGroup:i+1,contactOnEdge:true);
        }).ToArray();
        var attacker = new FighterDefinition("contact-probe",
            [new CommandDefinition("start",[],InputBits.LightPunch,bufferLifetimeFrames:0)],
            [new MoveDefinition("pulse","start",32,61,1,attacks:hits)]);
        var recipient = FightRoster.CreateEmpty().Fighter(seat);
        return seat==0 ? new(recipient,attacker) : new(attacker,recipient);
    }

    internal static BattleState Birth(int halfGap = 30) => new(0, [
        FighterState.Create(0,1000,-halfGap,Facing.Right),
        FighterState.Create(1,1000,halfGap,Facing.Left)
    ],BattleState.CurrentStateVersion);

    internal static FrameInput Keys(int seat,int frame,InputBits recipient=0)
    {
        var attacker = frame==0 ? InputBits.LightPunch : 0;
        return seat==0 ? new(frame,recipient,attacker) : new(frame,attacker,recipient);
    }

    internal HitContextProbe Probe(int seat,int palette)
    {
        var poses=new Dictionary<(int,int),FighterDefinition>();
        if (_source!=null)
            foreach (var (action,frames) in _source.hurt)
                for (int i=0;i<frames.Length;i++)
                {
                    var boxes=frames[i].Select(b=>new FixedRect(b[0],b[2],-b[3],-b[1])).ToArray();
                    poses.Add((action,i+1), new FighterDefinition("pose",[],[],
                        groundHurtboxes:new GroundHurtboxes(boxes,boxes,hitstun:boxes,hitstunRecoveryFrames:19)));
                }
        return new HitContextProbe(Roster(seat),seat,palette,poses);
    }

    [Theory]
    [InlineData(549,20,801)]
    [InlineData(551,21,797)]
    public void UninitializedHitKeepsThePreGlobalLife(int t,int hits,int life)
    {
        var sim = new BattleSimulation(Probe(0,12),observeReceiver:true);
        var s = Birth();
        for (int frame=0;frame<t-Start;frame++)
            s=sim.Step(s,Keys(0,frame)).State;
        var owner=BattleCheckpoint.Read(BattleCheckpoint.Write(s)).Fighter(0);
        Assert.Equal(hits,owner.Combo.Count);
        Assert.Equal(life,owner.Health);
        Assert.Equal(0,owner.HitstopRemainingFrames);
    }

    [Theory]
    [InlineData("chain",0,3)]
    [InlineData("chain",1,3)]
    [InlineData("palette11",0,0)]
    [InlineData("palette11",1,0)]
    [InlineData("recover",0,4)]
    [InlineData("recover",1,4)]
    public void ContactToGlobalToBodySurvivesEveryCheckpoint(string scenario,int seat,int selections)
    {
        int palette=scenario=="palette11" ? 11 : 12;
        var proof=File.ReadAllLines(Path.Combine(Repo,"docs/r19-global-literal-real-source/frames.csv"));
        var header=proof[0].Split(',');
        var rows=proof.Skip(1).Select(line=>line.Split(',')).Where(r=>r[0]==scenario)
            .Select(r=>header.Zip(r).ToDictionary(p=>p.First,p=>p.Second))
            .ToDictionary(r=>int.Parse(r["t"]));
        Dictionary<int,Dictionary<string,string>> Native(string file,string key)
        {
            var text=File.ReadAllLines(Path.Combine(Repo,"docs/r19-global-literal-hit-context",file));
            var fields=text[0].Split(',');
            return text.Skip(1).Select(line=>line.Split(',')).Where(r=>r[0]==scenario)
                .Select(r=>fields.Zip(r).ToDictionary(p=>p.First,p=>p.Second))
                .ToDictionary(r=>int.Parse(r[key]));
        }
        var impacts=Native("native.csv","contact");
        var clocks=Native("native.clocks.csv","t");
        var probe=Probe(seat,palette);
        var sim=new BattleSimulation(probe,observeReceiver:true);
        var state=Birth();
        int contacts=0,selected=0,recovered=0;
        for (int t=Start;t<=555;t++)
        {
            var input=Keys(seat,t-Start,scenario=="recover" && t==551 ? HitContextProbe.Recovery : 0);
            var bytes=BattleCheckpoint.Write(state);
            var step=sim.Step(state,input);
            var replay=new BattleSimulation(Probe(seat,palette),observeReceiver:true)
                .Step(BattleCheckpoint.Read(bytes),input);
            Assert.Equal(bytes,BattleCheckpoint.Write(state));
            Assert.Equal(BattleCheckpoint.Write(step.State),BattleCheckpoint.Write(replay.State));
            Assert.Equal(step.ReceiverObservation,replay.ReceiverObservation);
            Assert.Equal(step.Contacts,replay.Contacts);
            Assert.Equal(step.Events,replay.Events);
            var trace=Assert.IsType<HitDecision>(step.ReceiverObservation);
            var f=step.State.Fighter(seat);
            Assert.Null(step.State.Fighter(1-seat).HitContext);
            var context=Assert.IsType<SourceHitContext>(f.HitContext);
            Assert.Equal((seat,palette),(context.Seat,context.Palette));
            Assert.Equal(state.Fighter(seat).HitContext?.Root ?? HitRoot.Standing,trace.Before);
            Assert.Equal(0,f.HitstopRemainingFrames);
            Assert.Equal(state.Fighter(seat).Health-trace.Before.Damage,f.Health);
            Assert.Equal(0,trace.End.Shake);
            var root=context.Root;
            if (step.Contacts.Count>0)
            {
                var contact=Assert.Single(step.Contacts);
                Assert.Equal(seat,contact.TargetId);
                Assert.Equal(contacts++,contact.AttackIndex);
                var hit=Assert.Single(step.Events,e=>e.Type==BattleEventType.Hit);
                Assert.Equal(hit.Amount,root.Damage);
                Assert.Equal(1,root.Shake);
                Assert.True(root.Pending);
                Assert.Equal((trace.End.Action,trace.End.Clock),(root.Action,root.Clock));
                Assert.Single(step.ContactBoxes);
                var impact=impacts[t];
                int Read(string key)=>int.Parse(impact[key]);
                var pose=trace.Collision;
                Assert.Equal((Read("contactAnim"),Read("contactElem"),Read("contactClock")),
                    (pose.Action,pose.Element,pose.Clock));
                Assert.Equal((Read("hit"),Read("damage"),Read("pending"),Read("lifeBefore")),
                    (root.Hits,root.Damage,root.Number,f.Health));
            }
            else Assert.Equal(trace.End,root);
            Assert.Equal((contacts,contacts),(root.Hits,f.Combo.Count));
            state=step.State;
            if (t<494) continue;
            var row=rows[t];
            int N(string key)=>int.Parse(row[key]);
            void Same(string key,int value)=>Assert.True(N(key)==value,$"{scenario} P{seat+1} t{t} {key} native={row[key]} core={value}");
            var b=trace.Before;
            int At(string key)=>int.Parse(clocks[t][key]);
            Assert.Equal((At("gateY100"),At("gateVelY100"),At("endY100"),At("endVelY100")),
                (b.FallPosition,b.FallSpeed,root.FallPosition,root.FallSpeed));
            Assert.Equal((0,57),(At("v51"),At("minusRejected")));
            Same("state",b.Number);
            if (!b.Ctrl) Same("time",b.Time); // launch starts at a neutral loop boundary
            Same("ctrl",b.Ctrl?1:0);
            Same("pending",b.Pending?1:0);
            Same("anim",b.Action);
            Same("elem",b.Element);
            Same("animTime",b.AnimTime);
            Same("clock",b.Clock);
            Same("hp",f.HitstopRemainingFrames);
            Same("damage",b.Damage);
            Same("shake",b.Shake);
            Same("hits",b.Hits);
            Same("v8",b.V8);
            Same("after190",trace.After190);
            Same("at192",trace.At192);
            Same("visited",trace.Selected ? 192 : 249);
            Same("minusOne",trace.MinusOne.Number);
            if (!b.Ctrl) Same("mTime",trace.MinusOne.Time);
            Same("mCtrl",trace.MinusOne.Ctrl?1:0);
            Same("mPending",trace.MinusOne.Pending?1:0);
            Same("end",root.Number);
            Same("endTime",root.Time);
            Same("endCtrl",root.Ctrl?1:0);
            Same("endPending",root.Pending?1:0);
            Same("endAnim",root.Action);
            Same("endElem",root.Element);
            Same("endClock",root.Clock);
            Same("endAnimTime",root.AnimTime);
            Same("life",f.Health);

            var chain=row["chain"].Split('|');
            Assert.Equal(chain.Contains("S-2>5050"),trace.Selected);
            Assert.DoesNotContain(chain,e=>e.StartsWith("S-1>"));
            Assert.Equal(chain.Where(e=>e.StartsWith('I')).Select(e=>int.Parse(e[1..])),
                new[]{trace.Initialized,trace.Successor}.OfType<int>());
            if (trace.Selected)
            {
                selected++;
                Assert.Equal((5050,0,false),(trace.MinusOne.Number,trace.MinusOne.Time,trace.MinusOne.Ctrl));
                Assert.Equal((b.Action,b.Clock),(trace.MinusOne.Action,trace.MinusOne.Clock));
                Assert.Equal(5050,trace.Initialized);
                Assert.Equal(5050,trace.Restart);
                Assert.Equal((5050,1),(trace.End.Action,trace.End.Clock));
                Assert.Equal('y',row["body"][1]);
            }
            if (trace.Recovered)
            {
                recovered++;
                Assert.Equal((551,5050,5200),(t,trace.MinusOne.Number,trace.End.Number));
                Assert.Equal("nyndy",row["body"]);
            }
            if (t==549 || t==551)
            {
                Assert.Equal((5000,0,5002,1,4,1),(b.Number,b.Time,b.Action,b.Clock,b.Damage,b.Shake));
                Assert.Equal(t==551 && palette==12,trace.Selected);
            }
        }
        Assert.Equal((23,selections,scenario=="recover"?1:0),(contacts,selected,recovered));
        Assert.Throws<NotSupportedException>(()=>sim.Step(state,FrameInput.Empty(state.Frame)));
    }

    [Fact]
    public void WhiffsCannotMintAReceiverHistory()
    {
        var sim=new BattleSimulation(Probe(1,12),observeReceiver:true);
        var state=Birth(220);
        for (int i=0;i<=93;i++)
        {
            var step=sim.Step(state,Keys(1,i));
            Assert.Empty(step.Contacts);
            Assert.False(step.ReceiverObservation!.Selected);
            state=step.State;
        }
        var f=BattleCheckpoint.Read(BattleCheckpoint.Write(state)).Fighter(1);
        Assert.True(f.HitContext!.Root.Ctrl);
        Assert.Equal((0,0,1000),(f.HitContext.Root.Hits,f.HitContext.Root.V8,f.Health));
    }

    [Fact]
    public void RealStopIsNotReceiverShakeAndTheDefaultHostRemainsUnchanged()
    {
        var ordinary=new BattleSimulation(Roster(0));
        var s=Birth();
        for (int i=0;i<=32;i++) s=ordinary.Step(s,Keys(0,i)).State;
        var victim=s.Fighter(0);
        Assert.Equal((924,1),(victim.Health,victim.HitstopRemainingFrames));
        Assert.Null(victim.HitContext);
        var sim=new BattleSimulation(Probe(0,12),observeReceiver:true);
        Assert.Throws<NotSupportedException>(()=>sim.Step(s,Keys(0,s.Frame)));
        var start=Birth();
        foreach (var frozen in new[]{
            new BattleState(0,start.Fighters,start.StateVersion,scriptedPause:new(1,0,true)),
            new BattleState(0,start.Fighters,start.StateVersion,superPause:new(1,2,0))})
            Assert.Throws<NotSupportedException>(()=>sim.Step(frozen,Keys(0,0)));
        Assert.Throws<NotSupportedException>(()=>sim.Step(start,Keys(0,0,HitContextProbe.Recovery)));
        Assert.Throws<NotSupportedException>(()=>sim.Step(start,Keys(0,0,InputBits.LightKick)));
        Assert.Throws<ArgumentException>(()=>Probe(1,10));
    }

    [Fact]
    public void RestoreRejectsForgedOwnerPendingHistoryClockAndUnsupportedHost()
    {
        var sim=new BattleSimulation(Probe(0,12),observeReceiver:true);
        var s=Birth();
        for (int i=0;i<551-Start;i++) s=sim.Step(s,Keys(0,i)).State;
        var bytes=BattleCheckpoint.Write(s);
        var input=Keys(0,s.Frame);
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(Roster(0)).Step(s,input));
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(Probe(0,11),true).Step(s,input));
        Assert.Throws<NotSupportedException>(()=>new BattleSimulation(Probe(1,12),true).Step(s,input));
        foreach (var (key,value) in new (string,object)[]{
            ("Seat",1),("Contacts",0),("Contacts",s.Fighter(0).HitContext!.Contacts ^ 3UL),("Time",1),("Number",5020),("Ctrl",true),("Pending",false),
            ("V8",207),("Action",5050),("Clock",2),("Damage",0),("Shake",0),("Hits",20)})
        {
            var node=System.Text.Json.Nodes.JsonNode.Parse(bytes)!;
            var ctx=node["Fighters"]![0]!["State"]!["HitContext"]!;
            var section=key is "Seat" or "Contacts" ? ctx : ctx["Root"]!;
            section[key]=JsonSerializer.SerializeToNode(value);
            Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(node)));
        }
        var moved=System.Text.Json.Nodes.JsonNode.Parse(bytes)!;
        var far=System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(Birth(220)))!;
        for (int seat=0;seat<2;seat++)
            moved["Fighters"]![seat]!["State"]!["PositionX"]=far["Fighters"]![seat]!["State"]!["PositionX"]!.DeepClone();
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(moved)));
        var recovered=sim.Step(s,Keys(0,s.Frame,HitContextProbe.Recovery)).State;
        var cleared=System.Text.Json.Nodes.JsonNode.Parse(BattleCheckpoint.Write(recovered))!;
        cleared["Fighters"]![0]!["State"]!["Recognition"]!["Presses"]!.AsArray().Clear();
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(cleared)));
        var missing=System.Text.Json.Nodes.JsonNode.Parse(bytes)!;
        missing["Fighters"]![0]!["State"]!.AsObject().Remove("HitContext");
        Assert.Throws<JsonException>(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(missing)));
        Assert.Equal(bytes,BattleCheckpoint.Write(s));
    }
}
