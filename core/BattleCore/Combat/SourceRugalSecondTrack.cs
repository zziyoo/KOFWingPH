using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using System.Text.Json;
namespace NewKOF.BattleCore.Combat;

/// <summary>Independent second original HitDef epoch. First paid receiver stays immutable.</summary>
public sealed record SourceRugalSecondTrack(SourceRugalOwnedFrame Origin,SourceRugalScheduledLatch Latch,
    int ContactFrame,int AttackElement,int ReceiverElement,SourceRugalGeometryProbe Geometry,SourceGroundHitClockFrame InitialClock,
    SourceGroundHitClockFrame Clock,int Elapsed,uint PositionX,SourceRugalPeerIdleFrame? Idle=null)
{
    [System.Text.Json.Serialization.JsonIgnore] public int AttackerFreeze=>Math.Max(0,10-Elapsed);
    [System.Text.Json.Serialization.JsonIgnore] public int Life=>Origin.WideNormalSet!.Receiver!.Life-(Elapsed>0?Latch.Hit.Damage:0);
    [System.Text.Json.Serialization.JsonIgnore] public int AttackerPower=>Origin.WideNormalSet!.Receiver!.AttackerPower+(Elapsed>0?Latch.Hit.HitPower:0);
    [System.Text.Json.Serialization.JsonIgnore] public int ReceiverPower=>Origin.WideNormalSet!.Receiver!.ReceiverPower+(Elapsed>0?Latch.Hit.GivePower:0);
}

