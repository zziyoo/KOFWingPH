using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>The new source collision against the actual displayed idle AIR,
/// not the original first-hit standing geometry.</summary>
public sealed record SourceRugalRepeatContact(int Frame,int AttackElement,int ReceiverElement,SourceRugalGeometryProbe Geometry,SourceRugalScheduledLatch Latch,SourceGroundHitClockFrame InitialClock);
public sealed record SourceRugalRepeatedNormal(SourceRugalOwnedFrame Entry,int Steps,SourceRugalNormalSetFrame Cursor,SourceRugalPeerIdleFrame Peer,uint ReceiverX,
    SourceRugalScheduledLatch? Latch=null,SourceRugalRepeatContact? Contact=null,SourceGroundHitClockFrame? Clock=null,int Elapsed=0,SourceRugalPeerIdleFrame? Idle=null)
{
    [System.Text.Json.Serialization.JsonIgnore] public int AttackerFreeze=>Contact==null?0:Math.Max(0,10-Elapsed);
    [System.Text.Json.Serialization.JsonIgnore] public int Life=>(Entry.WideNormalSet!.Trip?.Life??Entry.WideNormalSet.Second?.Life??Entry.WideNormalSet.Receiver!.Life)-(Elapsed>0?Contact!.Latch.Hit.Damage:0);
    [System.Text.Json.Serialization.JsonIgnore] public int AttackerPower=>(Entry.WideNormalSet!.Trip?.AttackerPower??Entry.WideNormalSet.Second?.AttackerPower??Entry.WideNormalSet.Receiver!.AttackerPower)+(Elapsed>0?Contact!.Latch.Hit.HitPower:0);
    [System.Text.Json.Serialization.JsonIgnore] public int ReceiverPower=>(Entry.WideNormalSet!.Trip?.ReceiverPower??Entry.WideNormalSet.Second?.ReceiverPower??Entry.WideNormalSet.Receiver!.ReceiverPower)+(Elapsed>0?Contact!.Latch.Hit.GivePower:0);
}

