using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

/// <summary>Test-only observation adapter. SourceOrderedActorQueue never reads
/// these logs. Other-body requests, named CMD truths and current external
/// movement/clock are explicit boundary inputs; detector outputs are compared,
/// never supplied as commands/events. The queue owns the actor order and IDs.</summary>
static class NativeQueueCheck
{
    private static readonly string[] Names=["a","b","c","x","y","z","start","AI","/command"];
    private sealed record E(string Kind,string[] V)
    {
        public int N(int i)=>int.Parse(V[i],CultureInfo.InvariantCulture);
        public bool B(int i)=>V[i] switch{"true"=>true,"false"=>false,_=>throw new InvalidDataException("Boolean observation")};
    }
    private sealed class TickData{
        public List<E> Events {get;}=[];
        public Dictionary<string,JsonElement> Stages {get;}=new(StringComparer.Ordinal);
    }
    private static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
    private static int N(JsonElement j,string k)=>j.GetProperty(k).GetInt32();
    private static bool B(JsonElement j,string k)=>j.GetProperty(k).GetBoolean();
    private static JsonElement[] Arr(JsonElement j,string k)=>j.GetProperty(k).ValueKind==JsonValueKind.Null?[]:j.GetProperty(k).EnumerateArray().ToArray();
    private static string Snapshot(SourceOrderedActorQueue q)=>JsonSerializer.Serialize(q.Capture());
    private static TickData[] Read(string path)
    {
        var ticks=Enumerable.Range(0,420).Select(_=>new TickData()).ToArray();
        foreach(string line in File.ReadLines(path)){
            if(line.StartsWith("Q143",StringComparison.Ordinal))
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
        Check(ticks.All(t=>t.Stages.Count==3&&t.Events.Count>0),"Incomplete native observation.");
        return ticks;
    }
    private static int[] Execute(SourceOrderedActorQueue q,TickData tick,int seat,int t)
    {
        var pre=tick.Stages["pre"];var finish=tick.Stages["finish"];var after=tick.Stages["tick"];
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
        int runs=0,body=0,negative=0,count=0,birth=0,mark=0,external=0;
        var receipt=q.Execute((host,a)=>{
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
            if(ni>=0)foreach(var e in b.Skip(1).Take(ni-1)){
                if(e.Kind=="ALLOC")ExternalBirth(e);
                else Check(e.Kind=="COUNT"&&e.N(3)==-2,"Unproved pre-negative observation");
            }
            var pending=b.Skip(ni>=0?ni+1:1).Take(b.Count-(ni>=0?ni+1:1)-1).ToArray();
            var allocs=pending.Where(e=>e.Kind=="ALLOC").ToArray();
            var detAlloc=allocs.Where(e=>runBy[e.N(0)].N(3)==30000).ToArray();
            if(ni>=0){
                var e=b[ni];Check(e.N(0)==a.Id&&e.N(1)==a.Seat&&e.N(2)==a.Source&&e.N(3)==host.Actor(a.Id).Var59,$"{t}: native negative bank");
                if(a.Seat==seat){
                    var ne=pending.Single(x=>x.Kind=="NEGEND");
                    Check(ne.N(0)==a.Id,"Foreign negative return");
                    int? early=null;
                    if(ne.B(2)){
                        Check(a.Slot==0&&e.N(4)==0&&ne.N(1)==200&&!e.B(5),$"{t}: unproved earlier transfer");
                        early=200;
                    }
                    var n=host.Negative(a.Id,e.B(5),early);negative++;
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
            var bodies=pending.Where(x=>x.Kind=="BODY").ToArray();var marks=pending.Where(x=>x.Kind=="MARK").ToArray();
            if(a.Source==30000)
            {
                Check(bodies.Length==1,"Missing detector positive body");
                var e=bodies[0];Check(e.N(0)==a.Id&&e.N(1)==a.Seat&&e.N(3)==host.Actor(a.Id).Var59&&e.V.Length==4+Names.Length,$"{t}: detector input observation");
                string[] names=Names.Where((x,i)=>e.B(4+i)).ToArray();
                var result=host.DetectorBody(a.Id,e.N(2),names);body++;
                Check(result.Visited.Count==7&&result.Requests.Select(r=>r.Site).SequenceEqual(
                    Enumerable.Range(0,7).Where(i=>result.Visited[i])), "Source controller visit ordering");
                Check(marks.Length==(result.DestroyRequested?1:0),$"{t}: actual detector mark");
                if(marks.Length==1){
                    var m=marks[0];Check(m.N(0)==a.Id&&m.N(1)==a.Seat&&m.N(2)==a.Slot&&m.N(3)==a.Source&&!m.B(4)&&host.Actor(a.Id).Marked,"Detector mark identity");mark++;
                }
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
        return [runs,body,negative,count,birth,mark,external,prunes.Count];
    }
    public static void Run(SourceOrderedDetectorProgram program,string dir)
    {
        int[] totals=new int[8];int restores=0;var receipts=new List<object>();
        foreach(string path in Directory.GetFiles(dir,"*.log").Order(StringComparer.Ordinal)){
            string name=Path.GetFileNameWithoutExtension(path);
            var parts=name.Split('-');Check(parts.Length==3&&parts[2] is "idle" or "start","Foreign native filename");
            int seat=int.Parse(parts[1],CultureInfo.InvariantCulture);
            var ticks=Read(path);
            var roots=Arr(ticks[0].Stages["pre"],"roots").ToDictionary(x=>N(x,"seat"),x=>N(x,"id"));
            SourceOrderedActorQueue Fresh()=>new(program,56,roots,new[]{seat});
            var q=Fresh();var per=new int[8];
            for(int t=0;t<ticks.Length;t++){
                var snapshot=Snapshot(q);var r=Fresh();r.Restore(JsonSerializer.Deserialize<SourceOrderedQueueSnapshot>(snapshot)!);
                Check(snapshot==Snapshot(r),"Native boundary checkpoint exact");
                var x=Execute(q,ticks[t],seat,t);var y=Execute(r,ticks[t],seat,t);
                Check(x.SequenceEqual(y)&&Snapshot(q)==Snapshot(r),$"{name} {t}: deterministic repeat");
                for(int i=0;i<x.Length;i++){per[i]+=x[i];totals[i]+=x[i];}
                restores++;
            }
            receipts.Add(new{name,counts=per,checkpoint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Snapshot(q)))).ToLowerInvariant()});
            Console.WriteLine($"{name} {string.Join(' ',per)}");
        }
        Check(receipts.Count==8&&restores==3360&&totals.SequenceEqual(new[]{32426,3364,12788,16096,1668,1664,68,1672}),"Native aggregate receipt");
        Console.WriteLine(JsonSerializer.Serialize(new{totals,restores,routes=receipts}));
    }
}
