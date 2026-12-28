using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceRugalFirstNormalReceipt(InputBits Raw,float InitialGap,int Facing,int Seed,int Scale,int State,
    int ActivationTime,int ContactTime,int Element,int AttackBox,int HurtBox,uint OverlapX,uint OverlapY,SourceRugalNormalSetHit Hit);

public sealed record SourceRugalScheduledLatch(SourceRugalNormalSetFrame Before,int Scale,SourceRugalNormalSetHit Hit)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public uint? DamageFactor{get;init;}
}
public sealed record SourceRugalScheduledContact(int Frame,int State,int ContactTime,int Element,int AttackBox,int HurtBox,
    uint OverlapX,uint OverlapY,uint AttackerX,uint ReceiverX,int AttackerFreeze,SourceGroundHitClockFrame InitialClock,SourceRugalScheduledLatch Latch);

public sealed record SourceRugalFarReceiverFrame(SourceRugalOwnedFrame Origin,SourceGroundHitClockFrame Clock,
    int Life,int AttackerPower,int ReceiverPower,int Elapsed)
{
    [System.Text.Json.Serialization.JsonIgnore] public int AttackerFreeze=>Math.Max(0,10-Elapsed);
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public uint? MovedX{get;init;}
    [System.Text.Json.Serialization.JsonIgnore] public uint PositionX=>MovedX??Origin.PeerX;
}

