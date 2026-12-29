using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

/// <summary>Test-only observation adapter. SourceOrderedActorQueue never reads
/// these logs. Other-body requests, named CMD truths and current external
/// movement/clock are explicit boundary inputs; detector outputs are compared,
/// never supplied as commands/events. The queue owns the actor order and IDs.</summary>
static class NativeRootCheck
{
    public static SourceOpeningRootPositiveProgram Positive=null!;
    public static SourceOpeningRootNegativeThreeProgram NegativeThree=null!;
    public static SourceOpeningRootNegativeOneProgram NegativeOne=null!;
    public static SourceOpeningAuthoredStandingProgram Standing=null!;
    private static readonly string[] Names=["a","b","c","x","y","z","start","AI","/command"];
    private sealed record E(string Kind,string[] V)
    {
        public int N(int i)=>int.Parse(V[i],CultureInfo.InvariantCulture);
        public bool B(int i)=>V[i] switch{"true"=>true,"false"=>false,_=>throw new InvalidDataException("Boolean observation")};
    }
    private sealed class TickData{
        public List<E> Events {get;}=[];
        public Dictionary<(int,string),JsonElement> R {get;}=[];
        public Dictionary<(int,string),JsonElement> H {get;}=[];
        public Dictionary<(int,string),JsonElement> Win {get;}=[];
        public Dictionary<(int,string),JsonElement> M {get;}=[];
        public Dictionary<(int,string),JsonElement> Z {get;}=[];
        public Dictionary<(int,string),JsonElement> Clock {get;}=[];
        public List<(int Seat,int Actor,int Helper,int State)> Intro {get;}=[];
        public List<JsonElement> Stands {get;}=[];
        public List<(int Seat,int Actor,string Kind,float Value,float Extra)> StandEvents {get;}=[];
        public Dictionary<string,JsonElement> Round {get;}=[];
        public List<SourceOpeningRoundEvent> RoundEvents {get;}=[];
        public List<JsonElement> Neg1 {get;}=[];
        public List<(int Seat,int Actor,int Before,int After)> Neg1Draws {get;}=[];
        public List<(int Seat,int Actor,int Slot,int Value,int Type,int ScType)> Neg1Vars {get;}=[];
        public List<JsonElement> Neg3 {get;}=[];
        public List<(int Seat,int Actor,int Before,int After)> Neg3Draws {get;}=[];
        public List<(int Seat,int Actor,int Slot,int Value,int Type)> Neg3Vars {get;}=[];
        public List<(int Seat,int Actor,float Front,float Back)> Neg3Widths {get;}=[];
        public List<JsonElement> Pos {get;}=[];
        public List<JsonElement> HitDefs {get;}=[];
        public List<JsonElement> ContactPhases {get;}=[];
        public List<JsonElement> PaymentPhases {get;}=[];
        public List<int[]> Accepted {get;}=[];
        public List<(int Seat,int Actor,int Before,int After)> PosDraws {get;}=[];
        public List<(int Seat,int Actor,int State,string Kind,int Value,int Extra)> PosEvents {get;}=[];
        public List<(int Seat,int Actor,int Before,int After)> Draws {get;}=[];
        public Dictionary<string,JsonElement> Stages {get;}=new(StringComparer.Ordinal);
    }
    private static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
    private static int N(JsonElement j,string k)=>j.GetProperty(k).GetInt32();
    private static bool B(JsonElement j,string k)=>j.GetProperty(k).GetBoolean();
    private static JsonElement[] Arr(JsonElement j,string k)=>j.GetProperty(k).ValueKind==JsonValueKind.Null?[]:j.GetProperty(k).EnumerateArray().ToArray();
    private static float F(JsonElement j,string k)=>j.GetProperty(k).GetSingle();
    private static string S(JsonElement j,string k)=>j.GetProperty(k).GetString()!;
    private static int[] V(JsonElement j,string k)=>Arr(j,k).Select(x=>x.GetInt32()).ToArray();
    private static float[] FV(JsonElement j,string k)=>Arr(j,k).Select(x=>x.GetSingle()).ToArray();
    private static SourceOpeningBank Bank(JsonElement j)=>new(V(j,"root"),FV(j,"rootFloat"));
    private static bool EqBank(SourceOpeningBank a,JsonElement j)=>a.Vars.SequenceEqual(V(j,"root"))&&a.Floats.SequenceEqual(FV(j,"rootFloat"));
    private static SourceOpeningEffect[] Effects(JsonElement j)=>Arr(j,"effects").Select(x=>new SourceOpeningEffect(x[0].GetInt32(),x[1].GetInt32())).OrderBy(x=>x.Id).ThenBy(x=>x.Animation).ToArray();
    private static void Body(SourceOpeningActorBody a,JsonElement j,bool post,string where){
      Check(a.Id==N(j,"id")&&a.Seat==N(j,"seat")&&a.Source==N(j,"helper")&&(a.AuthoredState??a.Source)==N(j,"state")&&a.Time==N(j,"time")+(post?1:0)
        &&a.X==F(j,"x")&&a.Y==F(j,"y")&&a.Facing==N(j,"facing")&&a.Retired==B(j,"destroyed"),where+" header "+JsonSerializer.Serialize(a));
      var v=V(j,"local");var fv=FV(j,"float");Check(a.Vars.SequenceEqual(v)&&a.Floats.SequenceEqual(fv),where+" local "+string.Join(",",a.Vars.Select((x,i)=>(x,i)).Where(z=>z.x!=v[z.i]))+" float "+string.Join(",",a.Floats.Select((x,i)=>(x,i)).Where(z=>z.x!=fv[z.i])));
      Check(a.Effects.Select(x=>new SourceOpeningEffect(x.Id,x.Animation)).OrderBy(x=>x.Id).ThenBy(x=>x.Animation).SequenceEqual(Effects(j)),where+" effects "+JsonSerializer.Serialize(a.Effects)+" native "+JsonSerializer.Serialize(Effects(j)));
    }
    private static string[] Active(JsonElement j)=>Arr(j,"commands").Select(x=>Encoding.Latin1.GetString(Convert.FromHexString(x.GetString()!))).ToArray();
    private static string Snapshot(SourceOrderedOpeningInputSession q)=>JsonSerializer.Serialize(q.Capture());
    private static TickData[] Read(string path,bool mirror=false)
    {
        var ticks=Enumerable.Range(0,420).Select(_=>new TickData()).ToArray();
        foreach(string line in File.ReadLines(path)){
            if(line.StartsWith("Q160EXTRA ")){using var doc=JsonDocument.Parse(line[10..]);var j=doc.RootElement;ticks[N(j,"tick")].PaymentPhases.Add(j.Clone());}
            else if(line.StartsWith("Q159PHASE ")){using var doc=JsonDocument.Parse(line[10..]);var j=doc.RootElement;ticks[N(j,"tick")].ContactPhases.Add(j.Clone());}
            else if(line.StartsWith("Q159ACCEPT ")){var a=line.Split(' ').Skip(1).Select(int.Parse).ToArray();ticks[a[0]].Accepted.Add(a);}
            else if(line.StartsWith("Q158HITDEF ")){using var doc=JsonDocument.Parse(line[11..]);var j=doc.RootElement;ticks[N(j,"tick")].HitDefs.Add(j.Clone());}
            else if(line.StartsWith("Q156WIN ")){
                using var doc=JsonDocument.Parse(line[8..]);var j=doc.RootElement;ticks[N(j,"tick")].Win.Add((N(j,"id"),S(j,"stage")),j.Clone());
            }else if(line.StartsWith("Q153CLOCK ")){
                using var doc=JsonDocument.Parse(line[10..]);var j=doc.RootElement;ticks[N(j,"tick")].Clock.Add((N(j,"id"),S(j,"stage")),j.Clone());
            }else if(line.StartsWith("Q153INTRO ")){
                var a=line.Split(' ').Skip(1).Select(int.Parse).ToArray();ticks[a[0]].Intro.Add((a[1],a[2],a[3],a[4]));
            }else if(line.StartsWith("Q152STAND ")){
                using var doc=JsonDocument.Parse(line[10..]);var j=doc.RootElement;ticks[N(j,"tick")].Stands.Add(j.Clone());
            }else if(line.StartsWith("Q152EVENT ")){
                var a=line.Split(' ');ticks[int.Parse(a[1])].StandEvents.Add((int.Parse(a[2]),int.Parse(a[3]),a[4],float.Parse(a[5],CultureInfo.InvariantCulture),float.Parse(a[6],CultureInfo.InvariantCulture)));
            }else if(line.StartsWith("Q152ROUND ")){
                using var doc=JsonDocument.Parse(line[10..]);var j=doc.RootElement;ticks[N(j,"tick")].Round.Add(S(j,"stage"),j.Clone());
            }else if(line.StartsWith("Q152HOSTEVENT ")){
                var a=line.Split(' ');ticks[int.Parse(a[1])].RoundEvents.Add(new(a[2],int.Parse(a[3]),int.Parse(a[4])));
            }else if(line.StartsWith("Q151ROOT ")){
                using var doc=JsonDocument.Parse(line[9..]);var j=doc.RootElement;ticks[N(j,"tick")].Neg1.Add(j.Clone());
            }else if(line.StartsWith("Q151RAND ")){
                var a=line.Split(' ').Skip(1).Select(int.Parse).ToArray();ticks[a[0]].Neg1Draws.Add((a[1],a[2],a[3],a[4]));
            }else if(line.StartsWith("Q151VAR ")){
                var a=line.Split(' ').Skip(1).Select(int.Parse).ToArray();ticks[a[0]].Neg1Vars.Add((a[1],a[2],a[3],a[4],a[5],a[6]));
            }else if(line.StartsWith("Q150ROOT ")){
                using var doc=JsonDocument.Parse(line[9..]);var j=doc.RootElement;ticks[N(j,"tick")].Neg3.Add(j.Clone());
            }else if(line.StartsWith("Q150RAND ")){
                var a=line.Split(' ').Skip(1).Select(int.Parse).ToArray();ticks[a[0]].Neg3Draws.Add((a[1],a[2],a[3],a[4]));
            }else if(line.StartsWith("Q150VAR ")){
                var a=line.Split(' ').Skip(1).Select(int.Parse).ToArray();ticks[a[0]].Neg3Vars.Add((a[1],a[2],a[3],a[4],a[5]));
            }else if(line.StartsWith("Q150WIDTH ")){
                var a=line.Split(' ');ticks[int.Parse(a[1])].Neg3Widths.Add((int.Parse(a[2]),int.Parse(a[3]),float.Parse(a[4],CultureInfo.InvariantCulture),float.Parse(a[5],CultureInfo.InvariantCulture)));
            }else if(line.StartsWith("Q149POS ")){
                using var doc=JsonDocument.Parse(line[8..]);var v=doc.RootElement;ticks[N(v,"tick")].Pos.Add(v.Clone());
            }else if(line.StartsWith("Q149RAND ")){
                var a=line.Split(' ').Skip(1).Select(int.Parse).ToArray();ticks[a[0]].PosDraws.Add((a[1],a[2],a[3],a[4]));
            }else if(line.StartsWith("Q149EVENT ")){
                var a=line.Split(' ');ticks[int.Parse(a[1])].PosEvents.Add((int.Parse(a[2]),int.Parse(a[3]),int.Parse(a[4]),a[5],int.Parse(a[6]),int.Parse(a[7])));
            }else if(line.StartsWith("Q145ROOT ")||line.StartsWith("Q145BODY ")||line.StartsWith("Q146MODE ")||line.StartsWith("Q148ROOT ")){
                using var doc=JsonDocument.Parse(line[9..]);var v=doc.RootElement;
                var tick=ticks[N(v,"tick")];var key=(N(v,"id"),S(v,"stage"));
                if(line.StartsWith("Q145ROOT "))tick.R.Add(key,v.Clone());else if(line.StartsWith("Q146MODE "))tick.M.Add(key,v.Clone());else if(line.StartsWith("Q148ROOT "))tick.Z.Add(key,v.Clone());else tick.H.Add(key,v.Clone());
            }
            else if(line.StartsWith("Q148RAND ",StringComparison.Ordinal)){
                var p=line.Split(' ');var a=p.Skip(1).Select(x=>int.Parse(x,CultureInfo.InvariantCulture)).ToArray();
                Check(a.Length==5,"Incomplete native RNG observation");ticks[a[0]].Draws.Add((a[1],a[2],a[3],a[4]));
            }
            else if(line.StartsWith("Q143",StringComparison.Ordinal))
            {
                string[] p=line.Split(' ');int t=int.Parse(p[1],CultureInfo.InvariantCulture);
                ticks[t].Events.Add(new(p[0][4..],p[2..]));
            }
            else if(line.StartsWith("Q142 ",StringComparison.Ordinal))
            {
                using var doc=JsonDocument.Parse(line[5..]);var e=doc.RootElement;
                ticks[N(e,"tick")].Stages.Add(e.GetProperty("stage").GetString()!,e.Clone());
            }
        }
        if(mirror)ticks=ticks.TakeWhile(t=>t.Stages.Count>0).ToArray();
        Check(ticks.All(t=>t.Stages.Count==3&&t.Events.Count>0),"Incomplete native observation.");
        return ticks;
    }
    private static void CheckPersistent(TickData tick,int seat,SourceOrderedOpeningInputSession session,SourceOpeningPersistentFrameReceipt r,SourceOpeningRoundReceipt hostRound)
    {
        Check(r.Round.Intro==hostRound.Intro&&r.Round.Roots.SequenceEqual(hostRound.Roots)&&r.Round.Events.SequenceEqual(hostRound.Events),"Persistent computed round differs from independent native comparison.");
        var action=r.AfterAction.Single(x=>x.Seat==seat);var end=r.AfterAnimation.Single(x=>x.Seat==seat);
        Check(action.Seat==seat&&end.Seat==seat,"Owned clock seat.");
        void Compare(SourceOpeningOwnedCursor cursor,string stage){
            var j=tick.Clock[(cursor.Id,stage)];int t=N(j,"tick");
            Check(cursor.State==N(j,"state")&&cursor.Time==N(j,"time")&&cursor.Anim==N(j,"anim")&&cursor.Air==N(j,"air")&&cursor.AnimTime==N(j,"animTime")&&cursor.Ctrl==B(j,"ctrl"),$"persistent seat{seat} tick{t} {stage} cursor {cursor} native {j}");
            Check(!B(j,"pause")&&!B(j,"hitpause")&&!B(j,"freeze")&&N(j,"acttmp")==1,$"persistent seat{seat} tick{t} unknown native clock gate");
        }
        foreach(string stage in new[]{"action","finish","tickPre","airPre"})Compare(action,stage);
        foreach(string stage in new[]{"airPost","tickPost","tick"})Compare(end,stage);
        var bank=session.RootBank(seat);
        foreach(string stage in new[]{"finish","tick"}){
            var native=tick.Clock[(end.Id,stage)];
            Check(bank.Vars.SequenceEqual(V(native,"bank"))&&bank.Floats.SequenceEqual(FV(native,"floats")),$"persistent bank after ordered helpers {stage}");
        }
        var observed=tick.Intro.Where(x=>x.Seat==seat).ToArray();
        Check(observed.All(x=>x.Actor==end.Id&&x.Helper==0)&&(r.AfterAction.Length==1?observed.Length==(r.OwnedIntro?1:0):observed.Length<=1&&r.OwnedIntro==(tick.Intro.Count>0)),"Owned source Intro assertion versus actual native events.");
    }
    private static SourceOpeningStandingFacts StandFacts(JsonElement j)=>new(new(V(j,"bank"),FV(j,"floats")),N(j,"id"),N(j,"seat"),N(j,"owner"),N(j,"state"),N(j,"time"),N(j,"anim"),N(j.GetProperty("elem"),"1"),N(j,"animTime"),B(j,"ctrl"),B(j,"alive"),S(j,"type"),S(j,"move"),S(j,"physics"),N(j,"spr"),N(j,"seed"),N(j,"phase"),F(j,"x"),F(j,"y"),F(j,"vx"),F(j,"vy"),N(j,"facing"),N(j,"after"),N(j,"sysvar1"));
    private static void CheckStand(TickData tick,int seat,int id,SourceOpeningStandingReceipt r)
    {
        var post=tick.Stands.Single(x=>N(x,"id")==id&&S(x,"stage")=="post");
        string note=$"stand seat{seat} tick{N(post,"tick")}";
        Check(r.Bank.Vars.SequenceEqual(V(post,"bank"))&&r.Bank.Floats.SequenceEqual(FV(post,"floats"))&&r.State==N(post,"state")&&r.Time==N(post,"time")&&r.Anim==N(post,"anim")&&r.Air==N(post.GetProperty("elem"),"1")&&r.AnimTime==N(post,"animTime")&&r.Ctrl==B(post,"ctrl")&&r.Seed==N(post,"seed")&&r.X==F(post,"x")&&r.Y==F(post,"y")&&r.Vx==F(post,"vx")&&r.Vy==F(post,"vy")&&r.Facing==N(post,"facing")&&r.AfterImageTime==N(post,"after")&&r.SystemVar1==N(post,"sysvar1"),note+" actual full standing boundary");
        foreach(var e in post.GetProperty("elem").EnumerateObject())Check(Standing.ElemTime(r.Anim,r.Air,int.Parse(e.Name))==e.Value.GetInt32(),note+" actual authored AIR element clock");
        Check(r.Requests.Select(x=>(seat,id,x.Kind,x.Value,x.Extra)).SequenceEqual(tick.StandEvents.Where(x=>x.Seat==seat&&x.Actor==id)),note+" native authored controller events");
        var root=tick.R[(id,"positive")];Check(EqBank(r.Bank,root)&&N(root,"state")==0&&N(root,"time")==r.Time,note+" computed state0 bank installed");
    }
    private static SourceOpeningRoundFacts RoundFacts(JsonElement j)=>new(N(j,"intro"),N(j,"ctrlTime"),B(j,"flag"),B(j,"advance"),N(j,"round"),Arr(j,"roots").Select(x=>new SourceOpeningRoundActor(N(x,"id"),N(x,"seat"),N(x,"state"),N(x,"time"),N(x,"anim"),B(x,"ctrl"),B(x,"alive"),B(x,"actively"),B(x,"noReset"),F(x,"x"),F(x,"y"),F(x,"vx"),F(x,"vy"),N(x,"face"),F(x,"startX"),F(x,"startY"),N(x,"startFace"))).ToArray());
    private static SourceOpeningRoundReceipt CheckRound(TickData tick)
    {
        var before=RoundFacts(tick.Round["pre"]);var f=RoundFacts(tick.Round["act"]);var after=RoundFacts(tick.Round["post"]);
        Check(before.Intro==f.Intro&&before.CtrlTime==f.CtrlTime&&before.IntroAsserted==f.IntroAsserted&&before.Roots.SequenceEqual(f.Roots),"Round.act changed root/intro inputs outside admitted screen boundary.");
        var r=SourceOpeningRoundClock.Run(f);
        Check(r.Intro==after.Intro&&r.Roots.SequenceEqual(after.Roots)&&r.Events.SequenceEqual(tick.RoundEvents),"Actual host intro clock or root grants/reset differ.");
        foreach(var actor in r.Roots){
            var q=Arr(tick.Stages["pre"],"roots").Single(z=>N(z,"id")==actor.Id);
            Check(actor.State==N(q,"state")&&actor.Ctrl==B(q,"ctrl")&&BitConverter.SingleToUInt32Bits(actor.X)==q.GetProperty("x").GetUInt32()&&BitConverter.SingleToUInt32Bits(actor.Vx)==q.GetProperty("vx").GetUInt32()&&actor.Facing==N(q,"facing"),"Computed round result differs from actual root action input.");
        }
        return r;
    }
    public static void StandRoundOnly(string dir){
        int stands=0,direct=0,nested=0,events=0,anim0=0,anim1=0,rounds=0,reset=0,grant=0,holds=0;var cases=new List<object>();
        foreach(var path in Directory.GetFiles(dir,"*.log",SearchOption.AllDirectories).Order(StringComparer.Ordinal)){
            var parts=Path.GetFileNameWithoutExtension(path).Split('-');int seat=int.Parse(parts[1]),count=0,rd=0,nt=0;
            var def=File.ReadLines(path).Where(l=>l.StartsWith($"Q152DEF {seat} ")).ToArray();
            Check(def.Length==1&&def[0].StartsWith($"Q152DEF {seat} CNS ")&&def[0].EndsWith("/common_kof.cns"),"Native state0 source winner is not authored CNS.");
            var ticks=Read(path);int limit=parts[2]=="idle"?420:int.Parse(File.ReadLines(path).Single(x=>x.StartsWith("Q142READY ")).Split(' ')[1]);
            foreach(var tick in ticks.Take(limit)){
                var round=CheckRound(tick);rounds++;reset+=round.Events.Count(e=>e.Kind=="reset");grant+=round.Events.Count(e=>e.Kind=="ctrl");
                var act=RoundFacts(tick.Round["act"]);if(act.Intro>act.CtrlTime&&act.IntroAsserted&&round.Intro==act.Intro)holds++;
                var pre=tick.Stands.SingleOrDefault(x=>N(x,"seat")==seat&&S(x,"stage")=="pre");if(pre.ValueKind==JsonValueKind.Undefined)continue;
                var f=StandFacts(pre);var r=Standing.Run(f);CheckStand(tick,seat,f.Id,r);Check(JsonSerializer.Serialize(r)==JsonSerializer.Serialize(Standing.Run(f)),"Standing deterministic repeat");
                count++;stands++;events+=r.Requests.Length;
                if(tick.Pos.Any(x=>N(x,"id")==f.Id&&S(x,"stage")=="nested"&&N(x,"state")==0)){nested++;nt++;}
                else{direct++;rd++;}
                anim0+=r.Requests.Count(x=>x.Kind=="anim"&&x.Value==0);anim1+=r.Requests.Count(x=>x.Kind=="anim"&&x.Value==1);
            }
            cases.Add(new{name=Path.GetFileName(path),count,direct=rd,nested=nt,rounds=limit});Console.WriteLine($"standing {path} {count} direct {rd} nested {nt}");
        }
        Check(cases.Count==36&&nested==36&&reset==72&&grant==72&&rounds==7354&&anim1>0,"Missing actual authored standing/round grant coverage.");
        var control=Read(Path.Combine(dir,"1-0-idle.log")).SelectMany(t=>t.Stands).First(x=>N(x,"seat")==0&&S(x,"stage")=="pre");
        var sf=StandFacts(control);int refuses=0;
        void Reject(Action a){try{a();}catch(ArgumentException){refuses++;return;}throw new InvalidDataException("Unproved standing/round input accepted.");}
        foreach(var f in new[]{sf with {Alive=false},sf with {Owner=1},sf with {AnimTime=sf.AnimTime+1},sf with {Bank=sf.Bank with {Vars=sf.Bank.Vars.Select((v,i)=>i==59?1:v).ToArray()}}})Reject(()=>Standing.Run(f));
        var roundF=RoundFacts(Read(Path.Combine(dir,"1-0-idle.log"))[0].Round["act"]);
        var frozen=SourceOpeningRoundClock.Run(roundF with {Advance=false});Check(frozen.Intro==roundF.Intro&&frozen.Events.Length==0&&frozen.Roots.SequenceEqual(roundF.Roots),"Synthetic round freeze.");
        Reject(()=>SourceOpeningRoundClock.Run(roundF with {Intro=1}));Check(refuses==5,"Standing and round refusal controls.");
        Console.WriteLine("standing/round synthetic refusal controls 5 plus animation-freeze check");

        Console.WriteLine(JsonSerializer.Serialize(new{stands,direct,nested,events,anim0,anim1,rounds,reset,grant,holds,cases}));
    }
    private static SourceOpeningNegativeOneFacts Neg1Facts(JsonElement j)=>new(new(V(j,"vars"),FV(j,"floats")),N(j,"id"),N(j,"seat"),N(j,"rootOwner"),N(j,"state"),N(j,"prevState"),N(j,"time"),N(j,"anim"),N(j,"animTime"),
        j.GetProperty("elem").EnumerateObject().ToDictionary(x=>int.Parse(x.Name),x=>x.Value.GetInt32()),N(j,"phase"),N(j,"roundsExisted"),B(j,"alive"),B(j,"hitpause"),B(j,"ctrl"),S(j,"type"),S(j,"move"),N(j,"seed"),B(j,"single"),N(j,"numEnemy"),N(j,"numPartner"),N(j,"numProj"),N(j,"numTarget"),B(j,"inGuardDist"),N(j,"facing"),F(j,"y"),F(j,"vx"),F(j,"vy"),N(j,"power"),N(j,"powerMax"),N(j,"life"),N(j,"lifeMax"),N(j,"moveContact"),N(j,"moveHit"),N(j,"moveGuarded"),N(j,"moveReversed"),F(j,"p2BodyX"),F(j,"p2BodyY"),F(j,"p2DistX"),F(j,"p2DistY"),N(j,"backEdge"),N(j,"backBody"),N(j,"frontBody"),B(j,"hitShakeOver"),N(j,"hitTime"),V(j,"effects"),
        new(N(j,"peerState"),N(j,"peerTime"),S(j,"peerType"),S(j,"peerMove"),N(j,"peerLife"),N(j,"peerProj"),N(j,"peerV24"),F(j,"peerY"),F(j,"peerVY"),S(j,"peerAuthor"),V(j,"peerEffects")));
    private static SourceOpeningNegativeOneReceipt RunNeg1(TickData tick,int seat,int id,SourceOrderedOpeningInputSession owner)
    {
        var pre=tick.Neg1.Single(x=>N(x,"id")==id&&S(x,"stage")=="pre");var end=tick.Neg1.Single(x=>N(x,"id")==id&&S(x,"stage")=="post");
        string note=$"negative1 seat{seat} tick{N(pre,"tick")}";
        var f=Neg1Facts(pre);
        void Helpers(JsonElement j){
            var counts=j.GetProperty("counts").EnumerateObject().ToDictionary(x=>int.Parse(x.Name),x=>x.Value.GetInt32());
            var actual=owner.Queue.Actors.Where(x=>x.Seat==seat&&x.Slot>0&&!x.Marked).GroupBy(x=>x.Source).ToDictionary(g=>g.Key,g=>g.Count());
            Check(counts.Count==actual.Count&&counts.All(x=>actual.GetValueOrDefault(x.Key)==x.Value),note+" source-owned helper counts");
            var det=owner.Queue.Actors.Where(x=>x.Seat==seat&&x.Source==30000&&x.Slot>0&&!x.Marked).ToArray();var obs=V(j,"detector");
            Check(det.Length==counts.GetValueOrDefault(30000)&&(det.Length==0?obs.Length==0:obs.Length==60&&obs[59]==det[0].Var59),note+" detector bank");
            var cfg=owner.Queue.Actors.Where(x=>x.Seat==seat&&x.Source==40000&&x.Slot>0&&!x.Marked).ToArray();Check(cfg.Length==1&&owner.BodyState(cfg[0].Id).Vars.SequenceEqual(V(j,"config")),note+" Config bank");
        }
        Helpers(pre);
        Check(owner.NamedForCurrent(id).ToHashSet(StringComparer.Ordinal).SetEquals(Active(pre)),note+" actual physical input names");
        var r=owner.RunNegative1(id,NegativeOne,f);Helpers(end);
        Check(r.Visited==236&&r.Bank.Vars.SequenceEqual(V(end,"vars"))&&r.Bank.Floats.SequenceEqual(FV(end,"floats")),note+" source -1 bank");
        Check(r.State==N(end,"state")&&r.Time==N(end,"time")&&r.Anim==N(end,"anim")&&r.Ctrl==B(end,"ctrl")&&r.Seed==N(end,"seed"),note+" -1 state/clock seed");
        Check(r.Writes.Select(x=>(seat,id,x.Slot,x.Value,0,0)).SequenceEqual(tick.Neg1Vars.Where(x=>x.Seat==seat&&x.Actor==id)),note+" actual -1 controller writes "+string.Join(";",r.Writes.Select(x=>x.ToString())));
        Check(!tick.Neg1Draws.Any(x=>x.Seat==seat&&x.Actor==id),note+" unforeseen -1 RNG");
        var post=tick.Pos.Single(x=>N(x,"id")==id&&S(x,"stage")=="pre");
        Check(r.Bank.Vars.SequenceEqual(V(post,"vars"))&&r.Bank.Floats.SequenceEqual(FV(post,"floats"))&&r.Seed==N(post,"seed")&&r.State==N(post,"state")&&r.Time==N(post,"time")&&r.Anim==N(post,"anim")&&r.Ctrl==B(post,"ctrl"),note+" next actual positive boundary");
        return r;
    }
    private static SourceOpeningNegativeThreeFacts Neg3Facts(JsonElement j)=>new(new(V(j,"vars"),FV(j,"floats")),N(j,"id"),N(j,"seat"),N(j,"rootOwner"),N(j,"state"),N(j,"prevState"),N(j,"time"),N(j,"anim"),N(j,"phase"),B(j,"alive"),B(j,"hitpause"),B(j,"ctrl"),S(j,"type"),S(j,"move"),F(j,"y"),N(j,"seed"),N(j,"numEnemy"),N(j,"numTarget"),N(j,"target10"),B(j,"inGuardDist"),N(j,"peerBack"),N(j,"peerFront"),S(j,"peerAuthor"),N(j,"peerState"),N(j,"p2State"),FV(j,"width"),FV(j,"playerWidth"));
    private static SourceOpeningNegativeThreeReceipt RunNeg3(TickData tick,int seat,int id,Func<SourceOpeningNegativeThreeFacts,SourceOpeningNegativeThreeReceipt> execute)
    {
        var j=tick.Neg3.Single(x=>N(x,"id")==id&&S(x,"stage")=="pre");var end=tick.Neg3.Single(x=>N(x,"id")==id&&S(x,"stage")=="post");
        var f=Neg3Facts(j);if(f.PeerAuthor=="ikaruga")f=f with{PeerMarker78441=V(tick.Z[(id,"pre2")],"peerEffects").Count(x=>x==78441)};var r=execute(f);string note=$"negative3 seat{seat} tick{N(j,"tick")}";
        Check(r.Visited==15&&r.Bank.Vars.SequenceEqual(V(end,"vars"))&&r.Bank.Floats.SequenceEqual(FV(end,"floats")),note+" bank");
        Check(r.State==N(end,"state")&&r.Time==N(end,"time")&&r.Anim==N(end,"anim")&&r.Ctrl==B(end,"ctrl")&&r.Seed==N(end,"seed"),note+" state clock seed");
        Check(r.Width.SequenceEqual(FV(end,"width"))&&r.PlayerWidth.SequenceEqual(FV(end,"playerWidth")),note+" direct native width");
        Check(r.Requests.Where(x=>x.Kind=="varset").Select(x=>(seat,id,(int)x.Value,(int)x.Extra,0)).SequenceEqual(tick.Neg3Vars.Where(x=>x.Seat==seat&&x.Actor==id)),note+" actual source writes");
        Check(r.Requests.Where(x=>x.Kind=="width").Select(x=>(seat,id,x.Value,x.Extra)).SequenceEqual(tick.Neg3Widths.Where(x=>x.Seat==seat&&x.Actor==id)),note+" actual source Width request");
        Check(!tick.Neg3Draws.Any(x=>x.Seat==seat&&x.Actor==id),note+" unforeseen source RNG");
        Check(r.Bank.Vars.SequenceEqual(V(tick.R[(id,"pre2")],"root"))&&r.Bank.Floats.SequenceEqual(FV(tick.R[(id,"pre2")],"rootFloat"))&&r.Seed==N(tick.Z[(id,"pre2")],"seed"),note+" next -2 boundary");
        return r;
    }
    public static void NegativeThreeOnly(string dir){
        int passes=0,visits=0,width=0,writes=0;var cases=new List<object>();var edgeCases=new HashSet<(int,string)>();
        foreach(var path in Directory.GetFiles(dir,"*.log",SearchOption.AllDirectories).Order(StringComparer.Ordinal)){
            var parts=Path.GetFileNameWithoutExtension(path).Split('-');int seat=int.Parse(parts[1]),count=0,w=0;
            var ticks=Read(path);int limit=parts[2]=="idle"?420:int.Parse(File.ReadLines(path).Single(x=>x.StartsWith("Q142READY ")).Split(' ')[1]);
            foreach(var tick in ticks.Take(limit)){
                var pre=tick.Neg3.Single(x=>N(x,"seat")==seat&&S(x,"stage")=="pre");var f=Neg3Facts(pre);int id=f.Id;
                var r=RunNeg3(tick,seat,id,NegativeThree.Run);var again=NegativeThree.Run(f);
                Check(JsonSerializer.Serialize(r)==JsonSerializer.Serialize(again),"Negative3 deterministic repeat");
                passes++;count++;visits+=r.Visited;int a=r.Requests.Count(x=>x.Kind=="width");width+=a;w+=a;writes+=r.Requests.Count(x=>x.Kind=="varset");
                if(a>0&&parts[0] is "front" or "back")edgeCases.Add((seat,parts[0]));
            }
            cases.Add(new{area=Path.GetFileName(Path.GetDirectoryName(path)),name=Path.GetFileName(path),passes=count,width=w});
            Console.WriteLine($"negative3 {path} {count} {w}");
        }
        Check(cases.Count==36&&edgeCases.Count==4&&width>0,"Missing native left/right edge source coverage.");
        Console.WriteLine(JsonSerializer.Serialize(new{passes,visits,width,writes,edges=edgeCases.Count,cases}));
    }
    private static SourceOpeningPositiveFacts PosFacts(JsonElement j)=>new(new(V(j,"vars"),FV(j,"floats")),N(j,"state"),N(j,"time"),N(j,"anim"),N(j.GetProperty("elem"),"1"),N(j,"seed"),N(j,"life"),N(j,"lifeMax"),N(j,"power"),N(j,"phase"),N(j,"roundNo"),N(j,"roundsExisted"),B(j,"ctrl"),F(j,"vx"),F(j,"vy"),N(j,"count7600"),N(j,"count78000"),S(j,"peerName"),S(j,"peerAuthor"),N(j,"peer24"),S(j,"p4Name"),B(j,"single"),B(j,"noDamage"));
    private static SourceOpeningPositiveReceipt RunPositive(JsonElement pre,JsonElement[] observations,TickData tick,int seat,int id,Func<SourceOpeningPositiveFacts,SourceOpeningPositiveReceipt> execute)
    {
        var f=PosFacts(pre);var result=execute(f);
        string where=$"positive seat{seat} t{N(pre,"tick")} state{f.State}";
        var post=observations.Single(x=>S(x,"stage")=="post");
        var nested=observations.Where(x=>S(x,"stage")=="nested").ToArray();
        void SameBank(SourceOpeningBank bank,JsonElement j)=>Check(bank.Vars.SequenceEqual(V(j,"vars"))&&bank.Floats.SequenceEqual(FV(j,"floats")),where+" banks");
        void Same(SourceOpeningPositiveTransfer a,JsonElement j){
            Check(a.State==N(j,"state")&&a.Time==N(j,"time")&&a.Anim==N(j,"anim")&&a.Air==N(j.GetProperty("elem"),"1")&&a.Seed==N(j,"seed")&&a.Life==N(j,"life")&&a.Ctrl==B(j,"ctrl")&&a.Vx==F(j,"vx")&&a.Vy==F(j,"vy"),where+" state/clock/seed "+JsonSerializer.Serialize(a)+" native "+j);
            SameBank(a.Bank,j);
            foreach(var e in j.GetProperty("elem").EnumerateObject())Check(Positive.ElemTime(a.Anim,a.Air,int.Parse(e.Name))==e.Value.GetInt32(),where+" AIR element clock");
        }
        Check(nested.Length==result.Transfers.Length,where+" nested length");
        for(int i=0;i<nested.Length;i++)Same(result.Transfers[i],nested[i]);
        if(!result.PublicStateBoundary)Same(result.After,post);
        else {
            // Standing body is external, not a fake Ctrl grant. It is not allowed to
            // change source-owned banks within these confirmed quiet boundary passes.
            Check(N(post,"state")==0&&!B(post,"ctrl"),where+" unproved public state 0 transition");
            SameBank(result.After.Bank,post);
            Check(result.After.Seed==N(post,"seed")&&result.After.Life==N(post,"life"),where+" external standing bank boundary");
        }
        Check(result.Power==N(post,"power"),where+" power");
        Check(result.Draws.Select(x=>(seat,id,x.Before,x.After)).SequenceEqual(tick.PosDraws.Where(x=>x.Seat==seat&&x.Actor==id)),where+" actual RNG");
        var observed=tick.PosEvents.Where(x=>x.Seat==seat&&x.Actor==id).Select(x=>(x.State,x.Kind,x.Value,x.Extra));
        var computed=result.Requests.Where(x=>x.Kind is "assertspecial" or "playsnd" or "lifeset").Select(x=>(x.State,x.Kind switch{"assertspecial"=>x.Value==1?"intro":"nobar","playsnd"=>"sound",_=>"life"},x.Value,x.Extra));
        Check(computed.SequenceEqual(observed),where+" actual logical controller events "+string.Join(";",computed)+" vs "+string.Join(";",observed));
        return result;
    }
    public static void PositiveOnly(string dir){
        int passes=0,visits=0,draws=0,transfers=0,sounds=0;var states=new Dictionary<int,int>();var runs=new List<object>();
        foreach(var path in Directory.GetFiles(dir,"*.log",SearchOption.AllDirectories).Where(p=>Path.GetFileName(Path.GetDirectoryName(p))!="edges").Order(StringComparer.Ordinal)){
            int seat=int.Parse(Path.GetFileName(path).Split('-')[1]);int count=0;
            foreach(var tick in Read(path)){
                var pre=tick.Pos.Single(x=>N(x,"seat")==seat&&S(x,"stage")=="pre");int state=N(pre,"state");
                if(state is not (5900 or 190 or 191 or 192 or 193))continue;
                int id=N(pre,"id");var obs=tick.Pos.Where(x=>N(x,"id")==id).ToArray();var r=RunPositive(pre,obs,tick,seat,id,Positive.Run);
                var rr=Positive.Run(PosFacts(pre));Check(JsonSerializer.Serialize(r)==JsonSerializer.Serialize(rr),"deterministic positive replay");
                passes++;count++;visits+=r.Visited;draws+=r.Draws.Length;transfers+=r.Transfers.Length;sounds+=r.Requests.Count(x=>x.Kind=="playsnd");states[state]=states.GetValueOrDefault(state)+1;
            }
            runs.Add(new{path=Path.GetFileName(path),passes=count});Console.WriteLine($"positive {path} {count}");
        }
        Console.WriteLine(JsonSerializer.Serialize(new{passes,visits,draws,transfers,sounds,states,runs}));
        Check(states.Keys.Order().SequenceEqual(new[]{190,191,192,193,5900}),"Actual intro variant coverage missing.");
    }
    private static SourceOpeningNegativeFacts Facts(JsonElement j,JsonElement z)
    {
        var bank=Bank(j);
        var boundary=new SourceOpeningRootBoundary(N(j,"seat"),N(j,"phase"),N(j,"pal"),N(j,"roundsExisted"),B(j,"alive"),B(j,"hitpause"),F(j,"x"),F(j,"y"),N(j,"facing"),bank.Vars,bank.Floats,F(j,"leftEdge"));
        var peer=new SourceOpeningNegativePeer(N(z,"peerState"),N(z,"peerTime"),S(z,"peerType"),S(z,"peerMove"),N(z,"peerLife"),F(z,"peerX"),F(z,"peerY"),F(z,"peerVelY"),F(z,"peerYaccel"),
            F(z,"peerBackEdge"),F(z,"peerFrontEdge"),N(z,"peerHide"),N(z,"peerV24"),N(z,"peerV43"),F(z,"peerF21"),F(z,"peerF35"),V(z,"peerEffects"),B(z,"peerCtrl"),B(z,"peerHitShakeOver"),F(z,"peerHitYaccel"),N(z,"peerHitTime"),N(z,"peerSlideTime"),N(z,"peerHitDamage"),N(z,"peerHitShakeTime"),z.TryGetProperty("peerName",out var pn)?pn.GetString()!:"Zero",z.TryGetProperty("peerAuthor",out var pa)?pa.GetString()!:"TightRiam",z.TryGetProperty("peerVars",out _)?new(V(z,"peerVars"),FV(z,"peerFloats")):null);
        return new SourceOpeningNegativeFacts(boundary,N(z,"seed"),N(z,"power"),N(z,"life"),N(z,"lifeMax"),N(z,"state"),N(z,"time"),N(z,"anim"),N(z,"animTime"),
            z.GetProperty("elem").EnumerateObject().ToDictionary(x=>int.Parse(x.Name,CultureInfo.InvariantCulture),x=>x.Value.GetInt32()),N(z,"gameTime"),
            S(z,"rootType"),S(z,"rootMove"),B(z,"ctrl"),F(z,"vx"),F(z,"vy"),F(z,"bodyX"),F(z,"bodyY"),N(z,"attack"),FV(z,"attackMul"),
            N(z,"moveContact"),N(z,"moveHit"),N(z,"moveGuarded"),N(z,"moveReversed"),N(z,"numEnemy"),N(z,"numPartner"),N(z,"proj"),N(z,"target10"),N(z,"target20"),N(z,"target30"),V(z,"effects"),peer,N(z,"effectTotal"),N(z,"effectMax"),F(z,"customDefense"),B(z,"defenseDelay"),N(z,"hitAnimType"),N(z,"hitDamage"));
    }
    public static int Refusals(SourceOrderedDetectorProgram detector,SourceOrderedOpeningBodyProgram opening,SourceOpeningPhysicalCommandClock clock,SourceOpeningRootNegativeProgram program,string dir)
    {
        var t=Read(Path.Combine(dir,"1-0-idle.log"))[0];
        var roots=Arr(t.Stages["pre"],"roots").ToDictionary(x=>N(x,"seat"),x=>N(x,"id"));
        int id=roots[0];
        var f=Facts(t.R[(id,"pre2")],t.Z[(id,"pre2")]);
        var h=new SourceOrderedOpeningInputSession(opening,new SourceOrderedActorQueue(detector,56,roots,new[]{0}),clock);
        string state=JsonSerializer.Serialize(h.Capture());
        var levels=new Dictionary<int,SourceOpeningPhysicalSample>{{0,InputAdapter.Sample(0,1)}};
        int count=0;
        void Reject(Action action)
        {
            try{action();}catch(ArgumentException){count++;Check(JsonSerializer.Serialize(h.Capture())==state,"Root refusal changed checkpoint");return;}
            catch(InvalidOperationException){count++;Check(JsonSerializer.Serialize(h.Capture())==state,"Root failure changed checkpoint");return;}
            throw new InvalidDataException("Unproved root facts accepted");
        }
        void Invoke(SourceOpeningNegativeFacts facts,Action<SourceOrderedOpeningInputSession,SourceOpeningNegativeReceipt> then)
        {
            h.Execute(levels,(owner,a)=>{if(a.Id==id){var r=owner.RunNegative2(id,program,facts);then(owner,r);}});
        }
        Reject(()=>Invoke(f with {Seed=0},(_,_)=>{}));
        Reject(()=>Invoke(f with {State=200},(_,_)=>{}));
        Reject(()=>Invoke(f with {EffectMax=0},(_,_)=>{}));
        bool postWrite=false;
        Reject(()=>Invoke(f,(owner,r)=>{Check(owner.RootBank(0).Vars.SequenceEqual(r.Bank.Vars)&&r.Created.Length==3&&r.Draws==3,"source root execution");postWrite=true;throw new InvalidOperationException("abort after source root writes and allocations");}));
        Check(postWrite,"Failed to exercise actual root writes");
        bool denial=false;
        Reject(()=>Invoke(f with {EffectTotal=f.EffectMax},(_,r)=>{denial=r.Requests.Any(x=>x.Site==0&&x.Allocated==false)&&!r.Effects.Contains(78412);throw new InvalidOperationException("abort capacity control");}));
        Check(denial,"Marker allocation denial ignored capacity");
        Reject(()=>Invoke(f,(owner,_)=>owner.RunNegative2(id,program,f)));
        Check(count==6,"root refusal count");
        var positive=PosFacts(t.Pos.Single(x=>N(x,"id")==id&&S(x,"stage")=="pre"));
        foreach(var bad in new[]{positive with {PeerName="Geese"},positive with {PeerAuthor="unknown"},positive with {State=0},positive with {Anim=193},positive with {Air=-1},positive with {NoDamage=true},positive with {Ctrl=true},positive with {RoundsExisted=1}})
            Reject(()=>Positive.Run(bad));
        bool wrote=false;
        Reject(()=>Invoke(f,(owner,r)=>{
            var actual=owner.RunPositive(id,Positive,positive);
            Check(actual.Transfers.Length==1&&actual.After.State==190&&owner.RootBank(0).Vars.SequenceEqual(actual.After.Bank.Vars),"Positive actual computed bank did not install");
            wrote=true;throw new InvalidOperationException("abort after positive writes");
        }));
        Check(wrote,"Positive late rollback not exercised");
        Reject(()=>Invoke(f,(owner,_)=>{owner.RunPositive(id,Positive,positive);owner.RunPositive(id,Positive,positive);}));
        Check(count==16,"Negative and positive refusal count");
        var pre3=Neg3Facts(t.Neg3.Single(x=>N(x,"id")==id&&S(x,"stage")=="pre"));
        var authored=pre3.Bank.Vars.Select((v,i)=>i==55?2:v).ToArray();
        var control=pre3 with {Bank=pre3.Bank with {Vars=authored},Width=new[]{3f,7f}};
        var atNine=NegativeThree.Run(control with {PeerBack=9,PeerFront=100});
        var atTen=NegativeThree.Run(control with {PeerBack=10,PeerFront=100});
        var guarded=NegativeThree.Run(control with {InGuardDist=true,PeerBack=100,PeerFront=100});
        Check(atNine.Width.SequenceEqual(new[]{10f,0f})&&atNine.Bank.Vars[55]==0&&authored[55]==2,"Synthetic below threshold and variable reset");
        Check(atTen.Width.SequenceEqual(new[]{3f,7f})&&atTen.Bank.Vars[55]==0,"Synthetic exact width threshold");
        Check(guarded.Width.SequenceEqual(new[]{3f,7f})&&guarded.Bank.Vars[55]==2&&!guarded.Fired.Contains(5),"Synthetic guarded bank preservation");
        Console.WriteLine("negative3 independent synthetic threshold/reset/guard controls 3");

        foreach(var bad in new[]{pre3 with {NumTarget=1},pre3 with {Alive=false},pre3 with {Owner=1},pre3 with {PeerAuthor="ikaruga"},pre3 with {State=200},pre3 with {Bank=pre3.Bank with {Vars=pre3.Bank.Vars.Select((v,i)=>i==59?1:v).ToArray()}}})
            Reject(()=>NegativeThree.Run(bad));
        void Invoke3(Action<SourceOrderedOpeningInputSession> next)=>h.Execute(levels,(owner,a)=>{if(a.Id==id){owner.RunNegative3(id,NegativeThree,pre3);next(owner);}});
        Reject(()=>Invoke3(owner=>owner.RunNegative3(id,NegativeThree,pre3)));
        Reject(()=>Invoke3(owner=>owner.RunNegative2(id,program,f with {Seed=f.Seed+1})));
        bool linked=false;
        Reject(()=>Invoke3(owner=>{var r=owner.RunNegative2(id,program,f);Check(r.Draws==3&&r.Created.Length==3,"Negative3 to -2 actual source writes");linked=true;throw new InvalidOperationException("abort after source -3/-2");}));
        Check(linked&&count==25,"Root -3 refusal count");
        var pre1=Neg1Facts(t.Neg1.Single(x=>N(x,"id")==id&&S(x,"stage")=="pre"));
        void Invoke1(Action<SourceOrderedOpeningInputSession> next)=>Invoke3(owner=>{owner.RunNegative2(id,program,f);next(owner);});
        Reject(()=>Invoke1(owner=>owner.RunNegative1(id,NegativeOne,pre1 with {State=200})));
        Reject(()=>Invoke1(owner=>owner.RunNegative1(id,NegativeOne,pre1 with {NumTarget=1})));
        Reject(()=>Invoke1(owner=>owner.RunNegative1(id,NegativeOne,pre1 with {Bank=pre1.Bank with {Vars=pre1.Bank.Vars.Select((v,i)=>i==59?1:v).ToArray()}})));
        Reject(()=>Invoke1(owner=>{owner.RunNegative1(id,NegativeOne,pre1);owner.RunNegative1(id,NegativeOne,pre1);}));
        bool after1=false;
        Reject(()=>Invoke1(owner=>{var r=owner.RunNegative1(id,NegativeOne,pre1);Check(r.Visited==236&&r.Detector.Created!=null&&r.Writes.Length==2,"Actual -1 creation/write");after1=true;throw new InvalidOperationException("abort after -1 actual bank and detector birth");}));
        Check(after1&&count==30,"Root -1 refusal count");

        return count;
    }
    private static int[] Execute(SourceOrderedOpeningInputSession session,SourceOrderedOpeningBodyProgram opening,SourceOpeningRootNegativeProgram negativeProgram,TickData tick,int seat,int t,bool peerIntro=false,bool abortAfterStand=false,bool mirror=false)
    {
        var hostRound=CheckRound(tick);
        var q=session.Queue;var pre=tick.Stages["pre"];var finish=tick.Stages["finish"];var after=tick.Stages["tick"];
        var sorts=tick.Events.Where(e=>e.Kind=="SORT").ToArray();
        Check(q.Order.SequenceEqual(sorts.Select(e=>e.N(0)))&&q.Order.SequenceEqual(Arr(pre,"queue").Select(e=>N(e,"id"))),$"{t}: prior queue");
        foreach(var s in sorts)
        {
            var a=q.Actor(s.N(0));Check(a.Seat==s.N(1)&&a.Slot==s.N(2),$"{t}: prior actor");
            if(a.Source==30000)Check(a.Move==s.N(3)&&a.First==s.B(4)&&a.Last==s.B(5),$"{t}: detector sort input");
            else q.SetExternalSchedule(a.Id,s.N(3),s.B(4),s.B(5));
        }
        var blocks=new List<List<E>>();var prunes=new List<SourceOrderedPrune>();List<E>? block=null;
        foreach(var e in tick.Events){
            if(e.Kind=="SORT")continue;
            if(e.Kind=="RUN"){Check(block==null,"Nested run");block=[];blocks.Add(block);}
            if(e.Kind=="PRUNE")
            {
                Check(block==null,"Prune inside run");
                prunes.Add(new(e.N(0),e.N(1),e.N(2),e.N(3)));continue;
            }
            Check(block!=null,"Observation outside actor pass");
            block!.Add(e);
            if(e.Kind=="AFTER")block=null;
        }
        Check(block==null,"Unclosed action block");
        var runBy=blocks.ToDictionary(b=>b[0].N(0),b=>b[0]);
        var meta=Arr(finish,"queue").ToDictionary(x=>N(x,"id"));
        var helpers=Arr(finish,"helpers").Where(x=>N(x,"index")>=0).ToDictionary(x=>N(x,"id"));
        var roots=Arr(finish,"roots").ToDictionary(x=>N(x,"id"));
        int runs=0,body=0,negative=0,count=0,birth=0,mark=0,external=0,sourceBirth=0,sourceBody=0,sourceMark=0,visits=0,modes=0,modeRows=0,modeEffects=0,modeVisible=0,named=0,fresh=0,roots2=0,draws2=0,fired2=0,requests2=0;
        int root1Passes=0,root1Rows=0,root1Writes=0,root1Fired=0,standPasses=0,standEvents=0;
        var root=Arr(pre,"roots").Single(x=>N(x,"seat")==seat);
        var levels=new Dictionary<int,SourceOpeningPhysicalSample>{{seat,InputAdapter.Sample(pre.GetProperty("input")[0].GetInt32(),N(root,"facing"))}};
        if(mirror){int otherSeat=1-seat;var otherRoot=Arr(pre,"roots").Single(x=>N(x,"seat")==otherSeat);levels[otherSeat]=InputAdapter.Sample(pre.GetProperty("input")[1].GetInt32(),N(otherRoot,"facing"));}
        var persisted=session.ExecutePersistent(levels,new SourceOpeningPersistentRoundInput(RoundFacts(tick.Round["act"]),peerIntro),(owner,a)=>{
            var host=owner.Queue;int actorSeat=mirror?a.Seat:seat;
            var b=blocks[runs++];var first=b[0];
            Check(a.Id==first.N(0)&&a.Seat==first.N(1)&&a.Slot==first.N(2)&&a.Source==first.N(3)
                &&!first.B(6)&&!first.B(7)&&first.N(8)==3,$"{t}: dynamic action order or unproved paused/marked invocation");
            if(a.Source==30000)Check(a.Move==first.N(5),$"{t}: new detector entry move");
            else host.SetExternalSchedule(a.Id,first.N(5));
            Check(a.Key0==meta[a.Id].GetProperty("keyctrl")[0].GetBoolean(),$"{t}: keyctrl observation");
            void ExternalBirth(E e){
                int i=e.N(0);var next=runBy[i];int src=next.N(3);
                Check(src!=30000&&e.N(3)==a.Id,"External request may not allocate detector");
                var child=host.Spawn(a.Id,src,next.N(5),meta[i].GetProperty("keyctrl")[0].GetBoolean());
                Check(child!=null&&child.Id==i&&child.Seat==e.N(1)&&child.Slot==e.N(2)&&child.Parent==a.Id,$"{t}: native external identity/slot");
                external++;
            }
            int ni=b.FindIndex(e=>e.Kind=="NEG");
            Check(b.Count(e=>e.Kind=="NEG")== (a.Key0?1:0),$"{t}: negative eligibility");
            if(a.Seat==actorSeat&&a.Slot==0){
                var j=tick.R[(a.Id,"pre2")];var bank=Bank(j);
                var z=tick.Z[(a.Id,"pre2")];var endz=tick.Z[(a.Id,"post2")];var endj=tick.R[(a.Id,"post2")];
                string note=$"{t}: source root -2";
                Check(owner.NamedForCurrent(a.Id).ToHashSet(StringComparer.Ordinal).SetEquals(Active(z)),note+" physical root names");
                void Counts(JsonElement obs){
                    var counts=obs.GetProperty("counts").EnumerateObject().ToDictionary(x=>int.Parse(x.Name,CultureInfo.InvariantCulture),x=>x.Value.GetInt32());
                    var actual=host.Actors.Where(x=>x.Seat==actorSeat&&x.Slot>0&&!x.Marked).GroupBy(x=>x.Source).ToDictionary(g=>g.Key,g=>g.Count());
                    Check(counts.Count==actual.Count&&counts.All(x=>actual.GetValueOrDefault(x.Key)==x.Value),note+" source count readback");
                }
                Counts(z);
                var pre3=tick.Neg3.Single(x=>N(x,"id")==a.Id&&S(x,"stage")=="pre");
                Check(owner.NamedForCurrent(a.Id).ToHashSet(StringComparer.Ordinal).SetEquals(Active(pre3)),note+" physical pre -3 names");
                var computed=hostRound.Roots.Single(x=>x.Id==a.Id);
                Check(computed.Ctrl==B(pre3,"ctrl"),"Computed first control host boundary differs before source -3.");
                var neg3=RunNeg3(tick,actorSeat,a.Id,f=>owner.RunNegative3(a.Id,NegativeThree,f));
                var facts=Facts(j,z);
                // Computed result supplies the source input; pre2 native fact is a comparison only.
                Check(facts.Seed==neg3.Seed,note+" native -3/-2 seed boundary");
                facts=facts with {Boundary=facts.Boundary with {Vars=neg3.Bank.Vars,Floats=neg3.Bank.Floats},Seed=neg3.Seed};
                var result=owner.RunNegative2(a.Id,negativeProgram,facts);
                var expectedInts=V(endj,"root");var expectedFloats=FV(endj,"rootFloat");
                Check(EqBank(result.Bank,endj),note+" computed bank differs "+string.Join(",",result.Bank.Vars.Select((x,i)=>(x,i)).Where(x=>x.x!=expectedInts[x.i]).Select(x=>$"v{x.i}={x.x}/{expectedInts[x.i]}"))+
                    " "+string.Join(",",result.Bank.Floats.Select((x,i)=>(x,i)).Where(x=>x.x!=expectedFloats[x.i]).Select(x=>$"f{x.i}={x.x}/{expectedFloats[x.i]}")));
                Check(EqBank(owner.RootBank(actorSeat),endj),note+" applied bank differs");
                Check(result.Seed==N(endz,"seed"),note+$" RNG {result.Seed}/{N(endz,"seed")}, draws {result.Draws}");
                Check(result.RngDraws.Select(d=>(actorSeat,a.Id,d.Before,d.After)).SequenceEqual(tick.Draws.Where(d=>d.Seat==actorSeat&&d.Actor==a.Id)),note+" actual ordered RNG draws");
                Check(result.RngDraws.Select(d=>d.Site).SequenceEqual(new[]{56,141,142}),note+" source draw sites");
                Check(result.Power==N(endz,"power")&&result.Life==N(endz,"life")&&result.AttackMul.SequenceEqual(FV(endz,"attackMul"))&&result.CustomDefense==F(endz,"customDefense")&&result.DefenseDelay==B(endz,"defenseDelay")&&result.EffectTotal==N(endz,"effectTotal")&&result.Effects.Order().SequenceEqual(V(endz,"effects").Order()),note+" native power/life/attack/marker");
                Counts(endz);
                roots2++;draws2+=result.Draws;fired2+=result.Fired.Length;requests2+=result.Requests.Length;
                IReadOnlyList<SourceOrderedActor> emitted=result.Created;
                var expected=b.Skip(1).Take(ni-1).Where(x=>x.Kind=="ALLOC"&&new[]{40000,7600,99999,9900,7500,7510,7530,8100}.Contains(runBy[x.N(0)].N(3))).ToArray();
                Check(emitted.Count==expected.Length,$"{t}: source root births actual {string.Join(',',emitted.Select(x=>x.Source))} expected {string.Join(',',expected.Select(x=>runBy[x.N(0)].N(3)))}");
                for(int i=0;i<emitted.Count;i++){var d=emitted[i];var e=expected[i]; Check(d.Id==e.N(0)&&d.Seat==e.N(1)&&d.Slot==e.N(2)&&d.Parent==e.N(3)&&d.Source==runBy[d.Id].N(3),$"{t}: source root actor identity");sourceBirth++;}
            }
            if(ni>=0)foreach(var e in b.Skip(1).Take(ni-1)){
                if(e.Kind=="ALLOC"){
                    if(!(a.Slot==0&&a.Seat==actorSeat&&new[]{40000,7600,99999,9900,7500,7510,7530,8100}.Contains(runBy[e.N(0)].N(3))))ExternalBirth(e);
                }
                else Check(e.Kind=="COUNT"&&e.N(3)==-2,"Unproved pre-negative observation");
            }
            var pending=b.Skip(ni>=0?ni+1:1).Take(b.Count-(ni>=0?ni+1:1)-1).ToArray();
            var allocs=pending.Where(e=>e.Kind=="ALLOC").ToArray();
            var detAlloc=allocs.Where(e=>runBy[e.N(0)].N(3)==30000).ToArray();
            if(ni>=0){
                var e=b[ni];Check(e.N(0)==a.Id&&e.N(1)==a.Seat&&e.N(2)==a.Source&&e.N(3)==host.Actor(a.Id).Var59,$"{t}: native negative bank");
                if(a.Seat==actorSeat){
                    var ne=pending.Single(x=>x.Kind=="NEGEND");
                    Check(ne.N(0)==a.Id,"Foreign negative return");
                    int? early=null;
                    if(ne.B(2)){
                        Check(a.Slot==0&&e.N(4)==0&&ne.N(1)==200&&!e.B(5),$"{t}: unproved earlier transfer");
                        early=200;
                    }
                    SourceOrderedNegativeResult n;
                    if(a.Slot==0){Check(early==null,"Unproved root -1 active transfer");var n1=RunNeg1(tick,actorSeat,a.Id,owner);n=n1.Detector;root1Passes++;root1Rows+=n1.Visited;root1Writes+=n1.Writes.Length;root1Fired+=n1.Fired.Length;}
                    else n=host.Negative(a.Id,e.B(5),early);
                    negative++;
                    int[] expected=pending.Where(x=>x.Kind=="COUNT"&&x.N(3)==-1).Select(x=>x.N(4)).ToArray();
                    Check(n.Counts.SequenceEqual(expected),$"{t}: owner-wide count at source sites");
                    count+=expected.Length;
                    Check((n.Created!=null)==(detAlloc.Length>0),$"{t}: source-owned detector birth");
                    if(n.Created is {} d){
                        Check(detAlloc.Length==1&&d.Id==detAlloc[0].N(0)&&d.Seat==detAlloc[0].N(1)&&d.Slot==detAlloc[0].N(2)
                            &&d.Parent==detAlloc[0].N(3),$"{t}: detector physical slot or parent");birth++;
                    }
                }else Check(detAlloc.Length==0,"Foreign source allocated detector");
            }else Check(detAlloc.Length==0,"Keyctrl-disabled actor allocated detector");
            foreach(var e in allocs)
                if(runBy[e.N(0)].N(3)!=30000)ExternalBirth(e);
            if(a.Seat==actorSeat&&a.Slot==0){
                var positive=tick.Pos.Where(x=>N(x,"id")==a.Id).ToArray();var prePos=positive.Single(x=>S(x,"stage")=="pre");
                if(N(prePos,"state")!=0){
                    var standPre=tick.Stands.SingleOrDefault(x=>N(x,"id")==a.Id&&S(x,"stage")=="pre");
                    SourceOpeningStandingReceipt? stand=null;
                    var pos=RunPositive(prePos,positive,tick,actorSeat,a.Id,f=>{
                        if(standPre.ValueKind==JsonValueKind.Undefined)return owner.RunPositive(a.Id,Positive,f);
                        var r=owner.RunPositiveThenStanding(a.Id,Positive,f,Standing,StandFacts(standPre));stand=r.Standing;return r.Positive;
                    });
                    if(stand!=null){CheckStand(tick,actorSeat,a.Id,stand);standPasses++;standEvents+=stand.Requests.Length;if(abortAfterStand)throw new InvalidOperationException("abort after computed authored standing");}
                    Check(EqBank(pos.After.Bank,tick.R[(a.Id,"positive")]),$"{t}: computed positive bank installed");
                    Check(EqBank(owner.RootBank(actorSeat),tick.R[(a.Id,"positive")]),$"{t}: positive applied root bank");
                    if(mirror&&abortAfterStand)throw new InvalidOperationException("abort after mirror root result");
                }else {
                    var standPre=tick.Stands.Single(x=>N(x,"id")==a.Id&&S(x,"stage")=="pre");
                    var stand=owner.RunStanding(a.Id,Standing,StandFacts(standPre));CheckStand(tick,actorSeat,a.Id,stand);standPasses++;standEvents+=stand.Requests.Length;
                    Check(EqBank(owner.RootBank(actorSeat),tick.R[(a.Id,"positive")]),$"{t}: authored standing applied root bank");
                    if(abortAfterStand)throw new InvalidOperationException("abort after computed authored standing");
                }
            }
            var bodies=pending.Where(x=>x.Kind=="BODY").ToArray();var marks=pending.Where(x=>x.Kind=="MARK").ToArray();
            if(a.Source==30000)
            {
                Check(bodies.Length==1,"Missing detector positive body");
                var e=bodies[0];Check(e.N(0)==a.Id&&e.N(1)==a.Seat&&e.N(3)==host.Actor(a.Id).Var59&&e.V.Length==4+Names.Length,$"{t}: detector input observation");
                string[] names=Names.Where((x,i)=>e.B(4+i)).ToArray();
                var j=tick.H[(a.Id,"pre")];var active=Active(j).ToHashSet(StringComparer.Ordinal);
                Check(names.ToHashSet().SetEquals(Names.Where(active.Contains)),$"{t}: detector named observation drift");
                var physical=owner.NamedForCurrent(a.Id);
                Check(physical.ToHashSet(StringComparer.Ordinal).SetEquals(active),$"{t}: physical detector {a.Id} names vs native");
                named++;if(N(j,"time")==0&&physical.Count==0)fresh++;
                var result=owner.DetectorBody(a.Id,e.N(2));body++;
                Check(result.Visited.Count==7&&result.Requests.Select(r=>r.Site).SequenceEqual(
                    Enumerable.Range(0,7).Where(i=>result.Visited[i])), "Source controller visit ordering");
                Check(marks.Length==(result.DestroyRequested?1:0),$"{t}: actual detector mark");
                if(marks.Length==1){
                    var m=marks[0];Check(m.N(0)==a.Id&&m.N(1)==a.Seat&&m.N(2)==a.Slot&&m.N(3)==a.Source&&!m.B(4)&&host.Actor(a.Id).Marked,"Detector mark identity");mark++;
                }
            }
            else if(a.Seat==actorSeat&&opening.OwnsBody(a.Source)){
                Check(bodies.Length==0,"Unexpected detector body");
                var j=tick.H[(a.Id,"pre")];var endj=tick.H[(a.Id,"post")];string where=$"{t} {a.Source} {a.Id}";
                Body(owner.BodyState(a.Id),j,false,where+" pre");
                Check(EqBank(owner.RootBank(actorSeat),j),where+" before parent bank");
                Check(!B(j,"hitpause")&&N(j,"parent")==a.Parent,where+" parent and pause");
                var other=Arr(finish,"roots").Single(x=>N(x,"seat")!=actorSeat);
                var peerX=BitConverter.Int32BitsToSingle(unchecked((int)other.GetProperty("x").GetUInt32()));
                Check((peerX-F(j,"x"))*N(j,"facing")==F(j,"p2dist"),where+" peer position");
                var expected=Active(j);var actual=owner.NamedForCurrent(a.Id);
                Check(actual.ToHashSet(StringComparer.Ordinal).SetEquals(expected),where+" physical command truth");
                if(a.Key0){named++;if(N(j,"time")==0&&actual.Count==0)fresh++;}
                bool mode=SourceOrderedOpeningBodyProgram.IsMode(a.Source);
                void ModeEffects(SourceOpeningActorBody state,JsonElement observation){
                    var actual=Arr(observation,"scaled").Select(e=>(id:(int)e[0].GetSingle(),anim:(int)e[1].GetSingle(),x:e[2].GetSingle(),y:e[3].GetSingle())).OrderBy(e=>e.id).ToArray();
                    var model=state.Effects.Select(e=>(id:e.Id,anim:e.Animation,x:e.ScaleX!.Value,y:e.ScaleY!.Value)).OrderBy(e=>e.id).ToArray();
                    Check(actual.SequenceEqual(model),where+" HUD scale "+JsonSerializer.Serialize(model)+" native "+JsonSerializer.Serialize(actual));
                    modeEffects+=actual.Length;
                }
                int power=0;
                if(mode){var m=tick.M[(a.Id,"pre")];ModeEffects(owner.BodyState(a.Id),m);power=N(m,"power");}
                var result=owner.RunBody(a.Id,new SourceOpeningBodyFacts(N(j,"phase"),N(j,"pal"),N(j,"rootState"),S(j,"rootType"),S(j,"rootMove"),B(j,"rootAlive"),B(j,"rootHitOver"),N(j,"rootLife"),N(j,"rootLifeMax"),F(j,"rootX"),N(j,"peerState"),N(j,"peerTime"),S(j,"peerMove"),N(j,"peerLife"),peerX,Array.Empty<string>(),power));
                Body(result.After,endj,true,where+" post");Check(EqBank(result.RootAfter,endj),where+" after parent bank");
                sourceBody++;visits+=result.Visits;
                if(mode){ModeEffects(result.After,tick.M[(a.Id,"post")]);modes++;modeRows+=result.Visits;if(result.After.Effects.Length>0)modeVisible++;}
                Check(marks.Length==(result.DestroyRequested?1:0),where+" actual source body mark");
                if(marks.Length==1){sourceMark++;Check(marks[0].N(0)==a.Id&&host.Actor(a.Id).Marked,where+" source mark");}
            }
            else
            {
                Check(bodies.Length==0,"Foreign detector body");
                foreach(var m in marks){
                    Check(m.N(0)==a.Id&&m.N(1)==a.Seat&&m.N(2)==a.Slot&&m.N(3)==a.Source&&!m.B(4),"External mark identity");
                    host.Mark(a.Id);
                }
            }
            var end=b[^1];var now=host.Actor(a.Id);
            Check(end.Kind=="AFTER"&&end.N(0)==now.Id&&end.N(1)==now.Seat&&end.N(2)==now.Slot&&end.N(3)==now.Source
                &&end.N(4)==now.Var59&&end.B(5)==now.Marked,$"{t}: actor result bank/mark");
            // The other actors' positive MoveType comes from their own body
            // boundary; only the detector header is computed here.
            if(now.Source==30000)Check(now.Move==N(meta[a.Id],"moveType"),$"{t}: actual committed detector MoveType");
            else if(!now.Marked)host.SetExternalSchedule(a.Id,N(meta[a.Id],"moveType"));
        });
        CheckPersistent(tick,seat,session,persisted,hostRound);
        if(mirror){CheckPersistent(tick,1-seat,session,persisted,hostRound);Check(session.Capture().Persistent!.Seed==N(after,"rand"),"Shared seed after all native actors");Check(external==0,"Unowned external mirror birth");}
        var receipt=persisted.Queue;
        Check(runs==blocks.Count&&receipt.InvocationOrder.SequenceEqual(blocks.Select(b=>b[0].N(0))),$"{t}: full dynamic invocation order");
        Check(receipt.BeforePrune.Select(a=>a.Id).SequenceEqual(Arr(finish,"queue").Select(e=>N(e,"id"))),"Final action order");
        foreach(var a in receipt.BeforePrune){
            var b=meta[a.Id];
            Check(a.Seat==N(b,"seat")&&a.Source==N(b,"helperId")&&a.Marked==B(b,"destroyed")&&a.Key0==b.GetProperty("keyctrl")[0].GetBoolean(),"Finish queue metadata");
            if(a.Slot>0){var h=helpers[a.Id];Check(a.Slot==N(h,"index")&&a.Parent==N(h,"parent")&&a.Var59==N(h,"v59")&&a.Marked==B(h,"destroyed"),"Finish helper slot");}
            else Check(a.Var59==N(roots[a.Id],"v59"),"Finish root latch");
        }
        Check(receipt.Prunes.SequenceEqual(prunes),$"{t}: reverse physical prune");
        Check(q.Order.SequenceEqual(Arr(after,"queue").Select(e=>N(e,"id"))),"Pruned queue");
        foreach(var h in Arr(after,"helpers")){
            int id=N(h,"id");
            if(N(h,"index")<0)Check(!q.Order.Contains(id),"Released actor still occupied");
            else{var a=q.Actor(id);Check(a.Slot==N(h,"index")&&a.Parent==N(h,"parent")&&a.Source==N(h,"helperId")&&a.Var59==N(h,"v59"),"Post-prune state");}
        }
        return [runs,body,negative,count,birth,mark,external,prunes.Count,sourceBirth,sourceBody,sourceMark,visits,modes,modeRows,modeEffects,modeVisible,named,fresh,roots2,draws2,fired2,requests2,root1Passes,root1Rows,root1Writes,root1Fired,standPasses,standEvents];
    }
    public static void Graph(SourceOrderedDetectorProgram detector,SourceOrderedOpeningBodyProgram opening,SourceOpeningPhysicalCommandClock clock,SourceOpeningRootNegativeProgram negative,string dir,SourceOpeningWinObserverProgram? win=null,SourceOpeningWalkProgram? walk=null,SourceOpeningNormalProgram? normal=null,SourceOpeningContactProgram? contact=null)
    {
        if(win!=null)opening=opening.WithWinObserver(win);
        bool payment=Environment.GetEnvironmentVariable("Q160_PAYMENT")=="1";
        bool freeze=Environment.GetEnvironmentVariable("Q163_FREEZE")=="1";
        bool thaw=Environment.GetEnvironmentVariable("Q164_THAW")=="1";
        bool recovery=Environment.GetEnvironmentVariable("Q165_HOST")=="1";
        bool continuation=Environment.GetEnvironmentVariable("Q166_HOST")=="1";
        bool groundBody=Environment.GetEnvironmentVariable("Q169_GROUND_BODY") is not null;
        bool nearBody=Environment.GetEnvironmentVariable("Q170_NEAR") == "1";
        string? lowPath=Environment.GetEnvironmentVariable("Q171_LOW_RECEIVER");bool kickBody=lowPath!=null;bool farKick=Environment.GetEnvironmentVariable("Q172_FAR_KICK")=="1";string? hardPath=Environment.GetEnvironmentVariable("Q173_HARD_RECEIVER");bool heavy=hardPath!=null;bool nearHeavyKick=Environment.GetEnvironmentVariable("Q174_NEAR_HEAVY_KICK")=="1";bool farHeavyKick=Environment.GetEnvironmentVariable("Q175_FAR_HEAVY_KICK")=="1";bool nearHeavyPunchFirst=Environment.GetEnvironmentVariable("Q176_NEAR_HEAVY_PUNCH_FIRST")=="1";string? doublePunchPath=Environment.GetEnvironmentVariable("Q177_NEAR_HEAVY_PUNCH_GEOMETRY");bool nearHeavyPunchFull=doublePunchPath!=null;
        var recoveryProgram=recovery?SourceOpeningRecoveryProgram.Parse(File.ReadAllBytes(Environment.GetEnvironmentVariable("Q165_RECOVERY_PRODUCT")!),SourceOpeningRecoveryProgram.Fingerprint).WithEffects(File.ReadAllBytes(Environment.GetEnvironmentVariable("Q165_EFFECT_PRODUCT")!)):null;
        var recoveryForOld=recoveryProgram;
        if(kickBody)recoveryProgram=recoveryProgram!.WithLowReceiver(File.ReadAllBytes(lowPath!));
        if(heavy)recoveryProgram=recoveryProgram!.WithHardReceiver(File.ReadAllBytes(hardPath!));
        var openingForOld=opening;var normalForOld=normal;var contactForOld=contact;
        if(groundBody)normal=(normal??throw new InvalidOperationException("Missing native normal product.")).WithGroundBody(File.ReadAllBytes(Environment.GetEnvironmentVariable("Q169_GROUND_BODY")!),nearBody,kickBody,farKick,heavy,nearHeavyKick,farHeavyKick,nearHeavyPunchFirst,nearHeavyPunchFull);
        if(nearBody)contact=contact!.WithNearLight(File.ReadAllBytes(Environment.GetEnvironmentVariable("Q169_GROUND_BODY")!),kickBody,farKick,heavy,nearHeavyKick,farHeavyKick,nearHeavyPunchFirst);
        if(nearHeavyPunchFull)contact=contact!.WithSecondPunchGeometry(File.ReadAllBytes(doublePunchPath!));
        if(payment)opening=opening.WithPaymentReserve(File.ReadAllBytes(Environment.GetEnvironmentVariable("Q160_RESERVE_PRODUCT")!),freeze,thaw,recovery,continuation);
        var program=new SourceOpeningGraphHost(detector,opening,clock,negative,NegativeThree,NegativeOne,Positive,Standing,walk,normal,contact,payment,freeze,thaw,recoveryProgram,continuation);
        var stage=new NewKOF.BattleCore.Simulation.StageDefinition(-600,600,0,0);
        var sim=NewKOF.BattleCore.Simulation.BattleSimulation.ForSourceOpeningGraph(program,stage);
        var legacyBodySim=groundBody?NewKOF.BattleCore.Simulation.BattleSimulation.ForSourceOpeningGraph(new SourceOpeningGraphHost(detector,opening,clock,negative,NegativeThree,NegativeOne,Positive,Standing,walk,normalForOld,contactForOld,payment,freeze,thaw,recoveryForOld,continuation),stage):null;
        int bodyRefusals=0,bodyPassesObserved=0,bodyOnceWrites=0;
        if(groundBody){
            var bad=File.ReadAllBytes(Environment.GetEnvironmentVariable("Q169_GROUND_BODY")!);bad[0]^=1;
            try{normalForOld!.WithGroundBody(bad);throw new InvalidOperationException("Foreign body bytes accepted.");}catch(ArgumentException){bodyRefusals++;}
        }
        int frames=0,draws=0,refused=0,actors=0,bodyPasses=0,rootPasses=0,standPasses=0;
        var recoveryProduct=Environment.GetEnvironmentVariable("Q165_RECOVERY_PRODUCT");var recoveryRoutes=new List<object>();var receipts=new List<object>();int winPasses=0,hudPasses=0,grants=0,resets=0,walkPasses=0,walkEntries=0,walkReturns=0,normalPasses=0,normalEntries=0,normalReturns=0,normalHitDefs=0,normalGuard=0,normalSounds=0,normalDraws=0,contactEntries=0,contactRejects=0,nativeNextPayments=0;
        foreach(var path in Directory.GetFiles(dir,"*.log").Order()){
            var routeParts=Path.GetFileNameWithoutExtension(path).Split('-');bool narrowNearRoute=nearBody&&(routeParts[1]=="x"||routeParts[1]=="a"||routeParts[1]=="y"||routeParts[1]=="b");int seat=int.Parse(routeParts[narrowNearRoute?0:1]);
            int seed=int.Parse(File.ReadLines(path).Single(x=>x.StartsWith("Q154INITIAL ")).Split(' ')[1]);
            var ticks=Read(path,true);bool punchRoute=nearHeavyPunchFirst&&path.EndsWith("-y-near.log",StringComparison.Ordinal);bool punchFull=punchRoute&&nearHeavyPunchFull;bool punchPrefix=punchRoute&&!punchFull;
            var initial=ticks[0].R.Values.Where(x=>S(x,"stage")=="pre2").OrderBy(x=>N(x,"seat")).ToArray();
            var state=sim.CreateSourceOpeningGraphStart(seed,N(initial[0],"pal"),N(initial[1],"pal"));int n=0;
            var battle=new NewKOF.BattleCore.Simulation.BattleSession(state,simulation:sim);
            if(groundBody)Check(JsonSerializer.SerializeToElement(state.SourceOpeningGraph).TryGetProperty("GroundBodyProgram",out var marker)&&marker.GetString()==(nearHeavyPunchFull?SourceOpeningNormalProgram.NearHeavyPunchFullFingerprint:nearHeavyPunchFirst?SourceOpeningNormalProgram.NearHeavyPunchFirstFingerprint:farHeavyKick?SourceOpeningNormalProgram.FarHeavyKickFingerprint:nearHeavyKick?SourceOpeningNormalProgram.NearHeavyKickFingerprint:heavy?SourceOpeningNormalProgram.HeavyFingerprint:farKick?SourceOpeningNormalProgram.FarKickFingerprint:kickBody?SourceOpeningNormalProgram.KickLightFingerprint:nearBody?SourceOpeningNormalProgram.NearLightFingerprint:SourceGroundNormalBodyProgram.Fingerprint),"Q169 requires the linked actual general body host, not the legacy State 200 interpreter.");
            for(int t=0;t<(punchFull?374:punchPrefix?340:ticks.Length);t++){
                var tick=ticks[t];var pre=tick.Stages["pre"];var finish=tick.Stages["finish"];var end=tick.Stages["tick"];
                var inp=pre.GetProperty("input");var a=InputAdapter.Sample(inp[0].GetInt32(),seat==0?1:-1);var b=InputAdapter.Sample(inp[1].GetInt32(),seat==0?-1:1);
                var input=new NewKOF.BattleCore.Input.FrameInput(t,seat==0?a.Held:b.Held,seat==0?b.Held:a.Held);
                var bytes=NewKOF.BattleCore.State.BattleCheckpoint.Write(state);
                var restored=NewKOF.BattleCore.State.BattleCheckpoint.Read(bytes);
                Check(bytes.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(restored)),"Graph checkpoint canonical restore");
                if(groundBody){
                    var graph=state.SourceOpeningGraph!;
                    void RejectBody(SourceOpeningGraphState bad){
                        try{sim.Step(state with{SourceOpeningGraph=bad},input);throw new InvalidOperationException("Q169 accepted foreign body/persistence.");}
                        catch(ArgumentException){bodyRefusals++;Check(bytes.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Q169 rejection mutated source state");}
                    }
                    if(t==0){
                        if(nearBody){
                            if(nearHeavyPunchFull)RejectBody(graph with{GroundBodyProgram=SourceOpeningNormalProgram.NearHeavyPunchFirstFingerprint});
                            if(nearHeavyPunchFirst)RejectBody(graph with{GroundBodyProgram=SourceOpeningNormalProgram.FarHeavyKickFingerprint});
                            if(farHeavyKick)RejectBody(graph with{GroundBodyProgram=SourceOpeningNormalProgram.NearHeavyKickFingerprint});
                            if(nearHeavyKick)RejectBody(graph with{GroundBodyProgram=SourceOpeningNormalProgram.HeavyFingerprint});
                            if(heavy)RejectBody(graph with{GroundBodyProgram=SourceOpeningNormalProgram.FarKickFingerprint});
                            if(farKick)RejectBody(graph with{GroundBodyProgram=SourceOpeningNormalProgram.KickLightFingerprint});
                            if(kickBody)RejectBody(graph with{GroundBodyProgram=SourceOpeningNormalProgram.NearLightFingerprint});
                            RejectBody(graph with{GroundBodyProgram=SourceGroundNormalBodyProgram.Fingerprint});
                            try{_ = new SourceOpeningGraphHost(detector,opening,clock,negative,NegativeThree,NegativeOne,Positive,Standing,walk,normal,contactForOld,payment,freeze,thaw,recoveryProgram,continuation);throw new InvalidOperationException("Near body without near source collision accepted");}catch(ArgumentException){bodyRefusals++;}
                        }
                        RejectBody(graph with{GroundBodyProgram=null});
                        RejectBody(graph with{GroundBodyProgram="unlinked"});
                        RejectBody(graph with{Roots=graph.Roots.Select(v=>v with{Normal=v.Normal! with{BodyOnce=[5]}}).ToArray()});
                        RejectBody(graph with{Roots=graph.Roots.Select(v=>v with{Normal=v.Normal! with{BodyOnce=null}}).ToArray()});
                        RejectBody(graph with{GroundBodyProgram=null,Roots=graph.Roots.Select(v=>v with{Normal=v.Normal! with{BodyOnce=null}}).ToArray()});
                        try{legacyBodySim!.Step(state,input);throw new InvalidOperationException("Q166 accepted the new body lane");}catch(ArgumentException){bodyRefusals++;}
                        var wrongSchema=System.Text.Json.Nodes.JsonNode.Parse(bytes)!;
                        wrongSchema["RootSchema"]="Q164/C/SourceOpeningGraphThaw";
                        try{NewKOF.BattleCore.State.BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(wrongSchema));throw new InvalidOperationException("Old checkpoint schema accepted");}catch(ArgumentException){bodyRefusals++;}catch(JsonException){bodyRefusals++;}
                    }
                    if(graph.Contact is {Paid:true} c0&&graph.Roots[c0.AttackerSeat].Normal?.BodyOnce is {Length:1}){
                        RejectBody(graph with{Roots=graph.Roots.Select(v=>v.Seat==c0.AttackerSeat?v with{Normal=v.Normal! with{BodyOnce=[]}}:v).ToArray()});
                    }
                }
                if(win==null&&t==ticks.Length-1){
                    Check(tick.Events.Count(e=>e.Kind=="RUN"&&e.N(3)==8100)==2,"Expected actual dual 8100 invocation at excluded grant");
                    try{battle.StepExact(1,_=>input);}catch(ArgumentException e) when(e.Message.Contains("8100")){refused++;Check(battle.Scheduler.TotalSteps==t&&bytes.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(battle.CurrentState)),"Session advanced after refused control");}
                    foreach(var candidate in new[]{state,restored}){try{sim.Step(candidate,input);}catch(ArgumentException e) when(e.Message.Contains("8100")){refused++;Check(bytes.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(candidate)),"Control boundary mutated state");continue;}throw new Exception("Unlinked control boundary accepted");}
                    break;
                }
                if(t==0){
                    // Old host, untagged/missing source checkpoint, malformed seed, and mixed projection cannot consume this lane.
                    var graph=state.SourceOpeningGraph!;
                    void Reject(Action action){try{action();}catch(ArgumentException){refused++;return;}catch(JsonException){refused++;return;}catch(NotSupportedException){refused++;return;}throw new Exception("Graph refusal accepted");}
                    Reject(()=>new NewKOF.BattleCore.Simulation.BattleSimulation().Step(state,input));
                    Reject(()=>sim.Step(state with {SourceOpeningGraph=null},input));
                    Reject(()=>sim.Step(state with {SourceRandom=NewKOF.BattleCore.State.SourceRandomState.Begin(seed+1)},input));
                    Reject(()=>sim.Step(state,input with {Frame=1}));
                    battle.Scheduler.Pause();var buffer=new NewKOF.BattleCore.Input.InputBuffer();Reject(()=>battle.PrimeOpeningInputs(new[]{input},buffer));battle.Scheduler.Resume();Check(buffer.History.Count==0&&battle.Scheduler.TotalSteps==0,"Synthetic intro altered source input/step history");
                    var j=System.Text.Json.Nodes.JsonNode.Parse(bytes)!;j.AsObject().Remove("RootSchema");Reject(()=>NewKOF.BattleCore.State.BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(j)));
                    j=System.Text.Json.Nodes.JsonNode.Parse(bytes)!;j.AsObject().Remove("SourceOpeningGraph");Reject(()=>NewKOF.BattleCore.State.BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(j)));
                }
                if(win!=null&&t==308){
                    foreach(var bit in new[]{normal!=null?(nearHeavyKick?(NewKOF.BattleCore.Input.InputBits.HeavyKick|NewKOF.BattleCore.Input.InputBits.HeavyPunch):heavy?NewKOF.BattleCore.Input.InputBits.HeavyKick:NewKOF.BattleCore.Input.InputBits.HeavyPunch):NewKOF.BattleCore.Input.InputBits.LightPunch,walk==null?NewKOF.BattleCore.Input.InputBits.Right:NewKOF.BattleCore.Input.InputBits.Up}){
                        try{sim.Step(state,input with {Player1=bit});throw new Exception("Unproved active combat input accepted");}
                        catch(ArgumentException e) when(e.Message.Contains("Only quiet post-control")||e.Message.Contains("Only one grounded walking")||e.Message.Contains("Only one grounded normal")){refused++;Check(bytes.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Refused active input mutated graph.");}
                    }
                    if(farHeavyKick){
                        var outward=sim.Step(state,input with{Player1=NewKOF.BattleCore.Input.InputBits.Left}).State;
                        var stopped=sim.Step(outward,NewKOF.BattleCore.Input.FrameInput.Empty(outward.Frame)).State;var frozen=NewKOF.BattleCore.State.BattleCheckpoint.Write(stopped);
                        try{sim.Step(stopped,new NewKOF.BattleCore.Input.FrameInput(stopped.Frame,NewKOF.BattleCore.Input.InputBits.HeavyKick,NewKOF.BattleCore.Input.InputBits.None));throw new InvalidOperationException("Unproved far kick entry distance accepted");}
                        catch(ArgumentException ex) when(ex.Message.Contains("Unproved far heavy kick entry distance")){refused++;Check(frozen.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(stopped)),"Far-heavy distance refusal mutated state");}
                    }
                    try{sim.Step(state with {SourceOpeningGraph=state.SourceOpeningGraph! with {ControlFrame=307}},input);throw new Exception("Wrong grant clock accepted");}
                    catch(ArgumentException e) when(e.Message.Contains("win observer lifetime")){refused++;Check(bytes.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Refused grant tamper mutated graph.");}
                }
                if(normal!=null&&contact==null&&t==308){
                    var moved=sim.Step(state,input with{Player1=NewKOF.BattleCore.Input.InputBits.Right}).State;
                    var near=sim.Step(moved,NewKOF.BattleCore.Input.FrameInput.Empty(moved.Frame)).State;
                    var nearBytes=NewKOF.BattleCore.State.BattleCheckpoint.Write(near);
                    try{sim.Step(near,new NewKOF.BattleCore.Input.FrameInput(near.Frame,NewKOF.BattleCore.Input.InputBits.LightPunch,NewKOF.BattleCore.Input.InputBits.None));throw new Exception("Contact-capable distance was accepted by whiff host");}
                    catch(ArgumentException ex) when(ex.Message.Contains("whiff collision")){refused++;Check(nearBytes.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(near)),"Distance refusal mutated state");}
                }
                if(normal!=null&&contact==null&&t==319){
                    var graph=state.SourceOpeningGraph!;var rr=graph.Roots.Select(r=>r with{Normal=r.Normal! with{HitDef=null}}).ToArray();
                    try{sim.Step(state with{SourceOpeningGraph=graph with{Roots=rr}},input);throw new Exception("Missing live HitDef accepted");}
                    catch(ArgumentException ex) when(ex.Message.Contains("HitDef lifetime")){refused++;}
                    rr=graph.Roots.Select(r=>r with{Normal=r.Normal! with{GuardThreat=!r.Normal!.GuardThreat}}).ToArray();
                    try{sim.Step(state with{SourceOpeningGraph=graph with{Roots=rr}},input);throw new Exception("Wrong guard threat accepted");}
                    catch(ArgumentException ex) when(ex.Message.Contains("guard clock")){refused++;}
                    try{sim.Step(state,input with{Player1=NewKOF.BattleCore.Input.InputBits.LightPunch});throw new Exception("Repeated normal input accepted");}
                    catch(ArgumentException ex) when(ex.Message.Contains("one actual whiff")){refused++;}
                    Check(bytes.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Normal refusal mutated committed source state");
                }
                Check(state.SourceRandom!.Value.Seed==N(pre,"rand"),"Native graph shared pre seed");
                try{battle.StepExact(1,_=>input);}catch(Exception e){throw new Exception($"{path} tick {t} input {input}",e);}var step=battle.LastCommittedStep!;var repeated=sim.Step(restored,input);
                Check(battle.Scheduler.TotalSteps==t+1&&battle.CurrentState.Frame==t+1,"Actual battle session frame count");
                Check(bytes.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"BattleSimulation modified prior graph");
                var r=step.OpeningGraphSchedule!;var g=step.State.SourceOpeningGraph!;
                Check(step.AdvancedExactlyOneFrame&&NewKOF.BattleCore.State.BattleCheckpoint.Write(step.State).SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(repeated.State)),"Graph real battle rollback");
                Check(JsonSerializer.Serialize(r)==JsonSerializer.Serialize(repeated.OpeningGraphSchedule),"Graph deterministic event/schedule");
                var note=$"{Path.GetFileName(path)} tick{t}";
                Check(g.Random.Seed==N(end,"rand"),note+" final native random");
                var expectedRound=CheckRound(tick);grants+=r.Clock.Round.Events.Count(x=>x.Kind=="ctrl");resets+=r.Clock.Round.Events.Count(x=>x.Kind=="reset");Check(r.Clock.Round.Intro==expectedRound.Intro&&r.Clock.Round.Roots.SequenceEqual(expectedRound.Roots)&&r.Clock.Round.Events.SequenceEqual(expectedRound.Events),note+" native round");
                var runs=tick.Events.Where(e=>e.Kind=="RUN").Select(e=>e.N(0)).ToArray();
                Check(r.Clock.Queue.InvocationOrder.SequenceEqual(runs),note+" native actor order");
                Check(g.Session.Session.Queue.Order.SequenceEqual(Arr(end,"queue").Select(x=>N(x,"id"))),note+" native committed order");
                Check(r.Clock.Queue.Prunes.SequenceEqual(tick.Events.Where(e=>e.Kind=="PRUNE").Select(e=>new SourceOrderedPrune(e.N(0),e.N(1),e.N(2),e.N(3)))),note+" prunes");
                var meta=Arr(finish,"queue").ToDictionary(x=>N(x,"id"));
                var helpers=Arr(finish,"helpers").Where(x=>N(x,"index")>=0).ToDictionary(x=>N(x,"id"));
                foreach(var actor in r.Clock.Queue.BeforePrune){
                    var j=meta[actor.Id];Check(actor.Seat==N(j,"seat")&&actor.Source==N(j,"helperId")&&actor.Move==N(j,"moveType")&&actor.Marked==B(j,"destroyed")&&actor.Key0==j.GetProperty("keyctrl")[0].GetBoolean(),note+" actor metadata");
                    if(actor.Slot>0){var h=helpers[actor.Id];Check(actor.Slot==N(h,"index")&&actor.Parent==N(h,"parent")&&actor.Var59==N(h,"v59"),note+" helper identity");}
                }
                foreach(var pass in r.Roots){
                    int ss=pass.Seat,id=g.Session.Session.Queue.Roots[ss];var root=g.Roots[ss];
                    var z=tick.Z[(id,"post2")];var zpre=tick.Z[(id,"pre2")];
                    var beforeRoot=state.SourceOpeningGraph!.Roots[ss];var actualPre3=tick.Neg3.Single(x=>N(x,"id")==id&&S(x,"stage")=="pre");
                    var priorCursor=state.SourceOpeningGraph.Session.Persistent!.Roots.Single(x=>x.Seat==ss);
                    int prev=walk!=null&&priorCursor.State!=N(actualPre3,"state")?priorCursor.State:beforeRoot.PreviousState;
                    Check(prev==N(actualPre3,"prevState")&&beforeRoot.AttackMul.SequenceEqual(FV(zpre,"attackMul"))&&beforeRoot.Defense==F(zpre,"customDefense")&&beforeRoot.DefenseDelay==B(zpre,"defenseDelay")&&(pass.EffectsBefore??beforeRoot.Effects).SequenceEqual(V(zpre,"effects")),note+" persisted physical source preconditions");
                    Check(pass.Negative3.Bank.Vars.SequenceEqual(V(tick.Neg3.Single(x=>N(x,"id")==id&&S(x,"stage")=="post"),"vars")),note+" -3 bank");
                    Check(EqBank(pass.Negative2.Bank,tick.R[(id,"post2")]),note+" -2 bank");
                    Check(pass.Negative2.Seed==N(z,"seed")&&pass.Negative2.Life==N(z,"life")&&pass.Negative2.Power==N(z,"power")&&pass.Negative2.AttackMul.SequenceEqual(FV(z,"attackMul"))&&pass.Negative2.CustomDefense==F(z,"customDefense")&&pass.Negative2.DefenseDelay==B(z,"defenseDelay")&&pass.Negative2.Effects.SequenceEqual(V(z,"effects")),note+" -2 world output");
                    if(payment&&(t==319||freeze&&t>=320&&t<=(continuation?413:recovery?342:thaw?331:329))){Check(pass.Negative2.EffectTotal==N(z,"effectTotal"),note+" actual logical effect capacity");
                       var ic=g.Session.Inputs.Single(x=>x.ActorId==id);
                       Check(clock.Active(ic.State).Order().SequenceEqual(Active(tick.Neg1.Single(x=>N(x,"id")==id&&S(x,"stage")=="pre")).Order()),note+" actual root command truths during proved idle pause");}
                    Check(pass.Negative2.RngDraws.Select(d=>(ss,id,d.Before,d.After)).SequenceEqual(tick.Draws.Where(d=>d.Seat==ss&&d.Actor==id)),note+" -2 RNG");
                    var n1=tick.Neg1.Single(x=>N(x,"id")==id&&S(x,"stage")=="post");
                    if(normal!=null)Check(pass.Negative1.State==N(n1,"state")&&pass.Negative1.Time==N(n1,"time")&&pass.Negative1.Anim==N(n1,"anim")&&pass.Negative1.Ctrl==B(n1,"ctrl"),note+" actual post -1 selection");
                    Check(pass.Negative1.Bank.Vars.SequenceEqual(V(n1,"vars"))&&pass.Negative1.Bank.Floats.SequenceEqual(FV(n1,"floats"))&&pass.Negative1.Seed==N(n1,"seed"),note+" -1 bank & seed");
                    Check(pass.Negative1.Writes.Select(x=>(ss,id,x.Slot,x.Value,0,0)).SequenceEqual(tick.Neg1Vars.Where(x=>x.Seat==ss&&x.Actor==id)),note+" -1 writes");
                    if(pass.Walk is {} moved){
                        var wp=tick.Pos.Single(x=>N(x,"id")==id&&S(x,"stage")=="post");
                        Check(moved.Body.State==N(wp,"state")&&moved.Body.Time==N(wp,"time")&&moved.Body.Anim==N(wp,"anim")&&moved.Body.Air==N(wp.GetProperty("elem"),"1")&&moved.BodyVelocity==F(wp,"vx"),note+" actual authored walk body");
                        Check(EqBank(pass.Negative1.Bank,tick.R[(id,"positive")])&&pass.Negative1.Seed==N(wp,"seed"),note+" native walk root bank and RNG");
                        Check(moved.Fired.All(x=>x is 1 or 2 or 3 or 4),"Unproved walk row fired");walkPasses++;
                        if(priorCursor.State==0)walkEntries++;
                    }
                    if(walk!=null&&priorCursor.State==20&&pass.Standing is not null)walkReturns++;
                    if(pass.Normal is {} nr){
                        if(groundBody){
                            Check(nr.State.BodyOnce!=null,"Q169 source persistence missing from actual normal state");
                            bodyPassesObserved++;if(punchFull&&priorCursor.State==215&&nr.Fired.Contains(11)){bodyOnceWrites++;Check(nr.State.BodyOnce!.SequenceEqual(new[]{10,11}),"Second source paid write must be independent");}if(nr.Fired.Contains(priorCursor.State==215?10:priorCursor.State==240?9:priorCursor.State==210?6:5)){bodyOnceWrites++;Check(nr.State.BodyOnce!.SequenceEqual(new[]{priorCursor.State==215?10:priorCursor.State==240?9:priorCursor.State==210?6:5}),"Q169 paid write not persisted");}
                        }
                        if(farHeavyKick&&nr.Before.State==240){
                            float expected=nr.Before.Air==28?32*(ss==0?1:-1):0;Check(nr.PositionDelta==expected,note+" authentic far-heavy source position delta");
                        }
                        var preNormal=tick.Pos.Single(x=>N(x,"id")==id&&S(x,"stage")=="pre");var postNormal=tick.Pos.Single(x=>N(x,"id")==id&&S(x,"stage")=="post");
                        Check(nr.Before.State==N(preNormal,"state")&&nr.Before.Time==N(preNormal,"time")&&nr.Before.Anim==N(preNormal,"anim")&&nr.Before.AnimTime==N(preNormal,"animTime")&&nr.Before.Ctrl==B(preNormal,"ctrl"),note+" actual selected normal header");
                        Check(nr.Seed==N(postNormal,"seed")&&nr.Bank.Vars.SequenceEqual(V(postNormal,"vars"))&&nr.Bank.Floats.SequenceEqual(FV(postNormal,"floats")),note+" actual normal bank and RNG output");
                        var hd=tick.HitDefs.Where(x=>N(x,"id")==id).ToArray();Check(hd.Length==nr.HitDefs.Length,note+" actual HitDef requests");
                        for(int j=0;j<hd.Length;j++){var h=nr.HitDefs[j];var q=hd[j];Check(h.Attr==N(q,"attr")&&h.HitFlag==N(q,"hitflag")&&h.GuardFlag==N(q,"guardflag")&&h.Damage==N(q,"damage")&&h.GuardDamage==N(q,"guardDamage")&&h.GetPower==N(q,"getpower")&&h.GivePower==N(q,"givepower")&&h.Pause.SequenceEqual(V(q,"pause"))&&h.GuardPause.SequenceEqual(V(q,"guardPause"))&&h.GroundType==N(q,"type")&&h.Slide==N(q,"slide")&&h.HitTime==N(q,"hitTime")&&h.GroundVel.SequenceEqual(FV(q,"groundVel"))&&h.AirVel.SequenceEqual(FV(q,"airVel"))&&h.Id==N(q,"hitid")&&N(q,"v28")==1,note+" actual evaluated HitDef payload "+JsonSerializer.Serialize(h)+" "+q);normalHitDefs++;}
                        Check(nr.Draws.Select(x=>(ss,id,x.Before,x.After)).SequenceEqual(tick.PosDraws.Where(x=>x.Seat==ss&&x.Actor==id)),note+" actual positive RNG");
                        Check(nr.Sounds.Select(x=>(nr.Before.State,"sound",x.Group,x.Sample)).SequenceEqual(tick.PosEvents.Where(x=>x.Seat==ss&&x.Actor==id).Select(x=>(x.State,x.Kind,x.Value,x.Extra))),note+" actual logical sound requests");
                        normalPasses++;normalDraws+=nr.Draws.Length;normalSounds+=nr.Sounds.Length;if(priorCursor.State!=200&&(!nearBody||priorCursor.State!=205)&&(!kickBody||priorCursor.State!=235)&&(!farKick||priorCursor.State!=230)&&(!heavy||priorCursor.State!=210)&&(!nearHeavyKick||priorCursor.State!=245)&&(!farHeavyKick||priorCursor.State!=240)&&(!nearHeavyPunchFirst||priorCursor.State!=215))normalEntries++;if(nr.Returned)normalReturns++;
                    }
                    if(g.Contact is {Paid:true} pc&&pc.ReceiverSeat==ss&&(!recovery||(!nearBody&&(t<332||continuation&&t is >=362 and <375))||nearBody&&t-pc.Tick is >=1 and <=13)){var p0=tick.Pos.Single(x=>N(x,"id")==id&&S(x,"stage")=="post");Check(N(p0,"state")==5000&&N(p0,"anim")== ((pc.ReceiverGroundType==2?5010:5000)+pc.ReceiverAnimType)&&N(p0,"time")==priorCursor.Time&&pass.Negative1.Bank.Vars.SequenceEqual(V(p0,"vars"))&&pass.Negative1.Bank.Floats.SequenceEqual(FV(p0,"floats")),note+" source receiver body and unchanged bank");}
                    if(pass.Recovery is {} rr){
                        var p0=tick.Pos.Single(x=>N(x,"id")==id&&S(x,"stage")=="post");
                        Check(rr.Body.State==N(p0,"state")&&rr.Seed==N(p0,"seed"),note+" native recovery transfer and RNG");
                        Check(rr.Draws.Select(x=>(ss,id,x.Before,x.After)).SequenceEqual(tick.PosDraws.Where(x=>x.Seat==ss&&x.Actor==id)),note+" native recovery shared RNG");
                        if(!rr.Returned)Check(rr.Body.Time==N(p0,"time")&&rr.Body.Anim==N(p0,"anim")&&rr.Body.AnimTime==N(p0,"animTime")&&pass.Negative1.Bank.Vars.SequenceEqual(V(p0,"vars"))&&pass.Negative1.Bank.Floats.SequenceEqual(FV(p0,"floats")),note+" recovery body cursor and bank");
                    }
                    if(pass.Positive is {} pos){var obs=tick.Pos.Where(x=>N(x,"id")==id).ToArray();RunPositive(obs.Single(x=>S(x,"stage")=="pre"),obs,tick,ss,id,_=>pos);}
                    if(pass.Standing is {} stand){CheckStand(tick,ss,id,stand);var sp=tick.Stands.Single(x=>N(x,"id")==id&&S(x,"stage")=="pre");Check(beforeRoot.AfterImage==N(sp,"after"),note+" persistent afterimage clock");standPasses++;}
                    foreach(var stageName in new[]{"action","finish","tickPre","airPre","airPost","tickPost","tick"}){
                        if(g.Contact is {Paid:true} paidStage&&paidStage.AttackerSeat==ss&&state.SourceOpeningGraph!.Contact?.AttackerHitPause>0&&stageName is "airPre" or "airPost"){Check(!tick.Clock.ContainsKey((id,stageName)),note+" frozen attacker skips AIR");continue;}
                        var native=tick.Clock[(id,stageName)];var c=(g.Contact!=null&&stageName is "tickPost" or "tick"?g.Session.Persistent!.Roots:stageName is "action" or "finish" or "tickPre" or "airPre"?r.Clock.AfterAction:r.Clock.AfterAnimation).Single(x=>x.Seat==ss);
                        Check(c.State==N(native,"state")&&c.Time==N(native,"time")&&c.Anim==N(native,"anim")&&c.Air==N(native,"air")&&c.AnimTime==N(native,"animTime")&&c.Ctrl==B(native,"ctrl"),note+" native cursor "+stageName);
                        if(walk!=null){Check(root.Motion!.X==F(native,"x")&&root.Motion.Vx==F(native,"vx"),note+" native world motion "+stageName);}
                        if(normal!=null&&stageName=="tick"){var actor=g.Session.Session.Queue.Actors.Single(a=>a.Id==id);Check(S(native,"move")== (actor.Move==SourceOrderedActorQueue.Attack?"A":actor.Move==SourceOrderedActorQueue.Hurt?"H":"I")&&B(native,"inguard")==root.Normal!.GuardThreat&&N(native,"hdattr")== (root.Normal.HitDef?.Attr??0)&&N(native,"contact")== (g.Contact?.AttackerSeat==ss?g.Contact.MoveContact:0)&&N(native,"atktmp")== (actor.Move==SourceOrderedActorQueue.Attack||(g.Contact?.Paid==true||g.DoubleEpoch!=null)&&actor.Move==SourceOrderedActorQueue.Hurt?1:0),note+" actual committed normal/guard/contact");if(root.Normal!.GuardThreat)normalGuard++;}
                        if(stageName is "finish" or "tick"){var bank=g.Session.Session.Roots[ss];Check(bank.Vars.SequenceEqual(V(native,"bank"))&&bank.Floats.SequenceEqual(FV(native,"floats")),note+" final native bank");}
                    }
                    rootPasses++;
                }
                foreach(var body in r.Bodies){
                    Body(body.After,tick.H[(body.Id,"post")],true,note+" native helper");Check(EqBank(body.RootAfter,tick.H[(body.Id,"post")]),note+" native helper root bank");bodyPasses++;
                    if(body.Source==8100){
                        var nativePre=tick.Win[(body.Id,"pre")];var nativePost=tick.Win[(body.Id,"post")];var w=body.After.WinObserver!;
                        Check(body.Visits==3&&body.Fired.SequenceEqual(new[]{0,1})&&!body.DestroyRequested&&w.Animation==9999&&w.Air==1, note+" actual 8100 rows/AIR");
                        foreach(var z in new[]{nativePre,nativePost})Check(N(z,"anim")==w.Animation&&N(z,"animTime")== (body.Time==0?-1:0)&&!B(z,"ctrl")&&S(z,"type")=="A"&&S(z,"move")=="I"&&S(z,"physics")=="N"&&F(z,"vx")==0&&F(z,"vy")==0,note+" actual 8100 header");
                        Check(!B(nativePre,"noshadow")&&!B(nativePre,"invisible")&&N(nativePre,"bindTime")==0&&N(nativePre,"bindTo")==-1&&w.NoShadow==B(nativePost,"noshadow")&&w.Invisible==B(nativePost,"invisible")&&w.LastBindRoot==N(nativePost,"bindTo")&&w.LastBindTime==N(nativePost,"bindTime"),note+" native 8100 flags/bind");
                        if(walk!=null){
                            var old=state.SourceOpeningGraph!.Session.Session.Bodies.SingleOrDefault(x=>x.Id==body.Id);
                            if(old!=null)Check(old.X==F(nativePre,"x"),note+" persisted physical win bind position");
                            var committed=g.Session.Session.Bodies.Single(x=>x.Id==body.Id);Check(committed.X==g.Roots[committed.Seat].Motion!.X,note+" computed post-phase win bind");
                        }
                        var cmd=g.Session.Inputs.Single(x=>x.ActorId==body.Id);
                        Check(clock.Active(cmd.State).ToHashSet(StringComparer.Ordinal).SetEquals(Active(tick.H[(body.Id,"pre")]))&&cmd.State.Samples==body.Time,note+" native 8100 command clock");
                        winPasses++;
                    }
                    if(body.Source==7530){Check(body.Visits==30&&body.After.Effects.Length==0&&body.After.Vars[1]==0,note+" quiet source max HUD");hudPasses++;}
                }
                if(payment&&g.Contact is {} pay){
                    var aux=g.PaymentAux!;
                    var aa=tick.PaymentPhases.Single(x=>N(x,"seat")==pay.AttackerSeat&&S(x,"stage")=="postTick");
                    var dd=tick.PaymentPhases.Single(x=>N(x,"seat")==pay.ReceiverSeat&&S(x,"stage")=="postTick");
                    var sparks=Arr(aa,"effects").Where(x=>N(x,"id")==-1).ToArray();
                    if(g.DoubleEpoch is {} epochs){
                        int oldAge=t-epochs.FirstTerminal.Contact!.Tick;
                        var ages=new[]{oldAge<=SourceOpeningRecoveryProgram.SparkEndAge?oldAge:-1,aux.SparkTime}.Where(v=>v>=0).ToArray();
                        Check(sparks.Select(v=>N(v,"time")).SequenceEqual(ages)&&sparks.All(v=>N(v,"owner")==aux.SparkOwner&&N(v,"anim")==6001&&S(v,"ffx")=="s"),note+" native two independent spark lifetimes");
                    }else Check(aux.SparkTime<0?sparks.Length==0:sparks.Length==1&&aux.SparkOwner==N(sparks[0],"owner")&&aux.SparkAnimation==N(sparks[0],"anim")&&aux.SparkTime==N(sparks[0],"time")&&S(sparks[0],"ffx")=="s",note+" native spark");
                    if(g.RecoveryAux is {} rec){var dust=Arr(dd,"effects").Where(x=>N(x,"anim")==6051).ToArray();Check(rec.DustAge==null?dust.Length==0:dust.Length==1&&N(dust[0],"time")==rec.DustAge&&N(dust[0],"owner")==pay.ReceiverId,note+" native recovery dust");Check(Arr(dd,"masks")[0].EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(rec.ReceiverMask),note+" native receiver mask");}
                    Check(aux.PendingRed==N(dd,"pendingRed")&&aux.ReceiverRed==N(dd,"red")&&aux.Dizzy==N(dd,"dizzy")&&aux.Guard==N(dd,"guard")&&g.Roots[pay.AttackerSeat].AfterImage==N(aa,"after")&&g.Roots[pay.ReceiverSeat].AfterImage==N(dd,"after"),note+" native extra logical payment facts");
                    Check(Arr(aa,"masks")[0].EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{aux.AttackMaskTime,aux.AttackMaskFlag,aux.AttackMaskTime>0?1:0}),note+" native pause mask");
                }
                if(contact!=null){
                    Check((g.Contact is {Paid:false})==(tick.Accepted.Count==1),note+" native accepted hit boundary");
                    if(g.Contact is {Paid:false} h){
                        JsonElement Phase(TickData td,int ss,string ph)=>td.ContactPhases.Single(x=>N(x,"seat")==ss&&S(x,"stage")==ph);
                        float[][] Rects(JsonElement j,string k)=>Arr(j,k).Select(x=>x.EnumerateArray().Select(y=>y.GetSingle()).ToArray()).ToArray();
                        float[][] Box(SourceOpeningContactBox[] a)=>a.Select(b=>new[]{b.Left,b.Top,b.Right,b.Bottom}).ToArray();
                        bool RectEq(float[][] a,float[][] b)=>a.Length==b.Length&&a.Zip(b).All(x=>x.First.SequenceEqual(x.Second));
                        var aa=Phase(tick,h.AttackerSeat,"preCollision");var dd=Phase(tick,h.ReceiverSeat,"preCollision");var ac=Phase(tick,h.AttackerSeat,"postCollision");var dc=Phase(tick,h.ReceiverSeat,"postCollision");var at=Phase(tick,h.AttackerSeat,"postTick");var dt=Phase(tick,h.ReceiverSeat,"postTick");
                        Check(tick.Accepted[0].SequenceEqual(new[]{t,h.AttackerSeat,h.AttackerId,h.ReceiverId,1,h.HitDef.Damage}),note+" accepted native HitDef identity");
                        Check(h.Geometry.AttackAnim==N(aa,"anim")&&h.Geometry.AttackAir==N(aa,"air")&&h.Geometry.AttackFrame==N(aa,"draw")&&h.Geometry.ReceiverAnim==N(dd,"anim")&&h.Geometry.ReceiverAir==N(dd,"air")&&h.Geometry.ReceiverFrame==N(dd,"draw")&&RectEq(Box(h.Geometry.AttackLocal),Rects(aa,"clsn1"))&&RectEq(Box(h.Geometry.ReceiverLocal),Rects(dd,"clsn2"))&&F(aa,"local")==1&&F(dd,"local")==1&&F(aa,"animlocal")==1&&F(dd,"animlocal")==1&&F(aa,"offsetX")==0&&F(dd,"offsetX")==0&&F(aa,"offsetY")==0&&F(dd,"offsetY")==0,note+" actual source collision boxes and clock");
                        Check(h.AttackMultiplier==FV(aa,"attackMul")[0]*N(aa,"attack")/100&&h.FinalDefense==F(dd,"defense")&&h.PendingDamage==N(dc,"damage")&&h.PendingDamage==N(dc,"hitdamage")&&h.PendingAttackerPower==N(ac,"mhPower")&&h.PendingReceiverPower==N(dc,"pendingPower")&&h.HitPauseBeforeTick==N(ac,"hitPause")&&h.ReceiverHitShake==N(dc,"shake")&&h.ReceiverHitTime==N(dc,"hittime")&&h.ReceiverSlide==N(dc,"slide")&&h.ReceiverHitVelX==F(dc,"hitXVel")&&h.ReceiverHitVelY==F(dc,"hitYVel")&&h.ReceiverGroundType==N(dc,"hitType")&&h.ReceiverAnimType==N(dc,"hitAnim")&&h.HitId==N(dc,"hitid")&&h.HitDef.Attr==N(dc,"hitAttr")&&h.AttackerId==N(dc,"p1id")&&h.AttackerSeat==N(dc,"p1no")&&!B(dc,"guarded")&&!B(dc,"fall"),note+" native collision staged damage/power/hit reaction computed="+JsonSerializer.Serialize(h)+" nativeAtt="+ac+" nativeDef="+dc+" preAttack="+aa+" preDef="+dd);
                        Check(h.Targets.SequenceEqual(V(ac,"targets"))&&h.HitDefTargets.SequenceEqual(V(ac,"hitBuffer"))&&h.Targets.SequenceEqual(V(at,"targets"))&&h.HitDefTargets.SequenceEqual(V(at,"hitTargets"))&&h.TargetedBy.Length==1&&h.TargetedBy[0].SequenceEqual(dt.GetProperty("targetedBy")[0].EnumerateArray().Select(x=>x.GetInt32())),note+" actual target identity");
                        Check(h.AttackerHitPause==N(at,"hitPause")&&h.ReceiverHitPause==N(dt,"hitPause")&&h.ReceiverHitShake==N(dt,"shake")&&h.ReceiverHitTime==N(dt,"hittime")&&h.ReceiverSlide==N(dt,"slide")&&h.HitCount==N(at,"hitcount")&&h.MoveContact==N(at,"contact")&&h.ReceiverState==N(dt,"state")&&h.GetHitPending==B(dt,"gethit")&&N(dt,"damage")==h.PendingDamage&&N(at,"mhPower")==h.PendingAttackerPower&&N(dt,"pendingPower")==h.PendingReceiverPower&&N(at,"life")==g.Roots[h.AttackerSeat].Life&&N(dt,"life")==g.Roots[h.ReceiverSeat].Life&&N(at,"power")==g.Roots[h.AttackerSeat].Power&&N(dt,"power")==g.Roots[h.ReceiverSeat].Power,note+" actual pending-contact checkpoint, no early payment");
                        var na=Phase(ticks[t+1],h.AttackerSeat,"postUpdate");var nd=Phase(ticks[t+1],h.ReceiverSeat,"postUpdate");Check((continuation&&t>342||N(na,"power")==h.PendingAttackerPower&&N(nd,"power")==h.PendingReceiverPower)&&N(nd,"life")==N(dt,"life")-h.PendingDamage&&N(nd,"damage")==0&&N(na,"mhPower")==0&&N(nd,"pendingPower")==0,note+" native-only next update payment evidence");nativeNextPayments++;
                        contactEntries++;
                    }
                    else if(g.Contact is {Paid:true} paid){
                        var a0=tick.ContactPhases.Single(x=>N(x,"seat")==paid.AttackerSeat&&S(x,"stage")=="postTick");
                        var d0=tick.ContactPhases.Single(x=>N(x,"seat")==paid.ReceiverSeat&&S(x,"stage")=="postTick");
                        Check(g.Roots[paid.AttackerSeat].Power==N(a0,"power")&&g.Roots[paid.ReceiverSeat].Power==N(d0,"power")&&g.Roots[paid.ReceiverSeat].Life==N(d0,"life")&&paid.AttackerHitPause==N(a0,"hitPause")&&paid.ReceiverHitShake==N(d0,"shake")&&paid.ReceiverHitTime==N(d0,"hittime")&&paid.ReceiverSlide==N(d0,"slide")&&!B(d0,"gethit")&&!paid.GetHitPending&&N(d0,"damage")==0&&N(a0,"mhPower")==0&&N(d0,"pendingPower")==0,note+" native paid ledger and clocks");
                        if(thaw&&(nearBody?t>=paid.Tick+12:t>=330)){
                            Check(paid.MoveContact==N(a0,"contact")&&paid.HitCount==N(a0,"hitcount")&&paid.Targets.SequenceEqual(V(a0,"targets"))&&paid.HitDefTargets.SequenceEqual(V(a0,"hitTargets"))&&paid.TargetedBy.Select(x=>string.Join(",",x)).SequenceEqual(Arr(d0,"targetedBy").Select(x=>string.Join(",",x.EnumerateArray().Select(y=>y.GetInt32()))))&&N(d0,"hitid")== (recovery&&(nearBody?t>=paid.Tick+paid.HitDef.Pause[1]+paid.HitDef.HitTime+2:t==342||continuation&&t==385)?0:paid.HitId)&&!B(d0,"guarded")&&!B(d0,"fall"),note+" native thaw contact counter and retained target proof");
                        }

                    }
                }
                frames++;n++;actors+=runs.Length;draws+=(int)(g.Random.Draws-state.SourceRandom!.Value.Draws);
                state=step.State;
                if(payment&&g.Contact is {Paid:false}){
                    if(g.DoubleEpoch is {} epochs){
                        var safe=NewKOF.BattleCore.State.BattleCheckpoint.Write(state);
                        var h=g.Contact!;
                        foreach(var bad in new[]{g with{Contact=h with{HitCount=1}},g with{Contact=h with{Targets=[h.ReceiverId,h.ReceiverId]}},g with{Contact=h with{Geometry=h.Geometry with{ReceiverFrame=1}}},g with{DoubleEpoch=epochs with{SecondAnchor=g}},g with{DoubleEpoch=epochs with{FirstTerminal=epochs.FirstTerminal with{Contact=epochs.FirstTerminal.Contact! with{PendingDamage=epochs.FirstTerminal.Contact.PendingDamage+1}}}}}){
                            try{NewKOF.BattleCore.State.BattleCheckpoint.Write(state with{SourceOpeningGraph=bad});throw new Exception("Forged second pending epoch accepted");}
                            catch(ArgumentException){refused++;contactRejects++;Check(safe.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Forged pending epoch mutation");}
                        }
                    }
                    var old=state.SourceOpeningGraph;var oldSim=NewKOF.BattleCore.Simulation.BattleSimulation.ForSourceOpeningGraph(new SourceOpeningGraphHost(detector,freeze?openingForOld:opening,clock,negative,NegativeThree,NegativeOne,Positive,Standing,walk,normalForOld,contactForOld),stage);
                    try{oldSim.Step(state,NewKOF.BattleCore.Input.FrameInput.Empty(state.Frame));throw new Exception("Old lane accepted new payment marker");}catch(ArgumentException){refused++;contactRejects++;}
                    continue;
                }
                if(freeze&&g.Contact is {Paid:true} frozenHit){
                    var cp=NewKOF.BattleCore.State.BattleCheckpoint.Write(state);
                    void RejectFreeze(NewKOF.BattleCore.State.BattleState bad,NewKOF.BattleCore.Input.FrameInput inputToReject){
                        try{sim.Step(bad,inputToReject);throw new Exception("Unproved source freeze accepted");}
                        catch(ArgumentException){refused++;contactRejects++;Check(cp.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Freeze rejection mutated original state");}
                    }
                    var idle=NewKOF.BattleCore.Input.FrameInput.Empty(state.Frame);
                    RejectFreeze(state with{SourceOpeningGraph=g with{FreezeProgram=null}},idle);
                    RejectFreeze(state with{SourceOpeningGraph=g with{Contact=frozenHit with{AttackerHitPause=frozenHit.AttackerHitPause+1}}},idle);
                    RejectFreeze(state with{SourceOpeningGraph=g with{Contact=frozenHit with{ReceiverHitShake=frozenHit.ReceiverHitShake-1}}},idle);
                    RejectFreeze(state with{SourceOpeningGraph=g with{PaymentAux=g.PaymentAux! with{SparkTime=g.PaymentAux!.SparkTime+1}}},idle);
                    if(thaw){RejectFreeze(state with{SourceOpeningGraph=g with{ThawProgram=null}},idle);RejectFreeze(state with{SourceOpeningGraph=g with{Contact=frozenHit with{MoveContact=frozenHit.MoveContact+1}}},idle);}
                    if(heavy&&frozenHit.Geometry.AttackAnim is 210 or 245 or 240&&t>=frozenHit.Tick+32&&t<frozenHit.Tick+(frozenHit.Geometry.AttackAnim==245?37:36)){
                        Check(frozenHit.Targets.Length==0&&frozenHit.HitCount==1&&frozenHit.MoveContact==t-frozenHit.Tick-10&&frozenHit.HitDefTargets.Length==1&&g.ContinuationAux==null&&g.Session.Persistent!.Roots[frozenHit.ReceiverSeat].State==0&&g.Session.Persistent.Roots[frozenHit.AttackerSeat].State==frozenHit.Geometry.AttackAnim,note+" real hard-normal multiphase return before archive");
                        RejectFreeze(state with{SourceOpeningGraph=g with{Contact=frozenHit with{MoveContact=0,HitCount=0,HitDefTargets=[]}}},idle);
                    }
                    if(farKick&&frozenHit.Geometry.AttackAnim==230&&t==frozenHit.Tick+24){
                        Check(frozenHit.Targets.Length==0&&frozenHit.HitCount==1&&frozenHit.MoveContact==14&&g.ContinuationAux==null&&g.Session.Persistent!.Roots[frozenHit.ReceiverSeat].State==0&&g.Session.Persistent.Roots[frozenHit.AttackerSeat].State==230,note+" real asymmetric return before archive");
                        RejectFreeze(state with{SourceOpeningGraph=g with{Contact=frozenHit with{MoveContact=0,HitCount=0,HitDefTargets=[]}}},idle);
                    }
                    if(farHeavyKick&&frozenHit.Geometry.AttackAnim==240&&g.RecoveryAux!=null){
                        var badRoots=g.Roots.Select(v=>v.Seat==frozenHit.AttackerSeat?v with{Motion=v.Motion! with{X=v.Motion.X+(v.Seat==0?32:-32)}}:v).ToArray();
                        RejectFreeze(state with{SourceOpeningGraph=g with{Roots=badRoots}},idle);
                    }
                    if(g.RecoveryAux is {} ra){
                        foreach(var bad in new[]{g with{RecoveryProgram=null},g with{RecoveryAux=null},g with{RecoveryAux=ra with{DustAge=(ra.DustAge??0)+1}},g with{RecoveryAux=ra with{ReceiverMask=[9,7,1]}},g with{RecoveryAux=ra with{Anchor=ra.Anchor with{RecoveryAux=ra}}},g with{Contact=frozenHit with{ReceiverHitTime=frozenHit.ReceiverHitTime+1}},g with{Contact=frozenHit with{Targets=[99]}}})RejectFreeze(state with{SourceOpeningGraph=bad},idle);
                    }
                    if(continuation&&g.ContinuationAux is {SecondAnchor:{} second} continuous){
                        foreach(var rejected in new[]{g with{ContinuationProgram=null},g with{ContinuationAux=continuous with{SecondAnchor=null}},g with{ContinuationAux=continuous with{SecondAnchor=second with{ContinuationAux=continuous}}},g with{Contact=frozenHit with{Paid=false}},g with{Roots=g.Roots.Select(r=>r.Seat==frozenHit.ReceiverSeat?r with{Life=r.Life+1}:r).ToArray()}})
                            RejectFreeze(state with{SourceOpeningGraph=rejected},idle);
                    }
                    if(punchFull&&g.DoubleEpoch!=null){
                        RejectFreeze(state with{SourceOpeningGraph=g with{DoubleEpoch=null}},idle);
                        RejectFreeze(state with{SourceOpeningGraph=g with{DoubleEpoch=g.DoubleEpoch with{SecondAnchor=null}}},idle);
                        RejectFreeze(state with{SourceOpeningGraph=g with{Contact=frozenHit with{PendingDamage=frozenHit.PendingDamage+1}}},idle);
                        if(frozenHit.HitCount>0)RejectFreeze(state with{SourceOpeningGraph=g with{Roots=g.Roots.Select(v=>v.Seat==frozenHit.AttackerSeat?v with{Normal=v.Normal! with{BodyOnce=[11]}}:v).ToArray()}},idle);
                        RejectFreeze(state with{SourceOpeningGraph=g with{Session=g.Session with{Session=g.Session.Session with{Bodies=g.Session.Session.Bodies.Select(v=>v.Source==9900?v with{Time=v.Time+1}:v).ToArray()}}}},idle);
                        RejectFreeze(state with{SourceOpeningGraph=g with{Roots=g.Roots.Select(v=>v.Seat==frozenHit.ReceiverSeat?v with{PreviousState=192}:v).ToArray()}},idle);
                        continue;
                    }
                    if(frozenHit.AttackerHitPause>0||thaw&&frozenHit.ReceiverHitShake>0||recovery&&(nearBody?t<frozenHit.Tick+(frozenHit.Geometry.AttackAnim==245?37:frozenHit.Geometry.AttackAnim is 210 or 240?36:Math.Max(24,frozenHit.Geometry.AttackAnim==230?25:24)):t<342)||continuation&&!nearBody&&t>342&&t<385){
                        RejectFreeze(state,idle with{Player1=NewKOF.BattleCore.Input.InputBits.LightPunch});
                        continue;
                    }
                }
                if(continuation&&(nearBody?g.Contact is {Paid:true,Targets:{Length:0},HitCount:0}:t==342))continue;
                if(continuation&&t==385&&g.Contact is {Paid:true,Targets:{Length:0}})continue;
                if(continuation&&g.ContinuationAux is {} history){
                    var cp2=NewKOF.BattleCore.State.BattleCheckpoint.Write(state);
                    if(g.Roots.Sum(r=>r.Normal!.Entries)==2&&g.Contact==null){
                        try{sim.Step(state,new NewKOF.BattleCore.Input.FrameInput(state.Frame,NewKOF.BattleCore.Input.InputBits.LightPunch,NewKOF.BattleCore.Input.InputBits.None));throw new Exception("Unsupported third normal accepted");}
                        catch(ArgumentException){refused++;contactRejects++;Check(cp2.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Third input refusal mutated state");}
                    }
                    foreach(var forged in new[]{g with{ContinuationProgram=null},g with{ContinuationAux=null},g with{ContinuationAux=history with{FirstTerminal=history.FirstTerminal with{ContinuationAux=history}}}}){
                        try{sim.Step(state with{SourceOpeningGraph=forged},NewKOF.BattleCore.Input.FrameInput.Empty(state.Frame));throw new Exception("Forged continuation accepted");}
                        catch(ArgumentException){refused++;contactRejects++;Check(cp2.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Forged history mutated source checkpoint");}
                    }
                }
                if(g.Contact!=null){var cp=NewKOF.BattleCore.State.BattleCheckpoint.Write(state);var restoredContact=NewKOF.BattleCore.State.BattleCheckpoint.Read(cp);
                    foreach(var candidate in new[]{state,restoredContact}){try{sim.Step(candidate,NewKOF.BattleCore.Input.FrameInput.Empty(candidate.Frame));throw new Exception("Unlinked pending-contact continuation accepted");}catch(ArgumentException e) when(e.Message.Contains("hitpause/payment")){refused++;contactRejects++;Check(cp.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(candidate)),"Pending contact refusal mutated state");}}
                    if(payment){
                        foreach(var bad in new[]{g with{PaymentAux=null},g with{PaymentAux=g.PaymentAux! with{SparkAnimation=6001}},g with{PaymentAux=g.PaymentAux! with{AttackMaskTime=thaw?1:0}},g with{PaymentProgram=null},g with{Session=g.Session with{Session=g.Session.Session with{Bodies=g.Session.Session.Bodies.Select(b=>b.AuthoredState!=null?b with{AuthoredState=null}:b).ToArray()}}}}){
                            try{sim.Step(state with{SourceOpeningGraph=bad},NewKOF.BattleCore.Input.FrameInput.Empty(state.Frame));throw new Exception("Tampered payment accepted");}catch(ArgumentException){refused++;contactRejects++;}
                        }
                    }
                    foreach(var bad in new[]{g with{Contact=g.Contact! with{Paid=!g.Contact.Paid}},g with{Contact=g.Contact! with{PendingDamage=g.Contact!.PendingDamage+1}},g with{ContactProgram=null},g with{Contact=g.Contact! with{Geometry=g.Contact.Geometry with{AttackFrame=0}}},g with{Contact=g.Contact! with{HitDef=g.Contact.HitDef with{Damage=g.Contact.HitDef.Damage+1}}}}){try{sim.Step(state with{SourceOpeningGraph=bad},NewKOF.BattleCore.Input.FrameInput.Empty(state.Frame));throw new Exception("Tampered contact accepted");}catch(ArgumentException){refused++;contactRejects++;}}
                    break;
                }
            }
            if(punchFull){
                var g=state.SourceOpeningGraph!;var hit=g.Contact!;
                Check(state.Frame==374&&g.DoubleEpoch!=null&&hit.Paid&&hit.HitCount==0&&hit.Targets.Length==0&&g.Roots[hit.ReceiverSeat].Life==(seat==0?917:910)&&g.Session.Persistent!.Roots.All(c=>c.State==0&&c.Ctrl),"Actual full 215 two-hit terminal");
                var cp=NewKOF.BattleCore.State.BattleCheckpoint.Write(state);
                try{sim.Step(state,NewKOF.BattleCore.Input.FrameInput.Empty(state.Frame));throw new Exception("Unlinked post-double epoch continuation accepted");}
                catch(ArgumentException e) when(e.Message.Contains("after authored double epoch terminal")){refused++;contactRejects++;Check(cp.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Double epoch terminal refusal mutated state");}
            }
            if(punchPrefix){
                var g=state.SourceOpeningGraph!;var hit=g.Contact!;Check(state.Frame==340&&hit.Geometry.AttackAnim==215&&hit.Paid&&hit.ReceiverHitShake==0&&hit.MoveContact==3&&g.Roots[hit.AttackerSeat].Normal!.BodyOnce!.SequenceEqual(new[]{10})&&g.Roots[hit.ReceiverSeat].Life==(seat==0?946:939),"First epoch terminal, before unlinked source reset");
                var cp=NewKOF.BattleCore.State.BattleCheckpoint.Write(state);
                var forgedCursor=g.Session.Persistent!.Roots.Select(r=>r.Seat==hit.AttackerSeat?r with{Air=r.Air+1,Time=r.Time+1}:r).ToArray();
                foreach(var bad in new[]{g with{Contact=null},g with{Contact=hit with{ReceiverHitVelX=1}},g with{Roots=g.Roots.Select(r=>r.Seat==hit.AttackerSeat?r with{Motion=r.Motion! with{X=r.Motion.X+1}}:r).ToArray()},g with{Session=g.Session with{Persistent=g.Session.Persistent with{Roots=forgedCursor}}}}){
                    try{NewKOF.BattleCore.State.BattleCheckpoint.Write(state with{SourceOpeningGraph=bad});throw new Exception("Unproved first epoch checkpoint accepted");}
                    catch(ArgumentException){contactRejects++;refused++;Check(cp.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Invalid first epoch changed terminal checkpoint");}
                }
                foreach(var st in new[]{state,NewKOF.BattleCore.State.BattleCheckpoint.Read(cp)}){
                    try{sim.Step(st,NewKOF.BattleCore.Input.FrameInput.Empty(st.Frame));throw new Exception("Unlinked second epoch accepted");}
                    catch(ArgumentException e) when(e.Message.Contains("second HitDef/MoveHitReset")){refused++;contactRejects++;Check(cp.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(st)),"Second epoch refusal mutated state");}
                }
            }
            if(win!=null){
                Check(state.SourceOpeningGraph!.ControlFrame==308&&(punchFull?state.Frame==374:punchPrefix?state.Frame==340:continuation?(state.Frame==(narrowNearRoute?ticks.Length:414)&&state.SourceOpeningGraph.Contact==null&&state.SourceOpeningGraph.Session.Persistent!.Roots.All(c=>c.Ctrl&&c.State==0)&&(state.SourceOpeningGraph.ContinuationAux?.SecondTerminal!=null)==path.Contains("reverse-contact")):contact!=null?state.Frame==(recovery?343:thaw?332:freeze?330:payment?320:319)&&state.SourceOpeningGraph.Contact!=null:state.Frame==(normal==null?320:338)&&state.SourceOpeningGraph.Session.Persistent!.Roots.All(c=>c.Ctrl&&c.State==0)),"Actual first-control host boundary");
                int shared=seed,globalDraws=0;bool started=false;
                foreach(var line in File.ReadLines(path)){
                    if(line.StartsWith("Q154INITIAL "))started=true;
                    if(!started||!line.StartsWith("Q154RAND "))continue;
                    var v=line.Split(' ').Skip(1).Select(int.Parse).ToArray();
                    if(contact!=null&&v[0]>=state.Frame)continue;
                    Check(v[3]==0&&v[1]>0&&v[2] is 0 or 1&&((v[4]==v[1]&&v[5]==-1)||(v[5]==v[1]&&v[4]==-1))&&v[6]==-1&&v[7]==-1&&v[8]==shared,"Unproved extra source RNG actor.");
                    int w=shared/127773;shared=checked((shared-w*127773)*16807-w*2836);if(shared<=0)shared+=int.MaxValue-(shared==0?1:0);
                    Check(v[9]==shared,"Native global source RNG transition");globalDraws++;
                }
                Check(shared==state.SourceRandom!.Value.Seed&&globalDraws==state.SourceRandom.Value.Draws,"Every actual global RNG draw covered.");
                var cp=NewKOF.BattleCore.State.BattleCheckpoint.Write(state);
                if(continuation&&!nearBody){
                    try{sim.Step(state,NewKOF.BattleCore.Input.FrameInput.Empty(state.Frame));throw new Exception("Unproved third continuous route");}
                    catch(ArgumentException){refused++;contactRejects++;Check(cp.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Continuous terminal mutation");}
                }
                if(contact==null)try{sim.Step(state,NewKOF.BattleCore.Input.FrameInput.Empty(state.Frame));throw new Exception("Unproved longer postcontrol accepted");}
                catch(ArgumentException e) when(e.Message.Contains("longer post-control")){refused++;Check(cp.SequenceEqual(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)),"Refused longer route mutated checkpoint.");}
            }
            if(recoveryProduct!=null&&!recovery){Check(thaw&&contact!=null&&state.Frame==332,"Requires Q164 real terminal");recoveryRoutes.Add(RecoveryComponentCheck.Run(path,state.SourceOpeningGraph!,contact!,recoveryProduct));}
            receipts.Add(new{path=Path.GetFileName(path),n,draws=state.SourceRandom!.Value.Draws,checkpoint=Convert.ToHexString(SHA256.HashData(NewKOF.BattleCore.State.BattleCheckpoint.Write(state)))});
            Console.WriteLine($"{path} real BattleSimulation frames {n} shared draws {state.SourceRandom!.Value.Draws}");
        }
        if(recoveryProduct!=null&&!recovery)File.WriteAllText(Environment.GetEnvironmentVariable("Q165_TRACE")!,JsonSerializer.Serialize(recoveryRoutes));
        if(win==null)Console.WriteLine(JsonSerializer.Serialize(new{frames,draws,actors,rootPasses,bodyPasses,standPasses,refused,receipts}));
        else if(walk==null)Console.WriteLine(JsonSerializer.Serialize(new{frames,draws,actors,rootPasses,bodyPasses,standPasses,winPasses,hudPasses,grants,resets,refused,receipts}));
        else if(normal==null)Console.WriteLine(JsonSerializer.Serialize(new{frames,draws,actors,rootPasses,bodyPasses,standPasses,winPasses,hudPasses,grants,resets,walkPasses,walkEntries,walkReturns,refused,receipts}));
        else if(contact==null)Console.WriteLine(JsonSerializer.Serialize(new{frames,draws,actors,rootPasses,bodyPasses,standPasses,winPasses,hudPasses,grants,resets,walkPasses,walkEntries,walkReturns,normalPasses,normalEntries,normalReturns,normalHitDefs,normalGuard,normalSounds,normalDraws,refused,receipts}));
        else {
            if(groundBody)Console.WriteLine(JsonSerializer.Serialize(new{bodyPassesObserved,bodyOnceWrites,bodyRefusals}));
            Console.WriteLine(JsonSerializer.Serialize(new{frames,draws,actors,rootPasses,bodyPasses,standPasses,winPasses,hudPasses,grants,resets,walkPasses,walkEntries,walkReturns,normalPasses,normalEntries,normalReturns,normalHitDefs,normalGuard,normalSounds,normalDraws,contactEntries,contactRejects,nativeNextPayments,refused,receipts}));
        }
    }
    public static void Mirror(SourceOrderedDetectorProgram detector,SourceOrderedOpeningBodyProgram opening,SourceOpeningPhysicalCommandClock clock,SourceOpeningRootNegativeProgram negative,string dir)
    {
        int frames=0,draws=0,refused=0;var receipts=new List<object>();
        foreach(var path in Directory.GetFiles(dir,"*.log").Order()){
            var parts=Path.GetFileNameWithoutExtension(path).Split('-');int seat=int.Parse(parts[1]);
            int seed=int.Parse(File.ReadLines(path).Single(x=>x.StartsWith("Q154INITIAL ")).Split(' ')[1]);int initialSeed=seed;
            var ticks=Read(path,true);
            int limit=int.Parse(File.ReadLines(path).Single(x=>x.StartsWith("Q142READY ")).Split(' ')[1]);Check(limit==ticks.Length,"Mirror observation end");
            var roots=Arr(ticks[0].Stages["pre"],"roots").ToDictionary(x=>N(x,"seat"),x=>N(x,"id"));
            var initial=RoundFacts(ticks[0].Round["act"]);
            SourceOrderedOpeningInputSession Fresh(){var h=new SourceOrderedOpeningInputSession(opening,new SourceOrderedActorQueue(detector,56,roots,new[]{0,1}),clock);h.EnablePersistentClock(Positive,Standing,initial.Intro,initial.CtrlTime,initialSeed);return h;}
            var q=Fresh();int n=0;bool started=false;
            foreach(string line in File.ReadLines(path)){
                if(line.StartsWith("Q154INITIAL "))started=true;
                if(!started||!line.StartsWith("Q154RAND "))continue;
                var v=line.Split(' ').Skip(1).Select(int.Parse).ToArray();
                Check(v[3]==0&&v[1]>0&&v[2] is 0 or 1&&((v[4]==v[1]&&v[5]==-1)||(v[5]==v[1]&&v[4]==-1))&&v[6]==-1&&v[7]==-1&&v[8]==seed,"Unproved ambient/global native RNG");
                int w=seed/127773;seed=checked((seed-w*127773)*16807-w*2836);if(seed<=0)seed+=int.MaxValue-(seed==0?1:0);
                Check(v[9]==seed,"Native shared RNG chain");n++;
            }
            int[] counts=new int[28];
            for(int t=0;t<limit;t++){
                var native=ticks[t];
                Check(q.Capture().Persistent!.Seed==N(native.Stages["pre"],"rand"),"Initial shared RNG boundary");
                var cp=Snapshot(q);var r=Fresh();r.Restore(JsonSerializer.Deserialize<SourceOpeningInputSnapshot>(cp)!);
                if(t==0){
                    var good=r.Capture();foreach(var bad in new[]{good with{Persistent=good.Persistent! with{Seed=0}},good with{Persistent=good.Persistent! with{Seed=initialSeed+1}},good with{Persistent=good.Persistent! with{InitialSeed=initialSeed+1}}}){
                        try{r.Restore(bad);}catch(ArgumentException){refused++;Check(cp==Snapshot(r),"Bad RNG checkpoint mutated state");continue;}throw new InvalidDataException("Bad seed checkpoint accepted");
                    }
                    try{Execute(r,opening,negative,native,seat,t,true,mirror:true);}catch(ArgumentException){refused++;Check(cp==Snapshot(r),"Bad external intro mutated mirror");}
                }
                if(t==0){try{Execute(r,opening,negative,native,seat,t,abortAfterStand:true,mirror:true);}catch(InvalidOperationException e) when(e.Message=="abort after mirror root result"){refused++;Check(cp==Snapshot(r),"Late mirror RNG/body rollback mismatch");}}
                if(t==1){var good=r.Capture();int wrong=good.Persistent!.Seed==1?2:1;r.Restore(good with{Persistent=good.Persistent with{Seed=wrong}});var wrongCp=Snapshot(r);try{Execute(r,opening,negative,native,seat,t,mirror:true);}catch(ArgumentException){refused++;Check(wrongCp==Snapshot(r),"Wrong committed seed changed checkpoint");}r.Restore(good);}
                var x=Execute(q,opening,negative,native,seat,t,mirror:true);var y=Execute(r,opening,negative,native,seat,t,mirror:true);
                Check(x.SequenceEqual(y)&&Snapshot(q)==Snapshot(r),"Mirror deterministic checkpoint restore");
                for(int i=0;i<x.Length;i++)counts[i]+=x[i];frames++;
            }
            Check(q.Capture().Persistent!.Seed==seed&&counts[19]+ticks.Sum(t=>t.PosDraws.Count)==n,"Every native draw covered by complete source execution");draws+=n;
            receipts.Add(new{name=parts,limit,n,seed,counts,checkpoint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Snapshot(q))))});
            Console.WriteLine($"{path} frames {limit} shared draws {n} {string.Join(' ',counts)}");
        }
        Check(refused==6*receipts.Count,"Mirror refusal guards");
        Console.WriteLine(JsonSerializer.Serialize(new{frames,draws,refused,receipts}));
    }
    public static void Run(SourceOrderedDetectorProgram program,SourceOrderedOpeningBodyProgram opening,SourceOpeningPhysicalCommandClock clock,SourceOpeningRootNegativeProgram negativeProgram,string dir,bool idleTail=false,bool expanded=false)
    {
        int[] totals=new int[28];int restores=0;bool standRollback=false;int invalid=0,committedInvalid=0;var receipts=new List<object>();
        foreach(string path in (expanded?Directory.GetFiles(dir,"*.log",SearchOption.AllDirectories).Where(p=>Path.GetDirectoryName(p)!=dir):Directory.GetFiles(dir,"*.log")).Order(StringComparer.Ordinal)){
            string name=Path.GetFileNameWithoutExtension(path);
            var parts=name.Split('-');Check(parts.Length==3&&parts[2] is "idle" or "start" or "grant","Foreign native filename");
            int seat=int.Parse(parts[1],CultureInfo.InvariantCulture);
            var ticks=Read(path);
            var roots=Arr(ticks[0].Stages["pre"],"roots").ToDictionary(x=>N(x,"seat"),x=>N(x,"id"));
            var initial=RoundFacts(ticks[0].Round["act"]);Check(initial.Intro==5&&initial.CtrlTime==2,"Actual initial harness round clock.");
            SourceOrderedOpeningInputSession Fresh(){
                var s=new SourceOrderedOpeningInputSession(opening,new SourceOrderedActorQueue(program,56,roots,new[]{seat}),clock);
                s.EnablePersistentClock(Positive,Standing,initial.Intro,initial.CtrlTime);return s;
            }
            var q=Fresh();var per=new int[28];
            int limit=int.Parse(File.ReadLines(path).Single(x=>x.StartsWith("Q142READY ")).Split(" ")[1]);
            if(idleTail&&parts[2]=="idle")limit=420;
            for(int t=0;t<limit;t++){
                bool peerIntro=t>0&&ticks[t-1].Intro.Any(x=>x.Seat!=seat);
                var snapshot=Snapshot(q);var r=Fresh();r.Restore(JsonSerializer.Deserialize<SourceOpeningInputSnapshot>(snapshot)!);
                Check(snapshot==Snapshot(r),"Native boundary checkpoint exact");
                if(!standRollback&&ticks[t].Stands.Any(z=>N(z,"seat")==seat&&S(z,"stage")=="pre")){
                    var abort=Fresh();abort.Restore(JsonSerializer.Deserialize<SourceOpeningInputSnapshot>(snapshot)!);
                    try{Execute(abort,opening,negativeProgram,ticks[t],seat,t,peerIntro,abortAfterStand:true);}
                    catch(InvalidOperationException e) when(e.Message=="abort after computed authored standing"){
                        Check(snapshot==Snapshot(abort),"Late standing failure changed committed checkpoint.");
                        standRollback=true;
                    }
                    Check(standRollback,"Late authored standing rollback was not exercised.");
                }

                if(invalid==0){
                    var cp=q.Capture();var pc=cp.Persistent!;
                    foreach(var bad in new[]{cp with {Persistent=null},cp with {Persistent=pc with {Tick=pc.Tick+1}},cp with {Persistent=pc with {Intro=99}},cp with {Persistent=pc with {InitialIntro=99}},cp with {Persistent=pc with {Roots=pc.Roots.Select(x=>x with {Air=x.Air+1}).ToArray()}}}){
                        try{r.Restore(bad);}catch(ArgumentException){invalid++;Check(snapshot==Snapshot(r),"Bad persistent checkpoint mutated correct state.");continue;}
                        throw new InvalidDataException("Invalid persistent checkpoint accepted.");
                    }
                    try{Execute(r,opening,negativeProgram,ticks[t],seat,t,!peerIntro);}catch(ArgumentException){invalid++;Check(snapshot==Snapshot(r),"Bad peer assertion mutated checkpoint.");}
                    Check(invalid==6,"Six persistent refusal cases");
                }
                if(t==1&&committedInvalid==0){
                    var cp=q.Capture();var pc=cp.Persistent!;
                    foreach(var bad in new[]{cp with {Persistent=pc with {Roots=pc.Roots.Select(x=>x with {State=5900}).ToArray()}},cp with {Persistent=pc with {Roots=pc.Roots.Select(x=>x with {Time=0}).ToArray()}}}){
                        try{r.Restore(bad);}catch(ArgumentException){committedInvalid++;Check(snapshot==Snapshot(r),"Bad committed clock mutated checkpoint.");continue;}
                        throw new InvalidDataException("Invalid committed clock accepted.");
                    }
                }
                var x=Execute(q,opening,negativeProgram,ticks[t],seat,t,peerIntro);var y=Execute(r,opening,negativeProgram,ticks[t],seat,t,peerIntro);
                Check(x.SequenceEqual(y)&&Snapshot(q)==Snapshot(r),$"{name} {t}: deterministic repeat");
                for(int i=0;i<x.Length;i++){per[i]+=x[i];totals[i]+=x[i];}
                restores++;
            }
            var legacy=JsonSerializer.Serialize(q.Capture() with {Persistent=null});
            receipts.Add(new{name,counts=per,checkpoint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Snapshot(q)))).ToLowerInvariant(),legacyCheckpoint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(legacy))).ToLowerInvariant()});
            Console.WriteLine($"{name} {string.Join(' ',per)}");
        }
        if(expanded)Check(receipts.Count==24,"Seed and edge route count");
        else if(!idleTail)Check(receipts.Count==12&&restores==2584&&totals.Take(16).SequenceEqual(new[]{23270,2592,9096,11680,1324,1320,42,1332,60,10324,12,553154,1260,27090,60,12}),"Native aggregate receipt");
        else Check(receipts.Count==12&&restores==3032&&totals.Take(22).SequenceEqual(new[]{27974,3040,10888,13920,1324,1320,24,1332,78,12116,12,647458,1708,36722,4540,460,7396,1348,3032,9096,100878,25850}),"Native idle-tail aggregate receipt");
        Check(standRollback,"No authored standing rollback control.");
        Console.WriteLine(JsonSerializer.Serialize(new{totals,restores,standRollback,persistentRefusals=invalid+committedInvalid,routes=receipts}));
    }
}
