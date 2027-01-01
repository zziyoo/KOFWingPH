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
    private static byte[] ChainKey(byte[] previous,SourceImportedGuardPointProof proof,IReadOnlyList<SourceImportedPaidContact> priorPaid)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(previous);hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(proof));
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(priorPaid));return hash.GetHashAndReset();
    }
    private static SourceImportedPaidContact[] PaymentsBefore(SourceImportedRoundContinuity ledger,SourceImportedGuardPointProof proof)
        =>ledger.Paid.Where(p=>p.Receipt.Frame<proof.Input.Frame).ToArray();

    private bool BoundGuardPointHistory(SourceImportedRoundContinuity ledger)
    {
        var history=ledger.GuardPointHistory;
        byte[] key=[];
        for(int i=0;i<history.Count;i++)
        {
            var proof=history[i];var priorPaid=PaymentsBefore(ledger,proof);key=ChainKey(key,proof,priorPaid);
            lock(_verifiedGuardPointProofs)if(_verifiedGuardPointProofs.Any(x=>x.AsSpan().SequenceEqual(key)))continue;
            try
            {
                var entry=SourceImportedRoundCheckpoint.RestoreGuardPointEntry(proof.EntryCheckpoint,history.Take(i).ToArray());
                if(entry.Left.Action.Frame!=proof.Input.Frame||!(entry.Continuity?.Paid??[]).SequenceEqual(priorPaid))return false;
                var step=proof.Payment.Receipt.MeterDamage!=null?StepMeteredCombat(entry,proof.Input):StepAirCombat(entry,proof.Input);
                if(step.Status!=SourceImportedRoundStatus.Advanced||step.After.Continuity is not {} after||after.GuardPointHistory.Count!=i+1||
                    !JsonSerializer.SerializeToUtf8Bytes(after.GuardPointProof).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(proof)))return false;
                RememberGuardPointKey(key);
            }
            catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException){return false;}
        }
        return true;
    }

    private void RememberGuardPointHistory(SourceImportedRoundContinuity ledger)
    {
        byte[] key=[];
        foreach(var proof in ledger.GuardPointHistory){key=ChainKey(key,proof,PaymentsBefore(ledger,proof));RememberGuardPointKey(key);}
    }
    private void RememberGuardPointKey(byte[] key)
    {
        lock(_verifiedGuardPointProofs)
        {
            if(!_verifiedGuardPointProofs.Any(x=>x.AsSpan().SequenceEqual(key)))_verifiedGuardPointProofs.Add(key);
            if(_verifiedGuardPointProofs.Count>64)_verifiedGuardPointProofs.RemoveAt(0);
        }
    }
}
