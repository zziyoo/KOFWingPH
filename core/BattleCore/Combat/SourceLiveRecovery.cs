using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Committed after the owner has resumed control of its state library.
/// Immunity times include the current action. ThrowImmune counts only the
/// throw-specific exclusion. AllImmune applies to throws as well.</summary>
public sealed record SourceLiveRecoveryFrame(int ActiveTicks,int Facing,uint OriginX,
    uint PositionY,uint VelocityY,int GroundSpeed,int DownTime,int ExplodId,int FallCount,
    int ThrowImmune,int AllImmune);

/// <summary>Living, first-fall SelfState receiver. The throw host checks the
/// release binding, life payment and absence of fast-recovery button edges.
/// On return to 0 the host runs the standing state in the same action.</summary>
internal sealed class SourceLiveRecovery
{
    internal const string Digest="2D0FEA1FF5AB33DA5BE12A5AEB901940B39BEEFB450D1D37410157EE04B1DCE2";
    private readonly SourceOwnedKnockout _body;
    internal string ArchiveSha256=>_body.ArchiveSha256;
    internal string AttackerArchiveSha256=>_body.AttackerArchiveSha256;
    internal uint FallDefense=>_body.FallDefense;
    internal int LieDownTime=>_body.LieDownTime;
    internal SourceLiveRecovery(byte[] wire)=>_body=SourceOwnedKnockout.ReadLive(wire);
    internal SourceLiveRecovery(SourceOwnedKnockout body)=>_body=body;

    internal int Duration(int animation)=>_body.Duration(animation);
    internal int Elements(int animation)=>_body.Elements(animation);
    internal int AnimTime(int animation,int tick)=>_body.AnimTime(animation,tick);
    internal int ElementTime(int animation,int tick,int element)=>_body.ElementTime(animation,tick,element);
    internal (int Current,int Drawn) ElementsAt(int animation,int tick)
    {
        if(tick<1)throw new ArgumentException("Missing committed recovery AIR age.");
        int Element(int at)
        {
            if(AnimTime(animation,at)==0)return 1;
            int n=Elements(animation);
            while(n>1&&ElementTime(animation,at,n)<0)n--;
            return n;
        }
        return (Element(tick),Element(tick-1));
    }

    internal SourceLiveRecoveryFrame Enter(ref SourceActualNeutralFrame f,int seat,List<SourceActualRequest> requests)=>
        _body.AdvanceLive(ref f,null,seat,requests);

    internal SourceLiveRecoveryFrame Step(ref SourceActualNeutralFrame f,SourceLiveRecoveryFrame cursor,
        int seat,List<SourceActualRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        return _body.AdvanceLive(ref f,cursor,seat,requests);
    }

    internal void Validate(SourceActualNeutralFrame f,SourceLiveRecoveryFrame cursor)=>
        _body.ValidateLive(f,cursor);
}

// Reuse the owned hit runner, including its AST evaluator, persistent sites,
// impact requests and bit-exact position integration. The separate authenticated
// product contains no lethal lead-in, KO state or standing attack assumptions.
internal sealed partial class SourceOwnedKnockout
{
    private sealed record Release(int State,int Previous,int Animation,uint VelocityX,
        bool Peer=false,int AirTime=0,uint PositionY=0,uint VelocityY=0,int Immune=0);
    private readonly Release? _release;
    internal int LieDownTime {get;}

    internal static SourceOwnedKnockout ReadLive(byte[] wire)
    {
        ArgumentNullException.ThrowIfNull(wire);
        if(Convert.ToHexString(SHA256.HashData(wire))!=SourceLiveRecovery.Digest)
            throw new ArgumentException("Unknown living recovery product.");
        using var doc=JsonDocument.Parse(wire);
        return new SourceOwnedKnockout(doc.RootElement);
    }

