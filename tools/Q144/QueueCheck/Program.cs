using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

if(args.Length is <2 or >4)throw new ArgumentException("QueueCheck DETECTOR COMMAND [NATIVE_FIXTURE] [PHYSICAL_INPUT_FIXTURE]");
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static void Check(bool condition,string message){if(!condition)throw new InvalidDataException(message);}
byte[] product=File.ReadAllBytes(args[0]), command=File.ReadAllBytes(args[1]);
var program=SourceOrderedDetectorProgram.Parse(product,Hash(product),command);
int refused=0;
void Reject(Action f){try{f();}catch(ArgumentException){refused++;return;}catch(InvalidOperationException){refused++;return;}throw new InvalidDataException("invalid operation admitted");}
const int I=32768,H=65536,A=131072;
SourceOrderedActorQueue Make(int limit,int[] seats)=>new(program,limit,new Dictionary<int,int>{{0,10},{1,11}},seats);
string Snapshot(SourceOrderedActorQueue q)=>JsonSerializer.Serialize(q.Capture());
var q=Make(3,[0,1]);
var births=new List<(int tick,int seat,int slot,int source,int id)>();
var marks=new List<(int tick,int seat,int slot,int id)>();
int capacity=0,invocations=0;
for(int t=0;t<7;t++)
{
    q.Begin();
    while(q.Next() is {} a)
    {
        invocations++;
        if(a.Marked)continue;
        if(a.Slot==0&&t==0)
        {
            Check(q.Spawn(a.Id,7600,I,true)!=null,"menu capacity");
            Check(q.Spawn(a.Id,99999,I,true)!=null,"command capacity");
        }
        if(a.Key0)
        {
            var n=q.Negative(a.Id,t==1&&a.Slot==0);
            if(n.Created is {} child)
            {
                births.Add((t,child.Seat,child.Slot,a.Source,child.Id));
                Check(child.Move==I,"new helper commits A too soon");
            }
            if(t==2&&a.Source is 7600 or 99999)
            {
                Check(n.Counts.SequenceEqual(new[]{0})&&n.Created==null,"marked slot became free early");
                capacity++;
            }
            if(t==1&&a.Slot==0)Check(n.Counts.SequenceEqual(new[]{1})&&n.Write==new SourceDetectorBankWrite(0,-1),"hitpause root read");
        }
        if(a.Source==30000)
        {
            var b=q.DetectorBody(a.Id,1,t==1?new[]{"a","AI"}:Array.Empty<string>());
            Check(q.Actor(a.Id).Move==A,"positive body failed to commit A");
            if(b.DestroyRequested)marks.Add((t,a.Seat,a.Slot,a.Id));
        }
        if(a.Source==7600&&t==4)q.Mark(a.Id);
    }
    var pruned=q.Finish();
    Check(pruned.Where(x=>x.Source==30000).Select(x=>x.Id).SequenceEqual(marks.Where(x=>x.tick==t).Select(x=>x.id).Reverse()),"prune order");
    if(t==0)Check(q.Count(0,30000)==1&&q.Count(1,30000)==1,"owner count");
    if(t==1)Check(q.Root(0).Var59==-1&&q.Root(1).Var59==-1,"both root latches");
    if(t>=2)Check(q.Count(0,30000)==0&&q.Count(1,30000)==0,"transient mark");
    var snap=Snapshot(q);var restored=Make(3,[0,1]);restored.Restore(JsonSerializer.Deserialize<SourceOrderedQueueSnapshot>(snap)!);
    Check(Snapshot(restored)==snap,"boundary checkpoint");q=restored;
}
foreach(int seat in new[]{0,1})
    Check(births.Where(x=>x.seat==seat).Select(x=>(x.tick,x.slot,x.source)).SequenceEqual(new[]{(0,3,0),(3,3,7600),(4,3,7600),(5,1,99999),(6,1,99999)}),"source-owned parent/slot sequence");
Check(capacity==4&&births.Count==10&&marks.Count==10,"fixture summary");
q.Begin();var root=q.Next()!;
Check(root.Slot==0&&q.Negative(root.Id,false,200).Counts.Count==0,"early source change exits before detector sites");
Reject(()=>q.Spawn(root.Id,30000,A,true));
Reject(()=>q.Capture());
Reject(()=>q.Negative(root.Id,false,201));
Reject(()=>q.Negative(root.Id,true,200));
Reject(()=>q.Finish());
Reject(()=>q.Mark(root.Id));
var foreign=Make(3,[1]);foreign.Begin();var peer=foreign.Next()!;
Reject(()=>foreign.Negative(peer.Id,false));
Reject(()=>SourceOrderedDetectorProgram.Parse(product,Hash(command),command));
const string rootGuard=""" "copy":{"all":[],"groups":[[{"args":[{"args":[],"kind":"symbol","value":"ishelper"}],"kind":"unary","value":"!"} """;
const string forgedGuard=""" "copy":{"all":[],"groups":[[{"args":[],"kind":"number","value":"0"} """;
string original=System.Text.Encoding.UTF8.GetString(product);
string edited=original.Replace(rootGuard.Trim(),forgedGuard.Trim(),StringComparison.Ordinal);
Check(edited!=original,"Fixture mutation not applied");
var forgedBytes=System.Text.Encoding.UTF8.GetBytes(edited);
Reject(()=>SourceOrderedDetectorProgram.Parse(forgedBytes,Hash(forgedBytes),command));
var order=Make(6,[0,1]);var children=new List<int>();
var frame=order.Execute((host,a)=>{
    if(a.Id==10)foreach(var pair in new[]{(101,I),(102,A),(103,H),(104,I),(105,H),(106,A)})
       children.Add(host.Spawn(a.Id,pair.Item1,pair.Item2,false)!.Id);
});
Check(frame.InvocationOrder.SequenceEqual(new[]{10,11}.Concat(children)),"newly appended helper execution order");
order.SetExternalSchedule(children[1],A,last:true);
order.SetExternalSchedule(children[2],H,first:true);
order.SetExternalSchedule(children[3],I,first:true,last:true);
order.SetExternalSchedule(11,H);
frame=order.Execute((host,a)=>{if(a.Id==10)Check(host.Spawn(a.Id,107,I,false)==null,"capacity fence");});
Check(frame.InvocationOrder.SequenceEqual(new[]{children[2],children[5],10,11,children[0],children[3],children[4],children[1]}),"exact priority, tie ID and flag cancellation");
var checkpoint=Snapshot(order);
Reject(()=>order.Execute((host,a)=>{if(a.Id==children[2]){host.Mark(a.Id);throw new ArgumentException("external body failed");}}));
Check(Snapshot(order)==checkpoint,"failed callback corrupted checkpoint");
var bad=order.Capture();bad.Actors[2]=bad.Actors[2] with {Slot=0};Reject(()=>order.Restore(bad));Check(Snapshot(order)==checkpoint,"failed restore corrupted queue");
bad=order.Capture() with {LastId=1};Reject(()=>order.Restore(bad));
bad=order.Capture() with {SourceSeats=new[]{0}};Reject(()=>order.Restore(bad));
bad=order.Capture();bad.Actors[2]=bad.Actors[2] with {Parent=11};Reject(()=>order.Restore(bad));
Check(Snapshot(order)==checkpoint,"failed restore changed checkpoint");
Console.WriteLine(JsonSerializer.Serialize(new{births=births.Count,marks=marks.Count,capacity,invocations,refused}));
if(args.Length>=3)NativeQueueCheck.Run(program,args[2]);
if(args.Length==4)PhysicalInputCheck.Run(program,command,args[3]);
