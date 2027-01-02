using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class SourceImportedRoundProgram
{
    // This is a later, already-paid strike boundary, not a new collision.
    // No synthetic contact geometry or second initial damage receipt is made.
    private SourceImportedRoundStep? TryBeginCountedStrike(SourceImportedRoundCursor before,SourceImportedGroundExchange initial,SourceImportedRoundInput input)
    {
        var r=initial.Receipt;int issuer=r.AttackerSeat,receiver=r.ReceiverSeat;
        var a=issuer==0?before.Left.Action:before.Right.Action;var b=receiver==0?before.Left.Action:before.Right.Action;
        if(r.Guarded||r.GuardPoint||r.Fall||r.Helper!=null||r.ProjectileInstance!=null||r.Damage<=0||r.ReceiverLifeAfter<=0||
            before.Pause!=null||before.SuperPause!=null||before.Trade!=null||before.Projectiles?.Instances.Count>0||
            before.Pair.Helpers?.Instances.Any(h=>h.Cursor.ActiveHit!=null||h.Cursor.ActiveReversal!=null)==true||
            before.Continuity is not {} ledger||ledger.Reversals!=null||ledger.AllProofCount>=SourceImportedRoundContinuity.ThrowProofLimit||
            before.Meters is {} meters&&(meters.Left.InputLocked||meters.Right.InputLocked)||
            a.ActiveHit is not {} hit||!initial.SameActivation(issuer,a,hit)||ledger.Paid.LastOrDefault()!=SourceImportedPaidContact.From(initial,ActorId(receiver))||
            _programs[issuer].Actions.CountedStrikeCapturePlan(a.State,initial.ActivationSite,r.HitDefId) is not {} plan)
            return null;
        var capture=new SourceImportedThrowCapture(input.Frame-1,issuer,a,b,0,0,0,0,0,0,default,default)
            {Counted=new(plan,initial)};
        if(!BoundThrow(capture,before.Left.Action,before.Right.Action,before.LeftHitBy,before.RightHitBy))return null;
        var entry=before with{Ground=null,ThrowCapture=capture};
        try{entry.Validate();}catch(ArgumentException){return null;}
        var result=AdvanceCountedStrikeFrame(entry,input);
        return result.Status==SourceImportedRoundStatus.Advanced?result:result with{After=before};
    }

    private SourceImportedRoundStep AdvanceCountedStrikeFrame(SourceImportedRoundCursor before,SourceImportedRoundInput input)
    {
        SourceImportedRoundStep Stop(string why,SourceImportedRoundStatus status=SourceImportedRoundStatus.ContactPending)=>new(status,before,[],why);
        var capture=before.ThrowCapture!;var counted=capture.Counted!;var plan=counted.Plan;var initial=counted.Initial;
        int issuer=capture.AttackerSeat,receiver=1-issuer;
        var roots=new[]{before.Left,before.Right};var ledger=before.Continuity!;
        int elapsed=capture.Timeline?.Inputs.Count??0;
        if(elapsed>=256||before.Pause!=null||before.SuperPause!=null||
            _programs[issuer].Actions.CountedStrikeCapturePlan(plan.Initial,plan.HitSite,plan.HitId)!=plan)
            return Stop("Unproved counted strike timeline.");
        var hit=capture.Hit.Values;
        int Int(string k,int fallback=0)=>hit.TryGetValue(k,out var v)?v.AsInt:fallback;
        float Real(string k,float fallback)=>hit.TryGetValue(k,out var v)?v.AsFloat:fallback;
        if(_programs[receiver].Actions.Profile.LieDownTime is not int downTime||Int("fall")!=0||Int("fall.damage")!=0)
            return Stop("Unproved counted strike latent fall facts.");
        var original=initial.Reaction;
        int shake=Math.Max(0,original.ShakeTime-elapsed),hitTime=Math.Max(-1,original.HitTime-Math.Max(0,elapsed-original.ShakeTime));
        var reaction=original with{Damage=0,ShakeTime=shake,HitTime=hitTime,NonFallingCapture=true,
            FallFacts=new(Int("fall.recover",1)!=0,Int("fall.recovertime",4),0,Math.Max(0,downTime-(capture.Timeline?.DownTicks??0)),
                hit.ContainsKey("fall.xvelocity")?Real("fall.xvelocity",0):null,Real("fall.yvelocity",-4.5f))};
        SourceLiveRouteActor Root(int seat)
        {
            var x=Actor(seat,roots[seat],before.Pair.Explods,null,before.Guard?.At(seat),ledger,before.Projectiles);
            return seat==issuer?x with{TargetHitIds=[plan.HitId],SingleTargetNativeId=ActorId(receiver)}:
                x with{Body=x.Body with{GetHitTime=hitTime,HitShakeOver=shake==0?1:0,HitOver=hitTime<0,
                    GetHitVariables=x.Body.GetHitVariables! with{HitShakeTime=shake,HitCount=ledger.ReceivedHitCount(receiver),
                        AnimType=reaction.AnimType,SlideTime=reaction.SlideTime}}};
        }
        SourceActionFacts Host(int seat)
        {
            var own=roots[seat].Action;
            var facts=LiveFacts(seat,before,new(before.Guard!.At(seat).InGuardDistance,Back(seat==0?input.Left:input.Right,own.Facing))) with
                {AirAwareGroundGuard=true,ThrowAuthority=new(capture.AttackerBefore.Identity,capture.ReceiverBefore.Identity,input.Frame,own.State,seat==receiver){CountedStrike=plan}};
            if(seat==receiver)facts=facts with{Reaction=reaction,HitOver=hitTime<0,HitPause=0};
            if(seat==issuer&&facts.Subjects is {} subjects&&subjects.Enemies is {Count:1} enemies)
                facts=facts with{Subjects=subjects with{Targets=[new(plan.HitId,enemies[0])]}};
            return facts;
        }
        var step=_pair.Step(before.Pair,Root(0),Root(1),Sample(0,input.Left,roots[0].Action.Facing,null,ledger,input.Frame),
            Sample(1,input.Right,roots[1].Action.Facing,null,ledger,input.Frame),Host(0),Host(1),admitGroundReaction:true,admitScriptedPause:true);
        if(step.Status!=SourceUnifiedRootStatus.Advanced)
            return Stop($"counted strike seat {step.RefusedSeat}, {step.RefusedPhase}:{step.RefusedLine}: {step.Reason}",SourceImportedRoundStatus.SourceRefused);
        var next=step.After;var a=issuer==0?next.Left:next.Right;var b=receiver==0?next.Left:next.Right;
        var attack=(issuer==0?step.Left:step.Right)!.Positive!;
        var defense=(receiver==0?step.Left:step.Right)!.Positive!;
        var binds=attack.Effects.Where(e=>e.Kind=="targetbind").ToArray();
        bool released=capture.Timeline?.Released==true||b.Action.State==plan.Release;
        bool validReceiver=released?b.Action.BorrowedStateOwner==a.Action.Identity&&b.Action.State==plan.Release||
            b.Action.BorrowedStateOwner==null&&b.Action.State is 5100 or 5101 or 5110 or 5120 or 0:
            b.Action.BorrowedStateOwner==a.Action.Identity&&b.Action.State==plan.Hold&&b.Action.Execution.MoveType=="H"&&!b.Action.Control;
        if(binds.Length>1||a.Action.ActiveHit!=null||b.Action.ActiveHit!=null||attack.Destroyed||defense.Destroyed||
            !validReceiver||!released&&(a.Action.State!=plan.Finish||a.Action.Execution.MoveType!="A"||a.Action.Control)||
            released&&a.Action.State!=plan.Finish&&a.Action.State!=0)
            return Stop($"Unlinked counted strike phase: issuer={a.Action.State}/{a.Action.Time} receiver={b.Action.State}/{b.Action.Time}, bind={binds.Length}.");
        var lastBind=binds.SingleOrDefault();
        if(lastBind!=null&&(!_programs[issuer].Actions.OwnsThrowBind(lastBind)||
            b.Action.X!=a.Action.X+a.Action.Facing*lastBind.Values["x"].AsFloat||b.Action.Y!=a.Action.Y+lastBind.Values["y"].AsFloat))
            return Stop("Unproved counted strike bind.");
        if(step.ThrowPayment is {} payment)
        {
            if(a.Action.State!=plan.Finish||released||payment.Effect.State!=plan.Finish||
                (ledger.ThrowPayments??[]).Any(p=>p.Frame>capture.Frame))
                return Stop("Unproved or duplicate counted strike life payment.");
            ledger=ledger.PayThrow(payment);
        }
        if(released)
        {
            b=b with{Action=b.Action with{X=ClampGround(b.Action,b.Action.X)}};
            next=receiver==0?next with{Left=b}:next with{Right=b};
        }
        var timeline=new SourceImportedThrowTimeline(capture.Timeline?.EntryCheckpoint??SourceImportedRoundCheckpoint.CaptureProofEntry(before),
            (capture.Timeline?.Inputs??[]).Append(input).ToArray(),lastBind)
            {LastTargetState=attack.Effects.SingleOrDefault(e=>e.Kind=="targetstate"),Released=released,Strike=SourceImportedPaidContact.From(initial,ActorId(receiver)),
                DownTicks=(capture.Timeline?.DownTicks??0)+(b.Action.State==5110?1:0)};
        SourceImportedGuardSeat Guard(int seat)
        {
            var own=seat==0?next.Left.Action:next.Right.Action;var peer=seat==0?next.Right.Action:next.Left.Action;
            return new(SourceImportedGuardPair.Near(peer,own,true)||SourceImportedGuardPair.HelperNear(next,seat,own,true),false,Back(seat==0?input.Left:input.Right,own.Facing));
        }
        IReadOnlyList<SourceCandidateHitBySlot>? Mask(int seat)
        {
            var root=seat==0?step.Left!:step.Right!;
            return SourceCandidateHitBySlot.Advance(seat==0?before.LeftHitBy:before.RightHitBy,
                (root.Negative?.HitByWrites??[]).Concat(root.Selection?.HitByWrites??[]).Concat(root.Positive!.Effects),false);
        }
        ledger=ledger.WithContact(issuer,attack.Contact);
        bool complete=released&&a.Action.State==0&&b.Action.State==0&&a.Action.Control&&b.Action.Control&&
            b.Action.BorrowedStateOwner==null&&b.Action.BorrowedAnimation==null;
        if(complete)
        {
            if((ledger.ThrowPayments??[]).Count(p=>p.Frame>capture.Frame)!=1)return Stop("Missing counted strike life payment.");
            try{ledger=ledger.WithCompletedThrow(timeline);}catch(ArgumentException e){return Stop(e.Message);}
        }
        var after=before with{Pair=next,Guard=new(Guard(0),Guard(1)),LeftHitBy=Mask(0),RightHitBy=Mask(1),
            ThrowCapture=complete?null:capture with{Timeline=timeline},Continuity=ledger,Meters=null};
        try{after.Validate();}catch(ArgumentException e){return Stop(e.Message);}
        if(before.Meters==null){if(complete)RememberMixedHistory(ledger);else RememberThrowFrame(after);}
        var effects=new[]{step.Left!.Positive!,step.Right!.Positive!};
        var visuals=effects.SelectMany((act,seat)=>act.Effects
            .Where(e=>e.Kind is "envcolor" or "envshake" or "fallenvshake" or "groundimpactfx" or "gamemakeanim" or "palfx" or "recoveryimpactfx" or "fightfxexplod")
            .Select(e=>new SourceImportedReactionVisual(seat,e){SourceOwner=e.VisualOwner??(seat==issuer?a.Action.Identity:
                roots[receiver].Action.BorrowedStateOwner is {} owner&&e.State==roots[receiver].Action.State?owner:b.Action.BorrowedStateOwner??b.Action.Identity)})).ToArray();
        var sounds=effects.SelectMany((act,seat)=>act.Effects
            .Where(e=>roots[seat].Action.BorrowedStateOwner==null&&act.After.BorrowedStateOwner==null&&_programs[seat].Actions.OwnsRootSound(e))
            .Select(e=>new SourceImportedRootSound(seat,ActorId(seat),_programs[seat].Actions.Identity,e))).ToArray();
        return new(SourceImportedRoundStatus.Advanced,after,[]){ReactionVisuals=visuals.Length==0?null:visuals,RootSounds=sounds.Length==0?null:sounds};
    }
}
