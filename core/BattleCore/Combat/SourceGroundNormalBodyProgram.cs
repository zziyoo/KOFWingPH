using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceGroundNormalInput(int State,int Time,int Anim,int Air,string Move,int Facing,
    int Seed,SourceOpeningBank Bank,int Config0,int RoundState,string PeerMove,bool Hitpause,
    int Contact,int Hit,int Guarded,int Reversed,int[] Once);
public sealed record SourceGroundNormalHit(int Site,SourceOpeningNormalHitDef Definition)
{
    // Body-only observations. The historical standing receipt wire is unchanged.
    [System.Text.Json.Serialization.JsonIgnore] public bool ClearsPriorHitDef => Definition.Attr==0;
    [System.Text.Json.Serialization.JsonIgnore] public int[] AttrStages => [0,Definition.Attr,Definition.Attr];
    [System.Text.Json.Serialization.JsonIgnore] public bool Fall {get;init;}
}
public sealed record SourceGroundNormalResult(int State,int Anim,int Air,string Move,bool ReturnRequested,int Seed,
    SourceOpeningBank Bank,int Contact,int Hit,int Guarded,int Reversed,int[] Once,int[] Fired,
    float PositionDelta,SourceOpeningNormalSound[] Sounds,SourceGroundNormalHit[] Hits)
{
    // The body returns the actual ordered random requests to the owning scheduler.
    // The earlier isolated body receipt wire remains unchanged.
    [System.Text.Json.Serialization.JsonIgnore]
    public SourceOpeningRootDraw[] RngDraws {get;init;}=[];
}

