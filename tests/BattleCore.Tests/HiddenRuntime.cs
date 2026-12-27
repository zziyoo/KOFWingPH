using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using E3 = NewKOF.BattleCore.Tests.ReflectionHelperTests;
using Wire = NewKOF.BattleCore.Tests.ReflectionSourceTests;
using static NewKOF.BattleCore.Tests.HiddenRuntime;

namespace NewKOF.BattleCore.Tests;

public static class HiddenRuntime
{
    internal const string Special = "CloneZero2000Special1000";
    internal static string Source(int id) => "CloneZero2000" + (id == 265 ? "Special" : "Normal") + id;
    internal static JsonNode Read(string path) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,path)))!;

    internal static JsonObject Envelope() => new()
    {
        ["hidden"] = true, ["optIn"] = "ground-reflection-v1",
        ["fighter"] = Read("data/fighters/r17/CloneZero2000.json"), ["route"] = Read("route.json"),
        ["settlement"] = Read("settlement.json"), ["reflection"] = Read("Fixtures/ReflectionSource.json"),
        ["strikeBox"] = new JsonArray(24,78,29,108)
    };
    public static FighterDefinition Zero { get; } = FighterDataLoader.LoadHiddenSequence(
        Environment.GetEnvironmentVariable("NEWKOF_HIDDEN_SEQUENCE") is { } path
            ? File.ReadAllText(path) : Envelope().ToJsonString());

    public static FrameInput Input(JsonNode sample, int t)
    {
        var windows = sample["scenario"]!["inputs"]!.AsArray();
        InputBits Keys(int side) => windows.Where(w => (int)w!["seat"]! == side &&
            t >= (int)w["startRS2"]! && t < (int)w["startRS2"]! + (int)w["lenRS2"]!)
            .Aggregate(InputBits.None, (bits,w) => bits | w!["buttons"]!.AsArray().Aggregate(InputBits.None,
                (pressed,key) => pressed | (key!.ToString() switch
                {
                    "down" => InputBits.Down, "right" => InputBits.Right, "left" => InputBits.Left,
                    "x" => InputBits.LightPunch, "y" => InputBits.HeavyPunch, "a" => InputBits.LightKick,
                    "b" => InputBits.HeavyKick, _ => throw new InvalidDataException(key.ToString())
                })));
        return new FrameInput(t, Keys(0), Keys(1));
    }

    public static BattleState Start(int x, int y, int seat, int hp = 1500) => new(0, [
        FighterState.Create(0, seat == 0 ? 1500 : hp, x, x < y ? Facing.Right : Facing.Left),
        FighterState.Create(1, seat == 1 ? 1500 : hp, y, x < y ? Facing.Left : Facing.Right)
    ], BattleState.CurrentStateVersion);

    public static BattleState Advance(BattleSimulation sim, BattleState state, FrameInput input)
    {
        byte[] saved = Wire.Save(state);
        var live = sim.Step(state, input);
        Assert.Equal(input, live.Input);
        Assert.Equal(saved, Wire.Save(state));
        var restore = Wire.Decode(saved);
        var replay = new BattleSimulation(sim.Roster,sim.Stage).Step(restore,input);
        Same(live,replay);
        return live.State;
    }

    internal static void Same(BattleStepResult live, BattleStepResult replay)
    {
        Assert.Equal(live.Input, replay.Input);
        Assert.Equal(live.Events, replay.Events);
        Assert.Equal(live.Contacts, replay.Contacts);
        Assert.Equal(live.ContactBoxes, replay.ContactBoxes);
        Assert.Equal(Wire.Save(live.State), Wire.Save(replay.State));
    }
}

public sealed class HiddenSequenceTests
{
    private static (BattleSimulation Sim, BattleState Initial, FrameInput[] Tape) Joint(int seat)
    {
        var sample = Read("state1000-joint.json")["cases"]![seat]!;
        var incoming = new ProjectileDefinition("8100",
            new AttackDefinition(-155,125,5,5,damage:43,hitstopFrames:2,hitstunFrames:10),
            10,lifetimeFrames:48,interaction:new(reflectable:true,clashesWithProjectiles:false));
        string name = "joint_p" + (seat+1);
        var roster = E3.WithOpponent(name, HiddenRuntime.Zero, inputShot:incoming).Roster;
        var sim = new BattleSimulation(roster,new StageDefinition(-160,160,0,30));
        var initial = seat == 0 ? HiddenRuntime.Start(-70,-30,seat) : HiddenRuntime.Start(30,70,seat);
        FrameInput Input(int t)
        {
            var motion = HiddenRuntime.Input(sample,t);
            var enemy = E3.Input(name,t);
            return seat == 0 ? new(t,motion.Player1,enemy.Player2) : new(t,enemy.Player1,motion.Player2);
        }
        return (sim, initial, Enumerable.Range(0,212).Select(Input).ToArray());
    }

