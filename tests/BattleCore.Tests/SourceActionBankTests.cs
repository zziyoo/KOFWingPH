using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using Xunit;

namespace NewKOF.BattleCore.Tests;

// An authored program independent of private archives and the Go toolchain.
public sealed class SourceActionBankTests
{
    private static object Leaf(string kind, string value) => new { kind, value, args = Array.Empty<object>() };
    private static object Number(int n) => Leaf("number", n.ToString(System.Globalization.CultureInfo.InvariantCulture));
    private static object Site(int line, string kind, object condition, object values, string? barrier = null) =>
        new { line, kind, condition, values, persistent = 1, ignoreHitPause = false, barrier };

    private static SourceActionBank Bank(string folder = "a", int anim = 5, bool partial = false, bool attackBoxes = true, string? helperPosture = null, string? holdVariant = null, int? sinInput = null, string? strikeCaptureVariant = null, string? airSelectionVariant = null, bool powerProbe = false)
    {
        static uint F(float x) => BitConverter.SingleToUInt32Bits(x);
        uint[] size = [F(9), F(10), F(-45), F(2)];
        string file = folder + "/states.cns", cmd = folder + "/keys.cmd";
        var header = new { type = Leaf("string", "S"), movetype = Leaf("string", "A"),
            physics = Leaf("string", "N"), anim = Number(anim), ctrl = Number(0) };
        var positive = new { kind = "binary", value = ">", args = new[] { Leaf("symbol", "var(3)"), Number(5) } };
        var first = new[]
        {
            Site(2, "varadd", Number(1), new Dictionary<string, object> { ["var(3)"] = Number(5) }),
            Site(3, "changestate", positive, new { value = Number(2) }),
            Site(4, "helper", Number(1), new { }, "unsupported helper")
        };
        object[] second = [Site(6, "posadd", Number(1), new { x = Number(2) })];
        if(powerProbe)second=[..second,Site(7,"varset",Number(1),new Dictionary<string,object>{["var(4)"]=Leaf("symbol","power")})];
        if(sinInput is int sin)
        {
            object operand=sin<0?new {kind="unary",value="-",args=new[]{Number(-sin)}}:Number(sin);
            var wave=new {kind="call",value="sin",args=new[]{operand}};
            var scale=new {kind="binary",value="*",args=new object[]{Number(100),wave}};
            var rounded=new {kind="call",value="ceil",args=new[]{scale}};
            second=[..second,Site(7,"varset",Number(1),new Dictionary<string,object>{["var(4)"]=rounded})];
        }
        var strike = new[] { Site(8, "hitdef", Number(1),
            new { attr = Leaf("string", "S,NA"), damage = Number(18), hitpauseattacker = Number(3) }) };
        var hold = new { header.type, header.movetype, header.physics, hitdefpersist = Number(1), header.anim, header.ctrl };
        object Cell(int time) => new
        {
            group = 0, image = 0, x = 0, y = 0, time, flip = "",
            attack = attackBoxes ? new[] { new[] { -1, -8, 4, 0 } } : Array.Empty<int[]>(), hurt = Array.Empty<int[]>(),
            appearance = new uint[] { 0, 255, 0, F(1), F(1), F(0) }
        };
        object Compare(string op, string name) => new { kind = "binary", value = op, args = new[] { Leaf("symbol", name), Number(0) } };
        var floor = new { kind = "binary", value = "&&", args = new[] { Compare(">", "vel y"), Compare(">=", "pos y") } };
        var airRecovery = new { type = Leaf("string", "A"), movetype = Leaf("string", "I"), physics = Leaf("string", "N"), header.anim, header.ctrl };
        var landing = new { header.type, movetype = Leaf("string", "I"), physics = Leaf("string", "S"), header.anim, header.ctrl };
        var program = new
        {
            schema = "source-action-bank-v1", engine = SourceActionBank.Engine, engineFiles = SourceActionBank.EngineFiles,
            archive = new string('a', 64), definition = folder + "/actor.def", definitionSource = new string('b', 64),
            multipleDefinitions = true, commandSource = new string('c', 64), order = new[] { file, cmd },
            members = new Dictionary<string, string> { [file] = new string('d', 64), [cmd] = new string('c', 64) },
            precedence = (object?)null, equivalentAir = (object?)null, commonReturns = false, truncateDistance = false,
            profile = new { life = 1000, power = 3000, scaleX = F(1.5f), scaleY = F(.5f), height = F(45),
                standing = size, crouching = size, airborne = size, attackDistance = new[] { F(50), F(0) } },
            movement = new Dictionary<string, uint>
            {
                ["stand.friction"] = F(.8f), ["crouch.friction"] = F(.7f), ["yaccel"] = F(.5f),
                ["stand.friction.threshold"] = F(1), ["crouch.friction.threshold"] = F(1)
            },
            velocity = new[] { "walk.fwd.x", "walk.back.x", "run.fwd.x", "run.fwd.y", "run.back.x", "run.back.y" }
                .ToDictionary(s => "velocity." + s, _ => F(0)),
            states = new object[] { new { state = 1, file, line = 1, header, controllers = first },
                                    new { state = 2, file, line = 5, header, controllers = second },
                                    new { state = 3, file, line = 7, header, controllers = strike },
                                    new { state = 4, file, line = 9, header = hold, controllers = Array.Empty<object>() },
                                    new { state = 5, file, line = 10, header = airRecovery, controllers = new[] { Site(11, "changestate", floor, new { value = Number(6) }) } },
                                    new { state = 6, file, line = 12, header = landing, controllers = new[] { Site(13, "posset", Compare("=", "time"), new { y = Number(0) }) } },
                                    new { state = 7, file, line = 14, header = airRecovery, controllers = new[] { Site(15, "changestate", floor, new { value = Number(8) }) } },
                                    new { state = 8, file, line = 16, header = landing, controllers = new[] { Site(17, "posset", Compare("=", "time"), new { y = Number(1) }) } } },
            animations = new[] { new { id = anim, loop = 0, elements = new[] { Cell(0), Cell(2), Cell(1) } } },
            rejected = Array.Empty<object>(), negativeStates = Array.Empty<object>(),
            rejectedAnimations = partial ? new object[] { new { animation = 9, reason = "unknown element" } } : [],
            scope = "positive-root-only", globalEffectsLinked = false, battleAdmitted = false
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(program);
        if(helperPosture!=null)
        {
            var document=System.Text.Json.Nodes.JsonNode.Parse(bytes)!.AsObject();
            var states=document["states"]!.AsArray();
            var p2=new {kind="call",value="ifelse",args=new object[]{
                new {kind="binary",value="!=",args=new[]{Leaf("symbol",helperPosture),Leaf("string","A")}},
                Number(70),Number(71)}};
            states.Add(JsonSerializer.SerializeToNode(new {state=69,file,line=18,header,
                controllers=new[]{Site(19,"hitdef",Number(1),new {attr=Leaf("string","S,HP"),p2stateno=p2,p2getp1state=Number(1)})}}));
            var victim=new {type=Leaf("string","S"),movetype=Leaf("string","H"),physics=Leaf("string","N"),ctrl=Number(0)};
            states.Add(JsonSerializer.SerializeToNode(new {state=70,file,line=20,header=victim,controllers=Array.Empty<object>()}));
            object airborne=holdVariant==null?new {type=Leaf("string","A"),victim.movetype,victim.physics,victim.ctrl}:
                new {type=Leaf("string","A"),victim.movetype,victim.physics,x=Number(0),y=Number(0)};
            var holdControllers=holdVariant==null?Array.Empty<object>():new[]{
                Site(22,"velset",Compare("=","time"),new {x=Number(0),y=Number(holdVariant=="moving"?1:0)}),
                Site(23,"posset",Compare("=","time"),new {y=Number(holdVariant=="floating"?1:0)}),
                Site(24,"changeanim2",Compare("=","time"),new {value=Number(anim)}),
                Site(25,"selfstate",Compare("=","animtime"),new {value=Number(0),ctrl=Number(holdVariant=="no-control"?0:1)})};
            states.Add(JsonSerializer.SerializeToNode(new {state=71,file,line=21,header=airborne,controllers=holdControllers}));
            if(holdVariant!=null)
            {
                var capture=new Dictionary<string,object>{
                    ["attr"]=Leaf("string","S,HA"),["guardflag"]=Leaf("string","MA"),["hitflag"]=Leaf("string","MAF"),
                    ["getpower"]=Number(0),["damage"]=Number(holdVariant=="damage"?1:0),["guarddamage"]=Number(0),
                    ["numhits"]=Number(holdVariant=="count"?1:0),["priority"]=Number(5),["priority.type"]=Leaf("string","HIT"),
                    ["p2stateno"]=Number(71),["p2getp1state"]=Number(holdVariant=="owner"?0:1),["p2facing"]=Number(1),
                    ["air.velocity"]=Number(0),["air.velocity.2"]=Number(0),["ground.velocity"]=Number(0),["ground.velocity.2"]=Number(0)};
                var branch=new {kind="binary",value="=",args=new[]{Leaf("symbol",holdVariant=="branch"?"moveguarded":"movehit"),Number(1)}};
                states.Add(JsonSerializer.SerializeToNode(new {state=72,file,line=26,header,
                    controllers=new[]{Site(27,"hitdef",Number(1),capture),Site(28,"changestate",branch,new {value=Number(73)})}}));
                var follow=new List<object>();
                if(holdVariant!="bind")follow.Add(Site(30,"targetbind",Number(1),new {time=Number(1),x=Number(4),y=Number(0)}));
                follow.Add(Site(31,"hitdef",Number(1),new Dictionary<string,object>{
                    ["attr"]=Leaf("string","S,HA"),["hitflag"]=Leaf("string","MAF"),["ground.type"]=Leaf("string","LOW"),
                    ["kill"]=Number(holdVariant=="lethal-repeat"?1:0),["getpower"]=Number(0),["damage"]=Number(10),
                    ["guarddamage"]=Number(0),["numhits"]=Number(holdVariant=="zero-repeat"?0:1),
                    ["priority"]=Number(3),["priority.type"]=Leaf("string","HIT"),["p2stateno"]=Number(71),
                    ["ground.velocity"]=Number(0)}));
                object Negative(int v)=>new {kind="unary",value="-",args=new[]{Number(v)}};
                follow.Add(Site(32,"hitdef",Number(1),new Dictionary<string,object>{
                    ["attr"]=Leaf("string","S,HA"),["hitflag"]=Leaf("string","MAF"),["ground.type"]=Leaf("string","HIGH"),
                    ["getpower"]=Number(0),["damage"]=Number(100),["guarddamage"]=Number(0),
                    ["priority"]=Number(3),["priority.type"]=Leaf("string","HIT"),
                    ["fall.recover"]=Number(0),["fall"]=Number(holdVariant=="no-fall"?0:1),
                    ["air.velocity"]=Negative(5),["air.velocity.2"]=holdVariant=="no-launch"?Number(0):Negative(5),
                    ["ground.velocity"]=Negative(5),["ground.velocity.2"]=Negative(5)}));
                states.Add(JsonSerializer.SerializeToNode(new {state=73,file,line=29,header,controllers=follow}));
            }
            bytes=JsonSerializer.SerializeToUtf8Bytes(document);
        }
        if(strikeCaptureVariant!=null)
        {
            var doc=System.Text.Json.Nodes.JsonNode.Parse(bytes)!.AsObject();
            var states=doc["states"]!.AsArray();
            object Cmp(string name,int value)=>new {kind="binary",value="=",args=new[]{Leaf("symbol",name),Number(value)}};
            var normal=new Dictionary<string,object>{["attr"]=Leaf("string",strikeCaptureVariant=="projectile"?"S,SP":"S,SA"),
                ["kill"]=Number(strikeCaptureVariant=="lethal"?1:0),["damage"]=Number(21)};
            states.Add(JsonSerializer.SerializeToNode(new {state=80,file,line=40,header,controllers=new[]{
                Site(41,"hitdef",Cmp("time",3),normal),
                Site(42,"changestate",Cmp(strikeCaptureVariant=="branch"?"time":"movehit",1),new {value=Number(81)})}}));
            var finish=new List<object>{
                Site(44,"targetstate",Cmp("time",strikeCaptureVariant=="late"?1:0),new {value=Number(82)}),
                Site(45,"targetstate",Cmp("time",22),new {value=Number(strikeCaptureVariant=="same"?82:83)}),
                Site(46,"targetlifeadd",Cmp("time",20),new {value=new {kind="unary",value="-",args=new[]{Number(35)}},absolute=Number(0),kill=Number(1),dizzy=Number(1),redlife=Number(1)})};
            if(strikeCaptureVariant!="no-bind")finish.Add(Site(47,"targetbind",Number(1),new {time=Number(1),x=Number(30),y=Number(0)}));
            finish.Add(Site(48,"changestate",Cmp("animtime",0),new {value=Number(0),ctrl=Number(1)}));
            states.Add(JsonSerializer.SerializeToNode(new {state=81,file,line=43,header,controllers=finish}));
            var victim=new {type=Leaf("string","A"),movetype=Leaf("string","H"),physics=Leaf("string","N")};
            states.Add(JsonSerializer.SerializeToNode(new {state=82,file,line=49,header=victim,controllers=Array.Empty<object>()}));
            object[] presentation=[];
            if(strikeCaptureVariant is "presentation" or "presentation-root")
            {
                object Neg(int v)=>new {kind="unary",value="-",args=new[]{Number(v)}};
                presentation=[Site(51,"palfx",Number(1),new Dictionary<string,object>{
                    ["time"]=Number(1),["color"]=Number(1),["add"]=Number(110),["add.2"]=Number(0),["add.3"]=Number(160)}),
                    Site(52,"fightfxexplod",Number(1),new Dictionary<string,object>{
                    ["postype"]=Leaf("string","P1"),["x"]=Neg(30),["y"]=Number(3),["scalex"]=Number(1),["scaley"]=Number(1),
                    ["anim"]=Number(4019),["id"]=Neg(1),["bindtime"]=Number(1),["removetime"]=Neg(2),["ownpal"]=Number(0),["ontop"]=Number(0),
                    ["pausemovetime"]=Number(0),["supermovetime"]=Neg(1),["sprpriority"]=Number(3),["facing"]=Number(1),["ignorehitpause"]=Number(1)})];
            }
            states.Add(JsonSerializer.SerializeToNode(new {state=83,file,line=50,header=victim,controllers=strikeCaptureVariant=="presentation-root"?Array.Empty<object>():presentation}));
            if(strikeCaptureVariant=="presentation-root")
                states.Add(JsonSerializer.SerializeToNode(new {state=84,file,line=50,header,controllers=presentation}));
            bytes=JsonSerializer.SerializeToUtf8Bytes(doc);
        }
        if(airSelectionVariant!=null)
        {
            var document=System.Text.Json.Nodes.JsonNode.Parse(bytes)!.AsObject();
            document["equivalentAir"]=JsonSerializer.SerializeToNode(new {
                rule=airSelectionVariant=="wrong-rule"?"equivalent-first-air-definition":"valid-collision-first-air-definition",
                actions=new[]{new {action=airSelectionVariant=="missing"?99:anim,selectedLine=10,
                    suppressedLines=new[]{airSelectionVariant=="earlier"?9:20},collisionFirst=airSelectionVariant!="false"}}});
            bytes=JsonSerializer.SerializeToUtf8Bytes(document);
        }
        return SourceActionBank.Parse(bytes, Convert.ToHexString(SHA256.HashData(bytes)));
    }

    [Fact]
    public void NativeFirstCollisionReceiptRequiresCompiledActionAndLaterLines()
    {
        Assert.NotNull(Bank(airSelectionVariant:"valid"));
        foreach(var mutant in new[]{"wrong-rule","missing","earlier","false"})
            Assert.Throws<ArgumentException>(()=>Bank(airSelectionVariant:mutant));
    }

    [Fact]
    public void CountedStrikeCaptureRequiresCompleteSourceGraph()
    {
        var bank=Bank(strikeCaptureVariant:"valid");
        Assert.Equal(new[]{82,83},bank.BorrowedReactionCandidates);
        Assert.Equal(new SourceCountedStrikeCapturePlan(80,0,0,81,82,83),bank.CountedStrikeCapturePlan(80,0,0));
        Assert.Null(bank.CountedStrikeCapturePlan(80,1,0));
        Assert.Null(bank.CountedStrikeCapturePlan(80,0,1));
        Assert.Null(bank.CountedStrikeCapturePlan(81,0,0));
        foreach(var mutant in new[]{"projectile","lethal","branch","late","same","no-bind"})
            Assert.Throws<ArgumentException>(()=>Bank(strikeCaptureVariant:mutant));
    }

    [Fact]
    public void ForeignReleasePresentationRetainsExplicitColorAndSharedFx()
    {
        Assert.Equal(new[]{82,83},Bank(strikeCaptureVariant:"presentation").BorrowedReactionCandidates);
        var error=Assert.Throws<ArgumentException>(()=>Bank(strikeCaptureVariant:"presentation-root"));
        Assert.Contains("foreign presentation controller scope",error.Message);
    }

    [Fact]
    public void ForeignHelperPostureBranchAdmitsExactlyItsTwoReceivers()
    {
        var b=Bank(helperPosture:"p2statetype");
        Assert.Equal(new[]{70,71},b.BorrowedReactionCandidates);
        Assert.Throws<ArgumentException>(()=>Bank(helperPosture:"statetype"));
    }

    [Theory]
    [InlineData("valid",false,true)]
    [InlineData("moving",false,false)]
    [InlineData("floating",false,false)]
    [InlineData("no-control",false,false)]
    [InlineData("valid",true,false)]
    public void AirNeutralHoldRequiresOrderedFiniteNonAttackingReceiverBody(string variant,bool attack,bool valid)
    {
        var b=Bank(attackBoxes:attack,helperPosture:"p2statetype",holdVariant:variant);
        Assert.Equal(valid,b.OwnsBorrowedAirNeutralHold(71));
        Assert.False(b.OwnsBorrowedAirNeutralHold(70));
    }

    [Theory]
    [InlineData("valid",true)]
    [InlineData("damage",false)]
    [InlineData("count",false)]
    [InlineData("owner",false)]
    [InlineData("branch",false)]
    [InlineData("bind",false)]
    public void CaptureContinuationRequiresZeroCountIssuerOwnedMoveHitEdge(string variant,bool valid)
    {
        var b=Bank(attackBoxes:false,helperPosture:"p2statetype",holdVariant:variant);
        Assert.Equal(valid?73:(int?)null,b.BorrowedAirNeutralHoldContinuation(72,0,71));
        Assert.Null(b.BorrowedAirNeutralHoldContinuation(72,1,71));
    }

    [Theory]
    [InlineData("valid",true)]
    [InlineData("lethal-repeat",false)]
    [InlineData("zero-repeat",false)]
    [InlineData("bind",false)]
    [InlineData("moving",false)]
    public void CountedHoldRepeatRequiresNonlethalSourceStrikeAndStationaryBody(string variant,bool valid)
    {
        var b=Bank(attackBoxes:false,helperPosture:"p2statetype",holdVariant:variant);
        Assert.Equal(valid,b.OwnsBorrowedAirNeutralHoldRepeat(73,variant=="bind"?0:1,71));
        Assert.False(b.OwnsBorrowedAirNeutralHoldRepeat(72,0,71));
    }

    [Theory]
    [InlineData("valid",true)]
    [InlineData("no-fall",false)]
    [InlineData("no-launch",false)]
    [InlineData("bind",false)]
    public void HoldReleaseSourceRequiresLiteralFallingLaunch(string variant,bool valid)
    {
        var b=Bank(attackBoxes:false,helperPosture:"p2statetype",holdVariant:variant);
        Assert.Equal(valid,b.OwnsBorrowedAirNeutralHoldRelease(73,variant=="bind"?1:2));
        Assert.False(b.OwnsBorrowedAirNeutralHoldRelease(73,0));
    }

    [Theory]
    [InlineData(0,0)]
    [InlineData(1,85)]
    [InlineData(-1,-84)]
    public void NativeSinRoundsToFloatBeforeFurtherArithmetic(int input,int expected)
    {
        var b=Bank(sinInput:input);
        var step=b.BeginSelected(Choose(b),Origin(1),new(0,default));
        Assert.Equal(expected,step.After.Execution.Variables["var(4)"]);
    }

    [Fact]
    public void ConditionalHelperHitRequiresOneOfTheTwoAuthoredForeignReceivers()
    {
        var b=Bank(helperPosture:"p2statetype");
        SourceActionEffect Hit(int destination,int owner=1)=>new(69,0,0,19,"hitdef",
            new Dictionary<string,SourceActionValue>{["attr"]=SourceActionValue.Literal("S,HP"),["p2stateno"]=new(destination),["p2getp1state"]=new(owner)});
        Assert.True(b.OwnsHelperHit(Hit(70)));
        Assert.True(b.OwnsHelperHit(Hit(71)));
        Assert.False(b.OwnsHelperHit(Hit(72)));
        Assert.False(b.OwnsHelperHit(Hit(70,0)));
    }

    private static SourceActionOrigin Origin(int facing) => new(0, 0, "S", "I", "S", false, facing, 0, 0, 0, 0,
        100, 3000, new Dictionary<int, int> { [3] = 0 }, new Dictionary<int, float>());

    private static SourceActionSelection Choose(SourceActionBank bank, int value = 1) =>
        new(bank.Archive, bank.CommandSource, 1, VariableWrites: new Dictionary<int, int> { [3] = value },
            Definition: bank.Definition, DefinitionSource: bank.DefinitionSource);

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void EarlierWriteSelectsImmediateTransferBeforeUnsupportedTail(int facing)
    {
        var bank = Bank();
        var tick = bank.BeginSelected(Choose(bank), Origin(facing), new(0, default));
        Assert.False(bank.BattleAdmitted || bank.GlobalEffectsLinked);
        Assert.Equal(2, tick.After.State);
        Assert.Equal(6, tick.After.Execution.Variables["var(3)"]);
        Assert.Equal(2 * facing, tick.After.X);
        Assert.Equal(new[] { 1, 2 }, tick.Transfers.Select(t => t.To));
        Assert.Equal(3, tick.Transfers[1].SourceLine);
        Assert.Equal(1, tick.Display.Element);
        Assert.Equal(2, tick.After.AirElement);
        Assert.Equal(new SourceActionLocalBox(-1.5f, -4, 6, 0), Assert.Single(tick.Local.Attack));
        Assert.Equal(new SourceActionLocalBox(-10, -45, 9, 2), tick.Local.Player);
    }

    [Fact]
    public void ReachedUnsupportedSitePublishesNoPartialWriteOrMotion()
    {
        var b = Bank();
        var origin = Origin(1);
        var facts = new SourceActionFacts(0, default, PriorWrites: new(new Dictionary<int, int> { [3] = 9 }));
        var before = b.BeginSelected(Choose(b), origin, facts).After;
        var saved = JsonSerializer.Serialize(before);
        var error = Assert.Throws<SourceActionRefusedException>(() => b.Step(before, facts, Choose(b, 0)));
        Assert.Equal(new SourceActionIssue(1, "a/states.cns", 4, "helper", "unsupported helper"), error.Issue);
        Assert.Equal(saved, JsonSerializer.Serialize(before));
        Assert.Equal(0, origin.Variables[3]);
        Assert.Equal(4, b.Step(before, new(0, default)).After.X);
    }

    [Fact]
    public void StagedNegativePowerCommitsOnlyInsideSuccessfulPositiveStep()
    {
        var b=Bank(powerProbe:true);
        var before=b.BeginSelected(Choose(b),Origin(1),new(0,default)).After;
        var saved=JsonSerializer.Serialize(before);
        var facts=new SourceActionFacts(0,default){PreparedPower=2999};
        var result=b.Step(before,facts);
        Assert.Equal(2999,result.After.Power);
        Assert.Equal(2999,result.After.Execution.Variables["var(4)"]);
        Assert.Equal(saved,JsonSerializer.Serialize(before));
        Assert.Throws<SourceActionRefusedException>(()=>b.Step(before,facts,Choose(b,0)));
        Assert.Equal(saved,JsonSerializer.Serialize(before));
    }

    [Fact]
    public void PausedCursorResumesTheSameElementAndChecksAirPair()
    {
        var b = Bank();
        var before = b.BeginSelected(Choose(b), Origin(1), new(0, default)).After;
        var frozen = b.Step(before, new(1, default)).After;
        Assert.Equal(before.X, frozen.X);
        Assert.Equal((before.AirTime, before.AirElement, before.Time), (frozen.AirTime, frozen.AirElement, frozen.Time));
        var restored = JsonSerializer.Deserialize<SourceActionCursor>(JsonSerializer.Serialize(frozen))!;
        Assert.Equal(JsonSerializer.Serialize(b.Step(frozen, new(0, default))),
                     JsonSerializer.Serialize(b.Step(restored, new(0, default))));
        Assert.Throws<ArgumentException>(() => b.ValidateCursor(restored with { AirElement = 1 }));
        Assert.Throws<ArgumentException>(() => b.ReadAir(5, 1, 3));
    }

    [Fact]
    public void RetainedHitBindsItsOriginalActivationAcrossSelectionAndReplay()
    {
        var b = Bank();
        var facts = new SourceActionFacts(0, default);
        var old = b.BeginSelected(Choose(b) with { State = 3 }, Origin(1), facts).After;
        var hold = Choose(b) with { State = 4 };
        var kept = b.Step(old, facts, hold);
        Assert.True(Assert.Single(kept.Transfers).KeepHitDef);
        Assert.Empty(kept.After.Execution.FiredTicks);
        Assert.Equal(-1, kept.After.Execution.ActiveHitDef);
        Assert.Null(kept.After.Execution.EvaluatedHitDef);
        Assert.Equal(old.CurrentHit, kept.After.InheritedHit);
        Assert.Equal(18, kept.After.CurrentHit!.Value.Damage);
        Assert.Equal(3, kept.After.ActiveHit!.State);
        var restored = JsonSerializer.Deserialize<SourceActionCursor>(JsonSerializer.Serialize(kept.After))!;
        Assert.Equal(old.CurrentHit, b.Step(restored, facts, hold).After.CurrentHit);
        Assert.Null(b.Step(restored, facts, Choose(b)).After.CurrentHit);
        var changed = restored.InheritedHit!.Value with { Damage = 900 };
        Assert.Throws<ArgumentException>(() => b.ValidateCursor(restored with { InheritedHit = changed }));
        Assert.Throws<ArgumentException>(() => b.ValidateCursor(restored with { InheritedHit = null }));
        Assert.Throws<ArgumentException>(() => b.ValidateCursor(restored with
            { ActiveHit = restored.ActiveHit! with { State = 4 } }));
        Assert.Throws<SourceActionRefusedException>(() => b.BeginSelected(hold, Origin(1), facts));
        var prior = Origin(1) with { State = old.State, Frame = old.Frame, HitState = old.HitState };
        Assert.Equal(old.CurrentHit, b.BeginSelected(hold, prior, facts).After.CurrentHit);
        var empty = new SourceActionHitState(b.Identity, null, null, new(81, 4));
        var unarmed = b.BeginSelected(hold, prior with { HitState = empty }, facts).After;
        Assert.Null(unarmed.CurrentHit);
        Assert.Equal(empty.AttackDistance, unarmed.AttackDistance);
        Assert.Throws<ArgumentException>(() => b.BeginSelected(hold, prior with
            { HitState = old.HitState with { Identity = new string('0', 64) } }, facts));
    }

    [Fact]
    public void SameArchiveAndCommandDigestCannotSwitchDefDirectory()
    {
        var a = Bank();
        var b = Bank("b", 7, true);
        var facts = new SourceActionFacts(0, default);
        Assert.Equal(7, b.BeginSelected(Choose(b), Origin(1), facts).Display.Animation);
        Assert.Equal(5, Assert.Single(a.OwnActions!));
        Assert.Null(b.OwnActions);
        Assert.Throws<ArgumentException>(() => b.BeginSelected(Choose(a), Origin(1), facts));
        Assert.Throws<ArgumentException>(() => b.BeginSelected(Choose(b) with { Definition = null }, Origin(1), facts));
        var before = a.BeginSelected(Choose(a), Origin(1), facts).After;
        Assert.Throws<ArgumentException>(() => b.Step(before, facts));
    }
    [Fact]
    public void IdleAirRecoveryRequiresAuthoredExactFloorResetAndOneDescendingOvershoot()
    {
        var bank = Bank();
        var a = bank.BeginSelected(Choose(bank) with { State = 5 }, Origin(1), new(0, default)).After
            with { Y = 1, VelocityY = 2 };
        Assert.True(bank.HasAuthoredFloorExit(5, 6));
        Assert.False(bank.HasAuthoredFloorExit(5, 8));
        Assert.False(bank.HasAuthoredFloorExit(7));
        Assert.True(SourceImportedRoundProgram.AuthoredAirRecovery(a, bank));
        foreach (var invalid in new[] { a with { Control = true }, a with { Y = 3 },
            a with { VelocityY = 0 }, a with { BorrowedStateOwner = "foreign" },
            a with { State = 7 }, a with { Y = -1 }, a with { Physics = "A" },
            a with { Execution = a.Execution with { MoveType = "H" } } })
            Assert.False(SourceImportedRoundProgram.AuthoredAirRecovery(invalid, bank));
    }
    [Fact]
    public void DormantSuperPauseHitRequiresVerifiedOwnSourceAndNoCollision()
    {
        var silent = Bank(attackBoxes:false);
        var active = Bank();
        var a = silent.BeginSelected(Choose(silent) with { State = 3 }, Origin(1), new(0, default)).After;
        var b = active.BeginSelected(Choose(active) with { State = 3 }, Origin(1), new(0, default)).After;
        Assert.NotNull(a.ActiveHit);
        Assert.True(SourceImportedRoundProgram.DormantSuperHit(a,silent));
        Assert.False(SourceImportedRoundProgram.DormantSuperHit(b,active));
        Assert.False(SourceImportedRoundProgram.DormantSuperHit(a with { State = 4 },silent));
        Assert.False(SourceImportedRoundProgram.DormantSuperHit(a with { BorrowedStateOwner = "foreign" },silent));
        Assert.False(SourceImportedRoundProgram.DormantSuperHit(a,silent,active.ReadAir(b.Animation,b.AirTime,b.AirElement).Pose));
    }
}
