using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Input;
namespace NewKOF.BattleCore.Combat;

/// <summary>A post-opening controlled Rugal root against a fixed quiet source
/// peer. The peer is an observation anchor, not a second simulated actor.</summary>
public sealed record SourceRugalOpeningHandoff(string Product,int WaitPhase1,int FirstControlFrame,int FirstControlGameTime);
public sealed record SourceRugalNormalState(string Product,int Completed,bool Held,SourceRugalHitReceipt? ActiveHit);
public sealed record SourceRugalFarNormalTrack(string Product,uint AnchorX,int LightPunch,int HeavyPunch,int LightKick,int HeavyKick,SourceRugalNormalSetFrame? Cursor=null)
{
    [System.Text.Json.Serialization.JsonIgnore] public int Completed=>LightPunch+HeavyPunch+LightKick+HeavyKick;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? FirstContactProduct{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalScheduledLatch? Latch{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalScheduledContact? Pending{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool Settlement{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool Recovery{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? IdleProduct{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalPeerIdleFrame? Idle{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalFarReceiverFrame? Receiver{get;init;}
}
public sealed record SourceRugalOwnedFrame(SourceRugalPrefixFrame Global,SourceOwnedMotionFrame Motion,
    uint PeerX,int LastDirection,int LastForward,int LastBack,int PreviousState,int Palette,int Origin)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalNormalState? Normal{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? ContactProduct{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalContactBoundary? PendingContact{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool ContinueContact{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalReceiverFrame? Receiver{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? PeerIdleProduct{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalPeerIdleFrame? PeerIdle{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool RepeatContact{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalReceiverFrame? PriorReceiver{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalOpeningHandoff? OpeningHandoff{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalOpeningCursor? OpeningCursor{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalIntroPause? OpeningSpecialPause{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? CrouchProduct{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceOwnedCrouchFrame? CrouchCursor{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalFarNormalTrack? FarNormalSet{get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalWideNormalTrack? WideNormalSet{get;init;}
}
public sealed record SourceRugalOwnedStep(SourceRugalOwnedFrame After,SourceRugalPrefixStep Global,
    SourceOwnedMotionStep Motion,IReadOnlyList<string> Commands,uint GapBefore)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceRugalCrouchReceipt? Crouch{get;init;}
}
public sealed partial class SourceRugalOwnedSession
{
    private const string HorizontalDigest="b576d1f94d669ddc90af5cff61588c4dd3a4ffa45827cc6bbb84f89968395337";
    private readonly SourceRugalGlobalPrefix _global;
    private readonly SourceOwnedCommonMotionProgram _motion;
    private readonly SourceRugalOpeningProgram? _opening;
    private readonly SourceOwnedCrouchProgram? _crouch;
    private readonly SourceRugalNormalSetProgram? _farNormalSet;
    private readonly SourceRugalFirstNormalContact? _farContact;
    private readonly bool _farSettlement,_farRecovery;
    private readonly SourceRugalPeerIdleProgram? _farIdlePeer;
    private readonly int _forward,_back;private readonly SourceRugalNormalAttack? _normal;private readonly SourceRugalContactProgram? _contact;private readonly bool _continueContact;private readonly SourceRugalPeerIdleProgram? _peerIdle;private readonly bool _repeatContact;
    private SourceRugalOwnedSession(SourceRugalGlobalPrefix global,SourceOwnedCommonMotionProgram motion,int forward,int back,SourceRugalNormalAttack? normal=null,SourceRugalContactProgram? contact=null,bool continueContact=false,SourceRugalPeerIdleProgram? peerIdle=null,bool repeatContact=false,SourceRugalOpeningProgram? opening=null,SourceOwnedCrouchProgram? crouch=null,SourceRugalNormalSetProgram? farNormalSet=null,SourceRugalFirstNormalContact? farContact=null,bool farSettlement=false,bool farRecovery=false,SourceRugalPeerIdleProgram? farIdlePeer=null,SourceRugalNormalSetProgram? wideNormalSet=null,SourceRugalFirstNormalContact? wideContact=null,SourceOwnedCrouchProgram? wideCrouch=null,bool wideSettlement=false,SourceRugalPeerIdleProgram? wideIdlePeer=null,bool wideEarlyReturn=false)
    { _wideEarlyReturn=wideEarlyReturn;_wideIdlePeer=wideIdlePeer;_wideSettlement=wideSettlement;_wideNormalSet=wideNormalSet;_wideContact=wideContact;_wideCrouch=wideCrouch;_farIdlePeer=farIdlePeer;_farRecovery=farRecovery;_farSettlement=farSettlement;_farContact=farContact;_farNormalSet=farNormalSet;_crouch=crouch;_opening=opening;_repeatContact=repeatContact;_peerIdle=peerIdle;_continueContact=continueContact;_contact=contact;_global=global;_motion=motion;_forward=forward;_back=back;_normal=normal; }
    public static SourceRugalOwnedSession Parse(byte[] global,byte[] slice,byte[] ids,byte[] motion,byte[] horizontal,byte[]? normal=null,byte[]? contact=null,bool continueContact=false,byte[]? peerIdle=null,bool repeatContact=false,byte[]? opening=null,byte[]? crouch=null,byte[]? farNormalSet=null,byte[]? farGeometry=null,byte[]? farPeer=null,bool farSettlement=false,bool farRecovery=false,byte[]? farIdlePeer=null,byte[]? wideNormalSet=null,byte[]? wideGeometry=null,byte[]? widePeer=null,byte[]? wideCrouch=null,bool wideSettlement=false,byte[]? wideIdlePeer=null,bool wideEarlyReturn=false)
    {
        if(Convert.ToHexString(SHA256.HashData(global)).ToLowerInvariant()!="1c4c9fb6ca80da3390e0fb3dbdf7a238f358ce26489a04c398a51cb33f857780"||
           Convert.ToHexString(SHA256.HashData(horizontal)).ToLowerInvariant()!=HorizontalDigest)
            throw new ArgumentException("Unproved horizontal command product.");
        var m=SourceOwnedCommonMotionProgram.Parse(motion);
        if(m.Owner!="Rugal2002")throw new ArgumentException("Foreign positive body.");
        using var d=JsonDocument.Parse(horizontal);
        var commands=d.RootElement.GetProperty("commands").EnumerateArray().ToArray();
        int Window(string name)=>int.Parse(commands.Single(c=>c.GetProperty("role").GetString()==name)
            .GetProperty("time").GetString()!,CultureInfo.InvariantCulture);
        var contactProgram=contact is null?null:SourceRugalContactProgram.Parse(normal??throw new ArgumentException("Missing contact attacker."),contact);
        if(wideNormalSet!=null||wideGeometry!=null||widePeer!=null||wideCrouch!=null||wideSettlement||wideIdlePeer!=null||wideEarlyReturn)
        {
            if(wideEarlyReturn&&wideIdlePeer==null||wideIdlePeer!=null&&!wideSettlement||wideNormalSet==null||wideGeometry==null||widePeer==null||wideCrouch==null||normal!=null||contact!=null||continueContact||peerIdle!=null||repeatContact||opening!=null&&!wideEarlyReturn||crouch!=null||
               farNormalSet!=null||farGeometry!=null||farPeer!=null||farSettlement||farRecovery||farIdlePeer!=null)
                throw new ArgumentException("Ambiguous wide normal authority.");
        }
        if(farIdlePeer!=null&&!farRecovery)throw new ArgumentException("Missing recovery authority.");
        if(farRecovery&&!farSettlement)throw new ArgumentException("Missing payment authority.");
        if((farGeometry!=null||farPeer!=null||farSettlement)&&(farNormalSet==null||farGeometry==null||farPeer==null))throw new ArgumentException("Incomplete far contact authority.");
        if(farNormalSet!=null&&(normal!=null||contact!=null||continueContact||peerIdle!=null||repeatContact||opening!=null||crouch!=null))throw new ArgumentException("Ambiguous normal ownership.");
        if(crouch!=null&&opening==null||opening!=null&&!repeatContact&&wideNormalSet==null||repeatContact&&peerIdle==null||peerIdle!=null&&!continueContact||continueContact&&contactProgram==null)throw new ArgumentException("Missing receiver product.");
        return new(SourceRugalGlobalPrefix.Parse(global,slice,ids),m,Window("FF"),Window("BB"),normal is null?null:new(normal,contactProgram),contactProgram,continueContact,peerIdle is null?null:new(peerIdle),repeatContact,opening is null?null:SourceRugalOpeningProgram.Parse(opening,global,slice,ids,motion),crouch is null?null:SourceOwnedCrouchProgram.Parse(crouch,motion),farNormalSet is null?null:SourceRugalNormalSetProgram.Parse(farNormalSet),farGeometry is null?null:SourceRugalFirstNormalContact.Parse(farNormalSet!,farGeometry,farPeer!),farSettlement,farRecovery,farIdlePeer is null?null:new SourceRugalPeerIdleProgram(farIdlePeer),wideNormalSet is null?null:SourceRugalNormalSetProgram.Parse(wideNormalSet),wideGeometry is null?null:SourceRugalFirstNormalContact.Parse(wideNormalSet!,wideGeometry,widePeer!),wideCrouch is null?null:SourceOwnedCrouchProgram.Parse(wideCrouch,motion),wideSettlement,wideIdlePeer is null?null:new SourceRugalPeerIdleProgram(wideIdlePeer),wideEarlyReturn);
    }
    static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    static float Float(uint x)=>BitConverter.UInt32BitsToSingle(x);
    public SourceRugalOwnedFrame Start(int seat,float actorX,float peerX,bool mirror,int seed,int palette,int gameTimeOrigin=1)
    {
        if(!_wideUnified&&_wideTwoHitGeometry!=null&&!TwoHitGap(MathF.Abs(peerX-actorX),_wideTwoHitSet))throw new ArgumentException("Unproved two-hit distance.");
        if(_opening!=null&&_wideNormalSet!=null||(_contact!=null||_farNormalSet!=null||_wideNormalSet!=null)&&mirror||seat is not(0 or 1)||palette is <1 or >11||gameTimeOrigin is <1 or >=999000)
            throw new ArgumentException("Unproved owned entry.");
        int facing=seat==0?1:-1;
        var f=new SourceRugalOwnedFrame(_global.Start(seat,seat+100,101-seat,mirror?"RUGAL":"Krizalid",mirror?"fxm508":"Nyankoro",seed),
            _motion.Start(facing,0,0) with{PositionX=Bits(actorX)},Bits(peerX),0,-1,-1,0,palette,gameTimeOrigin){Normal=_normal is null?null:new(SourceRugalNormalAttack.Digest,0,false,null),ContactProduct=_contact is null?null:SourceRugalContactProgram.Digest,ContinueContact=_continueContact,PeerIdleProduct=_peerIdle is null?null:SourceRugalPeerIdleProgram.Digest,RepeatContact=_repeatContact,CrouchProduct=_crouch==null?null:SourceOwnedCrouchProgram.Digest,FarNormalSet=_farNormalSet==null?null:new(SourceRugalNormalSetProgram.Digest,Bits(actorX),0,0,0,0){FirstContactProduct=_farContact==null?null:SourceRugalFirstNormalContact.Product,Settlement=_farSettlement,Recovery=_farRecovery,IdleProduct=_farIdlePeer==null?null:SourceRugalPeerIdleProgram.Digest},WideNormalSet=_wideNormalSet==null?null:new(SourceRugalNormalSetProgram.Digest,SourceRugalFirstNormalContact.Product,SourceOwnedCrouchProgram.Digest,Bits(actorX)){Settlement=_wideSettlement?true:null,IdleProduct=_wideIdlePeer==null?null:SourceRugalPeerIdleProgram.Digest,EarlyReturn=_wideEarlyReturn?true:null,TwoHit=!_wideUnified&&_wideTwoHitGeometry!=null?true:null,TwoHitSet=!_wideUnified&&_wideTwoHitSet?true:null,TripProduct=!_wideUnified&&_wideTrip!=null?SourceRugalTripProgram.Digest:null,Unified=_wideUnified?true:null,Continuous=_wideContinuous?true:null,RepeatOwned=_wideRepeatOwned?true:null,RepeatMatrix=_wideRepeatMatrix?true:null}};
        ValidateFrame(f);return f;
    }
    public SourceRugalOwnedFrame StartOpeningHost(int seat,int seed,int palette,int waitPhase1,int gameTimeOrigin=0)
    {
        if(_opening is null||seat is not(0 or 1)||waitPhase1 is not(29 or 34)||palette is not(3 or 11)||gameTimeOrigin is <0 or >=999000)
            throw new ArgumentException("Unproved ordinary opening handoff.");
        var opening=_opening.Start(seat,false,palette,seed,gameTimeOrigin);
        return ProjectOpening(opening,new(SourceRugalOpeningProgram.Digest,waitPhase1,134,gameTimeOrigin+133));
    }
    public SourceRugalOwnedFrame StartSpecialOpeningHost(int seat,int seed,int palette,int waitPhase1,int gameTimeOrigin=0)
    {
        if(_opening is null||seat is not(0 or 1)||waitPhase1 is not(149 or 154)||palette is not(1 or 2 or 7 or 8)||gameTimeOrigin is <0 or >=999000)
            throw new ArgumentException("Unproved special opening handoff.");
        var opening=_opening.StartSpecial(seat,false,palette,seed,gameTimeOrigin);
        return ProjectOpening(opening,new(SourceRugalOpeningProgram.Digest,waitPhase1,386,gameTimeOrigin+385));
    }
    private SourceRugalOwnedFrame ProjectOpening(SourceRugalOpeningFrame opening,SourceRugalOpeningHandoff handoff)
    {
        int facing=opening.Global.Command.Seat==0?1:-1;
        var motion=new SourceOwnedMotionFrame("Rugal2002",opening.Cursor.State,opening.Cursor.Time,opening.Cursor.Animation,opening.Cursor.AirTime,
            facing,Bits(-100*facing),0,opening.Global.IntBank[10],opening.Global.IntBank[30]);
        var f=new SourceRugalOwnedFrame(opening.Global,motion,Bits(100*facing),0,-1,-1,opening.Cursor.PreviousState,opening.Palette,opening.Origin)
        {Normal=new(SourceRugalNormalAttack.Digest,0,false,null),ContactProduct=SourceRugalContactProgram.Digest,ContinueContact=true,
         PeerIdleProduct=SourceRugalPeerIdleProgram.Digest,RepeatContact=true,OpeningHandoff=handoff,
         OpeningCursor=opening.Global.Command.Frame<handoff.FirstControlFrame?opening.Cursor:null,OpeningSpecialPause=opening.SpecialPause,CrouchProduct=_crouch==null?null:SourceOwnedCrouchProgram.Digest};
        if(_wideNormalSet!=null)
            f=f with{Normal=null,ContactProduct=null,ContinueContact=false,PeerIdleProduct=null,RepeatContact=false,CrouchProduct=null,
                WideNormalSet=new(SourceRugalNormalSetProgram.Digest,SourceRugalFirstNormalContact.Product,SourceOwnedCrouchProgram.Digest,motion.PositionX)
                {Settlement=true,IdleProduct=SourceRugalPeerIdleProgram.Digest,EarlyReturn=true}};
        ValidateFrame(f);return f;
    }
    private SourceRugalOpeningStep AdvanceOpening(SourceRugalOwnedFrame f)
    {
        int n=f.Global.Command.Frame;var h=f.OpeningHandoff!;
        int first=h.FirstControlFrame-1;string? observed=n==first?"fwd":null;
        return (_opening??throw new ArgumentException("Opening product missing.")).Step(
            new SourceRugalOpeningFrame(f.Global,f.OpeningCursor!,f.Palette,f.Origin){SpecialPause=f.OpeningSpecialPause},n<h.WaitPhase1?0:n<first?1:2,observed,observed);
    }
    public SourceRugalOwnedFrame StartFromOpening(int seat,int seed,int palette,int waitPhase1,int gameTimeOrigin=0)
    {
        var f=StartOpeningHost(seat,seed,palette,waitPhase1,gameTimeOrigin);
        for(int n=0;n<134;n++)
            f=ProjectOpening(AdvanceOpening(f).After,f.OpeningHandoff!);
        return f;
    }
    public SourceRugalOwnedFrame StartFromSpecialOpening(int seat,int seed,int palette,int waitPhase1,int gameTimeOrigin=0)
    {
        var f=StartSpecialOpeningHost(seat,seed,palette,waitPhase1,gameTimeOrigin);
        for(int n=0;n<386;n++)
            f=ProjectOpening(AdvanceOpening(f).After,f.OpeningHandoff!);
        return f;
    }
    private SourceRugalOwnedFrame ReplayHandoff(SourceRugalOwnedFrame f)=>
        f.OpeningSpecialPause==null
            ?StartFromOpening(f.Global.Command.Seat,f.Global.Random.InitialSeed,f.Palette,f.OpeningHandoff!.WaitPhase1,f.Origin)
            :StartFromSpecialOpening(f.Global.Command.Seat,f.Global.Random.InitialSeed,f.Palette,f.OpeningHandoff!.WaitPhase1,f.Origin);
    public (SourceRugalOwnedFrame After,SourceRugalOpeningStep Schedule) StepOpeningHost(SourceRugalOwnedFrame f,InputBits raw)
    {
        if(f.OpeningCursor==null||_opening==null||(f.CrouchProduct!=null)!=(_crouch!=null)||(f.WideNormalSet!=null)!=(_wideNormalSet!=null))throw new ArgumentException("Unproved opening host entry.");
        ValidateFrame(f);int n=f.Global.Command.Frame;
        // Only the captured human command observation at phase 2 is admitted.
        // The paired root/child observation is not a generic raw CMD decoder.
        var expected=n==f.OpeningHandoff!.FirstControlFrame-1?(f.Motion.Facing==1?InputBits.Right:InputBits.Left):InputBits.None;
        if(raw!=expected)throw new ArgumentException("Unproved opening physical input.");
        var step=AdvanceOpening(f);
        var next=ProjectOpening(step.After,f.OpeningHandoff!);
        if(next.OpeningCursor==null)
        {
            var independentlyReplayed=ReplayHandoff(f);
            if(JsonSerializer.Serialize(next)!=JsonSerializer.Serialize(independentlyReplayed))
                throw new ArgumentException("Unproved continuous opening transfer.");
        }
        return(next,step);
    }
    private static void ValidateOpeningFrame(SourceRugalOwnedFrame f)
    {
        var h=f.OpeningHandoff;var c=f.OpeningCursor!;var g=f.Global;var cmd=g.Command;
        int n=cmd.Frame,seat=cmd.Seat,face=seat==0?1:-1;
        bool special=f.OpeningSpecialPause!=null;int first=special?386:134;int intro=special?192:191;int duration=special?378:126;
        if(special&&f.OpeningSpecialPause!=(n==0?new SourceRugalIntroPause(-1,0,0,0):new SourceRugalIntroPause(0,120,120,Math.Max(0,121-n))))
            throw new ArgumentException("Unproved active special pause receipt.");
        if(f.FarNormalSet!=null||f.CrouchCursor!=null||f.CrouchProduct!=null&&f.CrouchProduct!=SourceOwnedCrouchProgram.Digest||h==null||h.Product!=SourceRugalOpeningProgram.Digest||(special?h.WaitPhase1 is not(149 or 154):h.WaitPhase1 is not(29 or 34))||h.FirstControlFrame!=first||
           h.FirstControlGameTime!=f.Origin+first-1||n<0||n>=first||f.Origin is <0 or >=999000||(special?f.Palette is not(1 or 2 or 7 or 8):f.Palette is not(3 or 11))||
           seat is not(0 or 1)||cmd.RootId!=seat+100||cmd.EnemyId!=101-seat||cmd.EnemyName!="Krizalid"||cmd.EnemyAuthor!="Nyankoro"||
           g.Product!="1c4c9fb6ca80da3390e0fb3dbdf7a238f358ce26489a04c398a51cb33f857780"||
           g.Phase!=(n==0?-1:n<=h.WaitPhase1?0:1)||g.LastGameTime!=(n==0?-1:f.Origin+n-1)||g.Random.Draws!=3L*n||g.ExtraDraws!=0||
           g.IntBank.Count!=60||g.FloatBank.Count!=60||g.IntBank[30]!=0||g.IntBank[12]!=0||
           c.Control||c.RootVisits<0||
           (n==0?c!=new SourceRugalOpeningCursor(5900,0,0,0,0,false,false,0):
             n<=duration?(c.State!=intro||c.Time!=n||c.Animation!=intro||c.AirTime!=n||c.PreviousState!=190):
             (c.State!=0||c.Time!=n-duration||c.Animation!=0||c.AirTime!=n-duration||c.PreviousState!=intro))||
           f.Motion!=new SourceOwnedMotionFrame("Rugal2002",c.State,c.Time,c.Animation,c.AirTime,face,Bits(-100*face),0,g.IntBank[10],g.IntBank[30])||
           f.PeerX!=Bits(100*face)||f.PreviousState!=c.PreviousState||f.LastDirection!=0||f.LastForward!=-1||f.LastBack!=-1||
           (f.WideNormalSet==null?(f.Normal!=new SourceRugalNormalState(SourceRugalNormalAttack.Digest,0,false,null)||
             f.ContactProduct!=SourceRugalContactProgram.Digest||!f.ContinueContact||f.PeerIdleProduct!=SourceRugalPeerIdleProgram.Digest||!f.RepeatContact):
             (f.Normal!=null||f.ContactProduct!=null||f.ContinueContact||f.PeerIdleProduct!=null||f.RepeatContact||f.CrouchProduct!=null||
               f.WideNormalSet!=new SourceRugalWideNormalTrack(SourceRugalNormalSetProgram.Digest,SourceRugalFirstNormalContact.Product,SourceOwnedCrouchProgram.Digest,f.Motion.PositionX)
               {Settlement=true,IdleProduct=SourceRugalPeerIdleProgram.Digest,EarlyReturn=true}))||
           f.Receiver!=null||f.PriorReceiver!=null||f.PendingContact!=null||f.PeerIdle!=null)
            throw new ArgumentException("Unproved live opening cursor.");
        g.Random.Validate();
        int count=n==0?0:n<=h.WaitPhase1?1:3;
        if(cmd.Pool.Instances.Count!=count||cmd.Pool.NextInstanceId!=count+1||
           cmd.Children.Count!=(count==3?2:count)||cmd.Pool.Frame!=(count==3?h.WaitPhase1:0)||cmd.Pool.Root0!=100||cmd.Pool.Root1!=101||
           cmd.Var27!=(count==3?21250:(int?)null)||g.IntBank[27]!=(count==3?21250:0)||cmd.Parent12!=null||
           (n>0&&(cmd.Children[0].InstanceId!=1||cmd.Children[0].Time!=n||cmd.Children[0].Var1!=null||cmd.Children[0].Var2!=null))||
           (count==3&&(cmd.Children[1].InstanceId!=2||cmd.Children[1].Time!=n-h.WaitPhase1||cmd.Children[1].Var1!=null||cmd.Children[1].Var2!=null))||
           (n>0&&(cmd.Pool.Instances[0].InstanceId!=1||cmd.Pool.Instances[0].SourceId!=10000||cmd.Pool.Instances[0].CreatedFrame!=0))||
           (count==3&&(cmd.Pool.Instances[1].InstanceId!=2||cmd.Pool.Instances[1].CreatedFrame!=h.WaitPhase1||cmd.Pool.Instances[1].SourceId!=31250||
               cmd.Pool.Instances[2].InstanceId!=3||cmd.Pool.Instances[2].CreatedFrame!=h.WaitPhase1||cmd.Pool.Instances[2].SourceId!=21250||cmd.Pool.Instances[2].Site!=(special?13:12)||
               cmd.AiSwitch is not {InstanceId:3,Var59:0}||cmd.AiSwitch.Time!=n-h.WaitPhase1))||
           (count!=3&&cmd.AiSwitch!=null))
            throw new ArgumentException("Unproved opening helper ledger.");
    }
    private static uint Gap(SourceRugalOwnedFrame f)
    {
        var v=SourceFloat32.Add(f.PeerX,SourceFloat32.Negate(f.Motion.PositionX));
        return f.Motion.Facing==1?v:SourceFloat32.Negate(v);
    }
    internal static void ValidateFrame(SourceRugalOwnedFrame f)
    {
        if(f.WideNormalSet is {} wide)
        {
            if(f.OpeningCursor!=null){ValidateOpeningFrame(f);return;}
            ValidateWideFrame(f,wide);return;
        }
        if(f.FarNormalSet is {} far)ValidateFarNormalFrame(f,far);
        if(f.CrouchProduct!=null&&f.CrouchProduct!=SourceOwnedCrouchProgram.Digest)
            throw new ArgumentException("Foreign crouch product.");
        if(f.CrouchCursor is {} cc&&(f.CrouchProduct==null||cc.Motion!=f.Motion||cc.PreviousState!=f.PreviousState||
           f.Motion.State is not(10 or 11 or 12)||cc.Posture!=(f.Motion.State==12?"S":"C")||cc.DownHeld!=(f.Motion.State!=12)||!cc.Control||
           cc.AnchorX!=f.Motion.PositionX||cc.Motion.VelocityX!=0||cc.Tick<1||cc.Tick>600||cc.Motion.Time<1||cc.Motion.Time>cc.Tick||
           cc.Motion.AirTime!=cc.Motion.Time||cc.Motion.Animation!=cc.Motion.State||
           (cc.Motion.State is 10 or 12&&cc.Motion.Time>6)||
           f.OpeningCursor!=null||f.PendingContact!=null||f.Receiver!=null||f.PriorReceiver!=null||f.PeerIdle!=null||
           f.LastDirection!=0||f.Normal?.ActiveHit!=null))
            throw new ArgumentException("Unproved active crouch cursor.");
        if(f.OpeningCursor!=null){ValidateOpeningFrame(f);return;}
        int n=f.Global.Command.Frame;int seat=f.Global.Command.Seat;
        var handoff=f.OpeningHandoff;bool special=f.OpeningSpecialPause!=null;int first=special?386:134;
        if(special&&(handoff==null||f.OpeningSpecialPause!=new SourceRugalIntroPause(0,120,120,0)))throw new ArgumentException("Unproved retired special pause receipt.");
        if(handoff is not null&&(handoff.Product!=SourceRugalOpeningProgram.Digest||(special?handoff.WaitPhase1 is not(149 or 154):handoff.WaitPhase1 is not(29 or 34))||
            handoff.FirstControlFrame!=first||handoff.FirstControlGameTime!=f.Origin+first-1||n<first||!f.RepeatContact||(special?f.Palette is not(1 or 2 or 7 or 8):f.Palette is not(3 or 11))||
            f.Global.Command.AiSwitch!=null||f.Global.Command.Pool.Instances.Count!=2||
            f.Global.Command.Pool.Instances[0].CreatedFrame!=0||f.Global.Command.Pool.Instances[1].CreatedFrame!=handoff.WaitPhase1||
            f.Global.Command.Pool.NextInstanceId!=4||f.Global.Command.Pool.Instances[0].InstanceId!=1||f.Global.Command.Pool.Instances[1].InstanceId!=2))
            throw new ArgumentException("Unproved opening handoff ledger.");
        if(seat is not(0 or 1)||f.Motion.Owner!="Rugal2002"||f.Motion.Facing!=(seat==0?1:-1)||
           f.Global.Product!="1c4c9fb6ca80da3390e0fb3dbdf7a238f358ce26489a04c398a51cb33f857780"||
           f.Global.Command.RootId!=seat+100||f.Global.Command.EnemyId!=101-seat||f.Global.Phase!=(n==0?-1:2)||
           f.Global.Random.Draws!=3L*n+f.Global.ExtraDraws||f.Motion.Time<0||f.Motion.Time>n||(f.Motion.State!=(f.LastDirection==0?0:20)&&!(f.Normal!=null&&f.Motion.State==200&&f.LastDirection==0)&&f.CrouchCursor==null&&f.FarNormalSet?.Cursor==null)||(f.PreviousState is not(0 or 20)&&!(f.Normal!=null&&f.PreviousState==200)&&!(handoff!=null&&f.PreviousState==(special?192:191))&&!(f.CrouchProduct!=null&&f.PreviousState==12)&&f.CrouchCursor==null&&f.FarNormalSet==null)||f.LastDirection is <-1 or >1||
           f.LastForward< -1||f.LastBack< -1||f.LastForward>=n||f.LastBack>=n||
           f.Origin<(handoff==null?1:0)||f.Origin>=999000||f.Palette is <1 or >11||n is <0 or >600||
           f.Global.LastGameTime!=(n==0?-1:f.Origin+n-1)||f.Global.IntBank.Count!=60||
           f.Motion.Var10!=f.Global.IntBank[10]||f.Motion.Var30!=f.Global.IntBank[30]||
           f.Motion.Var30!=(handoff?.FirstControlGameTime??(n==0?0:f.Origin))||
           f.Global.IntBank[12]!=0||!SourceFloat32.Finite(f.Motion.PositionX)||!SourceFloat32.Finite(f.PeerX))
            throw new ArgumentException("Unproved owned frame.");
        if(f.Normal is {} normal)
        {
            bool active=f.Motion.State==200;
            if(normal.Product!=SourceRugalNormalAttack.Digest||normal.Completed<0||normal.Completed>n/21||
               active&&(f.Motion.Animation!=200||f.Motion.Time is <1 or >20||f.Motion.AirTime!=f.Motion.Time)||
               (normal.ActiveHit!=null)!=(active&&f.Motion.Time>=7)||
               normal.ActiveHit is {} h&&(h.Damage is <74 or >81||h.SoundGroup!=5||h.SoundSample is not(0 or 10)||
                   h.HitPower!=59||h.GuardPower!=59||h.GivePower!=15||h.GiveGuardPower!=15)||
               f.Global.ExtraDraws!=22L*normal.Completed+(active?f.Motion.Time+(f.Motion.Time>=7?1:0):0))
                throw new ArgumentException("Unproved normal clock or hit latch.");
        }
        else if(f.FarNormalSet==null&&f.Global.ExtraDraws!=0)throw new ArgumentException("Unexpected positive draws.");
        if(f.ContactProduct!=null&&(f.ContactProduct!=SourceRugalContactProgram.Digest||f.Normal==null||f.Global.Command.EnemyName!="Krizalid")||
           f.PendingContact is {} c&&f.Receiver is null&&(f.ContactProduct==null||c.Product!=f.ContactProduct||c.Frame!=n-1||c.AttackerSeat!=seat||
           c.AttackerX!=f.Motion.PositionX||c.ReceiverX!=f.PeerX||c.ReceiverFacing!=-f.Motion.Facing||f.Motion.State!=200||f.Motion.AirTime!=7||
           c.Hit!=f.Normal?.ActiveHit||c.Hit.Damage!=78*f.Global.IntBank[50]/100||
           c.Hit.SoundSample!=(f.Global.Random.Seed/(int.MaxValue/1000+1)%2==1?0:10)||
           c.InitialClock.Owner!=c.Product||c.InitialClock.Reaction.Contact.GroundType!=2||c.InitialClock.Reaction.Contact.AnimType!=0||
           c.InitialClock.Reaction.Contact.Facing!=c.ReceiverFacing||c.InitialClock.Reaction.Contact.SlideTime!=9||
           c.InitialClock.Reaction.Time!=0||c.InitialClock.Reaction.Control||c.InitialClock.Reaction.VelocityX!=0||c.InitialClock.ActiveTicks!=0||c.InitialClock.Reaction.State!=5000||c.InitialClock.Shake!=11||c.InitialClock.Hit!=10||
           c.AttackerFreeze!=10))
            throw new ArgumentException("Unproved pending contact.");
        if(f.ContinueContact&&f.ContactProduct==null||f.Receiver is {} rx&&(!f.ContinueContact||f.PendingContact!=rx.Contact||
           rx.Origin.PendingContact!=rx.Contact||!rx.Origin.ContinueContact||rx.Origin.Receiver!=null||
           rx.Elapsed is <1 or >22||rx.Contact.Frame+1+rx.Elapsed+Math.Max(0,(f.PeerIdle?.Time??1)-1)!=n||rx.PositionX!=f.PeerX||!rx.Paid||
           rx.Life!=(f.PriorReceiver?.Life??1200)-rx.Contact.Hit.Damage||rx.AttackerPower!=(f.PriorReceiver?.AttackerPower??0)+59||rx.ReceiverPower!=(f.PriorReceiver?.ReceiverPower??0)+15||
           rx.AttackerFreeze!=Math.Max(0,10-rx.Elapsed)||rx.Clock.ActiveTicks!=rx.Elapsed-(rx.Clock.Reaction.TerminalRequested?1:0)||
           rx.Clock.Reaction.TerminalRequested!=(rx.Elapsed==22)||rx.Clock.Reaction.State!=(rx.Elapsed<=11?5000:5001)||
           rx.Clock.Shake!=Math.Max(0,11-rx.Elapsed)||rx.Clock.Hit!=Math.Max(-1,10-Math.Max(0,rx.Clock.ActiveTicks-10))||
           rx.Origin.Global.Random.InitialSeed!=f.Global.Random.InitialSeed||
           (f.PeerIdle is null||f.PeerIdle.Value.Time<=1)&&
           (f.Motion!=(rx.Origin.Motion with{Time=7+Math.Max(0,rx.Elapsed-10),AirTime=7+Math.Max(0,rx.Elapsed-10)})||f.Normal?.ActiveHit!=rx.Contact.Hit)))
            throw new ArgumentException("Unproved recovery host cursor.");
        if(f.RepeatContact&&f.PeerIdleProduct==null||f.PriorReceiver is {} old&&(!f.RepeatContact||
           !old.Paid||!old.Clock.Reaction.TerminalRequested||old.Elapsed!=22||old.Origin.PriorReceiver!=null||!old.Origin.RepeatContact||
           old.Life!=1200-old.Contact.Hit.Damage||old.AttackerPower!=59||old.ReceiverPower!=15||
           old.Contact.AttackerSeat!=seat||old.Origin.Global.Random.InitialSeed!=f.Global.Random.InitialSeed||
           old.Contact.Frame+23>=n||f.Receiver!=null&&(f.Receiver.Origin.PriorReceiver?.Contact!=old.Contact||f.Receiver.Origin.PriorReceiver?.Life!=old.Life)))
            throw new ArgumentException("Unproved prior paid contact.");
        bool between=f.PriorReceiver!=null&&f.Receiver==null;
        if(between&&(f.PeerIdle==null||f.Motion.State!=200||f.Motion.Time is <1 or >7||f.Normal?.Completed!=f.PriorReceiver!.Origin.Normal!.Completed+1||
           f.PeerX!=f.PriorReceiver.PositionX||
           f.PriorReceiver.Contact.Frame+22+f.PeerIdle.Value.Time!=n))throw new ArgumentException("Unproved second attack cursor.");
        if(f.PeerIdleProduct!=null&&(f.PeerIdleProduct!=SourceRugalPeerIdleProgram.Digest||!f.ContinueContact)||
           f.PeerIdle is {} idle&&(f.PeerIdleProduct==null||!between&&f.Receiver?.Clock.Reaction.TerminalRequested!=true||
           idle.Time is <1 or >121||idle.Animation!=0||idle.AirTime!=(idle.Time-1)%SourceRugalPeerIdleProgram.IdleDuration+1||
           idle.AnimTime!=idle.AirTime-SourceRugalPeerIdleProgram.IdleDuration||idle.PositionX!=f.PeerX||idle.Facing!=-f.Motion.Facing||
           !between&&idle.Time==2&&(f.Motion.State!=200||f.Motion.Time!=20||f.Normal?.ActiveHit!=f.Receiver!.Contact.Hit)||
           !between&&idle.Time>=3&&(f.Motion.State is not(0 or 20)||f.Normal?.ActiveHit!=null||f.Normal?.Completed!=f.Receiver!.Origin.Normal!.Completed+1)))
            throw new ArgumentException("Unproved peer idle continuation.");
        float gap=Float(Gap(f));
        if(gap<80||gap>380||!float.IsFinite(gap)||MathF.Abs(Float(f.Motion.PositionX))>1000||MathF.Abs(Float(f.PeerX))>1000)
            throw new ArgumentException("Unproved contact-free geometry.");
    }
    private static void ValidateFarNormalFrame(SourceRugalOwnedFrame f,SourceRugalFarNormalTrack track)
    {
        if(track.Product!=SourceRugalNormalSetProgram.Digest||f.Global.Command.EnemyName!="Krizalid"||
           f.Global.Command.EnemyAuthor!="Nyankoro"||f.Normal!=null||f.ContactProduct!=null||f.ContinueContact||
           f.RepeatContact||f.PeerIdleProduct!=null||f.PendingContact!=null||f.Receiver!=null||f.PriorReceiver!=null||
           f.PeerIdle!=null||f.OpeningCursor!=null||f.OpeningHandoff!=null||f.OpeningSpecialPause!=null||
           f.CrouchProduct!=null||f.CrouchCursor!=null||f.LastDirection!=0||f.LastForward!=-1||f.LastBack!=-1||
           f.Motion.VelocityX!=0||f.Global.IntBank is not {Count:60}||track.LightPunch is <0 or >16||track.HeavyPunch is <0 or >16||
           track.LightKick is <0 or >16||track.HeavyKick is <0 or >16||track.Completed>16||
           !float.IsFinite(Float(track.AnchorX))||Float(track.AnchorX)!=MathF.Truncate(Float(track.AnchorX))||
           f.PreviousState is not(0 or 200 or 210 or 220 or 230))
            throw new ArgumentException("Unproved far normal session marker.");
        f.Global.Random.Validate();
        bool contact=track.FirstContactProduct!=null;
        if(contact&&track.FirstContactProduct!=SourceRugalFirstNormalContact.Product||
           !contact&&(track.Latch!=null||track.Pending!=null||track.Settlement)||track.Recovery&&!track.Settlement||
           track.IdleProduct!=null&&(!track.Recovery||track.IdleProduct!=SourceRugalPeerIdleProgram.Digest)||
           track.Idle!=null&&(track.IdleProduct==null||track.Receiver?.Clock.Reaction.TerminalRequested!=true)||
           track.IdleProduct!=null&&track.Receiver?.Clock.Reaction.TerminalRequested==true&&track.Idle==null||
           track.Receiver!=null&&(!track.Settlement||track.Pending==null)||
           track.Cursor==null&&(track.Latch!=null||track.Pending!=null)&&track.Idle==null)
            throw new ArgumentException("Unproved far contact authority.");
        if(f.PreviousState switch{200=>track.LightPunch==0,210=>track.HeavyPunch==0,220=>track.LightKick==0,230=>track.HeavyKick==0,_=>false})
            throw new ArgumentException("Unproved previous completed normal.");
        int used=track.LightPunch*21+track.HeavyPunch*53+track.LightKick*26+track.HeavyKick*47;
        long draws=track.LightPunch*22L+track.HeavyPunch+track.LightKick*27L+track.HeavyKick*2L;
        int delta=0;
        if(track.Cursor is {} c)
        {
            int duration=c.OriginalState switch{200=>20,210=>52,220=>25,230=>46,_=>0};
            var raw=c.OriginalState switch{200=>InputBits.LightPunch,210=>InputBits.HeavyPunch,220=>InputBits.LightKick,230=>InputBits.HeavyKick,_=>InputBits.None};
            if(c.Returned||c.Time<1||c.Time>duration||c.Raw!=raw||c.State!=c.OriginalState||!c.GeometryProven||
               c.State!=f.Motion.State||c.State!=f.Motion.Animation||c.Time!=f.Motion.Time||c.AirTime!=f.Motion.AirTime||
               c.Time!=c.AirTime||c.Facing!=f.Motion.Facing||c.Random!=f.Global.Random||c.Var50!=f.Global.IntBank[50]||
               f.PreviousState!=0)
                throw new ArgumentException("Unproved far normal active cursor.");
            draws+=c.OriginalState switch{200=>c.Time+(c.Time>=7?1:0),210=>c.Time>=18?1:0,220=>c.Time+(c.Time>=8?1:0),230=>(c.Time>=13?1:0)+(c.Time>=16?1:0),_=>0};
            delta=c.OriginalState==210?((c.Time>=13?8:0)+(c.Time>=15?8:0)+(c.Time>=17?8:0))*c.Facing:0;
            if(c.Position!=delta||(track.Receiver==null?Float(Gap(f)):(Float(track.Pending!.ReceiverX)-Float(f.Motion.PositionX))*c.Facing)!=c.BodyGap+33-delta*c.Facing)
                throw new ArgumentException("Unproved far normal geometry cursor.");
            if(contact)
            {
                int active=SourceRugalFirstNormalContact.LatestActivation(c.OriginalState,c.Time);
                if((active>=0)!=(track.Latch!=null)||
                   track.Latch is {} l&&(l.Before.Time!=active||l.Before.OriginalState!=c.OriginalState||l.Before.Raw!=c.Raw||
                     l.Before.BodyGap!=c.BodyGap||l.Before.Facing!=c.Facing||l.Scale is <95 or >105||l.Hit.Damage<=0))
                    throw new ArgumentException("Unproved scheduled HitDef checkpoint.");
                if(track.Pending is {} pending&&(pending.Latch!=track.Latch||pending.Frame!=f.Global.Command.Frame-1-(track.Receiver?.Elapsed??0)-Math.Max(0,(track.Idle?.Time??1)-1)||
                    pending.State!=c.State||pending.ContactTime!=c.Time-1-Math.Max(0,(track.Receiver?.Elapsed??0)-10)-Math.Max(0,(track.Idle?.Time??1)-1)||pending.AttackerX!=f.Motion.PositionX||
                    pending.ReceiverX!=(track.Receiver?.Origin.PeerX??f.PeerX)||pending.InitialClock.Reaction.State!=5000||pending.AttackerFreeze!=10))
                    throw new ArgumentException("Unproved pending far contact checkpoint.");
            }
            if(track.Receiver is {} receiver)
            {
                int idleTicks=Math.Max(0,(track.Idle?.Time??1)-1);
                int active=Math.Max(0,receiver.Elapsed-10)+idleTicks;
                int total=track.Pending!.InitialClock.Shake+track.Pending.InitialClock.Hit+1;
                bool terminal=receiver.Elapsed==total;
                int clockTicks=receiver.Elapsed-(terminal?1:0);
                int shake=Math.Max(0,track.Pending.InitialClock.Shake-clockTicks);
                int hit=Math.Max(-1,track.Pending.InitialClock.Hit-Math.Max(0,clockTicks-Math.Max(0,track.Pending.InitialClock.Shake-1)));
                bool light=c.OriginalState is 200 or 220;
                if(receiver.Origin.FarNormalSet is not {Settlement:true,Receiver:null,Pending:not null,Cursor:not null} origin||
                   origin.Recovery!=track.Recovery||origin.IdleProduct!=track.IdleProduct||origin.Pending!=track.Pending||origin.Latch!=track.Latch||origin.Cursor.OriginalState!=c.OriginalState||
                   origin.Cursor.Time+active!=c.Time||origin.Cursor.Position!=c.Position||origin.Cursor.BodyGap!=c.BodyGap||
                   origin.Cursor.Random.InitialSeed!=c.Random.InitialSeed||c.Random.Draws!=origin.Cursor.Random.Draws+3L*(receiver.Elapsed+idleTicks)+(light?active:0)||
                   receiver.Origin.Global.Command.Frame+receiver.Elapsed+idleTicks!=f.Global.Command.Frame||
                   receiver.Origin.Origin!=f.Origin||receiver.Origin.Palette!=f.Palette||
                   receiver.Origin.Global.ExtraDraws+(light?active:0)!=f.Global.ExtraDraws||
                   origin.AnchorX!=track.AnchorX||origin.LightPunch!=track.LightPunch||origin.HeavyPunch!=track.HeavyPunch||
                   origin.LightKick!=track.LightKick||origin.HeavyKick!=track.HeavyKick||
                   receiver.Origin.Global.Command.Seat!=f.Global.Command.Seat||receiver.PositionX!=f.PeerX||
                   (receiver.Origin.Motion with{Time=c.Time,AirTime=c.AirTime,Var10=f.Motion.Var10,Var30=f.Motion.Var30})!=f.Motion||
                   receiver.Elapsed<1||receiver.Elapsed>(track.Recovery?total:10)||receiver.Clock.ActiveTicks!=clockTicks||
                   receiver.Clock.Shake!=shake||receiver.Clock.Hit!=hit||
                   receiver.Clock.Reaction.State!=(receiver.Elapsed<=track.Pending.InitialClock.Shake?5000:5001)||
                   receiver.Clock.Reaction.TerminalRequested!=terminal||receiver.Clock.Owner!=track.Pending.InitialClock.Owner||
                   receiver.Life!=1200-track.Pending.Latch.Hit.Damage||receiver.AttackerPower!=track.Pending.Latch.Hit.HitPower||
                   receiver.ReceiverPower!=track.Pending.Latch.Hit.GivePower)
                    throw new ArgumentException("Unproved far receiver ledger.");
                ValidateFrame(receiver.Origin);
            }
            used+=c.Time;
        }
        else if(f.Motion.State!=0||f.Motion.Animation is not(0 or 1))
            throw new ArgumentException("Unproved far normal idle cursor.");
        else if(track.Idle!=null)ValidateCompletedFarReturn(f,track);
        if(track.Idle is {} peer&&(peer.Time is <1 or >121||peer.Animation!=0||peer.AirTime!=(peer.Time-1)%SourceRugalPeerIdleProgram.IdleDuration+1||
           peer.AnimTime!=peer.AirTime-SourceRugalPeerIdleProgram.IdleDuration||peer.PositionX!=f.PeerX||peer.Facing!=-f.Motion.Facing))
            throw new ArgumentException("Unproved far returned peer idle.");
        if(used>f.Global.Command.Frame||draws!=f.Global.ExtraDraws||
           Float(f.Motion.PositionX)!=Float(track.AnchorX)+24*track.HeavyPunch*f.Motion.Facing+delta||
           (Float(Gap(f))<(contact?80:210)||Float(Gap(f))>380))
            throw new ArgumentException("Unproved far normal cumulative ledger.");
    }
    private static void ValidateCompletedFarReturn(SourceRugalOwnedFrame f,SourceRugalFarNormalTrack track)
    {
        if(track.Receiver is not {} r||track.Pending is not {} p||track.Idle is not {} idle||
           r.Origin.FarNormalSet is not {Receiver:null,Pending:not null,Cursor:not null} origin||
           origin.Pending!=p||origin.Latch!=track.Latch||origin.IdleProduct!=track.IdleProduct||
           origin.Recovery!=track.Recovery||!r.Clock.Reaction.TerminalRequested||r.PositionX!=f.PeerX||
           r.Origin.Origin!=f.Origin||r.Origin.Palette!=f.Palette||r.Origin.Global.Command.Seat!=f.Global.Command.Seat||
           track.AnchorX!=origin.AnchorX||p.State!=f.PreviousState||
           track.LightPunch!=origin.LightPunch+(p.State==200?1:0)||track.HeavyPunch!=origin.HeavyPunch+(p.State==210?1:0)||
           track.LightKick!=origin.LightKick+(p.State==220?1:0)||track.HeavyKick!=origin.HeavyKick+(p.State==230?1:0)||
           r.Elapsed!=p.InitialClock.Shake+p.InitialClock.Hit+1||r.Clock.ActiveTicks!=r.Elapsed-1||r.Clock.Owner!=p.InitialClock.Owner||
           r.Clock.Shake!=0||r.Clock.Hit!=-1||r.Clock.Reaction.State!=5001||!r.Clock.Reaction.Control||
           r.Life!=1200-p.Latch.Hit.Damage||r.AttackerPower!=p.Latch.Hit.HitPower||r.ReceiverPower!=p.Latch.Hit.GivePower)
            throw new ArgumentException("Unproved completed far return ledger.");
        int duration=p.State switch{200=>20,210=>52,220=>25,230=>46,_=>throw new ArgumentException("Foreign return state.")};
        int finish=10+duration-p.ContactTime;
        int since=r.Elapsed+idle.Time-1;
        if(since<finish||r.Origin.Global.Command.Frame+since!=f.Global.Command.Frame||f.Motion.Time!=since-finish+1||
           f.Motion.AirTime!=f.Motion.Time||f.Motion.PositionX!=p.AttackerX)
            throw new ArgumentException("Unproved owner idle return clock.");
        ValidateFrame(r.Origin);
    }
    private SourceRugalOwnedStep StepFarNormalSession(SourceRugalOwnedFrame f,InputBits raw)
    {
        var program=_farNormalSet??throw new ArgumentException("Far normal product missing.");
        var track=f.FarNormalSet!;int n=f.Global.Command.Frame;
        if((track.FirstContactProduct!=null)!=(_farContact!=null)||track.Settlement!=_farSettlement||track.Recovery!=_farRecovery||(track.IdleProduct!=null)!=(_farIdlePeer!=null))throw new ArgumentException("Foreign far contact authority.");
        if(_farContact!=null)
        {
            if(track.Receiver==null&&_farContact.ProbeScheduled(f,track.Latch)!=track.Pending)throw new ArgumentException("Unproved pending far contact receipt.");
            if(track.Pending!=null)
            {
                if(!_farSettlement)throw new ArgumentException("Contact captured; payment continuation not yet linked.");
                return track.Idle!=null?StepFarReturned(f,raw):StepFarFrozen(f,raw);
            }
        }
        if(n>=600||raw is not(InputBits.None or InputBits.LightPunch or InputBits.HeavyPunch or InputBits.LightKick or InputBits.HeavyKick)||
           track.Cursor!=null&&raw!=InputBits.None||track.Cursor==null&&raw!=InputBits.None&&track.Completed>=16)
            throw new ArgumentException("Unproved far normal physical command.");
        uint gap=Gap(f);
        var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+n,f.Motion.Time,f.PreviousState,0,gap);
        if(track.Cursor==null&&raw==InputBits.None)
        {
            var result=_global.StepFarNormalIdle(f.Global,new(2,false,true,"S",f.Palette,0,0,[]),geo,_motion,f.Motion,_farContact!=null);
            var next=f with{Global=result.Global.After,Motion=result.Motion.After};
            ValidateFrame(next);return new(next,result.Global,result.Motion,[],gap);
        }
        bool entering=track.Cursor==null;
        if(entering&&raw==InputBits.HeavyPunch&&Float(gap)<(_farContact==null?234:104))
            throw new ArgumentException("Far heavy punch would cross proved quiet gap.");
        var cursor=track.Cursor??program.StartScheduled(raw,Float(gap)-33,f.Motion.Facing,f.Global.Random);
        string cmd=raw switch{InputBits.LightPunch=>"x",InputBits.HeavyPunch=>"y",InputBits.LightKick=>"a",InputBits.HeavyKick=>"b",_=>""};
        string[] commands=entering?[cmd,"hold"+cmd]:[];
        var input=new SourceCommandSliceInput(2,false,entering,"S",f.Palette,0,0,commands);
        var step=_farContact==null?_global.StepFarNormalSet(f.Global,input,geo,_motion,f.Motion,program,cursor,entering):
            _global.StepFarContactSet(f.Global,input,geo,_motion,f.Motion,program,cursor,entering);
        bool returned=step.Body.After.Returned;
        var latch=returned?null:step.Body.HitDefs.Count==1&&_farContact!=null?_farContact.Latch(cursor,step.Body):track.Latch;
        var updated=track with{Cursor=returned?null:step.Body.After,Latch=latch,
            LightPunch=track.LightPunch+(returned&&cursor.OriginalState==200?1:0),
            HeavyPunch=track.HeavyPunch+(returned&&cursor.OriginalState==210?1:0),
            LightKick=track.LightKick+(returned&&cursor.OriginalState==220?1:0),
            HeavyKick=track.HeavyKick+(returned&&cursor.OriginalState==230?1:0)};
        var after=f with{Global=step.Global.After,Motion=step.Motion.After,PreviousState=returned?cursor.OriginalState:0,FarNormalSet=updated};
        if(_farContact!=null)
        {
            var contact=_farContact.ProbeScheduled(after,latch);
            after=after with{FarNormalSet=updated with{Pending=contact}};
        }
        ValidateFrame(after);return new(after,step.Global,step.Motion,commands,gap);
    }
    private SourceRugalOwnedStep StepFarFrozen(SourceRugalOwnedFrame f,InputBits raw)
    {
        var track=f.FarNormalSet!;
        if(raw!=InputBits.None||track.Cursor==null||f.Global.Command.Frame>=600)
            throw new ArgumentException("Unproved frozen physical input.");
        var prior=track.Receiver??_farContact!.OpenScheduled(f);
        if(prior.Clock.Reaction.TerminalRequested||prior.AttackerFreeze<=0&&!_farRecovery)
            throw new ArgumentException("Post-freeze continuation is not linked.");
        if(prior.AttackerFreeze<=0)return StepFarActive(f,prior);
        var receiver=_farContact!.StepScheduledReceiver(prior);
        var seen=f.Global.Command.Seat==0?prior:receiver;
        var observed=new SourceRugalPostHitObservation(new SourceRugalObservedReceiver(seen.Clock,seen.Life,seen.ReceiverPower,seen.Elapsed>0,track.Pending!.Latch.Hit.Damage),
            prior.AttackerPower,prior.Elapsed<=1?0:prior.AttackerPower,1);
        uint gap=Gap(f);
        var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
        var result=_global.StepFarContactFrozen(f.Global,new(2,true,false,"S",f.Palette,0,0,[]),geo,_motion,f.Motion,_farNormalSet!,track.Cursor,observed);
        var cursor=track.Cursor with{Random=result.Global.After.Random,Var50=result.Global.After.IntBank[50]};
        var after=f with{Global=result.Global.After,Motion=result.Motion.After,FarNormalSet=track with{Cursor=cursor,Receiver=receiver}};
        ValidateFrame(after);
        return new(after,result.Global,result.Motion,[],gap);
    }
    private SourceRugalOwnedStep StepFarActive(SourceRugalOwnedFrame f,SourceRugalFarReceiverFrame prior)
    {
        var track=f.FarNormalSet!;
        int duration=_farNormalSet!.DurationFor(track.Cursor!.OriginalState);
        int total=track.Pending!.InitialClock.Shake+track.Pending.InitialClock.Hit+1;
        if(track.Latch!.Before.Time!=SourceRugalFirstNormalContact.LatestActivation(track.Cursor.OriginalState,duration)||
           prior.Origin.FarNormalSet!.Cursor!.Time+total-10>duration)
            throw new ArgumentException("Unproved later HitDef or early attacker return.");
        var receiver=_farContact!.StepScheduledReceiver(prior);
        var seen=f.Global.Command.Seat==0?prior:receiver;
        var observed=new SourceRugalPostHitObservation(new SourceRugalObservedReceiver(seen.Clock,seen.Life,seen.ReceiverPower,true,track.Pending!.Latch.Hit.Damage),
            prior.AttackerPower,prior.AttackerPower,1+prior.Elapsed-10);
        uint gap=Gap(f with{PeerX=seen.PositionX});
        var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
        var result=_global.StepFarContactActive(f.Global,new(2,false,false,"S",f.Palette,0,0,[]),geo,_motion,f.Motion,_farNormalSet!,track.Cursor!,observed);
        var idle=receiver.Clock.Reaction.TerminalRequested&&_farIdlePeer!=null?
            _farIdlePeer.Enter(receiver.Clock,receiver.PositionX,-f.Motion.Facing,_farContact.TerminalAnimTime(receiver)):(SourceRugalPeerIdleFrame?)null;
        var after=f with{Global=result.Global.After,Motion=result.Motion.After,PeerX=receiver.PositionX,FarNormalSet=track with{Cursor=result.Body.After,Receiver=receiver,Idle=idle}};
        ValidateFrame(after);
        return new(after,result.Global,result.Motion,[],gap);
    }
    private SourceRugalOwnedStep StepFarReturned(SourceRugalOwnedFrame f,InputBits raw)
    {
        var track=f.FarNormalSet!;var receiver=track.Receiver!;var peer=track.Idle!.Value;
        if(raw!=InputBits.None||_farIdlePeer==null||peer.Time>=121||f.Global.Command.Frame>=600)
            throw new ArgumentException("Unproved far return physical input.");
        _farContact!.ValidateScheduledReceiver(receiver);
        var nextPeer=_farIdlePeer.Step(peer);var seen=f.Global.Command.Seat==0?peer:nextPeer;
        bool attacking=track.Cursor!=null;
        var observed=new SourceRugalPostHitObservation(new SourceRugalObservedReceiver(receiver.Clock,receiver.Life,receiver.ReceiverPower,true,track.Pending!.Latch.Hit.Damage),
            receiver.AttackerPower,receiver.AttackerPower,attacking?1+receiver.Elapsed-10+peer.Time-1:0,false,seen);
        uint gap=Gap(f);
        var geo=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
        var input=new SourceCommandSliceInput(2,false,!attacking,"S",f.Palette,0,0,[]);
        if(!attacking)
        {
            var idle=_global.StepFarRecoveredIdle(f.Global,input,geo,_motion,f.Motion,observed);
            var next=f with{Global=idle.Global.After,Motion=idle.Motion.After,FarNormalSet=track with{Idle=nextPeer}};
            ValidateFrame(next);return new(next,idle.Global,idle.Motion,[],gap);
        }
        var active=_global.StepFarContactActive(f.Global,input,geo,_motion,f.Motion,_farNormalSet!,track.Cursor!,observed,permitReturn:true);
        bool returned=active.Body.After.Returned;int state=track.Cursor!.OriginalState;
        var updated=track with{Cursor=returned?null:active.Body.After,Idle=nextPeer,
            LightPunch=track.LightPunch+(returned&&state==200?1:0),HeavyPunch=track.HeavyPunch+(returned&&state==210?1:0),
            LightKick=track.LightKick+(returned&&state==220?1:0),HeavyKick=track.HeavyKick+(returned&&state==230?1:0)};
        var after=f with{Global=active.Global.After,Motion=active.Motion.After,PreviousState=returned?state:0,FarNormalSet=updated};
        ValidateFrame(after);return new(after,active.Global,active.Motion,[],gap);
    }
    public SourceRugalOwnedStep Step(SourceRugalOwnedFrame f,InputBits raw)
    {
        if(f.OpeningCursor!=null)throw new ArgumentException("Opening requires dedicated host step.");
        ValidateFrame(f);int n=f.Global.Command.Frame;
        if((f.WideNormalSet!=null)!=(_wideNormalSet!=null))throw new ArgumentException("Foreign wide normal host.");
        if(f.WideNormalSet!=null)return StepWide(f,raw);
        if((f.FarNormalSet!=null)!=(_farNormalSet!=null))throw new ArgumentException("Foreign far normal host.");
        if(f.FarNormalSet!=null)return StepFarNormalSession(f,raw);
        if(f.OpeningHandoff is {} h)
        {
            if(_opening==null)throw new ArgumentException("Opening product missing.");
            if(n==h.FirstControlFrame)
            {
                var expected=ReplayHandoff(f);
                if(JsonSerializer.Serialize(f)!=JsonSerializer.Serialize(expected))throw new ArgumentException("Unproved opening transfer snapshot.");
            }
        }
        if((f.CrouchProduct!=null)!=(_crouch!=null)||f.RepeatContact!=_repeatContact||f.ContinueContact!=_continueContact||(f.PeerIdleProduct!=null)!=(_peerIdle!=null))throw new ArgumentException("Foreign contact continuation mode.");
        if(f.CrouchCursor!=null||raw==InputBits.Down)
        {
            if(_crouch==null||f.PendingContact!=null||f.PriorReceiver!=null||f.Receiver!=null||f.PeerIdle!=null||
               f.Motion.State is not(0 or 10 or 11 or 12)||f.Motion.VelocityX!=0||f.LastDirection!=0||n>=600)
                throw new ArgumentException("Unproved stationary human crouch entry.");
            var before=f.CrouchCursor??_crouch.BeginFromStanding(f.Motion);
            var prep=_crouch.Prepare(before,raw);
            uint crouchGap=Gap(f);
            var geo=new SourceRugalQuietGeometry((int)Float(crouchGap),0,f.Origin+n,prep.Time,prep.PreviousState,0,crouchGap);
            var crouchResult=_global.StepCrouch(f.Global,new(2,false,true,prep.Posture,f.Palette,0,0,prep.Commands),geo,_crouch,before,raw);
            var body=crouchResult.Receipt.Body.After;
            var crouchNext=f with{Global=crouchResult.Global.After,Motion=body.Motion,PreviousState=body.PreviousState,CrouchCursor=body.Motion.State==0?null:body,
                Normal=f.Normal is {} normal?normal with{Held=false}:null};
            ValidateFrame(crouchNext);
            return new(crouchNext,crouchResult.Global,crouchResult.Motion,prep.Commands,crouchGap){Crouch=crouchResult.Receipt};
        }
        if(f.PendingContact!=null)
        {
            if(f.Receiver?.Clock.Reaction.TerminalRequested==true&&f.PeerIdle!=null&&_peerIdle!=null)
            {
                if(raw==InputBits.LightPunch&&_repeatContact&&f.PriorReceiver is null&&f.Motion.State==0)
                {
                    _contact!.ValidateReceiver(f.Receiver);
                    _contact.RequireSecondContact(f);
                    return StepSecondAttack(f with{PriorReceiver=f.Receiver,Receiver=null,PendingContact=null},raw,true);
                }
                return StepAfterReceiver(f,raw);
            }
            if(!_continueContact||raw!=InputBits.None)throw new ArgumentException("Contact acquired; unsupported continuation.");
            return StepContactRecovery(f);
        }
        if(f.PriorReceiver!=null&&f.Receiver==null)return StepSecondAttack(f,raw,false);
        if((f.ContactProduct!=null)!=(_contact!=null)||n>=600||(f.Normal is not null)!=(_normal is not null)||raw is not(InputBits.None or InputBits.Left or InputBits.Right)&&!(_normal!=null&&raw==InputBits.LightPunch))
            throw new ArgumentException("Unproved horizontal raw input.");
        bool attacking=f.Motion.State==200,press=raw==InputBits.LightPunch;
        bool xedge=press&&f.Normal?.Held!=true;
        if(attacking&&(raw is InputBits.Left or InputBits.Right||xedge)||xedge&&f.Motion.State!=0)
            throw new ArgumentException("Unproved attack input while busy.");
        int dir=raw is InputBits.None or InputBits.LightPunch?0:(raw==InputBits.Right?1:-1)*f.Motion.Facing;
        bool edge=dir!=0&&dir!=f.LastDirection;
        int last=dir==1?f.LastForward:f.LastBack;
        if(edge&&last>=0&&n-last<=(dir==1?_forward:_back)+1)
            throw new ArgumentException("Unlinked authored double-tap route.");
        string[] cmd=dir==0?[]:dir==1?(edge?["holdfwd","fwd"]:["holdfwd"]):(edge?["holdback","back"]:["holdback"]);
        if(press)cmd=xedge?["x","holdx"]:["holdx"];
        int state=attacking?200:dir==0?0:20;bool transfer=state!=f.Motion.State;
        var prepared=transfer?f.Motion with{State=state,Time=0}:f.Motion;
        int previous=transfer?f.Motion.State:f.PreviousState;
        uint gap=Gap(f);
        var geometry=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+n,prepared.Time,previous,0,gap);
        var result=_global.StepOwned(f.Global,new(2,false,!attacking,"S",f.Palette,0,0,cmd),geometry,_motion,prepared,dir,_normal,openingReturned:f.OpeningHandoff!=null,specialOpeningReturned:f.OpeningSpecialPause!=null,crouchReturned:f.CrouchProduct!=null);
        var next=f with{Global=result.Global.After,Motion=result.Motion.After,
            LastDirection=dir,LastForward=edge&&dir==1?n:f.LastForward,LastBack=edge&&dir==-1?n:f.LastBack,PreviousState=result.Global.Normal?.Returned==true?200:result.Global.Normal?.Entered==true?prepared.State:previous,
            Normal=f.Normal is {} track?track with{Held=press,Completed=track.Completed+(result.Global.Normal?.Returned==true?1:0),
                ActiveHit=result.Global.Normal?.Returned==true?null:result.Global.Normal?.Hit??track.ActiveHit}:null};
        if(_contact?.Probe(next) is {} contact)
        {
            _contact.Verify(next,contact);
            next=next with{PendingContact=contact};
        }
        ValidateFrame(next);
        return new(next,result.Global,result.Motion,Array.AsReadOnly(cmd),gap);
    }
    private SourceRugalOwnedStep StepContactRecovery(SourceRugalOwnedFrame f)
    {
        var prior=f.Receiver??_contact!.Open(f);
        if(prior.Clock.Reaction.TerminalRequested)throw new ArgumentException("Post-receiver idle continuation not linked.");
        var receiver=_contact!.StepReceiver(prior).After;
        // Native seat order: the receiver may run first. Power is paid at
        // actionRun's tail, hence this root reads its prior own power.
        var seen=f.Global.Command.Seat==0?prior:receiver;
        var observed=new SourceRugalPostHitObservation(seen,prior.AttackerPower,prior.Elapsed<=1?(f.PriorReceiver?.AttackerPower??0):prior.AttackerPower,1+Math.Max(0,prior.Elapsed-10));
        uint gap=Gap(f with{PeerX=seen.PositionX});
        var geometry=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
        var result=_global.StepOwned(f.Global,new(2,prior.AttackerFreeze>0,false,"S",f.Palette,0,0,[]),geometry,_motion,f.Motion,0,_normal,observed);
        var next=f with{Global=result.Global.After,Motion=result.Motion.After,PeerX=receiver.PositionX,Receiver=receiver,
            PeerIdle=receiver.Clock.Reaction.TerminalRequested&&_peerIdle!=null?_peerIdle.Enter(receiver,_contact.TerminalAnimTime(receiver)):null,
            Normal=f.Normal! with{Held=false}};
        ValidateFrame(next);
        return new(next,result.Global,result.Motion,Array.Empty<string>(),gap);
    }
    private SourceRugalOwnedStep StepAfterReceiver(SourceRugalOwnedFrame f,InputBits raw)
    {
        var peer=f.PeerIdle!.Value;var receiver=f.Receiver!;
        if(_repeatContact)_contact!.ValidateReceiver(receiver);
        bool attacking=f.Motion.State==200;
        if(peer.Time>=121||raw is not(InputBits.None or InputBits.Left or InputBits.Right)||attacking&&raw!=InputBits.None)
            throw new ArgumentException("Unproved post-return input or scope.");
        var nextPeer=_peerIdle!.Step(peer);
        var seen=f.Global.Command.Seat==0?peer:nextPeer;
        var observed=new SourceRugalPostHitObservation(receiver,receiver.AttackerPower,receiver.AttackerPower,attacking?1+Math.Max(0,receiver.Elapsed-10)+peer.Time-1:0,false,seen);
        int n=f.Global.Command.Frame;
        int dir=raw==InputBits.None?0:(raw==InputBits.Right?1:-1)*f.Motion.Facing;
        bool edge=dir!=0&&dir!=f.LastDirection;
        int last=dir==1?f.LastForward:f.LastBack;
        if(edge&&last>=0&&n-last<=(dir==1?_forward:_back)+1)throw new ArgumentException("Unlinked post-return double tap.");
        string[] commands=dir==0?[]:dir==1?(edge?["holdfwd","fwd"]:["holdfwd"]):(edge?["holdback","back"]:["holdback"]);
        int state=attacking?200:dir==0?0:20;
        bool transfer=state!=f.Motion.State;
        var prepared=transfer?f.Motion with{State=state,Time=0}:f.Motion;
        int prior=transfer?f.Motion.State:f.PreviousState;
        uint gap=Gap(f);
        var geometry=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+n,prepared.Time,prior,0,gap);
        var result=_global.StepOwned(f.Global,new(2,false,!attacking,"S",f.Palette,0,0,commands),geometry,_motion,prepared,dir,_normal,observed);
        bool returned=result.Global.Normal?.Returned==true;
        var next=f with{Global=result.Global.After,Motion=result.Motion.After,PeerIdle=nextPeer,LastDirection=dir,
            LastForward=edge&&dir==1?n:f.LastForward,LastBack=edge&&dir==-1?n:f.LastBack,PreviousState=returned?200:prior,
            Normal=f.Normal! with{Held=false,Completed=f.Normal.Completed+(returned?1:0),ActiveHit=returned?null:f.Normal.ActiveHit}};
        ValidateFrame(next);
        return new(next,result.Global,result.Motion,Array.AsReadOnly(commands),gap);
    }
    private SourceRugalOwnedStep StepSecondAttack(SourceRugalOwnedFrame f,InputBits raw,bool starting)
    {
        if(!_repeatContact||f.PriorReceiver is not {} previous||f.PeerIdle is not {} peer||
           (starting?raw!=InputBits.LightPunch:raw!=InputBits.None))
            throw new ArgumentException("Unproved second physical input.");
        _contact!.ValidateReceiver(previous);
        var nextPeer=_peerIdle!.Step(peer);var seen=f.Global.Command.Seat==0?peer:nextPeer;
        var observed=new SourceRugalPostHitObservation(previous,previous.AttackerPower,previous.AttackerPower,0,false,seen);
        string[] commands=starting?["x","holdx"]:[];
        uint gap=Gap(f);
        var geometry=new SourceRugalQuietGeometry((int)Float(gap),0,f.Origin+f.Global.Command.Frame,f.Motion.Time,f.PreviousState,0,gap);
        var result=_global.StepOwned(f.Global,new(2,false,starting,"S",f.Palette,0,0,commands),geometry,_motion,f.Motion,0,_normal,observed);
        var next=f with{Global=result.Global.After,Motion=result.Motion.After,PeerIdle=nextPeer,
            PreviousState=starting?f.Motion.State:f.PreviousState,Normal=f.Normal! with{Held=starting,ActiveHit=result.Global.Normal?.Hit??f.Normal.ActiveHit}};
        if(_contact!.Probe(next) is {} c){_contact.Verify(next,c);next=next with{PendingContact=c};}
        if(next.Motion.Time>=7&&next.PendingContact==null)throw new ArgumentException("Expected source contact not acquired.");
        ValidateFrame(next);
        return new(next,result.Global,result.Motion,Array.AsReadOnly(commands),gap);
    }
}