    private static decimal Number(FixedPoint value) => Math.Round(value.RawValue/65536m,3);

    private static void Check(BattleState state, int seat, Func<string,string> read)
    {
        var a = state.Fighter(seat);
        var b = state.Fighter(1-seat);
        var chain = a.StrikeSequence;
        var reaction = b.SequenceReaction;
        void Expect(string k, decimal value)
        {
            decimal expected = decimal.Parse(read(k),System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(expected == value,$"P{seat+1} rel{state.Frame} {k} expected {expected} got {value}");
        }
        Assert.Equal(read("aState") == "1000",a.MoveId == Special);
        if (a.MoveId == Special)
        {
            Assert.NotNull(chain);
            Expect("aTime",a.MoveElapsedFrames+1);
            Assert.Equal(BattleState.StrikeSequenceVersion,state.StateVersion);
        }
        Expect("aPower",a.Power);
        Expect("bPower",b.Power);
        Expect("bLife",b.Health);
        Expect("v9",a.Var9Latch ? 1 : 0);
        Expect("v6",chain?.Count ?? 0);
        Expect("contact",chain?.Contact ?? 0);
        Expect("hitDef",a.MoveId == Special && chain!.Segment >= 0 ?
            HiddenRuntime.Zero.Sequence!.Segments[chain.Segment].Id : 0);
        Expect("stateOwner",(reaction?.StateOwner ?? 1-seat)+1);
        if (read("received") != "-1") Expect("received",b.LastReceivedHitDefId);
        Assert.Equal(read("hState") != "",a.ReflectionHelper != null);
        if (a.ReflectionHelper is { } h)
        {
            Expect("hState",h.Returning ? 9001 : 9000);
            Expect("hTime",h.Time);
            Assert.Equal(seat,h.Owner);
        }
        if (reaction is { Borrowed:true })
        {
            Expect("bState",reaction.Script);
            Expect("bTime",reaction.Age);
            Assert.False(b.IsInMove);
            if (!reaction.Guard)
                Assert.Empty(FighterBoxes.GetHurtboxes(b,HiddenRuntime.Zero));
        }
        if (reaction is { Landing: >= 0 }) Expect("bState",reaction.Script);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void NativeSameTickAndEverySavedSuffix(int seat)
    {
        var doc = Read("state1000-joint.json");
        var sample = doc["cases"]![seat]!;
        var fields = doc["fields"]!.AsArray().Select(x=>x!.ToString()).ToList();
        var (sim,s,tape) = Joint(seat);
        var results = new List<BattleStepResult>();
        var saved = new Dictionary<int,byte[]>();
        var ids = new HashSet<int>();
        var cuts = sample["cuts"]!.AsArray().Select(x=>(int)x!).ToHashSet();
        Assert.Equal(30,cuts.Count);
        Assert.Equal(tape.Length,sample["frames"]!.AsArray().Count);
        foreach (var input in tape)
        {
            int t = input.Frame;
            Assert.Equal(t,s.Frame);
            if (cuts.Contains(t)) saved.Add(t,Wire.Save(s));
            Check(s,seat,k=>sample["frames"]![t]![fields.IndexOf(k)]!.ToString());
            var shot = sample["projectiles"]![t]!.AsArray();
            if (shot.Count == 0) Assert.Empty(s.Projectiles);
            else
            {
                var p = Assert.Single(s.Projectiles);
                Assert.Equal((int)shot[0]!,56+p.OwnerFighterId);
                Assert.Equal(shot[1]!.ToString(),p.TypeId);
                Assert.Equal(p.OwnerFighterId,p.DefinitionOwner);
                Assert.Equal((int)shot[2]!*(int)shot[3]!,p.VelocityX.ToIntTruncated());
                if (p.IsHelperReturn)
                {
                    ids.Add(p.ProjectileId);
                    Assert.Equal(seat,p.OwnerFighterId);
                    Assert.Equal(111L,p.DynamicDamagePayload);
                }
            }
            if (t == 156) Assert.Null(s.Fighter(1-seat).SequenceReaction);
            if (t == 37)
            {
                Assert.True(s.Fighter(seat).StrikeSequence!.Pending);
                Assert.False(s.Fighter(1-seat).SequenceReaction!.Borrowed);
                Assert.False(s.Fighter(seat).ReflectionHelper!.Returning);
            }
            var step = sim.Step(s,input);
            if (t == 37)
            {
                var defender = step.State.Fighter(1-seat);
                Assert.Equal(seat,defender.SequenceReaction!.StateOwner);
                Assert.Empty(FighterBoxes.GetHurtboxes(defender,sim.Roster.Fighter(1-seat)));
                Assert.True(step.State.Fighter(seat).ReflectionHelper is {Returning:true,Time:0});
                Assert.Equal(BattleEventType.Hit,step.Events.First().Type);
            }
            results.Add(step);
            s = step.State;
        }
        Assert.Single(ids);
        Assert.Equal(6,results.Sum(x=>x.Contacts.Count));
        Assert.Equal(167,results.SelectMany(x=>x.Events).Where(e=>e.Type == BattleEventType.Hit).Sum(e=>e.Amount));
        Assert.Equal(30,saved.Count);
        foreach (var (cut,bytes) in saved)
        {
            var restored = Wire.Decode(bytes);
            var fresh = new BattleSimulation(sim.Roster,sim.Stage);
            for (int t = cut; t < tape.Length; t++)
            {
                var replay = fresh.Step(restored,tape[t]);
                HiddenRuntime.Same(results[t],replay);
                restored = replay.State;
            }
        }
    }

    public static IEnumerable<object[]> Native() => Read("state1000.json")["cases"]!.AsArray()
        .Select(c=>new object[]{c!["scenario"]!["name"]!.ToString()});

    [Theory,MemberData(nameof(Native))]
    public void RealSixSegments(string name)
    {
        var sample = Read("state1000.json")["cases"]!.AsArray().Single(c =>
            c!["scenario"]!["name"]!.ToString() == name)!;
        var xs = sample["startX"]!;
        int seat = (int)sample["scenario"]!["inputs"]![0]!["seat"]!;
        var zero = HiddenRuntime.Zero;
        var sim = new BattleSimulation(new FightRoster(zero,zero),new StageDefinition(-160,160,0,30));
        var s = HiddenRuntime.Start((int)xs[0]!, (int)xs[1]!, seat);
        var csv = File.ReadLines(Path.Combine(AppContext.BaseDirectory,"state1000.csv"));
        var names = csv.First().Split(',');
        var previousX = s.Fighter(1-seat).PositionX;
        // Compare normal Core ground-slam physics in raw Q16.16 as well as
        // comparing its quantization error against the independent native CSV.
        long groundX = 0, speed = 0;
        foreach (var line in csv.Where(l=>l.StartsWith(name+",")))
        {
            var cells = line.Split(',');
            string Get(string key) => cells[Array.IndexOf(names,key)];
            Assert.Equal(int.Parse(Get("rel")),s.Frame);
            Check(s,seat,Get);
            var b = s.Fighter(1-seat);
            decimal ReadDec(string key) => decimal.Parse(Get(key),System.Globalization.CultureInfo.InvariantCulture);
            if (name.EndsWith("_hit"))
            {
                // Native samples are printed to three decimals. Compare the entire
                // throw-free trajectory including impact, rebound, slide and wakeup.
                if (s.Frame == 103)
                {
                    groundX = previousX.RawValue;
                    speed = -(int)b.Facing * (18*65536L/10) * 3/4;
                }
                if (s.Frame >= 103)
                {
                    if (s.Frame is >= 108 and < 156)
                    {
                        if (s.Frame >= 126) speed = speed * (17*65536L/20) / 65536;
                        groundX += speed;
                    }
                    Assert.Equal(groundX,b.PositionX.RawValue);
                    Assert.InRange(Math.Abs(b.PositionX.RawValue/65536m - ReadDec("bX")),0m,.0024m);
                }
                else Assert.Equal(ReadDec("bX"),Number(b.PositionX));
                Assert.InRange(Math.Abs(-b.PositionY.RawValue/65536m-ReadDec("bY")),0m,.0012m);
                if (s.Frame == 103) Assert.Equal(LaunchReactionPhase.Impact,b.LaunchReaction!.Value.Phase);
                if (s.Frame == 107) Assert.Equal(LaunchReactionPhase.Bounce,b.LaunchReaction!.Value.Phase);
                if (s.Frame == 156) Assert.Equal(LaunchReactionPhase.Wakeup,b.LaunchReaction!.Value.Phase);
                if (s.Frame == 183) Assert.Equal(FighterLogicState.Standing,b.LogicState);
            }
            if (b.SequenceReaction is { Borrowed:true } body)
            {
                Assert.Equal(ReadDec("bVx"),Number(b.PositionX-previousX)*(int)b.Facing);
                Assert.Equal(ReadDec("bX"),Number(b.PositionX));
                Assert.Equal(ReadDec("bY"),-Number(b.PositionY));
                Assert.Equal(ReadDec("bVx"),body.Vx);
                Assert.Equal(ReadDec("bVy"),body.Vy);
            }
            previousX = b.PositionX;
            Assert.Equal(Get("shake")=="1",s.Fighter(seat).StrikeSequence?.Pending == true);
            s = HiddenRuntime.Advance(sim,s,HiddenRuntime.Input(sample,s.Frame));
        }
        Assert.Equal((int)sample["frames"]!,s.Frame);
    }

    [Fact]
    public void ClosedWithoutTheExactHiddenOptIn()
    {
        var original = FighterDataLoader.Load(Read("data/fighters/r17/CloneZero2000.json").ToJsonString());
        Assert.Null(original.Sequence);
        Assert.Null(original.FindMoveById(Special));
        Assert.NotNull(Zero.Var9Rule);
        var action = Zero.FindMoveById(Special)!;
        Assert.Equal((13,23,40),(action.StartupFrames,action.ActiveFrames,action.RecoveryFrames));
        Assert.NotNull(Assert.Single(action.Projectiles).ReflectionHelper);
        Assert.Throws<FighterDataException>(() => FighterDataLoader.Load(Envelope().ToJsonString()));
        void Reject(Action<JsonObject> edit)
        {
            var data = Envelope();
            edit(data);
            Assert.Throws<FighterDataException>(() => FighterDataLoader.LoadHiddenSequence(data.ToJsonString()));
        }
        Reject(x=>x["hidden"]=false);
        Reject(x=>x.Remove("optIn"));
        Reject(x=>x["strikeBox"]![0]=0);
        Reject(x=>x["settlement"]!["redirect"]!["hit"]=1502);
        Reject(x=>x["reflection"]!["moves"]![0]!["projectiles"]![0]!["speedX"]!["numerator"]=13);
        Reject(x=>x["route"]!["move"]!["powerGainOnStart"]=0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PauseBetweenOverrideAndSpawnAndRoundCleanup(int seat)
    {
        var (sim,s,tape) = Joint(seat);
        foreach (var input in tape.Take(38)) s = sim.Step(s,input).State;
        var paused = new BattleState(s.Frame,s.Fighters,s.StateVersion,projectiles:s.Projectiles,
            nextProjectileId:s.NextProjectileId,scriptedPause:new ScriptedPauseState(1,0,true));
        var frozen = Advance(sim,paused,FrameInput.Empty(s.Frame));
        Assert.Equal(s.Fighter(seat).ReflectionHelper,frozen.Fighter(seat).ReflectionHelper);
        Assert.Equal(s.Fighter(1-seat).SequenceReaction,frozen.Fighter(1-seat).SequenceReaction);
        Assert.Empty(frozen.Projectiles);
        var fired = Advance(sim,frozen,FrameInput.Empty(frozen.Frame));
        Assert.Equal(s.NextProjectileId,Assert.Single(fired.Projectiles).ProjectileId);
        var over = Advance(sim,E3.Copy(fired,timer:1),FrameInput.Empty(fired.Frame));
        Assert.True(over.Round.IsFinished);
        Assert.Empty(over.Projectiles);
        Assert.All(over.Fighters,f=>{
            Assert.Null(f.SequenceReaction);
            Assert.Null(f.StrikeSequence);
            Assert.Null(f.ReflectionHelper);
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RejectConflictingAndForgedWorlds(int seat)
    {
        var (sim,s,tape) = Joint(seat);
        foreach (var input in tape.Take(37)) s = sim.Step(s,input).State;
        BattleState Modify(FighterState owner,FighterState target,int? version=null) =>
            new(s.Frame,seat==0 ? [owner,target] : [target,owner],version??s.StateVersion,
                projectiles:s.Projectiles,nextProjectileId:s.NextProjectileId);
        var a = s.Fighter(seat);
        var b = s.Fighter(1-seat);
        Assert.Throws<ArgumentException>(()=>Modify(a,b,BattleState.CurrentStateVersion));
        Assert.Throws<ArgumentException>(()=>Modify(a,b with {SequenceReaction=null}));
        Assert.Throws<InvalidOperationException>(()=>sim.Step(Modify(
            a with {StrikeSequence=a.StrikeSequence! with {Count=1}},b),tape[s.Frame]));
        Assert.Throws<InvalidOperationException>(()=>sim.Step(Modify(
            a with {StrikeSequence=a.StrikeSequence! with {Contact=2}},b),tape[s.Frame]));
        Assert.Throws<NotSupportedException>(()=>sim.Step(s, new(s.Frame,
            seat == 1 ? InputBits.HeavyPunch : 0, seat == 0 ? InputBits.HeavyPunch : 0)));
        s = sim.Step(s,tape[s.Frame]).State;
        a = s.Fighter(seat);
        b = s.Fighter(1-seat);
        var body = b.SequenceReaction!;
        Assert.Throws<ArgumentException>(()=>Modify(a,b with {SequenceReaction=body with {Source=1-seat}}));
        foreach (var bad in new[] {body with {Script=1502},body with {Age=2},body with {Travel=7},
            body with {Landing=0},body with {HitId=7}})
            Assert.Throws<InvalidOperationException>(()=>sim.Step(
                Wire.Decode(Wire.Save(Modify(a,b with {SequenceReaction=bad}))),tape[s.Frame]));
        Assert.Throws<InvalidOperationException>(()=>sim.Step(Modify(a,b with {
            PositionX=b.PositionX+1,SequenceReaction=body with {OriginX=body.OriginX+1}
        }),tape[s.Frame]));
        var off = FighterDataLoader.Load(Read("data/fighters/r17/CloneZero2000.json").ToJsonString());
        Assert.Throws<InvalidOperationException>(()=>new BattleSimulation(new FightRoster(off,off),sim.Stage)
            .Step(s,tape[s.Frame]));
        while (s.Frame<89) s=sim.Step(s,tape[s.Frame]).State;
        Assert.Null(s.Fighter(seat).MoveId);
        Assert.True(s.Fighter(seat).Var9Latch);
        Assert.Throws<InvalidOperationException>(()=>sim.Step(Modify(s.Fighter(seat),
            s.Fighter(1-seat) with {SequenceReaction=null}),tape[s.Frame]));
    }

    [Fact]
    public void ClampLethalDebitOnceAndRetireBothParticipants()
    {
        var sim = new BattleSimulation(new FightRoster(Zero, Zero),new StageDefinition(-160,160,0,30));
        var sample = Read("state1000.json")["cases"]![0]!;
        var s = Start(-70,-30,0,5);
        for (int t=0;t<26;t++) s = Advance(sim,s,HiddenRuntime.Input(sample,t));
        Assert.True(s.Fighter(0).StrikeSequence!.Pending);
        var step = sim.Step(s,HiddenRuntime.Input(sample,26));
        Assert.Equal(5,Assert.Single(step.Events,e=>e.Type == BattleEventType.Hit).Amount);
        Assert.Equal(0,step.State.Fighter(1).Health);
        Assert.True(step.State.Round.IsFinished);
        Assert.Null(step.State.Fighter(0).StrikeSequence);
        Assert.Null(step.State.Fighter(1).SequenceReaction);
        Assert.Empty(sim.Step(Wire.Decode(Wire.Save(step.State)),FrameInput.Empty(27)).Events);
    }

    [Fact]
    public void NoUnmeasuredTradesOrDistances()
    {
        var sim = new BattleSimulation(new FightRoster(Zero,Zero),new StageDefinition(-160,160,0,30));
        var doc = Read("state1000.json");
        var s = Start(-70,-30,0);
        var both = doc["clashes"]![0]!;
        for (int t=0;t<12;t++) s = sim.Step(s,HiddenRuntime.Input(both,t)).State;
        Assert.Throws<NotSupportedException>(()=>sim.Step(s,HiddenRuntime.Input(both,12)));
        s = Start(-70,0,0);
        var sample = doc["cases"]![0]!;
        for (int t=0;t<13;t++) s = sim.Step(s,HiddenRuntime.Input(sample,t)).State;
        Assert.Throws<NotSupportedException>(()=>sim.Step(s,HiddenRuntime.Input(sample,13)));
    }

    [Fact]
    public void AnOccupiedTargetCannotBeConvertedToASequenceHit()
    {
        var sim = new BattleSimulation(new FightRoster(Zero,Zero),new StageDefinition(-160,160,0,30));
        var sample = Read("state1000.json")["cases"]![0]!;
        var s = Start(-70,-30,0);
        for (int t=0;t<25;t++)
        {
            var keys = HiddenRuntime.Input(sample,t);
            s = sim.Step(s,t == 24 ? new(t,keys.Player1,InputBits.HeavyPunch) : keys).State;
        }
        Assert.True(s.Fighter(1).IsInMove);
        Assert.Throws<NotSupportedException>(()=>sim.Step(s,FrameInput.Empty(25)));
    }
}
