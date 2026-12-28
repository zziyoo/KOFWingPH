using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
if(args.Length is not (1 or 2))throw new ArgumentException("CrossingCheck PRIVATE_OUTPUT [NATIVE_TURN_DIRECTORY]");
byte[] Read(string file)=>File.ReadAllBytes(Path.Combine(args[0],file+".json"));
var files=new[]{"battle","root","motion","mixed","peer","session","roll"}.Select(Read).ToArray();
SourceActualNeutralProgram Load(byte[] roll)=>SourceActualNeutralProgram.ParseCrossingSession(
    files[0],files[1],files[2],files[3],files[4],files[5],roll);
var p=Load(files[6]);
var prior=SourceActualNeutralProgram.ParseRoundSession(files[0],files[1],files[2],files[3],files[4],files[5]);
int steps=0,rejected=0,crossings=0,turns=0,restored=0,observations=0,fields=0,rows=0;
int images=0,sounds=0,noPush=0,immunity=0,hits=0,guards=0;
void Reject(Action action,string label)
{
    try{action();}
    catch(Exception e)when(e is ArgumentException or JsonException or InvalidDataException){rejected++;return;}
    throw new Exception("Admitted "+label);
}
Reject(()=>Load([.. files[6],32]),"changed roll source");
const InputBits X=InputBits.LightPunch;
const InputBits Roll=X|InputBits.LightKick;
static float Real(uint x)=>BitConverter.UInt32BitsToSingle(x);

