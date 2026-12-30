using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private sealed partial class RoundPass
    {
        internal SourceActualNeutralFrame AdvanceBorrowedNormal(SourceActualNeutralFrame f)
        {
            var receipt=Data.BorrowedNormal??throw new ArgumentException("Missing borrowed normal receipt.");
            var clock=Session!.Ground!.Moves.BorrowReceiver!;
            var c=clock.Step(receipt.Cursor);
            if(c.Returned)
            {
                var m=Data.Match!;
                Data=Data with{BorrowedNormal=null,Control=true,Match=m with{BorrowHistory=Array.AsReadOnly(
                    (m.BorrowHistory??[]).Append(receipt with{Cursor=c}).ToArray())}};
                return f with{State=0,PreviousState=5120,Time=0,Animation=0,AirTime=0,
                    PositionX=c.PositionX,VelocityX=c.VelocityX};
            }
            Data=Data with{BorrowedNormal=receipt with{Cursor=c},Control=false};
            return f with{State=c.State,PreviousState=f.State==c.State?f.PreviousState:f.State,
                Time=c.Time,Animation=c.Animation,AirTime=c.Time,PositionX=c.PositionX,VelocityX=c.VelocityX};
        }
    }

    private static SourceBorrowedNormalCursor ReplayBorrowed(SourceGroundNormals ground,SourceBorrowedNormalReceipt r)
    {
        if(ground.BorrowReceiver is not {} clock||!ground.IsBorrowed(true,r.State)||
            r.ContactFrame<0||r.Cursor.ActiveTicks is <0 or >200)
            throw new ArgumentException("Unproved borrowed normal receipt.");
        return clock.Replay(r.Cursor);
    }

    private void ValidateBorrowedNormal(SourceActualNeutralHostState h)
    {
        var d=h.OwnedRound!;
        if(d.BorrowedNormal is not {} r)return;
        var ground=_session!.Ground!.Moves;
        var c=ReplayBorrowed(ground,r);
        var f=h.Root;
        if(!d.Foreign||d.Match?.BorrowOwner!=ground.BorrowOwner||d.Control||d.Sweep!=null||d.Reaction!=null||
            d.Guard!=null||d.GuardHit!=null||d.Duel?.OriginState!=r.State||c.Returned||
            r.ContactFrame+c.ActiveTicks+1!=h.Frame||f.State!=c.State||f.Time!=c.Time||f.Animation!=c.Animation||
            f.Facing!=c.Facing||f.PositionX!=c.PositionX||f.VelocityX!=c.VelocityX||f.ContactFreeze!=0||
            c.ActiveTicks>0&&f.AirTime!=c.Time)
            throw new ArgumentException("Borrowed normal receiver projection mismatch.");
    }

    private static void ValidateBorrowHistory(SourceGroundNormals ground,SourceActualNeutralHostState actor,SourceActualNeutralHostState target)
    {
        var d=actor.OwnedRound!;var e=target.OwnedRound!;
        var history=d.Match!.BorrowHistory??[];
        var ledger=e.Match!.Normals!.Contacts;
        bool generic=ground.BorrowOwner==SourceGroundNormals.GenericBorrowDigest;
        bool Directed(SourceNormalContact c)=>!c.Guarded&&ground.IsBorrowed(!e.Foreign,c.State);
        if(ledger.Any(c=>(c.BorrowOrigin!=null)!=(generic&&Directed(c))))
            throw new ArgumentException("Unmatched borrowed contact origin.");
        var contacts=ledger.Where(Directed).ToArray();
        var receipts=d.BorrowedNormal is {} active?history.Append(active).ToArray():history.ToArray();
        if(receipts.Length!=contacts.Length||history.Count>50)
            throw new ArgumentException("Missing directed borrowed normal receipt.");
        for(int i=0;i<receipts.Length;i++)
        {
            var r=receipts[i];var c=ReplayBorrowed(ground,r);
            if(generic)
            {
                var body=c.Body??throw new ArgumentException("Missing generic body receipt.");
                // Entry comes from the authenticated HitDef, and the original
                // coordinates/facing/AIR were captured on its directed contact.
                var hit=ground.Receipt(!e.Foreign,contacts[i]);
                var origin=new SourceBorrowedContactOrigin(body.Identity,hit.P2State,
                    body.OriginX,body.Facing,body.OriginAnimation);
                if(origin!=contacts[i].BorrowOrigin)
                    throw new ArgumentException("Borrowed directed contact origin mismatch.");
            }
            if(!d.Foreign||r.ContactFrame!=contacts[i].Frame||r.State!=contacts[i].State||
                r.ContactFrame+c.ActiveTicks+1>actor.Frame||
                i<history.Count&&(!c.Returned||i+1<receipts.Length&&r.ContactFrame+c.ActiveTicks>=receipts[i+1].ContactFrame)||
                i==history.Count&&(c.Returned||e.LastContact!=r.ContactFrame))
                throw new ArgumentException("Unproved borrowed normal history.");
        }
    }
}
