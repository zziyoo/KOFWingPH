using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Source-derived receiver policy for a living, unbound Trip reaction. The
/// owning common-state library chooses first-tick gravity and down friction.
/// This does not admit an attack, settle damage, or grant a battle entry.
/// </summary>
public sealed record SourceSweepReactionProfile(
    string SourceOwner, string ReceiverArchive, uint VelocityX, uint VelocityY,
    uint Gravity, uint GroundY, uint Friction, uint? FrictionThreshold,
    bool GravityOnEntry, int Shake, int Hit, int DownFrames,
    int LandingDuration, int WakeDuration, bool RecoveryAllowed, int RecoveryTime,
    Dictionary<int,int[]> Tracks,bool WakeBeforeReturn,int WakeBodyProtection,int WakeThrowProtection,
    int LandingSoundSite,int LandingEffectSite,int LandingSoundGain,int LandingVolume);

public sealed record SourceSweepReactionCursor(
    string ProfileIdentity,int State,int Time,int Animation,int AirTime,int Facing,
    uint PositionX,uint PositionY,uint VelocityX,uint VelocityY,
    int Shake,int Hit,int Down,int FallTime,int FallCount,bool Returned);

public sealed class SourceSweepReactionProgram
{
    private readonly SourceSweepReactionProfile _p;
    private readonly string _identity;
    private static float Float(uint x)=>BitConverter.UInt32BitsToSingle(x);

