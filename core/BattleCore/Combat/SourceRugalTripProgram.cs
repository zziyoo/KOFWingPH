using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
namespace NewKOF.BattleCore.Combat;

/// <summary>Exact native local-coordinate Trip cursor. Y grows down; the
/// retained binary32 source position is distinct from the public floor projection.</summary>
public sealed record SourceRugalTripCursor(int State,int Time,int Animation,int AirTime,int Facing,
    uint PositionX,uint PositionY,uint VelocityX,uint VelocityY,int Shake,int Hit,int Down,
    uint FallDefence,int FallCount,int FeedbackCount,int? ImpactSpeed,int? GroundEffect,int? GroundSound,
    bool Control,bool TerminalRequested,int NotHitBy,int ThrowImmunity)
{
    [System.Text.Json.Serialization.JsonIgnore] public string Posture=>State==0?"S":State is 5070 or 5071?"A":"L";
    [System.Text.Json.Serialization.JsonIgnore] public string MoveType=>State is 0 or 5120?"I":"H";
}

/// <summary>Source-bound alive Trip 5070/5071/5110/5120, no recovery input,
/// no additional HitDef, no wall or KO. Native source is authenticated by the
/// private generated product. Source State0 is run by the owning idle program.</summary>
internal sealed class SourceRugalTripProgram
{
    internal const string Digest="5a72295db5e3ef7e66268d4588f9d1485edeeebf6cccb3dad9c10c6ac7b38201";
    private readonly uint _vx,_vy,_gravity,_ground,_friction,_threshold,_defence;
    private readonly int _shake,_hit,_down;
    private readonly Dictionary<int,int[]> _air;
    private static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static float Float(uint x)=>BitConverter.UInt32BitsToSingle(x);
    internal SourceRugalTripProgram(byte[] source)
    {
        if(Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant()!=Digest)throw new ArgumentException("Unproved original Trip source.");
        using var doc=JsonDocument.Parse(source);var root=doc.RootElement;uint U(string key)=>root.GetProperty(key).GetUInt32();int I(string key)=>root.GetProperty(key).GetInt32();
        _vx=U("velocityX");_vy=U("velocityY");_gravity=U("accel");_ground=U("ground");_friction=U("friction");_threshold=U("threshold");_defence=U("fallDefence");
        _shake=I("shake");_hit=I("hit");_down=I("down");
        _air=root.GetProperty("animations").EnumerateArray().ToDictionary(x=>x.GetProperty("action").GetInt32(),x=>x.GetProperty("durations").EnumerateArray().Select(y=>y.GetInt32()).ToArray());
    }
    internal SourceRugalTripCursor Enter(uint x,int facing)
    {
        if(!SourceFloat32.Finite(x)||facing is not(-1 or 1))throw new ArgumentException("Unproved Trip source entry.");
        return new(5070,0,0,0,facing,x,0,0,0,_shake,_hit,_down,Bits(1),0,0,null,null,null,false,false,0,0);
    }
    private int Duration(int a)=>_air[a][^1]<0?-1:_air[a].Sum();
    internal SourceRugalTripCursor Step(SourceRugalTripCursor f)
    {
        if(f.TerminalRequested||f.State is not(5070 or 5071 or 5110 or 5120)||f.Time<0||f.AirTime<0||f.Shake<0||f.Hit< -1||f.Down<0||f.Down>_down||!_air.ContainsKey(f.Animation)||f.Facing is not(-1 or 1))throw new ArgumentException("Unproved Trip cursor.");
        var c=f;
        void Play(int action){c=c with{Animation=action,AirTime=0};}
        void Change(int state){c=c with{State=state,Time=0};}
        void Friction(){uint v=SourceFloat32.Multiply(c.VelocityX,_friction);c=c with{VelocityX=MathF.Abs(Float(v))<Float(_threshold)?0:v};}
        if(c.State==5070)
        {
            // The public 5070 body restarts this AIR on every shaking tick.
            Play(5070);c=c with{VelocityX=0,VelocityY=0};
            if(c.Time==0)c=c with{FeedbackCount=1,FallCount=1,FallDefence=_defence};
            if(c.Shake==0)Change(5071);
        }
        if(c.State==5071)
        {
            if(c.Time==0)c=c with{VelocityX=_vx,VelocityY=_vy};
            else c=c with{VelocityY=SourceFloat32.Add(c.VelocityY,_gravity)};
            if(Float(c.VelocityY)>0&&Float(c.PositionY)>=Float(_ground))Change(5110);
        }
        if(c.State==5110)
        {
            if(c.Time==0)
            {
                // No authored fall.damage/envshake override. Initial sysvars zero;
                // the actual nonzero default fall.yVel selects floor(vel y).
                int speed=(int)MathF.Floor(Float(c.VelocityY));int index=(speed>5?1:0)+(speed>14?1:0);
                Play(5170);c=c with{PositionY=0,VelocityY=0,ImpactSpeed=speed,GroundEffect=60+index,GroundSound=index,FeedbackCount=2};
            }
            if(c.Animation==5170&&c.AirTime==Duration(5170))Play(5110);
            Friction();
            // Native actionRun's forced living getup is after the down body,
            // before posUpdate, and immediately runs state 5120 at Time 0.
            if(c.Time>=1&&c.Down==0)Change(5120);
        }
        if(c.State==5120)
        {
            if(c.Time==0){Play(5120);c=c with{VelocityX=0};}
            c=c with{NotHitBy=1,FallCount=0,FallDefence=Bits(1)};
            if(c.AirTime==Duration(5120))
                return c with{State=0,Time=0,Control=true,TerminalRequested=true,NotHitBy=3,ThrowImmunity=12};
        }
        uint dx=c.Facing==1?c.VelocityX:SourceFloat32.Negate(c.VelocityX);
        int nextAir=Duration(c.Animation)<0?checked(c.AirTime+1):Math.Min(c.AirTime+1,Duration(c.Animation));
        int shake=Math.Max(0,c.Shake-1),hit=shake==0?Math.Max(-1,c.Hit-1):c.Hit;
        return c with{Time=c.Time+1,AirTime=nextAir,PositionX=SourceFloat32.Add(c.PositionX,dx),PositionY=SourceFloat32.Add(c.PositionY,c.VelocityY),Shake=shake,Hit=hit,Down=c.State==5110?Math.Max(0,c.Down-1):c.Down};
    }
}
