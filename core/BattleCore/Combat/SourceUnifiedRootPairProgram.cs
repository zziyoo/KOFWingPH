using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Candidate state for a deterministic two-root object frame. Not a full battle cursor.</summary>
public sealed record SourceUnifiedRootPairCursor(SourceUnifiedRootCursor Left,SourceUnifiedRootCursor Right,
    SourceExplodsState Explods,SourceRandomState? Random)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceRootHelpersState? Helpers {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool HelperNoBarDisplay {get;init;}
    [JsonIgnore] public bool MusicSuppressed=>(Left.Assertions|Right.Assertions).HasFlag(SourceRootAssertions.NoMusic);
}
public sealed record SourceThrowLifePayment(int Frame,int IssuerSeat,string Issuer,string Receiver,int ReceiverId,
    SourceActionEffect Effect,int LifeBefore,int LifeAfter)
{
    public int Damage=>LifeBefore-LifeAfter;
    internal bool Valid=>Frame>0&&IssuerSeat is 0 or 1&&ReceiverId>=0&&Issuer!=Receiver&&
        Effect.Kind=="targetlifeadd"&&Effect.Values.Count==5&&Effect.Values["value"].AsInt<=0&&
        Effect.Values["absolute"].AsInt==0&&Effect.Values["kill"].AsInt is 0 or 1&&new[]{"dizzy","redlife"}.All(k=>Effect.Values[k].AsInt==1)&&
        LifeBefore>0&&LifeAfter>=0&&LifeAfter<=LifeBefore;
}
public sealed record SourceUnifiedRootPairStep(SourceUnifiedRootStatus Status,SourceUnifiedRootPairCursor After,
    int? RefusedSeat=null,string? Reason=null,SourceUnifiedRootStep? Left=null,SourceUnifiedRootStep? Right=null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceRootHelperStep>? HelperSteps {get;init;}
    public SourceThrowLifePayment? ThrowPayment {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? RefusedPhase {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? RefusedLine {get;init;}
}

/// <summary>Root scans in native pre-action priority/id order over host-supplied boundary facts. The object
/// inventory and RNG are staged across both scans and advanced once; no contact,
/// physical interaction, rendering or match timeline is admitted by this candidate.</summary>
public sealed class SourceUnifiedRootPairProgram(SourceUnifiedRootProgram left,SourceUnifiedRootProgram right)
{
    internal static int ComputeThrowDamage(int add,double defense,int life,bool kill)
    {
        if(add>0||life<=0||!double.IsFinite(defense)||defense<=0)
            throw new ArgumentException("Unproved throw damage operands.");
        int limit=kill?life:life-1;
        return checked((int)Math.Round(Math.Min(limit,add==0?0:Math.Max(1,-(double)add/defense)),MidpointRounding.AwayFromZero));
    }
    private static bool Same(SourceExplodsState? a,SourceExplodsState b)=>a is not null&&
        a.NextInstanceId==b.NextInstanceId&&a.Instances.SequenceEqual(b.Instances)&&a.Removals.SequenceEqual(b.Removals);
    public SourceUnifiedRootPairStep Step(SourceUnifiedRootPairCursor before,SourceLiveRouteActor l,SourceLiveRouteActor r,
        SourceCommandSample li,SourceCommandSample ri,SourceActionFacts lf,SourceActionFacts rf,bool admitGroundReaction=false,bool admitScriptedPause=false)
    {
        int tick=before.Left.Action.Frame;
        if(l.Seat!=0||r.Seat!=1||l.BoundaryTick!=tick||r.BoundaryTick!=tick||before.Right.Action.Frame!=tick||
           !Same(l.Explods,before.Explods)||!Same(r.Explods,before.Explods)||l.NativeActorId is not int a||r.NativeActorId is not int b||a==b)
            throw new ArgumentException("Mixed dual-root object boundary.");
        if(lf.SharedRandom is {} lr&&lr!=before.Random||rf.SharedRandom is {} rr&&rr!=before.Random)
            throw new ArgumentException("Mixed dual-root RNG boundary.");
        // Validate the original host snapshots before any staged register
        // write can replace a field. In particular a stale/forged root register
        // must not be silently corrected by the helper transaction.
        left.Validate(before.Left,li,l,r,lf,right.Actions);
        right.Validate(before.Right,ri,r,l,rf,left.Actions);
        SourceRootHelperTransaction? helpers;
        try{helpers=before.Helpers is {} live?new(live,l,r,left,right,li,ri,admitGroundReaction):null;}
        catch(InvalidOperationException e){return new(SourceUnifiedRootStatus.Refused,before,null,e.Message);}
        // Native updates both buffers before scanning either root. For legacy redirected
        // command-name resolution, only a shared exact CMD bank is admitted here.
        IReadOnlyCollection<string> ownLeft=l.Body.KeyControl?left.Commands.ActiveNames(left.Commands.Step(before.Left.Commands,li)).ToArray():[];
        IReadOnlyCollection<string> ownRight=r.Body.KeyControl?right.Commands.ActiveNames(right.Commands.Step(before.Right.Commands,ri)).ToArray():[];
        IReadOnlyCollection<string>? leftNames=left.Commands.Identity==right.Commands.Identity?ownLeft:null,rightNames=leftNames!=null?ownRight:null;
        helpers?.BindRootCommands(ownLeft,ownRight);
        // Keep the original bounded root host; before a root scan, reflect only
        // actual register writes from eligible earlier Helpers, not guessed actor state.
        SourceLiveRouteActor Registers(SourceLiveRouteActor actor,SourceUnifiedRootCursor cursor)
        {
            if(cursor.Action.Frame!=tick)return actor;
            var action=cursor.Action;
            var ints=actor.Root.Variables.ToArray();
            foreach(int i in actor.IntegerSlots!)ints[i]=action.Execution.Variables[$"var({i})"];
            return actor with{Root=actor.Root with{Variables=ints},FloatVariables=action.Floats.ToDictionary(v=>v.Key,v=>BitConverter.SingleToUInt32Bits(v.Value))};
        }
        try
        {
            var la=before.Left;var ra=before.Right;var rng=before.Random;var staged=before.Explods;bool changed=false;
            SourceThrowLifePayment? throwPayment=null;
            SourceRootHelpersState? helperState=null;IReadOnlyList<SourceRootHelperStep>? helperSteps=null;
            void Early(int seat)
            {
                if(helpers==null)return;
                (la,ra,_,rng,_,staged)=helpers.Advance(la,ra,lf,rf,rng,staged,changed,seat);
                changed=true;
                l=Registers(l,la);r=Registers(r,ra);
            }
            // Native CharList.updateRunOrder: attack roots precede idle roots,
            // then remaining roots. Equal priority uses ascending native actor ID.
            int Priority(string move)=>move=="A"?5:move=="I"?4:3;
            int lp=Priority(l.Body.MoveType),rp=Priority(r.Body.MoveType);
            bool rightFirst=rp>lp||rp==lp&&b<a;
            SourceUnifiedRootStep? first=null,second=null;
            foreach(int seat in rightFirst?new[]{1,0}:new[]{0,1})
            {
                Early(seat);
                SourceUnifiedRootStep step;
                SourceActionCursor? transferred=null;
                var attackerActor=seat==0?l:r;var targetActor=seat==0?r:l;
                SourceTargetTransfer? targetTransfer=null;
                if(admitGroundReaction&&attackerActor.SingleTargetNativeId==targetActor.NativeActorId&&attackerActor.TargetHitIds is {Count:1} ids)
                    targetTransfer=new(ids[0],targetActor.Root.State,destination=>
                    {
                        var target=seat==0?ra.Action:la.Action;
                        if(target.Frame!=tick)throw new InvalidOperationException("TargetState after receiver action remains unlinked.");
                        var victimBank=seat==0?right.Actions:left.Actions;
                        var ownerBank=seat==0?left.Actions:right.Actions;
                        var ownerFacts=seat==0?lf:rf;var victimFacts=seat==0?rf:lf;
                        if(ownerFacts.ThrowAuthority is {IsReceiver:false,DelayedCarry:{} delayed} ownerAuthority&&
                            victimFacts.ThrowAuthority is {IsReceiver:true,DelayedCarry:{} other} victimAuthority&&delayed==other&&
                            ownerAuthority.Issuer==victimAuthority.Issuer&&ownerAuthority.Receiver==victimAuthority.Receiver&&
                            destination==delayed.ReceiverEntry)
                            transferred=victimBank.PrepareDelayedCarryReceiver(target,ownerBank,delayed,destination);
                        else transferred=victimBank.PrepareBorrowedReception(target,ownerBank,destination);
                    });
                if(seat==0)
                {
                    step=left.StepOrdered(la,li,l with{Explods=staged},r with{Explods=staged},
                        lf with{SharedRandom=rng},changed,helpers,right.Actions,
                        ra.Action.Frame==tick?ra.Action:before.Right.Action,rightNames,ra.Action.Frame==tick?null:ra.Action.Width,ra.Action.Frame==tick?null:(ra.Action.VelocityX,ra.Action.VelocityY),second?.OrderedPosition,targetTransfer,admitScriptedPause);
                }
                else
                {
                    step=right.StepOrdered(ra,ri,r with{Explods=staged},l with{Explods=staged},
                        rf with{SharedRandom=rng},changed,helpers,left.Actions,
                        la.Action.Frame==tick?la.Action:before.Left.Action,leftNames,la.Action.Frame==tick?null:la.Action.Width,la.Action.Frame==tick?null:(la.Action.VelocityX,la.Action.VelocityY),first?.OrderedPosition,targetTransfer,admitScriptedPause);
                }
                if(step.Status!=SourceUnifiedRootStatus.Advanced)
                    return new(SourceUnifiedRootStatus.Refused,before,seat,step.Reason){RefusedPhase=step.RefusedPhase,RefusedLine=step.RefusedLine};
                var currentFacts=seat==0?lf:rf;
                if(currentFacts.ThrowAuthority is {IsReceiver:false,DelayedCarry:{} carryPlan}&&
                    (step.After.Action.State==carryPlan.Carry||step.After.Action.State==carryPlan.Finish)&&attackerActor.StageBounds is {} bounds&&step.Positive is {} positive)
                {
                    var old=step.After.Action;
                    float min=bounds.XMin+(old.Facing==1?old.Width.EdgeBack:old.Width.EdgeFront);
                    float max=bounds.XMax-(old.Facing==1?old.Width.EdgeFront:old.Width.EdgeBack);
                    if(min>max)throw new InvalidOperationException("Unproved carry edge bounds.");
                    var clamped=old with{X=Math.Clamp(old.X,min,max)};
                    step=step with{After=step.After with{Action=clamped},Positive=positive with{After=clamped}};
                }
                if(seat==0){la=step.After;first=step;}else{ra=step.After;second=step;}
                if(transferred is {} target)
                {
                    SourceLiveRouteActor TransferActor(SourceLiveRouteActor a)=>a with{Root=a.Root with{State=target.State,PreviousState=target.PreviousState,Time=target.Time},
                        Body=a.Body with{OwnState=false,StateType=target.Execution.StateType}};
                    SourceActionFacts TransferredFacts(SourceActionFacts f)=>f with{OwnState=false,ThrowAuthority=
                        f.ThrowAuthority?.DelayedCarry!=null?f.ThrowAuthority with{State=target.State}:f.ThrowAuthority};
                    if(seat==0){ra=ra with{Action=target};r=TransferActor(r);rf=TransferredFacts(rf);}
                    else{la=la with{Action=target};l=TransferActor(l);lf=TransferredFacts(lf);}
                }
                var payments=step.Positive?.Effects.Where(e=>e.Kind=="targetlifeadd").ToArray()??[];
                void PayCaptured()
                {
                    if(payments.Length==0)return;
                    var owner=step.After.Action;var victim=seat==0?ra:la;
                    var issuerFacts=seat==0?lf:rf;var victimFacts=seat==0?rf:lf;
                    var issuerBank=seat==0?left.Actions:right.Actions;var victimBank=seat==0?right.Actions:left.Actions;
                    var victimActor=seat==0?r:l;
                    if(payments.Length!=1||throwPayment!=null||issuerFacts.ThrowAuthority is not {IsReceiver:false} authority||
                        victimFacts.ThrowAuthority is not {IsReceiver:true} victimAuthority||authority.Issuer!=victimAuthority.Issuer||
                        authority.Receiver!=victimAuthority.Receiver||owner.Identity!=authority.Issuer||victim.Action.Identity!=authority.Receiver||
                        victim.Action.Frame!=tick||victim.Action.BorrowedStateOwner!=owner.Identity||
                        !issuerBank.OwnsThrowLifeAdd(payments[0])||victimBank.Profile.DataDefence is not int defenseBase||
                        victim.NativeActorId is not int targetId)
                        throw new InvalidOperationException("Unbound ordered throw TargetLifeAdd.");
                    var v=payments[0].Values;int add=v["value"].AsInt,life=victimActor.Body.LifeMax-victimActor.Round.Damage;
                    if(add>0||life<=0)throw new InvalidOperationException("Unlinked healing or dead throw target.");
                    double defense=(victim.Defense??new SourceRootDefense(1f,false)).FinalDefense(defenseBase,1f,1f,victim.Action.Execution.MoveType);
                    int damage=ComputeThrowDamage(add,defense,life,v["kill"].AsInt!=0);
                    int remaining=life-damage;
                    if(remaining==0)throw new InvalidOperationException("Unlinked lethal throw recovery.");
                    throwPayment=new(tick,seat,owner.Identity,victim.Action.Identity,targetId,payments[0],life,remaining);
                    victimActor=victimActor with{Round=victimActor.Round with{Damage=victimActor.Round.Damage+damage}};
                    if(seat==0){r=victimActor;rf=rf with{Life=remaining};}
                    else{l=victimActor;lf=lf with{Life=remaining};}
                }
                var stateEffects=step.Positive?.Effects.Where(e=>e.Kind=="targetstate").ToArray()??[];
                var orderedEffects=step.Positive?.Effects.ToArray()??[];
                bool payBeforeTransfer=stateEffects.Length==1&&payments.Length==1&&
                    (seat==0?rf:lf).Reaction?.NonFallingCapture==true&&
                    Array.IndexOf(orderedEffects,payments[0])<Array.IndexOf(orderedEffects,stateEffects[0])&&
                    !orderedEffects.Any(e=>e.Kind=="targetbind");
                if(payBeforeTransfer)PayCaptured();
                if(stateEffects.Length>0)
                {
                    var issuerFacts=seat==0?lf:rf;var targetFacts=seat==0?rf:lf;
                    var owner=step.After.Action;var recipient=seat==0?ra.Action:la.Action;
                    var issuerBank=seat==0?left.Actions:right.Actions;var recipientBank=seat==0?right.Actions:left.Actions;
                    if(issuerFacts.ThrowAuthority is {IsReceiver:false,CountedStrike:{} counted} strikeAuthority)
                    {
                        if(transferred!=null||stateEffects.Length!=1||targetFacts.ThrowAuthority is not {IsReceiver:true,CountedStrike:{} peerPlan} peerAuthority||
                            counted!=peerPlan||strikeAuthority.Issuer!=peerAuthority.Issuer||strikeAuthority.Receiver!=peerAuthority.Receiver||
                            owner.Identity!=strikeAuthority.Issuer||recipient.Identity!=strikeAuthority.Receiver||recipient.Frame!=tick||
                            owner.State!=counted.Finish||stateEffects[0].State!=counted.Finish||targetFacts.HitPause!=0||
                            attackerActor.SingleTargetNativeId!=targetActor.NativeActorId||attackerActor.TargetHitIds is not {Count:1} strikeTargets||strikeTargets[0]!=counted.HitId||
                            step.Positive!.Effects.Any(e=>e.Kind=="targetlifeadd"||e.Kind=="targetbind"))
                            throw new InvalidOperationException("Unbound counted strike TargetState.");
                        recipient=recipientBank.PrepareCountedStrikeReceiver(recipient,issuerBank,counted,stateEffects[0]);
                        SourceLiveRouteActor TransferCounted(SourceLiveRouteActor actor)=>actor with{
                            Root=actor.Root with{State=recipient.State,PreviousState=recipient.PreviousState,Time=0},
                            Body=actor.Body with{OwnState=false,StateType=recipient.Execution.StateType}};
                        SourceActionFacts CountedFacts(SourceActionFacts f)=>f with{ThrowAuthority=peerAuthority with{State=recipient.State},OwnState=false};
                        if(seat==0){ra=ra with{Action=recipient};r=TransferCounted(r);rf=CountedFacts(rf);}
                        else{la=la with{Action=recipient};l=TransferCounted(l);lf=CountedFacts(lf);}
                    }
                    else if(transferred!=null&&issuerFacts.ThrowAuthority is {IsReceiver:false,DelayedCarry:{} delayed} orderedAuthority)
                    {
                        if(stateEffects.Length!=1||!issuerBank.OwnsThrowTargetState(stateEffects[0])||
                            stateEffects[0].State!=delayed.Initial||stateEffects[0].Values.GetValueOrDefault("id").AsInt!=delayed.HitId||
                            stateEffects[0].Values["value"].AsInt!=delayed.ReceiverEntry||recipient.State!=delayed.ReceiverEntry||
                            recipient.BorrowedStateOwner!=owner.Identity||owner.State!=delayed.Carry||
                            !step.Positive!.Transfers.Any(t=>t.From==delayed.Initial&&t.To==delayed.Carry)||
                            orderedAuthority.Issuer!=owner.Identity||orderedAuthority.Receiver!=recipient.Identity)
                            throw new InvalidOperationException("Unproved ordered delayed capture transfer.");
                    }
                    else if(stateEffects.Length==1&&stateEffects[0].Values.TryGetValue("id",out var targetId))
                    {
                        var selected=stateEffects[0];
                        if(!admitGroundReaction||transferred!=null||issuerFacts.ThrowAuthority!=null||targetFacts.ThrowAuthority!=null||
                            targetFacts.Reaction is not {Guarded:false}||attackerActor.SingleTargetNativeId!=targetActor.NativeActorId||
                            attackerActor.TargetHitIds is not {Count:1} idsForTransfer||idsForTransfer[0]!=targetId.AsInt||
                            recipient.Frame!=tick||recipient.BorrowedStateOwner is {} priorOwner&&priorOwner!=owner.Identity||
                            recipient.Execution.StateType!="A"&&!(targetFacts.Reaction is {Guarded:false} launchReaction&&(launchReaction.Fall&&launchReaction.FallFacts is {Valid:true}||launchReaction.NonFallingLaunch&&issuerBank.OwnsShakeThenGroundBorrowedLaunch(selected.Values["value"].AsInt))&&recipient.ReactionEntryPending&&recipient.Y==0&&
                                recipient.Execution.StateType is "S" or "C"&&recipient.State is 5000 or 5010&&
                                issuerBank.OwnsGroundBorrowedLaunch(selected.Values["value"].AsInt))||
                            !issuerBank.OwnsThrowTargetState(selected)||step.Positive!.Effects.Any(e=>e.Kind is "targetbind" or "targetlifeadd"))
                            throw new InvalidOperationException("Unbound ordered normal TargetState.");
                        try{recipient=recipientBank.PrepareBorrowedReception(recipient,issuerBank,selected.Values["value"].AsInt,allowSameOwnerRetarget:true,allowGroundLaunch:targetFacts.Reaction is {Guarded:false} launchFacts&&(launchFacts.Fall&&launchFacts.FallFacts is {Valid:true}||launchFacts.NonFallingLaunch&&issuerBank.OwnsShakeThenGroundBorrowedLaunch(selected.Values["value"].AsInt)));}
                        catch(ArgumentException e){throw new InvalidOperationException("Unproved normal TargetState transfer: "+e.Message,e);}
                        SourceLiveRouteActor TransferNormal(SourceLiveRouteActor actor)=>actor with{
                            Root=actor.Root with{State=recipient.State,PreviousState=recipient.PreviousState,Time=0},Body=actor.Body with{OwnState=false,StateType=recipient.Execution.StateType}};
                        if(seat==0){ra=ra with{Action=recipient};r=TransferNormal(r);rf=rf with{OwnState=false};}
                        else{la=la with{Action=recipient};l=TransferNormal(l);lf=lf with{OwnState=false};}
                    }
                    else
                    {
                    if(stateEffects.Length!=1||transferred!=null||issuerFacts.ThrowAuthority is not {IsReceiver:false} authority||
                        targetFacts.ThrowAuthority is not {IsReceiver:true} targetAuthority||authority.Issuer!=targetAuthority.Issuer||
                        authority.Receiver!=targetAuthority.Receiver||recipient.Identity!=authority.Receiver||owner.Identity!=authority.Issuer||
                        recipient.Frame!=tick||targetFacts.HitPause!=0||recipient.BorrowedStateOwner!=owner.Identity||
                        !issuerBank.OwnsThrowTargetState(stateEffects[0])||authority.DelayedCarry==null&&step.Positive!.Effects.Any(e=>e.Kind=="targetbind"||e.Kind=="targetlifeadd"&&!payBeforeTransfer))
                        throw new InvalidOperationException("Unbound ordered throw TargetState.");
                    if(authority.DelayedCarry is {} dp)
                    {
                        if(owner.State!=dp.Finish||stateEffects[0].State!=dp.Finish||targetAuthority.DelayedCarry!=dp)
                            throw new InvalidOperationException("Unproved delayed carry target phase.");
                        recipient=recipientBank.PrepareDelayedCarryReceiver(recipient,issuerBank,dp,stateEffects[0].Values["value"].AsInt);
                    }
                    else recipient=recipientBank.PrepareThrowTargetState(recipient,issuerBank,stateEffects[0],targetFacts.Reaction?.NonFallingCapture==true);
                    SourceLiveRouteActor Transfer(SourceLiveRouteActor actor)=>actor with{
                        Root=actor.Root with{State=recipient.State,PreviousState=recipient.PreviousState,Time=0},Body=actor.Body with{OwnState=false}};
                    SourceActionFacts Facts(SourceActionFacts f)=>f with{ThrowAuthority=targetAuthority with{State=recipient.State},OwnState=false};
                    if(seat==0){ra=ra with{Action=recipient};r=Transfer(r);rf=Facts(rf);}
                    else{la=la with{Action=recipient};l=Transfer(l);lf=Facts(lf);}
                    }
                }
                var bindToEffects=step.Positive?.Effects.Where(e=>e.Kind=="bindtotarget").ToArray()??[];
                if(bindToEffects.Length>0)
                {
                    var owner=step.After.Action;var boundTarget=seat==0?ra.Action:la.Action;
                    var issuerFacts=seat==0?lf:rf;var receiverFacts=seat==0?rf:lf;
                    var issuerBank=seat==0?left.Actions:right.Actions;
                    if(bindToEffects.Length!=1||issuerFacts.ThrowAuthority is not {IsReceiver:false,AsymmetricIssuer:true} authority||
                        receiverFacts.ThrowAuthority is not {IsReceiver:true} victimAuthority||
                        authority.Issuer!=victimAuthority.Issuer||authority.Receiver!=victimAuthority.Receiver||
                        owner.Identity!=authority.Issuer||boundTarget.Identity!=authority.Receiver||boundTarget.Frame!=tick||
                        boundTarget.BorrowedStateOwner!=owner.Identity||!issuerBank.OwnsThrowBindToTarget(bindToEffects[0])||
                        step.Positive!.Effects.Any(e=>e.Kind is "targetbind" or "targetstate" or "targetlifeadd")||
                        owner.VelocityX!=0||owner.VelocityY!=0||boundTarget.VelocityX!=0||boundTarget.VelocityY!=0)
                        throw new InvalidOperationException("Unbound ordered native BindToTarget.");
                    var v=bindToEffects[0].Values;
                    if(v["time"].AsInt!=1||owner.X!=boundTarget.X+boundTarget.Facing*v["x"].AsFloat||
                        owner.Y!=boundTarget.Y+v["y"].AsFloat||step.OrderedPosition!=(owner.X,owner.Y))
                        throw new InvalidOperationException("Unproved ordered native feet BindToTarget.");
                    // Its implicit one-tick TargetBind preserves the stationary
                    // recipient's position; the issuer already moved in order.
                    SourceLiveRouteActor Bound(SourceLiveRouteActor actor)=>actor with{Body=actor.Body with{
                        Unbound=false,ResolvedThrowBind=boundTarget.Execution.StateType=="S"}};
                    if(seat==0){r=Bound(r);rf=rf with{ThrowBoundThisFrame=true};}
                    else{l=Bound(l);lf=lf with{ThrowBoundThisFrame=true};}
                }
                var bindEffects=step.Positive?.Effects.Where(e=>e.Kind=="targetbind").ToArray()??[];
                if(bindEffects.Length==0&&currentFacts.ThrowAuthority is {IsReceiver:false,DelayedCarry:{} persistentPlan,PersistentCarryBind:{} persistent}&&
                    step.After.Action.State==persistentPlan.Carry)
                    bindEffects=[persistent];
                if(bindEffects.Length>0)
                {
                    var owner=step.After.Action;var boundTarget=seat==0?ra.Action:la.Action;
                    var issuerFacts=seat==0?lf:rf;var receiverFacts=seat==0?rf:lf;
                    var issuerBank=seat==0?left.Actions:right.Actions;
                    bool neutral=issuerFacts.NeutralHoldAuthority is {IsReceiver:false} hold&&receiverFacts.NeutralHoldAuthority is {IsReceiver:true} victimHold&&
                        hold==victimHold with{IsReceiver=false}&&owner.Identity==hold.Issuer&&boundTarget.Identity==hold.Receiver&&
                        owner.State==hold.Continuation&&boundTarget.State==hold.Hold&&boundTarget.BorrowedAnimation?.Owner==owner.Identity&&
                        owner.Y==0&&boundTarget.Y==0&&owner.VelocityX==0&&owner.VelocityY==0&&boundTarget.VelocityX==0&&boundTarget.VelocityY==0&&
                        issuerBank.BorrowedAirNeutralHoldContinuation(hold.Entry,hold.EntrySite,hold.EntryTarget)==hold.Continuation&&
                        attackerActor.SingleTargetNativeId==targetActor.NativeActorId&&attackerActor.TargetHitIds is {Count:1}&&
                        stateEffects.Length==0&&payments.Length==0&&bindToEffects.Length==0;
                    bool paired=issuerFacts.ThrowAuthority is {IsReceiver:false} authority&&receiverFacts.ThrowAuthority is {IsReceiver:true} victimAuthority&&
                        authority.Issuer==victimAuthority.Issuer&&authority.Receiver==victimAuthority.Receiver&&
                        owner.Identity==authority.Issuer&&boundTarget.Identity==authority.Receiver;
                    if((neutral?bindEffects.Length is <1 or >2:bindEffects.Length!=1)||(!neutral&&!paired)||boundTarget.Frame!=tick||
                        boundTarget.BorrowedStateOwner!=owner.Identity||bindEffects.Any(e=>!issuerBank.OwnsThrowBind(e)))
                        throw new InvalidOperationException("Unbound ordered throw TargetBind.");
                    // Native targetBind writes a single bindPos/time; a second
                    // authored one-tick controller on the same recipient replaces
                    // the first before the receiver runs. Preserve ordered effects.
                    if(neutral&&(bindEffects.Any(e=>e.Values["time"].AsInt!=1||e.Values["y"].AsFloat!=0||
                        Math.Abs(e.Values["x"].AsFloat)>4096||!float.IsFinite(e.Values["x"].AsFloat)||owner.State!=e.State)||
                        bindEffects.Length==2&&bindEffects[0].Site>=bindEffects[1].Site))
                        throw new InvalidOperationException("Unproved stationary neutral hold TargetBind.");
                    bool countedBind=issuerFacts.ThrowAuthority is {IsReceiver:false,CountedStrike:{} sourceCapture}&&
                        receiverFacts.ThrowAuthority is {IsReceiver:true,CountedStrike:{} victimCapture}&&sourceCapture==victimCapture&&
                        owner.State==sourceCapture.Finish&&boundTarget.State==sourceCapture.Hold&&boundTarget.Execution.StateType=="A"&&
                        owner.VelocityX==0&&owner.VelocityY==0&&boundTarget.VelocityX==0&&boundTarget.VelocityY==0&&
                        stateEffects.Length==0&&payments.Length==0&&bindToEffects.Length==0;
                    var v=bindEffects[^1].Values;float x=v["x"].AsFloat,y=v["y"].AsFloat;
                    bool indefinite=issuerFacts.ThrowAuthority?.DelayedCarry is {} carry&&v["time"].AsInt==-1&&owner.State==carry.Carry&&boundTarget.State==carry.ReceiverEntry;
                    if(v["time"].AsInt!=1&&!indefinite||!float.IsFinite(x)||!float.IsFinite(y)||Math.Abs(x)>4096||Math.Abs(y)>4096)
                        throw new InvalidOperationException("Unlinked TargetBind duration or position.");
                    boundTarget=boundTarget with{X=owner.X+owner.Facing*x,Y=owner.Y+y,
                        VelocityX=owner.VelocityX*owner.Facing*boundTarget.Facing,VelocityY=owner.VelocityY};
                    uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
                    SourceLiveRouteActor Bound(SourceLiveRouteActor actor)=>actor with{
                        Root=actor.Root with{PositionX=Bits(boundTarget.X),VelocityX=Bits(boundTarget.VelocityX)},
                        Body=actor.Body with{PositionY=boundTarget.Y,VelocityY=boundTarget.VelocityY,Unbound=false,
                            ResolvedThrowBind=(boundTarget.Execution.StateType=="S"||neutral||countedBind)&&owner.X==BitConverter.UInt32BitsToSingle(attackerActor.Root.PositionX)&&
                                owner.Y==attackerActor.Body.PositionY&&owner.Facing==attackerActor.Root.Facing}};
                    if(seat==0){ra=ra with{Action=boundTarget};r=Bound(r);rf=rf with{ThrowBoundThisFrame=true};}
                    else{la=la with{Action=boundTarget};l=Bound(l);lf=lf with{ThrowBoundThisFrame=true};}
                }
                if(!payBeforeTransfer)PayCaptured();
                rng=step.After.Action.Random??rng;staged=step.ExplodsAfterControllers??staged;
                changed|=step.ExplodsAfterControllers!=null;
            }
            var final=staged;
            if(helpers!=null)
            {
                (la,ra,helperState,rng,helperSteps,final)=helpers.Advance(la,ra,lf,rf,rng,final,changed,rootPoses:[first?.Positive?.Display,second?.Positive?.Display]);
                changed=true;
            }
            var committed=SourceRootExplodClock.Advance(final,tick,l,r,la.Action,ra.Action,SourceObjectPause.None,changed,helperState);
            return new(SourceUnifiedRootStatus.Advanced,new(la,ra,committed,rng){Helpers=helperState,HelperNoBarDisplay=helperSteps?.Any(s=>s.Presentation.HasFlag(SourceCandidateHelperPresentation.NoBarDisplay))==true},Left:first,Right:second){HelperSteps=helperSteps,ThrowPayment=throwPayment};
        }
        catch(SourceActionRefusedException e){return new(SourceUnifiedRootStatus.Refused,before,null,e.Message){RefusedPhase="helper/positive",RefusedLine=e.Issue.Line};}
        catch(InvalidOperationException e){return new(SourceUnifiedRootStatus.Refused,before,null,e.Message);}
    }
}

/// <summary>Versioned candidate checkpoint. FixedPoint raw values must not use default JSON deserialization.</summary>
public static class SourceUnifiedRootPairCheckpoint
{
    private sealed record Wire(int Format,SourceUnifiedRootPairCursor Cursor);
    private sealed class FixedRaw:JsonConverter<FixedPoint>
    {
        public override FixedPoint Read(ref Utf8JsonReader r,Type t,JsonSerializerOptions o)=>FixedPoint.FromRaw(r.GetInt64());
        public override void Write(Utf8JsonWriter w,FixedPoint x,JsonSerializerOptions o)=>w.WriteNumberValue(x.RawValue);
    }
    private static JsonSerializerOptions MakeOptions()
    {
        var o=new JsonSerializerOptions{UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
        o.Converters.Add(new FixedRaw());return o;
    }
    private static readonly JsonSerializerOptions Options=MakeOptions();
    private static void Validate(SourceUnifiedRootPairCursor state)
    {
        int tick=state.Left.Action.Frame;
        bool BoundAir(SourceActionCursor actor,SourceActionCursor peer)=>actor.BorrowedAnimation is not {} origin||
            origin.Owner==peer.Identity&&origin.Frame>=0&&origin.Frame<actor.Frame&&origin.Animation==actor.Animation&&
            origin.State>=0&&origin.Site>=0&&origin.Line>0&&actor.Execution.MoveType is "H" or "I"&&actor.ActiveHit==null&&actor.InheritedHit==null;
        if(!BoundAir(state.Left.Action,state.Right.Action)||!BoundAir(state.Right.Action,state.Left.Action))
            throw new ArgumentException("Unproved borrowed AIR checkpoint owner.");
        if(state.Left.Palette is <1 or >12||state.Right.Palette is <1 or >12||tick<0||state.Right.Action.Frame!=tick||state.Left.NativeActorId is not int l||state.Right.NativeActorId is not int r||l==r||
           state.Left.Attack is {} la&&!la.Valid||state.Right.Attack is {} ra&&!ra.Valid||
           state.Explods.ExternalFightFx?.Any(e=>e.NativeId!=(e.Seat==0?l:r)||e.ActionOwner!=(e.Seat==0?state.Left.Action.Identity:state.Right.Action.Identity)||e.Frame>=tick)==true||
           state.Explods.Instances.Any(e=>e.RootVisual is not {} v||e.Owner.RootId!=e.Owner.Seat||e.CreatedFrame>=tick||e.Time>tick-e.CreatedFrame||
             v.Helper!=null&&(v.NativeActorId==l||v.NativeActorId==r)||v.PeerAnchor&&v.PeerNativeActorId!=null&&v.PeerNativeActorId!=(e.Owner.Seat==0?r:l)||
             v.ActionOwner!=(e.Owner.Seat==0?state.Left.Action.Identity:state.Right.Action.Identity)||
             !SourceRootExplodClock.Owned(e,e.Owner.Seat==0?l:r,state.Helpers,tick-1)))
            throw new ArgumentException("Unproved root object checkpoint.");
        if(state.Helpers is {} helpers&&helpers.Instances.Any(h=>h.Cursor.Frame!=tick||h.Birth.RootNativeId!=(h.Birth.Seat==0?l:r)||
            h.Birth.NativeId==l||h.Birth.NativeId==r||h.Birth.ParentNativeId==(h.Birth.Seat==0?r:l)||h.Birth.ActionOwner!=(h.Birth.Seat==0?state.Left.Action.Identity:state.Right.Action.Identity)))
            throw new ArgumentException("Unproved helper checkpoint owner.");
        state.Random?.Validate();
    }
    public static byte[] Capture(SourceUnifiedRootPairCursor state){Validate(state);return JsonSerializer.SerializeToUtf8Bytes(new Wire(1,state),Options);}
    public static SourceUnifiedRootPairCursor Restore(byte[] wire)
    {
        if(wire.Length is <1 or >32*1024*1024)throw new ArgumentException("Invalid candidate checkpoint length.");
        try
        {
            var value=JsonSerializer.Deserialize<Wire>(wire,Options)??throw new ArgumentException("Missing candidate checkpoint.");
            if(value.Format!=1)throw new ArgumentException("Unsupported candidate checkpoint.");
            Validate(value.Cursor);return value.Cursor;
        }
        catch(JsonException e){throw new ArgumentException("Invalid candidate checkpoint.",e);}
    }
}

/// <summary>Single post-controller candidate clock, also usable when the host freezes root scans.
/// Receipts may be carried only from the current frame, not its previous finalized state.</summary>
public static class SourceRootExplodClock
{
    internal static bool Owned(SourceExplodInstance e,int rootNativeId,SourceRootHelpersState? helpers,int lastFrame)
    {
        if(e.RootVisual is not {} v)return false;
        if(e.Owner.HelperId is not int id)return v.Helper is null&&v.NativeActorId==rootNativeId;
        if(helpers is null||v.Helper is not {} owner||owner.InstanceId!=id||owner.RootNativeId!=rootNativeId||
            v.NativeActorId==rootNativeId||id>=helpers.NextInstanceId||v.NativeActorId>=helpers.NextNativeId)return false;
        var live=helpers.Instances.FirstOrDefault(h=>h.Birth.InstanceId==id);
        if(owner.RetiredFrame is int retired)return live is null&&!helpers.Instances.Any(h=>h.Birth.NativeId==v.NativeActorId)&&retired<=lastFrame&&retired>=e.CreatedFrame;
        return live!=null&&live.Birth.NativeId==v.NativeActorId&&live.Birth.Seat==e.Owner.Seat&&
            live.Birth.RootNativeId==rootNativeId&&live.Birth.CreatedFrame==owner.BirthFrame&&
            live.Birth.ActionOwner==v.ActionOwner&&live.Birth.Archive==v.Archive;
    }
    public static SourceExplodsState Advance(SourceExplodsState staged,int tick,SourceLiveRouteActor l,SourceLiveRouteActor r,
        SourceActionCursor la,SourceActionCursor ra,SourceObjectPause pause,bool currentFrameRemovals=false,SourceRootHelpersState? helpers=null)
    {
        if((pause&~(SourceObjectPause.Hitstop|SourceObjectPause.Scripted|SourceObjectPause.Super|SourceObjectPause.MaxActivation))!=0||tick<0||l.Seat!=0||r.Seat!=1||l.BoundaryTick!=tick||r.BoundaryTick!=tick||l.NativeActorId is not int lid||r.NativeActorId is not int rid||lid==rid||
           l.Root.Owner!=la.Identity||r.Root.Owner!=ra.Identity||
           la.Frame<tick||la.Frame>tick+1||ra.Frame<tick||ra.Frame>tick+1)
            throw new InvalidOperationException("Mixed root effect clock boundary.");
        var roots=new[]{l,r};var after=new[]{la,ra};
        if(staged.ExternalFightFx?.Any(e=>e.Frame>tick||e.NativeId!=roots[e.Seat].NativeActorId||e.Archive!=roots[e.Seat].Archive||e.ActionOwner!=roots[e.Seat].Root.Owner||
            e.DefinitionOwner!=null&&(e.DefinitionOwner!=roots[1-e.Seat].Root.Owner||e.DefinitionArchive!=roots[1-e.Seat].Archive))==true)
            throw new InvalidOperationException("Unproved common fightfx owner.");
        foreach(var e in staged.Instances)
        {
            var actor=roots[e.Owner.Seat];var v=e.RootVisual;
            if(v is null||e.Owner.RootId!=actor.Seat||v.Helper!=null&&(v.NativeActorId==lid||v.NativeActorId==rid)||v.PeerAnchor&&v.PeerNativeActorId!=null&&v.PeerNativeActorId!=roots[1-e.Owner.Seat].NativeActorId||!Owned(e,actor.NativeActorId!.Value,helpers,tick)||
               v.Archive!=actor.Archive||v.ActionOwner!=actor.Root.Owner||e.CreatedFrame>tick||e.Time>tick-e.CreatedFrame||
               e.HeldProgress is {} h&&(h.LastAdvanceFrame>=tick||h.LastAdvanceFrame<e.CreatedFrame-1||h.SkippedBeforeAdvance<0||
                  (long)h.LastAdvanceFrame-e.CreatedFrame+1-h.SkippedBeforeAdvance!=e.Time))
                throw new InvalidOperationException("Unproved candidate effect clock or owner.");
        }
        var frame=new SourceExplodFrame(staged,preserveRemovals:currentFrameRemovals);
        return frame.CommitCandidate(tick,pause,roots,after,helpers);
    }
}
