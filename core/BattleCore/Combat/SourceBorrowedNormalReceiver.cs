using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>One verified living borrowed-normal receiver clock on a bounded
/// stage. State and AIR ownership are separate; this clock does not admit
/// moves, settle damage, or execute a complete battle.</summary>
public sealed record SourceBorrowedNormalCursor(string Owner,int State,int Time,int Animation,int Element,
    int Facing,uint PositionX,uint PositionY,uint VelocityX,uint VelocityY,
    bool StateOwned,bool AnimationOwned,int FallTime,int Mask0,int MaskTime0,int Mask1,int MaskTime1,bool Returned)
{
    public uint OriginX {get;init;}
    public int OriginAnimation {get;init;}
    public int ActiveTicks {get;init;}
    public int BorrowedTicks {get;init;}
}

public sealed class SourceBorrowedNormalReceiver
{
    private const string BorrowDigest="EF1AF45BBFCB71790D8331B99DB10216806B7E5B400DC93D7D92A64D952B7665";
    private const string CommonDigest="CADFFD4312D9A1A551E9BF923C40019CE838C05A678F0E4086ABF904E702CF6B";
    private readonly int[] _flight,_ground,_wake;
    private readonly uint _launchX,_launchY,_gravity,_downX,_slowX,_lo,_hi;
    private readonly int _launchAt,_stopAt,_downDuration,_wakeDuration,_throwMaskTime,_bodyMaskTime;
    private readonly string _identity;
    private static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    private static float Float(uint x)=>BitConverter.UInt32BitsToSingle(x);
    private static uint Num(JsonElement e)
    {
        string kind=e.GetProperty("kind").GetString()!;
        string value=e.GetProperty("value").GetString()!;
        return kind=="number"?Bits(float.Parse(value,CultureInfo.InvariantCulture)):
            kind=="unary"&&value=="-"?SourceFloat32.Negate(Num(e.GetProperty("args")[0])):
            throw new ArgumentException("Unsupported borrowed literal.");
    }
    private static JsonElement Site(JsonElement state,string name,int index=0)=>
        state.GetProperty("controllers").EnumerateArray().Where(c=>c.GetProperty("kind").GetString()==name).ElementAt(index);
    private static int[] Durations(JsonElement state)=>state.GetProperty("track").GetProperty("durations").Deserialize<int[]>()!;

    public static SourceBorrowedNormalReceiver Parse(byte[] wire,byte[] common,float minX,float maxX)
    {
        if(Convert.ToHexString(SHA256.HashData(wire))!=BorrowDigest||
           Convert.ToHexString(SHA256.HashData(common))!=CommonDigest||
           minX!=-160||maxX!=160)throw new ArgumentException("Unproved borrowed receiver or stage.");
        using var doc=JsonDocument.Parse(wire);
        var states=doc.RootElement.GetProperty("borrowed");
        var receiver=JsonSerializer.Deserialize<SourceSweepReactionProfile[]>(common)!
            .Single(p=>p.SourceOwner=="zero"&&p.ReceiverArchive==doc.RootElement.GetProperty("target").GetString());
        return new(states[0],states[1],receiver,minX,maxX);
    }

    private SourceBorrowedNormalReceiver(JsonElement fly,JsonElement land,SourceSweepReactionProfile target,float lo,float hi)
    {
        _flight=Durations(fly);_ground=Durations(land);_wake=target.Tracks[5120].ToArray();
        var launch=Site(fly,"velset");
        _launchX=Num(launch.GetProperty("effect").GetProperty("x"));
        _launchY=Num(launch.GetProperty("effect").GetProperty("y"));
        _gravity=Num(Site(fly,"veladd").GetProperty("effect").GetProperty("y"));
        var launchElem=(int)Float(Num(launch.GetProperty("group")[0].GetProperty("args")[0]));
        _launchAt=_flight.Take(launchElem-1).Sum();
        _downX=Bits(float.Parse(land.GetProperty("header").GetProperty("velset").GetString()!.Split(',')[0],CultureInfo.InvariantCulture));
        _slowX=Num(Site(land,"veladd").GetProperty("effect").GetProperty("x"));
        var stopElem=(int)Float(Num(Site(land,"velset").GetProperty("group")[0].GetProperty("args")[0]));
        _stopAt=_ground.Take(stopElem-1).Sum();
        _downDuration=_ground.Sum();_wakeDuration=_wake.Sum();
        _throwMaskTime=target.WakeThrowProtection;_bodyMaskTime=target.WakeBodyProtection;
        _lo=Bits(lo);_hi=Bits(hi);
        _identity=BorrowDigest+":"+CommonDigest+":-160:160";
    }

