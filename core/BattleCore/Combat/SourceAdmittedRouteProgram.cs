using System.Security.Cryptography;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Trusted initial host facts. The physical prefix includes the first
/// active tick, while the receiver remains passive. No later pose or contact
/// notifications are accepted by the route session.</summary>
public sealed record SourceAdmittedRouteEntry(string Archive,int Facing,uint AttackerX,uint ReceiverX,int ReceiverTime,
    string PhysicalPrefix,int AttackerMode,int ReceiverMode,int WakeSysvar,bool AttackerControlledGround,bool ReceiverAlive,
    bool ReceiverQuiet,bool ReceiverEligible,int AttackVar12,int MaxVar,int PauseHelper);

public sealed record SourceAdmittedRouteSnapshot(string PackageIdentity,string RootIdentity,string History,int Frame,
    SourceGroundedFollowupFrame Front,SourceOwnedRecoveryCursor? Tail)
{
    public bool Complete=>Tail?.Owned?.Complete==true;
}

/// <summary>Headless source route admission and raw-input session. Until other
/// profiles are certified, this is not a general character or roster loader.</summary>
public sealed class SourceAdmittedRouteProgram
{
    private const string PowerChargeManifest="e69a8b010b3679de2fa34b95329ffb558fa060c7ddca3dced47c528320a48e38";
    private const string PowerChargeArchive="299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698";
    private static readonly string[] Products=["body.json","chain.json","contact.json","gate.json","launchpair.json","pair.json","wake.json"];
    private readonly SourceGroundedFollowupPair _front;
    private readonly SourceOwnedWakeProgram _wake;
    private sealed record CertifiedRoot(SourceAdmittedRouteEntry Root,int First,string Identity);
    private readonly ConditionalWeakTable<SourceAdmittedRouteSnapshot,CertifiedRoot> _authenticated=new();
    public string Archive {get;}
    public string Identity {get;}
    private static uint B(float x)=>BitConverter.SingleToUInt32Bits(x);
    private static float F(uint x)=>BitConverter.UInt32BitsToSingle(x);
    private static string Digest(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    private static void Need(bool ok,string reason){if(!ok)throw new ArgumentException(reason);}
    private SourceAdmittedRouteProgram(string archive,string identity,SourceGroundedFollowupPair front,SourceOwnedWakeProgram wake)
    {Archive=archive;Identity=identity;_front=front;_wake=wake;}

    public static SourceAdmittedRouteProgram Load(string directory)
    {
        Need(!string.IsNullOrWhiteSpace(directory),"Missing source package directory.");
        try
        {
            var root=new DirectoryInfo(Path.GetFullPath(directory));
            Need(root.Exists&&!root.Attributes.HasFlag(FileAttributes.ReparsePoint),"Source package directory not admitted.");
            var entries=root.EnumerateFileSystemInfos().ToArray();
            Need(entries.Select(e=>e.Name).Order(StringComparer.Ordinal).SequenceEqual(Products.Append("manifest.json").Order(StringComparer.Ordinal))&&
                entries.All(e=>e is FileInfo&&!e.Attributes.HasFlag(FileAttributes.ReparsePoint)),"Unexpected source package inventory.");
            byte[] Read(string name)
            {
                var f=new FileInfo(Path.Combine(root.FullName,name));
                Need(f.Length is >0 and <=2*1024*1024,"Source package member outside size limit.");
                return File.ReadAllBytes(f.FullName);
            }
            byte[] manifest=Read("manifest.json");string identity=Digest(manifest);
            Need(identity==PowerChargeManifest,"Source route profile is not admitted.");
            using var doc=JsonDocument.Parse(manifest);var p=doc.RootElement;
            Need(p.GetProperty("schema").GetString()=="source-admitted-route-v1"&&p.GetProperty("profile").GetString()=="power-charge-chain"&&
                p.GetProperty("archive").GetString()==PowerChargeArchive&&!p.GetProperty("wholeRole").GetBoolean()&&!p.GetProperty("formalRoster").GetBoolean(),
                "Invalid admitted scope.");
            var pins=p.GetProperty("products");
            var products=Products.ToDictionary(x=>x,Read,StringComparer.Ordinal);
            string Pin(string name)=>pins.GetProperty(name).GetString()!;
            foreach(var file in products)Need(Digest(file.Value)==Pin(file.Key),"Source package member digest mismatch.");
            var gate=SourceBorrowedContactGate.Parse(products["gate.json"],Pin("gate.json"),products["pair.json"],products["contact.json"]);
            var front=new SourceGroundedFollowupPair(products["launchpair.json"],Pin("launchpair.json"),products["chain.json"],Pin("chain.json"),B(-160),B(160),gate);
            var wake=SourceOwnedWakeProgram.Parse(products["wake.json"],Pin("wake.json"),products["pair.json"],products["body.json"]);
            return new(PowerChargeArchive,identity,front,wake);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException)
        {throw new ArgumentException("Invalid source package.",ex);}
    }
    private static int[] Decode(string raw,int max,bool permitEmpty)
    {
        Need(raw!=null&&raw.Length%2==0&&raw.Length<=2*max&&(permitEmpty||raw.Length>0),"Invalid physical input history length.");
        byte[] bytes;
        try{bytes=Convert.FromHexString(raw!);}catch(FormatException e){throw new ArgumentException("Invalid physical input history encoding.",e);}
        Need(bytes.All(x=>x<=31)&&Convert.ToHexString(bytes)==raw,"Unsupported or noncanonical raw physical input.");
        return bytes.Select(x=>(int)x).ToArray();
    }
    public SourceAdmittedRouteSession Start(SourceAdmittedRouteEntry root)
    {
        ArgumentNullException.ThrowIfNull(root);
        Need(root.Archive==Archive&&root.Facing is -1 or 1&&root.AttackerMode==2&&root.ReceiverMode==0&&root.WakeSysvar==0&&
            root.AttackerControlledGround&&root.ReceiverAlive&&root.ReceiverQuiet&&root.ReceiverEligible&&
            root.AttackVar12==0&&root.MaxVar==0&&root.PauseHelper==0&&F(root.AttackerX) is >=-160 and <=160&&F(root.ReceiverX) is >=-160 and <=160,
            "Unsupported trusted route root.");
        var prefix=Decode(root.PhysicalPrefix,120,false);
        var initial=_front.Enter(root.Facing,prefix,root.AttackerX,root.ReceiverX,root.ReceiverTime);
        string rootIdentity=Digest(JsonSerializer.SerializeToUtf8Bytes(root));
        var certificate=new CertifiedRoot(root,prefix[^1],rootIdentity);
        var snapshot=new SourceAdmittedRouteSnapshot(Identity,rootIdentity,"",0,initial,null);
        _authenticated.Add(snapshot,certificate);
        return FromCertified(certificate,snapshot);
    }
    private SourceAdmittedRouteSession FromCertified(CertifiedRoot certificate,SourceAdmittedRouteSnapshot snapshot)=>
        new(_front,_wake,certificate.Root,certificate.First,snapshot,next=>_authenticated.Add(next,certificate));

    // Only the exclusive simulation host uses this optimization. Unknown,
    // copied, deserialized or foreign receipt objects still require replay.
    internal SourceAdmittedRouteSession Resume(SourceAdmittedRouteEntry root,SourceAdmittedRouteSnapshot receipt)
    {
        if(_authenticated.TryGetValue(receipt,out var certificate)&&certificate.Root==root&&
            receipt.RootIdentity==certificate.Identity&&receipt.PackageIdentity==Identity)
            return FromCertified(certificate,receipt);
        return Restore(root,receipt);
    }

    public SourceAdmittedRouteSession Restore(SourceAdmittedRouteEntry root,SourceAdmittedRouteSnapshot receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var session=Start(root);
        Need(receipt.PackageIdentity==Identity&&receipt.RootIdentity==session.Snapshot.RootIdentity,"Source route root/package receipt mismatch.");
        int[] input=Decode(receipt.History,600,true);
        Need(receipt.Frame==input.Length,"Source route frame history mismatch.");
        foreach(int raw in input)session.Step(raw,0);
        Need(session.Snapshot==receipt,"Source route replay receipt mismatch.");
        return session;
    }
}

public sealed class SourceAdmittedRouteSession
{
    private readonly SourceGroundedFollowupPair _front;
    private readonly SourceOwnedWakeProgram _wake;
    private readonly SourceAdmittedRouteEntry _root;
    private readonly int _first;
    private readonly Action<SourceAdmittedRouteSnapshot> _certify;
    public SourceAdmittedRouteSnapshot Snapshot {get;private set;}
    internal SourceAdmittedRouteSession(SourceGroundedFollowupPair front,SourceOwnedWakeProgram wake,
        SourceAdmittedRouteEntry root,int first,SourceAdmittedRouteSnapshot snapshot,Action<SourceAdmittedRouteSnapshot> certify)
    {_front=front;_wake=wake;_root=root;_first=first;Snapshot=snapshot;_certify=certify;}

    public SourceAdmittedRouteSnapshot Step(int attackerRaw,int receiverRaw)
    {
        var before=Snapshot;
        if(before.Complete||before.Frame>=600||attackerRaw is <0 or >31||receiverRaw!=0||
            before.Frame==0&&attackerRaw!=_first||before.Tail!=null&&attackerRaw!=0)
            throw new ArgumentException("Input is outside the admitted source session.");
        var front=before.Front;var tail=before.Tail;
        if(tail==null)
        {
            front=_front.Step(front,attackerRaw);
            if(front.Borrowed!=null)tail=_wake.Enter(new(front.Borrowed,_root.ReceiverMode,_root.WakeSysvar));
        }
        else
        {
            if(front.Borrowed==null)throw new ArgumentException("Missing source contact handoff.");
            tail=_wake.Step(new(front.Borrowed,_root.ReceiverMode,_root.WakeSysvar),tail);
        }
        var next=before with{History=before.History+attackerRaw.ToString("X2",System.Globalization.CultureInfo.InvariantCulture),
            Frame=before.Frame+1,Front=front,Tail=tail};
        _certify(next);
        Snapshot=next;
        return next;
    }
}