public sealed partial class SourceRugalOwnedSession
{
    private SourceReactionGeometry? _wideTwoHitGeometry;
    public static SourceRugalOwnedSession ParseWideTwoHit(byte[] global,byte[] slice,byte[] ids,byte[] motion,byte[] horizontal,
        byte[] normals,byte[] geometry,byte[] peer,byte[] crouch,byte[] idle,byte[] reactionGeometry)
    {
        var p=Parse(global,slice,ids,motion,horizontal,wideNormalSet:normals,wideGeometry:geometry,widePeer:peer,wideCrouch:crouch,wideSettlement:true,wideIdlePeer:idle,wideEarlyReturn:true);
        p._wideTwoHitGeometry=SourceReactionGeometry.Parse(reactionGeometry);return p;
    }
    private SourceRugalOwnedStep CreateSecondContact(SourceRugalOwnedFrame f,SourceRugalFarReceiverFrame first,
        SourceRugalPrefixStep global,SourceOwnedMotionStep motion,SourceRugalNormalSetStep body,string[] commands,uint gap)
    {
        var track=f.WideNormalSet!;var before=track.Cursor!;var after=body.After;
        if(before.OriginalState!=215||before.Time!=9||after.Time!=10||track.Pending!.Latch.Hit.Site!=2||body.HitDefs.Count!=1||body.HitDefs[0].Site!=3||
           first.Clock.Reaction.TerminalRequested||first.Clock.Reaction.Posture!="S"||first.Clock.Reaction.State!=5001||after.Position!=0||
           global.After.FloatBank[20]!=Bits(.5f)||body.HitDefs[0].HitFlag!="MAF"||body.HitDefs[0].Attribute!="S,NA")
            throw new ArgumentException("Unproved second source activation or damage factor.");
        var latch=_wideContact!.Latch(before,body,global.After.FloatBank[20]);
        int ae=_wideTwoHitGeometry!.AttackElement(215,after.AirTime),he=_wideTwoHitGeometry.ReceiverElement(first.Clock.Reaction.Animation,first.Clock.Reaction.ControlTick);
        var probe=_wideTwoHitGeometry.Probe(215,ae,first.Clock.Reaction.Animation,he,after.Facing,-after.Facing,Float(motion.After.PositionX),0,Float(first.PositionX),0);
        if(!probe.Hit)throw new ArgumentException("Unproved second source overlap; no settlement.");
        var clock=_wideContact.BindLater(latch,f.Global.Command.Frame).Enter(false);
        var second=new SourceRugalSecondTrack(f,latch,f.Global.Command.Frame,ae,he,probe,clock,clock,0,first.PositionX);
        var next=f with{Global=global.After,Motion=motion.After,PeerX=first.PositionX,WideNormalSet=track with{Cursor=after,Receiver=first,Second=second}};
        ValidateFrame(next);return new(next,global,motion,commands,gap);
    }
    private static void ValidateSecondFrame(SourceRugalOwnedFrame f,SourceRugalWideNormalTrack track)
    {
        var s=track.Second!;var origin=s.Origin;var o=origin.WideNormalSet;var cursor=track.Cursor;var r=track.Receiver;
        if(track.TwoHit!=true||o is not{TwoHit:true,Second:null,Cursor:{OriginalState:215,Time:9},Receiver:{Elapsed:12}}||cursor==null||r==null||
           s.Latch.Before!=o.Cursor||s.Latch.DamageFactor!=Bits(.5f)||s.Latch.Hit.Site!=3||s.Latch.Hit.Damage is <45 or >49||s.Latch.Hit.HitPower!=100||s.Latch.Hit.GivePower!=15||
           s.ContactFrame!=origin.Global.Command.Frame||!s.Geometry.Hit||s.AttackElement!=6||s.ReceiverElement!=1||s.InitialClock.Reaction.State!=5000||
           s.Elapsed is <0 or >31||s.Clock.Owner!=s.InitialClock.Owner||s.Clock.Reaction.Contact!=s.InitialClock.Reaction.Contact||
           JsonSerializer.Serialize(r.Origin)!=JsonSerializer.Serialize(o.Receiver.Origin)||r.Elapsed!=13||r.Life!=o.Receiver.Life||r.AttackerPower!=o.Receiver.AttackerPower||r.ReceiverPower!=o.Receiver.ReceiverPower||
           track.Pending!=o.Pending||track.Latch!=o.Latch||track.AnchorX!=o.AnchorX||track.Product!=o.Product||track.Geometry!=o.Geometry||track.Crouch!=o.Crouch||track.Settlement!=true||track.IdleProduct!=o.IdleProduct||track.EarlyReturn!=true||track.Idle!=null||track.Walk!=null||track.CrouchCursor!=null||
           f.PeerX!=s.PositionX||f.Motion.PositionX!=origin.Motion.PositionX||f.Motion.VelocityX!=0||f.Motion.Facing!=origin.Motion.Facing||f.Palette!=origin.Palette||f.Origin!=origin.Origin||
           cursor.OriginalState!=215||cursor.Raw!=InputBits.HeavyPunch||cursor.Position!=0||cursor.Facing!=f.Motion.Facing||cursor.Random!=f.Global.Random||cursor.Var50!=f.Global.IntBank[50]||
           f.Global.ExtraDraws!=origin.Global.ExtraDraws+1||f.Global.Random.Draws!=3L*f.Global.Command.Frame+f.Global.ExtraDraws||f.Global.Random.InitialSeed!=origin.Global.Random.InitialSeed||
           f.Global.Command.Seat!=origin.Global.Command.Seat||f.Global.Command.RootId!=origin.Global.Command.RootId||f.Global.Command.EnemyId!=origin.Global.Command.EnemyId||f.Global.Command.EnemyName!=origin.Global.Command.EnemyName||f.Global.Command.EnemyAuthor!=origin.Global.Command.EnemyAuthor||f.Global.Product!=origin.Global.Product||f.Global.Phase!=2||f.Global.IntBank is not{Count:60}||f.Global.FloatBank is not{Count:60}||f.Global.IntBank[12]!=0||f.Motion.Var10!=f.Global.IntBank[10]||f.Motion.Var30!=f.Global.IntBank[30]||f.Motion.Var30!=f.Origin||f.Global.Command.Frame>600||f.LastDirection!=0||f.LastForward!=-1||f.LastBack!=-1||!SourceFloat32.Finite(f.PeerX)||Float(Gap(f)) is <40 or >380||f.Global.LastGameTime!=f.Origin+f.Global.Command.Frame-1||f.OpeningHandoff!=null||f.OpeningCursor!=null||f.FarNormalSet!=null||f.Normal!=null||f.Receiver!=null||f.PendingContact!=null||f.PriorReceiver!=null||f.PeerIdle!=null||f.ContactProduct!=null||f.ContinueContact||f.RepeatContact||f.PeerIdleProduct!=null||f.CrouchProduct!=null||f.CrouchCursor!=null||f.OpeningSpecialPause!=null)
            throw new ArgumentException("Unproved second source ledger.");
        f.Global.Random.Validate();
        int idle=Math.Max(0,(s.Idle?.Time??1)-1),elapsed=s.Elapsed+idle;
        bool terminal=s.Elapsed==31;int clockTicks=s.Elapsed-(terminal?1:0);
        if(s.InitialClock.ActiveTicks!=0||s.InitialClock.Shake!=12||s.InitialClock.Hit!=18||s.InitialClock.Reaction.Time!=0||
           s.Clock.ActiveTicks!=clockTicks||s.Clock.Shake!=Math.Max(0,12-clockTicks)||s.Clock.Hit!=Math.Max(-1,18-Math.Max(0,clockTicks-11))||
           s.Clock.Reaction.State!=(s.Elapsed<=12?5000:5001)||s.Clock.Reaction.Control!=terminal||s.Clock.Reaction.TerminalRequested!=terminal||
           s.Clock.Reaction.Fingerprint!=s.InitialClock.Reaction.Fingerprint||(!terminal&&s.Clock.Reaction.Time!=(s.Elapsed<=12?clockTicks:clockTicks-12))||
           (s.Elapsed<=10&&s.PositionX!=r.PositionX)||s.Idle is {} ip&&(ip.Time<1||ip.Time>5||ip.Animation!=0||ip.PositionX!=s.PositionX||ip.Facing!=-cursor.Facing||ip.AirTime!=ip.Time||ip.AnimTime!=ip.Time-SourceRugalPeerIdleProgram.IdleDuration))
            throw new ArgumentException("Unproved second receiver clock or idle handoff.");
        if(f.Global.Command.Frame!=s.ContactFrame+1+elapsed||s.Clock.Reaction.TerminalRequested!=(s.Idle!=null)||s.Elapsed==0&&s.Clock!=s.InitialClock||
           (cursor.Returned?(elapsed!=35||f.Motion.State!=0||f.Motion.Animation!=0||f.Motion.Time!=1||f.PreviousState!=215):
           cursor.Time!=10+Math.Max(0,elapsed-10)||cursor.AirTime!=cursor.Time||f.Motion.State!=215||f.Motion.Animation!=215||f.Motion.Time!=cursor.Time||f.Motion.AirTime!=cursor.AirTime||f.PreviousState!=0))
            throw new ArgumentException("Unproved second source clock.");
        ValidateFrame(origin);
    }
    private SourceRugalSecondTrack AdvanceSecond(SourceRugalSecondTrack s)
    {
        if(s.Idle is {} idle)return s with{Idle=_wideIdlePeer!.Step(idle)};
        var step=_wideContact!.BindLater(s.Latch,s.ContactFrame).Step(s.Clock,false);
        uint dx=step.After.Reaction.Contact.Facing==1?step.Reaction.LocalDisplacementX:SourceFloat32.Negate(step.Reaction.LocalDisplacementX);
        var pos=SourceFloat32.Add(s.PositionX,dx);
        var peer=step.After.Reaction.TerminalRequested?_wideIdlePeer!.Enter(step.After,pos,step.After.Reaction.Contact.Facing,_wideContact.LaterAnimTime(step.After)):(SourceRugalPeerIdleFrame?)null;
        return s with{Clock=step.After,Elapsed=s.Elapsed+1,PositionX=pos,Idle=peer};
    }
    private void VerifySecond(SourceRugalOwnedFrame f)
    {
        var s=f.WideNormalSet!.Second!;var first=s.Origin.WideNormalSet!.Receiver!;
        var recreated=StepWideActive(s.Origin,first,InputBits.None).After.WideNormalSet!;
        var expected=recreated.Second??throw new ArgumentException("Missing second activation replay.");
        if(JsonSerializer.Serialize(recreated.Receiver)!=JsonSerializer.Serialize(f.WideNormalSet.Receiver))throw new ArgumentException("First receipt replay mismatch.");
        int count=s.Elapsed+Math.Max(0,(s.Idle?.Time??1)-1);
        for(int i=0;i<count;i++)expected=AdvanceSecond(expected);
        if(JsonSerializer.Serialize(expected)!=JsonSerializer.Serialize(s))throw new ArgumentException("Second receipt replay mismatch.");
    }
    private SourceRugalOwnedStep StepWideSecond(SourceRugalOwnedFrame f,InputBits raw)
    {
        if(raw!=InputBits.None||_wideTwoHitGeometry==null)throw new ArgumentException("Unproved second source input.");
        VerifySecond(f);var track=f.WideNormalSet!;var prior=track.Second!;var cursor=track.Cursor!;
        if(cursor.Returned)throw new ArgumentException("Two-hit source return captured.");
        var receiver=AdvanceSecond(prior);var seen=f.Global.Command.Seat==0?prior:receiver;
        var obs=new SourceRugalPostHitObservation(new SourceRugalObservedReceiver(seen.Clock,seen.Life,seen.ReceiverPower,seen.Elapsed>0,prior.Latch.Hit.Damage,2),
            prior.AttackerPower,prior.Elapsed<=1?prior.Origin.WideNormalSet!.Receiver!.AttackerPower:prior.AttackerPower,
            prior.AttackerFreeze>0?1:1+prior.Elapsed-10+Math.Max(0,(prior.Idle?.Time??1)-1),prior.Idle==null,seen.Idle);
        uint gap=Gap(f with{PeerX=seen.PositionX});var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
        SourceRugalPrefixStep global;SourceOwnedMotionStep motion;SourceRugalNormalSetFrame after;
        if(prior.AttackerFreeze>0)
        {
            var result=_global.StepWideContactFrozen(f.Global,new(2,true,false,"S",f.Palette,0,0,[]),geo,_motion,f.Motion,_wideNormalSet!,cursor,obs);
            global=result.Global;motion=result.Motion;after=cursor with{Random=global.After.Random,Var50=global.After.IntBank[50]};
        }
        else
        {
            var result=_global.StepWideContactActive(f.Global,new(2,false,false,"S",f.Palette,0,0,[]),geo,_motion,f.Motion,_wideNormalSet!,cursor,obs,_wideCrouch!,permitReturn:receiver.Clock.Reaction.TerminalRequested);
            global=result.Global;motion=result.Motion;after=result.Body.After;
        }
        var next=f with{Global=global.After,Motion=motion.After,PeerX=receiver.PositionX,PreviousState=after.Returned?215:f.PreviousState,WideNormalSet=track with{Cursor=after,Second=receiver}};
        ValidateFrame(next);return new(next,global,motion,[],gap);
    }
}