    internal int WakeAnimTime(int airTime)=>airTime-_wakeDuration;
    private static int Element(int[] track,int time)
    {
        int t=time;
        for(int i=0;i<track.Length;i++)
        {
            if(track[i]<0||t<track[i])return i+1;
            t-=track[i];
        }
        // Original unlooped finite animation reports element one at end.
        return 1;
    }

    public SourceBorrowedNormalCursor Enter(uint x,int facing,int priorAnimation)
    {
        if(!SourceFloat32.Finite(x)||SourceFloat32.Compare(x,_lo)<0||SourceFloat32.Compare(x,_hi)>0||
           facing is not(-1 or 1)||priorAnimation<0)throw new ArgumentException("Invalid borrowed receiver entry.");
        return new(_identity,231,0,priorAnimation,0,facing,x,0,0,0,false,true,0,0,0,0,0,false)
            {OriginX=x,OriginAnimation=priorAnimation};
    }

    public SourceBorrowedNormalCursor Step(SourceBorrowedNormalCursor f)
    {
        ArgumentNullException.ThrowIfNull(f);
        if(f.Owner!=_identity||f.Returned||f.State is not(231 or 232 or 5120)||f.Time<0||
           f.Facing is not(-1 or 1)||f.FallTime<0||
           new[]{f.PositionX,f.PositionY,f.VelocityX,f.VelocityY}.Any(v=>!SourceFloat32.Finite(v))||
           SourceFloat32.Compare(f.PositionX,_lo)<0||SourceFloat32.Compare(f.PositionX,_hi)>0||
           f.StateOwned!=(f.State==5120)||f.AnimationOwned!=(f.State==5120||f.State==231&&f.Time==0)||
           f.State==232&&f.Time>_downDuration||f.State==5120&&f.Time>_wakeDuration||
           f.State==231&&f.Time>120||f.ActiveTicks<0||f.ActiveTicks>200)
            throw new ArgumentException("Invalid borrowed normal cursor.");
        var expected=Enter(f.OriginX,f.Facing,f.OriginAnimation);
        for(int i=0;i<f.ActiveTicks;i++)
        {
            if(expected.Returned)throw new ArgumentException("Borrowed receiver exceeded its source return.");
            expected=Advance(expected);
        }
        if(expected!=f)throw new ArgumentException("Borrowed receiver replay mismatch.");
        return Advance(f);
    }

    private SourceBorrowedNormalCursor Advance(SourceBorrowedNormalCursor f)
    {
        var c=f with{ActiveTicks=f.ActiveTicks+1,BorrowedTicks=f.BorrowedTicks+(f.StateOwned?0:1)};
        if(c.State==231)
        {
            if(c.Time==0)c=c with{Animation=231,AnimationOwned=false};
            if(c.Time==_launchAt)c=c with{VelocityX=_launchX,VelocityY=_launchY};
            if(c.Time>=_launchAt)c=c with{VelocityY=SourceFloat32.Add(c.VelocityY,_gravity)};
            if(SourceFloat32.Sign(c.PositionY)>=0&&SourceFloat32.Sign(c.VelocityY)>0)
                c=c with{State=232,Time=0,Animation=232,VelocityX=_downX,VelocityY=0,PositionY=0};
        }
        if(c.State==232)
        {
            if(c.Time<_stopAt)c=c with{VelocityX=SourceFloat32.Add(c.VelocityX,_slowX)};
            if(c.Time==_stopAt)c=c with{VelocityX=0};
            if(c.Time==_downDuration)
                c=c with{State=5120,Time=0,Animation=5120,StateOwned=true,AnimationOwned=true,VelocityX=0};
        }
        if(c.State==5120&&c.Time==_wakeDuration)
            return c with{State=0,Time=1,Animation=0,Element=1,Returned=true,
                Mask0=9344,MaskTime0=_throwMaskTime,Mask1=7,MaskTime1=_bodyMaskTime};
        uint dx=c.Facing==1?c.VelocityX:SourceFloat32.Negate(c.VelocityX);
        uint x=SourceFloat32.Add(c.PositionX,dx);
        if(SourceFloat32.Compare(x,_lo)<0)x=_lo;
        if(SourceFloat32.Compare(x,_hi)>0)x=_hi;
        int time=c.Time+1;
        int elem=Element(c.State==231?_flight:c.State==232?_ground:_wake,time);
        return c with{Time=time,Element=elem,PositionX=x,PositionY=SourceFloat32.Add(c.PositionY,c.VelocityY),
            Mask0=7,MaskTime0=1,Mask1=0,MaskTime1=0,FallTime=c.State==5120?c.FallTime:c.FallTime+1};
    }
}
