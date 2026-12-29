using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public readonly record struct SourceCrouchGeometryRect(float Left,float Top,float Right,float Bottom)
{
    internal SourceCrouchGeometryRect Place(int facing,float x,float y)
    {
        float l=facing<0?-Right:Left,r=facing<0?-Left:Right;
        return new(l+x,Top+y,r+x,Bottom+y);
    }
}
public sealed record SourceCrouchGeometryResult(int AttackDraw,SourceCrouchGeometryRect[] AttackLocal,
    SourceCrouchGeometryRect[] OwnHurt,SourceCrouchGeometryRect[] PeerHurt,bool Overlap,uint OverlapX,uint OverlapY);

/// <summary>Exact separately authenticated 320-coordinate unit-scale AIR geometry.
/// Attack display time is supplied by its owned positive body clock. Opponent
/// display element and both post-motion origins are external; this query never
/// authorizes a contact, HitDef latch, damage, or receiver state.</summary>
public sealed class SourceCrouchGeometry
{
    public const string Fingerprint="73972eb1dc420a2e7b45e6427dcf429f938826bfeef5881b6ad2b9c1000cc215";
    private sealed record Action(int[] Times,SourceCrouchGeometryRect[][] Attack,SourceCrouchGeometryRect[][] Hurt);
    private readonly Dictionary<int,Action> _actions;
    private readonly HashSet<int> _attack,_receiver;
    private SourceCrouchGeometry(Dictionary<int,Action> actions,HashSet<int> attack,HashSet<int> receiver)
    {_actions=actions;_attack=attack;_receiver=receiver;}
    private static void Require(bool condition,string why)=>SourceOrderedActorQueue.Require(condition,why);
    public static SourceCrouchGeometry Parse(byte[] product,string pin)
    {
        Require(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(product)).ToLowerInvariant()==pin,"Unreviewed crouch geometry product");
        using var doc=JsonDocument.Parse(product);var d=doc.RootElement;
        Require(d.GetProperty("format").GetInt32()==1&&d.GetProperty("localcoord").GetInt32()==320&&
            d.GetProperty("scale").EnumerateArray().Select(n=>n.GetInt32()).SequenceEqual(new[]{1,1})&&
            d.GetProperty("geometryOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign geometry product");
        var attacks=d.GetProperty("attackActions").EnumerateArray().Select(n=>n.GetInt32()).ToHashSet();
        var receivers=d.GetProperty("receiverActions").EnumerateArray().Select(n=>n.GetInt32()).ToHashSet();
        Require(attacks.SetEquals(new[]{400,410,430,440})&&receivers.Count==17,"Unproved action domain");
        SourceCrouchGeometryRect[][] Rects(JsonElement row,string key)=>row.GetProperty(key).EnumerateArray().Select(frame=>
            frame.EnumerateArray().Select(r=>{
                var v=r.EnumerateArray().Select(x=>x.GetSingle()).ToArray();
                Require(v.Length==4&&v.All(float.IsFinite)&&v[0]<v[2]&&v[1]<v[3],"Unproved original rectangle");
                return new SourceCrouchGeometryRect(v[0],v[1],v[2],v[3]);
            }).ToArray()).ToArray();
        var actions=new Dictionary<int,Action>();
        foreach(var p in d.GetProperty("actions").EnumerateObject())
        {
            int id=int.Parse(p.Name,System.Globalization.CultureInfo.InvariantCulture);
            var times=p.Value.GetProperty("times").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            var a=Rects(p.Value,"attack");var h=Rects(p.Value,"hurt");
            Require(times.Length>0&&times.Length==a.Length&&times.Length==h.Length&&
                times.Select((t,i)=>(t,i)).All(z=>z.t>0||z.i==times.Length-1&&z.t==-1)&&
                (!attacks.Contains(id)||times.All(t=>t>0)),"Unproved AIR time/geometry");
            actions.Add(id,new(times,a,h));
        }
        Require(actions.Keys.ToHashSet().SetEquals(attacks.Concat(receivers)),"Missing source geometry action");
        return new(actions,attacks,receivers);
    }
    private static int Draw(Action action,int time)
    {
        Require(time>=0,"Negative authored attack display time");
        for(int i=0;i<action.Times.Length;i++)
        {
            int duration=action.Times[i];
            if(time<duration)return i;
            time-=duration;
        }
        throw new ArgumentException("Unproved finite attack display time");
    }
    public SourceCrouchGeometryResult Probe(int attackAnim,int attackAir,int peerAnim,int peerDraw,
        int attackFacing,int peerFacing,float attackX,float attackY,float peerX,float peerY)
    {
        static bool Valid(float x)=>float.IsFinite(x)&&MathF.Abs(x)<=10000;
        Require(_attack.Contains(attackAnim)&&_receiver.Contains(peerAnim)&&attackFacing is -1 or 1&&peerFacing is -1 or 1&&
            Valid(attackX)&&Valid(attackY)&&Valid(peerX)&&Valid(peerY),"Unproved geometry action, facing or world origin");
        var a=_actions[attackAnim];var p=_actions[peerAnim];
        Require(peerDraw>=0&&peerDraw<p.Times.Length,"Unproved external displayed receiver frame");
        int draw=Draw(a,attackAir);
        var attack=a.Attack[draw];var own=a.Hurt[draw];var peer=p.Hurt[peerDraw];
        bool overlap=false;float x=0,y=0;
        foreach(var hit in attack)
        {
            var aw=hit.Place(attackFacing,attackX,attackY);
            foreach(var hurt in peer)
            {
                var hw=hurt.Place(peerFacing,peerX,peerY);
                float dx=MathF.Min(aw.Right,hw.Right)-MathF.Max(aw.Left,hw.Left);
                float dy=MathF.Min(aw.Bottom,hw.Bottom)-MathF.Max(aw.Top,hw.Top);
                if(dx>=0&&dy>=0){overlap=true;x=dx;y=dy;break;}
            }
            if(overlap)break;
        }
        return new(draw,attack.ToArray(),own.ToArray(),peer.ToArray(),overlap,
            BitConverter.SingleToUInt32Bits(x),BitConverter.SingleToUInt32Bits(y));
    }
}
