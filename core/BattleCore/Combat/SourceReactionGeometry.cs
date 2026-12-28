using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Opt-in exact original Rugal normal Clsn1 against actual Krizalid displayed Clsn2.
/// The host supplies actual element, facing and world collision origins, not sprite offsets.
/// This query neither authorizes HitDef settlement nor advances reaction or animation state.
/// Only unit-scale, unrotated source-root geometry without collision modifiers is certified.</summary>
public sealed class SourceReactionGeometry
{
    private const string Digest = "12b9da572e583e445e30f618dc7566d2e38cf682602682e99062d19d92f6a67f";
    private readonly record struct Rect(float L, float T, float R, float B)
    {
        internal Rect Place(int face,float x,float y)
        {
            var left=face<0?-R:L;
            var right=face<0?-L:R;
            return new(MathF.Min(left+x,right+x),MathF.Min(T+y,B+y),MathF.Max(left+x,right+x),MathF.Max(T+y,B+y));
        }
    }
    private readonly Dictionary<int,Rect[][]> _attack, _reaction;
    private readonly Dictionary<int,int[]> _attackTime,_reactionTime;
    private static Dictionary<int,int[]> ReadDurations(JsonElement rows)=>rows.EnumerateArray().ToDictionary(
        row=>row.GetProperty("action").GetInt32(),row=>row.GetProperty("durations").EnumerateArray().Select(x=>x.GetInt32()).ToArray());
    private static int DisplayedElement(Dictionary<int,int[]> animations,int action,int afterTick)
    {
        if(afterTick<1||!animations.TryGetValue(action,out var times))throw new ArgumentException("Unproved displayed source clock.");
        // The host cursor records the number of display updates including the
        // current frame. Native curFrame is captured before Animation.Action.
        int tick=afterTick-1;
        for(int i=0;i<times.Length;i++)
        {
            if(times[i]<0||tick<times[i])return i+1;
            tick-=times[i];
        }
        throw new ArgumentException("Unproved source animation loop or clock overflow.");
    }
    internal int AttackElement(int action,int tick)=>DisplayedElement(_attackTime,action,tick);
    internal int ReceiverElement(int action,int tick)=>DisplayedElement(_reactionTime,action,tick);
    private static Dictionary<int,Rect[][]> Read(JsonElement rows) => rows.EnumerateArray().ToDictionary(
        row=>row.GetProperty("action").GetInt32(),
        row=>row.GetProperty("boxes").EnumerateArray().Select(frame=>frame.EnumerateArray().Select(b=>{
            var a=b.EnumerateArray().Select(x=>x.GetSingle()).ToArray();
            return new Rect(a[0],a[1],a[2],a[3]);
        }).ToArray()).ToArray());
    private SourceReactionGeometry(JsonElement root)
    {
        _attack=Read(root.GetProperty("attack"));
        _reaction=Read(root.GetProperty("reaction"));
        _attackTime=ReadDurations(root.GetProperty("attack"));
        _reactionTime=ReadDurations(root.GetProperty("reaction"));
    }
    public static SourceReactionGeometry Parse(byte[] product)
    {
        ArgumentNullException.ThrowIfNull(product);
        if(Convert.ToHexString(SHA256.HashData(product)).ToLowerInvariant()!=Digest)
            throw new ArgumentException("Unproved source reaction geometry product.");
        using var doc=JsonDocument.Parse(product);
        return new(doc.RootElement);
    }
    public SourceRugalGeometryProbe Probe(int attack,int attackElement,int receiverAction,int receiverElement,
        int attackerFacing,int receiverFacing,float attackerX,float attackerY,float receiverX,float receiverY)
    {
        static bool Valid(float x)=>float.IsFinite(x)&&MathF.Abs(x)<=10000;
        if(attackerFacing is not(-1 or 1)||receiverFacing is not(-1 or 1)||
            !Valid(attackerX)||!Valid(attackerY)||!Valid(receiverX)||!Valid(receiverY)||
            !_attack.TryGetValue(attack,out var attacks)||attackElement<1||attackElement>attacks.Length||
            !_reaction.TryGetValue(receiverAction,out var hurts)||receiverElement<1||receiverElement>hurts.Length)
            throw new ArgumentException("Unproved source reaction geometry coordinates or displayed element.");
        foreach(var a0 in attacks[attackElement-1])
        {
            var a=a0.Place(attackerFacing,attackerX,attackerY);
            foreach(var h0 in hurts[receiverElement-1])
            {
                var h=h0.Place(receiverFacing,receiverX,receiverY);
                float x=MathF.Min(a.R,h.R)-MathF.Max(a.L,h.L);
                float y=MathF.Min(a.B,h.B)-MathF.Max(a.T,h.T);
                // Keep native point semantics, including exact contact at zero width/height.
                if(x==0&&(a.L==a.R||h.L==h.R))
                    x=((a.R-a.L)*.5f+(h.R-h.L)*.5f)-MathF.Abs((a.L+a.R)*.5f-(h.L+h.R)*.5f);
                if(y==0&&(a.T==a.B||h.T==h.B))
                    y=((a.B-a.T)*.5f+(h.B-h.T)*.5f)-MathF.Abs((a.T+a.B)*.5f-(h.T+h.B)*.5f);
                if(x>=0&&y>=0)return new(true,BitConverter.SingleToUInt32Bits(x),BitConverter.SingleToUInt32Bits(y));
            }
        }
        return new(false,0,0);
    }
}
