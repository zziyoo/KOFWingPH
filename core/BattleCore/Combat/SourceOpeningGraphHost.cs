using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// The quiet native mirror fixture owns these physical values at creation,
// not from a per-tick oracle. Screenpack rendering/animation is not ported.
public sealed record SourceOpeningGraphRoot(int Seat,int Palette,int PreviousState,int Life,int Power,
    float[] AttackMul,float Defense,bool DefenseDelay,int[] Effects,int AfterImage,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningGroundMotion? Motion=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningNormalState? Normal=null);
public sealed record SourceOpeningPaymentAux(int SparkOwner,int SparkAnimation,int SparkTime,int PendingRed,int ReceiverRed,int Dizzy,int Guard,int AttackMaskTime,int AttackMaskFlag);
public sealed record SourceOpeningRecoveryAux(SourceOpeningGraphState Anchor,int? DustAge,int[] ReceiverMask);
public sealed record SourceOpeningContinuationAux(SourceOpeningGraphState FirstTerminal,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningGraphState? SecondAnchor=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningGraphState? SecondTerminal=null);
public sealed record SourceOpeningDoubleEpochAux(SourceOpeningGraphState FirstTerminal,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningGraphState? SecondAnchor=null);
public sealed record SourceOpeningGraphState(string Program,SourceOpeningInputSnapshot Session,
    SourceOpeningGraphRoot[] Roots,SourceRandomState Random,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? ControlFrame=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? ContactProgram=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningContactPending? Contact=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? PaymentProgram=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningPaymentAux? PaymentAux=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? FreezeProgram=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? ThawProgram=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? RecoveryProgram=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningRecoveryAux? RecoveryAux=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? ContinuationProgram=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningContinuationAux? ContinuationAux=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? GroundBodyProgram=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningDoubleEpochAux? DoubleEpoch=null);
public sealed record SourceOpeningGraphRootPass(int Seat,SourceOpeningNegativeThreeReceipt Negative3,
    SourceOpeningNegativeReceipt Negative2,SourceOpeningNegativeOneReceipt Negative1,
    SourceOpeningPositiveReceipt? Positive,SourceOpeningStandingReceipt? Standing,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningWalkReceipt? Walk=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningNormalReceipt? Normal=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningRecoveryReceipt? Recovery=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int[]? EffectsBefore=null);
public sealed record SourceOpeningGraphStep(SourceOpeningGraphState After,SourceOpeningPersistentFrameReceipt Clock,
    SourceOpeningGraphRootPass[] Roots,SourceOpeningBodyReceipt[] Bodies);

