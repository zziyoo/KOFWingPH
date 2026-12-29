using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Step = (string label, int frame, ushort a, ushort b, byte[] wire, int life0, int life1, (string kind,int target,int amount,int frame,int id,int source,string? move,string? grab,int? projectile)[] events, string? reason, int prior0, int prior1);

if (args.Length != 7) throw new ArgumentException("Host leftSteps rightSteps leftRoot rightRoot record.bin report.json candidate.bin");
var watch=Stopwatch.StartNew();
var left=new Side(args[0],args[2],args[4]);
var right=new Side(args[1],args[3],args[6]);
int rounds=0, frames=0, inputs=0, events=0, hp=0, damage=0, changed=0, hashes=0, ends=0;
var audit=new Delta();
var root=new Node("$");
string? firstBase=null, firstCandidate=null;
while (left.Next(out var l)) {
    if(!right.Next(out var r)) throw new InvalidDataException("Candidate ended early");
    var a=l.S; var b=r.S;
    if(a.label!=b.label || a.frame!=b.frame) throw new InvalidDataException($"Alignment loss {a.label}/{a.frame} vs {b.label}/{b.frame}");
    if(a.frame==0) rounds++;
    audit.Label=a.label; audit.Round=rounds; audit.Frame=a.frame;
    if(a.a!=b.a || a.b!=b.b) inputs++;
    if(!a.events.AsSpan().SequenceEqual(b.events)) events++;
    if(a.life0!=b.life0 || a.life1!=b.life1 || a.prior0!=b.prior0 || a.prior1!=b.prior1) hp++;
    if(l.D0!=r.D0 || l.D1!=r.D1 || a.prior0-a.life0!=b.prior0-b.life0 || a.prior1-a.life1!=b.prior1-b.life1) damage++;
    if(a.reason!=b.reason) ends++;
    bool same=l.H.AsSpan().SequenceEqual(r.H);
    if(!same) hashes++;
    if(frames==0) { firstBase=Convert.ToHexString(l.H);firstCandidate=Convert.ToHexString(r.H); }
    if(frames==0) Console.WriteLine($"first sha {Convert.ToHexString(l.H)} {Convert.ToHexString(r.H)}");
    audit.Changed=false;
    if(!a.wire.AsSpan().SequenceEqual(b.wire)) audit.Compare(a.wire,b.wire,root);
    if(audit.Changed) changed++;
    frames++;
    if (a.reason!=null && (rounds%5==0 || rounds==1)) {
        Console.WriteLine($"{rounds} rounds {frames} frames {changed} changed {watch.Elapsed.TotalSeconds:F1} s");
        Save(false);
    }
}
if(right.Next(out _)) throw new InvalidDataException("Extra candidate steps");
left.Complete(); right.Complete();
if(frames!=316087 || rounds!=162) throw new InvalidDataException("Incomplete K");
Save(true);
// Exit 2 flags a change to shared fields, AI, events, HP or damage. The
// report always includes the raw SHA differences and added fields.
if(inputs!=0 || events!=0 || hp!=0 || damage!=0 || ends!=0 || changed!=0) Environment.ExitCode=2;
Console.WriteLine($"Completed {rounds} rounds {frames} frames {changed} changed {hashes} SHA mismatches {watch.Elapsed.TotalSeconds:F1} s");
void Save(bool complete) {
    var report=new {complete,rounds,frames,firstBase,firstCandidate,rawShaDifferences=hashes,existingFieldDiffFramesExcludingStateVersion=changed,
        inputDifferences=inputs,eventFrameDifferences=events,healthFrameDifferences=hp,damageFrameDifferences=damage,
        terminalReasonDifferences=ends,
        baseline=complete ? left.Receipt() : null,candidate=complete ? right.Receipt() : null,
        differences=audit.Paths.OrderBy(x=>x.Key).ToDictionary(x=>x.Key,x=>x.Value)};
    var file=complete ? args[5] : args[5]+".progress";
    File.WriteAllText(file,JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
}
sealed record Packet(Step S,byte[] H,int D0,int D1);
// Each producer owns one Core assembly, simulation, AI and tape. A bounded queue
// holds eight steps. The replay consumers never inject a recorded input.
sealed class Side {
    readonly BlockingCollection<Packet> queue=new(8);
    readonly Task produce;
    readonly string assembly, source;
    string? transcript;
    int verified=0;
    long[] lost=[0,0], debit=[0,0];
    readonly Dictionary<string,int> counts=new();
    public Side(string path,string repo,string reference) {
        var file=Path.GetFullPath(path);
        assembly=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(file)!,"NewKOF.BattleCore.dll"))));
        using var stream=File.OpenRead(reference);
        source=Convert.ToHexString(SHA256.HashData(stream));
        produce=Task.Factory.StartNew(()=>{
          try {
            var context=new AssemblyLoadContext(Path.GetFileName(repo));
            context.LoadFromAssemblyPath(Path.Combine(Path.GetDirectoryName(file)!,"NewKOF.BattleCore.dll"));
            var asm=context.LoadFromAssemblyPath(file);
            var method=asm.GetType("RosterSteps",true)!.GetMethod("Run")!.CreateDelegate<Func<string[],IEnumerable<Step>>>();
            using var baseline=new BinaryReader(File.OpenRead(reference));
            using var sha=SHA256.Create();
            using var mirror=new CryptoStream(Stream.Null,sha,CryptoStreamMode.Write);
            using var output=new BinaryWriter(mirror, Encoding.UTF8, true);

            foreach(var s in method([Path.GetFullPath(repo)])) {
                if(s.frame==0) {
                    if(baseline.ReadString()!=s.label) throw new InvalidDataException($"record name {s.label}");
                    output.Write(s.label);
                }
                var hash=SHA256.HashData(s.wire);
                if(s.a!=baseline.ReadUInt16() || s.b!=baseline.ReadUInt16() || !hash.AsSpan().SequenceEqual(baseline.ReadBytes(32)))
                        throw new InvalidDataException($"input/hash mismatch {repo} {s.label} frame {s.frame}");
                verified++;
                output.Write(s.a);output.Write(s.b);output.Write(hash);
                int d0=0,d1=0;
                foreach(var ev in s.events) {
                    counts[ev.kind]=counts.GetValueOrDefault(ev.kind)+1;
                    if(ev.kind is "Hit" or "Blocked" or "ProjectileHit" or "ThrowHit" or "ThrowDamage") {
                        if(ev.target==0) d0+=ev.amount; else if(ev.target==1) d1+=ev.amount;
                    }
                }
                debit[0]+=d0;debit[1]+=d1;
                lost[0]+=s.prior0-s.life0;lost[1]+=s.prior1-s.life1;
                queue.Add(new Packet(s,hash,d0,d1));
            }
            if(baseline.BaseStream.Position!=baseline.BaseStream.Length) throw new InvalidDataException("Unconsumed record bytes");
            output.Flush();mirror.FlushFinalBlock();
            transcript=Convert.ToHexString(sha.Hash!);
            if(source!=transcript) throw new InvalidDataException("BinaryWriter digest mismatch");
          } finally {queue.CompleteAdding();}
        },TaskCreationOptions.LongRunning);
    }
    public bool Next(out Packet result) {
        if(queue.TryTake(out result!,Timeout.Infinite)) return true;
        Complete();return false;
    }
    public void Complete()=>produce.GetAwaiter().GetResult();
    public object Receipt()=>new {assembly,recordSha=transcript,referenceSha=source,verifiedFrames=verified,eventCounts=counts,eventDamagePerTarget=debit,netHealthLossPerTarget=lost};
}

