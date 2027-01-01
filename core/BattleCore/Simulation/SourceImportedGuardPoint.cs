using System.Text.Json;
using System.Security.Cryptography;

namespace NewKOF.BattleCore.Simulation;

public sealed record SourceImportedGuardPointProof(byte[] EntryCheckpoint,SourceImportedRoundInput Input,SourceImportedPaidContact Payment)
{
    internal int Freeze(int seat,int frame)
    {
        var r=Payment.Receipt;
        return r.RetainedGuardPoint?Math.Max(0,(seat==r.AttackerSeat?r.AttackerFreeze:r.ReceiverShake)-(frame-r.Frame-1)):0;
    }
    internal void Validate(SourceImportedRoundContinuity ledger,SourceImportedRoundCursor cursor)
    {
        if(EntryCheckpoint is not {Length:>0 and <=4000000}||Payment?.Receipt is not {GuardPoint:true,Guarded:true,GuardKo:false} receipt||
            !cursor.AirborneMovement||cursor.Meters!=null&&receipt.MeterDamage==null||Input.Frame!=receipt.Frame||Input.Frame<1||Input.Frame>=cursor.Left.Action.Frame||
            Payment.ComboHit)
            throw new ArgumentException("Invalid guard point proof.");
        if(receipt.RetainedGuardPoint)
        {
            if(!ledger.Paid.Contains(Payment)||cursor.Ground?.Receipt.RetainedGuardPoint==true||
                receipt.AttackerFreeze is <0 or >3600||receipt.ReceiverShake is <0 or >3600)
                throw new ArgumentException("Unproved retained GP payment.");
            return;
        }
        if(cursor.Left.Action.Frame==Input.Frame+1)
        {
            if(ledger.Paid.Contains(Payment)||cursor.Ground is not {Paid:false} g||
                SourceImportedPaidContact.From(g,Payment.TargetActorId)!=Payment)throw new ArgumentException("Unproved pending guard point.");
        }
        else if(!ledger.Paid.Contains(Payment)||cursor.Ground is {Paid:false,Receipt.GuardPoint:true} pending&&SourceImportedPaidContact.From(pending,Payment.TargetActorId)==Payment)
            throw new ArgumentException("Missing guard point receipt.");
    }
}

public sealed partial class SourceImportedRoundProgram
{
    private sealed record MixedProof(SourceImportedGuardPointProof? GuardPoint,SourceImportedTradeProof? Trade,SourceImportedThrowTimeline? Throw)
    {
        internal SourceImportedRoundInput Input=>GuardPoint?.Input??Trade!.Input;
        internal int Start=>Throw?.StartFrame??Input.Frame;
        internal int End=>Throw?.EndFrame??Start;
        internal byte[] Entry=>Throw?.EntryCheckpoint??GuardPoint?.EntryCheckpoint??Trade!.EntryCheckpoint;
        internal bool Metered=>(GuardPoint?.Payment.Receipt??Trade!.LeftAttack.Receipt).MeterDamage!=null;
        internal byte Kind=>Throw!=null?(byte)3:GuardPoint!=null?(byte)1:(byte)2;
        internal byte[] Wire=>Throw!=null?JsonSerializer.SerializeToUtf8Bytes(Throw):GuardPoint!=null?JsonSerializer.SerializeToUtf8Bytes(GuardPoint):JsonSerializer.SerializeToUtf8Bytes(Trade);
    }
    private static MixedProof[] MixedHistory(SourceImportedRoundContinuity ledger)
        =>ledger.GuardPointHistory.Select(g=>new MixedProof(g,null,null)).Concat(ledger.TradeHistory.Select(t=>new MixedProof(null,t,null)))
            .Concat(ledger.CompletedThrows.Select(t=>new MixedProof(null,null,t))).OrderBy(p=>p.Start).ToArray();
    private static byte[] MixedChainKey(byte[] previous,MixedProof proof,SourceImportedRoundContinuity ledger)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(previous);hash.AppendData(new byte[]{proof.Kind});
        hash.AppendData(proof.Wire);hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(MixedPaymentsBefore(ledger,proof)));
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes((ledger.ThrowPayments??[]).Where(p=>p.Frame<proof.Start||proof.Throw!=null&&p.Frame<=proof.End).ToArray()));
        return hash.GetHashAndReset();
    }
    private static SourceImportedPaidContact[] MixedPaymentsBefore(SourceImportedRoundContinuity ledger,MixedProof proof)
        =>ledger.Paid.Where(p=>p.Receipt.Frame<proof.Start).ToArray();
    private bool BoundMixedHistory(SourceImportedRoundContinuity ledger)
    {
        var history=MixedHistory(ledger);
        var guards=new List<SourceImportedGuardPointProof>();
        var trades=new List<SourceImportedTradeProof>();
        var throws=new List<SourceImportedThrowTimeline>();
        byte[] key=[];
        for(int i=0;i<history.Length;i++)
        {
            var proof=history[i];var priorPaid=MixedPaymentsBefore(ledger,proof);key=MixedChainKey(key,proof,ledger);
            bool cached;
            lock(_verifiedMixedProofs)cached=_verifiedMixedProofs.Any(x=>x.AsSpan().SequenceEqual(key));
            if(!cached)
            {
                try
                {
                    var entry=SourceImportedRoundCheckpoint.RestoreProofEntry(proof.Entry,guards,trades,throws);
                    if(proof.Throw is {} timeline)
                    {
                        if(!ReplayCompletedThrow(entry,ledger,timeline,i))return false;
                    }
                    else
                    {
                        if(entry.Trade!=null||entry.ThrowCapture!=null||entry.Left.Action.Frame!=proof.Input.Frame||
                            (entry.Continuity?.AllProofCount??0)!=i||!(entry.Continuity?.Paid??[]).SequenceEqual(priorPaid)||
                            !SameThrowPayments(entry.Continuity?.ThrowPayments??[],(ledger.ThrowPayments??[]).Where(p=>p.Frame<proof.Start)))return false;
                        var step=proof.Metered?StepMeteredCombat(entry,proof.Input):StepAirCombat(entry,proof.Input);
                        if(step.Status!=SourceImportedRoundStatus.Advanced||step.After.Continuity is not {} after||
                            after.AllProofCount!=i+1||proof.Trade!=null&&step.After.Trade==null)return false;
                        if(!(proof.GuardPoint!=null?JsonSerializer.SerializeToUtf8Bytes(after.GuardPointProof):JsonSerializer.SerializeToUtf8Bytes(after.TradeProof)).SequenceEqual(proof.Wire))return false;
                    }
                    RememberMixedKey(key);
                }
                catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException or IndexOutOfRangeException){return false;}
            }
            if(proof.GuardPoint!=null)guards.Add(proof.GuardPoint);else if(proof.Trade!=null)trades.Add(proof.Trade);else throws.Add(proof.Throw!);
        }
        return true;
    }
    private void RememberMixedHistory(SourceImportedRoundContinuity ledger)
    {
        byte[] key=[];
        foreach(var proof in MixedHistory(ledger)){key=MixedChainKey(key,proof,ledger);RememberMixedKey(key);}
    }
    private void RememberMixedKey(byte[] key)
    {
        lock(_verifiedMixedProofs)
        {
            if(!_verifiedMixedProofs.Any(x=>x.AsSpan().SequenceEqual(key)))_verifiedMixedProofs.Add(key);
            if(_verifiedMixedProofs.Count>64)_verifiedMixedProofs.RemoveAt(0);
        }
    }
}
