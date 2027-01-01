using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.Simulation;

/// <summary>An already paid native target contact, retained independently of the current reaction.</summary>
public sealed record SourceImportedPaidContact(SourceImportedContactReceipt Receipt,int ActivationSite,int ActivationTime,int ActivationStarted,bool ComboHit,int TargetActorId)
{
    internal static SourceImportedPaidContact From(SourceImportedGroundExchange g,int targetActorId)
        =>new(g.Receipt,g.ActivationSite,g.ActivationTime,g.ActivationStarted,g.ComboHit,targetActorId);
    internal bool SameActivation(int seat,int targetActorId,SourceActionCursor actor,SourceActionEffect effect)
        =>Receipt.ProjectileInstance==null&&Receipt.Helper==null&&TargetActorId==targetActorId&&Receipt.AttackerSeat==seat&&Receipt.ReceiverSeat==1-seat&&Receipt.AttackerState==effect.State&&
          ActivationSite==effect.Site&&ActivationTime==effect.Time&&ActivationStarted==actor.Execution.StartedFrame;
}

/// <summary>Bounded persistent payment and per-root contact history for the opt-in continuous host.
/// A new HitDef activation can hit the same target; overlapping boxes of an existing activation cannot.</summary>
public sealed record SourceImportedRoundContinuity(int InitialLeftLife,int InitialRightLife,
    IReadOnlyList<SourceImportedPaidContact> Paid,SourceActionContact LeftContact,SourceActionContact RightContact)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedReversalReceipt>? Reversals {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceThrowLifePayment>? ThrowPayments {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceImportedThrowTimeline? CompletedThrowTimeline {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedThrowTimeline>? PreviousCompletedThrowTimelines {get;init;}
    internal const int ThrowProofLimit=32;
    internal const int ThrowEntryBytesLimit=24*1024*1024;
    [System.Text.Json.Serialization.JsonIgnore] internal IReadOnlyList<SourceImportedThrowTimeline> CompletedThrows=>CompletedThrowTimeline==null?[]:[..(PreviousCompletedThrowTimelines??[]),CompletedThrowTimeline];
    internal SourceImportedRoundContinuity WithCompletedThrow(SourceImportedThrowTimeline next)
    {
        if(AllProofCount>=ThrowProofLimit||next.EntryCheckpoint.Length>4000000||
            AllProofBytes+next.EntryCheckpoint.Length>ThrowEntryBytesLimit)
            throw new ArgumentException("Completed throw proof budget reached.");
        return this with{PreviousCompletedThrowTimelines=CompletedThrowTimeline==null?null:CompletedThrows,CompletedThrowTimeline=next};
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceImportedTradeProof? TradeProof {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceImportedGuardPointProof? GuardPointProof {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedGuardPointProof>? PreviousGuardPointProofs {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedTradeProof>? PreviousTradeProofs {get;init;}
    internal const int TradeProofLimit=32;
    internal const int TradeEntryBytesLimit=24*1024*1024;
    [System.Text.Json.Serialization.JsonIgnore] internal IReadOnlyList<SourceImportedTradeProof> TradeHistory=>TradeProof==null?[]:[..(PreviousTradeProofs??[]),TradeProof];
    [System.Text.Json.Serialization.JsonIgnore] internal int MixedProofCount=>TradeHistory.Count+GuardPointHistory.Count;
    [System.Text.Json.Serialization.JsonIgnore] internal int AllProofCount=>MixedProofCount+CompletedThrows.Count;
    [System.Text.Json.Serialization.JsonIgnore] internal long AllProofBytes=>MixedProofBytes+CompletedThrows.Sum(t=>(long)t.EntryCheckpoint.Length);
    [System.Text.Json.Serialization.JsonIgnore] internal long MixedProofBytes=>TradeHistory.Sum(g=>(long)g.EntryCheckpoint.Length)+GuardPointHistory.Sum(g=>(long)g.EntryCheckpoint.Length);
    internal SourceImportedRoundContinuity WithTrade(SourceImportedTradeProof next)
    {
        if(AllProofCount>=TradeProofLimit||next.EntryCheckpoint.Length>4000000||
            AllProofBytes+next.EntryCheckpoint.Length>TradeEntryBytesLimit)
            throw new ArgumentException("Trade proof budget reached.");
        return this with{PreviousTradeProofs=TradeProof==null?null:TradeHistory,TradeProof=next};
    }
    internal const int GuardPointProofLimit=32;
    internal const int GuardPointEntryBytesLimit=24*1024*1024;
    [System.Text.Json.Serialization.JsonIgnore] internal IReadOnlyList<SourceImportedGuardPointProof> GuardPointHistory=>GuardPointProof==null?[]:[..(PreviousGuardPointProofs??[]),GuardPointProof];
    internal SourceImportedRoundContinuity WithGuardPoint(SourceImportedGuardPointProof next)
    {
        if(AllProofCount>=GuardPointProofLimit||next.EntryCheckpoint.Length>4000000||
            AllProofBytes+next.EntryCheckpoint.Length>GuardPointEntryBytesLimit)
            throw new ArgumentException("Guard point proof budget reached.");
        return this with{PreviousGuardPointProofs=GuardPointProof==null?null:GuardPointHistory,GuardPointProof=next};
    }

    internal SourceImportedRoundContinuity PayThrow(SourceThrowLifePayment payment)
        =>this with{ThrowPayments=(ThrowPayments??[]).Append(payment).ToArray()};
    internal int Freeze(int seat,int frame)=>Math.Max(Reversals?.LastOrDefault()?.Freeze(seat,frame)??0,GuardPointProof?.Freeze(seat,frame)??0);
    [System.Text.Json.Serialization.JsonIgnore] public int? WinnerSeat=>Life(0)==0?1:Life(1)==0?0:null;
    public int Life(int seat)
    {
        var thrown=ThrowPayments?.LastOrDefault(p=>1-p.IssuerSeat==seat);
        for(int i=Paid.Count-1;i>=0;i--)if(Paid[i].Receipt.ReceiverSeat==seat)
            return thrown!=null&&thrown.Frame>Paid[i].Receipt.Frame?thrown.LifeAfter:Paid[i].Receipt.ReceiverLifeAfter;
        if(thrown!=null)return thrown.LifeAfter;
        return seat==0?InitialLeftLife:InitialRightLife;
    }
    public SourceActionContact Contact(int seat)=>seat==0?LeftContact:RightContact;
    public int ReceivedHitCount(int seat,SourceImportedGroundExchange? current=null)
    {
        int count=0;
        foreach(var entry in Paid)
            if(entry.Receipt.ReceiverSeat==seat&&!entry.Receipt.Guarded)count=entry.ComboHit?checked(count+entry.Receipt.HitCountContribution):entry.Receipt.HitCountContribution;
        if(current is {Paid:false}&&current.Receipt.ReceiverSeat==seat&&!current.Receipt.Guarded)
            count=current.ComboHit?checked(count+current.Receipt.HitCountContribution):current.Receipt.HitCountContribution;
        return count;
    }
    internal SourceImportedRoundContinuity WithContact(int seat,SourceActionContact contact)
        =>seat==0?this with{LeftContact=contact}:this with{RightContact=contact};
    internal SourceImportedRoundContinuity Pay(SourceImportedGroundExchange g,int targetActorId)
        =>this with{Paid=Paid.Append(SourceImportedPaidContact.From(g,targetActorId)).ToArray()};
    internal bool Consumed(int seat,int targetActorId,SourceActionCursor actor,SourceActionEffect effect,SourceImportedGroundExchange? ground)
        =>ground?.SameActivation(seat,actor,effect)==true||Reversals?.Any(r=>r.CounterSeat!=seat&&r.TargetStarted==actor.Execution.StartedFrame&&r.Target.State==effect.State&&r.Target.Site==effect.Site&&r.Target.Time==effect.Time)==true||Paid.Any(e=>e.SameActivation(seat,targetActorId,actor,effect));
    internal bool ConsumedHelper(SourceRootHelperBirth helper,SourceActionCursor actor,SourceActionEffect effect,SourceImportedGroundExchange? ground)
        =>ground is {} g&&g.Receipt.Helper==helper&&g.ActivationStarted==actor.Execution.StartedFrame&&g.ActivationSite==effect.Site&&g.ActivationTime==effect.Time||
          Paid.Any(p=>p.Receipt.Helper==helper&&p.Receipt.AttackerState==effect.State&&p.ActivationStarted==actor.Execution.StartedFrame&&p.ActivationSite==effect.Site&&p.ActivationTime==effect.Time);
    internal void Validate(SourceImportedRoundCursor cursor)
    {
        static bool Good(SourceActionContact x,int frame)=>x.Hit>=0&&x.Guarded>=0&&x.Reversed>=0&&
            x.Hit<=frame&&x.Guarded<=frame&&x.Reversed<=frame&&new[]{x.Hit,x.Guarded,x.Reversed}.Count(v=>v>0)<=1;
        int frame=cursor.Left.Action.Frame;
        if(InitialLeftLife<=0||InitialRightLife<=0||Paid==null||Paid.Count>1024||
            !Good(LeftContact,frame)||!Good(RightContact,frame)||
            cursor.Ground==null&&cursor.ThrowCapture==null&&cursor.Trade==null&&(cursor.Left.Action.Execution.MoveType=="H"||cursor.Right.Action.Execution.MoveType=="H"))
            throw new ArgumentException("Invalid continuous round history.");
        var gpHistory=GuardPointHistory;
        if(PreviousGuardPointProofs!=null&&(GuardPointProof==null||PreviousGuardPointProofs.Count==0)||gpHistory.Count>GuardPointProofLimit||
            gpHistory.Any(g=>g?.EntryCheckpoint==null)||gpHistory.Sum(g=>(long)g.EntryCheckpoint.Length)>GuardPointEntryBytesLimit||gpHistory.Zip(gpHistory.Skip(1)).Any(x=>x.First.Input.Frame>=x.Second.Input.Frame||
                x.First.Freeze(0,x.Second.Input.Frame)>0||x.First.Freeze(1,x.Second.Input.Frame)>0))
            throw new ArgumentException("Invalid guard point history.");
        foreach(var gp in gpHistory)gp.Validate(this,cursor);
        var gpPayments=Paid.Where(p=>p?.Receipt is {GuardPoint:true} or {RetainedGuardPoint:true}).ToList();
        if(cursor.Ground is {Paid:false,Receipt.GuardPoint:true} pendingGp)
            gpPayments.Add(SourceImportedPaidContact.From(pendingGp,(pendingGp.Receipt.ReceiverSeat==0?cursor.Left.NativeActorId:cursor.Right.NativeActorId)??throw new ArgumentException("Missing GP receiver ID.")));
        if(!gpPayments.SequenceEqual(gpHistory.Select(g=>g.Payment)))throw new ArgumentException("Missing or mismatched guard point proof.");
        var tradeHistory=TradeHistory;
        if(PreviousTradeProofs!=null&&(TradeProof==null||PreviousTradeProofs.Count==0)||tradeHistory.Count>TradeProofLimit||
            tradeHistory.Any(t=>t?.EntryCheckpoint==null)||tradeHistory.Sum(t=>(long)t.EntryCheckpoint.Length)>TradeEntryBytesLimit||
            tradeHistory.Zip(tradeHistory.Skip(1)).Any(x=>x.First.Input.Frame>=x.Second.Input.Frame)||
            cursor.Trade!=null&&TradeProof==null)
            throw new ArgumentException("Invalid simultaneous trade history.");
        if(MixedProofCount>TradeProofLimit||MixedProofBytes>TradeEntryBytesLimit||
            gpHistory.Select(g=>g.Input.Frame).Intersect(tradeHistory.Select(t=>t.Input.Frame)).Any()||
            tradeHistory.Any(t=>gpHistory.Any(g=>g.Input.Frame<t.Input.Frame&&(g.Freeze(0,t.Input.Frame)>0||g.Freeze(1,t.Input.Frame)>0))))
            throw new ArgumentException("Inconsistent mixed proof history.");
        foreach(var proof in tradeHistory)proof.Validate(this,cursor);
        int[] life=[InitialLeftLife,InitialRightLife];
        int[] hitCount=[0,0];
        int last=-1;SourceImportedContactReceipt? prior=null;
        var seen=new HashSet<(int,int,int,int,int,int)>();
        var projectilePayments=new HashSet<int>();
        var roots=new[]{cursor.Left.Action,cursor.Right.Action};
        var ids=new[]{cursor.Left.NativeActorId,cursor.Right.NativeActorId};
        if(Reversals is {} reversals)
        {
            if(!cursor.AirborneMovement||reversals.Count is <1 or >1024||
                reversals.Any(r=>r==null||!r.Valid||r.Frame>=frame||r.CounterOwner!=roots[r.CounterSeat].Identity||r.TargetOwner!=roots[1-r.CounterSeat].Identity||
                    !SourceImportedReversalReceipt.Matches(r.Counter,r.Target))||
                reversals.Zip(reversals.Skip(1)).Any(x=>x.First.Frame>=x.Second.Frame||x.First.Freeze(0,x.Second.Frame)>0||x.First.Freeze(1,x.Second.Frame)>0))
                throw new ArgumentException("Unproved root reversal history.");
        }
        else if(LeftContact.Reversed!=0||RightContact.Reversed!=0)throw new ArgumentException("Unproved reversed contact.");
        var lastReversal=Reversals?.LastOrDefault();
        for(int seat=0;seat<2;seat++)
        {
            var root=roots[seat];
            bool pending=lastReversal is {} rr&&rr.CounterSeat==seat&&rr.Counter.Values.TryGetValue("p1stateno",out _)&&
                frame<=rr.Frame+1+rr.CounterFreeze;
            if(root.ReversalEntryPending!=pending||pending&&(root.State!=lastReversal!.Counter.Values["p1stateno"].AsInt||
                root.PreviousState!=lastReversal.Counter.State||root.Time!=0||root.Control||root.ActiveReversal!=null||root.ActiveHit!=null))
                throw new ArgumentException("Unproved pending reversal transfer.");
        }
        var timelines=CompletedThrows;
        if(PreviousCompletedThrowTimelines!=null&&(CompletedThrowTimeline==null||PreviousCompletedThrowTimelines.Count==0)||
            timelines.Count>ThrowProofLimit||timelines.Any(t=>t==null||t.Inputs is not {Count:>0 and <=SourceImportedThrowTimeline.ReleasedRecoveryInputLimit}||
                t.EntryCheckpoint is not {Length:>0 and <=4000000}||!t.Valid(t.StartFrame,t.EndFrame+1)||t.EndFrame>=frame||!t.Released)||
            timelines.Zip(timelines.Skip(1)).Any(x=>x.First.EndFrame>=x.Second.StartFrame)||
            AllProofCount>ThrowProofLimit||AllProofBytes+(cursor.ThrowCapture?.Timeline?.EntryCheckpoint.Length??0)>ThrowEntryBytesLimit||
            timelines.Any(t=>gpHistory.Any(g=>g.Input.Frame>=t.StartFrame&&g.Input.Frame<=t.EndFrame||
                g.Input.Frame<t.StartFrame&&(g.Freeze(0,t.StartFrame)>0||g.Freeze(1,t.StartFrame)>0))||
                tradeHistory.Any(g=>g.Input.Frame>=t.StartFrame&&g.Input.Frame<=t.EndFrame))||
            cursor.ThrowCapture is {} active&&(AllProofCount>=ThrowProofLimit||timelines.Any(t=>t.EndFrame>=active.Frame)||
                gpHistory.Any(g=>g.Input.Frame>=active.Frame||g.Freeze(0,active.Frame)>0||g.Freeze(1,active.Frame)>0)||
                tradeHistory.Any(g=>g.Input.Frame>=active.Frame))||
            timelines.Any(t=>t.Strike is {} strike&&(!Paid.Contains(strike)&&
                !(t==CompletedThrowTimeline&&cursor.Ground is {Paid:false} pending&&SourceImportedPaidContact.From(pending,ids[pending.Receipt.ReceiverSeat]??-1)==strike))))
            throw new ArgumentException("Unproved completed throw timeline history.");
        var throws=ThrowPayments??[];
        if(throws.Any(p=>p!=null&&!timelines.Any(t=>p.Frame>t.StartFrame&&p.Frame<=t.EndFrame)&&
            !(cursor.ThrowCapture is {} activeThrow&&p.Frame>activeThrow.Frame&&p.Frame<frame)))
            throw new ArgumentException("Throw payment outside captured timeline.");
        if(throws.Count>0&&cursor.ThrowCapture==null&&CompletedThrowTimeline==null||throws.Count>1024||throws.Any(p=>p==null||!p.Valid||p.Frame>=frame||
            p.Issuer!=roots[p.IssuerSeat].Identity||p.Receiver!=roots[1-p.IssuerSeat].Identity||p.ReceiverId!=ids[1-p.IssuerSeat])||
            throws.Zip(throws.Skip(1)).Any(x=>x.First.Frame>=x.Second.Frame))
            throw new ArgumentException("Unproved throw payment history.");
        int throwIndex=0;
        void PayThrowsBefore(int limit)
        {
            while(throwIndex<throws.Count&&throws[throwIndex].Frame<limit)
            {
                var t=throws[throwIndex++];int receiver=1-t.IssuerSeat;
                if(t.Frame<=last||life[receiver]!=t.LifeBefore||life.Any(x=>x==0))
                    throw new ArgumentException("Unproved chronological throw payment.");
                life[receiver]=t.LifeAfter;last=t.Frame;prior=null;hitCount[receiver]=0;
            }
        }
        foreach(var p in Paid)
        {
            var r=p?.Receipt??throw new ArgumentException("Missing paid source receipt.");
            PayThrowsBefore(r.Frame);
            if(r.Frame<last||r.Frame==last&&!tradeHistory.Any(t=>p==t.RightAttack&&prior==t.LeftAttack.Receipt)||(r.Frame>=frame-1&&!(r.Frame==frame-1&&r.RetainedGuardPoint&&GuardPointProof?.Payment==p))||r.AttackerSeat is not (0 or 1)||r.ReceiverSeat!=1-r.AttackerSeat||
               r.RetainedGuardPoint&&(!r.GuardPoint||!r.Guarded||!gpHistory.Any(g=>g.Payment==p))||r.AttackerOwner!=roots[r.AttackerSeat].Identity||r.ReceiverOwner!=roots[r.ReceiverSeat].Identity||
               !SourceImportedGroundExchange.OwnReceiptDomains(r)||SourceImportedGroundExchange.IsConditionalHelperHold(r)&&(!cursor.AirborneMovement||p!.ComboHit!=r.ConditionalHelperRepeat||r.ConditionalHelperRepeat&&!SourceImportedGroundExchange.RepeatsConditionalHelperHold(r,prior))||SourceImportedGroundExchange.IsNeutralHoldRelease(r)&&(!cursor.AirborneMovement||!p!.ComboHit||!SourceImportedGroundExchange.ReleasesNeutralHold(r,prior))||SourceImportedGroundExchange.IsBorrowedNeutralHold(r)&&(!cursor.AirborneMovement||p!.ComboHit!=r.NeutralHoldEntryFrame.HasValue||r.NeutralHoldEntryFrame.HasValue&&!SourceImportedGroundExchange.ContinuesNeutralHold(r,prior))||SourceImportedGroundExchange.IsBorrowedGroundTrip(r)&&(!cursor.AirborneMovement||p!.ComboHit)||SourceImportedGroundExchange.IsBorrowedFallingReaction(r)&&(!cursor.AirborneMovement||p!.ComboHit!=SourceImportedGroundExchange.IsBorrowedAirReaction(r))||
               p!.TargetActorId!=ids[r.ReceiverSeat]||p.ActivationSite<0||p.ActivationTime<0||p.ActivationStarted<0||p.ActivationStarted>r.Frame||
               !seen.Add((r.AttackerSeat,r.Helper?.InstanceId??0,r.AttackerState,p.ActivationSite,p.ActivationTime,p.ActivationStarted))||
               r.Helper is {} h&&(r.ProjectileInstance!=null||h.Seat!=r.AttackerSeat||h.ActionOwner!=r.AttackerOwner||h.Archive!=r.AttackerArchive||!h.Valid||h.Phase!=0||cursor.Pair.Helpers==null||h.InstanceId>=cursor.Pair.Helpers.NextInstanceId||h.NativeId>=cursor.Pair.Helpers.NextNativeId||h.CreatedFrame>r.Frame||r.AttackerFreeze!=0)||
               r.ProjectileInstance is int pi&&(cursor.Projectiles==null||pi<1||pi>=cursor.Projectiles.NextId||!projectilePayments.Add(pi))||
               life.Any(x=>x==0)||r.ReceiverLifeBefore!=life[r.ReceiverSeat]||r.ReceiverLifeAfter<0||r.ReceiverLifeAfter==0&&!cursor.AirborneMovement||r.GuardKo&&(r.Guarded||r.ReceiverLifeAfter!=0)||r.Juggle is {Valid:false}||r.Juggle is {} j&&(p.ComboHit?prior?.Juggle is not {} pj||j.Before!=pj.After:j.Before!=j.Limit)||r.Damage<0||
               r.ReceiverLifeAfter!=r.ReceiverLifeBefore-r.Damage||
               (p.ComboHit&&(r.Guarded||hitCount[r.ReceiverSeat]==0&&!SourceImportedGroundExchange.ContinuesNeutralHold(r,prior)||prior==null||prior.Guarded||prior.ReceiverSeat!=r.ReceiverSeat))||
               r.AttackerPowerAfter<r.AttackerPowerBefore||r.ReceiverPowerAfter<r.ReceiverPowerBefore)
                throw new ArgumentException("Unproved continuous payment chain.");
            life[r.ReceiverSeat]=r.ReceiverLifeAfter;last=r.Frame;prior=r;
            if(!r.Guarded)hitCount[r.ReceiverSeat]=p.ComboHit?checked(hitCount[r.ReceiverSeat]+r.HitCountContribution):r.HitCountContribution;
        }
        PayThrowsBefore(frame);
        if(cursor.Ground is {} g)
        {
            var r=g.Receipt;
            var c=Contact(r.AttackerSeat);
            if(r.ProjectileInstance==null&&r.Helper==null&&(r.Guarded?c.Guarded:c.Hit)!=g.ContactAge||
               (g.Paid?Paid.Count==0||Paid[^1]!=SourceImportedPaidContact.From(g,ids[r.ReceiverSeat]??throw new ArgumentException("Missing source receiver ID.")):
                SourceImportedGroundExchange.IsConditionalHelperHold(r)&&r.ConditionalHelperRepeat&&(!g.ComboHit||!SourceImportedGroundExchange.RepeatsConditionalHelperHold(r,prior))||
                SourceImportedGroundExchange.IsNeutralHoldRelease(r)&&(!g.ComboHit||!SourceImportedGroundExchange.ReleasesNeutralHold(r,prior))||
                r.ReceiverLifeBefore!=life[r.ReceiverSeat]||r.Juggle is {} j&&(g.ComboHit?prior?.Juggle is not {} pj||j.Before!=pj.After:j.Before!=j.Limit)||r.ProjectileInstance is int pending&&projectilePayments.Contains(pending)||
                r.Frame<=last||seen.Contains((r.AttackerSeat,r.Helper?.InstanceId??0,r.AttackerState,g.ActivationSite,g.ActivationTime,g.ActivationStarted))||
                g.ComboHit&&(r.Guarded||hitCount[r.ReceiverSeat]==0&&!SourceImportedGroundExchange.ContinuesNeutralHold(r,prior)||prior==null||prior.Guarded||prior.ReceiverSeat!=r.ReceiverSeat)))
                throw new ArgumentException("Unproved continuous active exchange.");
        }
    }
}
