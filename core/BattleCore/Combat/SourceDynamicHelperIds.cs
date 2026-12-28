using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>SourceId is the script selector latched at birth; InstanceId is a
/// private identity serial. Neither is the authored helper's state number.
/// This bounded identity corpus does not run a helper body.</summary>
public sealed record SourceHelperIdentityInstance(int InstanceId,int SourceId,int OwnerSeat,int RootFighterId,int TargetState,int Site,int BirthBank,int CreatedFrame,string SiteHash);
public sealed record SourceHelperIdentityPool(string Product,int Root0,int Root1,int Frame,int NextInstanceId,IReadOnlyList<SourceHelperIdentityInstance> Instances);
public sealed record SourceHelperIdentityBirth(SourceHelperIdentityPool After,SourceHelperIdentityInstance Instance);

/// <summary>Exact privately generated source ID product, root-selected
/// controller site only. The caller must establish that the creator fired
/// and its fresh owning bank is authoritative. Does not dispatch triggers,
/// determine birth eligibility, evaluate pause, execute a newborn, or
/// replace the existing fixed-ID SourceObjectPlan validation.</summary>
public sealed class SourceDynamicHelperIds
{
    private const string ProductDigest="3965b8d81b9c4eed5209dcd96db6c062e99d8439d85312216ead84018b09d352";
    private const int MaxInstances=128;
    private readonly HashSet<int> _bank;
    private readonly Site[] _sites;
    private sealed record Site(int Index,int Creator,int Target,string Hash,JsonElement Selector,int[] Candidates);
    private SourceDynamicHelperIds(JsonElement d)
    {
        if(d.GetProperty("format").GetInt32()!=1||d.GetProperty("finalLinked").GetBoolean()||
           d.GetProperty("triggerExecutionProven").GetBoolean())
            throw new ArgumentException("Unproved helper identity product.");
        var domain=d.GetProperty("bank");
        if(domain.GetProperty("slot").GetInt32()!=27||
           domain.GetProperty("scope").GetString()!="fresh-own-closed-writer-corpus"||
           domain.GetProperty("runtimeLinked").GetBoolean())
            throw new ArgumentException("Unproved source bank domain.");
        _bank=domain.GetProperty("values").EnumerateArray().Select(e=>e.GetInt32()).ToHashSet();
        _sites=d.GetProperty("sites").EnumerateArray().Select(e=>new Site(e.GetProperty("index").GetInt32(),
            e.GetProperty("creatorState").GetInt32(),e.GetProperty("targetState").GetInt32(),
            e.GetProperty("siteHash").GetString()!,e.GetProperty("selector").Clone(),
            e.GetProperty("candidates").EnumerateArray().Select(x=>x.GetInt32()).ToArray())).ToArray();
        if(_bank.Count!=5||_sites.Length!=14||_sites.Select(s=>s.Hash).Distinct().Count()!=_sites.Length)
            throw new ArgumentException("Unproved site inventory.");
        for(int i=0;i<_sites.Length;i++)
        {
            var site=_sites[i];
            if(site.Index!=i||site.Creator<0&&site.Creator!=-2||site.Target<0||
               !site.Candidates.SequenceEqual(_bank.Select(v=>Evaluate(site.Selector,v)).Distinct().Order())||
               site.Candidates.Any(n=>n<0))
                throw new ArgumentException("Unproved source ID range.");
        }
    }
    public static SourceDynamicHelperIds Parse(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!=ProductDigest)
            throw new ArgumentException("Unproved exact private helper ID product.");
        using var d=JsonDocument.Parse(bytes);return new(d.RootElement);
    }
    private static int Evaluate(JsonElement expr,int bank)
    {
        string kind=expr.GetProperty("kind").GetString()!,value=expr.GetProperty("value").GetString()!;
        var args=expr.GetProperty("args");
        if(kind=="number"&&args.GetArrayLength()==0&&int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out int n))return n;
        if(kind=="call"&&value=="var"&&args.GetArrayLength()==1&&
           args[0].GetProperty("kind").GetString()=="number"&&args[0].GetProperty("value").GetString()=="27")
            return bank;
        if(kind=="binary"&&value=="+"&&args.GetArrayLength()==2)
            return checked(Evaluate(args[0],bank)+Evaluate(args[1],bank));
        throw new ArgumentException("Unproved helper ID expression.");
    }
    private int Root(SourceHelperIdentityPool f,int seat)=>seat switch
    {0=>f.Root0,1=>f.Root1,_=>throw new ArgumentException("Invalid source seat.")};
    private Site Selected(int index)=>index>=0&&index<_sites.Length?_sites[index]:throw new ArgumentException("Unknown creator site.");
    private int Resolve(Site site,int bank)
    {
        if(!_bank.Contains(bank))throw new ArgumentException("Unproved fresh-own identity bank.");
        int n=Evaluate(site.Selector,bank);
        if(!site.Candidates.Contains(n))throw new ArgumentException("Source ID outside candidate range.");
        return n;
    }
    private static IReadOnlyList<SourceHelperIdentityInstance> Frozen(IEnumerable<SourceHelperIdentityInstance> items)=>Array.AsReadOnly(items.ToArray());
    public SourceHelperIdentityPool Start(int r0,int r1)
    {
        var f=new SourceHelperIdentityPool(ProductDigest,r0,r1,0,1,Frozen([]));Validate(f);return f;
    }
    public void Validate(SourceHelperIdentityPool f)
    {
        ArgumentNullException.ThrowIfNull(f);
        if(f.Product!=ProductDigest||f.Root0<0||f.Root1<0||f.Root0==f.Root1||f.Frame<0||f.Frame>=1000000||
           f.NextInstanceId<1||f.Instances is null||f.Instances.Count>MaxInstances)
            throw new ArgumentException("Unproved helper identity snapshot.");
        int prev=0;
        foreach(var i in f.Instances)
        {
            if(i is null||i.InstanceId<=prev||i.InstanceId>=f.NextInstanceId||
               i.OwnerSeat is not(0 or 1)||i.RootFighterId!=Root(f,i.OwnerSeat)||i.CreatedFrame<0||i.CreatedFrame>f.Frame)
                throw new ArgumentException("Invalid helper identity allocation.");
            var s=Selected(i.Site);
            if(i.TargetState!=s.Target||i.SiteHash!=s.Hash||i.SourceId!=Resolve(s,i.BirthBank))
                throw new ArgumentException("Unproved latched birth receipt.");
            prev=i.InstanceId;
        }
    }
    private void ValidateFrame(SourceHelperIdentityPool f,int frame)
    {
        Validate(f);
        if(frame<f.Frame||frame>=1000000)throw new ArgumentException("Invalid source identity frame.");
    }
    public SourceHelperIdentityBirth Birth(SourceHelperIdentityPool f,int seat,int root,int site,int executingState,int bank,int frame)
    {
        ValidateFrame(f,frame);
        var s=Selected(site);
        if(root!=Root(f,seat)||executingState!=s.Creator||f.Instances.Count>=MaxInstances||f.NextInstanceId==int.MaxValue)
            throw new ArgumentException("Unavailable own creator, owner or identity allocation.");
        // Evaluate before publishing the identity. The source bank is the
        // creator's observed slot value, not a shared or later live lookup.
        var i=new SourceHelperIdentityInstance(f.NextInstanceId,Resolve(s,bank),seat,root,s.Target,site,bank,frame,s.Hash);
        var after=f with{Frame=frame,NextInstanceId=f.NextInstanceId+1,Instances=Frozen(f.Instances.Append(i))};
        Validate(after);return new(after,i);
    }
    public SourceHelperIdentityPool Retire(SourceHelperIdentityPool f,int seat,int instance,int frame)
    {
        ValidateFrame(f,frame);_=Root(f,seat);
        if(!f.Instances.Any(i=>i.OwnerSeat==seat&&i.InstanceId==instance))throw new ArgumentException("Missing owned live helper.");
        // The pinned queries skip a DestroySelf helper in the current
        // frame. No native pool storage/slot-reuse timing is modelled here.
        var after=f with{Frame=frame,Instances=Frozen(f.Instances.Where(i=>i.InstanceId!=instance))};
        Validate(after);return after;
    }
    private IEnumerable<SourceHelperIdentityInstance> Matching(SourceHelperIdentityPool f,int seat,int id)
    {
        Validate(f);_=Root(f,seat);
        // Native NumHelper and Helper redirection treat <=0 as "any".
        // The actual individual identity remains distinct even for ID 0.
        return f.Instances.Where(i=>i.OwnerSeat==seat&&(id<=0||i.SourceId==id));
    }
    public int Count(SourceHelperIdentityPool f,int seat,int id)=>Matching(f,seat,id).Count();
    public SourceHelperIdentityInstance? Lookup(SourceHelperIdentityPool f,int seat,int id,int index)
    {
        var matches=Matching(f,seat,id);return index<0?null:matches.Skip(index).FirstOrDefault();
    }
    public bool IsExactId(SourceHelperIdentityPool f,int seat,int instance,int id)
    {
        Validate(f);_=Root(f,seat);
        if(id<0)throw new ArgumentException("Only exact nonnegative ID queries are proved.");
        return f.Instances.Any(i=>i.OwnerSeat==seat&&i.InstanceId==instance&&i.SourceId==id);
    }
}
