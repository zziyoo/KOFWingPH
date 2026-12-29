using NewKOF.BattleCore.Combat;
using System.Text.Json;

var data=File.ReadAllBytes(args[0]);
var p=SourceAuthoredPostureBodyProgram.Parse(data);
int good=0,rejected=0;
void Eq<T>(T actual,T expected,string note)
{
    if(!EqualityComparer<T>.Default.Equals(actual,expected))
        throw new Exception($"{note}: got {actual}, expected {expected}");
    good++;
}
void Refuse(Action action,string note)
{
    try { action(); } catch(ArgumentException){rejected++;return;}
    throw new Exception("Accepted "+note);
}
uint Bits(float value)=>BitConverter.SingleToUInt32Bits(value);
Eq(string.Join(",",p.AnimationDurations(6)),"2,4","turn AIR");
Eq(string.Join(",",p.AnimationDurations(10)),"1,3","entry AIR");
Eq(string.Join(",",p.AnimationDurations(11)),"1","finite hold AIR");
Eq(string.Join(",",p.AnimationDurations(12)),"1,3","exit AIR");
foreach(var ctrl in new[]{false,true})
foreach(int priority in new[]{-2,2})
foreach(uint velocity in new[]{Bits(-3.5f),Bits(0),Bits(3.5f),Bits(-0f)})
{
    foreach(int s in new[]{10,11,12})
    {
        var entry=p.Enter(s,ctrl,priority,velocity);
        Eq(entry.State,s,"entry state");
        Eq(entry.StateType,s==12?"S":"C","posture");
        Eq(entry.Physics,s==12?"S":"C","physics");
        Eq(entry.Control,ctrl,"inherited ctrl");
        Eq(entry.SpritePriority,s==11?0:priority,"inherited/set priority");
        Eq(entry.VelocityX,velocity,"entry header doesn't alter velocity");
        Eq(entry.Time,0,"entry time");
        Eq(entry.Animation,s,"entry animation");
        Eq(entry.AnimTime,p.AnimationDurations(s).Sum()*-1,"entry animation end offset");
        foreach(int t in new[]{0,1,2,8})
        foreach(int at in Enumerable.Range(-p.AnimationDurations(s).Sum(),p.AnimationDurations(s).Sum()+1))
        {
            var input=entry with {Time=t,AnimTime=at};
            var a=p.Evaluate(input);
            var expectedTarget=s==10&&at==0?11:s==12&&at==0?0:(int?)null;
            Eq(a.TargetState,expectedTarget,"authored target");
            Eq(a.ChangeAnimation,null,"no turn");
            Eq(a.Frame.VelocityX,s!=12&&t==0?0u:velocity,"time zero VelSet");
            Eq(a.Frame.Control,ctrl,"body ctrl untouched");
            Eq(a.Frame.Animation,input.Animation,"body boundary preserves animation");
            Eq(a.Frame.Time,input.Time,"no physics or clock advancement");
            var expectedRows=new List<int>();
            if(s!=12&&t==0)expectedRows.Add(0);
            if(expectedTarget!=null)expectedRows.Add(s==10?1:0);
            Eq(string.Join(",",a.FiredSites),string.Join(",",expectedRows),"authored row order");
        }
    }
    var hold=p.Enter(11,ctrl,priority,velocity);
    foreach(int t in new[]{0,1,8})
    foreach(int at in Enumerable.Range(-6,7))
    {
        var input=hold with {Time=t,Animation=6,AnimTime=at};
        var a=p.Evaluate(input);
        Eq(a.ChangeAnimation,at==0?11:(int?)null,"turn animation restore");
        Eq(a.TargetState,null,"turn not state transfer");
        Eq(a.Frame.Animation,6,"changeanim is request, not scheduler");
        Eq(a.Frame.Control,ctrl,"turn inherited control");
        Eq(string.Join(",",a.FiredSites),t==0?at==0?"0,1":"0":at==0?"1":"","turn ordered rows");
    }
}
var f=p.Enter(11,true,2,0);
Refuse(()=>p.Enter(0,true,0,0),"non-posture 0");
Refuse(()=>p.Enter(400,true,0,0),"normal attack");
Refuse(()=>p.Enter(11,true,0,0x7f800000),"infinite vx");
Refuse(()=>p.Evaluate(f with{Time=-1}),"negative time");
Refuse(()=>p.Evaluate(f with{AnimTime=1}),"outside finite AIR cursor");
Refuse(()=>p.Evaluate(f with{AnimTime=-2}),"outside AIR11");
Refuse(()=>p.Evaluate(f with{Animation=10}),"foreign animation");
Refuse(()=>p.Evaluate(f with{Animation=6,AnimTime=-7}),"outside AIR6");
Refuse(()=>p.Evaluate(f with{Physics="S"}),"forged physics");
Refuse(()=>p.Evaluate(f with{StateType="S"}),"forged state type");
Refuse(()=>p.Evaluate(f with{SpritePriority=9}),"forged priority");
Refuse(()=>p.Evaluate(f with{VelocityX=0x7fc00000}),"NaN velocity");
var damaged=(byte[])data.Clone();damaged[^2]^=1;
Refuse(()=>SourceAuthoredPostureBodyProgram.Parse(damaged),"mutated source");
Console.WriteLine(JsonSerializer.Serialize(new{checks=good,rejections=rejected,sourceOnly=true,nativeVerified=false,completeCharacter=false}));
