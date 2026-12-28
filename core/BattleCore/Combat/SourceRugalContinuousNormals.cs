using NewKOF.BattleCore.Input;
using System.Text.Json;
namespace NewKOF.BattleCore.Combat;

/// <summary>The immutable last paid terminal source epoch, followed by the
/// genuine source State0/11 bodies. The trip wake counters record native
/// time aging; this quiet lane does not claim a later HitDef immunity test.</summary>
public sealed record SourceRugalContinuousTail(SourceRugalOwnedFrame Origin,int Ticks,SourceRugalPeerIdleFrame Peer,int WakeBody,int WakeThrow);

public sealed partial class SourceRugalOwnedSession
{
    private bool _wideContinuous;
    private const int ContinuousTailLimit=24;
    public static SourceRugalOwnedSession ParseWideContinuousNormals(byte[] global,byte[] slice,byte[] ids,byte[] motion,byte[] horizontal,
        byte[] normals,byte[] geometry,byte[] peer,byte[] crouch,byte[] idle,byte[] reactionGeometry,byte[] trip)
    {
        var p=ParseWideUnifiedNormals(global,slice,ids,motion,horizontal,normals,geometry,peer,crouch,idle,reactionGeometry,trip);
        p._wideContinuous=true;return p;
    }
    private static bool HasContinuousTerminal(SourceRugalWideNormalTrack t)
        =>t.Cursor?.Returned==true&&(t.Trip is {Cursor.TerminalRequested:true,Idle:not null}||
            t.Second is {Clock.Reaction.TerminalRequested:true,Idle:not null}||
            t.Trip==null&&t.Second==null&&t.Receiver?.Clock.Reaction.TerminalRequested==true&&t.Idle!=null);
    private static SourceRugalPeerIdleFrame TerminalPeer(SourceRugalWideNormalTrack t)
        =>t.Trip?.Idle??t.Second?.Idle??t.Idle??throw new ArgumentException("Missing returned source receiver.");
    private static (SourceRugalObservedReceiver Seen,int Power,int SecondState) TerminalObservation(SourceRugalWideNormalTrack t)
    {
        if(!HasContinuousTerminal(t))throw new ArgumentException("Missing terminal response.");
        if(t.Trip is {} trip)
            return(new(null,trip.Life,trip.ReceiverPower,true,trip.Damage,Trip:trip.Cursor),trip.AttackerPower,0);
        if(t.Second is {} second)
            return(new(second.Clock,second.Life,second.ReceiverPower,true,second.Latch.Hit.Damage,2),second.AttackerPower,t.Cursor!.OriginalState);
        var r=t.Receiver!;
        return(new(r.Clock,r.Life,r.ReceiverPower,true,t.Pending!.Latch.Hit.Damage),r.AttackerPower,0);
    }
    private static void ValidateContinuousTail(SourceRugalOwnedFrame f,SourceRugalWideNormalTrack track)
    {
        var tail=track.Tail!;var origin=tail.Origin;var t=origin.WideNormalSet;
        if(t is not{Continuous:true,Unified:true,Tail:null}||!HasContinuousTerminal(t)||tail.Ticks is <1 or >ContinuousTailLimit||
           JsonSerializer.Serialize(track with{Tail=null})!=JsonSerializer.Serialize(t))
            throw new ArgumentException("Unproved terminal epoch identity.");
        var peer=TerminalPeer(t);int expectedTime=peer.Time+tail.Ticks;
        if(tail.Peer.Time!=expectedTime||tail.Peer.Animation!=0||tail.Peer.AirTime!=(expectedTime-1)%SourceRugalPeerIdleProgram.IdleDuration+1||
           tail.Peer.AnimTime!=tail.Peer.AirTime-SourceRugalPeerIdleProgram.IdleDuration||tail.Peer.Facing!=peer.Facing||tail.Peer.PositionX!=peer.PositionX||f.PeerX!=peer.PositionX||
           tail.WakeBody!=Math.Max(0,(t.Trip?.Cursor.NotHitBy??0)-tail.Ticks)||tail.WakeThrow!=Math.Max(0,(t.Trip?.Cursor.ThrowImmunity??0)-tail.Ticks)||
           f.Global.Command.Frame!=origin.Global.Command.Frame+tail.Ticks||f.Global.Command.Frame>600||f.Global.LastGameTime!=origin.Global.LastGameTime+tail.Ticks||
           f.Global.Random.Draws!=origin.Global.Random.Draws+3L*tail.Ticks||f.Global.ExtraDraws!=origin.Global.ExtraDraws||
           f.Global.Random.InitialSeed!=origin.Global.Random.InitialSeed||f.Global.Product!=origin.Global.Product||f.Global.Phase!=origin.Global.Phase||
           f.Global.Command.Seat!=origin.Global.Command.Seat||f.Global.Command.RootId!=origin.Global.Command.RootId||f.Global.Command.EnemyId!=origin.Global.Command.EnemyId||
           f.Global.Command.EnemyName!=origin.Global.Command.EnemyName||f.Global.Command.EnemyAuthor!=origin.Global.Command.EnemyAuthor||
           f.Global.IntBank is not{Count:60}||f.Global.FloatBank is not{Count:60}||f.Global.IntBank[12]!=0||
           f.Motion.Owner!=origin.Motion.Owner||f.Motion.State!=origin.Motion.State||f.Motion.Animation!=origin.Motion.Animation||f.Motion.Time!=origin.Motion.Time+tail.Ticks||
           f.Motion.PositionX!=origin.Motion.PositionX||f.Motion.VelocityX!=0||f.Motion.Facing!=origin.Motion.Facing||f.Motion.Var10!=f.Global.IntBank[10]||f.Motion.Var30!=f.Global.IntBank[30]||
           f.PreviousState!=origin.PreviousState||f.Origin!=origin.Origin||f.Palette!=origin.Palette||
           f.LastDirection!=origin.LastDirection||f.LastForward!=origin.LastForward||f.LastBack!=origin.LastBack||
           f.OpeningHandoff!=null||f.OpeningCursor!=null||f.OpeningSpecialPause!=null||f.FarNormalSet!=null||f.Normal!=null||f.ContactProduct!=null||f.PendingContact!=null||
           f.Receiver!=null||f.ContinueContact||f.RepeatContact||f.PeerIdle!=null||f.PeerIdleProduct!=null||f.CrouchProduct!=null||f.CrouchCursor!=null||f.PriorReceiver!=null)
            throw new ArgumentException("Unproved continued source frame.");
        f.Global.Random.Validate();ValidateFrame(origin);
    }
    private SourceRugalOwnedStep AdvanceContinuousTail(SourceRugalOwnedFrame f)
    {
        var track=f.WideNormalSet!;
        var origin=track.Tail?.Origin??f;
        var t=origin.WideNormalSet!;
        if(!HasContinuousTerminal(t)||track.Tail?.Ticks>=ContinuousTailLimit||f.Global.Command.Frame>=600)
            throw new ArgumentException("Continuous source limit.");
        int ticks=(track.Tail?.Ticks??0)+1;
        var peer=track.Tail?.Peer??TerminalPeer(t);
        var nextPeer=_wideIdlePeer!.Step(peer,t.Trip!=null?5120:5001);
        var seen=f.Global.Command.Seat==0?peer:nextPeer;
        var p=TerminalObservation(t);
        var obs=new SourceRugalPostHitObservation(p.Seen,p.Power,p.Power,0,false,seen,p.SecondState);
        uint gap=Gap(f);var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
        int action=t.Cursor!.OriginalState;bool down=action>=400;string[] commands=down?["holddown"]:[];
        var result=_global.StepWideEarlyNeutral(f.Global,new(2,false,true,down?"C":"S",f.Palette,0,0,commands),geo,_motion,f.Motion,_wideCrouch!,obs,action);
        var nextTail=new SourceRugalContinuousTail(origin,ticks,nextPeer,Math.Max(0,(t.Trip?.Cursor.NotHitBy??0)-ticks),Math.Max(0,(t.Trip?.Cursor.ThrowImmunity??0)-ticks));
        var after=f with{Global=result.Global.After,Motion=result.Motion.After,WideNormalSet=track with{Tail=nextTail}};
        ValidateFrame(after);return new(after,result.Global,result.Motion,commands,gap);
    }
    private void VerifyContinuousTerminal(SourceRugalOwnedFrame origin)
    {
        var t=origin.WideNormalSet!;
        if(t.Trip is {} trip)VerifyTrip(trip);
        else if(t.Second!=null)VerifySecond(origin);
        else _wideContact!.ValidateWideReceiver(t.Receiver!);
    }
    private SourceRugalOwnedStep StepContinuousTail(SourceRugalOwnedFrame f,InputBits raw)
    {
        var track=f.WideNormalSet!;
        var origin=track.Tail?.Origin??f;
        if(raw!=(origin.WideNormalSet!.Cursor!.OriginalState>=400?InputBits.Down:InputBits.None))
            throw new ArgumentException("Unproved continuous physical input.");
        VerifyContinuousTerminal(origin);
        if(track.Tail is {} tail)
        {
            var expected=origin;
            for(int k=0;k<tail.Ticks;k++)expected=AdvanceContinuousTail(expected).After;
            if(JsonSerializer.Serialize(expected)!=JsonSerializer.Serialize(f))throw new ArgumentException("Continuous source replay mismatch.");
        }
        return AdvanceContinuousTail(f);
    }
}
