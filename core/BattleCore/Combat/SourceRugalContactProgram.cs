using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
namespace NewKOF.BattleCore.Combat;

public sealed record SourceRugalContactBoundary(int Frame,int AttackerSeat,int AttackElement,int ReceiverElement,int AttackBox,int HurtBox,
    uint OverlapX,uint OverlapY,uint AttackerX,uint ReceiverX,int ReceiverFacing,SourceRugalHitReceipt Hit,SourceGroundHitClockFrame InitialClock,
    int AttackerFreeze,string Product);

/// <summary>Standalone receiver continuation from a proved contact boundary,
/// distinct from a full two-root hitpause scheduler.</summary>
public sealed record SourceRugalReceiverFrame(SourceRugalContactBoundary Contact,SourceGroundHitClockFrame Clock,uint PositionX,
    int Life,int AttackerPower,int ReceiverPower,int Elapsed,int AttackerFreeze,bool Paid,SourceRugalOwnedFrame Origin);
public sealed record SourceRugalReceiverStep(SourceRugalReceiverFrame After,SourceGroundHitStep Reaction);

public sealed class SourceRugalContactProgram
{
    internal const string Digest="182a2e644d9f7bf3fad2e528ba05c538a80ce55d7c1ec9e69ba36454b539eeeb";
    private readonly JsonElement _d;
    private readonly int[][][] _attack,_hurt;
    private readonly int[] _attackTime,_receiverTime;
    private readonly SourceCommonGroundHitProgram _body;
    private readonly int _pause,_shake,_hitTime,_slide,_activation;
    private readonly float _localVelocity,_stand,_crouch;
    private static uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
    private static float F(uint v)=>BitConverter.UInt32BitsToSingle(v);
    public static SourceRugalContactProgram Parse(byte[] normal,byte[] contact)
    {
        if(Convert.ToHexString(SHA256.HashData(normal)).ToLowerInvariant()!=SourceRugalNormalAttack.Digest||
           Convert.ToHexString(SHA256.HashData(contact)).ToLowerInvariant()!=Digest)
            throw new ArgumentException("Unproved contact source product.");
        using var d=JsonDocument.Parse(contact);using var n=JsonDocument.Parse(normal);
        return new(d.RootElement,n.RootElement);
    }
    private SourceRugalContactProgram(JsonElement d,JsonElement n)
    {
        _d=d.Clone();
        static int[][][] Boxes(JsonElement x)=>x.EnumerateArray().Select(f=>f.EnumerateArray().Select(b=>b.EnumerateArray().Select(v=>v.GetInt32()).ToArray()).ToArray()).ToArray();
        static int[] Times(JsonElement x)=>x.EnumerateArray().Select(v=>v.GetInt32()).ToArray();
        _attack=Boxes(n.GetProperty("boxes"));_hurt=Boxes(d.GetProperty("hurt"));
        _attackTime=Times(n.GetProperty("durations"));_receiverTime=Times(d.GetProperty("durations"));
        var trigger=n.GetProperty("controllers")[2].GetProperty("groups")[0].EnumerateArray()
            .Single(x=>x.GetProperty("kind").GetString()=="legacy-animelem");
        if(trigger.GetProperty("value").GetString()!="=")throw new ArgumentException("Unproved contact activation.");
        var args=trigger.GetProperty("args");
        int Slot(int i)=>int.Parse(args[i].GetProperty("value").GetString()!,CultureInfo.InvariantCulture);
        int element=Slot(0);
        if(element<1||element>_attackTime.Length||Slot(1)<0||Slot(1)>=_attackTime[element-1])
            throw new ArgumentException("Unproved source activation clock.");
        _activation=_attackTime.Take(element-1).Sum()+Slot(1);
        _body=SourceCommonGroundHitProgram.Parse(d.GetProperty("groundHit"));
        _pause=d.GetProperty("pause")[0].GetInt32();_shake=d.GetProperty("pause")[1].GetInt32();
        _hitTime=d.GetProperty("hitTime").GetInt32();_slide=d.GetProperty("slide").GetInt32();
        float Eval(JsonElement x)
        {
            var k=x.GetProperty("kind").GetString();var a=x.GetProperty("args");var v=x.GetProperty("value").GetString();
            return k switch{"number"=>float.Parse(v!,CultureInfo.InvariantCulture),"unary" when v=="-"=>-Eval(a[0]),
                "binary" when v=="/"=>Eval(a[0])/Eval(a[1]),_=>throw new ArgumentException("Unproved ground velocity expression.")};
        }
        _localVelocity=Eval(d.GetProperty("velocity"));
        _stand=float.Parse(d.GetProperty("standFriction").GetString()!,CultureInfo.InvariantCulture);
        _crouch=float.Parse(d.GetProperty("crouchFriction").GetString()!,CultureInfo.InvariantCulture);
    }
    internal int TerminalAnimTime(SourceRugalReceiverFrame f)=>_body.SourceAnimTime(f.Clock.Reaction.Animation,f.Clock.Reaction.ControlTick);
    internal void Admit(float gap,bool mirror)
    {
        if(mirror||!float.IsFinite(gap)||gap<=15+_d.GetProperty("standingWidth").GetInt32())
            throw new ArgumentException("Unproved contact peer or body overlap.");
    }
    private SourceGroundHitClock Bind(int receiverFacing)
    {
        if(receiverFacing is not(-1 or 1))throw new ArgumentException("Invalid receiver facing.");
        var c=new SourceGroundHitContact(_d.GetProperty("groundType").GetInt32(),_d.GetProperty("animType").GetInt32(),
            Bits(_localVelocity*receiverFacing),receiverFacing,_slide,Bits(_stand),Bits(_crouch));
        return new(_body,c,_shake,_hitTime,_pause-1,Digest);
    }
    private static int Element(int[] durations,int tick)
    {
        for(int i=0;i<durations.Length;i++){if(tick>=0&&tick<durations[i])return i;tick-=durations[i];}
        throw new ArgumentException("Unproved AIR contact tick.");
    }
    private static (float L,float R,float T,float B) World(int[] rect,uint x,int facing)
        =>facing==1?(F(x)+rect[0],F(x)+rect[2],rect[1],rect[3]):(F(x)-rect[2],F(x)-rect[0],rect[1],rect[3]);
    internal SourceRugalContactBoundary? Probe(SourceRugalOwnedFrame f)
    {
        if(f.Normal?.ActiveHit is not {} hit||f.Motion.State!=200)return null;
        int after=f.Global.Command.Frame;
        return Find(after-1,f.Global.Command.Seat,f.Motion.PositionX,f.PeerX,f.Motion.AirTime,hit,f.PeerIdle is {} idle?idle.AirTime-1:null);
    }
    private SourceRugalContactBoundary? Find(int frame,int seat,uint actorX,uint peerX,int attackAir,SourceRugalHitReceipt hit,int? receiverTick=null)
    {
        int facing=seat==0?1:-1;
        if(seat is not(0 or 1)||frame<0||attackAir<_activation+1||attackAir>_attackTime.Sum())throw new ArgumentException("Unproved contact owner clock.");
        Admit((F(peerX)-F(actorX))*facing,false);
        int ai=Element(_attackTime,attackAir-1),hi=Element(_receiverTime,receiverTick??frame%_receiverTime.Sum());
        for(int i=0;i<_attack[ai].Length;i++)for(int j=0;j<_hurt[hi].Length;j++)
        {
            var a=World(_attack[ai][i],actorX,facing);var b=World(_hurt[hi][j],peerX,-facing);
            float x=MathF.Min(a.R,b.R)-MathF.Max(a.L,b.L),y=MathF.Min(a.B,b.B)-MathF.Max(a.T,b.T);
            if(x<0||y<0)continue;
            return new(frame,seat,ai+1,hi+1,i,j,Bits(x),Bits(y),actorX,peerX,-facing,hit,Bind(-facing).Enter(false),_pause-1,Digest);
        }
        return null;
    }
    internal void RequireSecondContact(SourceRugalOwnedFrame f)
    {
        if(f.PeerIdle is not {} idle||Find(f.Global.Command.Frame+_activation,f.Global.Command.Seat,
           f.Motion.PositionX,f.PeerX,_activation+1,f.Receiver!.Contact.Hit,(idle.AirTime+_activation)%_receiverTime.Sum()) is null)
            throw new ArgumentException("Unproved second contact geometry.");
    }
    internal void Verify(SourceRugalOwnedFrame f,SourceRugalContactBoundary c)
    {
        if(f.Global.Command.EnemyName!="Krizalid"||Probe(f)!=c||f.Motion.AirTime!=_activation+1)
            throw new ArgumentException("Unproved contact boundary receipt.");
    }
    public SourceRugalReceiverFrame Open(SourceRugalOwnedFrame f)
    {
        SourceRugalOwnedSession.ValidateFrame(f);
        var c=f.PendingContact??throw new ArgumentException("Contact not acquired.");
        Verify(f,c);
        return Initial(f,c);
    }
    private SourceRugalReceiverFrame Initial(SourceRugalOwnedFrame f,SourceRugalContactBoundary c)
    {
        if(f.PriorReceiver is {} previous)
        {
            ValidateReceiver(previous);
            if(!previous.Clock.Reaction.TerminalRequested||previous.Life<=c.Hit.Damage)
                throw new ArgumentException("Unproved prior settlement or KO.");
        }
        return new(c,c.InitialClock,c.ReceiverX,f.PriorReceiver?.Life??_d.GetProperty("receiverLife").GetInt32(),
            f.PriorReceiver?.AttackerPower??0,f.PriorReceiver?.ReceiverPower??0,0,c.AttackerFreeze,false,f);
    }
    private SourceRugalReceiverStep Advance(SourceRugalReceiverFrame f)
    {
        var step=Bind(f.Contact.ReceiverFacing).Step(f.Clock,false);
        uint dx=f.Contact.ReceiverFacing==1?step.Reaction.LocalDisplacementX:SourceFloat32.Negate(step.Reaction.LocalDisplacementX);
        var after=f with{Clock=step.After,PositionX=SourceFloat32.Add(f.PositionX,dx),
            Life=f.Paid?f.Life:f.Life-f.Contact.Hit.Damage,
            AttackerPower=f.Paid?f.AttackerPower:checked(f.AttackerPower+f.Contact.Hit.HitPower),
            ReceiverPower=f.Paid?f.ReceiverPower:checked(f.ReceiverPower+f.Contact.Hit.GivePower),
            Elapsed=f.Elapsed+1,AttackerFreeze=Math.Max(0,f.AttackerFreeze-1),Paid=true};
        return new(after,step.Reaction);
    }
    internal void ValidateReceiver(SourceRugalReceiverFrame f)
    {
        var c=f.Contact;
        SourceRugalOwnedSession.ValidateFrame(f.Origin);
        Verify(f.Origin,c);
        if(f.Origin.PendingContact!=c||c.Product!=Digest||f.Elapsed is <0 or >120||c.Hit.Damage is <74 or >81||
           c.Hit.SoundGroup!=5||c.Hit.SoundSample is not(0 or 10)||c.Hit.HitPower!=59||c.Hit.GuardPower!=59||c.Hit.GivePower!=15||c.Hit.GiveGuardPower!=15||
           Find(c.Frame,c.AttackerSeat,c.AttackerX,c.ReceiverX,_activation+1,c.Hit,f.Origin.PeerIdle is {} idle?idle.AirTime-1:null)!=c)
            throw new ArgumentException("Unproved receiver continuation.");
        var expected=Initial(f.Origin,c);
        for(int n=0;n<f.Elapsed;n++)expected=Advance(expected).After;
        if(f!=expected)throw new ArgumentException("Unproved receiver cursor.");
    }
    public SourceRugalReceiverStep StepReceiver(SourceRugalReceiverFrame f)
    {
        ValidateReceiver(f);
        if(f.Clock.Reaction.TerminalRequested)throw new ArgumentException("Terminal receiver cursor.");
        return Advance(f);
    }
}
