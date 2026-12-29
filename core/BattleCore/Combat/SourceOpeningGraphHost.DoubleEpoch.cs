using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceOpeningGraphHost
{
    /// <summary>Canonical first paid epoch is retained unchanged across an
    /// authored MoveHitReset; the second pending snapshot is retained once
    /// independently paid. The root and Reserve clocks have one normal entry,
    /// not a second independent attack. First spark age remains derived from
    /// its immutable payment epoch, even when a second spark is active.</summary>
    private static void ValidateDoubleEpoch(SourceOpeningGraphState g,int frame)
    {
        var epochs=g.DoubleEpoch!;
        var first=epochs.FirstTerminal;
        Need(g.GroundBodyProgram==SourceOpeningNormalProgram.NearHeavyPunchFullFingerprint&&g.ContinuationAux==null&&first!=null&&first.DoubleEpoch==null&&first.GroundBodyProgram==g.GroundBodyProgram&&first.ContinuationAux==null&&first.RecoveryAux==null&&first.Contact is {Paid:true,ReceiverHitShake:0,AttackerHitPause:0,HitCount:1,MoveContact:3,Geometry.AttackAnim:215},"Missing immutable first heavy-punch epoch.");
        var h0=first.Contact!;
        int secondTick=first.Session.Persistent!.Tick;
        Need(secondTick==h0.Tick+14&&frame>=secondTick+1&&g.ControlFrame==first.ControlFrame&&g.Random.InitialSeed==first.Random.InitialSeed,"Unproved second epoch timing.");
        ValidateEnvelope(first,secondTick);
        var h=g.Contact;
        Need(h!=null&&h.Tick==secondTick&&h.AttackerSeat==h0.AttackerSeat&&h.ReceiverSeat==h0.ReceiverSeat&&h.AttackerId==h0.AttackerId&&h.ReceiverId==h0.ReceiverId&&h.Geometry is {AttackAnim:215,AttackAir:6,AttackFrame:2,ReceiverAnim:5002,ReceiverAir:0,ReceiverFrame:0}&&h.HitDef is {Pause:{Length:2},GroundVel:{Length:3}}&&h.HitDef.GroundVel[0]==-10.5f&&h.HitDef.Damage>0,"Unproved second authored contact.");
        bool paid=h.Paid;int age=paid?frame-h.Tick-1:0;
        bool recovered=paid&&age>13;
        var anchor=epochs.SecondAnchor;
        Need((anchor!=null)==paid&&(g.RecoveryAux!=null)==recovered&&age>=0&&age<=SourceOpeningNormalProgram.TerminalAge(h)&&(!paid||age>=1),"Unproved second-epoch age or anchor.");
        if(paid){
            Need(anchor!.DoubleEpoch is {SecondAnchor:null} pending&&anchor.Contact is {Paid:false,HitCount:2}&&anchor.Session.Persistent!.Tick==secondTick+1&&JsonSerializer.Serialize(pending.FirstTerminal)==JsonSerializer.Serialize(first),"Unproved second pending anchor.");
            ValidateEnvelope(anchor,secondTick+1);
            var h1=anchor.Contact!;
            bool ar=age>=SourceOpeningNormalProgram.ReturnAge(h1),rr=age>=SourceOpeningNormalProgram.ReceiverReturnAge(h1);
            var expected=h1 with{Paid=true,GetHitPending=false,AttackerHitPause=Math.Max(0,h1.HitDef.Pause[0]-age),ReceiverHitShake=Math.Max(0,h1.HitDef.Pause[1]-age),MoveContact=ar?0:1+Math.Max(0,age-11),ReceiverHitTime=age<=12?h1.HitDef.HitTime+1:Math.Max(-1,h1.HitDef.HitTime+13-age),HitCount=ar?0:2,HitDefTargets=ar?[]:h1.HitDefTargets,Targets=rr?[]:h1.Targets,TargetedBy=rr?[]:h1.TargetedBy};
            Need(JsonSerializer.Serialize(expected)==JsonSerializer.Serialize(h),"Unproved evolved second contact ledger.");
        }else Need(frame==secondTick+1,"Pending second epoch must settle on next update.");
        var c=g.Session.Persistent!;var queue=g.Session.Session.Queue;
        Need(c.Tick==frame&&queue.Tick==frame&&c.Intro==0&&c.CtrlTime==2&&c.InitialIntro==5&&c.Seed==g.Random.Seed&&c.InitialSeed==g.Random.InitialSeed&&c.Walk==SourceOpeningWalkProgram.Fingerprint&&c.Normal==SourceOpeningNormalProgram.Fingerprint&&g.ContactProgram==SourceOpeningContactProgram.Fingerprint&&g.PaymentProgram==PaymentFingerprint&&g.FreezeProgram==FreezeFingerprint&&g.ThawProgram==ThawFingerprint&&g.RecoveryProgram==RecoveryFingerprint&&g.ContinuationProgram==ContinuationFingerprint,"Foreign second epoch graph bindings.");
        Need(c.Roots is {Length:2}&&c.Roots.Select(x=>x.Seat).SequenceEqual(new[]{0,1})&&c.Roots.Select(x=>x.Id).SequenceEqual(new[]{56,57})&&queue.SourceSeats.SequenceEqual(new[]{0,1})&&queue.Roots.GetValueOrDefault(0)==56&&queue.Roots.GetValueOrDefault(1)==57,"Unproved second epoch actor identity.");
        Need(g.Random.Draws==6L*frame+Math.Min(frame,2)*2+1-33-3L*Math.Min(age,11)+(recovered?1:0),"Unproved two-epoch RNG clock.");
        g.Random.Validate();
        for(int i=0;i<2;i++){
            var root=g.Roots[i];var origin=first.Roots[i];var cursor=c.Roots[i];
            var normal=root.Normal!;var actor=queue.Actors.Single(x=>x.Id==cursor.Id);var peer=queue.Actors.Single(x=>x.Id==c.Roots[1-i].Id);
            int amount=i==h.AttackerSeat?h.PendingAttackerPower:h.PendingReceiverPower;
            bool returning=i==h.AttackerSeat&&paid&&age>=SourceOpeningNormalProgram.ReturnAge(h);
            bool receiving=i==h.ReceiverSeat&&(!recovered||age<SourceOpeningNormalProgram.ReceiverReturnAge(h));
            bool dust=recovered&&i==h.ReceiverSeat&&g.RecoveryAux!.DustAge!=null;
            Need(root.Seat==i&&root.Palette==origin.Palette&&root.Life==origin.Life-(paid&&i==h.ReceiverSeat?h.PendingDamage:0)&&root.Power==(paid&&(age==1||g.Session.Session.Roots[i].Vars[9]!=1)?amount:0)&&root.AfterImage is 0 or 1&&root.AttackMul is {Length:4}&&root.AttackMul.All(v=>float.IsFinite(v)&&v>=0)&&float.IsFinite(root.Defense)&&root.Defense>0&&root.Effects!=null&&root.Effects.Distinct().Count()==root.Effects.Length&&root.Effects.All(e=>e==78412||dust&&e==0)&&root.Effects.Contains(0)==dust,"Unproved cumulative epoch resources.");
            Need(root.Motion!=null&&float.IsFinite(root.Motion.X)&&Math.Abs(root.Motion.X)<=120&&float.IsFinite(root.Motion.Vx)&&Math.Abs(root.Motion.Vx)<=10.5f&&(!recovered?root.Motion==origin.Motion:true),"Unproved second contact motion.");
            Need(normal!=null&&normal.Entries==(i==h.AttackerSeat?1:0)&&normal.Draws==normal.Entries&&normal.GuardThreat==(peer.Move==SourceOrderedActorQueue.Attack)&&normal.BodyOnce!=null&&normal.BodyOnce.SequenceEqual(i==h.AttackerSeat&&!returning?(paid?new[]{10,11}:new[]{10}):Array.Empty<int>()),"Unproved two independent body writes.");
            Need(root.PreviousState==(i==h.AttackerSeat?(returning?215:origin.PreviousState):recovered?(receiving?5000:5001):5001),"Unproved second-epoch previous state.");
            Need(i!=h.AttackerSeat||returning||JsonSerializer.Serialize(normal.HitDef)==JsonSerializer.Serialize(h.HitDef),"Unproved persistent second-epoch HitDef.");
            Need((i==h.AttackerSeat&&!returning)==(normal.HitDef!=null)&&(!returning||cursor.State==0)&&
                (receiving?cursor.State==(recovered?5001:5000)&&!cursor.Ctrl&&actor.Move==SourceOrderedActorQueue.Hurt:i==h.AttackerSeat&&!returning?cursor.State==215&&!cursor.Ctrl&&actor.Move==(cursor.Air<=SourceOpeningNormalProgram.AttackEnd(215)?SourceOrderedActorQueue.Attack:SourceOrderedActorQueue.Idle):cursor.State==0&&cursor.Ctrl&&actor.Move==SourceOrderedActorQueue.Idle),"Unproved second epoch actor state.");
        }
        int reserveAge=frame-h0.Tick-1;
        var reserves=g.Session.Session.Bodies.Where(b=>b.Source==9900&&!b.Retired).ToArray();
        Need(reserves.Length==2&&reserves.All(b=>b.AuthoredState==(b.Seat==h.AttackerSeat?9901:9902)&&b.Time==reserveAge&&b.Vars[10]==g.Roots[1-b.Seat].Life&&b.Vars[11]==g.Roots[b.Seat].Life),"Unproved cumulative Reserve clock.");
        var wins=g.Session.Session.Bodies.Where(b=>b.Source==8100).ToArray();
        Need(wins.Length==2&&wins.All(b=>b.Time==frame-g.ControlFrame!.Value+1&&SourceOpeningWinObserverProgram.Valid(b)&&b.WinObserver!.LastBindRoot==queue.Roots[b.Seat]),"Unproved second-epoch win observer clock.");
        Need(g.PaymentAux is {} aux&&aux.SparkOwner==h.AttackerId&&aux.SparkAnimation==6001&&aux.SparkTime==(age>SourceOpeningRecoveryProgram.SparkEndAge?-1:age)&&aux.PendingRed==(paid?0:PendingRed(h))&&aux.ReceiverRed==g.Roots[h.ReceiverSeat].Life&&aux.Dizzy==1000&&aux.Guard==1000&&aux.AttackMaskTime==(paid&&age<=11?1:0)&&aux.AttackMaskFlag==(paid&&age<=11?7:0),"Unproved second epoch spark or payment.");
        if(!paid)SourceOpeningContactProgram.ValidateTerminal(h,g,frame);
        else if(recovered)ValidateRecovery(g,age,frame);
        else{
            var ac=c.Roots[h.AttackerSeat];var rc=c.Roots[h.ReceiverSeat];
            Need(ac.Time==7+Math.Max(0,age-11)&&ac.Air==ac.Time&&rc.State==5000&&rc.Anim==5002&&rc.Time==age&&rc.Air==1&&rc.AnimTime==-2,"Unproved second paused root clocks.");
        }
    }
}