    private readonly bool _publicFall;
    private bool _reverseFall;
    internal static SourceOwnedKnockout LaunchReceiver(JsonElement d)=>new(d,true,true){_reverseFall=true};
    private SourceOwnedKnockout(JsonElement d,bool peer=false,bool publicFall=false)
    {
        var release=d.GetProperty("release");
        ArchiveSha256=d.GetProperty("resources").GetProperty("archiveSha256").GetString()!;
        AttackerArchiveSha256=release.GetProperty("archive").GetString()!;
        LoadProgram(d);
        _publicFall=publicFall;
        if(publicFall)
        {
            // The last 5000 action restarts the shake AIR, then transfers to
            // 5030 before animation or position update. HitVelSet runs there.
            if(!peer || release.GetProperty("canRecover").GetBoolean())
                throw new ArgumentException("Unlinked air recovery branch.");
            LaunchX=release.GetProperty("velocity")[0].GetUInt32();
            LaunchY=release.GetProperty("velocity")[1].GetUInt32();
            ReceiverFront=Int(d.GetProperty("constants"),"front");
            ReceiverAirFront=Int(d.GetProperty("constants"),"airFront");
            YAccel=d.GetProperty("constants").GetProperty("yAccel").GetUInt32();
            _hitTime=Int(release,"hitTime");
            _release=new(5030,5000,5030,0,true);
        }
        else _release=peer?AirborneRelease(release):new(Int(release,"state"),Int(release,"previous"),
            Int(release,"animation"),release.GetProperty("velocity")[0].GetUInt32());
        var c=d.GetProperty("constants");
        _volume=Int(c,"volume");
        FallDefense=Bits(1f+Int(c,"fallDefenceUp")/100f);
        FallY=c.GetProperty("fallY").GetUInt32();
        LieDownTime=Int(c,"lieDownTime");
        if(!c.GetProperty("inheritFallX").GetBoolean()||!peer&&release.GetProperty("velocity")[1].GetUInt32()!=0)
            throw new ArgumentException("Unsupported release velocity.");
    }

    private Runner LiveEntry(SourceActualNeutralFrame f,int initialSpeed=0)
    {
        var release=_release??throw new ArgumentException("Missing living receiver program.");
        if(f.Owner!=(_reverseFall?SourceMixedOpening.FirstRoot:_publicFall?SourceMixedOpening.SecondRoot:release.Peer?SourceActualNeutralProgram.ForeignReceiverOwner:SourceActualNeutralProgram.BattleDigest)||
           f.State!=release.State||f.PreviousState!=release.Previous||f.Time!=0||f.Animation!=release.Animation||
           f.AirTime!=release.AirTime||f.VelocityX!=release.VelocityX||f.Facing is not (-1 or 1)||
           (f.Owned==null)!=release.Peer||!_reverseFall && f.Session!=null||f.ContactFreeze!=0||f.Hit!=null||f.Attack!=null||
           f.Variables.Count!=60||(release.Peer?f.Variables[20]!=0:f.Variables[59]!=0||f.Variables[30]!=0))
            throw new ArgumentException("Unproved SelfState recovery entry.");
        SourceFloat32.Bound(f.PositionX,Bits(_publicFall?600:160));
        return new Runner(this,f){Speed=initialSpeed};
    }

