using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Explicit two-bank route admission. Semantic owner order is independent of physical seats.
/// This bounded profile is not a general roster or arbitrary matchup loader.</summary>
public static class SourceAdmittedMixedRouteProgram
{
    private const string Manifest="d059db539ce978672c1be1ced47af6696f9fc1a0dd6de722042358defaf857bd";
    private const string Issuer="1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4";
    private const string Receiver="f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2";
    private static readonly string[] Products=["battle","root","motion","mixed","peer","session","roll","match","knockout","victory",
        "jump","air","owned_ko","peer_victory","commands","normals","crouch","special","grapple","recovery","throw","flight","landing",
        "exchange","attack","receiver","borrow-0","borrow-globals","body"];
    private static string Digest(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static void Need(bool okay,string reason){if(!okay)throw new ArgumentException(reason);}

    // The separate return type keeps partial physical sessions out of the
    // certified battle-host path. Both loaders enforce ordered bank identity.
    public static SourceBoundMixedSessionProgram LoadPartialBoundSession(string directory,string expectedIssuer,string expectedReceiver)
        => SourceBoundMixedSessionProgram.Load(directory,expectedIssuer,expectedReceiver);

    public static SourceActualNeutralProgram Load(string directory,string expectedIssuer,string expectedReceiver)
    {
        Need(!string.IsNullOrWhiteSpace(directory)&&expectedIssuer==Issuer&&expectedReceiver==Receiver,"Unproved ordered source owners.");
        try
        {
            var root=new DirectoryInfo(Path.GetFullPath(directory));
            Need(root.Exists&&!root.Attributes.HasFlag(FileAttributes.ReparsePoint),"Source package directory not admitted.");
            var entries=root.EnumerateFileSystemInfos().ToArray();
            Need(entries.Select(e=>e.Name).Order(StringComparer.Ordinal).SequenceEqual(Products.Select(n=>n+".json").Append("manifest.json").Order(StringComparer.Ordinal))&&
                entries.All(e=>e is FileInfo&&!e.Attributes.HasFlag(FileAttributes.ReparsePoint)),"Unexpected mixed source package inventory.");
            byte[] Read(string name)
            {
                var f=new FileInfo(Path.Combine(root.FullName,name));
                Need(f.Length is >0 and <=2*1024*1024,"Mixed source package member outside size limit.");
                return File.ReadAllBytes(f.FullName);
            }
            var manifest=Read("manifest.json");
            Need(Digest(manifest)==Manifest,"Mixed source profile is not admitted.");
            using var doc=JsonDocument.Parse(manifest);var row=doc.RootElement;
            var archives=row.GetProperty("archives");
            Need(row.GetProperty("schema").GetString()=="source-admitted-route-v2"&&
                row.GetProperty("profile").GetString()=="zero-krizalid-ground-contact"&&row.GetProperty("host").GetString()=="mixed-owned-battle"&&
                archives.GetProperty("issuer").GetString()==expectedIssuer&&archives.GetProperty("receiver").GetString()==expectedReceiver&&
                !row.GetProperty("wholeRole").GetBoolean()&&!row.GetProperty("formalRoster").GetBoolean(),"Invalid mixed route scope.");
            var pins=row.GetProperty("products");
            var products=Products.ToDictionary(n=>n,n=>Read(n+".json"),StringComparer.Ordinal);
            foreach(var item in products)Need(Digest(item.Value)==pins.GetProperty(item.Key+".json").GetString(),"Mixed source package member mismatch.");
            var f=Products.Select(n=>products[n]).ToArray();
            return SourceActualNeutralProgram.ParseGroundGenericBorrowedSession(f[0],f[1],f[2],f[3],f[4],f[5],f[6],f[7],f[8],f[9],f[10],f[11],f[12],f[13],f[14],f[15],f[16],
                f[17],f[18],f[19],f[20],f[21],f[22],f[23],f[24],f[25],f[26],f[27],f[28]);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException)
        {throw new ArgumentException("Invalid mixed source package.",ex);}
    }
}
