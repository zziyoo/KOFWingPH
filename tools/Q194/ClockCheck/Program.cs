using NewKOF.BattleCore.Combat;
using System.Security.Cryptography;
using System.Text.Json;

var selector=SourceCrouchNormalSelector.Parse(File.ReadAllBytes(args[0]),SourceCrouchNormalSelector.Fingerprint);
var body=SourceGroundNormalBodyProgram.ParseCrouch(File.ReadAllBytes(args[1]),SourceGroundNormalBodyProgram.CrouchFingerprint);
var posture=SourceAuthoredPostureBodyProgram.Parse(File.ReadAllBytes(args[2]));
var clock=new SourceCrouchAttackClock(selector,body,new SourceAuthoredPostureHost(posture));
int checks=0,frozen=0,advanced=0,returned=0,clears=0,banks=0,restored=0,epochs=0,draws=0;
void Eq<T>(T a,T b,string id){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{id}: expected {b}, got {a}");checks++;}
void Refuse(Action a,string why){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("Accepted "+why);}
int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
int[] Ints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetInt32()).ToArray();
uint[] Uints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
string List<T>(IEnumerable<T> a)=>string.Join(',',a);
var selected=new SourceCrouchSelectorFacts(11,"C",true,2,-1,0,false,true,["holddown","x"],[0,0,0,0]);
var first=clock.Begin(selected,1)??throw new Exception("No controlled selector");
Eq(first.State,400,"authored begin");Eq(first.Time,0,"authored begin Time");Eq(first.Air,0,"authored begin AIR");
Eq(clock.Begin(selected with{Commands=["holddown"]},1),null,"no fabricated begin");
Refuse(()=>clock.Validate(first with{Time=1}),"divergent time/AIR");
Refuse(()=>clock.Validate(first with{State=200}),"foreign standing state");
Refuse(()=>clock.Validate(first with{Air=-1}),"negative AIR");
Refuse(()=>clock.Validate(first with{Move="I"}),"forged entry move kind");
Refuse(()=>clock.Validate(first with{Once=[3]}),"forged entry persistence");
if(args.Length==4)
{
    byte[] bytes=File.ReadAllBytes(args[3]);
    Eq(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),"601891100ec7d3b901294c8bfe8c93f78c02199deb16ff47316f837c6625a9ca","exact epoch projection");
    using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
    Eq(S(d,"nativeDigest"),"2a8db25523aee4b7ee8008b3ebe0e7aee92f2ddae67f97511ee12b5fbb6528d1","native digest");
    Eq(N(d,"rounds"),2,"independent native runs");
    foreach(var epoch in d.GetProperty("epochs").EnumerateArray())
    {
        var e=epoch.GetProperty("entry");
        var facts=new SourceCrouchSelectorFacts(N(e,"state"),S(e,"type"),B(e,"control"),N(e,"roundState"),N(e,"var59"),N(e,"var2"),B(e,"hitpause"),B(e,"prefixAccepted"),
            e.GetProperty("commands").EnumerateArray().Select(x=>x.GetString()!).ToArray(),e.GetProperty("helperBank").ValueKind==JsonValueKind.Null?null:Ints(e,"helperBank"));
        SourceCrouchAttackCursor? cursor=clock.Begin(facts,N(e,"facing"));
        foreach(var frame in epoch.GetProperty("frames").EnumerateArray())
        {
            var c=frame.GetProperty("native");var end=frame.GetProperty("end");string id=$"{S(c,"route")}:{N(c,"seat")}:{N(c,"tick")}";
            if(cursor==null)throw new Exception(id+" lost source-owned attack");
            Eq(cursor.State,N(c,"state"),id+" prior state");Eq(cursor.Time,N(c,"time"),id+" prior time");
            Eq(cursor.Anim,N(c,"anim"),id+" prior anim");Eq(cursor.Air,N(c,"air"),id+" prior AIR");
            Eq(cursor.Move,S(c,"move"),id+" prior move");Eq(cursor.Facing,N(c,"facing"),id+" prior facing");
            Eq(List(cursor.Once),List(Ints(c,"once")),id+" prior persistence");
            var ext=new SourceCrouchAttackExternal(N(c,"seed"),new SourceOpeningBank(Ints(c,"vars"),Uints(c,"fvarBits").Select(BitConverter.UInt32BitsToSingle).ToArray()),
                0,N(c,"roundState"),S(c,"peerMove"),B(c,"hitpause"),N(c,"contact"),N(c,"hit"),N(c,"guarded"),N(c,"reversed"));
            var step=clock.Step(cursor,ext);
            var decoded=JsonSerializer.Deserialize<SourceCrouchAttackCursor>(JsonSerializer.Serialize(cursor))!;
            var replay=clock.Step(decoded,ext);
            Eq(JsonSerializer.Serialize(replay),JsonSerializer.Serialize(step),id+" exact step replay");restored++;
            Eq(step.Body.State,N(c,"expectedState"),id+" ordered body destination");
            Eq(step.Body.Seed,N(c,"expectedSeed"),id+" actual body RNG");
            var expectedDraws=c.GetProperty("draws").EnumerateArray().ToArray();
            Eq(step.Body.RngDraws.Length,expectedDraws.Length,id+" ordered RNG count");
            Eq(List(step.Body.RngDraws.Select(d=>$"{d.Before}:{d.After}")),List(replay.Body.RngDraws.Select(d=>$"{d.Before}:{d.After}")),id+" restored local RNG requests");
            for(int i=0;i<expectedDraws.Length;i++){
                Eq(step.Body.RngDraws[i].Before,expectedDraws[i][0].GetInt32(),id+" RNG before");
                Eq(step.Body.RngDraws[i].After,expectedDraws[i][1].GetInt32(),id+" RNG after");draws++;
            }
            Eq(List(step.Body.Fired),List(Ints(c,"direct")),id+" controller order");
            Eq(List(step.Body.Once),List(Ints(c,"expectedOnce")),id+" persistent writes");
            Eq(step.Body.Move,S(c,"expectedMove"),id+" body move type");
            var ints=Ints(c,"expectedVars");var fl=Uints(c,"expectedFvarBits");
            for(int i=0;i<60;i++){Eq(step.Body.Bank.Vars[i],ints[i],id+" bank "+i);banks++;}
            for(int i=0;i<40;i++){Eq(BitConverter.SingleToUInt32Bits(step.Body.Bank.Floats[i]),fl[i],id+" fbank "+i);banks++;}
            var hits=c.GetProperty("hits").EnumerateArray().ToArray();
            Eq(step.Body.Hits.Length,hits.Length,id+" HitDef count");
            for(int i=0;i<hits.Length;i++){Eq(step.Body.Hits[i].Site,N(hits[i],"site"),id+" HitDef site");Eq(List(step.Body.Hits[i].AttrStages),List(Ints(hits[i],"attrs")),id+" attr stages");if(step.Body.Hits[i].ClearsPriorHitDef)clears++;}
            if(step.Attack!=null)
            {
                Eq(step.Attack.State,N(end,"state"),id+" committed state");Eq(step.Attack.Time,N(end,"time"),id+" committed time");
                Eq(step.Attack.Anim,N(end,"anim"),id+" committed anim");Eq(step.Attack.Air,N(end,"air"),id+" committed AIR");
                Eq(step.Attack.Move,S(end,"moveText"),id+" committed move");
                Eq(body.AnimTime(step.Attack.Anim,step.Attack.Air),N(end,"animTime"),id+" committed animTime");
                Eq(step.Posture,null,id+" no false return");
                if(ext.Hitpause)frozen++;else advanced++;
            }
            else
            {
                var p=step.Posture?.Frame??throw new Exception(id+" missing authored posture handoff");
                Eq(p.State,N(end,"state"),id+" actual return state");Eq(p.Time,N(end,"time"),id+" actual return clock");
                Eq(p.Animation,N(end,"anim"),id+" actual return anim");Eq(p.AnimTime,N(end,"animTime"),id+" actual return AIR");
                Eq(p.Control,B(end,"ctrl"),id+" actual return control");Eq(p.StateType,S(end,"typeText"),id+" actual return type");
                Eq(p.Physics,S(end,"physicsText"),id+" actual return physics");returned++;
            }
            cursor=step.Attack;
        }
        Eq(cursor,null,"epoch ends by actual return");epochs++;
    }
    Eq(epochs,32,"all source epochs");Eq(frozen,264,"actual frozen body ticks");Eq(advanced,752,"actual advanced attack ticks");Eq(returned,32,"actual nested posture returns");Eq(clears,28,"actual ordered empty attr resets");Eq(draws,32,"actual ordered RNG draws");
}
Console.WriteLine(JsonSerializer.Serialize(new{checks,epochs,frozen,advanced,returned,clears,banks,restored,draws,partialOwner=true,fullHost=false}));