/// <summary>Bounded first collision against the verified quiet standing peer.
/// Authored positive body and native display geometry, no actual match scheduler,
/// no post-contact attacker continuation or payment. Trip requires a separate receiver.</summary>
public sealed class SourceRugalFirstNormalContact
{
    internal const string Product="q100-rugal-normal-set+native-geometry+kriz-ground";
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
    internal SourceRugalScheduledLatch Latch(SourceRugalNormalSetFrame before,SourceRugalNormalSetStep step,uint? factor=null)
    {
        if(step.HitDefs.Count!=1)throw new ArgumentException("Unproved scheduled HitDef count.");
        var result=new SourceRugalScheduledLatch(before,step.After.Var50,step.HitDefs[0]){DamageFactor=factor};
        ValidateLatch(step.After,result);
        return result;
    }
    internal void ValidateLatch(SourceRugalNormalSetFrame after,SourceRugalScheduledLatch latch)
    {
        var before=latch.Before;
        if(after.Returned||after.OriginalState!=before.OriginalState||after.Raw!=before.Raw||after.BodyGap!=before.BodyGap||
           after.Facing!=before.Facing||after.Random.InitialSeed!=before.Random.InitialSeed||
           after.Time<=before.Time||before.Time!=LatestActivation(after.OriginalState,after.Time)||
           after.Random.Draws!=before.Random.Draws+3*(after.Time-before.Time)+_body.PositiveDraws(after.OriginalState,after.Time)-_body.PositiveDraws(before.OriginalState,before.Time))
            throw new ArgumentException("Unproved active source HitDef lifetime.");
        var random=new SourceRandomFrame(before.Random);
        // Source quiet negative prefix: ordinal 32 VarRandom v50, then two
        // other proved draws. The body uses the freshly written v50.
        int scale=random.NextRange(95,105);random.Next();random.Next();
        var hit=_body.StepScheduled(before,random.State,scale,latch.DamageFactor is uint bits?BitConverter.UInt32BitsToSingle(bits):1f);
        if(scale!=latch.Scale||hit.HitDefs.Count!=1||hit.HitDefs[0]!=latch.Hit)
            throw new ArgumentException("Unproved latched source HitDef.");
    }
    internal static int LatestActivation(int state,int afterTime)=>state switch
    {
        200 when afterTime>=7=>6,205 when afterTime>=4=>3,210 when afterTime>=18=>17,
        215 when afterTime>=10=>9,215 when afterTime>=7=>6,220 when afterTime>=8=>7,225 when afterTime>=5=>4,
        230 when afterTime>=16=>15,230 when afterTime>=13=>12,235 when afterTime>=25=>24,235 when afterTime>=7=>6,
        400 when afterTime>=4=>3,410 when afterTime>=10=>9,420 when afterTime>=5=>4,430 when afterTime>=13=>12,_=>-1
    };
    internal SourceRugalScheduledContact? ProbeScheduled(SourceRugalOwnedFrame f,SourceRugalScheduledLatch? latch)
    {
        if(f.FarNormalSet?.Cursor is not {} body||body.Returned)
        {
            if(latch!=null)throw new ArgumentException("Idle body retained HitDef.");
            return null;
        }
        int active=LatestActivation(body.OriginalState,body.Time);
        if(active<0)
        {
            if(latch!=null)throw new ArgumentException("Premature latched HitDef.");
            return null;
        }
        if(latch==null||latch.DamageFactor!=null)throw new ArgumentException("Missing or foreign latched source HitDef.");
        ValidateLatch(body,latch);
        float gap=(BitConverter.UInt32BitsToSingle(f.PeerX)-BitConverter.UInt32BitsToSingle(f.Motion.PositionX))*body.Facing;
        var overlap=_geometry.FirstAt(body.OriginalState,body.AirTime-1,body.Facing,gap);
        if(overlap is not {} c)return null;
        var clock=Bind(body.OriginalState,latch.Hit,-body.Facing,
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{Latch=latch,Frame=f.Global.Command.Frame-1}))));
        return new(f.Global.Command.Frame-1,body.OriginalState,body.Time-1,c.Element,c.Attack,c.Hurt,c.Geometry.OverlapX,c.Geometry.OverlapY,
            f.Motion.PositionX,f.PeerX,clock.InitialAttackerPause-1,clock.Enter(false),latch);
    }
    internal SourceRugalWideBoundary? ProbeWide(SourceRugalOwnedFrame f,SourceRugalNormalSetFrame body,SourceRugalScheduledLatch? latch)
    {
        int active=LatestActivation(body.OriginalState,body.Time);
        if(active<0)
        {
            if(latch!=null)throw new ArgumentException("Premature wide HitDef.");
            return null;
        }
        if(latch==null||latch.DamageFactor!=null)throw new ArgumentException("Missing or foreign wide HitDef.");
        ValidateLatch(body,latch);
        float gap=(BitConverter.UInt32BitsToSingle(f.PeerX)-BitConverter.UInt32BitsToSingle(f.Motion.PositionX))*body.Facing;
        var overlap=_geometry.FirstAt(body.OriginalState,body.AirTime-1,body.Facing,gap);
        if(overlap is not {} c)return null;
        SourceGroundHitClockFrame? receiver=body.State==430?null:Bind(body.OriginalState,latch.Hit,-body.Facing,
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{Latch=latch,Frame=f.Global.Command.Frame-1})))).Enter(false);
        return new(f.Global.Command.Frame-1,body.OriginalState,body.Time-1,c.Element,c.Attack,c.Hurt,c.Geometry.OverlapX,c.Geometry.OverlapY,
            f.Motion.PositionX,f.PeerX,int.Parse(_rows[body.State][latch.Hit.Site].GetProperty("params").GetProperty("pausetime").GetString()!.Split(',')[0],CultureInfo.InvariantCulture)-1,receiver,latch);
    }
    private SourceGroundHitClock BindWide(SourceRugalWideBoundary contact)
        =>Bind(contact.State,contact.Latch.Hit,-contact.Latch.Before.Facing,
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{Latch=contact.Latch,Frame=contact.Frame}))));
    internal SourceRugalFarReceiverFrame OpenWide(SourceRugalOwnedFrame origin)
    {
        var track=origin.WideNormalSet??throw new ArgumentException("Missing wide owner.");
        if(track.Settlement!=true||track.Receiver!=null||track.Cursor==null||track.Pending is not {InitialClock:not null} contact||
           ProbeWide(origin,track.Cursor,track.Latch)!=contact)
            throw new ArgumentException("Unproved wide receiver origin.");
        SourceRugalOwnedSession.ValidateFrame(origin);
        var clock=BindWide(contact).Enter(false);
        if(clock!=contact.InitialClock)throw new ArgumentException("Unproved wide receiver clock.");
        return new(origin,clock,1200,0,0,0);
    }
    private SourceRugalFarReceiverFrame AdvanceWide(SourceRugalFarReceiverFrame f)
    {
        var contact=f.Origin.WideNormalSet!.Pending!;
        var step=BindWide(contact).Step(f.Clock,false);
        if(f.Elapsed<10&&(step.Reaction.LocalDisplacementX!=0||step.After.Reaction.TerminalRequested))
            throw new ArgumentException("Unproved wide frozen receiver movement.");
        uint dx=contact.InitialClock!.Value.Reaction.Contact.Facing==1?step.Reaction.LocalDisplacementX:SourceFloat32.Negate(step.Reaction.LocalDisplacementX);
        uint moved=SourceFloat32.Add(f.PositionX,dx);
        return f with{Clock=step.After,Elapsed=f.Elapsed+1,MovedX=moved==f.Origin.PeerX?null:moved,
            Life=f.Elapsed==0?f.Life-contact.Latch.Hit.Damage:f.Life,
            AttackerPower=f.Elapsed==0?f.AttackerPower+contact.Latch.Hit.HitPower:f.AttackerPower,
            ReceiverPower=f.Elapsed==0?f.ReceiverPower+contact.Latch.Hit.GivePower:f.ReceiverPower};
    }
    internal void ValidateWideReceiver(SourceRugalFarReceiverFrame f)
    {
        int maximum=f.Origin.WideNormalSet?.IdleProduct!=null?31:10;
        if(f.Elapsed<0||f.Elapsed>maximum)throw new ArgumentException("Unproved wide receiver history.");
        var expected=OpenWide(f.Origin);
        for(int k=0;k<f.Elapsed;k++)expected=AdvanceWide(expected);
        if(expected.Clock!=f.Clock||expected.Life!=f.Life||expected.AttackerPower!=f.AttackerPower||
           expected.ReceiverPower!=f.ReceiverPower||expected.MovedX!=f.MovedX)
            throw new ArgumentException("Unproved wide receiver history.");
    }
    internal SourceRugalFarReceiverFrame StepWideReceiver(SourceRugalFarReceiverFrame f)
    {
        ValidateWideReceiver(f);
        if(f.Clock.Reaction.TerminalRequested||f.Elapsed>=10&&f.Origin.WideNormalSet?.IdleProduct==null)
            throw new ArgumentException("Unproved wide post-freeze phase.");
        return AdvanceWide(f);
    }
    private SourceGroundHitClock BindScheduled(SourceRugalScheduledContact contact)
        =>Bind(contact.State,contact.Latch.Hit,-contact.Latch.Before.Facing,
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{Latch=contact.Latch,Frame=contact.Frame}))));
    internal SourceRugalFarReceiverFrame OpenScheduled(SourceRugalOwnedFrame origin)
    {
        var track=origin.FarNormalSet??throw new ArgumentException("Missing contact owner.");
        if(!track.Settlement||track.Receiver!=null||track.Pending is not {} contact||
           ProbeScheduled(origin,track.Latch)!=contact)
            throw new ArgumentException("Unproved frozen receiver origin.");
        SourceRugalOwnedSession.ValidateFrame(origin);
        var clock=BindScheduled(contact).Enter(false);
        if(clock!=contact.InitialClock)throw new ArgumentException("Unproved source receiver start.");
        return new(origin,clock,1200,0,0,0);
    }
    internal void ValidateScheduledReceiver(SourceRugalFarReceiverFrame f)
    {
        if(f.Elapsed<0||f.Elapsed>(f.Origin.FarNormalSet?.Recovery==true?31:10))throw new ArgumentException("Unproved frozen receiver duration.");
        var expected=OpenScheduled(f.Origin);
        for(int i=0;i<f.Elapsed;i++)expected=AdvanceScheduled(expected);
        if(expected.Clock!=f.Clock||expected.Life!=f.Life||expected.AttackerPower!=f.AttackerPower||
           expected.ReceiverPower!=f.ReceiverPower||expected.Elapsed!=f.Elapsed||expected.MovedX!=f.MovedX)
            throw new ArgumentException("Unproved receiver freeze/payment receipt.");
    }
    private SourceRugalFarReceiverFrame AdvanceScheduled(SourceRugalFarReceiverFrame f)
    {
        var contact=f.Origin.FarNormalSet!.Pending!;
        var step=BindScheduled(contact).Step(f.Clock,false);
        if(f.Elapsed<10&&(step.Reaction.LocalDisplacementX!=0||step.After.Reaction.TerminalRequested))
            throw new ArgumentException("Unproved receiver movement during freeze.");
        uint dx=contact.InitialClock.Reaction.Contact.Facing==1?step.Reaction.LocalDisplacementX:SourceFloat32.Negate(step.Reaction.LocalDisplacementX);
        uint moved=SourceFloat32.Add(f.PositionX,dx);
        return f with{Clock=step.After,Elapsed=f.Elapsed+1,MovedX=moved==f.Origin.PeerX?null:moved,
            Life=f.Elapsed==0?f.Life-contact.Latch.Hit.Damage:f.Life,
            AttackerPower=f.Elapsed==0?f.AttackerPower+contact.Latch.Hit.HitPower:f.AttackerPower,
            ReceiverPower=f.Elapsed==0?f.ReceiverPower+contact.Latch.Hit.GivePower:f.ReceiverPower};
    }
    internal int LaterAnimTime(SourceGroundHitClockFrame clock)=>_receiver.SourceAnimTime(clock.Reaction.Animation,clock.Reaction.ControlTick);
    internal int TerminalAnimTime(SourceRugalFarReceiverFrame f)=>_receiver.SourceAnimTime(f.Clock.Reaction.Animation,f.Clock.Reaction.ControlTick);
    internal SourceRugalFarReceiverFrame StepScheduledReceiver(SourceRugalFarReceiverFrame prior)
    {
        ValidateScheduledReceiver(prior);
        if(prior.Clock.Reaction.TerminalRequested||prior.Elapsed>=10&&prior.Origin.FarNormalSet?.Recovery!=true)
            throw new ArgumentException("Unproved post-freeze receiver continuation.");
        return AdvanceScheduled(prior);
    }
    public SourceGroundHitClock OpenReceiver(SourceRugalFirstNormalReceipt witness)
    {
        if(ObserveFirst(witness.Raw,witness.InitialGap,witness.Facing,witness.Seed,witness.Scale)!=witness)
            throw new ArgumentException("Unproved first contact receipt.");
        return Bind(witness.State,witness.Hit,-witness.Facing,
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(witness))));
    }
    internal SourceGroundHitClock BindLater(SourceRugalScheduledLatch latch,int frame) => Bind(latch.Before.OriginalState,latch.Hit,-latch.Before.Facing,
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{Latch=latch,Frame=frame}))));
    private SourceGroundHitClock Bind(int state,SourceRugalNormalSetHit hit,int facing,string owner)
    {
        var row=_rows[state][hit.Site];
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
        var c=new SourceGroundHitContact(ground,anim,Bits(Number(velocity[0])/Number(velocity[1])*facing),facing,
            I(Text("ground.slidetime")),Bits(_stand),Bits(_crouch));
        return new(_receiver,c,I(pause[1]),I(Text("ground.hittime"))+1,I(pause[0])-1,owner);
    }
}