// Cache the decoded property names and indexed paths across matching frames.
sealed class Node(string name) {
    public readonly string Path=name;
    public string Key="";
    public byte[] Raw=[];
    readonly List<Node> kids=[];
    public Node Get(int i,ref Utf8JsonReader r) {
        if(i<kids.Count && kids[i].Raw.AsSpan().SequenceEqual(r.ValueSpan))return kids[i];
        foreach(var c in kids)if(c.Raw.AsSpan().SequenceEqual(r.ValueSpan))return c;
        var s=r.GetString()!;
        var item=new Node(Path+"."+s){Key=s,Raw=r.ValueSpan.ToArray()};
        kids.Add(item);return item;
    }
    public Node Index(int i) {
        if(i==kids.Count)kids.Add(new Node(Path+"["+i+"]"));
        return kids[i];
    }
}
sealed class Entry(string type,int round,string label,int frame,string before,string after) {
    public string Kind {get;}=type;
    public int Count {get;set;}
    public int FirstRound {get;}=round;
    public string FirstLabel {get;}=label;
    public int FirstFrame {get;}=frame;
    public string Before {get;}=before;
    public string After {get;}=after;
    public Dictionary<string,int> Transitions {get;}=new();
}
// RosterReplay enumerates reflected fields in StringComparer.Ordinal order.
// Compare common fields recursively. Emit the first unmatched value plus a
// bounded histogram for each indexed path. Additions remain visible.
sealed class Delta {
    public int Round,Frame;
    public bool Changed;
    public string Label="";
    public readonly Dictionary<string,Entry> Paths=new();
    public void Compare(byte[] a,byte[] b,Node root) {
        var x=new Utf8JsonReader(a); var y=new Utf8JsonReader(b);
        x.Read();y.Read();Walk(ref x,ref y,root);
        if(x.Read() || y.Read())throw new InvalidDataException("Trailing data");
    }
    static string Atom(ref Utf8JsonReader r) {
        return r.TokenType switch {
            JsonTokenType.True=>"true",JsonTokenType.False=>"false",JsonTokenType.Null=>"null",
            JsonTokenType.StartObject or JsonTokenType.StartArray=>Value(ref r),
            JsonTokenType.Number when r.ValueSpan.SequenceEqual("0"u8)=>"0",
            JsonTokenType.Number when r.ValueSpan.SequenceEqual("29"u8)=>"29",
            JsonTokenType.Number when r.ValueSpan.SequenceEqual("30"u8)=>"30",
            JsonTokenType.String=>JsonSerializer.Serialize(r.GetString()),_=>Encoding.UTF8.GetString(r.ValueSpan)
        };
    }
    static string Value(ref Utf8JsonReader r) {
        if(r.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray) {
            var p=r;
            using var v=JsonDocument.ParseValue(ref p);
            var s=v.RootElement.GetRawText();
            return s.Length<200?s:s[..196]+"...";
        }
        return Atom(ref r);
    }
    void Note(Node path,string type,ref Utf8JsonReader a,ref Utf8JsonReader b) {
        string before=type=="added" ? "<missing>" : Atom(ref a);
        string after=type=="removed" ? "<missing>" : Atom(ref b);
        if(!Paths.TryGetValue(path.Path,out var e)) {
            Paths[path.Path]=e=new Entry(type,Round,Label,Frame,
                type=="added" ? before : Value(ref a),type=="removed" ? after : Value(ref b));
            Console.WriteLine($"{type} R{Round} F{Frame} {path.Path} {e.Before} => {e.After}");
        }
        e.Count++;
        var key=before+" -> "+after;
        if(e.Transitions.Count>=50 && !e.Transitions.ContainsKey(key))key="<other>";
        e.Transitions[key]=e.Transitions.GetValueOrDefault(key)+1;
        if(type!="added" && path.Path!="$.<State>k__BackingField.<StateVersion>k__BackingField")Changed=true;
    }
    void Walk(ref Utf8JsonReader a,ref Utf8JsonReader b,Node path) {
        if(a.TokenType!=b.TokenType) { Note(path,"changed",ref a,ref b);a.Skip();b.Skip();return; }
        if(a.TokenType==JsonTokenType.StartObject) {
            a.Read();b.Read();
            int i=0;
            while(a.TokenType!=JsonTokenType.EndObject || b.TokenType!=JsonTokenType.EndObject) {
                var same=a.TokenType==JsonTokenType.PropertyName && b.TokenType==JsonTokenType.PropertyName && a.ValueSpan.SequenceEqual(b.ValueSpan);
                var left=a.TokenType==JsonTokenType.EndObject ? null : path.Get(i,ref a);
                var right=same ? left : b.TokenType==JsonTokenType.EndObject ? null : path.Get(i,ref b);
                if(same) {
                    a.Read();b.Read();Walk(ref a,ref b,left!);a.Read();b.Read();
                } else if(left==null || (right!=null && StringComparer.Ordinal.Compare(left.Key,right.Key)>0)) {
                    b.Read();Note(right!,"added",ref a,ref b);b.Skip();b.Read();
                } else {
                    a.Read();Note(left,"removed",ref a,ref b);a.Skip();a.Read();
                }
                i++;
            }
        } else if(a.TokenType==JsonTokenType.StartArray) {
            a.Read();b.Read();
            int i=0;
            while(a.TokenType!=JsonTokenType.EndArray || b.TokenType!=JsonTokenType.EndArray) {
                var child=path.Index(i++);
                if(a.TokenType==JsonTokenType.EndArray) {Note(child,"added",ref a,ref b);b.Skip();b.Read();}
                else if(b.TokenType==JsonTokenType.EndArray) {Note(child,"removed",ref a,ref b);a.Skip();a.Read();}
                else{Walk(ref a,ref b,child);a.Read();b.Read();}
            }
        } else if(!a.ValueSpan.SequenceEqual(b.ValueSpan))Note(path,"changed",ref a,ref b);
    }
}
