using System.Text.Json;
using NewKOF.BattleCore.Combat;
static void Eq<T>(T a,T b,string tag){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{tag}: {a} != {b}");}
var bytes=File.ReadAllBytes(args[0]);
var doc=JsonDocument.Parse(bytes).RootElement;
var p=SourceDynamicHelperIds.Parse(bytes);
var domain=doc.GetProperty("bank").GetProperty("values").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
int births=0,deaths=0,restores=0,queries=0,rejects=0,cases=0;
void Reject(Action a){try{a();throw new Exception("Accepted invalid source identity");}catch(ArgumentException){rejects++;}}
SourceHelperIdentityPool Restore(SourceHelperIdentityPool f)
{
    var data=JsonSerializer.Serialize(f);var re=JsonSerializer.Deserialize<SourceHelperIdentityPool>(data)!;
    p.Validate(re);Eq(JsonSerializer.Serialize(re),data,"restore bytes");restores++;return re;
}
foreach(var site in doc.GetProperty("sites").EnumerateArray())
{
    int n=site.GetProperty("index").GetInt32(),creator=site.GetProperty("creatorState").GetInt32(),target=site.GetProperty("targetState").GetInt32();
    var choices=site.GetProperty("candidates").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    for(int b=0;b<domain.Length;b++)
    for(int seat=0;seat<2;seat++)
    {
        int root=seat==0?100:200,evilRoot=seat==0?200:100;
        // Site arithmetic independently enumerated by the Python source gate.
        int expected=choices[b],next=choices[(b+1)%domain.Length];
        var f=p.Start(100,200);
        SourceHelperIdentityInstance Birth(int s,int owner,int bank)
        {
            var step=p.Birth(f,s,owner,n,creator,bank,4);
            var replay=p.Birth(Restore(f),s,owner,n,creator,bank,4);
            Eq(JsonSerializer.Serialize(step),JsonSerializer.Serialize(replay),"birth replay");
            f=Restore(step.After);births++;return step.Instance;
        }
        var one=Birth(seat,root,domain[b]);var two=Birth(seat,root,domain[b]);var enemy=Birth(1-seat,evilRoot,domain[b]);var shifted=Birth(seat,root,domain[(b+1)%domain.Length]);
        Eq(one.SourceId,expected,"source id");Eq(two.SourceId,expected,"aliased source id");
        Eq(one.TargetState,target,"state owner target");Eq(shifted.SourceId,next,"changed bank");
        Eq(one.SourceId,expected,"latched birth id");Eq(one.InstanceId!=two.InstanceId,true,"serial differs");
        Eq(one.OwnerSeat,seat,"seat");Eq(enemy.RootFighterId,evilRoot,"owner root");
        Eq(p.Count(f,seat,0),3,"wildcard zero");Eq(p.Count(f,seat,-1),3,"wildcard negative");
        Eq(p.Count(f,1-seat,expected),1,"other seat");Eq(p.Lookup(f,seat,expected,0)!.InstanceId,one.InstanceId,"first");
        Eq(p.Lookup(f,seat,expected,1)!.InstanceId,two.InstanceId,"second");
        Eq(p.Lookup(f,seat,expected,-1),null,"negative index");Eq(p.IsExactId(f,seat,one.InstanceId,expected),true,"exact own identity");queries+=7;
        Reject(()=>p.Retire(f,1-seat,one.InstanceId,4));
        Reject(()=>p.Birth(f,seat,evilRoot,n,creator,domain[b],4));
        Reject(()=>p.Birth(f,seat,root,n,creator+1,domain[b],4));
        Reject(()=>p.Birth(f,seat,root,n,creator,1234567,4));
        Reject(()=>p.Birth(f,seat,root,n,creator,domain[b],3));
        var forged=f with{Instances=f.Instances.Select(x=>x.InstanceId==one.InstanceId?x with{SourceId=999999}:x).ToArray()};
        Reject(()=>p.Validate(forged));
        var removed=p.Retire(f,seat,one.InstanceId,4);
        Eq(JsonSerializer.Serialize(removed),JsonSerializer.Serialize(p.Retire(Restore(f),seat,one.InstanceId,4)),"death replay");
        f=Restore(removed);deaths++;
        Eq(p.Lookup(f,seat,expected,0)!.InstanceId,two.InstanceId,"same-frame retire skipped");queries++;
        f=Restore(p.Retire(f,seat,two.InstanceId,4));deaths++;
        f=Restore(p.Retire(f,seat,shifted.InstanceId,4));deaths++;
        Eq(p.Count(f,seat,0),0,"own removed");Eq(p.Count(f,1-seat,0),1,"foreign retained");queries+=2;
        f=Restore(p.Retire(f,1-seat,enemy.InstanceId,4));deaths++;
        var rebirth=Birth(seat,root,domain[b]);Eq(rebirth.InstanceId,5,"serial not reused");
        cases++;
    }
}
Reject(()=>SourceDynamicHelperIds.Parse(bytes.Concat(new byte[]{32}).ToArray()));
var cap=p.Start(100,200);var sample=doc.GetProperty("sites")[0];int sampleState=sample.GetProperty("creatorState").GetInt32();
for(int i=0;i<128;i++)cap=p.Birth(cap,i%2,i%2==0?100:200,0,sampleState,domain[0],3).After;
Eq(p.Count(cap,0,0),64,"bounded pool own occupancy");Eq(p.Count(cap,1,0),64,"bounded pool foreign occupancy");
Reject(()=>p.Birth(cap,0,100,0,sampleState,domain[0],3));
Reject(()=>p.Birth(p.Start(100,200),0,100,-1,sampleState,domain[0],3));
Reject(()=>p.Validate(cap with{Product="foreign"}));
Reject(()=>p.Validate(cap with{Instances=cap.Instances.Reverse().ToArray()}));
Reject(()=>p.Validate(cap with{NextInstanceId=128}));
Reject(()=>p.Validate(cap with{Instances=cap.Instances.Select(x=>x.InstanceId==1?x with{BirthBank=-1}:x).ToArray()}));
Console.WriteLine($"identity cases {cases}; births {births}; retirements {deaths}; restores {restores}; queries {queries}; rejects {rejects}");
