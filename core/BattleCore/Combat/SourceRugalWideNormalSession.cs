using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
namespace NewKOF.BattleCore.Combat;

public sealed record SourceRugalWideBoundary(int Frame,int State,int ContactTime,int Element,int AttackBox,int HurtBox,
    uint OverlapX,uint OverlapY,uint AttackerX,uint ReceiverX,int AttackerFreeze,SourceGroundHitClockFrame? InitialClock,SourceRugalScheduledLatch Latch);
public sealed record SourceRugalOpeningWalk(int Ticks,int StopTicks);
public sealed record SourceRugalWideNormalTrack(string Product,string Geometry,string Crouch,uint AnchorX,
    SourceOwnedCrouchFrame? CrouchCursor=null,SourceRugalNormalSetFrame? Cursor=null,SourceRugalScheduledLatch? Latch=null,SourceRugalWideBoundary? Pending=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public bool? Settlement{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalFarReceiverFrame? Receiver{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? IdleProduct{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalPeerIdleFrame? Idle{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public bool? EarlyReturn{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalOpeningWalk? Walk{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public bool? TwoHit{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public bool? TwoHitSet{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalSecondTrack? Second{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? TripProduct{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalTripTrack? Trip{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public bool? Unified{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public bool? Continuous{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalContinuousTail? Tail{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public bool? RepeatOwned{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public bool? RepeatMatrix{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalRepeatedNormal? Repeat{get;init;}
}

public sealed partial class SourceRugalOwnedSession
{
    private readonly SourceRugalNormalSetProgram? _wideNormalSet;
    private readonly SourceRugalFirstNormalContact? _wideContact;
    private readonly SourceOwnedCrouchProgram? _wideCrouch;
    private readonly bool _wideSettlement;
    private readonly SourceRugalPeerIdleProgram? _wideIdlePeer;
    private readonly bool _wideEarlyReturn;

    private static void ValidateWideFrame(SourceRugalOwnedFrame f,SourceRugalWideNormalTrack track)
    {
        if(track.RepeatMatrix==false||track.RepeatMatrix==true&&track.RepeatOwned!=true)throw new ArgumentException("Unproved repeat matrix owner.");
        if(track.RepeatOwned==false||track.RepeatOwned==true&&track.Continuous!=true||track.Repeat!=null&&track.RepeatOwned!=true)throw new ArgumentException("Unproved repeat owner.");
        if(track.Repeat!=null){ValidateRepeatedNormal(f,track);return;}
        if(track.Continuous==false||track.Continuous==true&&track.Unified!=true||track.Tail!=null&&track.Continuous!=true)throw new ArgumentException("Unproved continuous authority.");
        if(track.Tail!=null){ValidateContinuousTail(f,track);return;}
        if(track.Unified==false)throw new ArgumentException("Invalid unified authority.");
        if(track.Unified==true)ValidateUnifiedRoute(f,track);
        if(track.TwoHitSet==false||track.TwoHitSet==true&&track.TwoHit!=true||track.TwoHit==false||track.TwoHit==true&&(track.EarlyReturn!=true||f.OpeningHandoff!=null||track.Walk!=null||track.CrouchCursor!=null||!TwoHitGap(track.Cursor==null?Float(Gap(f)):track.Cursor.BodyGap+33,track.TwoHitSet==true)||track.Cursor!=null&&PathFor(track.Cursor.OriginalState,track.TwoHitSet==true)==null))throw new ArgumentException("Unproved two-hit scope.");
        if(track.TripProduct!=null&&(track.TripProduct!=SourceRugalTripProgram.Digest||track.TwoHit!=null||track.EarlyReturn!=true||f.OpeningHandoff!=null||track.Walk!=null||track.Cursor!=null&&track.Cursor.OriginalState!=430))throw new ArgumentException("Unproved Trip authority.");
        if(track.Trip!=null){ValidateTripFrame(f,track);return;}
        if(track.Second!=null){ValidateSecondFrame(f,track);return;}
        int seat=f.Global.Command.Seat,n=f.Global.Command.Frame;
        var handoff=f.OpeningHandoff;bool special=f.OpeningSpecialPause!=null;
        int first=special?386:134;
        bool walking=track.Walk is {StopTicks:0 or 1};
        if(track.EarlyReturn==false||track.EarlyReturn==true&&track.IdleProduct==null||track.IdleProduct!=null&&(track.IdleProduct!=SourceRugalPeerIdleProgram.Digest||track.Settlement!=true)||
           track.Idle!=null&&(track.IdleProduct==null||track.Receiver?.Clock.Reaction.TerminalRequested!=true)||track.Settlement==false||track.Receiver!=null&&(track.Settlement!=true||track.Pending?.InitialClock==null)||track.Product!=SourceRugalNormalSetProgram.Digest||track.Geometry!=SourceRugalFirstNormalContact.Product||track.Crouch!=SourceOwnedCrouchProgram.Digest||
           f.FarNormalSet!=null||f.Normal!=null||f.ContactProduct!=null||f.ContinueContact||f.RepeatContact||f.PendingContact!=null||f.Receiver!=null||
           f.PriorReceiver!=null||f.PeerIdleProduct!=null||f.PeerIdle!=null||f.OpeningCursor!=null||handoff==null&&f.OpeningSpecialPause!=null||
           f.CrouchProduct!=null||f.CrouchCursor!=null||seat is not(0 or 1)||n is <0 or >600||f.Motion.Owner!="Rugal2002"||
           f.Motion.Facing!=(seat==0?1:-1)||!walking&&f.Motion.VelocityX!=0||f.Global.Command.EnemyName!="Krizalid"||f.Global.Command.EnemyAuthor!="Nyankoro"||
           f.Global.Command.RootId!=seat+100||f.Global.Command.EnemyId!=101-seat||f.Global.Product!="1c4c9fb6ca80da3390e0fb3dbdf7a238f358ce26489a04c398a51cb33f857780"||
           f.Global.Phase!=(n==0?-1:2)||f.Global.Random.Draws!=3L*n+f.Global.ExtraDraws||f.Global.IntBank is not {Count:60}||
           f.Global.IntBank[12]!=0||f.Motion.Time<0||f.Motion.Time>n||f.Motion.Var10!=f.Global.IntBank[10]||f.Motion.Var30!=f.Global.IntBank[30]||f.Motion.Var30!=(handoff?.FirstControlGameTime??(n==0?0:f.Origin))||
           f.Global.LastGameTime!=(n==0?-1:f.Origin+n-1)||f.Origin<(handoff==null?1:0)||f.Origin>=999000||f.Palette is <1 or >11||
           f.LastDirection!=(track.Walk is {StopTicks:0}?1:0)||f.LastForward!=(track.Walk==null?-1:first+1)||f.LastBack!=-1||!SourceFloat32.Finite(track.AnchorX)||track.Walk==null&&Float(track.AnchorX)!=MathF.Truncate(Float(track.AnchorX))||!SourceFloat32.Finite(f.PeerX)||
           !SourceFloat32.Finite(f.Motion.PositionX)||MathF.Abs(Float(f.PeerX))>1000||MathF.Abs(Float(f.Motion.PositionX))>1000||
           Float(Gap(f)) is <40 or >380)
            throw new ArgumentException("Unproved wide normal root.");
        f.Global.Random.Validate();
        if(handoff!=null)
        {
            var cmd=f.Global.Command;int facing=f.Motion.Facing;
            if(track.EarlyReturn!=true||handoff.Product!=SourceRugalOpeningProgram.Digest||handoff.FirstControlFrame!=first||
               handoff.FirstControlGameTime!=f.Origin+first-1||n<first||
               (special?handoff.WaitPhase1 is not(149 or 154):handoff.WaitPhase1 is not(29 or 34))||
               (special?f.Palette is not(1 or 2 or 7 or 8):f.Palette is not(3 or 11))||
               special&&f.OpeningSpecialPause!=new SourceRugalIntroPause(0,120,120,0)||
               cmd.AiSwitch!=null||cmd.Pool.Instances.Count!=2||cmd.Pool.NextInstanceId!=4||
               cmd.Pool.Instances[0].CreatedFrame!=0||cmd.Pool.Instances[1].CreatedFrame!=handoff.WaitPhase1||
               cmd.Pool.Instances[0].InstanceId!=1||cmd.Pool.Instances[1].InstanceId!=2||
               cmd.Pool.Instances[0].SourceId!=10000||cmd.Pool.Instances[1].SourceId!=31250||
               track.Receiver==null&&f.PeerX!=Bits(100*facing))
                throw new ArgumentException("Unproved wide opening handoff.");
            if(track.Walk is {} walk)
            {
                if(walk.Ticks is <1 or >50||walk.StopTicks is <0 or >2||n<first+1+walk.Ticks+walk.StopTicks||
                   (walk.StopTicks<2&&(n!=first+1+walk.Ticks+walk.StopTicks||track.Cursor!=null||track.CrouchCursor!=null||track.Receiver!=null)))
                    throw new ArgumentException("Unproved continuous opening walk.");
                uint velocity=SourceFloat32.Multiply(1075478528,1062836634),position=Bits(-100*facing);
                for(int k=0;k<walk.Ticks;k++)position=SourceFloat32.Add(position,facing==1?1075478528u:SourceFloat32.Negate(1075478528));
                if(walk.StopTicks>=1)position=SourceFloat32.Add(position,facing==1?velocity:SourceFloat32.Negate(velocity));
                if(track.AnchorX!=position||walk.StopTicks==0&&(f.Motion.State!=20||f.Motion.Animation!=20||f.Motion.Time!=walk.Ticks||f.Motion.AirTime!=walk.Ticks||f.Motion.VelocityX!=velocity||f.PreviousState!=0)||
                   walk.StopTicks==1&&(f.Motion.State!=0||f.Motion.Animation!=0||f.Motion.Time!=1||f.Motion.AirTime!=1||f.Motion.VelocityX!=SourceFloat32.Multiply(velocity,1062836634)||f.PreviousState!=20))
                    throw new ArgumentException("Unproved opening walk source displacement.");
            }
            else if(n>first+1||track.Cursor!=null||track.CrouchCursor!=null||track.AnchorX!=Bits(-100*facing))
                throw new ArgumentException("Unproved opening neutral bridge.");
        }
        else if(track.Walk!=null)throw new ArgumentException("Foreign wide walk authority.");
        if(track.Cursor is {} active)
        {
            int state=active.OriginalState;
            int duration=state switch{200=>20,205=>15,210=>52,215=>34,220=>25,225=>13,230=>46,235=>50,400=>14,410=>36,420=>13,430=>40,_=>0};
            var button=state switch{200 or 205 or 400=>InputBits.LightPunch,210 or 215 or 410=>InputBits.HeavyPunch,
                220 or 225 or 420=>InputBits.LightKick,230 or 235 or 430=>InputBits.HeavyKick,_=>InputBits.None};
            int activations=state switch{200=>active.Time>=7?1:0,205=>active.Time>=4?1:0,210=>active.Time>=18?1:0,
                215=>(active.Time>=7?1:0)+(active.Time>=10?1:0),220=>active.Time>=8?1:0,225=>active.Time>=5?1:0,
                230=>(active.Time>=13?1:0)+(active.Time>=16?1:0),235=>(active.Time>=7?1:0)+(active.Time>=25?1:0),
                400=>active.Time>=4?1:0,410=>active.Time>=10?1:0,420=>active.Time>=5?1:0,430=>active.Time>=13?1:0,_=>0};
            bool light=state is 200 or 205 or 220 or 225 or 400 or 420;
            int position=state==210?((active.Time>=13?8:0)+(active.Time>=15?8:0)+(active.Time>=17?8:0))*active.Facing:0;
            if(active.Returned)
            {
                // The selected positive source actually requested its own 0/11.
                // Its receiver was quiet throughout this one-action lane.
                int target=state>=400?11:0;
                int totalHits=state is 215 or 230 or 235?2:1;
                int terminalPosition=state==210?24*active.Facing:0;
                if(track.Receiver==null&&(state is 205 or 215 or 225 or 235||track.Latch!=null||track.Pending!=null)||duration==0||track.CrouchCursor!=null||
                   active.Time!=0||active.AirTime!=0||active.State!=target||f.Motion.State!=target||
                   f.Motion.Animation!=target||f.Motion.Time<1||f.Motion.Time!=f.Motion.AirTime||
                   (track.EarlyReturn!=true||track.Receiver==null)&&f.Motion.Time!=1||f.PreviousState!=state||
                   active.Raw!=(button|(state>=400?InputBits.Down:0))||state<400&&(active.BodyGap<23)!=(state%10==5)||
                   active.Position!=terminalPosition||active.Facing!=f.Motion.Facing||active.Random!=f.Global.Random||
                   active.Var50!=f.Global.IntBank[50]||active.GeometryProven!=(state!=215)||
                   f.Global.ExtraDraws!=(light?duration+1:0)+totalHits||
                   (track.Receiver==null?Float(Gap(f)):(Float(track.Pending!.ReceiverX)-Float(f.Motion.PositionX))*active.Facing)!=active.BodyGap+33-active.Position*active.Facing||
                   Float(f.Motion.PositionX)!=Float(track.AnchorX)+active.Position)
                    throw new ArgumentException("Unproved wide terminal source return.");
                if(track.Receiver!=null)ValidateWideRecovery(f,track,active,duration,light);
                return;
            }
            if(track.CrouchCursor!=null||active.Time<1||active.Time>duration||active.State!=active.OriginalState||active.State!=f.Motion.State||
               active.Raw!=(button|(state>=400?InputBits.Down:0))||state<400&&(active.BodyGap<23)!=(state%10==5)||
               active.Position!=position||f.Global.ExtraDraws!=(light?active.Time:0)+activations||
               active.State!=f.Motion.Animation||active.AirTime!=active.Time||active.Time!=f.Motion.Time||active.AirTime!=f.Motion.AirTime||
               active.Facing!=f.Motion.Facing||active.Random!=f.Global.Random||active.Var50!=f.Global.IntBank[50]||
               active.GeometryProven!=(active.State!=215)||f.PreviousState!=(active.State>=400?11:0)||
               (track.Receiver==null?Float(Gap(f)):(Float(track.Pending!.ReceiverX)-Float(f.Motion.PositionX))*active.Facing)!=active.BodyGap+33-active.Position*active.Facing||
               Float(f.Motion.PositionX)!=Float(track.AnchorX)+active.Position)
                throw new ArgumentException("Unproved wide source body cursor.");
            int site=SourceRugalFirstNormalContact.LatestActivation(active.State,active.Time);
            if((site>=0)!=(track.Latch!=null)||track.Latch is {} l&&(l.DamageFactor!=null||l.Before.Time!=site||l.Before.OriginalState!=active.State||l.Before.Raw!=active.Raw||
                   l.Before.Facing!=active.Facing||l.Before.BodyGap!=active.BodyGap||l.Scale is <95 or >105||l.Hit.Damage<=0)||
               track.Pending is {} p&&(p.Frame!=n-1-(track.Receiver?.Elapsed??0)-Math.Max(0,(track.Idle?.Time??1)-1)||p.State!=active.State||p.ContactTime!=active.Time-1-Math.Max(0,(track.Receiver?.Elapsed??0)-10)-Math.Max(0,(track.Idle?.Time??1)-1)||p.Latch!=track.Latch||
                 p.AttackerX!=f.Motion.PositionX||p.ReceiverX!=(track.Receiver?.Origin.PeerX??f.PeerX)||p.AttackerFreeze!=10||(p.InitialClock==null)!=(p.State==430)||
                 p.InitialClock is {} ic&&(ic.Reaction.State!=5000||ic.Reaction.Time!=0||ic.ActiveTicks!=0||ic.Shake!=(light?11:12)||ic.Hit!=(light?10:18))))
                throw new ArgumentException("Unproved wide pending contact.");
            if(track.Receiver!=null&&track.IdleProduct!=null)ValidateWideRecovery(f,track,active,duration,light);
            else if(track.Receiver is {} frozen)
            {
                var rx=frozen;
                var contact=track.Pending!;
                var initial=contact.InitialClock!.Value;
                if(rx.Origin.WideNormalSet is not {Settlement:true,Receiver:null,Pending:not null,Cursor:not null} origin||
                   origin.RepeatMatrix!=track.RepeatMatrix||origin.RepeatOwned!=track.RepeatOwned||origin.Continuous!=track.Continuous||origin.Unified!=track.Unified||origin.Pending!=contact||origin.Latch!=track.Latch||origin.AnchorX!=track.AnchorX||
                   rx.Origin.Global.Command.Seat!=seat||rx.Origin.Global.Command.Frame+rx.Elapsed!=n||
                   rx.Origin.Origin!=f.Origin||rx.Origin.Palette!=f.Palette||rx.Origin.PeerX!=f.PeerX||
                   rx.Origin.Global.ExtraDraws!=f.Global.ExtraDraws||rx.Origin.Global.Random.InitialSeed!=f.Global.Random.InitialSeed||
                   f.Global.Random.Draws!=rx.Origin.Global.Random.Draws+3L*rx.Elapsed||
                   origin.Cursor.State!=active.State||origin.Cursor.Time!=active.Time||origin.Cursor.BodyGap!=active.BodyGap||
                   origin.Cursor.Raw!=active.Raw||origin.Cursor.Position!=active.Position||
                   (rx.Origin.Motion with{Var10=f.Motion.Var10,Var30=f.Motion.Var30})!=f.Motion||
                   rx.Elapsed is <1 or >10||rx.MovedX!=null||rx.Clock.Owner!=initial.Owner||rx.Clock.ActiveTicks!=rx.Elapsed||
                   rx.Clock.Shake!=initial.Shake-rx.Elapsed||rx.Clock.Hit!=initial.Hit||rx.Clock.Reaction.State!=5000||rx.Clock.Reaction.Time!=rx.Elapsed||
                   rx.Clock.Reaction.Contact!=initial.Reaction.Contact||rx.Clock.Reaction.Control||
                   rx.Clock.Reaction.Fingerprint!=initial.Reaction.Fingerprint||
                   rx.Clock.Reaction.TerminalRequested||rx.Life!=1200-contact.Latch.Hit.Damage||
                   rx.AttackerPower!=contact.Latch.Hit.HitPower||rx.ReceiverPower!=contact.Latch.Hit.GivePower)
                    throw new ArgumentException("Unproved wide freeze/payment ledger.");
                ValidateFrame(rx.Origin);
            }
        }
        else
        {
            if(track.Receiver!=null||track.Pending!=null||track.Latch!=null||f.Global.ExtraDraws!=0||f.Motion.PositionX!=track.AnchorX)
                throw new ArgumentException("Unproved wide pre-attack ledger.");
            if(track.CrouchCursor is {} c)
            {
                if(c.Motion!=f.Motion||c.PreviousState!=f.PreviousState||c.Posture!=(f.Motion.State is 10 or 11?"C":"S")||
                   f.Motion.State is not(10 or 11 or 12)||!c.Control||c.DownHeld!=(f.Motion.State!=12)||c.AnchorX!=track.AnchorX||
                   c.Tick<1||c.Tick>600||c.Motion.Time<1||c.Motion.Time>c.Tick||c.Motion.AirTime!=c.Motion.Time||c.Motion.Animation!=c.Motion.State||
                   (c.Motion.State is 10 or 12&&c.Motion.Time>6))throw new ArgumentException("Unproved wide crouch cursor.");
            }
            else if(!walking&&(f.Motion.State!=0||f.Motion.Animation!=0))throw new ArgumentException("Unproved wide standing cursor.");
        }
    }

    private static void ValidateWideRecovery(SourceRugalOwnedFrame f,SourceRugalWideNormalTrack track,SourceRugalNormalSetFrame active,int duration,bool light)
    {
        var rx=track.Receiver??throw new ArgumentException("Missing wide receiver.");
        var contact=track.Pending??throw new ArgumentException("Missing wide recovery contact.");
        var initial=contact.InitialClock??throw new ArgumentException("Missing wide source receiver.");
        var idle=track.Idle;int idleTicks=Math.Max(0,(idle?.Time??1)-1);
        int total=initial.Shake+initial.Hit+1;bool terminal=rx.Elapsed==total;
        int since=rx.Elapsed+idleTicks;
        int activeElapsed=Math.Min(Math.Max(0,rx.Elapsed-10)+idleTicks,duration-contact.ContactTime);
        int clockTicks=rx.Elapsed-(terminal?1:0),shake=Math.Max(0,initial.Shake-clockTicks);
        int hit=Math.Max(-1,initial.Hit-Math.Max(0,clockTicks-Math.Max(0,initial.Shake-1)));
        int finish=10+duration-contact.ContactTime;
        if(track.IdleProduct!=SourceRugalPeerIdleProgram.Digest||rx.Origin.WideNormalSet is not {Settlement:true,Receiver:null,Pending:not null,Cursor:not null} origin||
           origin.IdleProduct!=track.IdleProduct||origin.EarlyReturn!=track.EarlyReturn||origin.RepeatMatrix!=track.RepeatMatrix||origin.RepeatOwned!=track.RepeatOwned||origin.Continuous!=track.Continuous||origin.Unified!=track.Unified||origin.Pending!=contact||origin.Latch!=track.Latch||origin.AnchorX!=track.AnchorX||
           rx.Origin.Global.Command.Seat!=f.Global.Command.Seat||rx.Origin.Global.Command.Frame+rx.Elapsed+idleTicks!=f.Global.Command.Frame||
           rx.Origin.Origin!=f.Origin||rx.Origin.Palette!=f.Palette||rx.PositionX!=f.PeerX||
           rx.Origin.Global.Random.InitialSeed!=f.Global.Random.InitialSeed||
           origin.Cursor.OriginalState!=active.OriginalState||origin.Cursor.BodyGap!=active.BodyGap||origin.Cursor.Raw!=active.Raw||origin.Cursor.Position!=active.Position||
           contact.State!=active.OriginalState||contact.Latch!=track.Latch||contact.AttackerX!=f.Motion.PositionX||contact.ReceiverX!=rx.Origin.PeerX||
           contact.Frame!=rx.Origin.Global.Command.Frame-1||contact.ContactTime!=origin.Cursor.Time-1||
           f.Global.Random.Draws!=rx.Origin.Global.Random.Draws+3L*(rx.Elapsed+idleTicks)+(light?activeElapsed:0)||
           f.Global.ExtraDraws!=rx.Origin.Global.ExtraDraws+(light?activeElapsed:0)||
           (active.Returned?(track.EarlyReturn!=true&&(since!=finish||!terminal))||since<finish||f.Motion.Time!=since-finish+1||origin.Cursor.Time+activeElapsed!=duration+1:
              origin.Cursor.Time+activeElapsed!=active.Time||rx.Elapsed+idleTicks>=finish)||
           rx.Elapsed<1||rx.Elapsed>total||rx.Clock.ActiveTicks!=clockTicks||rx.Clock.Owner!=initial.Owner||
           rx.Clock.Shake!=shake||rx.Clock.Hit!=hit||rx.Clock.Reaction.State!=(rx.Elapsed<=initial.Shake?5000:5001)||
           rx.Clock.Reaction.TerminalRequested!=terminal||rx.Clock.Reaction.Control!=terminal||
           rx.Clock.Reaction.Contact!=initial.Reaction.Contact||rx.Clock.Reaction.Fingerprint!=initial.Reaction.Fingerprint||
           (!terminal&&rx.Clock.Reaction.Time!=(rx.Elapsed<=initial.Shake?clockTicks:clockTicks-initial.Shake))||
           rx.Life!=1200-contact.Latch.Hit.Damage||rx.AttackerPower!=contact.Latch.Hit.HitPower||rx.ReceiverPower!=contact.Latch.Hit.GivePower||
           terminal!=(idle!=null)||idle is {} peer&&(peer.Time is <1 or >121||peer.Animation!=0||peer.AirTime!=(peer.Time-1)%SourceRugalPeerIdleProgram.IdleDuration+1||
             peer.AnimTime!=peer.AirTime-SourceRugalPeerIdleProgram.IdleDuration||peer.PositionX!=f.PeerX||peer.Facing!=-f.Motion.Facing)||
           rx.Elapsed<10&&rx.MovedX!=null)
            throw new ArgumentException("Unproved wide active recovery ledger.");
        ValidateFrame(rx.Origin);
    }
    private SourceRugalOwnedStep StepWide(SourceRugalOwnedFrame f,InputBits raw)
    {
        var track=f.WideNormalSet!;var program=_wideNormalSet??throw new ArgumentException("Wide owner missing.");
        int n=f.Global.Command.Frame;
        if((track.RepeatMatrix==true)!=_wideRepeatMatrix)throw new ArgumentException("Foreign repeat matrix authority.");
        if((track.RepeatOwned==true)!=_wideRepeatOwned)throw new ArgumentException("Foreign repeated normal authority.");
        if((track.Continuous==true)!=_wideContinuous)throw new ArgumentException("Foreign continuous normal authority.");
        if((track.Unified==true)!=_wideUnified)throw new ArgumentException("Foreign unified normal authority.");
        if(!_wideUnified&&((track.TwoHit==true)!=(_wideTwoHitGeometry!=null)||(track.TwoHitSet==true)!=_wideTwoHitSet))throw new ArgumentException("Foreign two-hit authority.");
        if(!_wideUnified&&(track.TripProduct!=null)!=(_wideTrip!=null))throw new ArgumentException("Foreign Trip owner.");
        if(_wideRepeatOwned&&(track.Repeat!=null||track.Tail!=null&&(_wideRepeatMatrix?IsMatrixAttack(raw):raw==InputBits.LightPunch)))return StepRepeatedNormal(f,raw);
        if(_wideContinuous&&(track.Tail!=null||HasContinuousTerminal(track)))return StepContinuousTail(f,raw);
        if(track.Trip!=null)return StepWideTrip(f,raw);
        if(track.TripProduct!=null&&track.Cursor==null&&raw is not(InputBits.None or InputBits.Down) && raw!=(InputBits.Down|InputBits.HeavyKick))throw new ArgumentException("Unproved Trip command.");
        if(track.Second!=null)return StepWideSecond(f,raw);
        if(track.TwoHit==true&&track.Cursor==null&&raw!=InputBits.None&&!(raw==InputBits.HeavyPunch&&Float(Gap(f))<56||track.TwoHitSet==true&&raw==InputBits.HeavyKick))throw new ArgumentException("Unproved two-hit input.");
        if((track.EarlyReturn==true)!=_wideEarlyReturn||(track.IdleProduct!=null)!=(_wideIdlePeer!=null)||(track.Settlement==true)!=_wideSettlement)throw new ArgumentException("Foreign wide settlement authority.");
        if((f.OpeningHandoff!=null)!=(_opening!=null))throw new ArgumentException("Foreign wide opening authority.");
        if(n>=600)throw new ArgumentException("Wide scope ended.");
        if(f.OpeningHandoff is {} handoff&&(track.Walk==null||track.Walk.StopTicks<2))
            return StepWideOpeningWalk(f,raw,handoff);
        if(track.Cursor is {} active)
        {
            if(active.Returned)
            {
                if(_wideEarlyReturn&&track.Receiver is {Clock.Reaction.TerminalRequested:false})return StepWideEarlyNeutral(f,raw);
                throw new ArgumentException("Wide terminal return captured; next action not yet linked.");
            }
            if(track.Receiver==null&&_wideContact!.ProbeWide(f,active,track.Latch)!=track.Pending)throw new ArgumentException("Unproved wide contact receipt.");
            if(track.Pending!=null)
            {
                if(track.Pending.State==430&&_wideTrip!=null)return StepWideTrip(f,raw);
                if(!_wideSettlement||track.Pending.InitialClock==null)
                    throw new ArgumentException("Wide first contact captured; continuation not linked.");
                return StepWideFrozen(f,raw);
            }
        }
        bool entering=track.Cursor==null;
        bool down=(raw&InputBits.Down)!=0;var button=raw&~InputBits.Down;
        if(entering&&button==InputBits.None)
        {
            uint gap=Gap(f);
            if(down||track.CrouchCursor!=null)
            {
                var before=track.CrouchCursor??_wideCrouch!.BeginFromStanding(f.Motion);
                var prep=_wideCrouch!.Prepare(before,raw);
                var geometry=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+n,prep.Time,prep.PreviousState,0,gap);
                var step=_global.StepCrouch(f.Global,new(2,false,true,prep.Posture,f.Palette,0,0,prep.Commands),geometry,_wideCrouch,before,raw);
                var b=step.Receipt.Body.After;
                var after=f with{Global=step.Global.After,Motion=b.Motion,PreviousState=b.PreviousState,WideNormalSet=track with{CrouchCursor=b.Motion.State==0?null:b}};
                ValidateFrame(after);return new(after,step.Global,step.Motion,prep.Commands,gap){Crouch=step.Receipt};
            }
            var g=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+n,f.Motion.Time,f.PreviousState,0,gap);
            var idle=_global.StepFarNormalIdle(f.Global,new(2,false,true,"S",f.Palette,0,0,[]),g,_motion,f.Motion,contact:true,wide:true);
            var next=f with{Global=idle.Global.After,Motion=idle.Motion.After};
            ValidateFrame(next);return new(next,idle.Global,idle.Motion,[],gap);
        }
        if(entering&&(button is not(InputBits.LightPunch or InputBits.HeavyPunch or InputBits.LightKick or InputBits.HeavyKick)||
           down!=(track.CrouchCursor?.Motion.State==11))||!entering&&(button!=InputBits.None||down!=(track.Cursor!.OriginalState>=400)))
            throw new ArgumentException("Unproved wide physical input.");
        uint attackGap=Gap(f);
        var cursor=track.Cursor??program.StartScheduled(raw,Float(attackGap)-33,f.Motion.Facing,f.Global.Random);
        if(entering&&_wideUnified)track=SelectUnifiedRoute(track,cursor);
        if(entering&&cursor.OriginalState==210&&Float(attackGap)<64)
            throw new ArgumentException("Wide heavy motion would cross proved gap.");
        string name=button switch{InputBits.LightPunch=>"x",InputBits.HeavyPunch=>"y",InputBits.LightKick=>"a",InputBits.HeavyKick=>"b",_=>""};
        bool crouch=cursor.OriginalState>=400;
        string[] commands=crouch?(entering?["holddown",name,"hold"+name]:["holddown"]):(entering?[name,"hold"+name]:[]);
        var geo=new SourceRugalQuietGeometry((int)Float(attackGap),0,f.Origin+n,f.Motion.Time,f.PreviousState,0,attackGap);
        var result=_global.StepWideNormal(f.Global,new(2,false,entering,crouch?"C":"S",f.Palette,0,0,commands),geo,_motion,f.Motion,program,cursor,entering,_wideCrouch!);
        var latch=result.Body.HitDefs.Count==1?_wideContact!.Latch(cursor,result.Body):track.Latch;
        var returned=result.Body.After.Returned;
        var nextTrack=track with{Cursor=result.Body.After,CrouchCursor=null,Latch=returned?null:latch};
        var nextFrame=f with{Global=result.Global.After,Motion=result.Motion.After,PreviousState=returned?cursor.OriginalState:crouch?11:0,WideNormalSet=nextTrack};
        var pending=returned?null:_wideContact!.ProbeWide(nextFrame,result.Body.After,latch);
        nextFrame=nextFrame with{WideNormalSet=nextTrack with{Pending=pending}};
        ValidateFrame(nextFrame);return new(nextFrame,result.Global,result.Motion,commands,attackGap);
    }
    private SourceRugalOwnedStep StepWideOpeningWalk(SourceRugalOwnedFrame f,InputBits raw,SourceRugalOpeningHandoff handoff)
    {
        var track=f.WideNormalSet!;int n=f.Global.Command.Frame;
        bool bridge=n==handoff.FirstControlFrame;
        if(bridge&&System.Text.Json.JsonSerializer.Serialize(f)!=System.Text.Json.JsonSerializer.Serialize(ReplayHandoff(f)))
            throw new ArgumentException("Unproved composed opening handoff snapshot.");
        var forward=f.Motion.Facing==1?InputBits.Right:InputBits.Left;
        var walk=track.Walk;
        if(bridge?raw!=InputBits.None:walk==null?raw!=forward:walk.StopTicks==1?raw!=InputBits.None:raw!=forward&&raw!=InputBits.None)
            throw new ArgumentException("Unproved composed opening physical walk.");
        int dir=raw==forward?1:0;
        if(dir==1&&walk?.Ticks>=50)throw new ArgumentException("Opening walk scope limit.");
        bool edge=dir==1&&walk==null;
        string[] commands=dir==0?[]:edge?["holdfwd","fwd"]:["holdfwd"];
        int state=dir==0?0:20;bool transfer=state!=f.Motion.State;
        var prepared=transfer?f.Motion with{State=state,Time=0}:f.Motion;
        int previous=transfer?f.Motion.State:f.PreviousState;
        uint gap=Gap(f);
        var geometry=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+n,prepared.Time,previous,0,gap);
        var result=_global.StepOwned(f.Global,new(2,false,true,"S",f.Palette,0,0,commands),geometry,_motion,prepared,dir,
            openingReturned:true,specialOpeningReturned:f.OpeningSpecialPause!=null);
        var nextWalk=bridge?null:dir==1?new SourceRugalOpeningWalk((walk?.Ticks??0)+1,0):walk! with{StopTicks=walk.StopTicks+1};
        var after=f with{Global=result.Global.After,Motion=result.Motion.After,PreviousState=previous,LastDirection=dir,
            LastForward=edge?n:f.LastForward,WideNormalSet=track with{AnchorX=result.Motion.After.PositionX,Walk=nextWalk}};
        ValidateFrame(after);return new(after,result.Global,result.Motion,commands,gap);
    }
    private SourceRugalOwnedStep StepWideFrozen(SourceRugalOwnedFrame f,InputBits raw)
    {
        var track=f.WideNormalSet!;var cursor=track.Cursor!;bool crouch=cursor.OriginalState>=400;
        if(raw!=(crouch?InputBits.Down:InputBits.None))throw new ArgumentException("Unproved wide frozen physical input.");
        var prior=track.Receiver??_wideContact!.OpenWide(f);
        if(prior.AttackerFreeze<=0&&_wideIdlePeer!=null)return StepWideActive(f,prior,raw);
        var receiver=_wideContact!.StepWideReceiver(prior);
        var seen=f.Global.Command.Seat==0?prior:receiver;
        var observation=new SourceRugalPostHitObservation(new SourceRugalObservedReceiver(seen.Clock,seen.Life,seen.ReceiverPower,seen.Elapsed>0,track.Pending!.Latch.Hit.Damage),
            prior.AttackerPower,prior.Elapsed<=1?0:prior.AttackerPower,1);
        uint gap=Gap(f);
        var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
        string[] commands=crouch?["holddown"]:[];
        var result=_global.StepWideContactFrozen(f.Global,new(2,true,false,crouch?"C":"S",f.Palette,0,0,commands),
            geo,_motion,f.Motion,_wideNormalSet!,cursor,observation);
        var next=cursor with{Random=result.Global.After.Random,Var50=result.Global.After.IntBank[50]};
        var after=f with{Global=result.Global.After,Motion=result.Motion.After,WideNormalSet=track with{Cursor=next,Receiver=receiver}};
        ValidateFrame(after);return new(after,result.Global,result.Motion,commands,gap);
    }
    private SourceRugalOwnedStep StepWideActive(SourceRugalOwnedFrame f,SourceRugalFarReceiverFrame prior,InputBits raw)
    {
        var track=f.WideNormalSet!;var cursor=track.Cursor!;bool crouch=cursor.OriginalState>=400;
        int duration=_wideNormalSet!.DurationFor(cursor.OriginalState);
        var initial=track.Pending!.InitialClock!.Value;
        int total=initial.Shake+initial.Hit+1;
        var laterPath=PathFor(cursor.OriginalState,track.TwoHitSet==true);
        bool later=_wideTwoHitGeometry!=null&&track.TwoHit==true&&laterPath!=null&&track.Latch!.Before.Time==laterPath.FirstTime;
        if(!later&&track.Latch!.Before.Time!=SourceRugalFirstNormalContact.LatestActivation(cursor.OriginalState,duration)||
           !_wideEarlyReturn&&prior.Origin.WideNormalSet!.Cursor!.Time+total-10>duration+1)
            throw new ArgumentException("Unproved later HitDef or early wide attacker return.");
        _wideContact!.ValidateWideReceiver(prior);
        var receiver=track.Idle==null?_wideContact.StepWideReceiver(prior):prior;
        var idle=track.Idle is {} previous?_wideIdlePeer!.Step(previous):
            receiver.Clock.Reaction.TerminalRequested?_wideIdlePeer!.Enter(receiver.Clock,receiver.PositionX,-f.Motion.Facing,_wideContact.TerminalAnimTime(receiver)):(SourceRugalPeerIdleFrame?)null;
        var seen=f.Global.Command.Seat==0?prior:receiver;
        var seenIdle=f.Global.Command.Seat==0?track.Idle:idle;
        var observed=new SourceRugalPostHitObservation(new SourceRugalObservedReceiver(seen.Clock,seen.Life,seen.ReceiverPower,true,track.Pending!.Latch.Hit.Damage),
            prior.AttackerPower,prior.AttackerPower,1+prior.Elapsed-10+Math.Max(0,(track.Idle?.Time??1)-1),track.Idle==null,seenIdle);
        uint gap=Gap(f with{PeerX=seen.PositionX});
        var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
        string[] commands=crouch?["holddown"]:[];
        var result=_global.StepWideContactActive(f.Global,new(2,false,false,crouch?"C":"S",f.Palette,0,0,commands),geo,_motion,f.Motion,_wideNormalSet!,cursor,observed,_wideCrouch!,permitReturn:_wideEarlyReturn||receiver.Clock.Reaction.TerminalRequested,permitLater:later);
        var next=result.Body.After;
        if(result.Body.HitDefs.Count!=0)
        {
            if(!later)throw new ArgumentException("Unproved later source activation.");
            return CreateSecondContact(f,receiver,result.Global,result.Motion,result.Body,commands,gap);
        }
        var after=f with{Global=result.Global.After,Motion=result.Motion.After,PeerX=receiver.PositionX,
            PreviousState=next.Returned?cursor.OriginalState:f.PreviousState,WideNormalSet=track with{Cursor=next,Receiver=receiver,Idle=idle}};
        ValidateFrame(after);return new(after,result.Global,result.Motion,commands,gap);
    }
    private SourceRugalOwnedStep StepWideEarlyNeutral(SourceRugalOwnedFrame f,InputBits raw)
    {
        var track=f.WideNormalSet!;var cursor=track.Cursor!;var prior=track.Receiver!;
        bool crouch=cursor.OriginalState>=400;
        if(raw!=(crouch?InputBits.Down:InputBits.None)||prior.AttackerFreeze!=0||track.Idle!=null)
            throw new ArgumentException("Unproved early-return neutral input.");
        _wideContact!.ValidateWideReceiver(prior);
        var receiver=_wideContact.StepWideReceiver(prior);
        var idle=receiver.Clock.Reaction.TerminalRequested?_wideIdlePeer!.Enter(receiver.Clock,receiver.PositionX,-f.Motion.Facing,_wideContact.TerminalAnimTime(receiver)):(SourceRugalPeerIdleFrame?)null;
        var seen=f.Global.Command.Seat==0?prior:receiver;
        var seenIdle=f.Global.Command.Seat==0?null:idle;
        // The owner 0/11 header defaults movehitpersist=0; target persists
        // until the receiver leaves Hit move type (pinned engine dropTargets).
        var observed=new SourceRugalPostHitObservation(new SourceRugalObservedReceiver(seen.Clock,seen.Life,seen.ReceiverPower,true,track.Pending!.Latch.Hit.Damage),
            receiver.AttackerPower,receiver.AttackerPower,0,!seen.Clock.Reaction.TerminalRequested,seenIdle);
        uint gap=Gap(f with{PeerX=seen.PositionX});
        var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
        string[] commands=crouch?["holddown"]:[];
        var result=_global.StepWideEarlyNeutral(f.Global,new(2,false,true,crouch?"C":"S",f.Palette,0,0,commands),geo,_motion,f.Motion,_wideCrouch!,observed,cursor.OriginalState);
        var next=cursor with{Random=result.Global.After.Random,Var50=result.Global.After.IntBank[50]};
        var after=f with{Global=result.Global.After,Motion=result.Motion.After,PeerX=receiver.PositionX,
            WideNormalSet=track with{Cursor=next,Receiver=receiver,Idle=idle}};
        ValidateFrame(after);return new(after,result.Global,result.Motion,commands,gap);
    }
}
