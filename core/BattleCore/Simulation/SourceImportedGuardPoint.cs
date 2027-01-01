using System.Text.Json;

namespace NewKOF.BattleCore.Simulation;

public sealed record SourceImportedGuardPointProof(byte[] EntryCheckpoint,SourceImportedRoundInput Input,SourceImportedPaidContact Payment)
{
    internal void Validate(SourceImportedRoundContinuity ledger,SourceImportedRoundCursor cursor)
    {
        if(EntryCheckpoint is not {Length:>0 and <=4000000}||Payment?.Receipt is not {GuardPoint:true,Guarded:true,GuardKo:false} receipt||
            !cursor.AirborneMovement||cursor.Meters!=null||Input.Frame!=receipt.Frame||Input.Frame<1||Input.Frame>=cursor.Left.Action.Frame||
            Payment.ComboHit||ledger.Paid.Count(p=>p?.Receipt?.GuardPoint==true)>1)
            throw new ArgumentException("Invalid guard point proof.");
        if(cursor.Left.Action.Frame==Input.Frame+1)
        {
            if(ledger.Paid.Count!=0||cursor.Ground is not {Paid:false} g||
                SourceImportedPaidContact.From(g,Payment.TargetActorId)!=Payment)throw new ArgumentException("Unproved pending guard point.");
        }
        else if(ledger.Paid.Count==0||ledger.Paid[0]!=Payment||cursor.Ground is {Paid:false,Receipt.GuardPoint:true})
            throw new ArgumentException("Missing guard point receipt.");
    }
}

public sealed partial class SourceImportedRoundProgram
{
    private bool BoundGuardPointProof(SourceImportedGuardPointProof proof)
    {
        byte[] wire=JsonSerializer.SerializeToUtf8Bytes(proof);
        lock(_verifiedGuardPointProofs)if(_verifiedGuardPointProofs.Any(x=>x.AsSpan().SequenceEqual(wire)))return true;
        try
        {
            var entry=SourceImportedRoundCheckpoint.Restore(proof.EntryCheckpoint);
            if(entry.Continuity?.GuardPointProof!=null||entry.Left.Action.Frame!=proof.Input.Frame)return false;
            var step=StepAirCombat(entry,proof.Input);
            if(step.Status!=SourceImportedRoundStatus.Advanced||step.After.Ground?.Receipt.GuardPoint!=true||
                !JsonSerializer.SerializeToUtf8Bytes(step.After.Continuity!.GuardPointProof).SequenceEqual(wire))return false;
            RememberGuardPointProof(proof);return true;
        }
        catch(Exception e)when(e is ArgumentException or InvalidOperationException or ArithmeticException){return false;}
    }

    private void RememberGuardPointProof(SourceImportedGuardPointProof proof)
    {
        byte[] wire=JsonSerializer.SerializeToUtf8Bytes(proof);
        lock(_verifiedGuardPointProofs)
        {
            if(!_verifiedGuardPointProofs.Any(x=>x.AsSpan().SequenceEqual(wire)))_verifiedGuardPointProofs.Add(wire);
            if(_verifiedGuardPointProofs.Count>4)_verifiedGuardPointProofs.RemoveAt(0);
        }
    }
}
