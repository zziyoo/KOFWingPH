using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using System.Text.Json;
namespace NewKOF.BattleCore.Combat;

public sealed record SourceRugalTripTrack(SourceRugalOwnedFrame Origin,SourceRugalTripCursor Cursor,int Elapsed,SourceRugalPeerIdleFrame? Idle=null)
{
    [System.Text.Json.Serialization.JsonIgnore] public int AttackerFreeze=>Math.Max(0,10-Elapsed);
    [System.Text.Json.Serialization.JsonIgnore] public int Damage=>Origin.WideNormalSet!.Pending!.Latch.Hit.Damage;
    [System.Text.Json.Serialization.JsonIgnore] public int Life=>1200-(Elapsed>0?Damage:0);
    [System.Text.Json.Serialization.JsonIgnore] public int AttackerPower=>Elapsed>0?Origin.WideNormalSet!.Pending!.Latch.Hit.HitPower:0;
    [System.Text.Json.Serialization.JsonIgnore] public int ReceiverPower=>Elapsed>0?Origin.WideNormalSet!.Pending!.Latch.Hit.GivePower:0;
}

public sealed partial class SourceRugalOwnedSession
{
    private SourceRugalTripProgram? _wideTrip;
    public static SourceRugalOwnedSession ParseWideTrip(byte[] global,byte[] slice,byte[] ids,byte[] motion,byte[] horizontal,
        byte[] normals,byte[] geometry,byte[] peer,byte[] crouch,byte[] idle,byte[] trip)
    {
        var p=Parse(global,slice,ids,motion,horizontal,wideNormalSet:normals,wideGeometry:geometry,widePeer:peer,wideCrouch:crouch,wideSettlement:true,wideIdlePeer:idle,wideEarlyReturn:true);
        p._wideTrip=new SourceRugalTripProgram(trip);return p;
    }
    private SourceRugalTripTrack EnterTrip(SourceRugalOwnedFrame origin)
    {
        var t=origin.WideNormalSet!;var p=t.Pending!;
        if(_wideTrip==null||t.TripProduct!=SourceRugalTripProgram.Digest||t.Trip!=null||t.Cursor is not{OriginalState:430,Returned:false} body||p.InitialClock!=null||p.State!=430||p.Latch.Hit.Site!=2||
           p.Latch.Hit.Attribute!="C,NA"||p.Latch.Hit.GroundType!="Trip"||p.Latch.Hit.HitFlag!="M"||p.AttackerFreeze!=10||p.Latch.Hit.HitPower!=100||p.Latch.Hit.GivePower!=15||
           _wideContact!.ProbeWide(origin,body,t.Latch)!=p)throw new ArgumentException("Unproved original Trip contact.");
        return new(origin,_wideTrip.Enter(origin.PeerX,-body.Facing),0);
    }
    private SourceRugalTripTrack AdvanceTrip(SourceRugalTripTrack f)
    {
        if(f.Cursor.TerminalRequested)throw new ArgumentException("Trip already returned.");
        var cursor=_wideTrip!.Step(f.Cursor);var idle=cursor.TerminalRequested?_wideIdlePeer!.EnterTrip(cursor):(SourceRugalPeerIdleFrame?)null;
        return f with{Cursor=cursor,Elapsed=f.Elapsed+1,Idle=idle};
    }
    private void VerifyTrip(SourceRugalTripTrack f)
    {
        var expected=EnterTrip(f.Origin);for(int k=0;k<f.Elapsed;k++)expected=AdvanceTrip(expected);
        if(JsonSerializer.Serialize(expected)!=JsonSerializer.Serialize(f))throw new ArgumentException("Trip source history mismatch.");
    }
    private static void ValidateTripFrame(SourceRugalOwnedFrame f,SourceRugalWideNormalTrack track)
    {
        var trip=track.Trip!;var o=trip.Origin;var t=o.WideNormalSet;var a=track.Cursor;var p=track.Pending;var c=trip.Cursor;
        if(track.TripProduct!=SourceRugalTripProgram.Digest||t is not{TripProduct:SourceRugalTripProgram.Digest,Trip:null,Cursor:{OriginalState:430,Returned:false},Pending:{State:430,InitialClock:null}}||a==null||p==null||
           t.RepeatMatrix!=track.RepeatMatrix||t.RepeatOwned!=track.RepeatOwned||t.Continuous!=track.Continuous||t.Unified!=track.Unified||track.Receiver!=null||track.Second!=null||track.Idle!=null||track.Walk!=null||track.CrouchCursor!=null||track.Settlement!=true||track.EarlyReturn!=true||track.IdleProduct!=SourceRugalPeerIdleProgram.Digest||track.Product!=t.Product||track.Geometry!=t.Geometry||track.Crouch!=t.Crouch||
           track.Latch!=t.Latch||p!=t.Pending||track.AnchorX!=t.AnchorX||trip.Elapsed is <1 or >150||c.Facing!=-a.Facing||f.PeerX!=c.PositionX||!SourceFloat32.Finite(c.PositionX)||!SourceFloat32.Finite(c.PositionY)||!SourceFloat32.Finite(c.VelocityX)||!SourceFloat32.Finite(c.VelocityY)||
           c.State is not(5070 or 5071 or 5110 or 5120 or 0)||c.TerminalRequested!=(c.State==0)||c.Control!=c.TerminalRequested||c.TerminalRequested!=(trip.Idle!=null)||c.Time<0||c.AirTime<0||c.Down is <0 or >30||c.Shake is <0 or >12||c.Hit is <-1 or >21||
           c.State==5070&&(c.Animation!=5070||c.AirTime!=1||c.PositionY!=0)||c.State==5071&&c.Animation!=5070||c.State==5110&&c.Animation is not(5170 or 5110)||c.State==5120&&c.Animation!=5120||c.State==0&&(c.Animation!=5120||c.AirTime!=17||c.Time!=0||c.PositionY!=0||c.VelocityY!=0||c.VelocityX!=0)||
           f.Global.Command.Frame!=o.Global.Command.Frame+trip.Elapsed||f.Global.Command.Frame>600||f.Global.Command.Seat!=o.Global.Command.Seat||f.Global.Command.RootId!=o.Global.Command.RootId||f.Global.Command.EnemyId!=o.Global.Command.EnemyId||f.Global.Command.EnemyName!=o.Global.Command.EnemyName||f.Global.Command.EnemyAuthor!=o.Global.Command.EnemyAuthor||
           f.Global.Product!=o.Global.Product||f.Global.Phase!=2||f.Global.IntBank is not{Count:60}||f.Global.FloatBank is not{Count:60}||f.Global.IntBank[12]!=0||f.Global.ExtraDraws!=o.Global.ExtraDraws||f.Global.Random.InitialSeed!=o.Global.Random.InitialSeed||f.Global.Random.Draws!=3L*f.Global.Command.Frame+f.Global.ExtraDraws||f.Global.LastGameTime!=f.Origin+f.Global.Command.Frame-1||
           f.Motion.Owner!="Rugal2002"||f.Motion.Var10!=f.Global.IntBank[10]||f.Motion.Var30!=f.Global.IntBank[30]||f.Motion.Var30!=f.Origin||f.Motion.PositionX!=o.Motion.PositionX||f.Motion.VelocityX!=0||f.Motion.Facing!=a.Facing||f.Origin!=o.Origin||f.Palette!=o.Palette||
           a.OriginalState!=430||a.Raw!=(InputBits.Down|InputBits.HeavyKick)||a.BodyGap!=t.Cursor.BodyGap||a.Position!=0||a.Random!=f.Global.Random||a.Var50!=f.Global.IntBank[50]||f.LastDirection!=0||f.LastForward!=-1||f.LastBack!=-1||
           f.OpeningHandoff!=null||f.OpeningCursor!=null||f.OpeningSpecialPause!=null||f.FarNormalSet!=null||f.Normal!=null||f.ContactProduct!=null||f.PendingContact!=null||f.Receiver!=null||f.ContinueContact||f.PeerIdleProduct!=null||f.PeerIdle!=null||f.RepeatContact||f.PriorReceiver!=null||f.CrouchProduct!=null||f.CrouchCursor!=null)
            throw new ArgumentException("Unproved original Trip epoch.");
        f.Global.Random.Validate();ValidateFrame(o);
        int finish=10+40-p.ContactTime;
        if(a.Returned?(trip.Elapsed<finish||a.State!=11||a.Time!=0||a.AirTime!=0||f.Motion.State!=11||f.Motion.Animation!=11||f.Motion.Time!=trip.Elapsed-finish+1||f.Motion.AirTime!=f.Motion.Time||f.PreviousState!=430):
           trip.Elapsed>=finish||a.State!=430||a.Time!=p.ContactTime+1+Math.Max(0,trip.Elapsed-10)||a.AirTime!=a.Time||f.Motion.State!=430||f.Motion.Animation!=430||f.Motion.Time!=a.Time||f.Motion.AirTime!=a.AirTime||f.PreviousState!=11)
            throw new ArgumentException("Unproved Trip attack/return clock.");
        if(trip.Idle is {} idle&&(idle.Time!=1||idle.Animation!=0||idle.AirTime!=1||idle.Facing!=c.Facing||idle.PositionX!=c.PositionX))throw new ArgumentException("Unproved Trip idle receipt.");
    }
    private SourceRugalOwnedStep StepWideTrip(SourceRugalOwnedFrame f,InputBits raw)
    {
        if(_wideTrip==null||raw!=InputBits.Down)throw new ArgumentException("Unproved Trip continuation input.");
        var track=f.WideNormalSet!;var a=track.Cursor!;
        var prior=track.Trip??EnterTrip(f);if(track.Trip!=null)VerifyTrip(prior);
        if(prior.Cursor.TerminalRequested)throw new ArgumentException("Trip return captured.");
        var next=AdvanceTrip(prior);var seen=f.Global.Command.Seat==0?prior:next;
        var observed=new SourceRugalPostHitObservation(new SourceRugalObservedReceiver(null,seen.Life,seen.ReceiverPower,seen.Elapsed>0,prior.Damage,Trip:seen.Cursor),
            prior.AttackerPower,prior.Elapsed<=1?0:prior.AttackerPower,a.Returned?0:prior.AttackerFreeze>0?1:1+prior.Elapsed-10,seen.Cursor.MoveType=="H",seen.Idle);
        uint gap=Gap(f with{PeerX=seen.Cursor.PositionX});var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
        string[] commands=["holddown"];SourceRugalPrefixStep global;SourceOwnedMotionStep motion;SourceRugalNormalSetFrame after;
        if(prior.AttackerFreeze>0)
        {
            var result=_global.StepWideContactFrozen(f.Global,new(2,true,false,"C",f.Palette,0,0,commands),geo,_motion,f.Motion,_wideNormalSet!,a,observed);
            global=result.Global;motion=result.Motion;after=a with{Random=global.After.Random,Var50=global.After.IntBank[50]};
        }
        else if(!a.Returned)
        {
            var result=_global.StepWideContactActive(f.Global,new(2,false,false,"C",f.Palette,0,0,commands),geo,_motion,f.Motion,_wideNormalSet!,a,observed,_wideCrouch!,permitReturn:true);
            global=result.Global;motion=result.Motion;after=result.Body.After;
        }
        else
        {
            var result=_global.StepWideEarlyNeutral(f.Global,new(2,false,true,"C",f.Palette,0,0,commands),geo,_motion,f.Motion,_wideCrouch!,observed,430);
            global=result.Global;motion=result.Motion;after=a with{Random=global.After.Random,Var50=global.After.IntBank[50]};
        }
        var state=f with{Global=global.After,Motion=motion.After,PeerX=next.Cursor.PositionX,PreviousState=after.Returned?430:f.PreviousState,WideNormalSet=track with{Cursor=after,Trip=next}};
        ValidateFrame(state);return new(state,global,motion,commands,gap);
    }
}
