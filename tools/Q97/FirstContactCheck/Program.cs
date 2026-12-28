using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
var p=SourceRugalFirstNormalContact.Parse(File.ReadAllBytes(args[0]),File.ReadAllBytes(args[1]),File.ReadAllBytes(args[2]));
int cases=0,hits=0,misses=0,trip=0,receiverSteps=0,rejects=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);}
void Reject(Action a){try{a();throw new Exception("invalid admitted");}catch(ArgumentException){rejects++;}}
var coverage=new HashSet<int>();
using var native=JsonDocument.Parse(File.ReadAllBytes(args[3]));
var oracle=native.RootElement.EnumerateArray().ToDictionary(r=>(r.GetProperty("state").GetInt32(),
    r.GetProperty("face").GetInt32(),r.GetProperty("gap").GetSingle()));
int oracleChecks=0,edgeHits=0;
foreach(var button in new[]{InputBits.LightPunch,InputBits.HeavyPunch,InputBits.LightKick,InputBits.HeavyKick})
foreach(bool crouch in new[]{false,true})
foreach(int face in new[]{-1,1})foreach(int seed in new[]{1,191702})
foreach(float gap in new[]{34f,40f,55.75f,56f,70f,85f,100f,114.75f,115f,115.25f,116f,120f,122f,123f,147f,159f,175f,200f,280f})
{
 var raw=button|(crouch?InputBits.Down:0);
 int state=(crouch?400:200)+(button switch{InputBits.LightPunch=>0,InputBits.HeavyPunch=>10,InputBits.LightKick=>20,_=>30})+(!crouch&&gap<56?5:0);
 var expected=oracle[(state,face,gap)];
 if(expected.GetProperty("pushRejected").GetBoolean()){Reject(()=>p.ObserveFirst(raw,gap,face,seed,100));oracleChecks++;continue;}
 var result=p.ObserveFirst(raw,gap,face,seed,100);cases++;
 var contact=expected.GetProperty("contact");oracleChecks++;
 Check((result is null)==(contact.ValueKind==JsonValueKind.Null),"native first contact presence");
 if(result is null){misses++;continue;}
 Check(result.State==state&&result.ContactTime==contact.GetProperty("time").GetInt32()&&
    result.ActivationTime==contact.GetProperty("activation").GetInt32()&&result.Hit.Site==contact.GetProperty("site").GetInt32()&&
    result.Element==contact.GetProperty("element").GetInt32()&&result.AttackBox==contact.GetProperty("attack").GetInt32()&&
    result.HurtBox==contact.GetProperty("hurt").GetInt32()&&result.OverlapX==contact.GetProperty("x").GetUInt32()&&
    result.OverlapY==contact.GetProperty("y").GetUInt32(),"native first contact receipt");
 if(state==200&&gap==115){Check(result.ContactTime==6&&result.OverlapX==0&&BitConverter.UInt32BitsToSingle(result.OverlapY)==31f,"Q77 exact edge");edgeHits++;}
 hits++;coverage.Add(result.State);
 Check(result.Hit.Damage>0&&result.ActivationTime<=result.ContactTime&&result.Facing==face,"actual contact receipt");
 if(result.State==430){trip++;Reject(()=>p.OpenReceiver(result));continue;}
 var clock=p.OpenReceiver(result);var first=clock.Enter(false);
 Check(first.Reaction.Contact.GroundType==(result.Hit.GroundType=="Low"?2:1),"ground type");
 Check(first.Reaction.Contact.AnimType==(result.Hit.AnimationType=="Light"?0:2),"animation type");
 int ticks=0;
 while(!first.Reaction.TerminalRequested)
 {
    var next=clock.Step(first,false);
    var restored=JsonSerializer.Deserialize<SourceGroundHitClockFrame>(JsonSerializer.Serialize(first));
    Check(next==clock.Step(restored,false),"receiver restore");
    first=next.After;ticks++;
    if(ticks>100)throw new Exception("nonterminal receiver");
 }
 Check(ticks==(result.Hit.AnimationType=="Light"?22:31),"source HitShake/HitTime terminal");
 receiverSteps+=ticks;
 Reject(()=>p.OpenReceiver(result with{ContactTime=999}));
}
Check(coverage.Count==12&&edgeHits==4&&oracleChecks==2*oracle.Count,"all twelve states and full native matrix");
Console.WriteLine($"first contact {cases} cases {hits} hits {misses} misses {trip} trip rejects {receiverSteps} receiver steps/restores {rejects} rejects; {oracleChecks} native geometry route comparisons, {edgeHits} Q77 inclusive edge hits");
