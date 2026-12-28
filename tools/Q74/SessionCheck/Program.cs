using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length!=1)throw new ArgumentException("SessionCheck PRIVATE_OUTPUT");
byte[] Read(string file)=>File.ReadAllBytes(Path.Combine(args[0],file+".json"));
var files=new[]{"battle","root","motion","mixed","peer","session"}.Select(Read).ToArray();
SourceActualNeutralProgram Load()=>SourceActualNeutralProgram.ParseRoundSession(files[0],files[1],files[2],files[3],files[4],files[5]);
var program=Load();
var stage=new StageDefinition(-600,600,0,0);
BattleSimulation Host(int z,bool reload=false)=>BattleSimulation.ForMixedOwnedBattle(reload?Load():program,z,stage);
var prior=BattleSimulation.ForMixedOwnedBattle(SourceActualNeutralProgram.ParseMixedOwnedBattle(files[0],files[1],files[2],files[3],files[4]),0,stage);
int steps=0,restores=0,rejected=0,sessions=0,hits=0,guards=0,starts=0,cancels=0,low=0,avoids=0;
int longRounds=0,returns=0,freezes=0,walks=0,branches=0,near=0,far=0,whiffs=0;
static void Require(bool ok,string label)
{
    if(!ok)throw new Exception(label);
}
void Reject(Action action,string label)
{
    try{action();}
    catch(Exception e)when(e is ArgumentException or JsonException or InvalidDataException)
    {rejected++;return;}
    throw new Exception("Admitted "+label);
}
for(int i=0;i<files.Length;i++)
{
    var original=files[i];files[i]=[..original,32];
    Reject(()=>Load(),"unreviewed private product");files[i]=original;
}
const InputBits X=InputBits.LightPunch;
foreach(int z in new[]{0,1})
foreach(int facing in new[]{1,-1})
foreach(float gap in new[]{45f,70f,95f,96f,112f,112.25f})
{
    int k=1-z;
    var sim=Host(z);
    float start=-gap/2*facing;
    var state=sim.CreateOwnedBattleStart(z==0?start:-start,z==0?-start:start,z==0?1:1234567);
    sessions++;
    SourceActualNeutralHostState Actor(int id)=>state.Fighter(id).SourceActualNeutralHost!;
    SourceActualNeutralFrame Root(int id)=>Actor(id).Root;
    SourceOwnedRound Data(int id)=>Actor(id).OwnedRound!;
    float Position(int id)=>BitConverter.UInt32BitsToSingle(Root(id).PositionX);
    float Distance()=>(Position(k)-Position(z))*facing;
    InputBits Direction(int id,int sign)=>Root(id).Facing*sign==1?InputBits.Right:InputBits.Left;
    string At(string label)=>$"{label} ownerSeat={z} facing={facing} gap={gap} t={state.Frame} roots={Root(z).State}/{Root(k).State}";
    void Check(bool ok,string name)=>Require(ok,At(name));
    void Corrupt(int who,string name,Action<JsonNode> change)
    {
        var tree=JsonNode.Parse(BattleCheckpoint.Write(state))!;
        change(tree["Fighters"]![who]!["State"]!["SourceActualNeutralHost"]!);
        Reject(()=>sim.Step(BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(tree)),FrameInput.Empty(state.Frame)),name);
    }
    // Recompute the public checksum to exercise semantic validation
    // independently of byte corruption checks. No signing secret exists.
    BattleState Reseal(int seat,SourceActualNeutralHostState changed)
    {
        SourceActualNeutralHostState Bare(int i)
        {
            var h=i==seat?changed:Actor(i);
            return h with{OwnedRound=h.OwnedRound! with{PairDigest=""}};
        }
        var rng=state.SourceRandom!.Value;
        var digest=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{One=Bare(0),Two=Bare(1),rng})));
        FighterState WithDigest(int i)
        {
            var h=Bare(i);
            return state.Fighter(i) with{SourceActualNeutralHost=h with{OwnedRound=h.OwnedRound! with{PairDigest=digest}}};
        }
        return new BattleState(state.Frame,[WithDigest(0),WithDigest(1)],BattleState.CurrentStateVersion){SourceRandom=rng};
    }
    void Tick(int who,InputBits own=0,InputBits other=0)
    {
        int t=state.Frame;
        var input=new FrameInput(t,who==0?own:other,who==0?other:own);
        var before=BattleCheckpoint.Write(state);
        BattleStepResult result;
        try{result=sim.Step(state,input);}
        catch(Exception e){throw new Exception(At("Step failed "+input),e);}
        var replay=Host(z,gap==45&&t is 0 or 1 or 204 or 209 or 212 or 217)
            .Step(BattleCheckpoint.Read(before),input);
        Check(before.SequenceEqual(BattleCheckpoint.Write(state))&&
            BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&
            result.Events.SequenceEqual(replay.Events),"replay or old snapshot drift");
        steps++;restores++;
        int oldCancels=Data(z).Cancels+Data(k).Cancels;
        var old=Root(k);
        state=result.State;
        cancels+=Data(z).Cancels+Data(k).Cancels-oldCancels;
        Check(Root(z).Facing==facing&&Root(k).Facing==-facing&&Distance()>=34&&Root(z).Owner!=Root(k).Owner,
            "wrong orientation or owner");
        Check(state.Fighter(k).HitstopRemainingFrames==Root(k).ContactFreeze,"lost attack freeze projection");
        if(old.ContactFreeze>0)
        {
            Check(Root(k).Time==old.Time&&Root(k).AirTime==old.AirTime&&Root(k).ContactFreeze==old.ContactFreeze-1,
                "attack freeze advanced positive clock");
            freezes++;
        }
        foreach(var e in result.Events)
        {
            if(e.Type==BattleEventType.MoveStarted)
            {
                starts++;
                Check(e.SourceFighterId==who&&own==X,"start without physical edge");
                if(Root(who).State is 201 or 205)near++;else far++;
            }
            if(e.Type is BattleEventType.Hit or BattleEventType.Blocked)
            {
                bool blocked=e.Type==BattleEventType.Blocked;
                Check(e.SourceFighterId==who&&e.TargetFighterId==1-who&&
                    e.Amount==(blocked?0:who==z?56:30),"wrong payment");
                if(blocked)guards++;else hits++;
            }
        }
    }
    void Ready()
    {
        Check(Root(z).State==0&&Root(k).State==0&&Data(z).Control&&Data(k).Control&&
            Root(z).Attack==null&&Root(k).Attack==null&&Data(z).Reaction==null&&Data(k).Reaction==null&&
            Data(z).GuardHit==null&&Data(k).GuardHit==null,"missing return to input");
        returns++;
    }
    void Approach(int who,float limit)
    {
        Ready();
        int ticks=0;
        while(Distance()>limit)
        {
            float d=Distance();
            Tick(who,Direction(who,1));
            Check(++ticks<80&&Distance()<d&&Root(who).State==20,"real walk");walks++;
        }
        Tick(who);
        Check(Root(who).VelocityX==0&&Root(who).State==0,"walk release");
    }
    void Attack(int who,string route,int wantHits,int wantBlocks,int ticks)
    {
        Ready();
        int other=1-who,initial=hits,blocked=guards,priorStarts=starts;
        int health=state.Fighter(other).Health;
        float range=Distance();
        int expected=who==z?(range<59?205:200):((int)(range-33)<=18?201:200);
        for(int t=0;t<ticks;t++)
        {
            bool edge=t==0||route=="chain"&&(who==z?t is 8 or 16:t==19);
            bool defend=route is "high" or "low" or "switch" or "duck";
            InputBits key=0;
            if(defend&&t<=(who==z?(route=="duck"?6:7):23))
            {
                key=Direction(other,-1);
                if(route is "low" or "duck"&&t>=1||route=="switch"&&t>=4)key|=InputBits.Down;
            }
            if(route is "late-avoid" or "late-low" && t>=1&&t<=(who==z?6:23))
                key=Direction(other,-1)|(t>=2?InputBits.Down:0);
            Tick(who,edge?X:0,key);
            if(route is "late-avoid" or "late-low" && t==1)
                Check(Root(other).State==120&&Root(other).Time==1&&Distance()==range,"late guard walked");
            if(t==0)Check(Root(who).State==expected&&Root(who).Time==1,"wrong near/far body");
            if(route=="chain"&&t==1)
            {
                var h=Actor(who);
                var input=FrameInput.Empty(state.Frame);
                Reject(()=>sim.Step(Reseal(who,h with{OwnedRound=Data(who) with{Control=true}}),input),"early cancel authority");
                Reject(()=>sim.Step(Reseal(who,h with{OwnedRound=Data(who) with{MoveContact=5}}),input),"forged cancel clock");
                if(who==z)
                {
                    // This test-only sentinel makes the -2 MoveType=A write
                    // observable even when the original cell already held 0.
                    int[] bank=h.Root.Variables.ToArray();bank[2]=1;
                    var probe=Reseal(z,h with{Root=h.Root with{Variables=Array.AsReadOnly(bank)}});
                    var next=sim.Step(probe,input).State;
                    Check(next.Fighter(z).SourceActualNeutralHost!.Root.Variables[2]==0,"near attack global write skipped");
                }
            }
            if(route is "low" or "late-low"&&t==2)
            {
                Check(Root(other).State==152&&state.Fighter(other).GroundGuardCrouching==true&&Data(other).GuardHit!.Value.Reaction.Posture=="C","crouch guard contact");low++;
                Corrupt(other,"low guard receipt",h=>h["OwnedRound"]!["GuardHit"]!["Shake"]=1);
            }
            if(route is "duck" or "late-avoid"&&t==3)
            {
                Check(Root(other).State==131&&Root(other).Animation==131,"low avoidance posture");avoids++;
            }
            if(route=="switch"&&t==5)Check(Root(other).State==153,"standing guard to crouch slide");
            if(route=="high"&&t==(who==z?3:2))Check(Root(other).State==150,"standing guard contact");
            if(route=="low"&&t==13)Check(Root(other).State==153,"crouch knockback");
            if(route=="chain"&&who==k&&t==3)
            {
                Check(Root(k).ContactFreeze==8&&Root(z).State==5000&&Root(z).Time==1,"asymmetric pause");
                Corrupt(k,"freeze cursor",h=>h["Root"]!["ContactFreeze"]=0);
                Reject(()=>sim.Step(state,new(state.Frame,X,X)),"attack during freeze");
            }
        }
        Ready();
        Check(hits-initial==wantHits&&guards-blocked==wantBlocks&&
            state.Fighter(other).Health==health-wantHits*(who==z?56:30),"contact count, HP or guard drift");
        Check(starts-priorStarts==(route=="chain"?(who==z?3:2):1),"missing source transfer");
        if(!defendRoute(route)&&wantHits==0)whiffs++;
    }
    static bool defendRoute(string route)=>route is "high" or "low" or "switch" or "duck" or "late-avoid" or "late-low";

    Check(Root(z).State==5900&&Root(k).State==5900,"start");
    Reject(()=>sim.Step(state,new(0,X,0)),"early control");
    while(state.Frame<209)Tick(z);
    Ready();
    Reject(()=>Host(k).Step(state,FrameInput.Empty(state.Frame)),"swapped libraries");
    Reject(()=>prior.Step(state,FrameInput.Empty(state.Frame)),"old host");
    Reject(()=>sim.Step(state,new(state.Frame,X,X)),"trade");
    Reject(()=>sim.Step(state,new(state.Frame,InputBits.Up,0)),"air command");
    Corrupt(z,"owner",h=>h["Root"]!["Owner"]=Root(k).Owner);
    Corrupt(k,"side",h=>h["OwnedRound"]!["Duel"]!["Facing"]=facing);
    if(gap==45)
    {
        longRounds++;
        Attack(z,"chain",3,0,36);
        Approach(k,57);
        Attack(k,"chain",2,0,55);
        Approach(z,68);
        Attack(z,"high",0,1,24);
        Approach(k,68);
        Attack(k,"low",0,1,40);
        Approach(z,68);
        Attack(k,"high",0,1,40);
        Check(Data(z).Cancels==2&&Data(k).Cancels==1&&state.Fighter(z).Health==1440&&
            state.Fighter(k).Health==1032&&Root(z).Power==302&&Root(k).Power==142,"eight-contact session ledger");
        Approach(k,65);
        Tick(k,X);Tick(k);
        Reject(()=>sim.Step(state,FrameInput.Empty(state.Frame)),"ninth contact");
    }
    else if(gap==70)
    {
        var checkpoint=BattleCheckpoint.Write(state);
        foreach(var route in new[]{"high","low","duck","switch","near","late-avoid","late-low"})
        {
            state=BattleCheckpoint.Read(checkpoint);
            branches++;
            if(route=="near"){Approach(k,49);Attack(k,"plain",1,0,35);}
            else Attack(route is "duck" or "switch" or "late-avoid"?z:k,route,0,route is "duck" or "late-avoid"?0:1,40);
        }
    }
    else if(gap<=96)Attack(k,"plain",gap==95?1:0,0,35);
    else Attack(z,"plain",gap==112?1:0,0,25);
}
Require(longRounds==4&&low==12&&avoids==8&&whiffs==8&&cancels==12&&steps==restores&&walks>0&&near>0&&far>0,
    "incomplete session coverage");
Console.WriteLine(JsonSerializer.Serialize(new{sessions,longRounds,branches,steps,restores,starts,near,far,hits,
    guards,low,avoids,cancels,whiffs,freezes,walks,returns,rejected}));
