using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceImportedRoundProgram
{
    private SourceImportedRoundStep AdvanceDelayedCarryFrame(SourceImportedRoundCursor before,SourceImportedRoundInput input)
    {
        SourceImportedRoundStep Stop(string why,SourceImportedRoundStatus status=SourceImportedRoundStatus.ContactPending)=>new(status,before,[],why);
        var capture=before.ThrowCapture!;
        var delayed=capture.Delayed!;var plan=delayed.Plan;var initial=delayed.Initial;
        int issuer=capture.AttackerSeat,receiver=1-issuer;
        bool first=capture.Timeline==null;
        var roots=new[]{before.Left,before.Right};var ledger=before.Continuity!;
        if(capture.Timeline?.Inputs.Count>=256||before.Pause!=null||before.SuperPause!=null||
            _programs[issuer].Actions.DelayedCarryPlan(plan.Initial,plan.HitId)!=plan)
            return Stop("Unproved delayed carry timeline.");
        int elapsed=capture.Timeline?.Inputs.Count??0;
        var sourceReaction=initial.Reaction;
        var reaction=sourceReaction with{Damage=0,ShakeTime=0,HitTime=Math.Max(-1,sourceReaction.HitTime-elapsed),
            FallFacts=sourceReaction.FallFacts! with{Elapsed=elapsed,DownTime=Math.Max(0,sourceReaction.FallFacts!.DownTime-(capture.Timeline?.DownTicks??0))}};
        SourceLiveRouteActor Root(int seat)
        {
            var root=Actor(seat,roots[seat],before.Pair.Explods,null,before.Guard?.At(seat),ledger,before.Projectiles);
            return seat==issuer?root with{TargetHitIds=[plan.HitId],SingleTargetNativeId=ActorId(receiver)}:
                root with{Body=root.Body with{GetHitTime=reaction.HitTime,HitShakeOver=1,HitOver=reaction.HitTime<0,
                    GetHitVariables=root.Body.GetHitVariables! with{HitShakeTime=0,HitCount=1,AnimType=reaction.AnimType,SlideTime=reaction.SlideTime}}};
        }
        SourceActionFacts Host(int seat)
        {
            var own=roots[seat].Action;
            var facts=LiveFacts(seat,before,new(before.Guard!.At(seat).InGuardDistance,Back(seat==0?input.Left:input.Right,own.Facing))) with
            {AirAwareGroundGuard=true,ThrowAuthority=new(capture.AttackerBefore.Identity,capture.ReceiverBefore.Identity,input.Frame,own.State,seat==receiver)
                {DelayedCarry=plan,PersistentCarryBind=seat==issuer&&capture.Timeline?.LastBind is {} bind&&bind.Values["time"].AsInt==-1?bind:null}};
            if(seat==receiver)facts=facts with{Reaction=reaction,HitOver=reaction.HitTime<0,HitPause=0};
            else if(facts.Subjects is {} subjects&&subjects.Enemies is {Count:1} enemies)
                facts=facts with{Subjects=subjects with{Targets=[new(plan.HitId,enemies[0])]}};
            return facts;
        }
        var step=_pair.Step(before.Pair,Root(0),Root(1),Sample(0,input.Left,roots[0].Action.Facing,null,ledger,input.Frame),
            Sample(1,input.Right,roots[1].Action.Facing,null,ledger,input.Frame),Host(0),Host(1),admitGroundReaction:true,admitScriptedPause:true);
        if(step.Status!=SourceUnifiedRootStatus.Advanced)return Stop($"delayed carry seat {step.RefusedSeat}, {step.RefusedPhase}:{step.RefusedLine}: {step.Reason}",SourceImportedRoundStatus.SourceRefused);
        var next=step.After;var a=issuer==0?next.Left:next.Right;var b=receiver==0?next.Left:next.Right;
        var attack=(issuer==0?step.Left:step.Right)!.Positive!;var defense=(receiver==0?step.Left:step.Right)!.Positive!;
        var binds=attack.Effects.Where(e=>e.Kind=="targetbind").ToArray();
        bool carry=a.Action.State==plan.Carry;
        bool finish=a.Action.State==plan.Finish;
        bool released=capture.Timeline?.Released==true||b.Action.State==plan.Release;
        bool validReceiver=released?b.Action.BorrowedStateOwner==a.Action.Identity&&b.Action.State==plan.Release||
            b.Action.BorrowedStateOwner==null&&b.Action.State is 5100 or 5101 or 5110 or 5120 or 0:
            b.Action.BorrowedStateOwner==a.Action.Identity&&b.Action.Execution.MoveType=="H"&&!b.Action.Control&&
                (carry&&b.Action.State==plan.ReceiverEntry||finish&&b.Action.State==plan.Hold);
        if(binds.Length>1||a.Action.ActiveHit!=null||b.Action.ActiveHit!=null||attack.Destroyed||defense.Destroyed||
            !validReceiver||(!released&&(!carry&&!finish||a.Action.Execution.MoveType!="A"||a.Action.Control))||
            released&&a.Action.State!=plan.Finish&&a.Action.State!=plan.Recover&&a.Action.State!=0)
            return Stop($"Unlinked delayed carry phase: issuer={a.Action.State} receiver={b.Action.State}, bind={binds.Length}.");
        var lastBind=binds.SingleOrDefault()??(carry?capture.Timeline?.LastBind:null);
        if(carry&&(lastBind==null||lastBind.Values["time"].AsInt!=-1)||
            lastBind!=null&&(!_programs[issuer].Actions.OwnsThrowBind(lastBind)||
                b.Action.X!=a.Action.X+a.Action.Facing*lastBind.Values["x"].AsFloat||b.Action.Y!=a.Action.Y+lastBind.Values["y"].AsFloat))
            return Stop("Unproved delayed carry bind.");
        if(step.ThrowPayment is {} payment)
        {
            if(!finish||released||payment.Effect.State!=plan.Finish||
                (ledger.ThrowPayments??[]).Any(p=>p.Frame>capture.Frame))
                return Stop("Unproved or duplicate delayed carry life payment.");
            ledger=ledger.PayThrow(payment);
        }
        if(first)
        {
            ledger=ledger.Pay(initial,ActorId(receiver));
            a=a with{Action=a.Action with{Power=Math.Min(a.Action.PowerMax,checked(a.Action.Power+initial.Receipt.AttackerPowerAfter-initial.Receipt.AttackerPowerBefore))}};
            b=b with{Action=b.Action with{Power=Math.Min(b.Action.PowerMax,checked(b.Action.Power+initial.Receipt.ReceiverPowerAfter-initial.Receipt.ReceiverPowerBefore))}};
            next=next with{Left=issuer==0?a:b,Right=issuer==0?b:a};
        }
        if(released)
        {
            b=b with{Action=b.Action with{X=ClampGround(b.Action,b.Action.X)}};
            next=receiver==0?next with{Left=b}:next with{Right=b};
        }
        var timeline=new SourceImportedThrowTimeline(capture.Timeline?.EntryCheckpoint??SourceImportedRoundCheckpoint.CaptureProofEntry(before),
            (capture.Timeline?.Inputs??[]).Append(input).ToArray(),lastBind)
            {LastTargetState=attack.Effects.SingleOrDefault(e=>e.Kind=="targetstate"),Released=released,
                DownTicks=(capture.Timeline?.DownTicks??0)+(b.Action.State==5110?1:0)};
        SourceImportedGuardSeat Guard(int seat)
        {
            var own=seat==0?next.Left.Action:next.Right.Action;var peer=seat==0?next.Right.Action:next.Left.Action;
            return new(SourceImportedGuardPair.Near(peer,own,true)||SourceImportedGuardPair.HelperNear(next,seat,own,true),false,
                Back(seat==0?input.Left:input.Right,own.Facing));
        }
        IReadOnlyList<SourceCandidateHitBySlot>? Mask(int seat)
        {
            var r=seat==0?step.Left!:step.Right!;
            return SourceCandidateHitBySlot.Advance(seat==0?before.LeftHitBy:before.RightHitBy,
                (r.Negative?.HitByWrites??[]).Concat(r.Selection?.HitByWrites??[]).Concat(r.Positive!.Effects),false);
        }
        ledger=ledger.WithContact(issuer,attack.Contact);
        bool complete=released&&a.Action.State==0&&b.Action.State==0&&a.Action.Control&&b.Action.Control&&
            b.Action.BorrowedStateOwner==null&&b.Action.BorrowedAnimation==null;
        if(complete)
        {
            if((ledger.ThrowPayments??[]).Count(p=>p.Frame>capture.Frame)!=1)return Stop("Missing delayed capture life payment.");
            try{ledger=ledger.WithCompletedThrow(timeline);}catch(ArgumentException e){return Stop(e.Message);}
        }
        var after=before with{Pair=next,Guard=new(Guard(0),Guard(1)),LeftHitBy=Mask(0),RightHitBy=Mask(1),
            ThrowCapture=complete?null:capture with{Timeline=timeline},Continuity=ledger,Meters=null};
        try{after.Validate();}catch(ArgumentException e){return Stop(e.Message);}
        if(before.Meters==null){if(complete)RememberMixedHistory(ledger);else RememberThrowFrame(after);}
        var effects=new[]{step.Left!.Positive!,step.Right!.Positive!};
        var visuals=effects.SelectMany((act,seat)=>act.Effects
            .Where(e=>e.Kind is "envcolor" or "envshake" or "fallenvshake" or "groundimpactfx" or "gamemakeanim" or "palfx" or "recoveryimpactfx" or "fightfxexplod")
            .Select(e=>new SourceImportedReactionVisual(seat,e){SourceOwner=seat==issuer?a.Action.Identity:
                roots[receiver].Action.BorrowedStateOwner is {} owner&&e.State==roots[receiver].Action.State?owner:b.Action.BorrowedStateOwner??b.Action.Identity})).ToArray();
        var sounds=effects.SelectMany((act,seat)=>act.Effects
            .Where(e=>roots[seat].Action.BorrowedStateOwner==null&&act.After.BorrowedStateOwner==null&&_programs[seat].Actions.OwnsRootSound(e))
            .Select(e=>new SourceImportedRootSound(seat,ActorId(seat),_programs[seat].Actions.Identity,e))).ToArray();
        return new(SourceImportedRoundStatus.Advanced,after,[]){ReactionVisuals=visuals.Length==0?null:visuals,RootSounds=sounds.Length==0?null:sounds};
    }
}