/// <summary>Opt-in isolated ordered body engine for separately authenticated standing
/// and authored crouching normal products.
/// The scheduler supplies the current body clock, owned banks, peer movement and
/// contact facts. No receiver, collision, payment, selection or scheduler is
/// implicitly installed; unsupported body states and unreviewed products refuse.
/// </summary>
public sealed class SourceGroundNormalBodyProgram
{
    public const string Fingerprint="beaf648ee3bb96da6f1eb31b70bce9bc003a0055619ec79b15e26c1f98cf043e";
    private sealed record Body(JsonElement[] Rows,Dictionary<int,JsonElement> HitDefs);
    private readonly Dictionary<int,Body> _bodies;
    private readonly Dictionary<int,int[]> _air;
    private readonly bool _crouch;
    public const string CrouchFingerprint="96d84c8e0a45488b7dd5175edac0d20b4a444b88179193f9d0f0faf0800ca002";
    private SourceGroundNormalBodyProgram(Dictionary<int,Body> bodies,Dictionary<int,int[]> air,bool crouch=false){_bodies=bodies;_air=air;_crouch=crouch;}
    private static void Require(bool b,string why)=>SourceOrderedActorQueue.Require(b,why);
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static int I(object v)=>v switch{int i=>i,float f when float.IsFinite(f)=>checked((int)f),_=>throw new ArgumentException("Invalid integer operand.")};
    private static float F(object v)=>v switch{int i=>i,float f when float.IsFinite(f)=>f,_=>throw new ArgumentException("Invalid float operand.")};
    private static bool T(object v)=>F(v)!=0;
    private static int B(bool b)=>b?1:0;
    public static SourceGroundNormalBodyProgram Parse(byte[] data,string pin)
    {
        Require(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant()==pin,"Unreviewed normal body product.");
        using var doc=JsonDocument.Parse(data);var d=doc.RootElement;
        Require(N(d,"format")==1&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean()&&S(d,"prior")==SourceOpeningNormalProgram.Fingerprint,"Foreign normal body product.");
        var air=d.GetProperty("actions").EnumerateObject().Where(x=>int.Parse(x.Name)>=200&&int.Parse(x.Name)<=245)
            .ToDictionary(x=>int.Parse(x.Name),x=>x.Value.GetProperty("times").EnumerateArray().Select(t=>t.GetInt32()).ToArray());
        Require(air.Values.All(t=>t.Length>0&&t.All(n=>n>0)),"Unsupported AIR duration.");
        var bodies=new Dictionary<int,Body>();
        foreach(var b in d.GetProperty("states").EnumerateArray()){
            int id=N(b,"state");var h=b.GetProperty("header");
            if(S(h,"type")!="S")continue; // Crouch is not linked by this candidate.
            Require(S(h,"movetype")=="A"&&S(h,"physics")=="N"&&S(h,"anim")==id.ToString(CultureInfo.InvariantCulture)&&S(h,"ctrl")=="0"&&S(h,"velset")=="0,0"&&S(h,"poweradd")=="0"&&S(h,"facep2")=="1"&&air.ContainsKey(id),"Unsupported normal header.");
            var rows=b.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
            Require(rows.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,rows.Length))&&rows.All(r=>S(r,"kind") is "playsnd" or "hitdef" or "varset" or "varadd" or "changeanim" or "posadd" or "movehitreset" or "statetypeset" or "changestate"),"Unreviewed ordered normal rows.");
            var defs=b.GetProperty("hitdefs").EnumerateArray().ToDictionary(x=>N(x,"site"),x=>x.GetProperty("payload").Clone());
            bodies.Add(id,new(rows,defs));
        }
        Require(bodies.Count==8,"Missing standing normal definitions.");return new(bodies,air);
    }
    public static SourceGroundNormalBodyProgram ParseCrouch(byte[] data,string pin)
    {
        Require(pin==CrouchFingerprint&&Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant()==pin,"Unreviewed crouch normal product.");
        using var doc=JsonDocument.Parse(data);var d=doc.RootElement;
        Require(N(d,"format")==1&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean()&&S(d,"posture")=="C","Foreign crouch normal product.");
        int[] states=[400,410,430,440];
        var air=d.GetProperty("actions").EnumerateObject().ToDictionary(x=>int.Parse(x.Name,CultureInfo.InvariantCulture),x=>x.Value.GetProperty("times").EnumerateArray().Select(t=>t.GetInt32()).ToArray());
        Require(air.Keys.Order().SequenceEqual(states)&&air.Values.All(t=>t.Length>0&&t.All(n=>n>0)),"Unsupported crouch AIR duration.");
        var bodies=new Dictionary<int,Body>();
        foreach(var b in d.GetProperty("states").EnumerateArray())
        {
            int id=N(b,"state");var h=b.GetProperty("header");
            Require(states.Contains(id)&&S(h,"type")=="C"&&S(h,"movetype")=="A"&&S(h,"physics")=="N"&&S(h,"anim")==id.ToString(CultureInfo.InvariantCulture)&&S(h,"ctrl")=="0"&&S(h,"velset")=="0,0"&&S(h,"poweradd")=="0"&&S(h,"facep2")=="1","Unsupported crouch normal header.");
            var rows=b.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
            Require(rows.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,8))&&rows.Select(r=>S(r,"kind")).SequenceEqual(new[]{"playsnd","playsnd","hitdef","hitdef","varadd","varadd","statetypeset","changestate"}),"Unreviewed ordered crouch normal rows.");
            var defs=b.GetProperty("hitdefs").EnumerateArray().ToDictionary(x=>N(x,"site"),x=>x.GetProperty("payload").Clone());
            Require(defs.Keys.Order().SequenceEqual(new[]{2,3})&&defs[3].EnumerateObject().Count()==0,"Unreviewed crouch HitDef reset.");
            bodies.Add(id,new(rows,defs));
        }
        Require(bodies.Keys.Order().SequenceEqual(states),"Missing scoped crouch bodies.");return new(bodies,air,true);
    }
    public int AnimTime(int anim,int air){Require(_air.TryGetValue(anim,out var a)&&air>=0&&air<=a.Sum(),"Unlinked normal animation clock.");return air-a!.Sum();}
    public int ElemTime(int anim,int air,int elem){_=AnimTime(anim,air);var a=_air[anim];Require(elem>=1&&elem<=a.Length,"Unlinked normal animation element.");return air-a.Take(elem-1).Sum();}
    public SourceGroundNormalResult Run(SourceGroundNormalInput f)
    {
        Require(_bodies.TryGetValue(f.State,out var body)&&f.Time>=0&&f.Move is "A" or "I"&&f.Facing is -1 or 1&&f.RoundState==2&&f.PeerMove is "I" or "H"&&f.Seed>0&&f.Seed<int.MaxValue&&f.Bank.Vars.Length==60&&f.Bank.Floats.Length==40&&f.Bank.Floats.All(float.IsFinite)&&f.Contact>=0&&f.Hit>=0&&f.Reversed==0&&(_crouch?f.Guarded>=0&&(long)f.Contact==(long)f.Hit+f.Guarded:f.Guarded==0&&f.Contact==f.Hit),"Unproved normal body domain.");
        // Only the authored animation or its own declared ChangeAnim is permitted.
        Require(f.Anim==f.State||body!.Rows.Any(r=>S(r,"kind")=="changeanim"&&r.GetProperty("params").EnumerateArray().Any(p=>p[0].GetString()=="value"&&p[1].GetString()==f.Anim.ToString(CultureInfo.InvariantCulture))),"Foreign animation.");
        _=AnimTime(f.Anim,f.Air);
        var bank=new SourceOpeningBank((int[])f.Bank.Vars.Clone(),(float[])f.Bank.Floats.Clone());
        var once=f.Once.ToHashSet();Require(once.Count==f.Once.Length&&once.All(n=>n>=0&&n<body!.Rows.Length&&body.Rows[n].GetProperty("params").EnumerateArray().Any(p=>p[0].GetString()=="persistent"&&p[1].GetString()=="0")),"Foreign persistence cursor.");
        var fired=new List<int>();var sounds=new List<SourceOpeningNormalSound>();var hits=new List<SourceGroundNormalHit>();var draws=new List<SourceOpeningRootDraw>();int currentSite=-1;
        int state=f.State,anim=f.Anim,air=f.Air,seed=f.Seed,contact=f.Contact,hit=f.Hit,guard=f.Guarded,reverse=f.Reversed;
        string move=f.Move;float dx=0;bool returned=false;
        int Random(){int prior=seed,q=seed/127773;seed=checked((seed-q*127773)*16807-q*2836);if(seed<=0)seed+=int.MaxValue-(seed==0?1:0);int value=seed/(int.MaxValue/1000+1);draws.Add(new(currentSite,prior,seed,0,999,value));return value;}
        object Eval(JsonElement e,int depth=0){
            Require(depth<100,"Normal expression depth.");var k=S(e,"kind");var v=S(e,"value");var a=e.GetProperty("args");object A(int i)=>Eval(a[i],depth+1);
            if(k=="number")return v.Contains('.')?(object)float.Parse(v,CultureInfo.InvariantCulture):int.Parse(v,CultureInfo.InvariantCulture);
            if(k=="string")return v;
            if(k=="symbol")return v switch{"time"=>f.Time,"anim"=>anim,"animtime"=>AnimTime(anim,air),"random"=>Random(),"roundstate"=>f.RoundState,"p2movetype"=>f.PeerMove,"movecontact"=>contact,"movehit"=>hit,"moveguarded"=>guard,"movereversed"=>reverse,_=>throw new ArgumentException("Unlinked normal symbol "+v)};
            if(k=="legacy-animelem"){Require(v=="=","Unlinked element relation.");return B(ElemTime(anim,air,I(A(0)))==I(A(1)));}
            if(k=="unary"){var n=A(0);return v switch{"!"=>B(!T(n)),"-"=>n is float ff?(object)-ff:checked(-I(n)),_=>throw new ArgumentException("Unlinked unary operand.")};}
            if(k=="call"){
                if(v=="ifelse")return T(A(0))?A(1):A(2);
                var n=A(0);return v switch{"var" when I(n) is >=0 and <60=>(object)bank.Vars[I(n)],"fvar" when I(n) is >=0 and <40=>bank.Floats[I(n)],"floor"=>checked((int)MathF.Floor(F(n))),"animelemtime"=>ElemTime(anim,air,I(n)),_=>throw new ArgumentException("Unlinked call "+v)};
            }
            if(k=="assign"){Require(v==":="&&S(a[0],"kind")=="call"&&S(a[0],"value")=="var"&&S(a[0].GetProperty("args")[0],"value")=="28","Unlinked assignment.");return bank.Vars[28]=I(A(1));}
            if(k=="redirect"){Require(S(a[0],"value")=="helper"&&S(a[0].GetProperty("args")[0],"value")=="40000"&&S(a[1],"value")=="var"&&S(a[1].GetProperty("args")[0],"value")=="0","Unlinked helper read.");return f.Config0;}
            Require(k=="binary","Unlinked AST "+k);
            var l=A(0);if(v=="&&")return B(T(l)&&T(A(1)));if(v=="||")return B(T(l)||T(A(1)));var r=A(1);
            if(l is string||r is string){Require(l is string&&r is string&&v=="=","Unlinked string compare.");return B(StringComparer.OrdinalIgnoreCase.Equals(l,r));}
            if(v is "=" or "!=" or "<" or "<=" or ">" or ">="){int cmp=l is float||r is float?F(l).CompareTo(F(r)):I(l).CompareTo(I(r));return B(v switch{"="=>cmp==0,"!="=>cmp!=0,"<"=>cmp<0,"<="=>cmp<=0,">"=>cmp>0,_=>cmp>=0});}
            if(l is float||r is float){float x=F(l),y=F(r);Require(v!="/"||y!=0,"Division by zero.");return v switch{"+"=>x+y,"-"=>x-y,"*"=>x*y,"/"=>x/y,_=>throw new ArgumentException("Unlinked float operator.")};}
            int i=I(l),j=I(r);Require(v!="/"||j!=0,"Division by zero.");return v switch{"+"=>checked(i+j),"-"=>checked(i-j),"*"=>checked(i*j),"/"=>i/j,_=>throw new ArgumentException("Unlinked integer operator.")};
        }
        foreach(var row in body!.Rows){
            int site=currentSite=N(row,"site");var p=row.GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);
            if(once.Contains(site)||f.Hitpause&&p.GetValueOrDefault("ignorehitpause")!="1")continue;
            if(!row.GetProperty("all").EnumerateArray().All(e=>T(Eval(e)))||!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>T(Eval(e)))))continue;
            fired.Add(site);if(p.GetValueOrDefault("persistent")=="0")once.Add(site);
            var ops=row.GetProperty("operands");string kind=S(row,"kind");
            switch(kind){
                case "playsnd":var snd=p["value"][1..].Split(',');sounds.Add(new(site,int.Parse(snd[0]),int.Parse(snd[1])));break;
                case "varset":case "varadd":
                    var kv=ops.EnumerateObject().Single();var m=Regex.Match(kv.Name,@"^(f?)var\((\d+)\)$");Require(m.Success,"Invalid bank write key.");
                    int slot=int.Parse(m.Groups[2].Value);var val=Eval(kv.Value);
                    if(m.Groups[1].Value=="f"){Require(slot<40,"Invalid float slot.");bank.Floats[slot]=kind=="varadd"?bank.Floats[slot]+F(val):F(val);}
                    else{Require(slot<60,"Invalid var slot.");bank.Vars[slot]=kind=="varadd"?checked(bank.Vars[slot]+I(val)):I(val);}break;
                case "changeanim":anim=I(Eval(ops.GetProperty("value")));air=0;_=AnimTime(anim,air);break;
                case "posadd":dx+=f.Facing*F(Eval(ops.GetProperty("x")));break;
                case "movehitreset":contact=hit=guard=reverse=0;break;
                case "statetypeset":Require(p["movetype"]=="I","Unlinked move type.");move="I";break;
                case "changestate":state=I(Eval(ops.GetProperty("value")));Require(state==(_crouch?11:0)&&p["ctrl"]=="1","Unlinked return state.");returned=true;break;
                case "hitdef":
                    if(_crouch&&p["attr"]=="")
                    {
                        // Native empty-attr HitDef executes reset, attr, parse and final
                        // lanes. It explicitly clears the previous definition, not a hit
                        // with an omitted payload, and is never silently skipped.
                        Require(site==3&&p.Count==1,"Unproved empty crouch HitDef.");
                        hits.Add(new(site,new(0,23,0,0,0,0,0,[0,0],[0,0],1,0,0,[0,0,0],[0,0,0],0)));
                        break;
                    }
                    Require(_crouch?site==2&&p["attr"]=="C, NA"&&p["hitflag"] is "MA" or "MAF"&&p["guardflag"] is "M" or "L"&&p["ground.type"] is "High" or "Low" or "Trip":p["attr"]=="S, NA"&&p["hitflag"]=="MAF"&&p["guardflag"]=="M"&&p["ground.type"] is "High" or "Low","Unsupported HitDef.");
                    var payload=body.HitDefs[site];int[] Num(string name)=>payload.GetProperty(name).EnumerateArray().Select(e=>I(Eval(e))).ToArray();
                    float[] Vel(string name){var a=payload.GetProperty(name).EnumerateArray().Select(e=>F(Eval(e))).ToList();while(a.Count<3)a.Add(0);return a.ToArray();}
                    var d=Num("damage");var gp=Num("getpower");var pp=Num("givepower");
                    if(_crouch)Require(gp.Length==2&&gp[0]==gp[1]&&pp.Length==2&&pp[0]==pp[1],"Unproved distinct crouch guard power.");
                    int attr=_crouch?66:65,hitFlag=p["hitflag"]=="MA"?7:23,guardFlag=p["guardflag"]=="L"?2:3;
                    int groundType=p["ground.type"] switch{"High"=>1,"Low"=>2,"Trip"=>3,_=>throw new ArgumentException("Unlinked ground reaction.")};
                    hits.Add(new SourceGroundNormalHit(site,new(attr,hitFlag,guardFlag,d[0],d[1],gp[0],pp[0],Num("pausetime"),Num("guard.pausetime"),groundType,Num("ground.slidetime")[0],Num("ground.hittime")[0],Vel("ground.velocity"),Vel("air.velocity"),Num("id")[0])){Fall=_crouch&&payload.TryGetProperty("fall",out _)&&Num("fall")[0]!=0});break;
            }
            if(returned)break;
        }
        return new(state,anim,air,move,returned,seed,bank,contact,hit,guard,reverse,once.Order().ToArray(),fired.ToArray(),dx,sounds.ToArray(),hits.ToArray()){RngDraws=draws.ToArray()};
    }
}
