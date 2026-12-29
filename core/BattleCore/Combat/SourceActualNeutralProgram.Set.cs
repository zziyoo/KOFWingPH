using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // A closed set shares identity and prior history; the per-attack
    // source programs are immutable after construction. No mutable current
    // profile is changed by Step, so replay/concurrent simulations agree.
    private IReadOnlyDictionary<int,SourceActualNeutralProgram>? _profiles;
    private int _quietNearThreshold;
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
        if(f.Pursuit is {Choice.State:201} chase && f.State==201 && !HasQuietSource)return PursuitBody(chase);
        if(_profiles is null)return this;
        if(f.Hit is {} hit)return ForSite(hit.Boundary.SourceSite);
        if(f.Attack!=null&&_profiles.TryGetValue(f.State,out var p))return p;
        return _profiles[200];
    }
    private static SourceActualNeutralProgram ParseSet(JsonElement doc)
    {
        if(doc.GetProperty("actualNormalSet").GetString() is "quiet-near-far-recovery-v1" or "quiet-near-far-session-v1")return ParseQuietSet(doc);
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

    private static SourceActualNeutralProgram ParseQuietSet(JsonElement doc)
    {
        if(doc.EnumerateObject().Count()!=2)throw new ArgumentException("Unproved quiet set envelope.");
        var variants=doc.GetProperty("profiles").EnumerateArray().ToArray();
        if(variants.Length!=2)throw new ArgumentException("Unproved quiet set inventory.");
        var programs=variants.Select(x=>new SourceActualNeutralProgram(x)).ToArray();
        var far=programs[0];var near=programs[1];
        if(far.AttackState!=200||near.AttackState!=205||far.HasQuietNear||!near.HasQuietNear||
            programs.Any(p=>!p.HasQuietRecovery||!p.HasContactRecovery||p.HasContactSession!=(doc.GetProperty("actualNormalSet").GetString()=="quiet-near-far-session-v1")||!p._sizeDisjoint)||
            far._hitSite==near._hitSite)
            throw new ArgumentException("Unproved quiet set profile.");
        bool Equal(JsonElement a,JsonElement b)=>JsonSerializer.SerializeToUtf8Bytes(a).AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(b));
        foreach(string field in new[]{"format","archiveSha256","definitionSha256","charSha256","compilerSha256","bytecodeSha256","version","localcoord","airSha256","commands","walk","dependencyClosed","finalLinked"})
            if(!Equal(variants[0].GetProperty(field),variants[1].GetProperty(field)))throw new ArgumentException("Quiet set source mismatch.");
        var q=variants[0].GetProperty("quietInput");var nq=variants[1].GetProperty("quietInput");
        if(q.EnumerateObject().Count()!=nq.EnumerateObject().Count()||q.EnumerateObject().Any(x=>x.Name!="scope"&&(!nq.TryGetProperty(x.Name,out var other)||!Equal(x.Value,other))))
            throw new ArgumentException("Quiet set common input mismatch.");
        foreach(int id in new[]{-3,-2,-1})
        {
            var a=variants[0].GetProperty("states").EnumerateArray().Single(x=>x.GetProperty("state").GetInt32()==id);
            var b=variants[1].GetProperty("states").EnumerateArray().Single(x=>x.GetProperty("state").GetInt32()==id);
            if(!Equal(a,b))throw new ArgumentException("Quiet set common source mismatch.");
        }
        var fa=variants[0].GetProperty("normalAttack");var na=variants[1].GetProperty("normalAttack");
        foreach(string field in new[]{"quietFrames","commands","ownSoundProof","animationSourceSha256","versionSourceSha256","settlement"})
            if(!Equal(fa.GetProperty(field),na.GetProperty(field)))throw new ArgumentException("Quiet set common attack proof mismatch.");
        var fg=fa.GetProperty("contactGeometry");var ng=na.GetProperty("contactGeometry");
        foreach(string field in new[]{"systemSha256","sizeDisjoint"})
            if(!Equal(fg.GetProperty(field),ng.GetProperty(field)))throw new ArgumentException("Quiet set size proof mismatch.");
        foreach(int id in far.HasQuietSession?new[]{0,20,21}:new[]{0})if(!Equal(fg.GetProperty("actions").EnumerateArray().Single(x=>x.GetProperty("action").GetInt32()==id),
                  ng.GetProperty("actions").EnumerateArray().Single(x=>x.GetProperty("action").GetInt32()==id)))
            throw new ArgumentException("Quiet set common AIR mismatch.");
        // The selected near predicate is taken from the actual ordered
        // source. Other trigger gates still run in the source interpreter.
        JsonElement Site(int target)=>far._states[-1].EnumerateArray().Single(c=>c.GetProperty("kind").GetString()=="changestate"&&
            c.GetProperty("effect").ValueKind==JsonValueKind.Object&&c.GetProperty("effect").TryGetProperty("value",out var v)&&v.GetInt32()==target);
        var nearSite=Site(205);var farSite=Site(200);
        var predicate=nearSite.GetProperty("all").EnumerateArray().Single(e=>e.GetProperty("kind").GetString()=="binary"&&
            e.GetProperty("value").GetString()=="<"&&e.GetProperty("args").GetArrayLength()==2&&
            e.GetProperty("args")[0].GetProperty("kind").GetString()=="symbol"&&e.GetProperty("args")[0].GetProperty("value").GetString()=="p2bodydist x");
        var number=predicate.GetProperty("args")[1];
        if(number.GetProperty("kind").GetString()!="number"||!int.TryParse(number.GetProperty("value").GetString(),out int threshold)||threshold is <1 or >120||
            nearSite.GetProperty("line").GetInt32()>=farSite.GetProperty("line").GetInt32())
            throw new ArgumentException("Unproved quiet near selector.");
        string owner=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(doc)));
        var profiles=new System.Collections.ObjectModel.ReadOnlyDictionary<int,SourceActualNeutralProgram>(programs.ToDictionary(x=>x.AttackState));
        foreach(var profile in programs){profile._owner=owner;profile._profiles=profiles;profile._quietNearThreshold=threshold;}
        return far;
    }

    public SourceActualNeutralStep Step(SourceActualNeutralPair pair,IEnumerable<string> p1Commands,IEnumerable<string> p2Commands)
    {
        if(PublicBirth!=null)throw new ArgumentException("Mixed opening requires both physical actors.");
        if(HasOwnedRoot)throw new ArgumentException("Owned globals require the physical battle host.");
        if(_profiles is null)return StepSingle(pair,p1Commands,p2Commands);
        var a=p1Commands.ToArray();var b=p2Commands.ToArray();
        if((pair.P1.Hit??pair.P2.Hit) is {Clock.Reaction.TerminalRequested:true} completed)
            pair=ForSite(completed.Boundary.SourceSite).RetireIfComplete(pair);
        var named=a.Concat(b).Where(s=>HasQuietAttack?s is "x" or "holdx":s is "x" or "hold_x" or "a" or "hold_a")
            .Select(s=>s is "x" or "hold_x" or "holdx"?200:230).Distinct().ToArray();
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
        if(active!=null&&named.Length!=0&&(active.AttackState is 201 or 205?200:active.AttackState)!=named[0])
            throw new ArgumentException("Unproved active normal profile switch.");
        int selected=named.Length==0?200:named[0];
        if(active is null&&selected==200&&named.Length!=0&&_profiles.ContainsKey(201)&&
            (int)(F(pair.P2.PositionX)-F(pair.P1.PositionX)-2*SourceFront)<=18)selected=201;
        if(active is null&&selected==200&&named.Length!=0&&HasQuietAttack&&_profiles.ContainsKey(205)&&
            (int)(F(pair.P2.PositionX)-F(pair.P1.PositionX)-2*SourceFront)<_quietNearThreshold)selected=205;
        return (active??_profiles[selected]).StepSingle(pair,a,b);
    }
}
