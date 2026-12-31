using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.Simulation;

/// <summary>Source-derived pending payment plus an independently witnessed
/// borrowed receiver clock. The phase does not advance the attacker's source
/// commands, globals, objects or new contacts; it is not a complete pair frame.</summary>
public sealed record SourceImportedBorrowedReceiverCursor(SourceBorrowedNormalCursor Reaction,
    int ReceiverLife,int AttackerPower,int ReceiverPower,int AttackerPauseRemaining,bool Paid);

public sealed class SourceImportedBorrowedReceiverPhase
{
    private readonly SourceImportedContactReceipt _receipt;
    private readonly SourceBorrowedNormalReceiver _clock;
    private SourceImportedBorrowedReceiverPhase(SourceImportedContactReceipt receipt,SourceBorrowedNormalReceiver clock)
        =>(_receipt,_clock)=(receipt,clock);

    /// <summary>Link the real imported HitDef receipt to the exact existing native
    /// borrowed normal body and receiver-common proof, not a guessed state library.</summary>
    public static SourceImportedBorrowedReceiverPhase Bind(SourceImportedContactReceipt receipt,SourceActionBank attacker,SourceActionBank receiver,byte[] source,byte[] common,byte[] body)
    {
        ArgumentNullException.ThrowIfNull(receipt);ArgumentNullException.ThrowIfNull(attacker);ArgumentNullException.ThrowIfNull(receiver);
        if(receipt.AttackerOwner!=attacker.Identity||receipt.ReceiverOwner!=receiver.Identity||
            receipt.AttackerArchive!=attacker.Archive||receipt.ReceiverArchive!=receiver.Archive||receipt.Guarded||receipt.AttackerTime!=8||receipt.AttackerSeat is not (0 or 1)||receipt.ReceiverSeat!=1-receipt.AttackerSeat||
            receipt.AttackerState!=230||receipt.HitDefId!=230||receipt.Priority!=7||receipt.ReceiverState!=231||
            receipt.ReceiverStateOwnerSeat!=receipt.AttackerSeat||receipt.ReceiverStateOwner!=receipt.AttackerOwner||
            receipt.ReceiverAnimationOwnerSeat!=receipt.ReceiverSeat||receipt.ReceiverAnimationOwner!=receipt.ReceiverOwner||
            receipt.ReceiverOwner==receipt.AttackerOwner||receipt.ReceiverPriorAnimation!=0||
            receipt.ReceiverX!=(receipt.AttackerSeat==0?34f:-34f)||receipt.ReceiverY!=0||receipt.ReceiverFacing!=(receipt.AttackerSeat==0?-1:1)||
            receipt.Damage!=118||receipt.ReceiverLifeBefore!=1200||receipt.ReceiverLifeAfter!=1082||
            receipt.AttackerPowerBefore!=0||receipt.AttackerPowerAfter!=125||
            receipt.ReceiverPowerBefore!=0||receipt.ReceiverPowerAfter!=20||receipt.AttackerFreeze!=10||
            receipt.ReceiverShake!=11||receipt.HitTime!=61||receipt.SlideTime!=17||receipt.ControlTime!=17||!receipt.Fall||receipt.AnimType!=3||receipt.GroundType!=2||receipt.XAcceleration!=0||
            receipt.XVelocity!=(receipt.AttackerSeat==0?10.35f:-10.35f)||receipt.YVelocity!=-.001f||receipt.YAcceleration!=.55f)
            throw new ArgumentException("Unlinked imported contact and borrowed receiver witness.");
        return new(receipt,SourceBorrowedNormalReceiver.ParseGeneric(source,common,body,
            receipt.AttackerArchive,receipt.ReceiverArchive,receipt.ReceiverState));
    }
    public SourceImportedBorrowedReceiverCursor Enter()
        =>Project(_clock.Enter(BitConverter.SingleToUInt32Bits(_receipt.ReceiverX),_receipt.ReceiverFacing,_receipt.ReceiverPriorAnimation));

    private SourceImportedBorrowedReceiverCursor Project(SourceBorrowedNormalCursor reaction)
    {
        bool paid=reaction.ActiveTicks>0;
        return new(reaction,paid?_receipt.ReceiverLifeAfter:_receipt.ReceiverLifeBefore,
            paid?_receipt.AttackerPowerAfter:_receipt.AttackerPowerBefore,
            paid?_receipt.ReceiverPowerAfter:_receipt.ReceiverPowerBefore,
            Math.Max(0,_receipt.AttackerFreeze-reaction.ActiveTicks),paid);
    }
    public SourceImportedBorrowedReceiverCursor Advance(SourceImportedBorrowedReceiverCursor before)
    {
        ArgumentNullException.ThrowIfNull(before);
        var reaction=_clock.Replay(before.Reaction);
        if(before!=Project(reaction))throw new ArgumentException("Borrowed receiver payment checkpoint mismatch.");
        return Project(_clock.Step(reaction));
    }
}
