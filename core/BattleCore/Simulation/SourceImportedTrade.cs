using System.Text.Json;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Simulation;

public sealed record SourceImportedTradeProof(byte[] EntryCheckpoint,SourceImportedRoundInput Input,
    SourceImportedPaidContact LeftAttack,SourceImportedPaidContact RightAttack)
{
    internal void Validate(SourceImportedRoundContinuity ledger,SourceImportedRoundCursor cursor)
    {
        if(EntryCheckpoint is not {Length:>0 and <=4000000}||LeftAttack==null||RightAttack==null||
            LeftAttack.Receipt==null||RightAttack.Receipt==null||Input.Frame<1||Input.Frame>=cursor.Left.Action.Frame||
            LeftAttack.Receipt.AttackerSeat!=0||RightAttack.Receipt.AttackerSeat!=1||
            LeftAttack.Receipt.Frame!=Input.Frame||RightAttack.Receipt.Frame!=Input.Frame||
            LeftAttack.Receipt.Priority!=RightAttack.Receipt.Priority||LeftAttack.ComboHit||RightAttack.ComboHit||
            !cursor.AirborneMovement||(LeftAttack.Receipt.MeterDamage==null)!=(RightAttack.Receipt.MeterDamage==null)||cursor.Meters!=null&&LeftAttack.Receipt.MeterDamage==null)
            throw new ArgumentException("Invalid simultaneous trade provenance.");
        if(cursor.Left.Action.Frame==Input.Frame+1)
        {
            if(cursor.Trade==null||ledger.TradeProof!=this||ledger.Paid.Any(p=>p.Receipt.Frame>=Input.Frame))throw new ArgumentException("Premature simultaneous trade payment.");
        }
        else if(!ledger.Paid.Where(p=>p.Receipt.Frame==Input.Frame).SequenceEqual(new[]{LeftAttack,RightAttack}))
            throw new ArgumentException("Missing simultaneous trade payment pair.");
    }
}

public sealed record SourceImportedTrade(SourceImportedGroundExchange LeftAttack,SourceImportedGroundExchange RightAttack)
{
    internal SourceImportedGroundExchange Incoming(int seat)=>seat==0?RightAttack:LeftAttack;
    internal SourceImportedGroundExchange Outgoing(int seat)=>seat==0?LeftAttack:RightAttack;
    internal void Validate(SourceImportedRoundCursor cursor)
    {
        if(cursor.Ground!=null||cursor.ThrowCapture!=null||cursor.Pause!=null||cursor.Continuity?.TradeProof is not {} proof||
            cursor.Projectiles!=null||LeftAttack==null||RightAttack==null)
            throw new ArgumentException("Invalid paired ordinary reception.");
        int elapsed=cursor.Left.Action.Frame-proof.Input.Frame-1;
        for(int seat=0;seat<2;seat++)
        {
            var g=Outgoing(seat);var r=g.Receipt;
            var a=seat==0?cursor.Left.Action:cursor.Right.Action;
            var d=seat==0?cursor.Right.Action:cursor.Left.Action;
            var entry=seat==0?proof.LeftAttack:proof.RightAttack;
            var expectedShake=Math.Max(0,r.ReceiverShake-elapsed);
            var expectedHit=Math.Max(-1,r.HitTime-Math.Max(0,elapsed-Math.Max(0,r.ReceiverShake-1)));
            if(r.AttackerSeat!=seat||r.ReceiverSeat!=1-seat||r.AttackerOwner!=a.Identity||r.ReceiverOwner!=d.Identity||
                !SourceImportedGroundExchange.OwnReceiptDomains(r)||r.Guarded||r.Fall||r.YVelocity!=0||r.XAcceleration!=0||
                r.ProjectileInstance!=null||r.Helper!=null||r.ReceiverState is not (5000 or 5010)||r.ReceiverLifeAfter<=0||
                g.AttackerFreeze!=0||g.CornerPush!=null||g.ScriptedFreezeTicks!=0||g.ComboHit||
                SourceImportedPaidContact.From(g,entry.TargetActorId)!=entry||elapsed<0||g.Paid!=(elapsed>0)||
                g.ContactAge!=cursor.Continuity.Contact(seat).Hit||!g.Reaction.Valid||g.Reaction.ShakeTime!=expectedShake||
                g.Reaction.HitTime!=expectedHit||g.Reaction.Damage!=(g.Paid?0:r.Damage)||
                g.Reaction.AnimType!=r.AnimType||g.Reaction.GroundType!=r.GroundType||g.Reaction.Guarded||g.Reaction.Fall||
                g.Reaction.XVelocity!=r.XVelocity||g.Reaction.YVelocity!=r.YVelocity||g.Reaction.YAcceleration!=r.YAcceleration||
                g.Reaction.XAcceleration!=r.XAcceleration||g.Reaction.ControlTime!=r.ControlTime||g.Reaction.SlideTime!=r.SlideTime||
                g.Reaction.AirType!=0||g.Reaction.FallFacts!=null||g.Recovered!=g.Complete(d)||!g.Paid&&!d.ReactionEntryPending||
                g.Paid&&d.ReactionEntryPending||!g.Recovered&&d.Execution.MoveType!="H")
                throw new ArgumentException("Unproved simultaneous reaction clock or receipt.");
        }
    }
}

