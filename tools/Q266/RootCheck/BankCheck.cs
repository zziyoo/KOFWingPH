using System.Text.Json;
using NewKOF.BattleCore.Combat;
public static class BankCheck {
 public static void Run(string[] args) {
  var b=args.Select(File.ReadAllBytes).ToArray();
  var detector=SourceTerryGroundDetector.Parse(b[0],b[1],b[2],b[3]);
  var motion=SourceTerryGroundPostureProgram.Parse(b[5],b[6],b[7],b[8],b[9]);
  var bank=SourceCrouchRootBankChain.Parse(b[10],b[11],b[12]);
  var host=new SourceTerryGroundRootProgram(detector,motion,bank,b[7],b[9]);
  using var n=JsonDocument.Parse(b[4]);
  int ticks=0,roots=0,draws=0,ints=0,floats=0,lates=0,refused=0;
  string J<T>(T v)=>JsonSerializer.Serialize(v);
  T Restore<T>(T x)=>JsonSerializer.Deserialize<T>(J(x))!;
  void Eq<T>(T a,T e,string at){if(!EqualityComparer<T>.Default.Equals(a,e))throw new Exception(at+": "+a+" != "+e);}
  void Refuse(Action a){try{a();}catch(ArgumentException){refused++;return;}throw new Exception("unexpected root admission");}
  int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
  string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
  uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
  SourceTerryJumpPose Pose(JsonElement e){var v=e.GetProperty("xyvvBits").EnumerateArray().Select(x=>BitConverter.UInt32BitsToSingle(x.GetUInt32())).ToArray();return new(N(e,"state"),N(e,"prev"),N(e,"time"),N(e,"anim"),N(e,"animTime"),N(e,"face"),e.GetProperty("ctrl").GetBoolean(),S(e,"typeText"),S(e,"physicsText"),S(e,"moveText"),v[0],v[1],v[2],v[3],N(e,"life"),N(e,"power"));}
  SourceCrouchRootBankChain.QuietCarry Initial(JsonElement e,int seed)=>new(e.GetProperty("vars").EnumerateArray().Select(x=>(int?)x.GetInt32()).ToArray(),e.GetProperty("floats").EnumerateArray().Select(x=>(float?)BitConverter.UInt32BitsToSingle(x.GetUInt32())).ToArray(),[],seed);
  void Compare(int?[] v,float?[] f,JsonElement obs,string at){
   Eq(string.Join(',',Enumerable.Range(0,v.Length).Where(i=>!v[i].HasValue)),"36,37",at+" explicit unknown integer slots");
   Eq(f.All(x=>x.HasValue),true,at+" all float slots known");
   for(int i=0;i<v.Length;i++)if(v[i] is int a){Eq(a,obs.GetProperty("vars")[i].GetInt32(),at+" int "+i);ints++;}
   for(int i=0;i<f.Length;i++)if(f[i] is float a){Eq(Bits(a),obs.GetProperty("floats")[i].GetUInt32(),at+" float "+i);floats++;}
  }
  foreach(var c in n.RootElement.GetProperty("cases").EnumerateArray()){
   string route=S(c,"route");int subject=N(c,"subject");var initial=c.GetProperty("initial");var z=initial.GetProperty("0");var o=initial.GetProperty("1");var phys=c.GetProperty("physical");var rr=c.GetProperty("roots");
   var seed=N(z.GetProperty("pose"),"rng");var q=detector.Begin();
   for(int t=0;t<309;t++)q=detector.Step(q,phys[t][0].GetInt32(),phys[t][1].GetInt32(),0).Next;
   var cur=host.Begin(q,subject,Pose(z.GetProperty("pose")),Pose(o.GetProperty("pose")),Initial(z,seed),Initial(o,seed),seed);
   for(int t=309;t<phys.GetArrayLength();t++){
    string at=route+":"+t;int key0=phys[t][subject].GetInt32(),key1=phys[t][1-subject].GetInt32();var s=host.Step(cur,key0,key1);
    Refuse(()=>host.Step(cur with{Seed=cur.Seed+1},key0,key1));
    Refuse(()=>host.Step(cur with{Subject=1-cur.Subject},key0,key1));
    var bad=cur.Banks.ToArray();bad[0]=bad[0] with{Vars=bad[0].Vars.ToArray()};bad[0].Vars[59]=1;
    Refuse(()=>host.Step(cur with{Banks=bad},key0,key1));
    Eq(J(host.Step(Restore(cur),key0,key1)),J(s),at+" combined restore");
    for(int i=0;i<2;i++){
     var obs=rr[(t-309)*2+i];var res=s.Roots[i];string tag=at+":"+i;
     var pre=Pose(obs.GetProperty("pre"));
     var computed=i==subject?s.Motion.Actor.Prepared:s.Motion.Peer.Prepared;
     Eq(computed,pre,tag+" complete prepared pose");
     Eq(string.Join(',',new[]{Bits(computed.X),Bits(computed.Y),Bits(computed.Vx),Bits(computed.Vy)}),string.Join(',',obs.GetProperty("pre").GetProperty("xyvvBits").EnumerateArray().Select(x=>x.GetUInt32())),tag+" prepared bits");
     Eq(res.Facts.State,pre.State,tag+" root state");
     Eq(res.Facts.Seed,N(obs.GetProperty("pre"),"rng"),tag+" root seed");
     var peer=Pose(obs.GetProperty("peer"));Eq(res.Facts.PeerState,peer.State,tag+" chronological peer state");Eq(res.Facts.PeerTime,peer.Time,tag+" chronological peer time");Eq(Bits(res.Facts.PeerX),Bits(peer.X),tag+" peer X");Eq(Bits(res.Facts.PeerY),Bits(peer.Y),tag+" peer Y");Eq(Bits(res.Facts.PeerVy),Bits(peer.Vy),tag+" peer Vy");Eq(res.Facts.PeerType,peer.Type,tag+" peer type");Eq(res.Facts.PeerMove,peer.Move,tag+" peer move");Eq(res.Facts.PeerCtrl,peer.Control,tag+" peer ctrl");
     Eq(res.Negative.Life,N(obs.GetProperty("pre1").GetProperty("pose"),"life"),tag+" source life");
     Eq(res.Negative.Power,N(obs.GetProperty("pre1").GetProperty("pose"),"power"),tag+" source power");
     foreach(var (minus,fired,maybe) in new[]{(-3,res.Negative.Fired3,res.Negative.Maybe3),(-2,res.Negative.Fired2,res.Negative.Maybe2)}){
       var actual=obs.GetProperty("sites"+(-minus)).EnumerateArray().Select(x=>x.GetInt32()).ToHashSet();
       foreach(int site in actual)Eq(fired.Contains(site)||maybe.Contains(site),true,tag+" observed negative site "+site);
       foreach(int site in fired.Where(x=>bank.DueTraceSite(minus,x)))Eq(actual.Contains(site),true,tag+" computed negative site "+site);
     }
     Compare(res.Negative.Vars,res.Negative.Floats,obs.GetProperty("pre1"),tag+" negative");
     Compare(res.Carry.Vars,res.Carry.Floats,obs.GetProperty("end"),tag+" carried");
     foreach(var body in obs.GetProperty("bodies").EnumerateArray())Compare(res.Carry.Vars,res.Carry.Floats,body,tag+" body");
     var dd=obs.GetProperty("draws");Eq(res.Negative.Draws.Length,dd.GetArrayLength(),tag+" RNG count");
     for(int j=0;j<dd.GetArrayLength();j++){Eq(res.Negative.Draws[j].Before,dd[j][1].GetInt32(),tag+" draw before");Eq(res.Negative.Draws[j].After,dd[j][2].GetInt32(),tag+" draw after");draws++;}
     Eq(string.Join(',',res.Carry.Writes),string.Join(',',obs.GetProperty("sites1").EnumerateArray().Select(x=>x.GetInt32())),tag+" late sites");
     Eq(res.Carry.Seed,N(obs.GetProperty("pre1").GetProperty("pose"),"rng"),tag+" root seed after");Eq(s.Roots[1].Carry.Seed,N(obs.GetProperty("end").GetProperty("pose"),"rng"),tag+" global end seed");
     var end=i==subject?s.Motion.Actor.End:s.Motion.Peer.End;Eq(end,Pose(obs.GetProperty("end").GetProperty("pose")),tag+" computed end pose");
     roots++;if(res.Carry.Writes.Contains(95))lates++;
    }
    if(s.Next==null)Eq(t,phys.GetArrayLength()-1,at+" finite closure");else cur=s.Next;
    ticks++;
   }
  }
  Eq(ticks,806,"pair ticks");Eq(roots,1612,"roots");Eq(draws,4836,"draw count");Eq(lates,6,"late writes");
  Console.WriteLine($"Q266 GROUNDED BANK PASS: {ticks} paired ticks/restores, {roots} roots, {draws} computed RNG draws, {ints} integer and {floats} floating comparisons; {lates} detector writes; {refused} corrupt carry refusals.");
 }
}
