using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // A closed set shares identity and prior history; the per-attack
    // source programs are immutable after construction. No mutable current
    // profile is changed by Step, so replay/concurrent simulations agree.
    private IReadOnlyDictionary<int,SourceActualNeutralProgram>? _profiles;
    internal bool HasNormalSet=>_profiles is not null;
    internal bool IsAttackState(int state)=>_profiles?.ContainsKey(state)??(state==AttackState);
    internal int AttackStateForSite(int site)=>ForSite(site).AttackState;
    private SourceActualNeutralProgram ForSite(int site)
    {
        if(_profiles is null)return this;
        return _profiles.Values.SingleOrDefault(p=>p._hitSite==site)??
            throw new ArgumentException("Unknown actual normal contact site.");
    }
    private SourceActualNeutralProgram ForRoot(SourceActualNeutralFrame f)
    {
        if(_profiles is null)return this;
        if(f.Hit is {} hit)return ForSite(hit.Boundary.SourceSite);
        if(f.Attack!=null&&_profiles.TryGetValue(f.State,out var p))return p;
        return _profiles[200];
    }
    private static SourceActualNeutralProgram ParseSet(JsonElement doc)
    {
        bool near=doc.GetProperty("actualNormalSet").GetString()=="two-far-one-near-session-v1";
        if(doc.EnumerateObject().Count()!=2||!near&&doc.GetProperty("actualNormalSet").GetString()!="two-far-normal-session-v1")
            throw new ArgumentException("Unknown actual normal set.");
        var variants=doc.GetProperty("profiles").EnumerateArray().ToArray();
        if(variants.Length!=(near?3:2))throw new ArgumentException("Incomplete original normal set.");
        var programs=variants.Select(x=>new SourceActualNeutralProgram(x)).ToArray();
        var p=programs[0];
        if(!programs.Select(x=>x.AttackState).SequenceEqual(near?new[]{200,230,201}:new[]{200,230})||
            programs.Any(x=>!x.HasContactSession)||programs.Select(x=>x._hitSite).Distinct().Count()!=programs.Length||
            near&&!programs[2]._sizeDisjoint)
            throw new ArgumentException("Unproved actual normal set profile.");
        // Use complete canonical common source evidence, not just the
        // character's display name or numeric state ids.
        bool Equal(JsonElement a,JsonElement b)=>JsonSerializer.SerializeToUtf8Bytes(a).AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(b));
        for(int i=1;i<variants.Length;i++)
        {
            foreach(string field in new[]{"format","archiveSha256","definitionSha256","charSha256","compilerSha256","bytecodeSha256","version",
                "localcoord","airSha256","commands","walk","horizontalInput","dependencyClosed","finalLinked"})
                if(!Equal(variants[0].GetProperty(field),variants[i].GetProperty(field)))
                    throw new ArgumentException("Actual normal set source mismatch.");
            foreach(int id in new[]{-3,-2,-1,0})
            {
                var a=variants[0].GetProperty("states").EnumerateArray().Single(x=>x.GetProperty("state").GetInt32()==id);
                var b=variants[i].GetProperty("states").EnumerateArray().Single(x=>x.GetProperty("state").GetInt32()==id);
                if(!Equal(a,b))throw new ArgumentException("Actual normal set global body mismatch.");
            }
            foreach(string field in new[]{"groundHit","constantsSha256","multipliers","attack","defence","standFriction","crouchFriction","recoveryScope","sessionScope"})
                if(!Equal(variants[0].GetProperty("normalAttack").GetProperty("settlement").GetProperty(field),
                    variants[i].GetProperty("normalAttack").GetProperty("settlement").GetProperty(field)))
                    throw new ArgumentException("Actual normal set receiver proof mismatch.");
            foreach(int id in new[]{0,20,21})
            {
                var a=variants[0].GetProperty("normalAttack").GetProperty("contactGeometry").GetProperty("actions").EnumerateArray().Single(x=>x.GetProperty("action").GetInt32()==id);
                var b=variants[i].GetProperty("normalAttack").GetProperty("contactGeometry").GetProperty("actions").EnumerateArray().Single(x=>x.GetProperty("action").GetInt32()==id);
                if(!Equal(a,b))throw new ArgumentException("Actual normal set common AIR mismatch.");
            }
        }
        string owner=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(doc)));
        var profiles=new System.Collections.ObjectModel.ReadOnlyDictionary<int,SourceActualNeutralProgram>(
            programs.ToDictionary(x=>x.AttackState));
        foreach(var profile in programs){profile._owner=owner;profile._profiles=profiles;if(near)profile._sizeDisjoint=true;}
        return p;
    }

    public SourceActualNeutralStep Step(SourceActualNeutralPair pair,IEnumerable<string> p1Commands,IEnumerable<string> p2Commands)
    {
        if(_profiles is null)return StepSingle(pair,p1Commands,p2Commands);
        var a=p1Commands.ToArray();var b=p2Commands.ToArray();
        if((pair.P1.Hit??pair.P2.Hit) is {Clock.Reaction.TerminalRequested:true} completed)
            pair=ForSite(completed.Boundary.SourceSite).RetireIfComplete(pair);
        var named=a.Concat(b).Where(s=>s is "x" or "hold_x" or "a" or "hold_a")
            .Select(s=>s is "x" or "hold_x"?200:230).Distinct().ToArray();
        if(named.Length>1)throw new ArgumentException("Competing actual normal profiles.");
        SourceActualNeutralProgram? active=null;
        if((pair.P1.Hit??pair.P2.Hit) is {} hit)active=ForSite(hit.Boundary.SourceSite);
        foreach(var f in new[]{pair.P1,pair.P2})
            if(f.Attack!=null)
            {
                if(!_profiles.TryGetValue(f.State,out var body)||active!=null&&active!=body)
                    throw new ArgumentException("Actual normal set active owner drift.");
                active=body;
            }
        if(active!=null&&named.Length!=0&&(active.AttackState==201?200:active.AttackState)!=named[0])
            throw new ArgumentException("Unproved active normal profile switch.");
        int selected=named.Length==0?200:named[0];
        if(active is null&&selected==200&&named.Length!=0&&_profiles.ContainsKey(201)&&
            (int)(F(pair.P2.PositionX)-F(pair.P1.PositionX)-2*SourceFront)<=18)selected=201;
        return (active??_profiles[selected]).StepSingle(pair,a,b);
    }
}