public sealed partial class SourceImportedRoundProgram
{
    private static byte[] TradeChainKey(byte[] previous,SourceImportedTradeProof proof,IReadOnlyList<SourceImportedPaidContact> priorPaid)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(previous);hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(proof));
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(priorPaid));return hash.GetHashAndReset();
    }
    private static SourceImportedPaidContact[] TradePaymentsBefore(SourceImportedRoundContinuity ledger,SourceImportedTradeProof proof)
        =>ledger.Paid.Where(p=>p.Receipt.Frame<proof.Input.Frame).ToArray();
    private bool BoundTradeHistory(SourceImportedRoundContinuity ledger)
    {
        var history=ledger.TradeHistory;
        byte[] key=[];
        for(int i=0;i<history.Count;i++)
        {
            var proof=history[i];var priorPaid=TradePaymentsBefore(ledger,proof);key=TradeChainKey(key,proof,priorPaid);
            lock(_verifiedTradeProofs)if(_verifiedTradeProofs.Any(x=>x.AsSpan().SequenceEqual(key)))continue;
            try
            {
                var entry=SourceImportedRoundCheckpoint.RestoreTradeEntry(proof.EntryCheckpoint,history.Take(i).ToArray());
                if(entry.Trade!=null||entry.Left.Action.Frame!=proof.Input.Frame||
                    !(entry.Continuity?.Paid??[]).SequenceEqual(priorPaid))return false;
                var step=proof.LeftAttack.Receipt.MeterDamage!=null?StepMeteredCombat(entry,proof.Input):StepAirCombat(entry,proof.Input);
                if(step.Status!=SourceImportedRoundStatus.Advanced||step.After.Trade==null||step.After.Continuity is not {} after||
                    after.TradeHistory.Count!=i+1||!JsonSerializer.SerializeToUtf8Bytes(after.TradeProof).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(proof)))return false;
                RememberTradeKey(key);
            }
            catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException){return false;}
        }
        return true;
    }

    private void RememberTradeHistory(SourceImportedRoundContinuity ledger)
    {
        byte[] key=[];
        foreach(var proof in ledger.TradeHistory){key=TradeChainKey(key,proof,TradePaymentsBefore(ledger,proof));RememberTradeKey(key);}
    }
    private void RememberTradeKey(byte[] key)
    {
        lock(_verifiedTradeProofs)
        {
            if(!_verifiedTradeProofs.Any(x=>x.AsSpan().SequenceEqual(key)))_verifiedTradeProofs.Add(key);
            if(_verifiedTradeProofs.Count>64)_verifiedTradeProofs.RemoveAt(0);
        }
    }

    private SourceImportedRoundStep TryBeginTrade(SourceImportedRoundCursor before,SourceImportedRoundInput input,
        IReadOnlyList<SourceImportedContact> contacts,SourceUnifiedRootPairCursor next,IReadOnlyList<SourceCandidateHitBySlot>?[] masks,
        SourceImportedRoundContinuity continuity,SourceImportedContact[] candidates,SourceImportedContactDecision[] decisions,bool metered,SourceUnifiedRootPairStep staged,SourceImportedProjectileState? projectiles)
    {
        SourceImportedRoundStep Stop(string why)=>new(SourceImportedRoundStatus.ContactPending,before,contacts,why){Decisions=decisions};
        if(before.Meters is {} m&&(m.Left.InputLocked||m.Right.InputLocked)||!before.AirborneMovement||before.Ground is {Recovered:false} or {AttackerFreeze:>0}||before.Pause!=null||before.Projectiles!=null||projectiles!=null||staged.HelperSteps?.Count>0||
            staged.Left?.Negative?.Pause!=null||staged.Right?.Negative?.Pause!=null||
            new[]{staged.Left!.Positive!,staged.Right!.Positive!}.Any(a=>a.Effects.Any(e=>e.Kind=="pause"))||
            continuity.TradeHistory.Count>=SourceImportedRoundContinuity.TradeProofLimit||continuity.GuardPointProof!=null||continuity.CompletedThrowTimeline!=null||
            continuity.ThrowPayments!=null||continuity.Reversals!=null||next.Helpers?.Instances.Count!=0||
            next.Explods.Instances.Any(e=>e.RootVisual is {PeerAnchor:true} or {InitialBindTime:>0})||next.Explods.ExternalFightFx?.Count>0)
            return Stop("Unlinked simultaneous trade host operands.");
        var roots=new[]{next.Left,next.Right};
        try
        {
            var ordered=candidates.Select((c,i)=>(Contact:c,Receipt:decisions[i].Receipt!)).OrderBy(x=>x.Contact.AttackerSeat).ToArray();
            if(ordered.Length!=2||ordered[0].Contact.AttackerSeat!=0||ordered[1].Contact.AttackerSeat!=1)return Stop("Unbound dual contact.");
            SourceImportedGroundExchange Prepare(int seat)
            {
                var (contact,receipt)=ordered[seat];var attacker=roots[seat].Action;
                return new(receipt,new(receipt.ReceiverShake,receipt.HitTime,receipt.SlideTime,receipt.ControlTime,
                    receipt.Damage,receipt.AnimType,receipt.GroundType,receipt.XVelocity,receipt.YVelocity,receipt.XAcceleration,receipt.YAcceleration,false,false),
                    0,1,contact.Activation.State,contact.Activation.Site,contact.Activation.Time,attacker.Execution.StartedFrame,false,false);
            }
            var trade=new SourceImportedTrade(Prepare(0),Prepare(1));
            var proof=new SourceImportedTradeProof(SourceImportedRoundCheckpoint.CaptureTradeEntry(before),input,
                SourceImportedPaidContact.From(trade.LeftAttack,ActorId(1)),SourceImportedPaidContact.From(trade.RightAttack,ActorId(0)));
            SourceUnifiedRootCursor Receive(int seat)
            {
                var root=roots[seat];
                var prepared=_programs[seat].Actions.PrepareGroundReception(root.Action,trade.Incoming(seat).Receipt.ReceiverState,
                    priorityDefeated:root.Action.ActiveHit);
                return root with{Action=prepared};
            }
            next=next with{Left=Receive(0),Right=Receive(1)};
            var ledger=continuity.WithContact(0,new(1,0,0)).WithContact(1,new(1,0,0)).WithTrade(proof);
            var after=before with{Pair=next,Meters=null,LeftHitBy=masks[0],RightHitBy=masks[1],Ground=null,Continuity=ledger,Trade=trade,
                Guard=new(new(false,false,Back(input.Left,next.Left.Action.Facing)),new(false,false,Back(input.Right,next.Right.Action.Facing)))};
            after.Validate();
            RememberTradeHistory(ledger);
            return new(SourceImportedRoundStatus.Advanced,after,contacts){Decisions=decisions,ReactionVisuals=TradeVisuals(staged)};
        }
        catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException){return Stop(e.Message);}
    }

    private SourceImportedRoundStep AdvanceTradeFrame(SourceImportedRoundCursor before,SourceImportedRoundInput input)
    {
        SourceImportedRoundStep Stop(string why,SourceImportedRoundStatus status=SourceImportedRoundStatus.ContactPending)=>new(status,before,[],why);
        var trade=before.Trade!;var ledger=before.Continuity!;
        var roots=new[]{before.Left,before.Right};
        if(input.Left!=SourceCommandKeys.None&&trade.Incoming(0).Recovered||input.Right!=SourceCommandKeys.None&&trade.Incoming(1).Recovered)
            return Stop("Unlinked input after unilateral trade recovery.");
        SourceImportedGroundExchange? Incoming(int seat)=>trade.Incoming(seat).Recovered?null:trade.Incoming(seat);
        SourceLiveRouteActor ActorAt(int seat)=>Actor(seat,roots[seat],before.Pair.Explods,Incoming(seat),before.Guard!.At(seat),ledger);
        SourceCommandSample InputAt(int seat,SourceCommandKeys keys)=>Sample(seat,keys,roots[seat].Action.Facing,Incoming(seat),ledger,input.Frame);
        SourceActionFacts Host(int seat)=>LiveFacts(seat,before with{Ground=Incoming(seat)},new(false,Back(seat==0?input.Left:input.Right,roots[seat].Action.Facing))) with{AirAwareGroundGuard=true};
        try
        {
            var step=_pair.Step(before.Pair,ActorAt(0),ActorAt(1),InputAt(0,input.Left),InputAt(1,input.Right),Host(0),Host(1),admitGroundReaction:true);
            if(step.Status!=SourceUnifiedRootStatus.Advanced)return Stop($"trade seat {step.RefusedSeat}, {step.RefusedPhase}:{step.RefusedLine}: {step.Reason}",SourceImportedRoundStatus.SourceRefused);
            var acts=new[]{step.Left!.Positive!,step.Right!.Positive!};var next=step.After;
            if(acts.Any(a=>a.Destroyed||a.After.ActiveHit!=null||a.After.ActiveReversal!=null||a.After.BorrowedStateOwner!=null||
                a.After.Execution.StateType is not ("S" or "C")||a.After.Execution.MoveType is not ("H" or "I")||a.After.Y!=0||
                a.Effects.Any(e=>e.Kind is "projectile" or "pause"))||next.Helpers?.Instances.Count!=0||step.HelperSteps?.Count>0||step.Left?.Negative?.Pause!=null||step.Right?.Negative?.Pause!=null||
                next.Explods.ExternalFightFx?.Count>0||next.Explods.Instances.Any(e=>e.RootVisual is {PeerAnchor:true} or {InitialBindTime:>0}))
                return Stop("Unlinked source movement during simultaneous trade.");
            if(!trade.LeftAttack.Paid)
            {
                if(acts.Any(a=>a.After.Execution.MoveType!="H"))return Stop("Simultaneous receiver exited before payment.");
                ledger=ledger.Pay(trade.LeftAttack,ActorId(1)).Pay(trade.RightAttack,ActorId(0));
                SourceUnifiedRootCursor Pay(int seat,SourceUnifiedRootCursor root)
                {
                    var give=trade.Incoming(seat).Receipt;var get=trade.Outgoing(seat).Receipt;
                    int add=checked(give.ReceiverPowerAfter-give.ReceiverPowerBefore+get.AttackerPowerAfter-get.AttackerPowerBefore);
                    return root with{Action=root.Action with{Power=Math.Min(root.Action.PowerMax,checked(root.Action.Power+add))}};
                }
                next=next with{Left=Pay(0,next.Left),Right=Pay(1,next.Right)};
            }
            for(int seat=0;seat<2;seat++)
            {
                var c=acts[seat].Contact;int Inc(int age)=>age>0?checked(age+1):0;
                ledger=ledger.WithContact(seat,new(Inc(c.Hit),Inc(c.Guarded),Inc(c.Reversed)));
            }
            var positions=PushGround(acts,true);
            next=next with{Left=next.Left with{Action=next.Left.Action with{X=positions[0]}},Right=next.Right with{Action=next.Right.Action with{X=positions[1]}}};
            SourceImportedGroundExchange Advance(int seat)
            {
                var g=trade.Outgoing(seat);var d=seat==0?next.Right.Action:next.Left.Action;var react=g.Reaction;
                int shake=d.Execution.MoveType=="H"?Math.Max(0,react.ShakeTime-1):0;
                int hit=shake<=0?Math.Max(-1,react.HitTime-1):react.HitTime;
                return g with{Paid=true,Reaction=react with{Damage=0,ShakeTime=shake,HitTime=hit},ContactAge=ledger.Contact(seat).Hit,
                    Recovered=g.Recovered||g.Complete(d)};
            }
            var updated=new SourceImportedTrade(Advance(0),Advance(1));
            IReadOnlyList<SourceCandidateHitBySlot>? Mask(int seat)
            {
                var root=seat==0?step.Left!:step.Right!;
                var effects=(root.Negative?.HitByWrites??[]).Concat(root.Selection?.HitByWrites??[]).Concat(root.Positive!.Effects);
                return SourceCandidateHitBySlot.Advance(seat==0?before.LeftHitBy:before.RightHitBy,effects);
            }
            var after=before with{Pair=next,Meters=null,Continuity=ledger,Trade=updated.LeftAttack.Recovered&&updated.RightAttack.Recovered?null:updated,
                LeftHitBy=Mask(0),RightHitBy=Mask(1),Guard=new(new(false,false,Back(input.Left,next.Left.Action.Facing)),new(false,false,Back(input.Right,next.Right.Action.Facing)))};
            after.Validate();
            return new(SourceImportedRoundStatus.Advanced,after,[]){ReactionVisuals=TradeVisuals(step)};
        }
        catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException){return Stop(e.Message);}
    }
    private IReadOnlyList<SourceImportedReactionVisual>? TradeVisuals(SourceUnifiedRootPairStep step)
    {
        var visuals=(step.Left!.Negative?.ReactionVisuals??[]).Select(e=>new SourceImportedReactionVisual(0,e))
            .Concat((step.Right!.Negative?.ReactionVisuals??[]).Select(e=>new SourceImportedReactionVisual(1,e)))
            .Concat(new[]{step.Left.Positive!,step.Right.Positive!}.SelectMany((act,seat)=>act.Effects
                .Where(e=>e.Kind is "gamemakeanim" or "fallenvshake" or "groundimpactfx" or "palfx" or "recoveryimpactfx" or "envshake")
                .Select(e=>new SourceImportedReactionVisual(seat,e){SourceOwner=e.Kind=="envshake"?_programs[1-seat].Actions.Identity:null}))).ToArray();
        return visuals.Length==0?null:visuals;
    }

}
