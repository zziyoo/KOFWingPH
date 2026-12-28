using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public readonly record struct SourceRugalGeometryProbe(bool Hit,uint OverlapX,uint OverlapY);

/// <summary>Exact original normal AIR geometry against the observed quiet standing peer.
/// Includes the original point collision boxes and native inclusive overlap semantics.
/// This is a geometry query, not a HitDef latch, contact scheduler or settlement.</summary>
public sealed class SourceRugalNormalGeometry
{
    private const string Digest="569f739191413d1ea28bbfb3b383102fce2988bd42e307c9b5cd84344ca025b1";
    private readonly record struct Rect(float L,float T,float R,float B)
    {
        internal Rect Mirror()=>new(-R,T,-L,B);
        internal Rect Shift(float x)=>new(L+x,T,R+x,B);
        internal Rect Normalize()=>new(MathF.Min(L,R),MathF.Min(T,B),MathF.Max(L,R),MathF.Max(T,B));
    }
    private readonly Dictionary<int,Rect[][]> _states;
    private readonly Rect[] _hurt;
    private readonly Dictionary<int,int[]> _durations;
    private static Rect Read(JsonElement element)
    {
        var a=element.EnumerateArray().Select(x=>x.GetSingle()).ToArray();
        return new(a[0],a[1],a[2],a[3]);
    }
    private SourceRugalNormalGeometry(JsonElement root)
    {
        _hurt=root.GetProperty("hurt").EnumerateArray().Select(Read).ToArray();
        _durations=root.GetProperty("states").EnumerateArray().ToDictionary(s=>s.GetProperty("state").GetInt32(),s=>s.GetProperty("durations").EnumerateArray().Select(x=>x.GetInt32()).ToArray());
        _states=root.GetProperty("states").EnumerateArray().ToDictionary(s=>s.GetProperty("state").GetInt32(),
            s=>s.GetProperty("boxes").EnumerateArray().Select(b=>b.EnumerateArray().Select(Read).ToArray()).ToArray());
    }
    public static SourceRugalNormalGeometry Parse(byte[] product)
    {
        if(Convert.ToHexString(SHA256.HashData(product)).ToLowerInvariant()!=Digest)
            throw new ArgumentException("Unproved normal geometry product.");
        using var doc=JsonDocument.Parse(product);
        return new(doc.RootElement);
    }
    internal (int Element,int Attack,int Hurt,SourceRugalGeometryProbe Geometry)? FirstAt(int state,int displayedTick,int face,float gap)
    {
        if(!_durations.TryGetValue(state,out var times)||displayedTick<0||displayedTick>=times.Sum())
            throw new ArgumentException("Unproved displayed normal clock.");
        int element=1;
        while(displayedTick>=times[element-1])displayedTick-=times[element++-1];
        for(int a=0;a<_states[state][element-1].Length;a++)for(int h=0;h<_hurt.Length;h++)
        {
            var result=Probe(state,element,a,h,face,gap);
            if(result.Hit)return(element,a,h,result);
        }
        return null;
    }
    public SourceRugalGeometryProbe Probe(int state,int element,int attack,int hurt,int face,float gap)
    {
        if(face is not(-1 or 1)||!float.IsFinite(gap)||gap is <-400 or >400||
           !_states.TryGetValue(state,out var frames)||element<1||element>frames.Length||
           attack<0||attack>=frames[element-1].Length||hurt<0||hurt>=_hurt.Length)
            throw new ArgumentException("Unproved normal geometry coordinates or source indices.");
        Rect a=frames[element-1][attack], h=_hurt[hurt];
        if(face<0)a=a.Mirror();else h=h.Mirror();
        h=h.Shift(gap*face);
        a=a.Normalize();h=h.Normalize();
        float x=MathF.Min(a.R,h.R)-MathF.Max(a.L,h.L);
        float y=MathF.Min(a.B,h.B)-MathF.Max(a.T,h.T);
        if(x==0&&(a.L==a.R||h.L==h.R))
        {
            float ha=(a.R-a.L)*.5f, hh=(h.R-h.L)*.5f;
            float ca=(a.L+a.R)*.5f, ch=(h.L+h.R)*.5f;
            x=(ha+hh)-MathF.Abs(ca-ch);
        }
        if(y==0&&(a.T==a.B||h.T==h.B))
        {
            float ha=(a.B-a.T)*.5f, hh=(h.B-h.T)*.5f;
            float ca=(a.T+a.B)*.5f, ch=(h.T+h.B)*.5f;
            y=(ha+hh)-MathF.Abs(ca-ch);
        }
        return x>=0&&y>=0?new(true,BitConverter.SingleToUInt32Bits(x),BitConverter.SingleToUInt32Bits(y)):new(false,0,0);
    }
}
