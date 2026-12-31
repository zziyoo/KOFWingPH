using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceBoundMixedSessionCursor(string Profile,int Ticks,bool Done,SourceBoundEntryCursor? Entry,
    SourceBoundEntryCursor? EntryReceipt,SourceBoundCaptureCursor? Capture,SourceBoundCaptureCursor? Interruption,SourceBoundFallCursor? Fall);

// Source-certified partial route with one physical input entry and exclusively
// source-derived phase transitions. It is not a BattleSimulation roster entry.
public sealed class SourceBoundMixedSessionProgram
{
    public const string Issuer="f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb";
    public const string Receiver="1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390";
    private const string V3="61143b01bd361c906b0d7ba9bfc30d41da4e15d4b010a460db7bbcf2caea7f4a";
    private const string V4="4dfafb690a21f6239fdf777e1cf0572c4f74345b980e56140bc9eb594d06fd78";
    private readonly string _profile;
    private readonly SourceBoundEntryProgram _entry;
    private readonly SourceBoundCaptureProgram _capture;
    private readonly SourceBoundFallProgram _fall;
    private static void Need(bool yes,string reason){if(!yes)throw new ArgumentException(reason);}
    private static string Digest(byte[] a)=>Convert.ToHexString(SHA256.HashData(a)).ToLowerInvariant();
    private SourceBoundMixedSessionProgram(string profile,SourceBoundEntryProgram entry,SourceBoundCaptureProgram cap,SourceBoundFallProgram fall)
    { _profile=profile;_entry=entry;_capture=cap;_fall=fall; }

    public static SourceBoundMixedSessionProgram Load(string directory,string issuer,string receiver)
    {
        Need(issuer==Issuer&&receiver==Receiver&&!string.IsNullOrWhiteSpace(directory),"Unsupported ordered partial-route bank.");
        try
        {
            var root=new DirectoryInfo(Path.GetFullPath(directory));
            Need(root.Exists&&!root.Attributes.HasFlag(FileAttributes.ReparsePoint),"Unadmitted source package directory.");
            var files=root.EnumerateFileSystemInfos().ToArray();
            Need(files.All(f=>f is FileInfo&&!f.Attributes.HasFlag(FileAttributes.ReparsePoint)),"Unexpected package member.");
            byte[] Read(string name)
            {
                var f=new FileInfo(Path.Combine(root.FullName,name));
                Need(f.Exists&&!f.Attributes.HasFlag(FileAttributes.ReparsePoint)&&f.Length is >0 and <=2*1024*1024,"Unadmitted source package member.");
                return File.ReadAllBytes(f.FullName);
            }
            var raw=Read("manifest.json");string profile=Digest(raw);
            Need(profile is V3 or V4,"Unadmitted partial source session.");
            string[] names=profile==V4?["entry.json","body.json","capture.json","fall.json","guard.json"]:["entry.json","body.json","capture.json","fall.json"];
            Need(files.Select(x=>x.Name).Order(StringComparer.Ordinal).SequenceEqual(names.Append("manifest.json").Order(StringComparer.Ordinal)),"Wrong source package inventory.");
            using var doc=JsonDocument.Parse(raw);var m=doc.RootElement;var banks=m.GetProperty("archives");
            Need(m.GetProperty("schema").GetString()==(profile==V4?"source-partial-capture-v4":"source-partial-capture-v3")&&
                banks.GetProperty("issuer").GetString()==issuer&&banks.GetProperty("receiver").GetString()==receiver&&
                m.GetProperty("verifiedPhysicalEntry").GetBoolean()&&m.GetProperty("verifiedCapture").GetBoolean()&&m.GetProperty("verifiedOwnedFall").GetBoolean()&&
                (profile!=V4||m.GetProperty("verifiedStandingGuard").GetBoolean())&&!m.GetProperty("wholeRole").GetBoolean()&&
                !m.GetProperty("battleAdmitted").GetBoolean()&&!m.GetProperty("formalRoster").GetBoolean(),"Wrong partial-route scope.");
            var pins=m.GetProperty("products");
            string P(string n)=>pins.GetProperty(n).GetString()!;
            var data=names.ToDictionary(n=>n,Read,StringComparer.Ordinal);
            foreach(var n in names)Need(Digest(data[n])==P(n),"Source package member digest mismatch.");
            var entry=profile==V4?SourceBoundEntryProgram.Parse(data["entry.json"],P("entry.json"),data["capture.json"],P("capture.json"),data["guard.json"],P("guard.json")):
                SourceBoundEntryProgram.Parse(data["entry.json"],P("entry.json"),data["capture.json"],P("capture.json"));
            var cap=SourceBoundCaptureProgram.Parse(data["capture.json"],P("capture.json"),data["body.json"],P("body.json"));
            var fall=SourceBoundFallProgram.Parse(data["fall.json"],P("fall.json"),data["capture.json"],P("capture.json"),data["body.json"],P("body.json"));
            return new(profile,entry,cap,fall);
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or KeyNotFoundException or JsonException or InvalidOperationException)
        {throw new ArgumentException("Invalid partial session package.",e);}
    }
    public SourceBoundMixedSessionCursor Start(SourceBoundEntryRoot root)=>new(_profile,0,false,_entry.Start(root),null,null,null,null);

    public SourceBoundMixedSessionCursor Step(SourceBoundMixedSessionCursor c,InputBits issuer,InputBits receiver)
    {
        ArgumentNullException.ThrowIfNull(c);
        Need(c.Profile==_profile&&!c.Done&&c.Ticks is >=0 and <900,"Invalid partial session cursor.");
        if(c.Entry is {} e)
        {
            Need(c.EntryReceipt==null&&c.Capture==null&&c.Interruption==null&&c.Fall==null&&c.Ticks==e.Inputs.Length/2,"Invalid entry phase shape.");
            var next=_entry.Step(e,issuer,receiver);
            if(next.Captured)return new(_profile,c.Ticks+1,false,null,next,_capture.Start(_entry.CaptureRoot(next)),null,null);
            return c with{Ticks=c.Ticks+1,Entry=next,Done=next.GuardReturned};
        }
        Need(issuer==0&&receiver==0&&c.EntryReceipt!=null,"Unsupported physical input after capture.");
        var receipt=c.EntryReceipt!;var root=_entry.CaptureRoot(receipt);int entryAge=receipt.Inputs.Length/2;
        if(c.Capture is {} b)
        {
            Need(c.Interruption==null&&c.Fall==null&&b.Root==root&&c.Ticks==entryAge+b.Age,"Invalid bound phase shape.");
            var next=_capture.Step(b);
            if(next.Interrupted)return new(_profile,c.Ticks+1,false,null,receipt,null,next,_fall.Start(next));
            return c with{Ticks=c.Ticks+1,Capture=next};
        }
        Need(c.Fall!=null&&c.Interruption!=null&&c.Interruption.Root==root&&
            c.Interruption==_capture.ResolveInterruption(root)&&c.Fall.Root==root&&c.Ticks==entryAge+c.Interruption.Age+c.Fall.WallAge,"Invalid fall phase shape or interruption receipt.");
        var wake=_fall.Step(c.Fall!);
        return c with{Ticks=c.Ticks+1,Fall=wake,Done=wake.Control};
    }
}
