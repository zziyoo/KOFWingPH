using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

// Acquisition facts only. These assertions deliberately do not claim a live Target lifetime.
public sealed class R19F44AAcquisitionTests
{
    static FighterDefinition Fighter() => new("f44a-owned", [
        new("strike", [], InputBits.LightPunch), new("immune", [], InputBits.HeavyPunch)], [
        new("strike", "strike", 1, 5, 12, attacks: [
            new(28, 28, 26, 26, damage: 11, guardDamage: 0, hitstunFrames: 8,
                blockstunFrames: 8, hitstopFrames: 2, contactGroup: 1)]),
        new("immune", "immune", 1, 15, 2, invulnerableFrames: 16)], allowStrikeClash: false);

    static BattleSimulation Game(SourceObjectPlan? plan = null)
    {
        var roster = new FightRoster(Fighter(), Fighter());
        return new(roster, new StageDefinition(-640, 640, 0, 1), sourceObjects: plan,
            recordTargetAcquisitions:true);
    }

    static BattleState Start(int seat, bool far = false)
    {
        int sign = seat == 0 ? 1 : -1;
        var f = new FighterState[2];
        f[seat] = FighterState.Create(seat, 1000, 0, sign > 0 ? Facing.Right : Facing.Left);
        f[1-seat] = FighterState.Create(1-seat, 1000, (far ? 400 : 42)*sign,
            sign > 0 ? Facing.Left : Facing.Right);
        return new(0, f, BattleState.CurrentStateVersion);
    }

    static JsonElement[] Facts(BattleState s)
    {
        using var doc = JsonDocument.Parse(BattleCheckpoint.Write(s));
        Assert.True(doc.RootElement.TryGetProperty("TargetAcquisitions", out var domain),
            "F44-A RED: accepted contact acquisition facts are not captured by BattleCore.");
        return domain.GetProperty("Records").EnumerateArray().Select(e => e.Clone()).ToArray();
    }
    static int Int(JsonElement e, string key) => e.GetProperty(key).GetInt32();
    static FrameInput Input(BattleState s, int seat, InputBits own = 0, InputBits other = 0) =>
        new(s.Frame, seat == 0 ? own : other, seat == 1 ? own : other);

    [Theory]
    [InlineData(0, "hit")] [InlineData(1, "hit")]
    [InlineData(0, "zero-guard")] [InlineData(1, "zero-guard")]
    [InlineData(0, "whiff")] [InlineData(1, "whiff")]
    [InlineData(0, "immune")] [InlineData(1, "immune")]
    public void SettlementBranchRegistersFactsIndependentlyOfHealthLoss(int seat, string kind)
    {
        var sim = Game(); var clone = Game(); var s = Start(seat, kind == "whiff");
        int raw = 0, settled = 0;
        BattleState? acquired = null;
        for (int t = 0; t < 40; t++)
        {
            var fork = BattleCheckpoint.Read(BattleCheckpoint.Write(s));
            var input = Input(s, seat, t == 0 ? InputBits.LightPunch : 0,
                kind == "zero-guard" ? (seat == 0 ? InputBits.Right : InputBits.Left)
                : kind == "immune" && t == 0 ? InputBits.HeavyPunch : 0);
            var a = sim.Step(s, input); var b = clone.Step(fork, input); s = a.State;
            Assert.Equal(BattleCheckpoint.Write(s), BattleCheckpoint.Write(b.State));
            Assert.Equal(a.Contacts.ToArray(), b.Contacts.ToArray());
            Assert.Equal(a.ObjectContacts.ToArray(), b.ObjectContacts.ToArray());
            Assert.Equal(a.Events.ToArray(), b.Events.ToArray());
            raw += a.Contacts.Count;
            int accepted = a.Events.Count(e => e.Type is BattleEventType.Hit or BattleEventType.Blocked);
            settled += accepted;
            if (accepted > 0) acquired ??= s;
        }
        bool valid = kind is "hit" or "zero-guard";
        Assert.Equal(valid ? 7 : 0, raw);
        Assert.Equal(valid ? 1 : 0, settled);
        Assert.Equal(kind == "hit" ? 989 : 1000, s.Fighter(1-seat).Health);
        if (valid)
        {
            Assert.NotNull(acquired);
            Assert.Equal(kind == "hit" ? FighterLogicState.Hitstun : FighterLogicState.Blockstun,
                acquired.Fighter(1-seat).LogicState);
            var fact = Assert.Single(Facts(acquired));
            Assert.Equal(seat, Int(fact, "AttackerSeat")); Assert.Equal(0, Int(fact, "AttackerInstanceId"));
            Assert.Equal(1-seat, Int(fact, "TargetSeat")); Assert.Equal(0, Int(fact, "TargetInstanceId"));
            Assert.Equal(kind == "zero-guard", fact.GetProperty("Blocked").GetBoolean());
            Assert.Equal(1, Int(fact, "ContactGroup")); Assert.Equal(0, Int(fact, "ContactEpoch"));
            Assert.Equal("strike", fact.GetProperty("MoveId").GetString());
        }
        Assert.Equal(valid ? 1 : 0, Facts(s).Length);
        // Facts remain historical after recovery; they are not an active-target query.
        Assert.Equal(FighterLogicState.Standing, s.Fighter(1-seat).LogicState);
    }