/// <summary>Opt-in actual Terry mirror opening host. No native trace or
/// per-frame world facts enter this class; the stationary first-round world
/// and screen advance gate are deliberately bounded to the proved fixture.
/// Active play, screenpack timing, unlinked helpers and renderer are fenced.</summary>
public sealed partial class SourceOpeningGraphHost
{
    public const string Fingerprint="q155-source-mirror-graph-v1";
    public const int ArenaEdge=600,StartOffset=40,ScreenHalfWidth=160;
    private const int BodyWidth=30;
    private readonly SourceOrderedDetectorProgram _detector;
    private readonly SourceOrderedOpeningBodyProgram _body;
    private readonly SourceOpeningPhysicalCommandClock _input;
    private readonly SourceOpeningRootNegativeProgram _negative2;
    private readonly SourceOpeningRootNegativeThreeProgram _negative3;
    private readonly SourceOpeningRootNegativeOneProgram _negative1;
    private readonly SourceOpeningRootPositiveProgram _positive;
    private readonly SourceOpeningAuthoredStandingProgram _standing;
    private readonly SourceOpeningWalkProgram? _walk;
    private readonly SourceOpeningNormalProgram? _normal;
    private readonly SourceOpeningContactProgram? _contact;
    private readonly bool _payment;
    private readonly bool _freeze;
    private readonly bool _thaw;
    private readonly SourceOpeningRecoveryProgram? _recovery;
    private readonly bool _continuation;
    public const string ContinuationFingerprint="q166-source-continuous-second-input-v1";
    public const string RecoveryFingerprint="q165-source-ground-recovery-v1:"+SourceOpeningRecoveryProgram.Fingerprint+":"+SourceOpeningRecoveryProgram.EffectFingerprint;
    public const string ThawFingerprint="q164-source-thaw-shake-end-v1";
    public const string FreezeFingerprint="q163-source-attacker-pause-v1";
    public const string PaymentFingerprint="q160-source-first-payable-update-v1:"+SourceOrderedOpeningBodyProgram.PaymentReserveFingerprint;
    private static void Need([DoesNotReturnIf(false)]bool valid,string why)=>SourceOrderedActorQueue.Require(valid,why);
    public SourceOpeningGraphHost(SourceOrderedDetectorProgram detector,SourceOrderedOpeningBodyProgram body,
        SourceOpeningPhysicalCommandClock input,SourceOpeningRootNegativeProgram negative2,
        SourceOpeningRootNegativeThreeProgram negative3,SourceOpeningRootNegativeOneProgram negative1,
        SourceOpeningRootPositiveProgram positive,SourceOpeningAuthoredStandingProgram standing,SourceOpeningWalkProgram? walk=null,SourceOpeningNormalProgram? normal=null,SourceOpeningContactProgram? contact=null,bool payment=false,bool freeze=false,bool thaw=false,SourceOpeningRecoveryProgram? recovery=null,bool continuation=false)
    {
        ArgumentNullException.ThrowIfNull(detector); ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(input); ArgumentNullException.ThrowIfNull(negative2);
        ArgumentNullException.ThrowIfNull(negative3); ArgumentNullException.ThrowIfNull(negative1);
        ArgumentNullException.ThrowIfNull(positive); ArgumentNullException.ThrowIfNull(standing);
        Need(body.Fingerprint==SourceOpeningRootPositiveProgram.OpeningFingerprint&&
            input.OpeningFingerprint==body.Fingerprint&&negative2.OpeningFingerprint==body.Fingerprint&&
            body.DetectorFingerprint==detector.Fingerprint,"Foreign linked opening programs.");
        _detector=detector;_body=body;_input=input;_negative2=negative2;_negative3=negative3;_negative1=negative1;_positive=positive;_standing=standing;_walk=walk;_normal=normal;_contact=contact;_payment=payment;_freeze=freeze;_thaw=thaw;_recovery=recovery;_continuation=continuation;Need(body.ContinuationLinked==continuation&&(!continuation||recovery!=null),"Foreign continuous source binding.");Need(body.RecoveryReserveLinked==(recovery!=null)&&(recovery==null||thaw&&recovery.EffectsLinked),"Foreign source ground recovery binding.");Need(thaw==body.ThawReserveLinked&&(!thaw||freeze),"Thaw requires the linked reserve continuation.");Need(freeze==body.FreezeReserveLinked&&(!freeze||payment),"Freeze requires the linked reserve continuation.");Need(!payment||contact!=null&&body.PaymentReserveLinked,"Payment requires pinned contact and reserve successor products.");
        Need(normal?.GroundBodyFingerprint==null||continuation&&recovery!=null&&payment,"Source body host requires the proved continuous contact lane.");
        Need((walk==null||body.WinObserver!=null)&&(normal==null||walk!=null)&&(contact==null||normal!=null),"Walk/normal requires the linked control graph.");
        Need((normal?.NearLightLinked==true)==(contact?.NearLightLinked==true)&&(!(normal?.NearLightLinked==true)||continuation),"Unproved near-light source body/geometry binding.");
        Need((normal?.KickLightLinked==true)==(contact?.KickLightLinked==true)&&(normal?.KickLightLinked==true)==(recovery?.LowLinked==true),"Unproved kick-light low receiver binding.");
        Need((normal?.FarKickLinked==true)==(contact?.FarKickLinked==true),"Unproved far kick source geometry binding.");
        Need((normal?.NearHeavyPunchFullLinked==true)==(contact?.NearHeavyPunchFullLinked==true),"Unproved second near heavy punch geometry binding.");
        Need((normal?.NearHeavyPunchFirstLinked==true)==(contact?.NearHeavyPunchFirstLinked==true),"Unproved near heavy punch geometry binding.");
        Need((normal?.FarHeavyKickLinked==true)==(contact?.FarHeavyKickLinked==true),"Unproved far heavy kick geometry binding.");
        Need((normal?.NearHeavyKickLinked==true)==(contact?.NearHeavyKickLinked==true),"Unproved near heavy kick geometry binding.");
        Need((normal?.HeavyLinked==true)==(contact?.HeavyLinked==true)&&(normal?.HeavyLinked==true)==(recovery?.HardLinked==true),"Unproved hard-normal geometry/receiver binding.");
    }
    private SourceOrderedOpeningInputSession Fresh(int seed)
    {
        var q=new SourceOrderedActorQueue(_detector,56,new Dictionary<int,int>{{0,56},{1,57}},new[]{0,1});
        var s=new SourceOrderedOpeningInputSession(_body,q,_input);
        s.EnablePersistentClock(_positive,_standing,5,2,seed,_walk,_normal,_payment?_contact:null,_recovery);return s;
    }
    private SourceOpeningGraphRoot Initial(int seat,int pal)=>new(seat,pal,0,1000,0,new[]{1f,1f,1f,1f},1,false,[],0,_walk==null?null:new(seat==0?-StartOffset:StartOffset,0),_normal==null?null:new(0,0,false,null,_normal.GroundBodyFingerprint==null?null:[]));
    public SourceOpeningGraphState Start(int seed,int palette0,int palette1)
    {
        Need(seed>0&&seed<int.MaxValue&&palette0 is 1 or 4 or 7 or 12&&palette1 is 1 or 4 or 7 or 12,
            "Unproved mirror seed or palette.");
        return new(Fingerprint,Fresh(seed).Capture(),[Initial(0,palette0),Initial(1,palette1)],SourceRandomState.Begin(seed),ContactProgram:_contact==null?null:SourceOpeningContactProgram.Fingerprint,PaymentProgram:_payment?PaymentFingerprint:null,FreezeProgram:_freeze?FreezeFingerprint:null,ThawProgram:_thaw?ThawFingerprint:null,RecoveryProgram:_recovery==null?null:RecoveryFingerprint,ContinuationProgram:_continuation?ContinuationFingerprint:null,GroundBodyProgram:_normal?.GroundBodyFingerprint);
    }
    // Independent wire-level checks, followed by exact private program validation in Step.
    public static void ValidateEnvelope(SourceOpeningGraphState g,int frame)
    {
        ArgumentNullException.ThrowIfNull(g);
        Need(g.Program==Fingerprint&&g.Session is {Persistent:{} p,Session:{Queue:{} q}}&&g.Roots is {Length:2},"Foreign source graph checkpoint.");
        var s=g.Session;var c=s.Persistent!;var queue=s.Session.Queue;
        bool walking=c.Walk==SourceOpeningWalkProgram.Fingerprint;
        bool normal=c.Normal==SourceOpeningNormalProgram.Fingerprint;
        bool contactLane=g.ContactProgram==SourceOpeningContactProgram.Fingerprint;var hit=g.Contact;bool payment=g.PaymentProgram==PaymentFingerprint;bool paid=hit?.Paid==true;
        bool freeze=g.FreezeProgram==FreezeFingerprint;
        bool thaw=g.ThawProgram==ThawFingerprint;bool recovery=g.RecoveryProgram==RecoveryFingerprint;
        Need(g.RecoveryProgram==null||recovery&&thaw,"Foreign recovery marker.");
        bool continuation=g.ContinuationProgram==ContinuationFingerprint;
        Need(g.ContinuationProgram==null||continuation&&recovery,"Foreign continuous source marker.");
        bool heavy=SourceOpeningNormalProgram.HeavyMarker(g.GroundBodyProgram);bool nearHeavyKick=SourceOpeningNormalProgram.NearHeavyKickMarker(g.GroundBodyProgram);bool farHeavyKick=SourceOpeningNormalProgram.FarHeavyKickMarker(g.GroundBodyProgram);bool nearHeavyPunchFirst=SourceOpeningNormalProgram.NearHeavyPunchMarker(g.GroundBodyProgram);bool farKick=SourceOpeningNormalProgram.FarKickMarker(g.GroundBodyProgram);bool kick=SourceOpeningNormalProgram.KickMarker(g.GroundBodyProgram);bool near=SourceOpeningNormalProgram.NearMarker(g.GroundBodyProgram);
        bool Light(int state)=>SourceOpeningNormalProgram.IsLightState(state,near,kick,farKick,heavy,nearHeavyKick,farHeavyKick,nearHeavyPunchFirst);
        if(g.DoubleEpoch!=null){ValidateDoubleEpoch(g,frame);return;}
        if(c.Roots is {Length:2}&&c.Roots.Any(r=>r?.State==215)){
            var punch=c.Roots.Single(r=>r?.State==215);
            Need(nearHeavyPunchFirst&&g.ContinuationAux==null&&punch.Air<=6&&punch.Time==punch.Air&&g.Roots is {Length:2}&&g.Roots.All(r=>r?.Motion!=null)&&g.Roots[1].Motion!.X-g.Roots[0].Motion!.X==41.984375f&&(punch.Air<4?hit==null:hit is {Geometry.AttackAnim:215}&&hit.AttackerSeat==punch.Seat),"Unproved near-heavy-punch first epoch cursor.");
        }
        bool bodyLinked=g.GroundBodyProgram==SourceGroundNormalBodyProgram.Fingerprint||near;
        Need(g.GroundBodyProgram==null||bodyLinked&&continuation&&c.Roots is {Length:2},"Foreign general body marker.");
        for(int i=0;i<2;i++){
            var root=g.Roots[i];var once=root?.Normal?.BodyOnce;
            if(bodyLinked){
                Need(root?.Normal!=null&&c.Roots[i]!=null&&once!=null,"Missing source normal persistence cursor.");
                bool spent=Light(c.Roots[i].State)&&hit?.Paid==true&&hit.AttackerSeat==i;
                Need(once.SequenceEqual(spent?new[]{SourceOpeningNormalProgram.PaidWriteSite(c.Roots[i].State)}:Array.Empty<int>()),"Unproved actual source persistence cursor.");
            }else Need(once==null,"Foreign general body persistence cursor.");
        }
        if(g.ContinuationAux is {} archive)Need(archive.FirstTerminal?.GroundBodyProgram==g.GroundBodyProgram&&(archive.SecondAnchor==null||archive.SecondAnchor.GroundBodyProgram==g.GroundBodyProgram)&&(archive.SecondTerminal==null||archive.SecondTerminal.GroundBodyProgram==g.GroundBodyProgram),"Foreign source body history.");
        if(g.RecoveryAux is {} rec)Need(rec.Anchor?.GroundBodyProgram==g.GroundBodyProgram,"Foreign source body recovery history.");
        if(g.ContinuationAux!=null){Need(g.Contact is not {Geometry.AttackAnim:215}&&continuation,"Foreign continuous history.");ValidateContinuation(g,frame);return;}

        Need(g.ThawProgram==null||thaw&&freeze,"Foreign source thaw marker.");
        int age=paid?frame-hit!.Tick-1:0;
        Need(hit is not {Geometry.AttackAnim:215}||nearHeavyPunchFirst&&age<=13&&g.ContinuationAux==null&&hit.ReceiverHitVelX==0,"Unproved near-heavy-punch first epoch ledger.");
        bool recovered=recovery&&age>13;
        Need((g.RecoveryAux!=null)==recovered,"Unproved recovery auxiliary boundary.");
        Need((g.FreezeProgram==null||freeze&&payment)&&(!paid||age>=1&&age<=(recovery?(farKick?SourceOpeningNormalProgram.TerminalAge(hit!):24):thaw?13:freeze?11:1)),"Unproved source pause age or marker.");
        Need((g.PaymentProgram==null||payment&&contactLane)&&(!paid||payment),"Foreign source payment lane.");
        if(payment&&hit!=null)Need(hit.AttackerSeat is 0 or 1&&hit.ReceiverSeat==1-hit.AttackerSeat&&hit.HitDef!=null&&hit.HitDef.Pause is {Length:2}&&hit.Geometry!=null&&float.IsFinite(hit.AttackMultiplier)&&hit.AttackMultiplier>0&&float.IsFinite(hit.FinalDefense)&&hit.FinalDefense>0,"Malformed payment contact ledger.");
        Need((g.PaymentAux!=null)==(payment&&hit!=null),"Foreign source payment auxiliary ledger.");
        if(g.PaymentAux is {} aux){
            Need(hit!=null&&hit.AttackerSeat is 0 or 1&&hit.ReceiverSeat==1-hit.AttackerSeat&&aux.SparkOwner==hit.AttackerId&&aux.SparkAnimation==SourceOpeningNormalProgram.SparkAnimation(hit.Geometry.AttackAnim)&&aux.SparkTime==(recovered&&age>SourceOpeningRecoveryProgram.SparkEndAge?-1:age)&&aux.PendingRed==(paid?0:PendingRed(hit))&&aux.ReceiverRed==(paid?1000-hit.PendingDamage:1000)&&aux.Dizzy==1000&&aux.Guard==1000&&aux.AttackMaskTime==(paid&&age<=11?1:0)&&aux.AttackMaskFlag==(paid&&age<=11?7:0),"Unproved source payment auxiliary values.");
        }
        if(paid){var reserve=g.Session.Session.Bodies.Where(b=>b.Source==9900&&!b.Retired).ToArray();Need(reserve.Length==2&&reserve.All(b=>b.AuthoredState==(b.Seat==hit!.AttackerSeat?9901:9902)&&b.Time==age&&b.Vars[10]==g.Roots[1-b.Seat].Life&&b.Vars[11]==g.Roots[b.Seat].Life),"Unproved source paid reserve transitions.");}
        Need(g.Session.Session.Bodies.All(b=>b.AuthoredState==null||paid&&b.Source==9900&&b.AuthoredState==(b.Seat==hit!.AttackerSeat?9901:9902)&&b.Time==age),"Foreign reserve successor checkpoint.");
        Need((g.ContactProgram==null||contactLane&&normal)&&(hit==null||contactLane),"Foreign contact graph program.");
        Need(c.Normal==null||normal&&walking,"Foreign normal graph program.");
        Need(g.Roots.All(r=>r!=null&&(normal?r.Normal!=null:r.Normal==null)),"Unproved normal graph roots.");
        Need(c.Walk==null||walking&&s.Session.WinObserver==SourceOpeningWinObserverProgram.Fingerprint,"Foreign walk graph program.");
        Need(frame>=0&&frame<=420&&frame==c.Tick&&frame==queue.Tick&&c.Intro is >=0 and <=5&&
            c.CtrlTime==2&&c.InitialIntro==5&&c.InitialSeed==g.Random.InitialSeed&&c.Seed==g.Random.Seed&&
            g.Random.InitialSeed>0&&g.Random.InitialSeed<int.MaxValue&&g.Random.Draws==6L*frame+Math.Min(frame,2)*2+(normal?g.Roots.Sum(r=>r.Normal!.Draws):0)-3L*Math.Min(age,11)+(recovered?1:0)&&
            queue.Program!=null&&queue.Limit==56&&queue.SourceSeats!=null&&queue.Roots!=null&&queue.Actors!=null&&queue.Order!=null&&queue.SourceSeats.SequenceEqual(new[]{0,1})&&queue.Roots.Count==2&&queue.Roots.GetValueOrDefault(0)==56&&queue.Roots.GetValueOrDefault(1)==57&&
            c.Roots is {Length:2}&&c.Roots.All(x=>x!=null)&&c.Roots.Select(x=>x.Seat).SequenceEqual(new[]{0,1})&&c.Roots.Select(x=>x.Id).SequenceEqual(new[]{56,57})&&c.Roots.All(r=>hit!=null&&r.Seat==hit.ReceiverSeat?(recovered?age>=SourceOpeningNormalProgram.ReceiverReturnAge(hit)?r.State==0&&r.Ctrl:r.State==5001&&!r.Ctrl:r.State==5000&&!r.Ctrl):(normal||!Light(r.State))&&r.Ctrl==(c.Intro==0&&(!normal||!Light(r.State)))&&(!r.Ctrl||r.State==0||walking&&r.State==20)),
            "Unproved quiet mirror checkpoint clock.");
        bool linked=s.Session.WinObserver==SourceOpeningWinObserverProgram.Fingerprint;
        Need((s.Session.WinObserver==null||linked)&&((c.Intro>0&&g.ControlFrame==null)||(linked&&c.Intro==0&&g.ControlFrame is int grant&&grant>0&&grant<=frame&&frame-grant<=(nearHeavyKick?57:heavy?50:near?48:recovery?35:normal?30:12))),"Unproved source graph control handoff.");
        var winActors=queue.Actors.Where(a=>a.Source==8100).ToArray();
        var winBodies=s.Session.Bodies?.Where(b=>b.Source==8100).ToArray()??[];
        Need(c.Intro>0?winActors.Length==0&&winBodies.Length==0:
            winActors.Length==2&&winBodies.Length==2&&winActors.Select(a=>a.Seat).Order().SequenceEqual(new[]{0,1})&&
            winActors.All(a=>a.Key0&&a.Parent==queue.Roots[a.Seat]&&winBodies.Any(b=>b.Id==a.Id&&b.Seat==a.Seat&&b.Time==frame-g.ControlFrame!.Value+1&&
                b.WinObserver?.LastBindRoot==a.Parent&&SourceOpeningWinObserverProgram.Valid(b))),
            "Unproved win observer lifetime or root bind.");
        g.Random.Validate();
        for(int i=0;i<2;i++){
            var r=g.Roots[i];
            Need(r!=null&&r.Seat==i&&r.Palette is 1 or 4 or 7 or 12&&r.Life==(paid&&hit!.ReceiverSeat==i?1000-hit.PendingDamage:1000)&&r.Power==(paid&&(age==1||g.Session.Session.Roots[i].Vars[9]!=1)?(hit!.AttackerSeat==i?hit.PendingAttackerPower:hit.PendingReceiverPower):0)&&
                (r.PreviousState is 0 or 5900 or 190 or 191 or 192 or 193||walking&&r.PreviousState==20||normal&&Light(r.PreviousState)||recovered&&r.PreviousState is 5000 or 5001)&&r.AttackMul is {Length:4}&&r.AttackMul.All(x=>float.IsFinite(x)&&x>=0)&&
                float.IsFinite(r.Defense)&&r.Defense>0&&r.Effects is not null&&r.Effects.All(x=>x==78412||recovered&&x==0&&i==hit!.ReceiverSeat&&g.RecoveryAux!.DustAge!=null)&&r.Effects.Distinct().Count()==r.Effects.Length&&r.Effects.Contains(0)==(recovered&&i==hit!.ReceiverSeat&&g.RecoveryAux!.DustAge!=null)&&
                r.AfterImage is 0 or 1,"Unproved quiet root physical/effect checkpoint.");
            Need(walking?r.Motion!=null&&float.IsFinite(r.Motion.X)&&Math.Abs(r.Motion.X)<=(recovered?120:80)&&float.IsFinite(r.Motion.Vx)&&Math.Abs(r.Motion.Vx)<=(recovered?(heavy&&hit!.Geometry.AttackAnim is 210 or 245 or 240?10.5f:6f):3.16796875f):r.Motion==null,"Unproved source ground motion checkpoint.");
            if(normal){var n=r.Normal!;var root=c.Roots[i];var a=queue.Actors.Single(x=>x.Id==root.Id);var peer=queue.Actors.Single(x=>x.Id==c.Roots[1-i].Id);
                Need(n.Entries is 0 or 1&&n.Draws==n.Entries&&(Light(root.State)?n.Entries==1&&root.Ctrl==false:n.HitDef==null)&&a.Move==(hit!=null&&root.Seat==hit.ReceiverSeat&&(!recovered||age<SourceOpeningNormalProgram.ReceiverReturnAge(hit!))?SourceOrderedActorQueue.Hurt:Light(root.State)&&root.Air<=SourceOpeningNormalProgram.AttackEnd(root.State)?SourceOrderedActorQueue.Attack:SourceOrderedActorQueue.Idle)&&n.GuardThreat==(peer.Move==SourceOrderedActorQueue.Attack),"Unproved normal state/guard clock.");
                if(frame==0)Need(n.Entries==0,"Unproved initial normal state.");}
            if(frame==0&&walking)Need(r.Motion!.X==(i==0?-StartOffset:StartOffset)&&r.Motion.Vx==0,"Invalid initial walk motion.");
            if(frame==0)Need(r.PreviousState==0&&r.AttackMul.All(x=>x==1)&&r.Defense==1&&!r.DefenseDelay&&r.Effects.Length==0&&r.AfterImage==0,"Invalid initial physical checkpoint.");
        }
        if(normal){
            Need(g.Roots.Sum(r=>r.Normal!.Entries)<=1,"Unproved multiple source normal entries.");
            if(c.Roots.Any(r=>Light(r.State))){float distance=g.Roots[1].Motion!.X-g.Roots[0].Motion!.X;
                Need(contactLane?distance>(near?35:46)&&(distance<(recovered?160:79)||farHeavyKick&&c.Roots.Any(r=>r.State==240)&&!recovered&&distance==80):distance>79&&distance<230,"Unproved checkpoint collision/whiff geometry.");}
            foreach(var root in c.Roots){var h=g.Roots[root.Seat].Normal!.HitDef;
                Need((h!=null)==(Light(root.State)&&root.Air>=SourceOpeningNormalProgram.Startup(root.State)+1),"Unproved checkpoint HitDef lifetime.");
                if(h!=null)Need(h.Attr==65&&h.HitFlag==23&&h.GuardFlag==3&&h.Damage>=0&&h.GetPower>=0&&h.GivePower>=0&&h.GuardDamage==0&&h.Pause is {Length:2}&&h.GuardPause is {Length:2}&&(h.GroundType==1||(kick&&root.State==235||farKick&&root.State==230)&&h.GroundType==2)&&h.Slide==(root.State is 210 or 215 or 245 or 240?17:9)&&h.HitTime==h.Slide&&h.GroundVel is {Length:3}&&h.GroundVel.All(float.IsFinite)&&h.AirVel is {Length:3}&&h.AirVel.All(float.IsFinite)&&h.Id==10,"Foreign checkpoint source HitDef.");
            }
        }
        if(hit!=null){
            if(!paid)SourceOpeningContactProgram.ValidateTerminal(hit,g,frame);
            else if(recovered)ValidateRecovery(g,age,frame);
            else{
                Need(hit.Tick==frame-age-1&&!hit.GetHitPending&&hit.ReceiverHitShake==hit.HitDef.Pause[1]-age&&hit.AttackerHitPause==Math.Max(0,hit.HitDef.Pause[0]-age)&&hit.MoveContact==1+Math.Max(0,age-11)&&hit.ReceiverHitTime==hit.HitDef.HitTime+1-(age==13?1:0)&&c.Roots[hit.AttackerSeat].Time==hit.Geometry.AttackAir+1+Math.Max(0,age-11)&&c.Roots[hit.AttackerSeat].Air==hit.Geometry.AttackAir+1+Math.Max(0,age-11)&&c.Roots[hit.ReceiverSeat].State==5000&&c.Roots[hit.ReceiverSeat].Anim==SourceOpeningNormalProgram.ReceiveAnim(hit)&&c.Roots[hit.ReceiverSeat].Time==age&&c.Roots[hit.ReceiverSeat].Air==1&&c.Roots[hit.ReceiverSeat].AnimTime==1-SourceOpeningNormalProgram.ReceiveFiniteDuration(hit),"Unproved committed source payment.");
                var oldRoots=g.Roots.Select(r=>r with{Life=1000,Power=0}).ToArray();
                var oldCursors=c.Roots.Select(r=>r.Seat==hit.ReceiverSeat?r with{Time=0,Anim=hit.Geometry.ReceiverAnim,Air=hit.Geometry.ReceiverAir+1}:r with{Time=hit.Geometry.AttackAir+1,Air=hit.Geometry.AttackAir+1,AnimTime=hit.Geometry.AttackAir+1-SourceOpeningNormalProgram.Length(hit.Geometry.AttackAnim)}).ToArray();
                var old=g with{Roots=oldRoots,Session=g.Session with{Persistent=c with{Roots=oldCursors}}};
                SourceOpeningContactProgram.ValidateTerminal(hit with{Paid=false,GetHitPending=true,ReceiverHitShake=hit.HitDef.Pause[1],AttackerHitPause=hit.HitDef.Pause[0],MoveContact=1,ReceiverHitTime=hit.HitDef.HitTime+1},old,hit.Tick+1);
            }
        }
    }
    private static void ValidateContinuation(SourceOpeningGraphState g,int frame)
    {
        bool heavy=SourceOpeningNormalProgram.HeavyMarker(g.GroundBodyProgram);bool nearHeavyKick=SourceOpeningNormalProgram.NearHeavyKickMarker(g.GroundBodyProgram);bool farHeavyKick=SourceOpeningNormalProgram.FarHeavyKickMarker(g.GroundBodyProgram);bool nearHeavyPunchFirst=SourceOpeningNormalProgram.NearHeavyPunchMarker(g.GroundBodyProgram);bool farKick=SourceOpeningNormalProgram.FarKickMarker(g.GroundBodyProgram);bool kick=SourceOpeningNormalProgram.KickMarker(g.GroundBodyProgram);bool near=SourceOpeningNormalProgram.NearMarker(g.GroundBodyProgram);bool Light(int s)=>SourceOpeningNormalProgram.IsLightState(s,near,kick,farKick,heavy,nearHeavyKick,farHeavyKick,nearHeavyPunchFirst);
        var history=g.ContinuationAux!;var first=history.FirstTerminal;
        Need(first!=null&&first.ContinuationAux==null&&first.ContinuationProgram==ContinuationFingerprint&&first.Contact is {Paid:true,Targets:{Length:0}}&&first.RecoveryAux!=null,"Unproved first completed source contact archive.");
        int start=first.Session.Persistent!.Tick;
        ValidateEnvelope(first,start);
        Need(first.Contact!.Tick+SourceOpeningNormalProgram.TerminalAge(first.Contact)+1==start&&frame>start&&frame<=420&&g.ControlFrame==first.ControlFrame&&g.Random.InitialSeed==first.Random.InitialSeed,"Unproved continuity interval.");
        var c=g.Session.Persistent!;var queue=g.Session.Session.Queue;var hit=g.Contact;
        Need(hit==null||hit.AttackerSeat is 0 or 1&&hit.ReceiverSeat==1-hit.AttackerSeat&&hit.HitDef!=null&&hit.HitDef.Pause is {Length:2}&&hit.Geometry!=null&&hit.Tick>=start&&float.IsFinite(hit.AttackMultiplier)&&hit.AttackMultiplier>0&&float.IsFinite(hit.FinalDefense)&&hit.FinalDefense>0,"Malformed continuous contact ledger.");
        bool paid=hit?.Paid==true;int age=paid?frame-hit!.Tick-1:0;
        bool recovered=paid&&age>13;
        var finished=history.SecondTerminal;
        if(finished!=null){
            Need(hit==null&&finished.ContinuationAux is {SecondTerminal:null,SecondAnchor:not null} fHistory&&finished.Contact is {Paid:true,Targets:{Length:0}}&&finished.RecoveryAux!=null&&JsonSerializer.Serialize(fHistory.FirstTerminal)==JsonSerializer.Serialize(first)&&JsonSerializer.Serialize(fHistory.SecondAnchor)==JsonSerializer.Serialize(history.SecondAnchor),"Unproved completed second contact archive.");
            Need(finished.Session.Persistent!.Tick==finished.Contact!.Tick+SourceOpeningNormalProgram.TerminalAge(finished.Contact)+1&&finished.Session.Persistent.Tick<frame&&finished.Random.InitialSeed==g.Random.InitialSeed,"Unproved second terminal identity.");
            ValidateEnvelope(finished,finished.Session.Persistent.Tick);
        }
        Need(c.Tick==frame&&queue.Tick==frame&&c.CtrlTime==2&&c.InitialIntro==5&&c.Intro==0&&c.Seed==g.Random.Seed&&c.InitialSeed==g.Random.InitialSeed&&c.Normal==SourceOpeningNormalProgram.Fingerprint&&c.Walk==SourceOpeningWalkProgram.Fingerprint&&g.ContactProgram==SourceOpeningContactProgram.Fingerprint&&g.PaymentProgram==PaymentFingerprint&&g.FreezeProgram==FreezeFingerprint&&g.ThawProgram==ThawFingerprint&&g.RecoveryProgram==RecoveryFingerprint,"Unproved continued source graph bindings.");
        Need(c.Roots is {Length:2}&&c.Roots.Select(r=>r.Seat).SequenceEqual(new[]{0,1})&&c.Roots.Select(r=>r.Id).SequenceEqual(new[]{56,57})&&queue.Roots.GetValueOrDefault(0)==56&&queue.Roots.GetValueOrDefault(1)==57&&queue.SourceSeats.SequenceEqual(new[]{0,1}),"Unproved continuous root identity.");
        Need(g.Roots.All(r=>r!=null&&r.Normal!=null)&&g.Roots.Sum(r=>r.Normal!.Entries) is >=1 and <=2&&g.Random.Draws==6L*frame+Math.Min(frame,2)*2+g.Roots.Sum(r=>r.Normal!.Draws)-33+1-3L*Math.Min(age,11)+(recovered?1:0)-(finished!=null?32:0),"Unproved cumulative source draw clock.");
        g.Random.Validate();
        var second=history.SecondAnchor;
        Need((second!=null)==(paid||finished!=null)&&(g.RecoveryAux!=null)==recovered&&(g.PaymentAux!=null)==(hit!=null)&&(!paid||age>=1&&age<=(farKick?SourceOpeningNormalProgram.TerminalAge(hit!):24)),"Unproved continuous settlement archives.");
        if(paid){
            Need(second!.ContinuationAux is {SecondAnchor:null} prior&&second.Contact is {Paid:false} secondHit&&secondHit.Tick==hit!.Tick&&secondHit.AttackerSeat==hit.AttackerSeat&&second.Random.InitialSeed==g.Random.InitialSeed&&JsonSerializer.Serialize(prior.FirstTerminal)==JsonSerializer.Serialize(first),"Unproved second immutable initial contact.");
            ValidateEnvelope(second,hit!.Tick+1);
            var archived=second.Contact!;
            bool ar=age>=SourceOpeningNormalProgram.ReturnAge(archived),rr=age>=SourceOpeningNormalProgram.ReceiverReturnAge(archived);
            int mc=ar?0:1+Math.Max(0,age-11);
            var expected=archived with{Paid=true,GetHitPending=false,ReceiverHitShake=Math.Max(0,archived.HitDef.Pause[1]-age),AttackerHitPause=Math.Max(0,archived.HitDef.Pause[0]-age),MoveContact=mc,ReceiverHitTime=age<=12?archived.HitDef.HitTime+1:Math.Max(-1,archived.HitDef.HitTime+13-age),HitCount=ar?0:1,HitDefTargets=ar?[]:archived.HitDefTargets,Targets=rr?[]:archived.Targets,TargetedBy=rr?[]:archived.TargetedBy};
            Need(JsonSerializer.Serialize(expected)==JsonSerializer.Serialize(hit),"Unproved evolved second contact ledger.");
        }
        bool firstDust=first.RecoveryAux!.DustAge is int dust&&dust+frame-start<=SourceOpeningRecoveryProgram.DustEndAge;
        for(int i=0;i<2;i++){
            var r=g.Roots[i];var origin=first.Roots[i];var root=c.Roots[i];var n=r.Normal!;
            var actor=queue.Actors.Single(a=>a.Id==root.Id);
            var peer=queue.Actors.Single(a=>a.Id==c.Roots[1-i].Id);
            bool dustAlive=firstDust&&i==first.Contact.ReceiverSeat||recovered&&i==hit!.ReceiverSeat&&g.RecoveryAux!.DustAge!=null||finished!=null&&finished.RecoveryAux!.DustAge is int finalDust&&i==finished.Contact!.ReceiverSeat&&finalDust+frame-finished.Session.Persistent!.Tick<=SourceOpeningRecoveryProgram.DustEndAge;
            int expectedLife=finished?.Roots[i].Life??(origin.Life-(paid&&i==hit!.ReceiverSeat?hit.PendingDamage:0));
            int expectedPower=paid?(g.Session.Session.Roots[i].Vars[9]==1?(age==1?(hit!.AttackerSeat==i?hit.PendingAttackerPower:hit.PendingReceiverPower):0):second!.Roots[i].Power+(hit!.AttackerSeat==i?hit.PendingAttackerPower:hit.PendingReceiverPower)):(finished?.Roots[i].Power??origin.Power);
            Need(r.Seat==i&&r.Palette==origin.Palette&&r.Life==expectedLife&&(r.Power==expectedPower||!paid&&r.Power==0)&&r.AttackMul is {Length:4}&&r.AttackMul.All(v=>float.IsFinite(v)&&v>=0)&&float.IsFinite(r.Defense)&&r.Defense>0&&r.AfterImage is 0 or 1&&r.Effects!=null&&r.Effects.All(e=>e==78412||e==0&&dustAlive)&&r.Effects.Distinct().Count()==r.Effects.Length&&r.Effects.Contains(0)==dustAlive,"Unproved continued root resources/effects.");
            Need(r.Motion!=null&&float.IsFinite(r.Motion.X)&&Math.Abs(r.Motion.X)<=120&&float.IsFinite(r.Motion.Vx)&&Math.Abs(r.Motion.Vx)<=(recovered?(heavy&&hit!.Geometry.AttackAnim is 210 or 245 or 240?10.5f:6f):3.16796875f)&&n.Entries>=origin.Normal!.Entries&&n.Entries<=2&&n.Draws==n.Entries&&n.GuardThreat==(peer.Move==SourceOrderedActorQueue.Attack),"Unproved continued motion or normal clock.");
            bool receiving=hit!=null&&hit.ReceiverSeat==i&&(!recovered||age<SourceOpeningNormalProgram.ReceiverReturnAge(hit!));
            Need(receiving?root.State==(recovered?5001:5000)&&!root.Ctrl&&actor.Move==SourceOrderedActorQueue.Hurt:(root.State is 0 or 20||Light(root.State))&&root.Ctrl==!Light(root.State)&&actor.Move==(Light(root.State)&&root.Air<=SourceOpeningNormalProgram.AttackEnd(root.State)?SourceOrderedActorQueue.Attack:SourceOrderedActorQueue.Idle),"Unproved continued actor state.");
            Need((n.HitDef!=null)==(Light(root.State)&&root.Air>=SourceOpeningNormalProgram.Startup(root.State)+1),"Unproved continued HitDef lifetime.");
            if(paid&&!recovered)Need(r.Motion==second!.Roots[i].Motion,"Unproved paused second contact position.");
        }
        Need(g.Roots[1].Motion!.X-g.Roots[0].Motion!.X>35&&g.Roots[1].Motion!.X-g.Roots[0].Motion!.X<230,"Unproved continued separation.");
        var reserves=g.Session.Session.Bodies.Where(b=>b.Source==9900&&!b.Retired).ToArray();
        var reserveContact=finished?.Contact??first.Contact;
        int firstAge=frame-reserveContact!.Tick-1;
        Need(reserves.Length==2&&reserves.All(b=>b.Time>=1&&b.Vars[10]==g.Roots[1-b.Seat].Life&&b.Vars[11]==g.Roots[b.Seat].Life&&
            (paid?b.AuthoredState==(b.Seat==hit!.AttackerSeat?9901:9902)&&b.Time==age:
             firstAge<=51?b.AuthoredState==(b.Seat==reserveContact.AttackerSeat?9901:9902)&&b.Time==firstAge:b.AuthoredState==null&&b.Time==firstAge-51)),"Unproved continuous reserve state.");
        var winBodies=g.Session.Session.Bodies.Where(b=>b.Source==8100).ToArray();
        Need(winBodies.Length==2&&winBodies.All(b=>b.Time==frame-g.ControlFrame!.Value+1&&SourceOpeningWinObserverProgram.Valid(b)&&b.WinObserver!.LastBindRoot==queue.Roots[b.Seat]),"Unproved continued win observer clock.");
        if(hit!=null){
            Need(g.Roots.Sum(r=>r.Normal!.Entries)==2&&hit.AttackerSeat!=first.Contact.AttackerSeat&&g.PaymentAux is {} aux&&aux.SparkOwner==hit.AttackerId&&aux.SparkAnimation==SourceOpeningNormalProgram.SparkAnimation(hit.Geometry.AttackAnim)&&aux.SparkTime==(recovered&&age>SourceOpeningRecoveryProgram.SparkEndAge?-1:age)&&aux.PendingRed==(paid?0:PendingRed(hit))&&aux.ReceiverRed==g.Roots[hit.ReceiverSeat].Life&&aux.Dizzy==1000&&aux.Guard==1000&&aux.AttackMaskTime==(paid&&age<=11?1:0)&&aux.AttackMaskFlag==(paid&&age<=11?7:0),"Unproved second staged payment history.");
            if(!paid)SourceOpeningContactProgram.ValidateTerminal(hit,g,frame);
            else if(recovered)ValidateRecovery(g,age,frame);
            else{
                var ac=c.Roots[hit.AttackerSeat];var rc=c.Roots[hit.ReceiverSeat];
                Need(ac.Time==hit.Geometry.AttackAir+1+Math.Max(0,age-11)&&ac.Air==ac.Time&&rc.State==5000&&rc.Anim==SourceOpeningNormalProgram.ReceiveAnim(hit)&&rc.Time==age&&rc.Air==1&&rc.AnimTime==1-SourceOpeningNormalProgram.ReceiveFiniteDuration(hit),"Unproved second paused root clocks.");
            }
        }
    }
    private static void ValidateRecovery(SourceOpeningGraphState g,int age,int frame)
    {
        var a=g.RecoveryAux!;var h=g.Contact!;Need(a.Anchor!=null&&a.Anchor.RecoveryAux==null&&a.Anchor.RecoveryProgram==RecoveryFingerprint&&a.Anchor.Contact is {Paid:true,ReceiverHitShake:0},"Unproved immutable prior contact anchor.");
        ValidateEnvelope(a.Anchor,frame-age+13);
        Need(a.Anchor.Random.InitialSeed==g.Random.InitialSeed&&a.Anchor.ControlFrame==g.ControlFrame&&a.Anchor.Roots.Select(r=>r.Palette).SequenceEqual(g.Roots.Select(r=>r.Palette)),"Foreign recovery anchor identity.");
        var original=a.Anchor.Contact!;
        int returnAge=SourceOpeningNormalProgram.ReturnAge(h);bool attackReturned=age>=returnAge,receiverReturned=age>=SourceOpeningNormalProgram.ReceiverReturnAge(h);
        int contact=attackReturned?0:age-10;
        var expected=original with{MoveContact=contact,ReceiverHitTime=Math.Max(-1,h.HitDef.HitTime+13-age),HitCount=attackReturned?0:original.HitCount,HitDefTargets=attackReturned?[]:original.HitDefTargets,Targets=receiverReturned?[]:original.Targets,TargetedBy=receiverReturned?[]:original.TargetedBy};
        Need(JsonSerializer.Serialize(h)==JsonSerializer.Serialize(expected),"Unproved evolved contact ledger.");
        var sourceRandom=new SourceRandomFrame(a.Anchor.Random);for(int i=0;i<6;i++)sourceRandom.NextRange(0,999);bool dust=sourceRandom.NextRange(0,999)<=350;
        Need(a.DustAge==(dust&&age-14<=SourceOpeningRecoveryProgram.DustEndAge?(int?)(age-14):null)&&a.ReceiverMask!=null&&a.ReceiverMask.SequenceEqual(age==SourceOpeningNormalProgram.ReceiverReturnAge(h)?new[]{1,7,1}:new[]{0,0,0}),"Unproved recovery effects or mask.");
        var rm=a.Anchor.Roots[h.ReceiverSeat].Motion!;float vx=original.ReceiverHitVelX*Facing(h.ReceiverSeat),x=rm.X;
        for(int t=0;t<=Math.Min(age-14,h.HitDef.Slide);t++){if(t>=h.HitDef.Slide)vx*=.6f;x+=vx*Facing(h.ReceiverSeat);vx*=.85f;if(Math.Abs(vx)<1)vx=0;}
        if(receiverReturned)vx=0;
        Need(g.Roots[h.ReceiverSeat].Motion==new SourceOpeningGroundMotion(x,vx)&&g.Roots[h.AttackerSeat].Motion==(h.Geometry.AttackAnim==240&&age>=26?a.Anchor.Roots[h.AttackerSeat].Motion! with{X=a.Anchor.Roots[h.AttackerSeat].Motion!.X+32*Facing(h.AttackerSeat)}:a.Anchor.Roots[h.AttackerSeat].Motion),"Unproved recovery motion from contact anchor.");
        var ac=g.Session.Persistent!.Roots[h.AttackerSeat];var rc=g.Session.Persistent.Roots[h.ReceiverSeat];
        Need(attackReturned?ac.State==0&&ac.Time==age-returnAge+1&&ac.Air==ac.Time:ac.State==h.Geometry.AttackAnim&&ac.Time==age-h.HitDef.Pause[0]+h.Geometry.AttackAir+1&&ac.Air==ac.Time,"Unproved attacker return clock.");
        Need(receiverReturned?rc.State==0&&rc.Time==age-SourceOpeningNormalProgram.ReceiverReturnAge(h)+1&&rc.Air==rc.Time:rc.State==5001&&rc.Time==age-13&&(rc.Time<=SourceOpeningNormalProgram.ReceiveFiniteDuration(h)?rc.Anim==SourceOpeningNormalProgram.ReceiveAnim(h)&&rc.Air==rc.Time:rc.Anim==SourceOpeningNormalProgram.ReceiveAnim(h)+5&&rc.Air==rc.Time-SourceOpeningNormalProgram.ReceiveFiniteDuration(h)),"Unproved receiver recovery clock.");
    }
    private static int PendingRed(SourceOpeningContactPending h)=>checked((int)Math.Round((int)(0.75f*h.HitDef.Damage)*(double)h.AttackMultiplier/h.FinalDefense,MidpointRounding.AwayFromZero));
    private static float StartX(int seat)=>seat==0?-StartOffset:StartOffset;
    private static int Facing(int seat)=>seat==0?1:-1;
    public SourceOpeningGraphStep Step(SourceOpeningGraphState before,FrameInput input)
    {
        ValidateEnvelope(before,input.Frame);
        var cursor=before.Session.Persistent!;
        // State 8100 is born and actively invoked on the grant tick in native.
        // Its source body is not linked; refusing before the tick preserves the
        // old host's fail-closed contract rather than silently treating it idle.
        Need(before.Session.Session.WinObserver==_body.WinObserver&&cursor.Walk==(_walk==null?null:SourceOpeningWalkProgram.Fingerprint)&&cursor.Normal==(_normal==null?null:SourceOpeningNormalProgram.Fingerprint)&&before.ContactProgram==(_contact==null?null:SourceOpeningContactProgram.Fingerprint),"Foreign linked win observer/walk graph.");
        Need(before.ContinuationProgram==(_continuation?ContinuationFingerprint:null),"Foreign continuous source marker.");
        Need(before.GroundBodyProgram==_normal?.GroundBodyFingerprint,"Foreign actual source body program.");
        Need(before.RecoveryProgram==(_recovery==null?null:RecoveryFingerprint),"Foreign source recovery marker.");
        Need(before.ThawProgram==(_thaw?ThawFingerprint:null),"Foreign source thaw marker.");
        Need(before.FreezeProgram==(_freeze?FreezeFingerprint:null),"Foreign source freeze marker.");
        Need(before.PaymentProgram==(_payment?PaymentFingerprint:null),"Foreign linked source payment marker.");
        bool fullPunch=_normal?.NearHeavyPunchFullLinked==true;
        var doubleEpoch=before.DoubleEpoch;
        bool secondReset=fullPunch&&doubleEpoch==null&&before.Contact is {Paid:true,Geometry.AttackAnim:215,ReceiverHitShake:0,HitCount:1};
        Need(fullPunch||!cursor.Roots.Any(r=>r.State==215&&r.Air>=6)&&!(before.Contact is {Paid:true,Geometry.AttackAnim:215,ReceiverHitShake:0}),"Near heavy punch second HitDef/MoveHitReset epoch is not yet linked.");
        Need(doubleEpoch==null||before.Contact is not {Paid:true,HitCount:0,Targets:{Length:0}},"Unlinked continuation after authored double epoch terminal.");
        if(doubleEpoch!=null&&before.Contact is {Paid:false})doubleEpoch=doubleEpoch with{SecondAnchor=before};
        bool tail=before.Contact is {Paid:true,Targets:{Length:0}}&&(_normal?.FarKickLinked==true&&before.Contact.HitCount==1&&before.Contact.Geometry.AttackAnim is 230 or 210 or 245 or 240||doubleEpoch!=null&&before.Contact.HitCount==2&&before.Contact.Geometry.AttackAnim==215);
        Need(tail||before.Contact==null||_continuation&&(before.ContinuationAux==null||before.ContinuationAux.SecondTerminal==null)&&before.Contact.Paid&&before.Contact.Targets.Length==0||_payment&&(!before.Contact.Paid||_freeze&&(before.Contact.AttackerHitPause>0||_thaw&&before.Contact.ReceiverHitShake>0||_recovery!=null&&before.Contact.Targets.Length==1)),"Unlinked next source hitpause/payment step after pending contact.");
        var history=before.ContinuationAux;
        bool archiveFirst=!tail&&_continuation&&history==null&&before.Contact is {Paid:true,Targets:{Length:0}};
        if(archiveFirst)history=new(before);
        bool archiveSecond=!tail&&_continuation&&!archiveFirst&&history is {SecondTerminal:null,SecondAnchor:not null}&&before.Contact is {Paid:true,Targets:{Length:0}};
        if(archiveSecond)history=history! with{SecondTerminal=before};
        bool continuing=history!=null;
        Need(tail||!continuing||archiveFirst||archiveSecond||before.Contact==null||!before.Contact.Paid||before.Contact.Targets.Length>0,"Unlinked next second source contact continuation.");
        var payment=archiveFirst||archiveSecond?null:before.Contact;
        if(continuing&&payment is {Paid:false})history=history! with{SecondAnchor=before};
        bool recovering=_recovery!=null&&payment is {Paid:true,ReceiverHitShake:0};
        var recoveryAux=archiveFirst||archiveSecond?null:before.RecoveryAux;SourceOpeningRecoveryReceipt? recoveryReceipt=null;
        if(recovering&&recoveryAux==null)recoveryAux=new(before,null,[0,0,0]);
        bool settling=payment is {Paid:false};
        bool Paying(int ss)=>payment!=null&&payment.AttackerSeat==ss;
        bool Paused(int ss)=>Paying(ss)&&payment!.AttackerHitPause>0;
        int Target(int ss)=>Paying(ss)?payment!.Targets.Length:0;
        bool Hit(int ss)=>payment!=null&&payment.ReceiverSeat==ss&&!tail&&recoveryReceipt?.Returned!=true;
        int Contact(int ss)=>Paying(ss)?payment!.MoveContact:0;
        bool HitOver(int ss)=>!Hit(ss)||recovering&&(recoveryReceipt?.HitTime??payment!.ReceiverHitTime)<0;
        bool ShakeOver(int ss)=>!Hit(ss)||payment!.ReceiverHitShake==0;
        if(_body.WinObserver==null)Need(cursor.Intro>1,"First-control grant requires the unlinked source 8100 body.");
        if(cursor.Intro<=1){
            if(_walk==null)Need(input.Player1==InputBits.None&&input.Player2==InputBits.None,"Only quiet post-control physical input is proved.");
            else if(_normal==null)Need((input.Player1 is InputBits.None or InputBits.Left or InputBits.Right)&&(input.Player2 is InputBits.None or InputBits.Left or InputBits.Right)&&(input.Player1==InputBits.None||input.Player2==InputBits.None),"Only one grounded walking input is proved.");
            else{
                bool Attack(InputBits b)=>b==InputBits.LightPunch||_normal?.KickLightLinked==true&&b==InputBits.LightKick||_normal?.HeavyLinked==true&&b==InputBits.HeavyPunch||_normal?.NearHeavyKickLinked==true&&b==InputBits.HeavyKick;
                bool Allowed(InputBits b)=>b is InputBits.None or InputBits.Left or InputBits.Right||Attack(b);
                Need(Allowed(input.Player1)&&Allowed(input.Player2)&&(input.Player1==InputBits.None||input.Player2==InputBits.None),"Only one grounded normal input is proved.");
                if(!continuing&&before.Roots.Any(x=>x.Normal!.Entries>0)||continuing&&before.Roots.Sum(x=>x.Normal!.Entries)>=2)Need(input.Player1==InputBits.None&&input.Player2==InputBits.None,"Only one actual whiff is proved.");
                if(Attack(input.Player1)||Attack(input.Player2)){int seat=Attack(input.Player1)?0:1;bool nearHeavyPunchInput=_normal.NearHeavyPunchFirstLinked&&(seat==0?input.Player1:input.Player2)==InputBits.HeavyPunch&&Math.Abs(before.Roots[0].Motion!.X-before.Roots[1].Motion!.X)<=BodyWidth+34;Need(!nearHeavyPunchInput||!continuing&&Math.Abs(before.Roots[0].Motion!.X-before.Roots[1].Motion!.X)==41.984375f,"Unproved near heavy punch first-contact range.");bool farHeavyInput=_normal.FarHeavyKickLinked&&(seat==0?input.Player1:input.Player2)==InputBits.HeavyKick&&Math.Abs(before.Roots[0].Motion!.X-before.Roots[1].Motion!.X)>BodyWidth+48;Need(!farHeavyInput||!continuing&&Math.Abs(before.Roots[0].Motion!.X-before.Roots[1].Motion!.X)==80,"Unproved far heavy kick entry distance.");Need(cursor.Roots[seat].State==0&&cursor.Roots[seat].Ctrl&&cursor.Roots[1-seat].State==0,"Unproved normal initial control.");if(_contact==null)_normal.RequireWhiff(Math.Abs(before.Roots[0].Motion!.X-before.Roots[1].Motion!.X));else if(continuing)_contact.RequireContinuationRange(Math.Abs(before.Roots[0].Motion!.X-before.Roots[1].Motion!.X));else _contact.RequireApproach(Math.Abs(before.Roots[0].Motion!.X-before.Roots[1].Motion!.X),_normal.FarHeavyKickLinked&&(seat==0?input.Player1:input.Player2)==InputBits.HeavyKick);}
            }
        }
        if(before.ControlFrame is int at)Need(input.Frame-at<(doubleEpoch!=null?66:continuing?106:_normal?.NearHeavyKickLinked==true?57:_normal?.HeavyLinked==true?50:_normal?.NearLightLinked==true?48:_recovery!=null?35:_normal!=null?30:12),"Unproved longer post-control route.");
        var session=Fresh(before.Random.InitialSeed);session.Restore(before.Session);
        var roots=before.Roots.Select(x=>x with {AttackMul=(float[])x.AttackMul.Clone(),Effects=(int[])x.Effects.Clone()}).ToArray();
        bool tailDustExpired=tail&&before.RecoveryAux!.DustAge==SourceOpeningRecoveryProgram.DustEndAge;
        if(tailDustExpired){
            int receiver=before.Contact!.ReceiverSeat;
            roots[receiver]=roots[receiver] with{Effects=roots[receiver].Effects.Where(e=>e!=0).ToArray()};
        }
        if(continuing){
            var retired=history!.SecondTerminal??history.FirstTerminal;
            if(retired.RecoveryAux!.DustAge is int dust&&dust+input.Frame-retired.Session.Persistent!.Tick>=SourceOpeningRecoveryProgram.DustEndAge){
                var receiver=retired.Contact!.ReceiverSeat;
                roots[receiver]=roots[receiver] with{Effects=roots[receiver].Effects.Where(x=>x!=0).ToArray()};
            }
        }

        float X(int seat)=>roots[seat].Motion?.X??StartX(seat);
        float Vx(int seat)=>roots[seat].Motion?.Vx??0;
        float BackF(int seat)=>ArenaEdge+X(seat)*Facing(seat);
        float FrontF(int seat)=>ArenaEdge-X(seat)*Facing(seat);
        int Back(int seat)=>(int)BackF(seat);int Front(int seat)=>(int)FrontF(seat);
        float Distance(int seat)=>(X(1-seat)-X(seat))*Facing(seat);
        SourceOpeningRoundActor RoundActor(SourceOpeningOwnedCursor c)=>new(c.Id,c.Seat,c.State,c.Time,c.Anim,c.Ctrl,true,true,false,X(c.Seat),0,Vx(c.Seat),0,Facing(c.Seat),StartX(c.Seat),0,Facing(c.Seat));
        var random=new SourceRandomFrame(before.Random);
        var passes=new List<SourceOpeningGraphRootPass>();var bodies=new List<SourceOpeningBodyReceipt>();
        var ownFacts=new SourceOpeningRoundFacts(cursor.Intro,cursor.CtrlTime,cursor.OwnedIntro,true,1,cursor.Roots.Select(RoundActor).ToArray());
        var nextRound=SourceOpeningRoundClock.Run(ownFacts);
        // Native roundState is 0 above ctrlTime+1, 1 while intro remains,
        // 2 when the host grants control. The latter is not admitted here.
        int phase=nextRound.Intro==0?2:nextRound.Intro>cursor.CtrlTime+1?0:1;
        var levels=new Dictionary<int,SourceOpeningPhysicalSample>{
            {0,new(input.Player1,1)},{1,new(input.Player2,-1)}};
        void Draws(IEnumerable<SourceOpeningRootDraw> draws)
        {
            foreach(var d in draws){
                Need(random.State.Seed==d.Before,"Shared RNG before source draw.");
                int value=random.NextRange(d.Lo,d.Hi);
                Need(random.State.Seed==d.After&&value==d.Value,"Shared RNG source draw differs from battle stream.");
            }
        }
        int EffectsTotal(SourceOrderedOpeningInputSession s,int seat)
        {
            int total=roots[seat].Effects.Length;
            foreach(var a in s.Queue.Actors.Where(a=>a.Seat==seat&&a.Slot>0&&!a.Marked&&_body.OwnsBody(a.Source)))
                total+=s.BodyState(a.Id).Effects.Length;
            if(Paying(seat)&&before.PaymentAux?.SparkOwner==roots[seat].Seat+56&&(!recovering||before.PaymentAux.SparkTime>=0&&before.PaymentAux.SparkTime<SourceOpeningRecoveryProgram.SparkEndAge))total++;
            if(doubleEpoch!=null&&before.Contact?.AttackerSeat==seat&&input.Frame-doubleEpoch.FirstTerminal.Contact!.Tick-1<SourceOpeningRecoveryProgram.SparkEndAge)total++;
            // Dust is an authored root Explod (ID zero), already counted in roots[seat].Effects.
            Need(total<64,"Unproved quiet effect capacity.");return total;
        }
        var receipt=session.ExecutePersistent(levels,new(ownFacts,false),(s,a)=>{
            int seat=a.Seat,other=1-seat;var c=s.OwnedAtAction(seat);var p=s.OwnedAtAction(other);
            var r=roots[seat];var pr=roots[other];int[]? effectsBefore=continuing||tailDustExpired?(int[])r.Effects.Clone():null;
            string Move(int ss)=>s.Queue.Root(ss).Move==SourceOrderedActorQueue.Attack?"A":s.Queue.Root(ss).Move==SourceOrderedActorQueue.Hurt?"H":"I";
            if(a.Slot==0){
                var previous=cursor.Roots.Single(q=>q.Seat==seat);
                if(_walk!=null&&c.State!=previous.State)r=r with{PreviousState=previous.State};
                var bank=s.RootBank(seat);var peerBank=s.RootBank(other);
                var e=s.OwnedElements(c);
                var n3=s.RunNegative3(a.Id,_negative3,new(bank,a.Id,seat,seat,c.State,r.PreviousState,c.Time,c.Anim,phase,true,Paused(seat),c.Ctrl,"S",Move(seat),0,random.State.Seed,1,Target(seat),Target(seat),r.Normal?.GuardThreat??false,Back(other),Front(other),"ikaruga",p.State,p.State,[0,0],[0,0],pr.Effects.Count(x=>x==78441)));
                var boundary=new SourceOpeningRootBoundary(seat,phase,r.Palette,0,true,Paused(seat),X(seat),0,Facing(seat),n3.Bank.Vars,n3.Bank.Floats,-ScreenHalfWidth);
                var peer=new SourceOpeningNegativePeer(p.State,p.Time,"S",Move(other),pr.Life,X(other),0,0,0.56f,BackF(other),FrontF(other),peerBank.Vars[37],peerBank.Vars[24],peerBank.Vars[43],peerBank.Floats[21],peerBank.Floats[35],pr.Effects,p.Ctrl,ShakeOver(other),Hit(other)?0.5f:0.35f,Hit(other)?payment!.ReceiverHitTime:-1,Hit(other)?payment!.ReceiverSlide:0,Hit(other)&&settling?payment!.PendingDamage:0,Hit(other)?payment!.ReceiverHitShake:0,"Terry Bogard","ikaruga",peerBank,Hit(other)?payment!.ReceiverHitVelX:0);
                var n2=s.RunNegative2(a.Id,_negative2,new(boundary,random.State.Seed,r.Power,r.Life,1000,c.State,c.Time,c.Anim,c.AnimTime,e,input.Frame,"S",Move(seat),c.Ctrl,
                    Vx(seat),0,Distance(seat)-BodyWidth,0,100,r.AttackMul,Contact(seat),Contact(seat),0,0,1,0,0,Target(seat),0,0,r.Effects,peer,EffectsTotal(s,seat),512,r.Defense,r.DefenseDelay,Hit(seat)?payment!.ReceiverAnimType:0,Hit(seat)&&settling?payment!.PendingDamage:0));
                Draws(n2.RngDraws);r=r with {Life=n2.Life,Power=n2.Power,AttackMul=n2.AttackMul,Effects=n2.Effects,Defense=n2.CustomDefense,DefenseDelay=n2.DefenseDelay,AfterImage=n2.Requests.Any(x=>x.Kind=="afterimage")?1:r.AfterImage};
                var n1=s.RunNegative1(a.Id,_negative1,new(n2.Bank,a.Id,seat,seat,c.State,r.PreviousState,c.Time,c.Anim,c.AnimTime,e,phase,0,true,Paused(seat),c.Ctrl,"S",Move(seat),random.State.Seed,true,
                    1,0,0,Target(seat),r.Normal?.GuardThreat??false,Facing(seat),0,Vx(seat),0,r.Power,3000,r.Life,1000,Contact(seat),Contact(seat),0,0,Distance(seat)-BodyWidth,0,Distance(seat),0,Back(seat),Back(seat),Front(seat),HitOver(seat),Hit(seat)?payment!.ReceiverHitTime:-1,r.Effects,
                    new(p.State,p.Time,"S",Move(other),pr.Life,0,peerBank.Vars[24],0,0,"ikaruga",pr.Effects)));
                SourceOpeningStandingFacts Stand(SourceOpeningBank b,int time,int anim,int air,int at,bool ctrl,int seed)=>new(b,a.Id,seat,seat,0,time,anim,air,at,ctrl,true,"S","I","S",0,seed,phase,X(seat),0,Vx(seat),0,Facing(seat),r.AfterImage,0);
                SourceOpeningPositiveReceipt? pos=null;SourceOpeningStandingReceipt? stand=null;SourceOpeningWalkReceipt? walk=null;SourceOpeningNormalReceipt? normal=null;
                if(_normal?.OwnsState(n1.State)==true){
                    var q=s.RunNormal(a.Id,r.Normal!,Move(other),Distance(seat),(b,u,seed)=>Stand(b,u.Time,u.Anim,u.Air,u.AnimTime,u.Ctrl,seed),_contact,Paused(seat),payment?.Paid==true,Contact(seat),Facing(seat));normal=q.Normal;stand=q.Standing;Draws(normal.Draws);r=r with{Normal=normal.State,PreviousState=normal.Returned?n1.State:!_normal.OwnsState(c.State)?c.State:r.PreviousState,Motion=_walk!.Integrate(r.Motion! with{X=r.Motion.X+normal.PositionDelta},0,Facing(seat))};
                }
                else if(Hit(seat)){
                    if(recovering){
                        var run=s.RunGroundRecovery(a.Id,payment!,r.Motion!,Facing(seat),recoveryAux!.DustAge,(b,u,seed)=>Stand(b,u.Time,u.Anim,u.Air,u.AnimTime,u.Ctrl,seed) with{Vx=0});
                        recoveryReceipt=run.Recovery;stand=run.Standing;Draws(recoveryReceipt.Draws);
                        r=r with{Motion=recoveryReceipt.Motion,PreviousState=recoveryReceipt.Returned?5001:5000,Defense=recoveryReceipt.DefenseReset?1:r.Defense,DefenseDelay=recoveryReceipt.DefenseReset||r.DefenseDelay,Effects=recoveryReceipt.DustAge==0?r.Effects.Append(0).ToArray():r.Effects};
                    }else s.RunReceiver(a.Id,payment!,Facing(seat),Facing(other));
                }
                else if(c.State==0)stand=s.RunStanding(a.Id,_standing,Stand(n1.Bank,n1.Time,n1.Anim,n1.Air,n1.AnimTime,n1.Ctrl,n1.Seed));
                else if(c.State==20&&_walk!=null){walk=s.RunWalk(a.Id,r.Motion!,Facing(seat),phase);r=r with {Motion=walk.After};}
                else{
                    var f=new SourceOpeningPositiveFacts(n1.Bank,n1.State,n1.Time,n1.Anim,n1.Air,n1.Seed,r.Life,1000,r.Power,phase,1,0,c.Ctrl,0,0,s.Queue.Count(seat,7600),r.Effects.Count(x=>x==78000),"Terry Bogard","ikaruga",peerBank.Vars[24],"",true,false);
                    var computed=s.RunPositiveGraph(a.Id,_positive,f,_standing,
                        after=>Stand(after.Bank,after.Time,after.Anim,after.Air,_positive.AnimTime(after.Anim,after.Air),after.Ctrl,after.Seed));
                    pos=computed.Positive;stand=computed.Standing;
                    Draws(pos.Draws);
                    r=r with {Life=pos.After.Life,PreviousState=pos.Transfers.Length==0?r.PreviousState:pos.Transfers.Length==1?c.State:pos.Transfers[^2].State};
                }
                if(stand!=null){Need(stand.Vx==0&&stand.Vy==0,"Unproved root standing motion.");r=r with {AfterImage=stand.AfterImageTime,Motion=_walk==null?null:_walk.Integrate(r.Motion!,stand.Vx,Facing(seat))};}
                // Native actionRun settles its own root before subsequent actors.
                if(Paying(seat)&&settling){Need(continuing||r.Power==0,"Unproved attacker power before native settlement.");r=r with {Power=continuing?Math.Min(3000,r.Power+payment!.PendingAttackerPower):payment!.PendingAttackerPower};}
                if(Hit(seat)&&settling){Need(doubleEpoch!=null?r.Life==doubleEpoch.FirstTerminal.Roots[seat].Life&&r.Power==0:continuing?r.Life==history!.SecondAnchor!.Roots[seat].Life:r.Life==1000&&r.Power==0,"Unproved receiver before native settlement.");r=r with{Life=r.Life-payment!.PendingDamage,Power=continuing?Math.Min(3000,r.Power+payment.PendingReceiverPower):payment.PendingReceiverPower};}
                roots[seat]=r;Need(_walk==null||Distance(seat)>35&&Math.Abs(X(seat))<=(recovering||continuing?120:80),"Unproved quiet walk separation or screen.");passes.Add(new(seat,n3,n2,n1,pos,stand,walk,normal,seat==payment?.ReceiverSeat?recoveryReceipt:null,effectsBefore));
            }else{
                if(a.Key0){
                    s.NamedForCurrent(a.Id);
                    s.Queue.Negative(a.Id);
                }
                if(a.Source==30000)s.DetectorBody(a.Id,phase);
                else{
                    Need(_body.OwnsBody(a.Source),"Unlinked source helper body.");
                    bodies.Add(s.RunBody(a.Id,new(phase,r.Palette,c.State,"S",Move(seat),true,HitOver(seat),r.Life,1000,X(seat),p.State,p.Time,Move(other),pr.Life,X(other),[],r.Power,null,"Terry Bogard","ikaruga",_walk!=null,_normal!=null,_payment,_recovery!=null,_normal?.NearLightLinked==true,_normal?.KickLightLinked==true,_normal?.FarKickLinked==true,_normal?.HeavyLinked==true,_normal?.NearHeavyKickLinked==true,_normal?.FarHeavyKickLinked==true,_normal?.NearHeavyPunchFirstLinked==true)));
                }
            }
        });
        if(_walk!=null)session.FinishWalkBindings(new Dictionary<int,float>{{0,X(0)},{1,X(1)}});
        if(_normal!=null){for(int ss=0;ss<2;ss++){bool guard=session.Queue.Root(1-ss).Move==SourceOrderedActorQueue.Attack;if(guard){if(_contact==null)_normal.RequireWhiff(Distance(ss));else if(continuing)_contact.RequireContinuationRange(Distance(ss));else if(!recovering)_contact.RequireApproach(Distance(ss),receipt.AfterAction.Single(c=>c.Seat==1-ss).State==240);}roots[ss]=roots[ss] with{Normal=roots[ss].Normal! with{GuardThreat=guard}};}}
        var snapshot=session.Capture();Need(snapshot.Persistent!.Seed==random.State.Seed,"Opening graph and shared battle RNG disagree.");
        // Actual non-contact action/update has finished. Native Collision samples
        // the committed pre-animation frame, then tick commits the receiver's
        // state transfer after AIR advances; settlement stays scheduled for the
        // following native update. Keep the action and AIR receipt untouched.
        var aux=archiveFirst||archiveSecond?null:before.PaymentAux;
        SourceOpeningContactPending? pending;
        if(secondReset){
            var nr=passes.Single(p=>p.Seat==payment!.AttackerSeat).Normal;
            Need(nr!=null&&nr.Fired.Contains(4)&&nr.Fired.Contains(6)&&nr.HitDefs.Length==1&&nr.State.BodyOnce!.SequenceEqual(new[]{10})&&recoveryReceipt!=null&&recoveryReceipt.Body.State==5001,"Unproved ordered MoveHitReset/receiver transition.");
            pending=_contact!.Detect(input.Frame,receipt.AfterAction,roots,snapshot.Session.Queue,false,payment);
            Need(pending!=null&&pending.HitCount==2,"Second source-owned collision did not overlap.");
            doubleEpoch=new(before);
        }else pending=payment==null?_contact?.Detect(input.Frame,receipt.AfterAction,roots,snapshot.Session.Queue,continuing):null;
        if(pending!=null){
            var cs=snapshot.Persistent.Roots.Select(c=>c.Seat==pending.ReceiverSeat?c with{State=pending.ReceiverState,Time=0,Ctrl=false}:c).ToArray();
            var actors=snapshot.Session.Queue.Actors.Select(a=>a.Id==pending.ReceiverId?a with{Move=SourceOrderedActorQueue.Hurt}:a).ToArray();
            snapshot=snapshot with{Persistent=snapshot.Persistent with{Roots=cs},Session=snapshot.Session with{Queue=snapshot.Session.Queue with{Actors=actors}}};
            roots[pending.ReceiverSeat]=roots[pending.ReceiverSeat] with{PreviousState=secondReset?5001:0};
            if(secondReset)recoveryAux=null;
            if(_payment)aux=new(pending.AttackerId,_normal!.ContactSpark(snapshot.Session.Roots[pending.AttackerSeat].Vars[40],pending.Geometry.AttackAnim),0,PendingRed(pending),roots[pending.ReceiverSeat].Life,1000,1000,0,0);
        }
        if(settling){
            Need(payment!.GetHitPending&&!payment.Paid&&roots[payment.AttackerSeat].Power==(continuing?(snapshot.Session.Roots[payment.AttackerSeat].Vars[9]==1?0:history!.SecondAnchor!.Roots[payment.AttackerSeat].Power):0)+payment.PendingAttackerPower&&roots[payment.ReceiverSeat].Power==(continuing?(snapshot.Session.Roots[payment.ReceiverSeat].Vars[9]==1?0:history!.SecondAnchor!.Roots[payment.ReceiverSeat].Power):0)+payment.PendingReceiverPower&&roots[payment.ReceiverSeat].Life==(doubleEpoch!=null?doubleEpoch.FirstTerminal.Roots[payment.ReceiverSeat].Life:continuing?history!.SecondAnchor!.Roots[payment.ReceiverSeat].Life:1000)-payment.PendingDamage,"Unproved staged native payout.");
            // Each root already settled in actionRun. Tick commits pause and the pending ledger.
            var attackerPass=passes.Single(p=>p.Seat==payment.AttackerSeat);
            var atk=attackerPass.Negative2;
            if(_freeze)Need(attackerPass.Normal!.Fired.Contains(doubleEpoch!=null?11:SourceOpeningNormalProgram.PaidWriteSite(payment.Geometry.AttackAnim)),"Unproved initial once-only normal write.");
            Need(aux!=null&&atk.Requests.Any(x=>x.Kind=="nothitby"&&x.Site==122&&x.Value==1&&x.Arguments!.SequenceEqual(new[]{7f})),"Unproved logical mask request.");
            // Native fixture has redlifebar disabled; LifeSet aligns red life, while the staged red request clears.
            aux=aux with{SparkTime=1,PendingRed=0,ReceiverRed=roots[payment.ReceiverSeat].Life,AttackMaskTime=1,AttackMaskFlag=7};
            pending=payment with{Paid=true,GetHitPending=false,ReceiverHitShake=payment.ReceiverHitShake-1,AttackerHitPause=payment.AttackerHitPause-1};
        }
        if(payment is {Paid:true}&&!recovering){
            Need(_freeze&&(payment.AttackerHitPause>0||_thaw)&&payment.ReceiverHitShake>0&&roots.All(r=>r.Power==(snapshot.Session.Roots[r.Seat].Vars[9]==1?0:(continuing?history!.SecondAnchor!.Roots[r.Seat].Power:0)+(r.Seat==payment.AttackerSeat?payment.PendingAttackerPower:payment.PendingReceiverPower)))&&roots[payment.ReceiverSeat].Life==(doubleEpoch!=null?doubleEpoch.FirstTerminal.Roots[payment.ReceiverSeat].Life:continuing?history!.SecondAnchor!.Roots[payment.ReceiverSeat].Life:1000)-payment.PendingDamage,"Unproved paused settlement continuation.");
            var attackerPass=passes.Single(p=>p.Seat==payment.AttackerSeat);
            var atk=attackerPass.Negative2;
            Need(!attackerPass.Normal!.Fired.Contains(doubleEpoch!=null?11:SourceOpeningNormalProgram.PaidWriteSite(payment.Geometry.AttackAnim)),"Repeated once-only normal write.");
            bool paused=payment.AttackerHitPause>0;
            Need(aux!=null&&paused==atk.Requests.Any(x=>x.Kind=="nothitby"&&x.Site==122&&x.Value==1&&x.Arguments!.SequenceEqual(new[]{7f})),"Unproved repeated logical mask request.");
            aux=aux with{SparkTime=aux.SparkTime+1,AttackMaskTime=paused?1:0,AttackMaskFlag=paused?7:0};
            pending=payment with{ReceiverHitShake=payment.ReceiverHitShake-1,AttackerHitPause=Math.Max(0,payment.AttackerHitPause-1),MoveContact=payment.MoveContact+(paused?0:1),ReceiverHitTime=payment.ReceiverHitTime-(payment.ReceiverHitShake==1?1:0)};
        }
        if(tail){
            Need(payment!=null&&recoveryAux!=null&&aux!=null&&snapshot.Persistent!.Roots[payment.ReceiverSeat].State==0&&snapshot.Persistent.Roots[payment.ReceiverSeat].Ctrl,"Unproved asymmetric far-kick terminal.");
            bool attackerReturned=snapshot.Persistent!.Roots[payment.AttackerSeat].State==0;
            pending=payment with{MoveContact=attackerReturned?0:payment.MoveContact+1,HitCount=attackerReturned?0:payment.HitCount,HitDefTargets=attackerReturned?[]:payment.HitDefTargets};
            recoveryAux=recoveryAux with{DustAge=recoveryAux.DustAge is int dust&&dust<SourceOpeningRecoveryProgram.DustEndAge?dust+1:null,ReceiverMask=[0,0,0]};
        }
        else if(recovering&&!secondReset){
            Need(payment!=null&&recoveryReceipt!=null&&recoveryAux!=null&&aux!=null,"Unproved owned ground recovery result.");
            var ac=snapshot.Persistent!.Roots[payment.AttackerSeat];bool returned=ac.State==0;
            pending=payment with{MoveContact=returned?0:payment.MoveContact+1,ReceiverHitTime=recoveryReceipt.HitTime,HitCount=returned?0:payment.HitCount,HitDefTargets=returned?[]:payment.HitDefTargets,Targets=recoveryReceipt.Returned?[]:payment.Targets,TargetedBy=recoveryReceipt.Returned?[]:payment.TargetedBy};
            aux=aux with{SparkTime=aux.SparkTime<0||aux.SparkTime>=SourceOpeningRecoveryProgram.SparkEndAge?-1:aux.SparkTime+1};
            recoveryAux=recoveryAux with{DustAge=recoveryReceipt.DustAge,ReceiverMask=recoveryReceipt.Mask};
        }
        var result=new SourceOpeningGraphState(Fingerprint,snapshot,roots,random.State,before.ControlFrame??(snapshot.Persistent!.Intro==0?input.Frame+1:null),before.ContactProgram,pending,before.PaymentProgram,aux,before.FreezeProgram,before.ThawProgram,before.RecoveryProgram,recoveryAux,before.ContinuationProgram,history,before.GroundBodyProgram,doubleEpoch);ValidateEnvelope(result,input.Frame+1);
        return new(result,receipt,passes.ToArray(),bodies.ToArray());
    }
}
