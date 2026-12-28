using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
static void Eq<T>(T a,T b,string label){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{label}: {a} != {b}");}
var p=SourceOwnedCrouchProgram.Parse(File.ReadAllBytes(args[0]),File.ReadAllBytes(args[1]));
int cases=0,ticks=0,starts=0,settles=0,rises=0,returns=0,multiplies=0,rejects=0;
void Reject(Action a){try{a();throw new Exception("invalid accepted");}catch(ArgumentException){rejects++;}}
foreach(int face in new[]{-1,1})foreach(int stamp in new[]{0,133,385})foreach(int pattern in Enumerable.Range(0,5))
{
 var f=p.Start(face,stamp,face*40);
 int expectedState=0,time=0,air=0,prior=0;
 for(int n=0;n<(pattern==4?420:40);n++)
 {
  bool down=pattern switch{0=>n<10,1=>n==0,2=>n<2||n>=4&&n<15,3=>n<33,_=>n<400};
  int before=expectedState;bool transferred=false;
  void Enter(int state){prior=expectedState;expectedState=state;time=0;air=0;transferred=true;}
  if(down&&expectedState is 0 or 12)Enter(10);
  else if(!down&&expectedState is 10 or 11)Enter(12);
  if(expectedState==10&&time==6)Enter(11);
  if(expectedState==12&&time==6)Enter(0);
  time++;
  air++;
  var raw=down?InputBits.Down:InputBits.None;
  var a=p.Step(f,raw);
  var wire=JsonSerializer.Serialize(f);var b=p.Step(JsonSerializer.Deserialize<SourceOwnedCrouchFrame>(wire)!,raw);
  Eq(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b),"restore");Eq(JsonSerializer.Serialize(f),wire,"old snapshot");
  Eq(a.After.Motion.State,expectedState,"authored state");Eq(a.After.Motion.Time,time,"body clock");Eq(a.After.Motion.Animation,expectedState,"AIR");
  Eq(a.After.Motion.AirTime,air,"AIR clock");Eq(a.After.PreviousState,prior,"previous state");
  Eq(a.After.Motion.PositionX,BitConverter.SingleToUInt32Bits(face*40),"quiet position");Eq(a.After.Motion.VelocityX,0u,"quiet velocity");
  Eq(a.After.Motion.Var30,stamp,"source bank stamp");Eq(a.After.Control,true,"inherited control");
  Eq(string.Join(",",a.Commands),down?(f.DownHeld?"holddown":"down,holddown"):"","source down edge and hold");
  Eq(a.After.Posture,expectedState is 10 or 11?"C":"S","actual posture");
  if(transferred&&expectedState==10){starts++;Eq(a.Fired.Count(x=>x=="10:1:velmul"),1,"source VelMul");multiplies++;}
  if(transferred&&expectedState==11){settles++;Eq(a.Fired.Count(x=>x=="10:2:changestate"),1,"source settle");}
  if(transferred&&expectedState==12)rises++;
  if(transferred&&expectedState==0){returns++;Eq(a.Fired.Count(x=>x=="12:0:changestate"),1,"source recovery");Eq(a.ImmunityTicks,stamp==0?1:0,"real idle source return");}
  if(n is 1 or 7){Reject(()=>p.Step(a.After with{Motion=a.After.Motion with{Animation=999}},raw));Reject(()=>p.Step(a.After,InputBits.LightPunch));Reject(()=>p.Step(a.After with{Control=false},raw));}
  f=a.After;ticks++;
 }
 cases++;
}
Console.WriteLine($"crouch {cases} cases {ticks} steps/restores {starts} starts {settles} holds {rises} rises {returns} returns {multiplies} actual velocity controllers {rejects} rejects");
