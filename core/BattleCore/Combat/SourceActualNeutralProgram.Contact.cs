using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

// Receipt of geometry at the native pre-collision/animation-tick boundary.
// This is deliberately not a settled AttackContact or a transferable hit result.
public sealed record SourceActualContactBoundary(int Frame,int Attacker,int Defender,int SourceSite,int AttackElement,
    int HurtElement,int AttackBox,int HurtBox,float OverlapX,float OverlapY,string SourceOwner,string HitDefPayloadSha256)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ReceiverOwner {get;init;}
}
public sealed class SourceActualContactBoundaryException(SourceActualContactBoundary receipt)
    : ArgumentException("Actual source collision reached its not-yet-linked hit settlement boundary.")
{
    public SourceActualContactBoundary Receipt {get;}=receipt;
}

public sealed partial class SourceActualNeutralProgram
{
    private sealed record LocalBox(int L,int T,int R,int B);
    private sealed record ContactAir(int[] Durations,LocalBox[][] Attack,LocalBox[][] Hurt);
    private string _contactPayloadSha="";
    private bool _sizeDisjoint;
    private readonly Dictionary<int,ContactAir> _contactAir=[];
    internal bool HasContactGeometry=>_contactAir.Count!=0;
    private void ParseContactGeometry(JsonElement geometry)
    {
        if(geometry.GetProperty("systemSha256").GetString()!="cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1")
            throw new ArgumentException("Unproved native collision implementation.");
        if(geometry.TryGetProperty("sizeDisjoint",out var size))
        {
            if(AttackState!=201&&!HasQuietContact||size.GetProperty("charSha256").GetString()!="57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed"||
                size.GetProperty("front").GetInt32()!=SourceFront||size.GetProperty("back").GetInt32()!=SourceBack||
                size.GetProperty("height").GetInt32() is <1 or >300||!Hash(size.GetProperty("ownerSha256").GetString()))
                throw new ArgumentException("Unproved native standing size.");
            _sizeDisjoint=true;
        }
        if((AttackState==201||HasQuietContact)&&!_sizeDisjoint)throw new ArgumentException("Near normal without standing size proof.");
        _sessionWalk=geometry.TryGetProperty("sessionWalk",out var walk)&&walk.GetBoolean();
        foreach(var a in geometry.GetProperty("actions").EnumerateArray())
        {
            int id=a.GetProperty("action").GetInt32();
            int[] durations=a.GetProperty("durations").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            if((id!=0&&id!=AttackState&&!(_sessionWalk&&id is 20 or 21))||durations.Length is <1 or >128||durations.Any(v=>v is <1 or >600)||
                durations.Sum()!=Duration(id)||id==AttackState&&!durations.SequenceEqual(_attackDurations))
                throw new ArgumentException("Unproved contact AIR timing.");
            LocalBox[][] Boxes(string key)=>a.GetProperty(key).EnumerateArray().Select(frame=>frame.EnumerateArray().Select(box=>
            {
                int[] v=box.EnumerateArray().Select(x=>x.GetInt32()).ToArray();
                if(v.Length!=4||v.Any(x=>x is < -300 or >300)||v[0]>=v[2]||v[1]>=v[3])throw new ArgumentException("Unproved collision rectangle.");
                return new LocalBox(v[0],v[1],v[2],v[3]);
            }).ToArray()).ToArray();
            var attacks=Boxes("attack");var hurts=Boxes("hurt");
            if(attacks.Length!=durations.Length||hurts.Length!=durations.Length||hurts.Any(x=>x.Length is <1 or >32)||
                attacks.Any(x=>x.Length>32)||id!=AttackState&&attacks.Any(x=>x.Length!=0)||!_contactAir.TryAdd(id,new(durations,attacks,hurts)))
                throw new ArgumentException("Unproved contact AIR ownership.");
        }
        if(_contactAir.Count!=(_sessionWalk?4:2)||!_contactAir[AttackState].Attack.Any(x=>x.Length>0))throw new ArgumentException("Incomplete contact AIR.");
    }
    internal int MinimumActualGap=>_sizeDisjoint?2*SourceFront+1:HasContactGeometry?72:80;
    private void RequireStationaryContact(SourceActualNeutralFrame a,SourceActualNeutralFrame b,HashSet<string> x,HashSet<string> y)
    {
        if(!HasContactGeometry)return;
        if(HasContactSession&&a.Attack==null&&b.Attack==null&&!x.Contains(AttackEdge)&&!y.Contains(AttackEdge))
        {
            if(new[]{a,b}.Any(f=>f.State is not(0 or 20)||!_contactAir.ContainsKey(f.Animation))||
                x.Concat(y).Any(s=>s is not("holdfwd" or "holdback")))
                throw new ArgumentException("Unproved actual session walk scope.");
            return;
        }
        if(new[]{a,b}.Any(f=>f.State!=0&&f.State!=AttackState||f.Animation!=f.State||F(f.VelocityX)!=0)||
            x.Concat(y).Any(s=>s!=AttackEdge&&s!=AttackHold)||
            (a.Attack is not null||x.Contains(AttackEdge))&&(b.Attack is not null||y.Contains(AttackEdge)))
            throw new ArgumentException("Unproved moving, guard or trade contact scope.");
    }
    // actionRun commits CurrentFrame before collision detection; tick() advances
    // animation afterwards. The source-step cursor is the next AIR tick.
    private int ContactElement(SourceActualNeutralFrame f)=>ContactElement(f,_contactAir[f.Animation]);
    private static int ContactElement(SourceActualNeutralFrame f,ContactAir a)
    {
        int tick=f.AirTime-1;
        for(int i=0;i<a.Durations.Length;i++){if(tick<a.Durations[i]&&tick>=0)return i;tick-=a.Durations[i];}
        throw new ArgumentException("Unproved contact element cursor.");
    }
    private static (float Left,float Right,float Top,float Bottom) World(LocalBox box,SourceActualNeutralFrame f)
    {
        float x=F(f.PositionX);
        return(f.Facing==1?x+box.L:x-box.R,f.Facing==1?x+box.R:x-box.L,box.T,box.B);
    }
    private static (float X,float Y) Overlap(LocalBox a,SourceActualNeutralFrame af,LocalBox b,SourceActualNeutralFrame bf)
    {
        var x=World(a,af);var y=World(b,bf);
        return(Math.Min(x.Right,y.Right)-Math.Max(x.Left,y.Left),Math.Min(x.Bottom,y.Bottom)-Math.Max(x.Top,y.Top));
    }
    private SourceActualContactBoundary? FindContactBoundary(SourceActualNeutralFrame a,SourceActualNeutralFrame b,int frame)
    {
        if(!HasContactGeometry)return null;
        int ai=ContactElement(a),bi=ContactElement(b);
        var aa=_contactAir[a.Animation];var bb=_contactAir[b.Animation];
        // Native pushDetection checks the standing size boxes first.
        // In the explicit disjoint-size domain, overlapping AIR hurt
        // rectangles cannot cause player push by themselves.
        if(_sizeDisjoint&&F(b.PositionX)-F(a.PositionX)<MinimumActualGap)
            throw new ArgumentException("Unproved overlapping native size boxes.");
        if(!_sizeDisjoint&&aa.Hurt[ai].Any(x=>bb.Hurt[bi].Any(y=>{var o=Overlap(x,a,y,b);return o.X>=0&&o.Y>=0;})))
            throw new ArgumentException("Unproved player push scope.");
        if(a.Attack?.HitDefActive==true)return Contact(a,b,aa,bb,ai,bi,0);
        if(b.Attack?.HitDefActive==true)return Contact(b,a,bb,aa,bi,ai,1);
        return null;
        SourceActualContactBoundary? Contact(SourceActualNeutralFrame from,SourceActualNeutralFrame to,ContactAir fromAir,ContactAir toAir,int e,int h,int seat)
        {
            if(to.State!=0)throw new ArgumentException("Unproved receiver state.");
            var attack=fromAir.Attack[e];var hurt=toAir.Hurt[h];
            for(int i=0;i<attack.Length;i++)for(int j=0;j<hurt.Length;j++)
            {
                var o=Overlap(attack[i],from,hurt[j],to);
                // Native RectIntersectAABB includes touching edges.
                if(o.X>=0&&o.Y>=0)return new(frame,seat,1-seat,
                    from.Attack!.HitDefSite,e+1,h+1,i,j,o.X,o.Y,_owner,_contactPayloadSha);
            }
            return null;
        }
    }
}
