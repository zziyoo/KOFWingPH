using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceRugalFirstNormalReceipt(InputBits Raw,float InitialGap,int Facing,int Seed,int Scale,int State,
    int ActivationTime,int ContactTime,int Element,int AttackBox,int HurtBox,uint OverlapX,uint OverlapY,SourceRugalNormalSetHit Hit);

/// <summary>Bounded first collision against the verified quiet standing peer.
/// Authored positive body and native display geometry, no actual match scheduler,
/// no post-contact attacker continuation or payment. Trip requires a separate receiver.</summary>
public sealed class SourceRugalFirstNormalContact
{
    private readonly SourceRugalNormalSetProgram _body;
    private readonly SourceRugalNormalGeometry _geometry;
    private readonly SourceCommonGroundHitProgram _receiver;
    private readonly Dictionary<int,JsonElement[]> _rows;
    private readonly float _stand,_crouch;
    private SourceRugalFirstNormalContact(byte[] normal,byte[] geometry,byte[] peer)
    {
        if(Convert.ToHexString(SHA256.HashData(peer)).ToLowerInvariant()!=SourceRugalContactProgram.Digest)
            throw new ArgumentException("Unproved first-contact peer.");
        _body=SourceRugalNormalSetProgram.Parse(normal);
        _geometry=SourceRugalNormalGeometry.Parse(geometry);
        using var n=JsonDocument.Parse(normal);using var r=JsonDocument.Parse(peer);
        _rows=n.RootElement.GetProperty("states").EnumerateArray().ToDictionary(x=>x.GetProperty("state").GetInt32(),x=>
            x.GetProperty("controllers").EnumerateArray().Select(c=>c.Clone()).ToArray());
        _receiver=SourceCommonGroundHitProgram.Parse(r.RootElement.GetProperty("groundHit"));
        _stand=Number(r.RootElement.GetProperty("standFriction").GetString()!);
        _crouch=Number(r.RootElement.GetProperty("crouchFriction").GetString()!);
    }
    public static SourceRugalFirstNormalContact Parse(byte[] normal,byte[] geometry,byte[] peer)=>new(normal,geometry,peer);
    private static float Number(string s)=>float.Parse(s,CultureInfo.InvariantCulture);
    private static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    public SourceRugalFirstNormalReceipt? ObserveFirst(InputBits raw,float gap,int face,int seed,int scale)
    {
        if(!float.IsFinite(gap)||gap<=33||gap>380)throw new ArgumentException("Unproved nonoverlapping quiet geometry.");
        var f=_body.Start(raw,gap-33,face,seed,scale);
        SourceRugalNormalSetHit? active=null;
        int activation=-1;
        while(!f.Returned)
        {
            var step=_body.Step(f);
            if(step.HitDefs.Count>1)throw new ArgumentException("Unproved same-tick HitDef order.");
            if(step.HitDefs.Count==1){active=step.HitDefs[0];activation=f.Time;}
            float relative=gap-step.After.Position*face;
            if(relative<=33)throw new ArgumentException("Unproved root push overlap.");
            // After actionRun the exact displayed frame is captured before
            // the AIR clock advances; the first body tick displays element at time 0.
            if(!step.After.Returned&&active!=null)
            {
                if(!active.HitFlag.Contains('M'))throw new ArgumentException("Unproved standing target hitflag.");
                var overlap=_geometry.FirstAt(f.OriginalState,f.AirTime,face,relative);
                if(overlap is {} c)
                    return new(raw,gap,face,seed,scale,f.OriginalState,activation,f.Time,c.Element,c.Attack,c.Hurt,
                       c.Geometry.OverlapX,c.Geometry.OverlapY,active);
            }
            f=step.After;
        }
        return null;
    }
    public SourceGroundHitClock OpenReceiver(SourceRugalFirstNormalReceipt witness)
    {
        if(ObserveFirst(witness.Raw,witness.InitialGap,witness.Facing,witness.Seed,witness.Scale)!=witness)
            throw new ArgumentException("Unproved first contact receipt.");
        var row=_rows[witness.State][witness.Hit.Site];
        if(row.GetProperty("kind").GetString()!="hitdef")throw new ArgumentException("Foreign HitDef.");
        var p=row.GetProperty("params");
        string Text(string key)=>p.GetProperty(key).GetString()!;
        int ground=Text("ground.type") switch{"High"=>1,"Low"=>2,_=>throw new ArgumentException("Non-grounded receiver route.")};
        int anim=Text("animtype") switch{"Light"=>0,"Hard"=>2,_=>throw new ArgumentException("Foreign attack animation type.")};
        if(p.TryGetProperty("fall",out _)||p.TryGetProperty("p2stateno",out _))throw new ArgumentException("Unproved special receiver.");
        var velocity=Text("ground.velocity").Split('/');
        if(velocity.Length!=2)throw new ArgumentException("Unproved source divisional velocity.");
        var pause=Text("pausetime").Split(',');
        if(pause.Length!=2)throw new ArgumentException("Unproved source pause.");
        int I(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
        int facing=-witness.Facing;
        var c=new SourceGroundHitContact(ground,anim,Bits(Number(velocity[0])/Number(velocity[1])*facing),facing,
            I(Text("ground.slidetime")),Bits(_stand),Bits(_crouch));
        string owner=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(witness)));
        return new(_receiver,c,I(pause[1]),I(Text("ground.hittime"))+1,I(pause[0])-1,owner);
    }
}
