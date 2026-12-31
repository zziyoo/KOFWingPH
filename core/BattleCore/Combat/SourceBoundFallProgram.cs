using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceBoundFallCursor(string Identity,SourceBoundCaptureRoot Root,int WallAge,int ActiveAge,int IssuerAge,int Pause,
    int State,int Time,int Animation,int AirClock,uint X,uint Y,uint VX,uint VY,int HitTime,int Down,int Life,bool Control,int Mask0,int MaskTime0,int Mask1,int MaskTime1);

public sealed class SourceBoundFallProgram
{
    private readonly SourceBoundCaptureProgram _capture;
    private readonly string _identity;
    private readonly uint _vx,_vy,_gravity,_impactX,_bounceY,_bounceAccel,_fallY,_friction;
    private readonly int _pause,_hit,_down,_bindX,_bindY,_landHeight,_bounceGround;
    private readonly int[] _pauseTicks;
    private readonly Dictionary<int,int[]> _tracks;
    private static uint B(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static float F(uint b)=>BitConverter.UInt32BitsToSingle(b);
    private static uint Add(uint a,uint b)=>SourceFloat32.Add(a,b);
    private static uint Mul(uint a,uint b)=>SourceFloat32.Multiply(a,b);
    private static int I(JsonElement d,string k)=>d.GetProperty(k).GetInt32();
    private static string S(JsonElement d,string k)=>d.GetProperty(k).GetString()!;
    private static void Need(bool ok,string reason){if(!ok)throw new ArgumentException(reason);}
    private SourceBoundFallProgram(JsonElement d,string identity,SourceBoundCaptureProgram capture)
    {
        _capture=capture;_identity=identity;
        uint U(string k)=>B(d.GetProperty(k).GetSingle());
        _vx=B(d.GetProperty("velocity")[0].GetSingle());_vy=B(d.GetProperty("velocity")[1].GetSingle());
        _gravity=U("gravity");_impactX=U("impactX");_bounceY=U("bounceY");_bounceAccel=U("bounceAccel");_fallY=U("fallY");_friction=U("friction");
        _pause=I(d,"pause");_hit=I(d,"hitTime");_down=I(d,"down");_bindX=d.GetProperty("bind")[0].GetInt32();_bindY=d.GetProperty("bind")[1].GetInt32();
        _landHeight=I(d,"landHeight");_bounceGround=I(d,"bounceGround");
        _pauseTicks=d.GetProperty("pauseTicks").Deserialize<int[]>()!;
        _tracks=d.GetProperty("tracks").EnumerateObject().ToDictionary(x=>int.Parse(x.Name),x=>x.Value.Deserialize<int[]>()!);
        Need(d.GetProperty("rootAlive").GetBoolean()&&!d.GetProperty("canRecover").GetBoolean()&&_pause is >0 and <60&&_hit is >0 and <100&&_down is >0 and <600&&
            _tracks.Keys.Order().SequenceEqual(new[]{5030,5035,5050,5100,5110,5120,5160,5170})&&
            _tracks.Values.All(t=>t.Length>0&&t.Take(t.Length-1).All(x=>x>0)&&t[^1]!=0&&t[^1]>=-1),"Invalid bound fall scope.");
    }
    public static SourceBoundFallProgram Parse(byte[] wire,string expected,byte[] capture,string capturePin,byte[] body,string bodyPin)
    {
        Need(Convert.ToHexString(SHA256.HashData(wire)).Equals(expected,StringComparison.OrdinalIgnoreCase),"Wrong fall source digest.");
        using var doc=JsonDocument.Parse(wire);var d=doc.RootElement;
        using var cap=JsonDocument.Parse(capture);var c=cap.RootElement;
        Need(S(d,"schema")=="source-bound-fall-v1"&&S(d,"capture").Equals(capturePin,StringComparison.OrdinalIgnoreCase)&&
            S(d,"issuer")==S(c,"issuer")&&S(d,"receiver")==S(c,"receiver"),"Fall source bank mismatch.");
        return new(d,expected.ToUpperInvariant(),SourceBoundCaptureProgram.Parse(capture,capturePin,body,bodyPin));
    }
    private SourceBoundFallCursor Create(SourceBoundCaptureCursor c)
    {
        Need(c.Interrupted&&c.Damage>0&&c.Damage<c.Root.ReceiverLife,"Unproved ordinary hit interruption.");
        return new(_identity,c.Root,0,0,c.Age,0,5020,0,c.Body.Body.Animation,0,c.ReceiverX,c.ReceiverY,0x80000000,0,
            _hit+1,_down,c.Root.ReceiverLife,false,0,0,0,0);
    }
    public SourceBoundFallCursor Start(SourceBoundCaptureCursor c)
    {
        ArgumentNullException.ThrowIfNull(c);
        Need(_capture.ResolveInterruption(c.Root)==c,"Foreign or altered capture interruption.");
        return Create(c);
    }
    public SourceBoundFallCursor Step(SourceBoundFallCursor c)
    {
        ArgumentNullException.ThrowIfNull(c);
        Need(c.Identity==_identity&&c.WallAge is >=0 and <600&&!c.Control,"Invalid owned fall cursor.");
        var cap=_capture.ResolveInterruption(c.Root);var replay=Create(cap);
        for(int i=0;i<c.WallAge;i++){Need(!replay.Control,"Fall already returned.");replay=Advance(replay,cap);}
        Need(replay==c,"Unreachable owned fall cursor.");
        return Advance(c,cap);
    }
    public int CurrentElement(SourceBoundFallCursor c)
    {
        if(c.Control)return 1;
        Need(c.State!=5020&&_tracks.TryGetValue(c.Animation,out _),"Foreign AIR element is outside owned fall.");
        int clock=c.AirClock;
        if(Length(c.Animation)>0&&clock==Length(c.Animation))return 1;
        var times=_tracks[c.Animation];
        for(int i=0;i<times.Length;i++){if(times[i]<0||clock<times[i])return i+1;clock-=times[i];}
        throw new ArgumentException("Invalid owned fall AIR clock.");
    }
    private int Length(int a)=>_tracks[a][^1]<0?-1:_tracks[a].Sum();
    private bool End(SourceBoundFallCursor c)=>Length(c.Animation)>0&&c.AirClock>=Length(c.Animation);
    private SourceBoundFallCursor Advance(SourceBoundFallCursor c,SourceBoundCaptureCursor cap)
    {
        if(c.Pause>0)return c with{WallAge=c.WallAge+1,Pause=c.Pause-1};
        int age=c.IssuerAge,request=_pauseTicks.Contains(age)?_pause:0;
        c=c with{WallAge=c.WallAge+1,ActiveAge=c.ActiveAge+1,IssuerAge=age+1,Pause=request};
        if(c.State==5020)
        {
            uint x=Add(cap.IssuerX,B(_bindX*c.Root.IssuerFacing)),y=Add(cap.IssuerY,B(_bindY));
            Need(x==c.X,"Unproved final target bind X.");
            return c with{State=5030,Time=1,Animation=5030,AirClock=1,X=x,Y=y,VX=_vx,VY=_vy,HitTime=c.HitTime-1,Life=c.Life-cap.Damage};
        }
        bool freeze=false;
        void Change(int state){c=c with{State=state,Time=0};}
        void Play(int anim){c=c with{Animation=anim,AirClock=0};}
        void Gravity(uint value){c=c with{VY=Add(c.VY,value)};}
        if(c.State==5030)
        {
            Gravity(_gravity);
            if(End(c))Change(5035);
        }
        if(c.State==5035)
        {
            if(c.Time==0)Play(5035);
            Gravity(_gravity);
            if(c.HitTime<0||End(c)||F(c.VY)>0&&F(c.Y)>=10)Change(5050);
        }
        if(c.State==5050)
        {
            if(c.Animation==5035&&End(c))Play(5050);
            Gravity(_gravity);
            if(F(c.VY)>0&&F(c.Y)>=_landHeight)Change(5100);
        }
        if(c.State==5100)
        {
            if(c.Time==0){Play(5100);c=c with{Y=0,VY=0,VX=Mul(c.VX,_impactX)};}
            freeze=true;
            if(End(c))Change(5101);
        }
        if(c.State==5101)
        {
            if(c.Time==0){Play(5160);c=c with{Y=_bounceY,VY=_fallY};}
            Gravity(_bounceAccel);
            if(F(c.VY)>0&&F(c.Y)>=_bounceGround)Change(5110);
        }
        if(c.State==5110)
        {
            if(c.Time==0){Play(5170);c=c with{Y=0,VY=0};}
            if(c.Animation==5170&&End(c))Play(5110);
            c=c with{VX=Mul(c.VX,_friction)};
            if(c.Time>=1&&c.Down==0)Change(5120);
        }
        if(c.State==5120)
        {
            if(c.Time==0){Play(5120);c=c with{VX=0,Down=_down};}
            c=c with{Mask0=7,MaskTime0=1};
            if(End(c))return c with{State=0,Time=1,Animation=0,AirClock=1,Control=true,Mask0=9344,MaskTime0=12,Mask1=7,MaskTime1=3};
        }
        Need(c.State is 5030 or 5035 or 5050 or 5100 or 5101 or 5110 or 5120,"Unproved common fall state.");
        if(!freeze)
        {
            uint dx=c.Root.ReceiverFacing==1?c.VX:SourceFloat32.Negate(c.VX);
            c=c with{X=B(Math.Clamp(F(Add(c.X,dx)),-160,160)),Y=Add(c.Y,c.VY)};
        }
        return c with{Time=c.Time+1,AirClock=End(c)?1:c.AirClock+1,HitTime=Math.Max(-1,c.HitTime-1),Down=c.State==5110?Math.Max(0,c.Down-1):c.Down};
    }
}