foreach(int k in new[]{0,1})
foreach(int facing in new[]{k==0?1:-1,k==0?-1:1})
foreach(int distance in new[]{34,49,59})
{
    int z=1-k;
    BattleSimulation Host(SourceActualNeutralProgram program)=>BattleSimulation.ForMixedOwnedBattle(program,z,new(-600,600,0,0));
    var sim=Host(p);
    var old=Host(prior);
    float kx=-distance*.5f*facing;
    BattleState Start(BattleSimulation engine)=>engine.CreateOwnedBattleStart(k==0?kx:-kx,k==0?-kx:kx,1);
    var state=Start(sim);
    var first=state;
    bool observe=args.Length==2&&distance==34&&facing==(k==0?1:-1);
    string[] log=observe?File.ReadLines(Path.Combine(args[1],$"roll-{k}-turn.log")).Where(s=>s.StartsWith("Q74 ")).ToArray():[];
    SourceActualNeutralHostState Actor(int seat)=>state.Fighter(seat).SourceActualNeutralHost!;
    SourceActualNeutralFrame Root(int seat)=>Actor(seat).Root;
    void Check(bool yes,string label)
    {
        if(!yes)throw new Exception($"K={k} facing={facing} distance={distance} after tick={state.Frame-1} {label}");
    }
    FrameInput Keys(InputBits a,InputBits b)=>new(state.Frame,k==0?a:b,k==0?b:a);
    void Native(int t,InputBits a,InputBits b)
    {
        if(!observe||t>=291)return;
        Check(log.Length==291,"incomplete observation");
        var line=log[t].Split(' ');
        Check(int.Parse(line[1])==t,"native time");
        var map=line.Skip(2).Select(s=>s.Split('=')).ToDictionary(x=>x[0],x=>x[1].Split('/'));
        void Compare<T>(string label,T go,T core) where T:IEquatable<T>
        {
            fields++;
            Check(go.Equals(core),$"{label} native={go} core={core}");
        }
        for(int i=0;i<2;i++)
        {
            string name=i==0?"A":"D";
            int seat=i==0?k:z;
            var h=Actor(seat);
            var f=h.Root;
            var v=map[name];
            Compare(name+" key",int.Parse(map["input"][i]),(i==0?a:b) switch{Roll=>144,X=>128,_=>0});
            Compare(name+" state",int.Parse(v[0]),f.State);
            Compare(name+" time",int.Parse(v[1]),f.Time);
            Compare(name+" AIR",int.Parse(v[2]),f.Animation);
            Compare(name+" ctrl",bool.Parse(v[3]),h.OwnedRound!.Control);
            Compare(name+" x",float.Parse(v[5]),Real(f.PositionX));
            Compare(name+" vel",float.Parse(v[6]),Real(f.VelocityX));
            Compare(name+" facing",int.Parse(map["facing"][i]),f.Facing);
            Compare(name+" pause",int.Parse(map[i==0?"hp":"dhp"][0]),f.ContactFreeze);
            Compare(name+" life",int.Parse(map["life"][i]),state.Fighter(seat).Health);
            Compare(name+" power",int.Parse(map["pow"][i]),f.Power);
            if(f.Animation is 5 or 850)
                Compare(name+" draw element",int.Parse(map["draw"][i]),p.CrossingDisplayElement(h));
        }
        observations++;
    }
    void Step(InputBits a=0,InputBits b=0)
    {
        int t=state.Frame;
        var input=Keys(a,b);
        var before=BattleCheckpoint.Write(state);
        BattleStepResult result;
        try{result=sim.Step(state,input);}
        catch(Exception e){throw new Exception($"Step {t} gap={distance} K={k} facing={facing} keys={a}/{b}",e);}
        var replay=Host(t is 209 or 223 or 241 or 242?Load(files[6]):p).Step(BattleCheckpoint.Read(before),input);
        Check(BattleCheckpoint.Write(state).SequenceEqual(before)&&
            BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(replay.State))&&
            result.Events.SequenceEqual(replay.Events),"rollback mismatch");
        state=result.State;
        Native(t,a,b);
        foreach(var e in result.Events)
        {
            if(e.Type==BattleEventType.Hit)hits++;
            if(e.Type==BattleEventType.Blocked)guards++;
            if(e.MoveId!="source-state-850")continue;
            Check(e.SourceFighterId==k,"roll request owner");
            if(e.ActualSound!=null)sounds++;
            if(e.ActualAux?.Kind=="afterimage")images++;
            if(e.ActualAux?.Kind=="nothitby")immunity++;
            if(e.ActualAux?.Kind=="playerpush")noPush++;
        }
        steps++;restored++;
    }
    void Ready()=>Check(Root(k).State==0&&Root(z).State==0&&Actor(k).OwnedRound!.Control&&Actor(z).OwnedRound!.Control,
        "not back under human control");
    void Cross(int toward,InputBits key)
    {
        Ready();
        float x=Real(Root(k).PositionX),stationary=Real(Root(z).PositionX);
        int start=state.Frame;
        while(state.Frame<start+40)
        {
            int age=state.Frame-start;
            Step(age==0?key:0);
            Check(Real(Root(z).PositionX)==stationary,"suppressed push displaced opponent");
            if(age<32)Check(Root(k).State==850&&Root(k).Time==age+1&&
                Actor(k).OwnedRound!.Duel!.Crossing!.NoPush==(age<24),"roll clock or push window");
            if(Root(z).Animation==5||Root(k).Animation==5)turns++;
            if(age is 7 or 14 or 24 or 32 or 33)
            {
                Reject(()=>sim.Step(state,Keys(0,X)),"attack during crossover");
                var corrupt=JsonNode.Parse(BattleCheckpoint.Write(state))!;
                corrupt["Fighters"]![k]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Facing"]=-Root(k).Facing;
                Reject(()=>BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(corrupt)),"altered facing");
            }
        }
        Check(Real(Root(k).PositionX)==x+toward*94.5f&&Root(k).Facing==-toward&&Root(z).Facing==toward&&
              Root(k).Animation==0&&Root(z).Animation==0,"roll or turn did not complete");
        crossings++;Ready();
    }
    Reject(()=>old.Step(first,FrameInput.Empty(0)),"old session accepts crossing snapshot");
    Reject(()=>sim.Step(Start(old),FrameInput.Empty(0)),"crossing host accepts older session");
    Reject(()=>sim.Step(state,Keys(Roll,0)),"before control");
    while(state.Frame<209)Step();
    Reject(()=>sim.Step(state,Keys(0,Roll)),"wrong owner");
    Reject(()=>sim.Step(state,Keys(Roll,X)),"trade during roll");
    Cross(facing,Roll);
    while(state.Frame<=290)Step(0,state.Frame==255?X:0);
    Ready();
    Check(state.Fighter(k).Health==1144&&Root(z).Power==62&&Root(k).Power==20,"wrong post-turn payment");
    // A fresh, facing-relative approach and a stand guard, in the same
    // round after the swap. No position, state or health injection.
    InputBits fwd=Root(k).Facing==1?InputBits.Right:InputBits.Left;
    while(Math.Abs(Real(Root(k).PositionX)-Real(Root(z).PositionX))>62)Step(fwd);
    Step();
    for(int t=0;t<40;t++)Step(t==0?X:0,t<=23?fwd:0);
    Ready();
    Check(state.Fighter(z).Health==1500&&Actor(k).OwnedRound!.Blocks==1,"wrong back after turn");
    while(Math.Abs(Real(Root(k).PositionX)-Real(Root(z).PositionX))>49)Step(fwd);
    Step();
    Cross(-facing,InputBits.SourceZ);
    for(int t=0;t<40;t++)Step(t==0?X:0);
    Ready();Check(state.Fighter(z).Health==1470,"second turn lost peer hit");
    rows++;
}
if(rows!=12||crossings!=24||turns!=crossings*8||images!=crossings||sounds!=crossings||noPush!=crossings*24||
   immunity!=noPush||hits!=24||guards!=12||steps!=restored||observations!=(args.Length==2?582:0))
    throw new Exception("Missing crossing, request or rollback coverage.");
Console.WriteLine(JsonSerializer.Serialize(new{rows,steps,restored,crossings,turns,images,sounds,noPush,immunity,
    hits,guards,rejected,observations,fields}));