    public SourceSweepReactionProgram(SourceSweepReactionProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if(string.IsNullOrWhiteSpace(profile.SourceOwner)||
          string.IsNullOrWhiteSpace(profile.ReceiverArchive)||
          new[]{profile.VelocityX,profile.VelocityY,profile.Gravity,profile.GroundY,profile.Friction}
              .Any(v=>!SourceFloat32.Finite(v))||
          Float(profile.VelocityX)>0||Float(profile.VelocityY)>=0||Float(profile.Gravity)<=0||
          Float(profile.GroundY)<0||Float(profile.Friction)<=0||Float(profile.Friction)>=1||
          profile.FrictionThreshold is uint threshold&&(!SourceFloat32.Finite(threshold)||Float(threshold)<0)||
          profile.Shake<0||profile.Hit<0||profile.DownFrames<=0||profile.LandingDuration<=0||
          profile.WakeDuration<=0||profile.RecoveryTime<0||profile.WakeBodyProtection<=0||profile.WakeThrowProtection<=0||profile.Tracks==null||
          new[]{5070,5170,5110,5120}.Any(a=>!profile.Tracks.TryGetValue(a,out var t)||t.Length==0)||
          profile.Tracks[5070][^1]!=-1||profile.Tracks[5070][..^1].Any(t=>t<=0)||
          new[]{5170,5110,5120}.Any(a=>profile.Tracks[a].Any(t=>t<=0))||
          profile.Tracks[5170].Sum()!=profile.LandingDuration||profile.Tracks[5120].Sum()!=profile.WakeDuration||
          !profile.Tracks[5110].SequenceEqual(new[]{1}))
            throw new ArgumentException("Invalid source sweep receiver policy.");
        _p=profile with{Tracks=profile.Tracks.ToDictionary(pair=>pair.Key,pair=>pair.Value.ToArray())};
        _identity=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(_p)));
    }

    internal SourceSweepReactionProfile Profile=>_p;
    internal int LandingSpeed(SourceSweepReactionCursor c)=>checked((int)MathF.Floor(
        Float(SourceFloat32.Add(c.VelocityY,_p.Gravity))));

    internal float AnimTime(SourceSweepReactionCursor c)=>c.Animation switch
    {
        5070=>c.AirTime+1,
        5170=>c.AirTime-_p.LandingDuration,
        5110=>0,
        5120=>c.AirTime-_p.WakeDuration,
        _=>throw new ArgumentException("Unknown native sweep animation.")
    };

    internal int? ElementTime(SourceSweepReactionCursor c,int index)
    {
        if(!_p.Tracks.TryGetValue(c.Animation,out var times)||index<0||index>=times.Length)return null;
        return (c.Animation==5110?Math.Min(c.AirTime,1):c.AirTime)-times.Take(index).Sum();
    }

    public SourceSweepReactionCursor Enter(uint x,uint vx,int facing,int animation)
    {
        if(!SourceFloat32.Finite(x)||!SourceFloat32.Finite(vx)||facing is not (-1 or 1)||animation<0)
            throw new ArgumentException("Invalid source sweep receiver entry.");
        return new(_identity,5070,0,animation,0,facing,x,0,vx,0,_p.Shake,_p.Hit,_p.DownFrames,0,0,false);
    }

    public SourceSweepReactionCursor Step(SourceSweepReactionCursor f)
    {
        ArgumentNullException.ThrowIfNull(f);
        if(f.ProfileIdentity!=_identity||f.Returned||f.State is not (5070 or 5071 or 5110 or 5120)||
          f.Time<0||f.AirTime<0||f.Facing is not (-1 or 1)||f.Shake<0||f.Shake>_p.Shake||
          f.Hit< -1||f.Hit>_p.Hit||f.Down<0||f.Down>_p.DownFrames||f.FallTime<0||
          f.FallCount is not (0 or 1)||
          new[]{f.PositionX,f.PositionY,f.VelocityX,f.VelocityY}.Any(v=>!SourceFloat32.Finite(v)))
            throw new ArgumentException("Invalid source sweep receiver cursor.");
        var c=f;
        void Play(int a)=>c=c with{Animation=a,AirTime=0};
        void Change(int s)=>c=c with{State=s,Time=0};
        if(c.State==5070)
        {
            Play(5070);c=c with{VelocityX=0,VelocityY=0,FallCount=1};
            if(c.Shake==0)Change(5071);
        }
        if(c.State==5071)
        {
            if(c.Time==0)c=c with{VelocityX=_p.VelocityX,VelocityY=_p.VelocityY};
            if(c.Time!=0||_p.GravityOnEntry)
                c=c with{VelocityY=SourceFloat32.Add(c.VelocityY,_p.Gravity)};
            if(Float(c.VelocityY)>0&&Float(c.PositionY)>=Float(_p.GroundY))Change(5110);
        }
        if(c.State==5110)
        {
            if(c.Time==0){Play(5170);c=c with{PositionY=0,VelocityY=0};}
            if(c.Animation==5170&&c.AirTime==_p.LandingDuration)Play(5110);
            uint nextX=SourceFloat32.Multiply(c.VelocityX,_p.Friction);
            if(_p.FrictionThreshold is uint limit&&MathF.Abs(Float(nextX))<Float(limit))
                nextX=0;
            c=c with{VelocityX=nextX};
            if(c.Time>=1&&c.Down==0)Change(5120);
        }
        if(c.State==5120)
        {
            if(c.Time==0){Play(5120);c=c with{VelocityX=0,Down=_p.DownFrames,FallCount=0};}
            if(c.AirTime==_p.WakeDuration)
                return c with{State=0,Time=0,Returned=true};
        }
        uint dx=c.Facing==1?c.VelocityX:SourceFloat32.Negate(c.VelocityX);
        int shake=Math.Max(0,c.Shake-1),hit=shake==0?Math.Max(-1,c.Hit-1):c.Hit;
        return c with{
            Time=c.Time+1,AirTime=c.AirTime+1,
            PositionX=SourceFloat32.Add(c.PositionX,dx),PositionY=SourceFloat32.Add(c.PositionY,c.VelocityY),
            Shake=shake,Hit=hit,Down=c.State==5110?Math.Max(0,c.Down-1):c.Down,
            FallTime=c.State==5120?c.FallTime:c.FallTime+1
        };
    }
}