    private Runner ReplayLive(SourceActualNeutralFrame f,SourceLiveRecoveryFrame cursor,int initialSpeed=0)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        var release=_release??throw new ArgumentException("Missing living receiver program.");
        if(cursor.ActiveTicks<1||cursor.Facing!=f.Facing)
            throw new ArgumentException("Invalid live receiver clock.");
        var m=LiveEntry(f with{State=release.State,PreviousState=release.Previous,Time=0,
            Animation=release.Animation,AirTime=release.AirTime,PositionX=cursor.OriginX,VelocityX=release.VelocityX},initialSpeed);
        while(m.Age<cursor.ActiveTicks&&m.State!=0)m.Advance(0,null);
        if(m.State==0||m.LiveCursor!=cursor||m.Apply(f)!=f)
            throw new ArgumentException("Unreachable live receiver snapshot.");
        return m;
    }

    internal void ValidateLive(SourceActualNeutralFrame f,SourceLiveRecoveryFrame cursor)=>
        ReplayLive(f,cursor);

    internal SourceLiveRecoveryFrame AdvanceLive(ref SourceActualNeutralFrame f,SourceLiveRecoveryFrame? cursor,
        int seat,List<SourceActualRequest> requests,int initialSpeed=0)
    {
        if(seat is not (0 or 1))throw new ArgumentException("Invalid live receiver seat.");
        ArgumentNullException.ThrowIfNull(requests);
        var m=cursor==null?LiveEntry(f,initialSpeed):ReplayLive(f,cursor,initialSpeed);
        m.Advance(seat,requests);
        f=m.Apply(f);
        return m.LiveCursor;
    }

    private sealed partial class Runner
    {
        private int _down,_falls,_all0,_throw0,_all1;
        private bool _fallFlag;
        internal bool Living=>Program._release!=null;

        internal Runner(SourceOwnedKnockout program,SourceActualNeutralFrame f)
            :this(program,new SourceKnockoutFrame(0,f.Facing,f.PositionX,0,"L",0,0,0,-1,0,false),false)
        {
            State=f.State;_previous=f.PreviousState;Animation=f.Animation;Vx=f.VelocityX;
            var release=program._release!;
            Tick=release.AirTime;Y=release.PositionY;Vy=release.VelocityY;
            if(program._publicFall)Hit=program._hitTime;
            _fallFlag=release.Peer;
            _down=program.LieDownTime;
        }

        internal SourceLiveRecoveryFrame LiveCursor=>new(Age,_entry.Facing,_entry.OriginX,Y,Vy,
            Speed,_down,Explod,_falls,_throw0,Math.Max(_all0,_all1));

        // char.go:12300 decrements before the next action. Legacy value and
        // value2 overwrite slots 0 and 1 independently, including the final
        // slot-0 renewal on the same tick as the transfer to standing.
        private void BeginRecoveryTick()
        {
            // On entry the outgoing body has already run this tick.
            _all0=Age==0?Program._release!.Immune:Math.Max(0,_all0-1);
            _all1=Math.Max(0,_all1-1);
            _throw0=Math.Max(0,_throw0-1);
        }

        private void Exclude(int slot,int mask,int duration)
        {
            const int all=1|2|4,throws=(1<<7)|(1<<10)|(1<<13);
            switch(slot,mask)
            {
                case (0,all):_all0=duration;_throw0=0;break;
                case (0,throws):_throw0=duration;_all0=0;break;
                case (1,all):_all1=duration;break;
                default:throw new ArgumentException("Unsupported recovery exclusion.");
            }
        }

        // char.go:12512 runs the get-up check after 5110's controllers,
        // before PosUpdate. Its ChangeState runs the new body immediately.
        private bool TryGetUp()
        {
            if(State!=5110||Time<1||_down>0)return false;
            _previous=State;State=5120;Time=0;
            return true;
        }

        private void FinishRecoveryTick()
        {
            // char.go:12611-12640 and 12888-12899. Only the first fall is
            // linked. Once MoveType becomes idle the receiver leaves the
            // attacker's target set and its fall defense resets.
            if(State==5100&&Time==1)_falls++;
            if(State==5110&&_down>0)_down--;
            if(State==5120){_falls=0;_fallFlag=false;_down=Program.LieDownTime;}
        }

        private void SetFall(int value)=>_fallFlag=value!=0;

        private void ReturnControl(int ctrl)
        {
            if(_previous!=5120||ctrl!=1||!_fallFlag||Vx!=0||Vy!=0||Y!=0)
                throw new ArgumentException("Invalid standing recovery handoff.");
            // HitFallSet is visible within the action. Idle processing clears
            // the flag again. Do not consume the host's first standing tick.
            _fallFlag=false;
            Age++;
        }
    }
}
