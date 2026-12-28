using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

static class PhysicalInputCheck
{
    private static void Check(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
    private static bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
    public static void Run(SourceOrderedDetectorProgram program,byte[] command,string fixture)
    {
        var clock=SourceOrderedDetectorCommandClock.Parse(program,command);
        using var doc=JsonDocument.Parse(File.ReadAllBytes(fixture));
        var root=doc.RootElement;
        Check(root.GetProperty("format").GetInt32()==1&&root.GetProperty("command").GetString()==clock.CommandFingerprint,"Foreign command fixture");
        int frames=0,replays=0,paths=0;
        foreach(var p in root.GetProperty("paths").EnumerateArray())
        {
            var current=clock.Empty(paths%2);int t=0;
            var active=p.GetProperty("active").EnumerateArray().ToArray();
            foreach(var f in p.GetProperty("inputs").EnumerateArray())
            {
                InputBits keys=0;SourceNativeRelativeDirection dir=0;
                foreach(var x in new[]{("A",InputBits.LightKick),("Bt",InputBits.HeavyKick),("C",InputBits.SourceC),("X",InputBits.LightPunch),("Y",InputBits.HeavyPunch),("Z",InputBits.SourceZ),("S",InputBits.Start)})
                    if(B(f,x.Item1))keys|=x.Item2;
                foreach(var x in new[]{("U",SourceNativeRelativeDirection.Up),("D",SourceNativeRelativeDirection.Down),("B",SourceNativeRelativeDirection.Back),("F",SourceNativeRelativeDirection.Forward)})
                    if(B(f,x.Item1))dir|=x.Item2;
                var saved=JsonSerializer.Serialize(current);var restored=JsonSerializer.Deserialize<SourceOrderedDetectorInputState>(saved)!;
                var n=clock.Sample(current,keys,dir);var r=clock.Sample(restored,keys,dir);
                Check(JsonSerializer.Serialize(n.State)==JsonSerializer.Serialize(r.State)&&n.Active.SequenceEqual(r.Active),"CMD restored result");
                string[] expected=active[t].EnumerateArray().Select(x=>x.GetString()!).Order(StringComparer.Ordinal).ToArray();
                Check(n.Active.SequenceEqual(expected),$"native named detector input path {paths} t{t} expected {string.Join(',',expected)} got {string.Join(',',n.Active)}");
                current=n.State;t++;frames++;replays++;
            }
            Check(t==active.Length,"Input fixture count");paths++;
        }
        Check(paths==4&&frames==476&&frames==replays,"Input aggregate");
        var q=new SourceOrderedActorQueue(program,3,new Dictionary<int,int>{{0,10},{1,11}},new[]{0});
        var input=clock.Empty(0);int bodies=0;
        for(int t=0;t<4;t++)
        {
            var sampled=clock.Sample(input,t==1?InputBits.LightKick:0,0);input=sampled.State;
            q.Execute((host,a)=>{
                if(a.Seat!=0)return;
                if(a.Key0)host.Negative(a.Id);
                if(a.Source==30000){host.DetectorBodyFromInput(a.Id,1,clock,input);bodies++;}
            });
            if(t==1)Check(q.Root(0).Var59==-1,"Actual physical A did not reach source root latch");
            if(t>=2)Check(q.Count(0,30000)==0,"Physical detector did not retire");
        }
        Check(bodies==3,"Physical input to queue body count");
        // Ownership and clock mismatch must fail before source body effects,
        // even when the physical state uses the same CMD product.
        int rejects=0;
        void Reject(Action fn){try{fn();}catch(ArgumentException){rejects++;return;}throw new InvalidDataException("Admitted foreign/stale input");}
        var other=new SourceOrderedActorQueue(program,3,new Dictionary<int,int>{{0,20},{1,21}},new[]{1});
        string before=JsonSerializer.Serialize(other.Capture());
        var wrong=clock.Sample(clock.Empty(0),0,0).State;
        Reject(()=>other.Execute((host,a)=>{
            if(a.Seat!=1)return;if(a.Key0)host.Negative(a.Id);
            if(a.Source==30000)host.DetectorBodyFromInput(a.Id,1,clock,wrong);
        }));
        Check(JsonSerializer.Serialize(other.Capture())==before,"Foreign seat rollback");
        Reject(()=>other.Execute((host,a)=>{
            if(a.Seat!=1)return;if(a.Key0)host.Negative(a.Id);
            if(a.Source==30000)host.DetectorBodyFromInput(a.Id,1,clock,clock.Empty(1));
        }));
        var correct=clock.Sample(clock.Empty(1),0,0).State;
        other.Execute((host,a)=>{
            if(a.Seat!=1)return;if(a.Key0)host.Negative(a.Id);
            if(a.Source==30000)host.DetectorBodyFromInput(a.Id,1,clock,correct);
        });
        Check(other.Count(1,30000)==1,"Correct source seat command clock");
        Check(rejects==2,"Physical owner/clock fences");
        Console.WriteLine(JsonSerializer.Serialize(new{paths,frames,replays,bodies,rejects}));
    }
}
