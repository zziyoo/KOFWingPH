using System.Text.Json;
using NewKOF.BattleCore.Combat;
static void Eq<T>(T a,T b,string name){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{name}: {a} != {b}");}
var source=File.ReadAllBytes(args[0]);var ids=File.ReadAllBytes(args[1]);
var d=JsonDocument.Parse(source).RootElement;string name=d.GetProperty("ownerName").GetString()!,author=d.GetProperty("ownerAuthor").GetString()!;
var p=SourceRugalCommandSlice.Parse(source,ids);
int steps=0,births=0,retired=0,restores=0,parents=0,rejects=0;
void Reject(Action a){try{a();throw new Exception("accepted invalid slice");}catch(ArgumentException){rejects++;}}
SourceCommandSliceInput Input(int phase=2,bool hit=false,bool ctrl=true,string posture="S",int palette=12,int mode=3,int ai=0,string[]? cmds=null,bool consume=false)
    =>new(phase,hit,ctrl,posture,palette,mode,ai,cmds??[],consume);
SourceCommandSliceStep Step(SourceCommandSliceFrame f,SourceCommandSliceInput i)
{
    var encoded=JsonSerializer.Serialize(f);var loaded=JsonSerializer.Deserialize<SourceCommandSliceFrame>(encoded)!;
    var a=p.Step(f,i);var b=p.Step(loaded,i);
    Eq(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b),"step restore");
    Eq(JsonSerializer.Serialize(f),encoded,"immutable prior");steps++;restores++;parents+=a.ParentWrites.Count;births+=a.Births;retired+=a.Retired;return a;
}
foreach(int seat in new[]{0,1})
foreach(bool mirror in new[]{false,true})
foreach(bool higher in new[]{false,true})
{
    var f=p.Start(seat,higher?200:100,higher?100:200,mirror?name:"other",mirror?author:"different");
    var a=Step(f,Input(0));f=a.After;Eq(a.Births,1,"phase zero birth");Eq(f.Var27,null,"fresh absent");
    Eq(f.Pool.Instances[0].SourceId,10000,"original id");Eq(f.Children[0].Time,1,"birth action");
    a=Step(f,Input(1,hit:true));f=a.After;Eq(f.Var27,null,"hitpause blocks writer");Eq(a.Births,0,"same id dedup");
    a=Step(f,Input(1));f=a.After;int slot=higher&&mirror?21251:21250;
    Eq(f.Var27,slot,"actual init");Eq(a.BankWrites,1,"initializer count");Eq(a.Births,1,"bank creates second identity");
    Eq(f.Pool.Instances[1].SourceId,10000+slot,"new id");Eq(f.Children[0].Time,3,"old age");Eq(f.Children[1].Time,1,"new age");
    for(int j=1;j<=12;j++)
    {
        a=Step(f,Input(ctrl:false,hit:j<4,cmds:["reppux"]));f=a.After;
        if(j==1){Eq(f.Parent12,30,"command latch");Eq(f.Children[0].Var2,1,"timer start");}
        if(j==11){Eq(f.Parent12,0,"timer expires");Eq(string.Join(",",a.ParentWrites.Select(x=>x.Value)),"0,30,0","two actual children ordered");}
        if(j==12)Eq(f.Parent12,30,"next latch");
    }
    a=Step(f,Input(ai:1));f=a.After;Eq(a.Retired,2,"AI destroys own children");Eq(f.Children.Count,0,"both retired");
    a=Step(f,Input());f=a.After;Eq(a.Births,1,"negative persistent ignored on recheck");Eq(f.Pool.Instances[0].InstanceId,3,"new serial");
    Reject(()=>p.Step(f,Input(cmds:["not-a-source-command"])));
    Reject(()=>p.Step(f with{Var27=123},Input()));
    Reject(()=>p.Step(f with{Var27=21252},Input()));
    Reject(()=>p.Step(f with{Var27=slot==21250?21251:21250},Input()));
    Reject(()=>p.Step(f with{Children=[]},Input()));
}
var expected=new Dictionary<string,int>{{"phoenix",1},{"gigaz",2},{"gigamax",3},{"omegamax",4},{"gigax",10},{"gigay",11},{"omegaa",12},{"omegab",12},{"hakura",13},{"vanish",20},{"pressx",21},{"pressy",22},{"beada",23},{"beadb",24},{"kaizer",25},{"cuttera",26},{"cutterb",27},{"darka",28},{"darkb",29},{"reppux",30},{"reppuy",31},{"longjump",50}};
foreach(var item in expected)
{
    foreach(int seat in new[]{0,1})
    {
        var f=p.Start(seat,100,200,"other","different");
        var a=Step(f,Input(1,ctrl:false,posture:"L",cmds:[item.Key]));
        Eq(a.After.Parent12,item.Value,"all source parent setters");
    }
}
{
    var f=p.Start(0,100,200,"other","different");
    var a=Step(f,Input(1,ctrl:false,cmds:["phoenix","gigaz"]));Eq(a.After.Parent12,1,"ordered priority");
    a=Step(f,Input(1,ctrl:false,mode:0,cmds:["phoenix"]));Eq(a.After.Parent12,null,"mode gate");
    a=Step(f,Input(1,ctrl:false,palette:6,cmds:["hakura"]));Eq(a.After.Parent12,null,"palette gate");
    a=Step(f,Input(1,ctrl:false,posture:"S",cmds:["longjump"]));Eq(a.After.Parent12,null,"posture gate");
    a=Step(f,Input(1,ctrl:true,cmds:["reppux"]));Eq(a.After.Parent12,null,"control gate");
}
// D10 recorded prefix shape, re-executed from selected source and explicit
// recognized command facts, not native replay injection or full root match.
foreach(int seat in new[]{0,1})
foreach(int wait in new[]{3,30,35})
{
  var f=p.Start(seat,100,200,"other","different");
  for(int n=0;n<wait;n++)f=Step(f,Input(0)).After;
  Eq(f.Children.Count,1,"phase0 single identity");
  f=Step(f,Input(1)).After;
  Eq(f.Children.Count,2,"actual phase transition birth");
  for(int k=1;k<=22;k++)
  {
    var a=Step(f,Input(ctrl:false,cmds:k<=12?["reppux"]:[],consume:k==22));f=a.After;
    if(k==11)Eq(string.Join(",",a.ParentWrites.Select(x=>x.Value)),"0,30,0","D10 overlap order");
    if(k==22)Eq(a.ParentBeforeChildren,30,"root observes buffered command before child clear");
  }
}
Reject(()=>SourceRugalCommandSlice.Parse(source.Concat(new byte[]{1}).ToArray(),ids));
Console.WriteLine($"actual source command slice: {steps} steps/{restores} restores, {births} births, {retired} retires, {parents} parent writes, {rejects} rejects; all 22 commands");