public sealed partial class SourceRugalOwnedSession
{
    private bool _wideRepeatOwned,_wideRepeatMatrix;
    public static SourceRugalOwnedSession ParseWideRepeatedNormal(byte[] global,byte[] slice,byte[] ids,byte[] motion,byte[] horizontal,
        byte[] normals,byte[] geometry,byte[] peer,byte[] crouch,byte[] idle,byte[] reactionGeometry,byte[] trip)
    {
        var p=ParseWideContinuousNormals(global,slice,ids,motion,horizontal,normals,geometry,peer,crouch,idle,reactionGeometry,trip);
        p._wideRepeatOwned=true;return p;
    }
    private static void RequireRepeatedEntry(SourceRugalOwnedFrame e)
    {
        var t=e.WideNormalSet;
        if(t?.RepeatMatrix==true){RequireMatrixEntry(e);return;}
        if(t is not {RepeatOwned:true,Continuous:true,Unified:true,Repeat:null,Tail:{Ticks:16,WakeBody:0,WakeThrow:0},Cursor:{OriginalState:200,Returned:true},Receiver:{Clock.Reaction.TerminalRequested:true},Second:null,Trip:null}||
           t.Cursor.BodyGap+33!=70f||Float(Gap(e)) is <100.94f or >100.96f||t.Tail.Peer.AirTime!=19||e.Motion.State!=0||e.Motion.VelocityX!=0||t.Receiver.Life<=100||e.Global.Command.Frame>500)
            throw new ArgumentException("Unproved initial repeat source scope.");
    }
    private static void ValidateRepeatedNormal(SourceRugalOwnedFrame f,SourceRugalWideNormalTrack track)
    {
        var r=track.Repeat!;var entry=r.Entry;RequireRepeatedEntry(entry);var t=entry.WideNormalSet!;
        bool matrix=track.RepeatMatrix==true;var path=matrix?RequireMatrixPath(t.Cursor!.OriginalState,r.Cursor):new MatrixPath(7,4,3);
        bool down=r.Cursor.OriginalState>=400;int neutral=down?11:0;
        if(JsonSerializer.Serialize(track with{Repeat=null})!=JsonSerializer.Serialize(t)||
           r.Steps is <1 or >80||(!matrix&&(r.Steps>64||r.Cursor.OriginalState!=200||r.Cursor.Raw!=InputBits.LightPunch))||r.Cursor.BodyGap!=Float(Gap(entry))-33||r.Cursor.Facing!=entry.Motion.Facing||
           (!matrix&&r.Cursor.Position!=0)||r.Cursor.Random!=f.Global.Random||r.Cursor.Var50!=f.Global.IntBank[50]||
           r.Elapsed is <0 or >31||r.Contact==null!=(r.Clock==null)||(r.Contact!=null&&r.Latch!=r.Contact.Latch)||r.Contact==null&&r.Elapsed!=0||
           r.Contact!=null&&(!r.Contact.Geometry.Hit||r.Contact.Frame!=entry.Global.Command.Frame+path.Tick-1||r.Contact.AttackElement<1||matrix&&r.Contact.AttackElement!=path.AttackElement||r.Contact.ReceiverElement!=path.ReceiverElement||r.Contact.Latch.Before.OriginalState!=r.Cursor.OriginalState)||
           r.Contact!=null&&r.Clock!.Value.Owner!=r.Contact.InitialClock.Owner||r.Clock?.Reaction.TerminalRequested==true!=(r.Idle!=null)||
           r.Peer.Animation!=0||r.Peer.Facing!=t.Tail!.Peer.Facing||r.Peer.PositionX!=entry.PeerX||r.Peer.Time!=t.Tail.Peer.Time+Math.Min(path.Tick,r.Steps)||
           r.ReceiverX!=f.PeerX||r.Contact==null&&r.ReceiverX!=entry.PeerX||r.Idle is {} idle&&(idle.PositionX!=r.ReceiverX||idle.Facing!=-r.Cursor.Facing||idle.Animation!=0)||
           f.Global.Command.Frame!=entry.Global.Command.Frame+r.Steps||f.Global.Random.InitialSeed!=entry.Global.Random.InitialSeed||
           f.Global.Random.Draws!=3L*f.Global.Command.Frame+f.Global.ExtraDraws||f.Global.LastGameTime!=entry.Global.LastGameTime+r.Steps||
           f.Global.Command.Seat!=entry.Global.Command.Seat||f.Global.Command.RootId!=entry.Global.Command.RootId||f.Global.Command.EnemyId!=entry.Global.Command.EnemyId||
           f.Global.Command.EnemyName!=entry.Global.Command.EnemyName||f.Global.Command.EnemyAuthor!=entry.Global.Command.EnemyAuthor||f.Global.Product!=entry.Global.Product||
           f.Global.IntBank is not{Count:60}||f.Global.FloatBank is not{Count:60}||f.Global.IntBank[12]!=0||
           f.Motion.Owner!=entry.Motion.Owner||f.Motion.Facing!=entry.Motion.Facing||Float(f.Motion.PositionX)!=Float(entry.Motion.PositionX)+r.Cursor.Position||f.Motion.VelocityX!=0||
           f.Motion.Var10!=f.Global.IntBank[10]||f.Motion.Var30!=f.Global.IntBank[30]||
           (r.Cursor.Returned?f.Motion.State!=neutral||f.Motion.Animation!=neutral||f.PreviousState!=r.Cursor.OriginalState:
               f.Motion.State!=r.Cursor.OriginalState||f.Motion.Animation!=r.Cursor.OriginalState||f.Motion.Time!=r.Cursor.Time||f.Motion.AirTime!=r.Cursor.AirTime||f.PreviousState!=neutral)||
           f.Origin!=entry.Origin||f.Palette!=entry.Palette||f.LastDirection!=entry.LastDirection||f.LastForward!=entry.LastForward||f.LastBack!=entry.LastBack||
           f.OpeningHandoff!=null||f.OpeningCursor!=null||f.OpeningSpecialPause!=null||f.FarNormalSet!=null||f.Normal!=null||f.ContactProduct!=null||f.PendingContact!=null||
           f.Receiver!=null||f.ContinueContact||f.RepeatContact||f.PeerIdle!=null||f.PeerIdleProduct!=null||f.CrouchProduct!=null||f.CrouchCursor!=null||f.PriorReceiver!=null)
            throw new ArgumentException("Unproved new repeat epoch.");
        f.Global.Random.Validate();ValidateFrame(entry);
    }
    private SourceRugalOwnedStep AdvanceRepeatedNormal(SourceRugalOwnedFrame f,InputBits raw)
    {
        var track=f.WideNormalSet!;var r=track.Repeat;bool entering=r==null;var entry=r?.Entry??f;
        RequireRepeatedEntry(entry);
        var baseTrack=entry.WideNormalSet!;
        var first=TerminalObservation(baseTrack);bool matrix=baseTrack.RepeatMatrix==true;bool previousTrip=baseTrack.Trip!=null;
        uint originalGap=Gap(f);
        if(entering)r=new(entry,0,_wideNormalSet!.StartScheduled(raw,Float(originalGap)-33,f.Motion.Facing,f.Global.Random),baseTrack.Tail!.Peer,f.PeerX);
        var path=matrix?RequireMatrixPath(baseTrack.Cursor!.OriginalState,r!.Cursor):new MatrixPath(7,4,3);
        bool down=r!.Cursor.OriginalState>=400;int neutral=down?11:0;string posture=down?"C":"S";
        if(r.Cursor.Returned&&r.Idle!=null||r.Steps>=(matrix?80:64))throw new ArgumentException("Second original normal returned.");
        SourceRugalPrefixStep global;SourceOwnedMotionStep motion;SourceRugalNormalSetFrame after;string[] commands=[];uint gap;
        if(r.Contact==null)
        {
            var peer=_wideIdlePeer!.Step(r.Peer,previousTrip?5120:5001);
            var obs=new SourceRugalPostHitObservation(first.Seen,first.Power,first.Power,0,false,f.Global.Command.Seat==0?r.Peer:peer,first.SecondState,previousTrip);
            gap=Gap(f);var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
            string button=(r.Cursor.Raw&~InputBits.Down) switch{InputBits.LightPunch=>"x",InputBits.HeavyPunch=>"y",InputBits.LightKick=>"a",InputBits.HeavyKick=>"b",_=>throw new ArgumentException("Unproved repeat button.")};
            commands=down?(entering?["holddown",button,"hold"+button]:["holddown"]):(entering?[button,"hold"+button]:[]);
            var step=_global.StepWideNormal(f.Global,new(2,false,entering,posture,f.Palette,0,0,commands),geo,_motion,f.Motion,_wideNormalSet!,r.Cursor,entering,_wideCrouch!,obs,matrix);
            global=step.Global;motion=step.Motion;after=step.Body.After;
            var latch=step.Body.HitDefs.Count==1?_wideContact!.Latch(r.Cursor,step.Body):r.Latch;
            r=r with{Cursor=after,Peer=peer,Latch=latch,Steps=r.Steps+1};
            if(latch!=null)
            {
                _wideContact!.ValidateLatch(after,latch);
                int ae=_wideTwoHitGeometry!.AttackElement(after.OriginalState,after.AirTime),he=_wideTwoHitGeometry.ReceiverElement(0,peer.AirTime);
                var probe=_wideTwoHitGeometry.Probe(after.OriginalState,ae,0,he,after.Facing,peer.Facing,Float(motion.After.PositionX),0,Float(peer.PositionX),0);
                if(probe.Hit)
                {
                    int frame=f.Global.Command.Frame;var clock=_wideContact.BindLater(latch,frame).Enter(false);
                    r=r with{Contact=new(frame,ae,he,probe,latch,clock),Clock=clock};
                }
            }
            if(after.Time>=path.Tick&&r.Contact==null)throw new ArgumentException("Unproved fresh idle hit geometry.");
        }
        else
        {
            var contact=r.Contact;var prior=r.Clock!.Value;
            SourceGroundHitClockFrame rx=prior;uint pos=r.ReceiverX;var idle=r.Idle;int elapsed=r.Elapsed;
            if(idle!=null)idle=_wideIdlePeer!.Step(idle.Value);
            else
            {
                var result=_wideContact!.BindLater(contact.Latch,contact.Frame).Step(prior,false);
                uint dx=result.After.Reaction.Contact.Facing==1?result.Reaction.LocalDisplacementX:SourceFloat32.Negate(result.Reaction.LocalDisplacementX);
                pos=SourceFloat32.Add(pos,dx);rx=result.After;elapsed++;
                if(rx.Reaction.TerminalRequested)idle=_wideIdlePeer!.Enter(rx,pos,rx.Reaction.Contact.Facing,_wideContact.LaterAnimTime(rx));
            }
            var next=r with{Clock=rx,Elapsed=elapsed,ReceiverX=pos,Idle=idle,Steps=r.Steps+1};
            var seen=f.Global.Command.Seat==0?r:next;
            var obs=new SourceRugalPostHitObservation(new SourceRugalObservedReceiver(seen.Clock!.Value,seen.Life,seen.ReceiverPower,seen.Elapsed>0,contact.Latch.Hit.Damage),
                r.AttackerPower,r.Elapsed<=1?first.Power:r.AttackerPower,r.Cursor.Returned?0:r.AttackerFreeze>0?1:1+r.Elapsed-10+Math.Max(0,(r.Idle?.Time??1)-1),
                seen.Idle==null,seen.Idle,PriorTripWake:previousTrip);
            commands=down?["holddown"]:[];
            gap=Gap(f with{PeerX=seen.ReceiverX});var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
            if(r.AttackerFreeze>0)
            {
                var result=_global.StepWideContactFrozen(f.Global,new(2,true,false,posture,f.Palette,0,0,commands),geo,_motion,f.Motion,_wideNormalSet!,r.Cursor,obs);
                global=result.Global;motion=result.Motion;after=r.Cursor with{Random=global.After.Random,Var50=global.After.IntBank[50]};
            }
            else if(!r.Cursor.Returned)
            {
                var result=_global.StepWideContactActive(f.Global,new(2,false,false,posture,f.Palette,0,0,commands),geo,_motion,f.Motion,_wideNormalSet!,r.Cursor,obs,_wideCrouch!,permitReturn:true);
                global=result.Global;motion=result.Motion;after=result.Body.After;
            }
            else
            {
                var result=_global.StepWideEarlyNeutral(f.Global,new(2,false,true,posture,f.Palette,0,0,commands),geo,_motion,f.Motion,_wideCrouch!,obs,r.Cursor.OriginalState);
                global=result.Global;motion=result.Motion;after=r.Cursor with{Random=global.After.Random,Var50=global.After.IntBank[50]};
            }
            r=next with{Cursor=after};
        }
        var state=f with{Global=global.After,Motion=motion.After,PeerX=r.ReceiverX,PreviousState=after.Returned?after.OriginalState:neutral,WideNormalSet=track with{Repeat=r}};
        ValidateFrame(state);return new(state,global,motion,commands,gap);
    }
    private SourceRugalOwnedStep StepRepeatedNormal(SourceRugalOwnedFrame f,InputBits raw)
    {
        var r=f.WideNormalSet!.Repeat;var entry=r?.Entry??f;RequireRepeatedEntry(entry);
        bool matrix=entry.WideNormalSet!.RepeatMatrix==true;
        if(r==null?(matrix?!IsMatrixAttack(raw)||((raw&InputBits.Down)!=0)!=(entry.Motion.State==11):raw!=InputBits.LightPunch):raw!=(r.Cursor.OriginalState>=400?InputBits.Down:InputBits.None))throw new ArgumentException("Unproved physical repeated normal input.");
        var tail=entry.WideNormalSet!.Tail!;VerifyContinuousTerminal(tail.Origin);
        var e=tail.Origin;for(int k=0;k<tail.Ticks;k++)e=AdvanceContinuousTail(e).After;
        if(JsonSerializer.Serialize(e)!=JsonSerializer.Serialize(entry))throw new ArgumentException("Repeat entry replay mismatch.");
        if(r!=null)
        {
            var expected=entry;for(int k=0;k<r.Steps;k++)expected=AdvanceRepeatedNormal(expected,k==0?r.Cursor.Raw:(r.Cursor.OriginalState>=400?InputBits.Down:InputBits.None)).After;
            if(JsonSerializer.Serialize(expected)!=JsonSerializer.Serialize(f))throw new ArgumentException("Repeat source history mismatch.");
        }
        return AdvanceRepeatedNormal(f,raw);
    }
}
