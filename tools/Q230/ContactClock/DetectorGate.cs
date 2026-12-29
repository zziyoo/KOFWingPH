using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

public sealed class DetectorGate
{
    static string H(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private readonly Dictionary<(string,int,int),(string[] Names,int? Write)> _facts=new();
    private int _checks,_ticks,_restores,_writes;
    private readonly SourceCrouchHumanPrefix _prefix;
    private readonly Dictionary<string,SourceCrouchPrefixCursor> _selected=new();
    void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");_checks++;}
    public DetectorGate(string rawPath,string physicalPath,byte[] d,byte[] cmd,byte[] body,byte[] physical,byte[] rootProgram,string continuationPath)
    {
        byte[] raw=File.ReadAllBytes(rawPath),levels=File.ReadAllBytes(physicalPath);
        Eq(H(raw),"585f4c0610e5cb84c547c48537d4c8e9db899bbf29f24fdcdf925e73e3161f21","native detector latch projection");
        Eq(H(levels),"ca95b6d51e8ce6ffcd2a4b99ac18c4eced20b5dce3f3a188667b259cc56c8116","native physical levels");
        var detector=SourceOrderedDetectorProgram.Parse(d,H(d),cmd);
        using var cd=JsonDocument.Parse(cmd);var detectorNames=cd.RootElement.GetProperty("definitions").EnumerateArray().Select(x=>S(x,"name")).ToHashSet(StringComparer.Ordinal);
        var opening=SourceOrderedOpeningBodyProgram.Parse(body,H(body),detector);
        var command=new SourceCrouchCommandOpening(SourceOpeningPhysicalCommandClock.Parse(physical,H(physical),detector,opening));
        _prefix=SourceCrouchHumanPrefix.Parse(rootProgram,body,physical,command);
        using var rd=JsonDocument.Parse(raw);using var pd=JsonDocument.Parse(levels);
        using var continuation=JsonDocument.Parse(File.ReadAllBytes(continuationPath));
        var more=continuation.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
        Eq(N(rd.RootElement,"rounds"),2,"actual latch recordings");
        var phys=pd.RootElement.GetProperty("cases").EnumerateArray().ToDictionary(x=>S(x,"route"),x=>x.Clone());
        foreach(var scene in rd.RootElement.GetProperty("cases").EnumerateArray())
        {
            string route=S(scene,"route");var observed=scene.GetProperty("frames").EnumerateArray().ToDictionary(f=>(N(f,"tick"),N(f,"seat")),f=>f.Clone());
            var keyLevels=phys[route].GetProperty("levels");SourceOrderedActorQueue New()=>new(detector,56,new Dictionary<int,int>{{0,56},{1,57}},new[]{0,1});
            var q=New();var alt=New();var alt1=New();var cursor=command.Begin();var pc=_prefix.Begin();
            for(int t=0;t<366;t++)
            {
                string at=$"{route}:{t}";var keys=keyLevels[t].EnumerateArray().Select(x=>x.GetInt32()).ToArray();cursor=command.Sample(cursor,keys[0],keys[1],1,-1);pc=_prefix.Sample(pc,keys[0],keys[1],1,-1);
                string[][] names=[command.Active(cursor,0),command.Active(cursor,1)];
                int?[] Step(SourceOrderedActorQueue host,int phase,bool compare){int?[] writes=[null,null];host.Execute((a,actor)=>{
                    if(actor.Slot==0){if(compare&&t>=308){var n=observed[(t,actor.Seat)];Eq(phase,N(n,"phase"),at+" phase");Eq(actor.Var59,N(n,"prior"),at+$" seat{actor.Seat} detector pre-1");}
                        var result=a.Negative(actor.Id);if(result.Write!=null){writes[actor.Seat]=result.Write.After;}
                    }else if(actor.Source==30000){a.Negative(actor.Id);a.DetectorBody(actor.Id,phase,names[actor.Seat].Where(detectorNames.Contains));}
                });return writes;}
                if(t<308){Eq(keys[0]|keys[1],0,at+" physical intro remains neutral");var a=Step(q,0,false);var b=Step(alt,2,false);var m=Step(alt1,1,false);Eq(JsonSerializer.Serialize(q.Capture()),JsonSerializer.Serialize(alt1.Capture()),at+" neutral intro phase one invariant");Eq(JsonSerializer.Serialize(q.Capture()),JsonSerializer.Serialize(alt.Capture()),at+" neutral intro phase two invariant");Eq(string.Join(',',a),string.Join(',',m),at+" no phase-one-sensitive write");Eq(string.Join(',',a),string.Join(',',b),at+" no phase-sensitive write");}
                else{
                    var snap=JsonSerializer.Serialize(q.Capture());var replay=New();replay.Restore(JsonSerializer.Deserialize<SourceOrderedQueueSnapshot>(snap)!);
                    var writes=Step(q,2,true);var again=Step(replay,2,false);Eq(JsonSerializer.Serialize(q.Capture()),JsonSerializer.Serialize(replay.Capture()),at+" detector queue restore");Eq(string.Join(',',writes),string.Join(',',again),at+" latch restore");_restores++;
                    for(int seat=0;seat<2;seat++){Eq(q.Root(seat).Var59,N(observed[(t,seat)],"after"),at+$" seat{seat} detector end");_facts.Add((route,t,seat),(names[seat],writes[seat]));if(writes[seat].HasValue)_writes++;}
                    _ticks++;
                }
            }
            // Actual first-button command is consumed by the earlier selector; do not
            // execute late detector events for that selected root.
            var key=keyLevels[366].EnumerateArray().Select(x=>x.GetInt32()).ToArray();cursor=command.Sample(cursor,key[0],key[1],1,-1);pc=_prefix.Sample(pc,key[0],key[1],1,-1);_selected.Add(route,pc);
            for(int seat=0;seat<2;seat++){int? write=null;if(seat==0&&route[0]=='1'){var h=q.Actors.Where(a=>a.Seat==seat&&a.Source==30000&&!a.Marked).ToArray();Eq(h.Length<=1,true,route+" unique earlier detector");if(h.Length==1&&h[0].Var59!=0)write=h[0].Var59;} _facts.Add((route,366,seat),(command.Active(cursor,seat),write));}
            var extension=more[route];var rows=extension.GetProperty("frames").EnumerateArray().ToArray();
            var fullLevels=extension.GetProperty("levels");for(int t=0;t<=366;t++)Eq(string.Join(',',keyLevels[t].EnumerateArray().Select(x=>x.GetInt32())),string.Join(',',fullLevels[t].EnumerateArray().Select(x=>x.GetInt32())),route+" identical historical input");
            for(int t=367;t<fullLevels.GetArrayLength();t++){
                var bits=fullLevels[t].EnumerateArray().Select(x=>x.GetInt32()).ToArray();
                var faces=rows.Where(x=>N(x,"tick")==t).OrderBy(x=>N(x,"seat")).Select(x=>N(x,"face")).ToArray();
                Eq(string.Join(',',faces),"1,-1",route+" pre-contact unchanged facing");
                cursor=command.Sample(cursor,bits[0],bits[1],faces[0],faces[1]);
                for(int seat=0;seat<2;seat++)_facts.Add((route,t,seat),(command.Active(cursor,seat),null));
            }
        }
        Eq(_ticks,1856,"actual detector ticks");Eq(_ticks,_restores,"detector restores");
        Console.WriteLine($"Q228 DETECTOR PASS: {_ticks} actual dual ticks/{_restores} queue restores, {_writes} computed copy writes, {_checks} checks.");
    }
    public SourceCrouchPrefixReceipt Select(string route,int seat,SourceCrouchPrefixRootFacts facts)=>_prefix.Evaluate(_selected[route],seat,facts);
    public (string[] Names,int? Write) At(string route,int tick,int seat)=>_facts[(route,tick,seat)];
}
