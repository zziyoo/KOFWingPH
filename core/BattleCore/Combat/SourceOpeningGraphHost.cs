using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// The quiet native mirror fixture owns these physical values at creation,
// not from a per-tick oracle. Screenpack rendering/animation is not ported.
public sealed record SourceOpeningGraphRoot(int Seat,int Palette,int PreviousState,int Life,int Power,
    float[] AttackMul,float Defense,bool DefenseDelay,int[] Effects,int AfterImage,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningGroundMotion? Motion=null);
public sealed record SourceOpeningGraphState(string Program,SourceOpeningInputSnapshot Session,
    SourceOpeningGraphRoot[] Roots,SourceRandomState Random,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? ControlFrame=null);
public sealed record SourceOpeningGraphRootPass(int Seat,SourceOpeningNegativeThreeReceipt Negative3,
    SourceOpeningNegativeReceipt Negative2,SourceOpeningNegativeOneReceipt Negative1,
    SourceOpeningPositiveReceipt? Positive,SourceOpeningStandingReceipt? Standing,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningWalkReceipt? Walk=null);
public sealed record SourceOpeningGraphStep(SourceOpeningGraphState After,SourceOpeningPersistentFrameReceipt Clock,
    SourceOpeningGraphRootPass[] Roots,SourceOpeningBodyReceipt[] Bodies);

