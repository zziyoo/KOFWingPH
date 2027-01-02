using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using NewKOF.BattleCore.Combat;

namespace NewKOF.Game;

/// <summary>External data index; imported roles do not masquerade as legacy FighterDefinition.</summary>
internal sealed class ImportedRosterCatalog
{
    internal sealed record Entry(string Id,string DisplayName,string DisplayNameZh,string Archive,
        string DefinitionSource,string BankManifestSha256,string ArtManifestSha256,
        IReadOnlyDictionary<string,string> Atlases);
    internal readonly record struct Sprite(int Page,int X,int Y,int Width,int Height,int AxisX,int AxisY);
    internal sealed record Loaded(Entry Entry,SourceUnifiedRootProgram Program,
        IReadOnlyDictionary<(int Group,int Image),Sprite> Sprites,IReadOnlyDictionary<int,ReadOnlyMemory<byte>> Atlases);
    private readonly string _root,_catalogSha;
    private readonly IReadOnlyList<string> _supersedes;
    internal IReadOnlyList<Entry> Entries {get;}
    private ImportedRosterCatalog(string root,IReadOnlyList<Entry> entries,string catalogSha,IReadOnlyList<string> supersedes)
        =>(_root,Entries,_catalogSha,_supersedes)=(root,entries,catalogSha,supersedes);
    // A packaged, explicitly generated upgrade can supersede the exact prior
    // roster index without overwriting the player's files. Custom catalogs win.
    internal static ImportedRosterCatalog? PreferDefault(ImportedRosterCatalog? user,ImportedRosterCatalog? bundled)
    {
        if(user==null)return bundled;
        if(bundled==null||!bundled._supersedes.Contains(user._catalogSha,StringComparer.Ordinal)||user.Entries.Count!=bundled.Entries.Count)return user;
        bool same=user.Entries.Zip(bundled.Entries).All(pair=>
            pair.First.Id==pair.Second.Id&&pair.First.DisplayName==pair.Second.DisplayName&&pair.First.DisplayNameZh==pair.Second.DisplayNameZh&&
            pair.First.Archive==pair.Second.Archive&&pair.First.DefinitionSource==pair.Second.DefinitionSource&&pair.First.ArtManifestSha256==pair.Second.ArtManifestSha256&&
            pair.First.Atlases.OrderBy(p=>p.Key).SequenceEqual(pair.Second.Atlases.OrderBy(p=>p.Key)));
        return same?bundled:user;
    }
    private static readonly string[] Products=["source-command-bank.json","source-ordered-selection.json","source-ordered-negative.json","source-action-bank.json"];
    private static void Need(bool condition,string reason){if(!condition)throw new InvalidDataException(reason);}
    private static string Dig(byte[] data)=>Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
    private static string Str(JsonElement e,string name)=>e.GetProperty(name).GetString()??throw new InvalidDataException("Missing string: "+name);
    private static string Hash(JsonElement e,string name)
    {
        var value=Str(e,name);
        Need(Regex.IsMatch(value,@"\A[0-9a-f]{64}\z"),"Invalid digest: "+name);
        return value;
    }
    private static bool NameValid(string value)=>value.Length is >0 and <=80&&!value.Any(char.IsControl);
    private static byte[] Read(string root,params string[] parts)
    {
        // Catalog entries contain identifiers, never arbitrary file paths.
        // Disallow filesystem indirections inside the chosen imported root.
        string path=root;
        foreach(var part in parts)
        {
            Need(part.Length>0&&part!="."&&part!=".."&&part.IndexOfAny(['/', '\\', ':'])<0,"Invalid data path segment");
            path=Path.Combine(path,part);
            Need((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"Linked imported asset is unsupported.");
        }
        var info=new FileInfo(path);
        Need(info.Length is >0 and <=64*1024*1024,"Invalid imported asset size.");
        using var stream=File.OpenRead(path);
        Need(stream.Length==info.Length,"Imported asset changed during read.");
        byte[] bytes=new byte[(int)stream.Length];stream.ReadExactly(bytes);
        Need(stream.ReadByte()==-1,"Imported asset changed during read.");
        return bytes;
    }
    private static void Verify(byte[] bytes,string digest,string what)=>Need(Dig(bytes)==digest,what+" digest mismatch.");
    internal static ImportedRosterCatalog Open(string dataRoot)
    {
        string root=Path.GetFullPath(dataRoot);
        var raw=Read(root,"imported-roster.json");
        using var json=JsonDocument.Parse(raw);
        var doc=json.RootElement;
        Need(Str(doc,"schema")=="wingph-imported-roster-v1","Unsupported imported roster schema.");
        var list=doc.GetProperty("characters");
        Need(list.GetArrayLength() is >0 and <=256,"Invalid imported roster size.");
        var entries=new List<Entry>();var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var item in list.EnumerateArray())
        {
            var id=Str(item,"id");var name=Str(item,"displayName");var zh=Str(item,"displayNameZh");
            Need(Regex.IsMatch(id,@"\A[a-z0-9][a-z0-9_-]{0,63}\z")&&seen.Add(id),"Invalid or duplicate imported role id.");
            Need(NameValid(name)&&NameValid(zh),"Invalid display name.");
            var pages=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var p in item.GetProperty("atlases").EnumerateObject())
            {
                Need(Regex.IsMatch(p.Name,@"\Aatlas-[0-9]{3}\.png\z")&&int.Parse(p.Name.AsSpan(6,3))<=255,"Invalid atlas id.");
                var d=p.Value.GetString()??"";
                Need(Regex.IsMatch(d,@"\A[0-9a-f]{64}\z")&&pages.TryAdd(p.Name,d),"Invalid or duplicate atlas digest.");
            }
            Need(pages.Count is >0 and <=256,"No atlas pages.");
            entries.Add(new(id,name,zh,Hash(item,"archive"),Hash(item,"definitionSource"),Hash(item,"bankManifestSha256"),Hash(item,"artManifestSha256"),new System.Collections.ObjectModel.ReadOnlyDictionary<string,string>(pages)));
        }
        var supersedes=new List<string>();
        if(doc.TryGetProperty("supersedesCatalogSha256",out var upgrades))
        {
            Need(upgrades.ValueKind==JsonValueKind.Array&&upgrades.GetArrayLength()<=32,"Invalid catalog upgrade list.");
            foreach(var item in upgrades.EnumerateArray())
            {
                var value=item.GetString()??"";
                Need(Regex.IsMatch(value,@"\A[0-9a-f]{64}\z")&&!supersedes.Contains(value),"Invalid catalog upgrade digest.");
                supersedes.Add(value);
            }
        }
        return new(root,entries.AsReadOnly(),Dig(raw),supersedes.AsReadOnly());
    }
    internal Loaded Load(string roleId)
    {
        var entry=Entries.SingleOrDefault(e=>e.Id==roleId)??throw new InvalidDataException("Unknown imported role.");
        byte[] Bank(string name)=>Read(_root,"banks",entry.Id,name);
        byte[] Art(string name)=>Read(_root,"art",entry.Id,name);
        var manifest=Bank("source-unified-root.json");
        var program=SourceUnifiedRootProgram.Parse(manifest,entry.BankManifestSha256,Bank(Products[0]),Bank(Products[1]),Bank(Products[2]),Bank(Products[3]));
        Need(program.Actions.Archive==entry.Archive&&program.Actions.DefinitionSource==entry.DefinitionSource,"Roster points to another source program.");
        var art=Art("manifest.json");Verify(art,entry.ArtManifestSha256,"Visual manifest");
        using var visual=JsonDocument.Parse(art);var src=visual.RootElement.GetProperty("sources");
        Need(Str(src,"zip_sha256")==entry.Archive&&Str(src,"def_sha256")==entry.DefinitionSource,"Visual source owner mismatch.");
        var pages=new Dictionary<int,ReadOnlyMemory<byte>>();var sizes=new Dictionary<int,(int Width,int Height)>();
        long total=0;
        foreach(var item in entry.Atlases)
        {
            int index=int.Parse(item.Key.AsSpan(6,3));var bytes=Art(item.Key);Verify(bytes,item.Value,"Atlas");
            Need(bytes.Length>=24&&bytes.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})&&bytes.AsSpan(12,4).SequenceEqual("IHDR"u8),"Invalid atlas PNG header.");
            int w=BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16,4)),h=BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20,4));
            Need(w is >0 and <=8192&&h is >0 and <=8192,"Invalid PNG atlas dimensions.");
            total+=bytes.Length;Need(total<=256L*1024*1024,"Role atlas memory budget exceeded.");
            sizes.Add(index,(w,h));pages.Add(index,bytes);
        }
        var sprites=new Dictionary<(int,int),Sprite>();var used=new HashSet<int>();
        foreach(var s in visual.RootElement.GetProperty("sprites").EnumerateArray())
        {
            if(!s.TryGetProperty("region",out var r)||r.ValueKind==JsonValueKind.Null)continue;
            int I(string n)=>s.GetProperty(n).GetInt32();int R(string n)=>r.GetProperty(n).GetInt32();
            var page=R("page");Need(sizes.TryGetValue(page,out var size),"Sprite references unlisted atlas.");used.Add(page);
            int x=R("x"),y=R("y"),w=R("w"),h=R("h");
            Need(x>=0&&y>=0&&w>0&&h>0&&(long)x+w<=size.Width&&(long)y+h<=size.Height,"Sprite exceeds atlas extent.");
            // Preserve source SFF first occurrence semantics on duplicate sprite keys.
            sprites.TryAdd((I("group"),I("image")),new(page,x,y,w,h,I("origin_x"),I("origin_y")));
        }
        Need(used.SetEquals(pages.Keys)&&sprites.Count>0,"Unreferenced or missing atlas.");
        return new(entry,program,new System.Collections.ObjectModel.ReadOnlyDictionary<(int,int),Sprite>(sprites),
            new System.Collections.ObjectModel.ReadOnlyDictionary<int,ReadOnlyMemory<byte>>(pages));
    }
}