    static SourceObjectPlan Bodies(int seat, bool attacking, bool duplicate = false, bool child = false, bool both = false)
    {
        SourceObjectDefinition Def(string id, int state, int sourceId)
        {
            var p = SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new {
                format=1, state, animation=100, frameStarts=new[]{0}, initialStateType="S", initialMoveType="I",
                attackOwners=Array.Empty<int>(), initialVariables=new Dictionary<string,int>(), controllers=Array.Empty<object>()}), 24);
            var body = new SourceObjectCombatProfile(30, [new(0, state, 100, [new(-10,10,0,45)],
                attacking ? [new(28,28,26,26,1,5,damage:7,guardDamage:0,hitstunFrames:6,blockstunFrames:6,contactGroup:1)] : [])]);
            return new(id, sourceId, p, combat:body);
        }
        var rules = new List<SourceObjectSpawnRule>{SourceObjectSpawnRule.OnRoundStart(seat,"body")};
        if (duplicate) rules.Add(SourceObjectSpawnRule.OnRoundStart(seat,"body"));
        if (both) rules.Add(SourceObjectSpawnRule.OnRoundStart(1-seat,"body"));
        if (child) rules.Add(SourceObjectSpawnRule.OnParentTick("body",1,"child"));
        return new(child ? [Def("body",80,711),Def("child",81,711)] : [Def("body",80,711)], rules);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void RootRegistersActualBodyAndRootSeparatelyFromAcceptedContacts(int seat)
    {
        var sim = Game(Bodies(1-seat, false)); var s = Start(seat);
        int incoming = 0;
        for (int t=0;t<35;t++) {
            var step=sim.Step(s,Input(s,seat,t==2?InputBits.LightPunch:0)); s=step.State;
            incoming+=step.ObjectContacts.Count(c=>c.Incoming);
        }
        Assert.Equal(1,incoming); Assert.Empty(s.SourceObjects!.Instances);
        var facts=Facts(s); Assert.Equal(2,facts.Length);
        Assert.All(facts,f=>Assert.Equal(seat,Int(f,"AttackerSeat")));
        Assert.Equal(new[]{0,1},facts.Select(f=>Int(f,"TargetInstanceId")).Order().ToArray());
        Assert.All(facts,f=>Assert.Equal(1-seat,Int(f,"TargetSeat")));
        Assert.All(facts,f=>Assert.Equal(0,Int(f,"AttackerInstanceId")));
        // Body retirement does not change historical identities into a live reference.
    }

    [Theory] [InlineData(0,false)] [InlineData(1,false)] [InlineData(0,true)] [InlineData(1,true)]
    public void IndependentBodiesAcquireOnTheirOwnInstanceIncludingChildren(int seat, bool child)
    {
        var plan=Bodies(seat,true,duplicate:!child,child:child); var sim=Game(plan); var s=Start(seat);
        var receipts=new List<SourceObjectContact>();
        for(int t=0;t<35;t++) {
            var step=sim.Step(s,Input(s,seat,other:seat==0?InputBits.Right:InputBits.Left));
            receipts.AddRange(step.ObjectContacts); s=step.State;
        }
        Assert.Equal(2,receipts.Count(c=>!c.Incoming));
        Assert.Equal(993,s.Fighter(1-seat).Health);
        Assert.Single(receipts,c=>c.Blocked); Assert.Single(receipts,c=>!c.Blocked);
        var facts=Facts(s); Assert.Equal(2,facts.Length);
        Assert.Equal(new[]{1,2},facts.Select(f=>Int(f,"AttackerInstanceId")).Order().ToArray());
        Assert.All(facts,f=>{Assert.Equal(seat,Int(f,"AttackerSeat"));Assert.Equal(1-seat,Int(f,"TargetSeat"));
            Assert.Equal(0,Int(f,"TargetInstanceId"));});
        Assert.Single(facts,f=>f.GetProperty("Blocked").GetBoolean());
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void SingleObjectZeroDamageGuardIsAnAcquisition(int seat)
    {
        var sim=Game(Bodies(seat,true));var s=Start(seat);var receipts=new List<SourceObjectContact>();
        for(int t=0;t<35;t++) {
            var step=sim.Step(s,Input(s,seat,other:seat==0?InputBits.Right:InputBits.Left));
            receipts.AddRange(step.ObjectContacts);s=step.State;
        }
        var contact=Assert.Single(receipts);Assert.True(contact.Blocked);Assert.Equal(0,contact.Damage);
        Assert.Equal(1000,s.Fighter(1-seat).Health);
        var fact=Assert.Single(Facts(s));Assert.Equal(1,Int(fact,"AttackerInstanceId"));
        Assert.True(fact.GetProperty("Blocked").GetBoolean());
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void AnotherAttackInstanceAddsOneFactWithoutDuplicatingPersistentContact(int seat)
    {
        var sim=Game();var s=Start(seat);
        for(int t=0;t<60;t++)s=sim.Step(s,Input(s,seat,t is 0 or 30?InputBits.LightPunch:0)).State;
        Assert.Equal(978,s.Fighter(1-seat).Health);
        var facts=Facts(s);Assert.Equal(2,facts.Length);
        Assert.Equal(2,facts.Select(f=>Int(f,"AttackStartFrame")).Distinct().Count());
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void BothSeatsOwnTheirExactBodyFactsInOneFight(int seat)
    {
        var sim=Game(Bodies(seat,true,both:true));var s=Start(seat);
        for(int t=0;t<35;t++)s=sim.Step(s,Input(s,seat)).State;
        Assert.Equal(993,s.Fighter(0).Health);Assert.Equal(993,s.Fighter(1).Health);
        var facts=Facts(s);Assert.Equal(2,facts.Length);
        Assert.Equal(new[]{0,1},facts.Select(f=>Int(f,"AttackerSeat")).Order().ToArray());
        Assert.Equal(new[]{1,2},facts.Select(f=>Int(f,"AttackerInstanceId")).Order().ToArray());
        Assert.All(facts,f=>Assert.Equal(1-Int(f,"AttackerSeat"),Int(f,"TargetSeat")));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void MultiplePayloadsAndMoveHitResetKeepTheirActualEpochAndController(int seat)
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        var fighter=FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(root,
            "tests/fixtures/combat-import/generated/owned-c/fighter.json")),"owned-c").Definition;
        var sim=new BattleSimulation(new FightRoster(fighter,fighter),new StageDefinition(-640,640,0,1),recordTargetAcquisitions:true);
        var s=Start(seat);
        for(int t=0;t<90;t++)s=sim.Step(s,Input(s,seat,t==0?InputBits.LightPunch:0)).State;
        Assert.Equal(976,s.Fighter(1-seat).Health);
        var facts=Facts(s);Assert.Equal(2,facts.Length);
        Assert.Equal(new[]{1,2},facts.Select(f=>Int(f,"ContactGroup")).ToArray());
        Assert.Equal(new[]{1,3},facts.Select(f=>Int(f,"HitDefController")).ToArray());
        Assert.True(Int(facts[1],"ContactEpoch")>Int(facts[0],"ContactEpoch"));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void EveryBodyCheckpointCutResumesTheSameTailAfterContactAndRetirement(int seat)
    {
        var plan=Bodies(seat,true,child:true);var sim=Game(plan);var s=Start(seat);
        var before=new List<byte[]>();var after=new List<BattleStepResult>();
        for(int t=0;t<35;t++) {
            before.Add(BattleCheckpoint.Write(s));
            var step=sim.Step(s,Input(s,seat,other:seat==0?InputBits.Right:InputBits.Left));
            after.Add(step);s=step.State;
        }
        Assert.Equal(2,Facts(s).Length);Assert.Empty(s.SourceObjects!.Instances);
        int frames=0;
        for(int cut=0;cut<35;cut++) {
            var fork=BattleCheckpoint.Read(before[cut]);var clone=Game(plan);
            for(int t=cut;t<35;t++) {
                var actual=clone.Step(fork,after[t].Input);fork=actual.State;
                Assert.Equal(BattleCheckpoint.Write(after[t].State),BattleCheckpoint.Write(fork));
                Assert.Equal(after[t].TargetAcquisitions.ToArray(),actual.TargetAcquisitions.ToArray());
                Assert.Equal(after[t].Contacts.ToArray(),actual.Contacts.ToArray());
                Assert.Equal(after[t].ObjectContacts.ToArray(),actual.ObjectContacts.ToArray());
                Assert.Equal(after[t].Events.ToArray(),actual.Events.ToArray());frames++;
            }
        }
        Assert.Equal(630,frames);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void RecordingIsOptInAndDoesNotChangeAnyExistingCombatState(int seat)
    {
        var plan=Bodies(seat,true,child:true);var sim=Game(plan);
        var old=new BattleSimulation(new FightRoster(Fighter(),Fighter()),new StageDefinition(-640,640,0,1),sourceObjects:plan);
        var a=Start(seat);var b=Start(seat);
        for(int t=0;t<40;t++) {
            var input=Input(a,seat,other:seat==0?InputBits.Right:InputBits.Left);
            var x=sim.Step(a,input);var y=old.Step(b,input);a=x.State;b=y.State;
            var node=JsonNode.Parse(BattleCheckpoint.Write(a))!;
            Assert.True(node.AsObject().Remove("TargetAcquisitions"));node["Format"]=(int)node["Format"]!-10000;
            Assert.True(JsonNode.DeepEquals(node,JsonNode.Parse(BattleCheckpoint.Write(b))));
            Assert.Equal(x.Contacts.ToArray(),y.Contacts.ToArray());
            Assert.Equal(x.ObjectContacts.ToArray(),y.ObjectContacts.ToArray());Assert.Equal(x.Events.ToArray(),y.Events.ToArray());
            Assert.Null(b.TargetAcquisitions);Assert.Empty(y.TargetAcquisitions);
        }
        var snapshot=BattleCheckpoint.Read(BattleCheckpoint.Write(a));
        Assert.Throws<ArgumentException>(()=>old.Step(snapshot,Input(snapshot,seat)));
        Assert.Throws<ArgumentException>(()=>sim.Step(b,Input(b,seat)));
    }

    [Theory]
    [InlineData("missing-domain")] [InlineData("wrong-envelope")]
    [InlineData("duplicate")] [InlineData("future")] [InlineData("foreign-seat")]
    public void ActualAcquisitionCheckpointsRejectMissingOrForgedFacts(string change)
    {
        var sim=Game();var s=Start(0);
        for(int t=0;t<5;t++)s=sim.Step(s,Input(s,0,t==0?InputBits.LightPunch:0)).State;
        Assert.Single(Facts(s));
        var node=JsonNode.Parse(BattleCheckpoint.Write(s))!;
        var records=node["TargetAcquisitions"]!["Records"]!.AsArray();
        switch(change) {
            case "missing-domain":node.AsObject().Remove("TargetAcquisitions");break;
            case "wrong-envelope":node["Format"]=(int)node["Format"]!-10000;break;
            case "duplicate":records.Add(records[0]!.DeepClone());break;
            case "future":records[0]!["Frame"]=s.Frame;break;
            case "foreign-seat":records[0]!["TargetSeat"]=0;break;
        }
        var bytes=System.Text.Encoding.UTF8.GetBytes(node.ToJsonString());
        if(change is "missing-domain" or "wrong-envelope")Assert.Throws<JsonException>(()=>BattleCheckpoint.Read(bytes));
        else Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(bytes));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void FaultedObjectHitDefDoesNotRegisterItsAuthoredFallback(int seat)
    {
        object N(int n)=>new {kind="number",value=n.ToString(),args=Array.Empty<object>()};
        var read=new {kind="rootvar",value="var",args=new[]{N(3),N(0),N(20)}};
        var controller=new {kind="hitdef",condition=new {kind="binary",value="=",args=new object[]{
            new{kind="symbol",value="time",args=Array.Empty<object>()},N(1)}},persistent=0,ignoreHitPause=false,
            values=new Dictionary<string,object>{{"damage",read}}};
        var program=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new {
            format=1,state=80,animation=100,frameStarts=new[]{0},initialStateType="S",initialMoveType="I",
            attackOwners=Array.Empty<int>(),initialVariables=new Dictionary<string,int>(),controllers=new[]{controller}}),20);
        var body=new SourceObjectDefinition("fault",711,program,combat:new(30,[new(0,80,100,
            [new(-10,10,0,45)],[new(28,28,26,26,1,5,damage:999,contactGroup:1)],0)]));
        var plan=new SourceObjectPlan([body],[SourceObjectSpawnRule.OnRoundStart(seat,"fault")],
            rootScopes:[new(seat,["var(3)"],[],[])]);
        var sim=Game(plan);var s=Start(seat);bool faultSeen=false;
        for(int t=0;t<25;t++) {
            var step=sim.Step(s,Input(s,seat));s=step.State;
            Assert.Empty(step.ObjectContacts);Assert.Empty(step.TargetAcquisitions);
            foreach(var instance in s.SourceObjects!.Instances)
                if(instance.Execution.EvaluatedHitDef is {} payload) {
                    Assert.Equal(SourceHitDefFault.UninitializedSlot,payload.Fault);faultSeen=true;
                }
        }
        Assert.True(faultSeen);Assert.Equal(1000,s.Fighter(1-seat).Health);Assert.Empty(Facts(s));
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void NotHitByDenialDoesNotAcquireTheBodyEvenWhenTheRootIsHit(int seat)
    {
        var condition=new {kind="binary",value="=",args=new object[]{
            new {kind="symbol",value="time",args=Array.Empty<object>()},
            new {kind="number",value="0",args=Array.Empty<object>()}}};
        var source=SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(new {
            format=1,state=88,animation=100,frameStarts=new[]{0},initialMoveType="A",initialStateType="S",
            initialVariables=new Dictionary<string,int>(),attackOwners=new[]{0},controllers=new[]{
                new {kind="hitdef",condition,persistent=0,ignoreHitPause=false,values=new Dictionary<string,object>()}}}),1,18);
        var strike=new MoveDefinition("strike","strike",1,5,12,attacks:[new(28,28,26,26,damage:11,
            hitstunFrames:8,contactGroup:1,sourceHitAttr:"S,NA")],sourceProgram:source);
        var fighter=new FighterDefinition("f44a-typed",[new("strike",[],InputBits.LightPunch)],[strike],allowStrikeClash:false);
        var p=SourceControllerProgram.ParseObject(JsonSerializer.SerializeToElement(new {
            format=1,state=80,animation=100,frameStarts=new[]{0},initialStateType="S",initialMoveType="I",
            attackOwners=Array.Empty<int>(),initialVariables=new Dictionary<string,int>(),controllers=Array.Empty<object>()}),24);
        var body=new SourceObjectDefinition("filtered",711,p,combat:new(30,[new(0,80,100,[new(-10,10,0,45)],[],
            sourceNotHitBy:new(0,12,"S",[]))]));
        var plan=new SourceObjectPlan([body],[SourceObjectSpawnRule.OnRoundStart(1-seat,"filtered")]);
        var sim=new BattleSimulation(new FightRoster(fighter,fighter),new StageDefinition(-640,640,0,1),
            sourceObjects:plan,recordTargetAcquisitions:true);var s=Start(seat);int rootHits=0;
        for(int t=0;t<35;t++) {
            var step=sim.Step(s,Input(s,seat,t==2?InputBits.LightPunch:0));s=step.State;
            Assert.Empty(step.ObjectContacts);rootHits+=step.Events.Count(e=>e.Type==BattleEventType.Hit);
            if(s.SourceObjects!.Instances.SingleOrDefault() is {} instance)Assert.Equal(30,instance.Combat!.Value.Health);
        }
        Assert.Equal(1,rootHits);Assert.Equal(989,s.Fighter(1-seat).Health);
        var fact=Assert.Single(Facts(s));Assert.Equal(0,Int(fact,"TargetInstanceId"));
        Assert.Equal(1-seat,Int(fact,"TargetSeat"));
    }
}
