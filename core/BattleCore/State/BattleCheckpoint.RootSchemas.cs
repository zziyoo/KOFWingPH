using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.BattleCore.State;

public static partial class BattleCheckpoint
{
    // Format describes just the common C checkpoint. RootSchema is a separate,
    // versioned discriminator. Neither branch owns the other's numeric space.
    private static string? SchemaFor(BattleState state) =>
        SchemaFor(state.Fighters, state.RootThrow, state.ImportedThrow, state.NormalThrow, state.StateVersion);

    private static string? SchemaFor(IEnumerable<FighterState> fighters,
        RootThrowRound? live, ImportedThrowRound? imported, NormalThrowRound? normal, int version)
    {
        bool sequence = version == BattleState.StrikeSequenceVersion;
        bool ownedRoot=false,rugalOwned=false,rugalNormal=false,rugalContact=false,rugalRecovery=false,rugalIdle=false,rugalRepeat=false,rugalOpening=false,rugalOpeningActive=false,rugalSpecialOpening=false,rugalCrouch=false,rugalFarNormal=false,rugalFarContact=false,rugalFarSettlement=false,rugalFarRecovery=false,rugalFarReturn=false,rugalWide=false,rugalWideSettlement=false,rugalWideRecovery=false,rugalWideEarlyReturn=false,rugalWideOpening=false,rugalWideTwoHit=false,rugalWideTwoHitSet=false,rugalWideTrip=false,rugalWideUnified=false,rugalWideContinuous=false,rugalWideRepeatOwned=false,rugalWideRepeatMatrix=false;
        bool ownedBattle=false,ownedDuel=false,roundSession=false,crossing=false,sourceMatch=false,airMatch=false,airContact=false,peerVictory=false,groundNormals=false,multiGround=false,special=false,capture=false,exchange=false,sweep=false,borrowedNormal=false,genericBorrowed=false;
        bool publicRound=false;
        bool actualNeutral=false,actualNormal=false,actualContact=false,actualSettlement=false,actualRecovery=false,actualSession=false,actualAlternate=false,actualSet=false,actualNearSet=false,actualNear=false,actualQuiet=false,actualMixedSession=false,actualMixedRecovery=false,actualMixedPayment=false,actualMixedContact=false,actualMixedWhiff=false,actualMixedNeutral=false,actualQuietSession=false,actualQuietNear=false,actualQuietSet=false,actualQuietAttack=false,actualQuietWalk=false,ordinaryHit=false,guardReaction=false,guardPayment=false,guardMotion=false;
        bool literal = false, hit = false, reversal = false, helpers = false, commands = false;
        bool launch = false, impact = false, hold = false, branch = false;
        foreach (var fighter in fighters)
        {
            rugalOwned |= fighter.SourceRugalOwnedHost is not null;
            rugalWide |= fighter.SourceRugalOwnedHost?.WideNormalSet is not null;
            rugalWideSettlement |= fighter.SourceRugalOwnedHost?.WideNormalSet?.Settlement==true;
            rugalWideRecovery |= fighter.SourceRugalOwnedHost?.WideNormalSet?.IdleProduct!=null;
            rugalWideEarlyReturn |= fighter.SourceRugalOwnedHost?.WideNormalSet?.EarlyReturn==true;
            rugalWideRepeatMatrix |= fighter.SourceRugalOwnedHost?.WideNormalSet?.RepeatMatrix==true;
            rugalWideRepeatOwned |= fighter.SourceRugalOwnedHost?.WideNormalSet?.RepeatOwned==true;
            rugalWideContinuous |= fighter.SourceRugalOwnedHost?.WideNormalSet?.Continuous==true;
            rugalWideUnified |= fighter.SourceRugalOwnedHost?.WideNormalSet?.Unified==true;
            rugalWideTrip |= fighter.SourceRugalOwnedHost?.WideNormalSet?.TripProduct!=null;
            rugalWideTwoHitSet |= fighter.SourceRugalOwnedHost?.WideNormalSet?.TwoHitSet==true;
            rugalWideTwoHit |= fighter.SourceRugalOwnedHost?.WideNormalSet?.TwoHit==true;
            rugalWideOpening |= fighter.SourceRugalOwnedHost?.WideNormalSet!=null&&fighter.SourceRugalOwnedHost.OpeningHandoff!=null;
            rugalFarReturn |= fighter.SourceRugalOwnedHost?.FarNormalSet?.IdleProduct is not null;
            rugalFarRecovery |= fighter.SourceRugalOwnedHost?.FarNormalSet?.Recovery==true;
            rugalFarSettlement |= fighter.SourceRugalOwnedHost?.FarNormalSet?.Settlement==true;
            rugalFarContact |= fighter.SourceRugalOwnedHost?.FarNormalSet?.FirstContactProduct is not null;
            rugalFarNormal |= fighter.SourceRugalOwnedHost?.FarNormalSet is not null;
            rugalCrouch |= fighter.SourceRugalOwnedHost?.CrouchProduct is not null;
            rugalSpecialOpening |= fighter.SourceRugalOwnedHost?.OpeningSpecialPause is not null;
            rugalOpeningActive |= fighter.SourceRugalOwnedHost?.OpeningCursor is not null;
            rugalOpening |= fighter.SourceRugalOwnedHost?.OpeningHandoff is not null;
            rugalRepeat |= fighter.SourceRugalOwnedHost?.RepeatContact==true;
            rugalIdle |= fighter.SourceRugalOwnedHost?.PeerIdleProduct is not null;
            rugalRecovery |= fighter.SourceRugalOwnedHost?.ContinueContact==true;
            rugalContact |= fighter.SourceRugalOwnedHost?.ContactProduct is not null;
            rugalNormal |= fighter.SourceRugalOwnedHost?.Normal is not null;
            actualMixedSession |= fighter.SourceActualNeutralHost?.MixedSession == true;
            actualMixedRecovery |= fighter.SourceActualNeutralHost?.MixedRecovery == true;
            actualMixedPayment |= fighter.SourceActualNeutralHost?.MixedPayment == true;
            actualMixedContact |= fighter.SourceActualNeutralHost?.MixedContact == true;
            actualMixedWhiff |= fighter.SourceActualNeutralHost?.MixedWhiff == true;
            actualMixedNeutral |= fighter.SourceActualNeutralHost?.MixedNeutral == true;
            capture |= fighter.SourceActualNeutralHost?.OwnedRound?.Match?.Capture!=null;
            special |= fighter.SourceActualNeutralHost?.OwnedRound?.Match?.Special!=null;
            groundNormals |= fighter.SourceActualNeutralHost?.OwnedRound?.Match?.Normals!=null;
            multiGround |= fighter.SourceActualNeutralHost?.OwnedRound?.Match?.Normals?.Moves==SourceGroundNormals.MultiDigest;
            exchange |= fighter.SourceActualNeutralHost?.OwnedRound?.Match?.Normals?.Moves==SourceGroundNormals.ExchangeDigest;
            genericBorrowed |= fighter.SourceActualNeutralHost?.OwnedRound?.Match?.BorrowOwner==SourceGroundNormals.GenericBorrowDigest;
            borrowedNormal |= fighter.SourceActualNeutralHost?.OwnedRound?.Match?.BorrowOwner==SourceGroundNormals.BorrowDigest;
            sweep |= fighter.SourceActualNeutralHost?.OwnedRound?.Match?.SweepOwner==SourceGroundNormals.SweepDigest;
            peerVictory |= fighter.SourceActualNeutralHost?.OwnedRound?.Match?.PeerVictoryOwner!=null;
            airContact |= fighter.SourceActualNeutralHost?.OwnedRound?.Match?.AirHitFrame!=null;
            airMatch |= fighter.SourceActualNeutralHost?.OwnedRound?.Match?.AirOwner!=null;
            sourceMatch |= fighter.SourceActualNeutralHost?.OwnedRound?.Match!=null;
            crossing |= fighter.SourceActualNeutralHost?.OwnedRound?.Duel?.RollOwner!=null;
            roundSession |= fighter.SourceActualNeutralHost?.OwnedRound?.Duel!=null;
            ownedDuel |= fighter.SourceActualNeutralHost?.OwnedRound?.MixedOwner is not null;
            ownedBattle |= fighter.SourceActualNeutralHost?.OwnedRound is not null;
            ownedRoot |= fighter.SourceActualNeutralHost?.Root?.Owned is not null;
            actualNeutral |= fighter.SourceActualNeutralHost is not null;
            publicRound |= fighter.SourceActualNeutralHost?.PublicRound!=null;
            actualNormal |= fighter.SourceActualNeutralHost?.Punch is not null;
            actualContact |= fighter.SourceActualNeutralHost?.ContactGeometry == true;
            actualSettlement |= fighter.SourceActualNeutralHost?.ContactSettlement == true;
            actualRecovery |= fighter.SourceActualNeutralHost?.ContactRecovery == true;
            actualSession |= fighter.SourceActualNeutralHost?.ContactSession == true;
            actualAlternate |= fighter.SourceActualNeutralHost?.AttackProfile == 230;
            actualSet |= fighter.SourceActualNeutralHost?.AttackProfile == 48;
            actualNearSet |= fighter.SourceActualNeutralHost?.AttackProfile == 49;
            actualQuietSession |= fighter.SourceActualNeutralHost?.AttackProfile == 57;
            actualQuietNear |= fighter.SourceActualNeutralHost?.AttackProfile == 205;
            actualQuietSet |= fighter.SourceActualNeutralHost?.AttackProfile == 56;
            actualNear |= fighter.SourceActualNeutralHost?.AttackProfile == 201;
            actualQuiet |= fighter.SourceActualNeutralHost?.QuietSource == true;
            actualQuietAttack |= fighter.SourceActualNeutralHost?.QuietAttack == true;
            actualQuietWalk |= fighter.SourceActualNeutralHost?.QuietWalk == true;
            ordinaryHit |= fighter.SourceGroundHitReaction is not null;
            guardReaction |= fighter.SourceGuardReaction is not null;
            guardPayment |= fighter.SourceGuardReaction?.Payment is not null;
            guardMotion |= fighter.SourceGuardReaction?.Motion is not null;
            literal |= fighter.SourceLiteral != null;
            hit |= fighter.HitContext != null;
            reversal |= fighter.RootReversal != null;
            helpers |= fighter.RootReversal?.CommandHelpers != null;
            var source = fighter.RootReversal?.SourceCommands;
            commands |= source != null;
            launch |= source?.Launch != null;
            hold |= source?.LaunchHold != null;
            impact |= source?.Impact != null;
            branch |= source?.Impact?.Branch != null;
        }

        // Each of these hosts owns the same two roots. Guessing precedence
        // would silently lose one host's state on the next Step.
        int owners = (rugalOwned?1:0)+(actualNeutral?1:0)+(ordinaryHit?1:0)+(guardReaction?1:0)+(sequence ? 1 : 0) + (literal ? 1 : 0) + (hit ? 1 : 0) + (reversal ? 1 : 0)
            + (live != null ? 1 : 0) + (imported != null ? 1 : 0) + (normal != null ? 1 : 0);
        if (owners > 1 || (helpers && commands))
            throw new JsonException("Ambiguous root checkpoint ownership.");
        if (rugalOwned) return rugalWideRepeatMatrix?"Q121/C/ActualRugalRepeatMatrix":rugalWideRepeatOwned?"Q120/C/ActualRugalRepeatedNormal":rugalWideContinuous?"Q119/C/ActualRugalContinuousNormals":rugalWideUnified?"Q118/C/ActualRugalUnifiedNormals":rugalWideTrip?"Q117/C/ActualRugalWideTrip":rugalWideTwoHitSet?"Q116/C/ActualRugalWideTwoHitSet":rugalWideTwoHit?"Q115/C/ActualRugalWideTwoHit":rugalWideOpening?"Q112/C/ActualRugalWideOpening":rugalWideEarlyReturn?"Q110/C/ActualRugalWideEarlyReturn":rugalWideRecovery?"Q109/C/ActualRugalWideRecovery":rugalWideSettlement?"Q108/C/ActualRugalWideSettlement":rugalWide?"Q104/C/ActualRugalWideNormalHost":rugalFarReturn?"Q103/C/ActualRugalFarReturnHost":rugalFarRecovery?"Q102/C/ActualRugalFarRecoveryHost":rugalFarSettlement?"Q101/C/ActualRugalFarSettlementHost":rugalFarContact?"Q100/C/ActualRugalFarContactHost":rugalFarNormal?"Q96/C/ActualRugalFarNormalHost":rugalCrouch?"Q90/C/ActualRugalCrouchSession":rugalSpecialOpening?(rugalOpeningActive?"Q88/C/ActualRugalSpecialOpeningActive":"Q88/C/ActualRugalSpecialOpeningHandoff"):rugalOpeningActive?"Q84/C/ActualRugalOpeningActive":rugalOpening?"Q83/C/ActualRugalOpeningHandoff":rugalRepeat?"Q81/C/ActualRugalRepeat":rugalIdle?"Q79/C/ActualRugalReturn":rugalRecovery?"Q78/C/ActualRugalFreeze":rugalContact?"Q77/C/ActualRugalContact":rugalNormal?"Q76/C/ActualRugalNormal":"Q75/C/ActualRugalOwned";
        if (genericBorrowed) return "Q274/C/MixedBorrowedBody";
        if (borrowedNormal) return "Q271/C/MixedBorrowedNormal";
        if (sweep) return "Q270/C/MixedSweep";
        if (exchange) return "Q269/C/OrderedGroundExchange";
        if (capture) return "Q105/C/MixedPause";
        if (special) return "Q98/C/MixedSpecial";
        if (multiGround) return "Q123/C/MixedGroundMultiWhiff";
        if (groundNormals) return "Q92/C/MixedGroundNormals";
        if (peerVictory) return "Q86/C/MixedPeerVictory";
        if (airContact) return "Q86/C/MixedAirContact";
        if (sourceMatch) return airMatch?"Q80/C/MixedMatchAir":"Q80/C/MixedMatch";
        if (roundSession && crossing)
            return "Q74/C/MixedGroundCrossing";
        if (roundSession) return "Q74/C/MixedGroundSession";
        if (ownedDuel) return "Q69/C/ActualMixedOwnedBattle";
        if (ownedBattle) return "Q69/C/ActualOwnedBattle";
        if (ownedRoot) return actualMixedNeutral?"Q66/C/ActualOwnedMixed":"Q66/C/ActualOwnedRoot";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanExit==true))
            return fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanReenter==true)
                ?"Q235/C/Reentry":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanBufferRestart==true)
                ?"Q233/C/BufferRestart":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanAfterWhiff==true)
                ?"Q231/C/AfterWhiff":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanReactionWhiff==true)
                ?"Q229/C/ReactionWhiff":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanInterruptReaction==true)
                ?"Q227/C/InterruptReaction":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanRecoveryOverlap==true)
                ?"Q225/C/RecoveryOverlap":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanLateWall==true)
                ?"Q223/C/LateWall":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanPartialWall==true)
                ?"Q221/C/PartialWall":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanWallWalk==true)
                ?"Q219/C/WallWalk":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanGroundSeparation==true)
                ?"Q217/C/GroundSeparation":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanPushRecheck==true)
                ?"Q215/C/PushRecheck":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanRunBrake==true)
                ?"Q213/C/RunBrake":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanActiveIntercept==true)
                ?"Q211/C/ActiveIntercept":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanThirdScan==true)
                ?"Q209/C/ThirdScan":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanWalkIntercept==true)
                ?"Q207/C/WalkIntercept":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanRunWhiff==true)
                ?"Q205/C/RunWhiff":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanAirBrake==true)
                ?"Q203/C/AirBrake":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanAirPush==true)
                ?"Q201/C/AirPush":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanIntercept==true)
                ?"Q195/C/AirIntercept":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanReplyInAir==true)
                ?"Q193/C/AirReply":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanChoosePursuit==true)
                ?"Q192/C/ClosePursuit":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanPursue==true)
                ?"Q190/C/RetreatContact":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanNeutralRetreat==true)
                ?"Q187/C/NeutralRetreat":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanGuardMotion==true)
                ?"Q186/C/GuardMotion":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanGuardWalk==true)
                ?"Q185/C/GuardWalk":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanGuardRetake==true)
                ?"Q184/C/GuardRetake":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanGuardStart==true)
                ?"Q183/C/GuardStart":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanContactRelease==true)
                ?"Q181/C/ContactRelease":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanStandReverse==true)
                ?"Q180/C/StandingReversal":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanReverse==true)
                ?"Q179/C/GuardReversal":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanChangeGuard==true)
                ?"Q178/C/GuardEdges":fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanLow==true)
                ?"Q177/C/CrouchNormal":"Q176/C/HeldGuard";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanRoute==true))
            return "Q175/C/Routes";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.CanLaunch==true))
            return "Q174/C/Launch";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence?.Release==true))
            return "Q173/C/Release";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Sequence!=null))
            return "Q172/C/Reselect";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Close!=null))
            return "Q171/C/Close";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Funding?.Window?.ContinueSlots==true))
            return "Q245/C/RecoverySlots";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Funding?.Window!=null))
            return "Q243/C/FundedPause";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Funding!=null))
            return "Q241/C/HitFunded";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast is
            {StartPower:<2000,Chain.Interlude:not null}))return "Q239/C/WhiffFallback";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast is {Chain:not null,StartPower:<2000}))
            return "Q170/C/Retry";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain?.Interlude!=null))return "Q237/C/WhiffRecast";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Chain!=null))return "Q169/C/Recast";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Continuous==true))return "Q168/C/ContinuousExchange";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.ContinueSession==true))return "Q138/C/HelperThenRoots";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast?.Recovery!=null))return "Q137/C/ParentHelperFall";
        if (publicRound && fighters.Any(f=>f.SourceActualNeutralHost?.PublicRound?.Cast!=null))return "Q133/C/ParentHelperCast";
        if (publicRound) return actualMixedSession?"Q129/C/PublicPairSession":"Q127/C/PublicOpeningSession";
        if (actualNeutral) return actualMixedSession?"Q63/C/ActualMixedSession":actualMixedRecovery?"Q62/C/ActualMixedRecovery":actualMixedPayment?"Q61/C/ActualMixedPayment":actualMixedContact?"Q60/C/ActualMixedContact":actualMixedWhiff?"Q59/C/ActualMixedWhiff":actualMixedNeutral?"Q58/C/ActualMixedNeutral":actualQuietSession?"Q57/C/ActualQuietNearFarSession":actualQuietSet?"Q56/C/ActualQuietNearFarSource":actualQuietNear?"Q56/C/ActualQuietNearSource":actualQuietAttack&&actualRecovery?"Q55/C/ActualQuietRecoverySource":actualQuietAttack&&actualSettlement?"Q54/C/ActualQuietSettlementSource":actualQuietAttack&&actualContact?"Q53/C/ActualQuietContactSource":actualQuietAttack?"Q52/C/ActualQuietAttackSource":actualQuietWalk?"Q51/C/ActualQuietWalkSource":actualQuiet?"Q50/C/ActualQuietSource":actualNearSet?"Q49/C/ActualNearNormalSetSession":actualNear?"Q49/C/ActualNearNormalSession":actualSet?"Q48/C/ActualNormalSetSession":actualAlternate?"Q47/C/ActualAlternateNormalSession":actualSession?"Q46/C/ActualContactSession":actualRecovery?"Q45/C/ActualContactRecovery":actualSettlement?"Q44/C/ActualContactSettlement":actualContact?"Q43/C/ActualContactGeometry":actualNormal?"Q42/C/ActualNormalAttackHost":"Q41/C/ActualNeutralHost";
        if (ordinaryHit) return "Q38/C/SourceGroundHitReaction";
        if (guardReaction) return guardMotion?(guardPayment?"Q34/C/SourceGuardMotion+Payment":"Q34/C/SourceGuardMotion"):
            guardPayment?"Q33/C/SourceGuardPayment":"Q31/C/SourceGuardReaction";
        if (sequence) return "Q6/E/GroundReflection";
        if (literal) return "Q1/D/LiteralRoot";
        if (hit) return "Q1/D/HitContext";
        // D13 sets the historical launch bit during a hold, even before birth.
        // Keep all four forms distinct in the tagged format.
        if (branch) return (hold, launch) switch
        {
            (true, true) => "Q4/D/Branch+Hold+Launch",
            (true, false) => "Q4/D/Branch+Hold",
            (false, true) => "Q4/D/Branch+Launch",
            _ => "Q4/D/Branch"
        };
        if (impact) return launch ? "Q3/D/Impact+Launch" : "Q3/D/Impact";
        if (hold) return launch ? "Q3/D/Hold+Launch" : "Q3/D/Hold";
        if (launch) return "Q3/D/Launch";
        if (commands) return "Q1/D/RootReversal+SourceCommands";
        if (helpers) return "Q1/D/RootReversal+RootCommandHelper";
        if (reversal) return "Q1/D/RootReversal";
        if (normal != null)
            return normal.Pursuit == null ? "Q3/F/NormalThrow" : "Q3/F/NormalThrow+Pursuit";
        if (live?.Ledger?.Contract?.DashIssuer != null) return "Q3/F/LinkedThrow+Dash";
        if (imported != null) return "Q1/F/ImportedThrow";
        if (live?.Ledger?.Contract?.ProgramId != null) return "Q1/F/LiveThrow+RootContract+LinkedThrow";
        if (live?.Ledger != null) return "Q1/F/LiveThrow+RootContract";
        return live != null ? "Q1/F/LiveThrow" : null;
    }

    private static bool IsDispatch(string? schema) =>
        schema?.StartsWith("Q1/D/", StringComparison.Ordinal) == true ||
        schema?.StartsWith("Q3/D/", StringComparison.Ordinal) == true ||
        schema?.StartsWith("Q4/D/", StringComparison.Ordinal) == true;

    // The negative namespace also prevents a historical reader from treating a
    // tagged root as an ordinary C state when its discriminator is stripped.
    private static Wire Tagged(Wire wire)
    {
        if (wire.RootSchema == null) return wire;
        if (IsDispatch(wire.RootSchema)
            && wire.RootSchema != "Q1/D/LiteralRoot" && wire.Format != Format)
            throw new JsonException("Dispatch host requires the ordinary duel format.");
        return wire with { Format = -wire.Format };
    }

    // Used only to compare a validated payload with its original canonical
    // encoding. Historical numbers alone cannot identify a branch.
    private const long LegacyUnit = 335544320000L;
    private static Wire Historical(Wire current)
    {
        long offset = current.RootSchema switch
        {
            "Q1/D/LiteralRoot" => 335544320000L,
            "Q1/D/HitContext" when current.Format == Format => 671088640000L,
            "Q1/D/RootReversal" when current.Format == Format => 1342177280000L,
            "Q1/D/RootReversal+RootCommandHelper" when current.Format == Format => 4026531840000L,
            "Q1/D/RootReversal+SourceCommands" when current.Format == Format => 6710886400000L,
            "Q3/D/Hold" or "Q3/D/Hold+Launch" or "Q3/D/Launch" when current.Format == Format => 17448304640000L,
            "Q3/D/Impact" when current.Format == Format => 28185722880000L,
            "Q3/D/Impact+Launch" when current.Format == Format => 38923141120000L,
            "Q4/D/Branch" when current.Format == Format => 42949672960000L + 28185722880000L,
            "Q4/D/Branch+Hold" or "Q4/D/Branch+Launch" or "Q4/D/Branch+Hold+Launch"
                when current.Format == Format => 42949672960000L + 38923141120000L,
            "Q1/F/LiveThrow" => 335544320000L,
            "Q1/F/LiveThrow+RootContract" => 1006632960000L,
            "Q1/F/ImportedThrow" => 1342177280000L,
            "Q1/F/LiveThrow+RootContract+LinkedThrow" or "Q3/F/LinkedThrow+Dash" => 3690987520000L,
            "Q3/F/NormalThrow" or "Q3/F/NormalThrow+Pursuit" => 5368709120000L,
            _ => throw new JsonException("No historical encoding for this root shape.")
        };
        return current with { Format = checked(current.Format + offset), RootSchema = null };
    }

    // Historical replay tests can verify the old bytes without selecting
    // the legacy writer for new saves or changing production session state.
    internal static byte[] WriteHistorical(BattleState state)
    {
        if(state.SourceAdmittedRoute is not null)throw new ArgumentException("No historical encoding for admitted source route.");
        var encoded = Write(state);
        var current = Capture(state);
        return current.RootSchema == null ? encoded :
            JsonSerializer.SerializeToUtf8Bytes(Historical(current), Options);
    }
}
