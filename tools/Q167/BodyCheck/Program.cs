using System.Text.Json;
using NewKOF.BattleCore.Combat;

static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
static int[] Is(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(v=>v.GetInt32()).ToArray();
static float[] Fs(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(v=>v.GetSingle()).ToArray();
static void Eq(bool b,string label){if(!b)throw new InvalidOperationException(label);}
static bool Close(float a,float b)=>Math.Abs(a-b)<=0.0001f;
static bool Floats(float[] a,float[] b)=>a.Length==b.Length&&a.Zip(b).All(p=>Close(p.First,p.Second));
static string Wire<T>(T x)=>JsonSerializer.Serialize(x);
var body=SourceGroundNormalBodyProgram.Parse(File.ReadAllBytes(args[0]),SourceGroundNormalBodyProgram.Fingerprint);
using var doc=JsonDocument.Parse(File.ReadAllBytes(args[1]));
int count=0,hitCount=0,returns=0,sounds=0,replays=0,bankComparisons=0;var normalStates=new HashSet<int>();SourceGroundNormalInput? sample=null;
foreach(var scene in doc.RootElement.EnumerateArray()){
    string label=S(scene,"label");int[] once=[];int n=0;
    foreach(var x in scene.GetProperty("steps").EnumerateArray()){
        var e=x.GetProperty("expected");int tick=N(x,"tick");var c=$"{label}/{tick}/{N(x,"state")}/{N(x,"time")}";
        var f=new SourceGroundNormalInput(N(x,"state"),N(x,"time"),N(x,"anim"),N(x,"air"),S(x,"move"),N(x,"facing"),N(x,"seed"),
            new(Is(x,"vars"),Fs(x,"floats")),N(x,"config0"),2,S(x,"peerMove"),B(x,"hitpause"),N(x,"contact"),N(x,"hit"),N(x,"guarded"),N(x,"reversed"),once);
        normalStates.Add(f.State);if(f.State==210&&f.Time==0)sample=f;
        Eq(body.AnimTime(f.Anim,f.Air)==N(x,"animTime"),c+" AIR time");
        string before=Wire(f);var r=body.Run(f);var restored=JsonSerializer.Deserialize<SourceGroundNormalInput>(before)!;
        Eq(Wire(body.Run(restored))==Wire(r)&&before==Wire(f),c+" atomic snapshot replay");replays++;
        Eq(r.Seed==N(e,"seed"),c+" seed");Eq(r.State==N(e,"state"),c+" state");
        if(!r.ReturnRequested){Eq(r.Anim==N(e,"anim")&&r.Air==N(e,"air"),c+" anim/AIR");Eq(r.Move==S(e,"move"),c+" move");}
        Eq(r.Bank.Vars.SequenceEqual(Is(e,"vars")),c+" vars "+string.Join(",",r.Bank.Vars.Zip(Is(e,"vars")).Select((v,i)=>(v,i)).Where(v=>v.v.First!=v.v.Second).Select(v=>$"{v.i}:{v.v.First}/{v.v.Second}")));
        Eq(Floats(r.Bank.Floats,Fs(e,"floats")),c+" floats "+string.Join(",",r.Bank.Floats.Zip(Fs(e,"floats")).Select((v,i)=>(v,i)).Where(v=>!Close(v.v.First,v.v.Second)).Select(v=>$"{v.i}:{v.v.First}/{v.v.Second}")));
        Eq(Close(r.PositionDelta,e.GetProperty("dx").GetSingle()),c+" positional write");
        if(!r.ReturnRequested)Eq((r.Contact>0&&!f.Hitpause?r.Contact+1:r.Contact)==N(e,"contact"),c+" contact reset");
        var expectedSounds=e.GetProperty("sound").EnumerateArray().Select(s=>s.EnumerateArray().Select(v=>v.GetInt32()).ToArray()).ToArray();
        Eq(r.Sounds.Length==expectedSounds.Length&&r.Sounds.Zip(expectedSounds).All(s=>s.First.Group==s.Second[0]&&s.First.Sample==s.Second[1]),c+" sound requests");
        var expectedHits=e.GetProperty("hits").EnumerateArray().ToArray();
        Eq(r.Hits.Length==expectedHits.Length,c+" HitDef length "+r.Hits.Length+"/"+expectedHits.Length);
        foreach(var (h,v) in r.Hits.Zip(expectedHits)){
            var d=h.Definition;
            Eq(d.Attr==N(v,"attr")&&d.HitFlag==N(v,"hitflag")&&d.GuardFlag==N(v,"guardflag")&&d.Damage==N(v,"damage")&&d.GuardDamage==N(v,"guardDamage")&&d.GetPower==N(v,"getpower")&&d.GivePower==N(v,"givepower")&&d.GroundType==N(v,"type")&&d.Slide==N(v,"slide")&&d.HitTime==N(v,"hitTime")&&d.Id==N(v,"hitid")&&d.Pause.SequenceEqual(Is(v,"pause"))&&d.GuardPause.SequenceEqual(Is(v,"guardPause"))&&Floats(d.GroundVel,Fs(v,"groundVel"))&&Floats(d.AirVel,Fs(v,"airVel")),c+" payload "+Wire(d)+" native "+v.GetRawText());
        }
        once=r.Once;count++;n++;bankComparisons+=100;hitCount+=r.Hits.Length;sounds+=r.Sounds.Length;if(r.ReturnRequested)returns++;
    }
    Console.WriteLine($"{label}: {n} bodies, state {scene.GetProperty("steps")[0].GetProperty("state")}, complete source return");
}
Eq(normalStates.Count==8&&returns==18&&hitCount==20,"coverage");
Console.WriteLine(Wire(new {scenes=18,states=normalStates.Order().ToArray(),count,hitCount,returns,sounds,replays,bankComparisons}));

// Explicit synthetic branch/refusal checks; never counted as native scenes.
Eq(sample is not null,"heavy-body fixture missing");var baseInput=sample!;
int refused=0;void Refuse(Action action){try{action();throw new InvalidOperationException("Unexpectedly accepted invalid input");}catch(ArgumentException){refused++;}}
var wrongBytes=File.ReadAllBytes(args[0]);wrongBytes[0]^=1;
Refuse(()=>SourceGroundNormalBodyProgram.Parse(wrongBytes,SourceGroundNormalBodyProgram.Fingerprint));
Refuse(()=>body.Run(baseInput with{State=400}));Refuse(()=>body.Run(baseInput with{Anim=241}));
Refuse(()=>body.Run(baseInput with{Once=[999]}));Refuse(()=>body.Run(baseInput with{Air=-1}));
Refuse(()=>body.Run(baseInput with{Seed=0}));Refuse(()=>body.Run(baseInput with{Facing=0}));
Refuse(()=>body.Run(baseInput with{Guarded=1}));Refuse(()=>body.Run(baseInput with{Contact=1,Hit=0}));
Refuse(()=>body.Run(baseInput with{RoundState=1}));
var modeBank=new SourceOpeningBank((int[])baseInput.Bank.Vars.Clone(),(float[])baseInput.Bank.Floats.Clone());modeBank.Vars[10]=2;
foreach(var id in new[]{210,240}){
    var input=baseInput with{State=id,Anim=id,Bank=modeBank,Once=[]};var prior=Wire(input);var changed=body.Run(input);
    Eq(changed.Anim==id+1&&changed.Air==0&&Wire(input)==prior,"alternate animation source branch");
    Eq(Wire(changed)==Wire(body.Run(JsonSerializer.Deserialize<SourceGroundNormalInput>(prior)!)),"alternate animation replay");
}
Console.WriteLine(Wire(new {syntheticAlternateAnimations=2,refused}));
// A source-owned free-running body clock with no contact supplied: the controller
// rows run through their own end condition, without using per-tick observations.
int whiffBodies=0,whiffHitDefs=0;
foreach(int id in normalStates.Order()){
    var input=baseInput with{State=id,Time=0,Anim=id,Air=0,Move="A",Hitpause=false,Contact=0,Hit=0,Guarded=0,Reversed=0,PeerMove="I",Once=[]};
    bool done=false;
    for(int i=0;i<120;i++){
        var r=body.Run(input);whiffBodies++;whiffHitDefs+=r.Hits.Length;
        if(r.ReturnRequested){Eq(body.AnimTime(input.Anim,input.Air)==0,"premature whiff return");done=true;break;}
        input=input with{Time=input.Time+1,Anim=r.Anim,Air=r.Air+1,Move=r.Move,Bank=r.Bank,Seed=r.Seed,Once=r.Once};
    }
    Eq(done,$"whiff never recovered: {id}");
}
Console.WriteLine(Wire(new {syntheticWhiffStates=normalStates.Count,whiffBodies,whiffHitDefs}));