/// <summary>Opt-in actual Terry mirror opening host. No native trace or
/// per-frame world facts enter this class; the stationary first-round world
/// and screen advance gate are deliberately bounded to the proved fixture.
/// Active play, screenpack timing, unlinked helpers and renderer are fenced.</summary>
public sealed class SourceOpeningGraphHost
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
    private static void Need([DoesNotReturnIf(false)]bool valid,string why)=>SourceOrderedActorQueue.Require(valid,why);
    public SourceOpeningGraphHost(SourceOrderedDetectorProgram detector,SourceOrderedOpeningBodyProgram body,
        SourceOpeningPhysicalCommandClock input,SourceOpeningRootNegativeProgram negative2,
        SourceOpeningRootNegativeThreeProgram negative3,SourceOpeningRootNegativeOneProgram negative1,
        SourceOpeningRootPositiveProgram positive,SourceOpeningAuthoredStandingProgram standing,SourceOpeningWalkProgram? walk=null)
    {
        ArgumentNullException.ThrowIfNull(detector); ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(input); ArgumentNullException.ThrowIfNull(negative2);
        ArgumentNullException.ThrowIfNull(negative3); ArgumentNullException.ThrowIfNull(negative1);
        ArgumentNullException.ThrowIfNull(positive); ArgumentNullException.ThrowIfNull(standing);
        Need(body.Fingerprint==SourceOpeningRootPositiveProgram.OpeningFingerprint&&
            input.OpeningFingerprint==body.Fingerprint&&negative2.OpeningFingerprint==body.Fingerprint&&
            body.DetectorFingerprint==detector.Fingerprint,"Foreign linked opening programs.");
        _detector=detector;_body=body;_input=input;_negative2=negative2;_negative3=negative3;_negative1=negative1;_positive=positive;_standing=standing;_walk=walk;
        Need(walk==null||body.WinObserver!=null,"Walk requires the linked control graph.");
    }
    private SourceOrderedOpeningInputSession Fresh(int seed)
    {
        var q=new SourceOrderedActorQueue(_detector,56,new Dictionary<int,int>{{0,56},{1,57}},new[]{0,1});
        var s=new SourceOrderedOpeningInputSession(_body,q,_input);
        s.EnablePersistentClock(_positive,_standing,5,2,seed,_walk);return s;
    }
    private SourceOpeningGraphRoot Initial(int seat,int pal)=>new(seat,pal,0,1000,0,new[]{1f,1f,1f,1f},1,false,[],0,_walk==null?null:new(seat==0?-StartOffset:StartOffset,0));
    public SourceOpeningGraphState Start(int seed,int palette0,int palette1)
    {
        Need(seed>0&&seed<int.MaxValue&&palette0 is 1 or 4 or 7 or 12&&palette1 is 1 or 4 or 7 or 12,
            "Unproved mirror seed or palette.");
        return new(Fingerprint,Fresh(seed).Capture(),[Initial(0,palette0),Initial(1,palette1)],SourceRandomState.Begin(seed));
    }
    // Independent wire-level checks, followed by exact private program validation in Step.
    public static void ValidateEnvelope(SourceOpeningGraphState g,int frame)
    {
        ArgumentNullException.ThrowIfNull(g);
        Need(g.Program==Fingerprint&&g.Session is {Persistent:{} p,Session:{Queue:{} q}}&&g.Roots is {Length:2},"Foreign source graph checkpoint.");
        var s=g.Session;var c=s.Persistent!;var queue=s.Session.Queue;
        bool walking=c.Walk==SourceOpeningWalkProgram.Fingerprint;
        Need(c.Walk==null||walking&&s.Session.WinObserver==SourceOpeningWinObserverProgram.Fingerprint,"Foreign walk graph program.");
        Need(frame>=0&&frame<=420&&frame==c.Tick&&frame==queue.Tick&&c.Intro is >=0 and <=5&&
            c.CtrlTime==2&&c.InitialIntro==5&&c.InitialSeed==g.Random.InitialSeed&&c.Seed==g.Random.Seed&&
            g.Random.InitialSeed>0&&g.Random.InitialSeed<int.MaxValue&&g.Random.Draws==6L*frame+Math.Min(frame,2)*2&&
            queue.Program!=null&&queue.Limit==56&&queue.SourceSeats!=null&&queue.Roots!=null&&queue.Actors!=null&&queue.Order!=null&&queue.SourceSeats.SequenceEqual(new[]{0,1})&&queue.Roots.Count==2&&queue.Roots.GetValueOrDefault(0)==56&&queue.Roots.GetValueOrDefault(1)==57&&
            c.Roots is {Length:2}&&c.Roots.All(x=>x!=null)&&c.Roots.Select(x=>x.Seat).SequenceEqual(new[]{0,1})&&c.Roots.Select(x=>x.Id).SequenceEqual(new[]{56,57})&&c.Roots.All(r=>r.Ctrl==(c.Intro==0)&&(!r.Ctrl||r.State==0||walking&&r.State==20)),
            "Unproved quiet mirror checkpoint clock.");
        bool linked=s.Session.WinObserver==SourceOpeningWinObserverProgram.Fingerprint;
        Need((s.Session.WinObserver==null||linked)&&((c.Intro>0&&g.ControlFrame==null)||(linked&&c.Intro==0&&g.ControlFrame is int grant&&grant>0&&grant<=frame&&frame-grant<=12)),"Unproved source graph control handoff.");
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
            Need(r!=null&&r.Seat==i&&r.Palette is 1 or 4 or 7 or 12&&r.Life==1000&&r.Power==0&&
                (r.PreviousState is 0 or 5900 or 190 or 191 or 192 or 193||walking&&r.PreviousState==20)&&r.AttackMul is {Length:4}&&r.AttackMul.All(x=>float.IsFinite(x)&&x>=0)&&
                float.IsFinite(r.Defense)&&r.Defense>0&&r.Effects is not null&&r.Effects.All(x=>x==78412)&&r.Effects.Distinct().Count()==r.Effects.Length&&
                r.AfterImage is 0 or 1,"Unproved quiet root physical/effect checkpoint.");
            Need(walking?r.Motion!=null&&float.IsFinite(r.Motion.X)&&Math.Abs(r.Motion.X)<=80&&float.IsFinite(r.Motion.Vx)&&Math.Abs(r.Motion.Vx)<=3.16796875f:r.Motion==null,"Unproved source ground motion checkpoint.");
            if(frame==0&&walking)Need(r.Motion!.X==(i==0?-StartOffset:StartOffset)&&r.Motion.Vx==0,"Invalid initial walk motion.");
            if(frame==0)Need(r.PreviousState==0&&r.AttackMul.All(x=>x==1)&&r.Defense==1&&!r.DefenseDelay&&r.Effects.Length==0&&r.AfterImage==0,"Invalid initial physical checkpoint.");
        }
    }
    private static float StartX(int seat)=>seat==0?-StartOffset:StartOffset;
    private static int Facing(int seat)=>seat==0?1:-1;
    public SourceOpeningGraphStep Step(SourceOpeningGraphState before,FrameInput input)
    {
        ValidateEnvelope(before,input.Frame);
        var cursor=before.Session.Persistent!;
        // State 8100 is born and actively invoked on the grant tick in native.
        // Its source body is not linked; refusing before the tick preserves the
        // old host's fail-closed contract rather than silently treating it idle.
        Need(before.Session.Session.WinObserver==_body.WinObserver&&cursor.Walk==(_walk==null?null:SourceOpeningWalkProgram.Fingerprint),"Foreign linked win observer/walk graph.");
        if(_body.WinObserver==null)Need(cursor.Intro>1,"First-control grant requires the unlinked source 8100 body.");
        if(cursor.Intro<=1){
            if(_walk==null)Need(input.Player1==InputBits.None&&input.Player2==InputBits.None,"Only quiet post-control physical input is proved.");
            else Need((input.Player1 is InputBits.None or InputBits.Left or InputBits.Right)&&(input.Player2 is InputBits.None or InputBits.Left or InputBits.Right)&&(input.Player1==InputBits.None||input.Player2==InputBits.None),"Only one grounded walking input is proved.");
        }
        if(before.ControlFrame is int at)Need(input.Frame-at<12,"Unproved longer post-control route.");
        var session=Fresh(before.Random.InitialSeed);session.Restore(before.Session);
        var roots=before.Roots.Select(x=>x with {AttackMul=(float[])x.AttackMul.Clone(),Effects=(int[])x.Effects.Clone()}).ToArray();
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
            Need(total<64,"Unproved quiet effect capacity.");return total;
        }
        var receipt=session.ExecutePersistent(levels,new(ownFacts,false),(s,a)=>{
            int seat=a.Seat,other=1-seat;var c=s.OwnedAtAction(seat);var p=s.OwnedAtAction(other);
            var r=roots[seat];var pr=roots[other];
            if(a.Slot==0){
                var previous=cursor.Roots.Single(q=>q.Seat==seat);
                if(_walk!=null&&c.State!=previous.State)r=r with{PreviousState=previous.State};
                var bank=s.RootBank(seat);var peerBank=s.RootBank(other);
                var e=s.OwnedElements(c);
                var n3=s.RunNegative3(a.Id,_negative3,new(bank,a.Id,seat,seat,c.State,r.PreviousState,c.Time,c.Anim,phase,true,false,c.Ctrl,"S","I",0,random.State.Seed,1,0,0,false,Back(other),Front(other),"ikaruga",p.State,p.State,[0,0],[0,0],pr.Effects.Count(x=>x==78441)));
                var boundary=new SourceOpeningRootBoundary(seat,phase,r.Palette,0,true,false,X(seat),0,Facing(seat),n3.Bank.Vars,n3.Bank.Floats,-ScreenHalfWidth);
                var peer=new SourceOpeningNegativePeer(p.State,p.Time,"S","I",pr.Life,X(other),0,0,0.56f,BackF(other),FrontF(other),peerBank.Vars[37],peerBank.Vars[24],peerBank.Vars[43],peerBank.Floats[21],peerBank.Floats[35],pr.Effects,p.Ctrl,true,0.35f,-1,0,0,0,"Terry Bogard","ikaruga",peerBank);
                var n2=s.RunNegative2(a.Id,_negative2,new(boundary,random.State.Seed,r.Power,r.Life,1000,c.State,c.Time,c.Anim,c.AnimTime,e,input.Frame,"S","I",c.Ctrl,
                    Vx(seat),0,Distance(seat)-BodyWidth,0,100,r.AttackMul,0,0,0,0,1,0,0,0,0,0,r.Effects,peer,EffectsTotal(s,seat),512,r.Defense,r.DefenseDelay,0,0));
                Draws(n2.RngDraws);r=r with {Life=n2.Life,Power=n2.Power,AttackMul=n2.AttackMul,Effects=n2.Effects,Defense=n2.CustomDefense,DefenseDelay=n2.DefenseDelay};
                var n1=s.RunNegative1(a.Id,_negative1,new(n2.Bank,a.Id,seat,seat,c.State,r.PreviousState,c.Time,c.Anim,c.AnimTime,e,phase,0,true,false,c.Ctrl,"S","I",random.State.Seed,true,
                    1,0,0,0,false,Facing(seat),0,Vx(seat),0,r.Power,3000,r.Life,1000,0,0,0,0,Distance(seat)-BodyWidth,0,Distance(seat),0,Back(seat),Back(seat),Front(seat),true,-1,r.Effects,
                    new(p.State,p.Time,"S","I",pr.Life,0,peerBank.Vars[24],0,0,"ikaruga",pr.Effects)));
                SourceOpeningStandingFacts Stand(SourceOpeningBank b,int time,int anim,int air,int at,bool ctrl,int seed)=>new(b,a.Id,seat,seat,0,time,anim,air,at,ctrl,true,"S","I","S",0,seed,phase,X(seat),0,Vx(seat),0,Facing(seat),r.AfterImage,0);
                SourceOpeningPositiveReceipt? pos=null;SourceOpeningStandingReceipt? stand=null;SourceOpeningWalkReceipt? walk=null;
                if(c.State==0)stand=s.RunStanding(a.Id,_standing,Stand(n1.Bank,n1.Time,n1.Anim,n1.Air,n1.AnimTime,n1.Ctrl,n1.Seed));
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
                roots[seat]=r;Need(_walk==null||Distance(seat)>35&&Math.Abs(X(seat))<=80,"Unproved quiet walk separation or screen.");passes.Add(new(seat,n3,n2,n1,pos,stand,walk));
            }else{
                if(a.Key0){
                    s.NamedForCurrent(a.Id);
                    s.Queue.Negative(a.Id);
                }
                if(a.Source==30000)s.DetectorBody(a.Id,phase);
                else{
                    Need(_body.OwnsBody(a.Source),"Unlinked source helper body.");
                    bodies.Add(s.RunBody(a.Id,new(phase,r.Palette,c.State,"S","I",true,true,r.Life,1000,X(seat),p.State,p.Time,"I",pr.Life,X(other),[],r.Power,null,"Terry Bogard","ikaruga",_walk!=null)));
                }
            }
        });
        if(_walk!=null)session.FinishWalkBindings(new Dictionary<int,float>{{0,X(0)},{1,X(1)}});
        var snapshot=session.Capture();Need(snapshot.Persistent!.Seed==random.State.Seed,"Opening graph and shared battle RNG disagree.");
        var result=new SourceOpeningGraphState(Fingerprint,snapshot,roots,random.State,before.ControlFrame??(snapshot.Persistent!.Intro==0?input.Frame+1:null));ValidateEnvelope(result,input.Frame+1);
        return new(result,receipt,passes.ToArray(),bodies.ToArray());
    }
}
