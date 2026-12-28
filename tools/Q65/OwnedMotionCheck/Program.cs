using System.Text.Json;
using NewKOF.BattleCore.Combat;
static void Eq<T>(T a,T b,string name){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{name}: {a} != {b}");}
static uint B(float x)=>BitConverter.SingleToUInt32Bits(x);
int ticks=0,requests=0,rejected=0;
foreach(var (owner,speed) in new[]{("Terry98",3.16796875f),("CloneZero2000",3.08203125f),("Rugal2002",2.4140625f)})
{
  var data=File.ReadAllBytes(Path.Combine(args[0],owner+".json"));
  var p=SourceOwnedCommonMotionProgram.Parse(data);
  foreach(var facing in new[]{-1,1})
  foreach(var mode in new[]{0,2})
  foreach(var immunity in new[]{0,1})
  {
    var f=p.Start(facing,mode,immunity);
    float x=0,vel=0;
    int prev=0,time=0,expectedAnim=owner=="Terry98"&&mode==2?1:0,air=0;
    int Duration(int a)=>owner switch
    {
      "Terry98"=>a switch{0=>48,1=>40,5=>6,20 or 21=>30,_=>throw new Exception()},
      "CloneZero2000"=>a switch{0=>103,5=>4,20=>48,21=>56,_=>throw new Exception()},
      _=>a switch{0=>148,5=>6,20 or 21=>64,_=>throw new Exception()}
    };
    foreach(var d in Enumerable.Repeat(0,3).Concat(Enumerable.Repeat(1,70)).Concat(Enumerable.Repeat(0,6)).Concat(Enumerable.Repeat(-1,70)).Concat(Enumerable.Repeat(1,73)).Concat(Enumerable.Repeat(0,8)))
    {
      var state=d==0?0:20;
      if(state!=prev){time=0;if(state==0&&owner=="CloneZero2000")vel=0;}
      if(state==20)vel=speed*d;
      else if(owner=="Terry98"&&time==0||owner!="Terry98"&&(MathF.Abs(vel)<2||time==4))vel=0;
      x+=vel*facing;vel*=.85f;if(MathF.Abs(vel)<1)vel=0;
      var wantIdle=owner=="Terry98"&&mode==2?1:0;
      var step=p.Step(f,d);
      Eq(step.After.State,state,"state");
      Eq(step.After.Time,++time,"time");
      var wanted=state==20?(d==1?20:21):wantIdle;
      Eq(step.After.Animation,wanted,"animation");
      if(wanted!=expectedAnim){air=0;expectedAnim=wanted;}
      air=(air==Duration(expectedAnim)?0:air)+1;
      Eq(step.After.AirTime,air,"AIR loop clock");
      Eq(step.After.PositionX,B(x),"motion");
      Eq(step.After.VelocityX,B(vel),"friction");
      Eq(step.AfterImageTicks,owner=="Terry98"&&state==0&&time==1?1:0,"afterimage");
      Eq(step.ImmunityTicks,owner=="Rugal2002"&&state==0&&immunity==0?1:0,"immunity");
      var restored=JsonSerializer.Deserialize<SourceOwnedMotionFrame>(JsonSerializer.Serialize(f));
      Eq(p.Step(restored,d),step,"resume");
      requests+=step.AfterImageTicks+step.ImmunityTicks;ticks++;prev=state;f=step.After;
    }
  }
  void Reject(Action act){try{act();throw new Exception("accepted invalid case");}catch(ArgumentException){rejected++;}}
  Reject(()=>p.Step(p.Start(1,0,0),2));
  Reject(()=>p.Step(p.Start(1,0,0) with{Owner="foreign"},0));
  Reject(()=>p.Step(p.Start(1,0,0) with{Animation=9001},0));
  Reject(()=>p.Step(p.Start(1,0,0) with{AirTime=100000},0));
  Reject(()=>p.Step(p.Start(1,0,0) with{VelocityX=0x7f800000u},0));
  var changed=data.Concat(new byte[]{32}).ToArray();Reject(()=>SourceOwnedCommonMotionProgram.Parse(changed));
}
Console.WriteLine($"owned motion: {ticks} steps/restores, {requests} requests, {rejected} rejects");
