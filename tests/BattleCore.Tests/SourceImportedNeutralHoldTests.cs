using System.Text.Json;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.Combat;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceImportedNeutralHoldTests
{
    private static SourceImportedContactReceipt Receipt()=>new(
        Frame:10,AttackerSeat:0,ReceiverSeat:1,AttackerOwner:"issuer",ReceiverOwner:"recipient",
        AttackerArchive:"a",ReceiverArchive:"b",AttackerState:100,AttackerTime:10,HitDefId:0,Priority:5,
        ReceiverState:101,ReceiverStateOwnerSeat:0,ReceiverStateOwner:"issuer",
        ReceiverAnimationOwnerSeat:1,ReceiverAnimationOwner:"recipient",ReceiverPriorAnimation:0,
        ReceiverFacing:-1,ReceiverX:10,ReceiverY:0,Guarded:false,Damage:0,
        ReceiverLifeBefore:100,ReceiverLifeAfter:100,AttackerPowerBefore:0,AttackerPowerAfter:0,
        ReceiverPowerBefore:0,ReceiverPowerAfter:0,AttackerFreeze:1,ReceiverShake:5,
        HitTime:24,SlideTime:10,ControlTime:24,XVelocity:0,YVelocity:0,XAcceleration:0,YAcceleration:.35f,
        Fall:false,AnimType:2,GroundType:1)
        {Juggle=new(10,10,0,10,false,false),NeutralHoldNext=102};

    [Fact]
    public void NeutralHoldIsZeroCountNotAnOrdinaryComboHit()
    {
        var receipt=Receipt();
        Assert.True(SourceImportedGroundExchange.IsBorrowedNeutralHold(receipt));
        Assert.True(SourceImportedGroundExchange.OwnReceiptDomains(receipt));
        Assert.Equal(0,receipt.HitCountContribution);
        var payment=new SourceImportedPaidContact(receipt,0,0,0,false,2);
        var chain=new SourceImportedRoundContinuity(100,100,[payment],default,default);
        Assert.Equal(0,chain.ReceivedHitCount(1));
        Assert.Equal(100,chain.Life(1));
        var ordinary=receipt with{NeutralHoldNext=null,ReceiverState=5000,ReceiverStateOwnerSeat=1,ReceiverStateOwner="recipient"};
        Assert.Equal(1,ordinary.HitCountContribution);
        Assert.True(SourceImportedGroundExchange.OwnReceiptDomains(ordinary));
        Assert.DoesNotContain("NeutralHoldNext",JsonSerializer.Serialize(ordinary));
        Assert.DoesNotContain("HitCountContribution",JsonSerializer.Serialize(ordinary));
        Assert.Equal(1,(chain with{Paid=[payment,new(ordinary,1,1,1,true,2)]}).ReceivedHitCount(1));
    }

    [Fact]
    public void CountedRepeatRequiresSameOriginalCaptureAndContributesOne()
    {
        var first=Receipt();
        var repeat=first with{Frame=11,AttackerState=102,NeutralHoldEntryFrame=10,AirType=2,
            Damage=40,ReceiverLifeAfter=60};
        Assert.True(SourceImportedGroundExchange.ContinuesNeutralHold(repeat,first));
        Assert.Equal(1,repeat.HitCountContribution);
        Assert.Equal(0,first.HitCountContribution);
        var chain=new SourceImportedRoundContinuity(100,100,
            [new(first,0,0,0,false,2),new(repeat,1,1,1,true,2)],default,default);
        Assert.Equal(1,chain.ReceivedHitCount(1));
        Assert.Equal(60,chain.Life(1));
        Assert.False(SourceImportedGroundExchange.ContinuesNeutralHold(repeat with{NeutralHoldEntryFrame=9},first));
        Assert.False(SourceImportedGroundExchange.ContinuesNeutralHold(repeat with{AttackerOwner="other"},first));
        Assert.False(SourceImportedGroundExchange.ContinuesNeutralHold(repeat with{NeutralHoldNext=105},first));
        Assert.False(SourceImportedGroundExchange.ContinuesNeutralHold(repeat,first with{NeutralHoldNext=null}));
        Assert.False(SourceImportedGroundExchange.OwnReceiptDomains(repeat with{NeutralHoldNext=null}));
    }

    [Fact]
    public void ReleaseReturnsStateOwnerAndCountsTheFinalHit()
    {
        var first=Receipt();
        var release=first with{Frame=20,AttackerState=102,ReceiverState=5020,ReceiverStateOwnerSeat=1,
            ReceiverStateOwner="recipient",NeutralHoldNext=null,NeutralHoldReleaseFrame=10,AirType=2,
            Fall=true,FallFacts=new(false,4,0,10,null,-4.5f),YVelocity=-5.5f,Damage=20,ReceiverLifeAfter=80,
            Juggle=new(10,10,0,10,true,false)};
        Assert.True(SourceImportedGroundExchange.ReleasesNeutralHold(release,first));
        Assert.True(SourceImportedGroundExchange.OwnReceiptDomains(release));
        Assert.Equal(1,release.HitCountContribution);
        Assert.False(SourceImportedGroundExchange.ReleasesNeutralHold(release with{NeutralHoldReleaseFrame=9},first));
        Assert.False(SourceImportedGroundExchange.OwnReceiptDomains(release with{ReceiverStateOwnerSeat=0}));
        Assert.False(SourceImportedGroundExchange.OwnReceiptDomains(release with{Fall=false}));
    }

    [Fact]
    public void ConditionalHelperHoldIsCountedAndRestrictedToForeignOwner()
    {
        var birth=new SourceRootHelperBirth(1,3,300,0,1,2105,1,0,5,new string('a',64),new string('b',64),"helper",
            0,0,1,true,0,0,100,100){CreatorState=2100,CreatorSite=0};
        var hold=Receipt() with{NeutralHoldNext=null,ConditionalHelperHold=true,Helper=birth,
            Damage=20,ReceiverLifeAfter=80,AttackerFreeze=0,FallFacts=new(true,4,0,10,null,-4.5f)};
        Assert.True(SourceImportedGroundExchange.IsConditionalHelperHold(hold));
        Assert.True(SourceImportedGroundExchange.OwnReceiptDomains(hold));
        Assert.Equal(1,hold.HitCountContribution);
        var repeat=hold with{ConditionalHelperRepeat=true,Frame=hold.Frame+1,Damage=36,ReceiverLifeBefore=80,ReceiverLifeAfter=44};
        Assert.True(SourceImportedGroundExchange.RepeatsConditionalHelperHold(repeat,hold));
        Assert.False(SourceImportedGroundExchange.RepeatsConditionalHelperHold(repeat with{Helper=birth with{InstanceId=2}},hold));
        Assert.False(SourceImportedGroundExchange.RepeatsConditionalHelperHold(repeat with{ConditionalHelperRepeat=false},hold));
        Assert.False(SourceImportedGroundExchange.RepeatsConditionalHelperHold(repeat,hold with{ConditionalHelperHold=false}));
        var history=new SourceImportedRoundContinuity(100,100,
            [new(hold,0,0,0,false,2),new(repeat,1,1,0,true,2)],default,default);
        Assert.Equal(2,history.ReceivedHitCount(1));
        Assert.Equal(44,history.Life(1));
        foreach(var forged in new[]{hold with{Helper=null},hold with{Guarded=true},hold with{NeutralHoldNext=102},
            hold with{ReceiverStateOwnerSeat=1},hold with{AttackerFreeze=1},hold with{Damage=0,ReceiverLifeAfter=100}})
            Assert.False(SourceImportedGroundExchange.OwnReceiptDomains(forged));
    }

    [Fact]
    public void LatentHelperFallRequiresNonFallingUnguardedZeroClock()
    {
        var reaction=new SourceActionReactionFacts(12,24,23,23,20,2,2,0,0,0,.35f,false,false)
            {FallFacts=new(true,4,0,50,null,-4.5f)};
        Assert.False(reaction.Valid);
        var proved=reaction with{ConditionalHelperLatentFall=true};
        Assert.True(proved.Valid);
        Assert.False((proved with{Guarded=true}).Valid);
        Assert.False((proved with{Fall=true}).Valid);
        Assert.False((proved with{FallFacts=proved.FallFacts! with{Elapsed=1}}).Valid);
        Assert.False((proved with{FallFacts=null}).Valid);
        Assert.DoesNotContain("ConditionalHelperLatentFall",JsonSerializer.Serialize(reaction));
    }

    [Fact]
    public void ReleasedRecoveryTimelineHasSeparateBoundedExtension()
    {
        var samples=Enumerable.Range(11,257).Select(f=>new SourceImportedRoundInput(f,default,default)).ToArray();
        var t=new SourceImportedThrowTimeline([1],samples,null);
        Assert.False(t.Valid(10,268));
        Assert.True((t with{Released=true}).Valid(10,268));
        var huge=Enumerable.Range(11,385).Select(f=>new SourceImportedRoundInput(f,default,default)).ToArray();
        Assert.False((t with{Released=true,Inputs=huge}).Valid(10,396));
    }

    [Fact]
    public void NeutralHoldMarkerCannotBroadenOtherReceiptDomains()
    {
        var r=Receipt();
        foreach(var forged in new[]{r with{Guarded=true},r with{Damage=1,ReceiverLifeAfter=99},
            r with{ReceiverStateOwnerSeat=1,ReceiverStateOwner="recipient"},r with{YVelocity=-1},
            r with{NeutralHoldNext=-1},r with{Juggle=null},r with{Fall=true},r with{GuardPoint=true}})
        {
            Assert.False(SourceImportedGroundExchange.IsBorrowedNeutralHold(forged));
            Assert.False(SourceImportedGroundExchange.OwnReceiptDomains(forged));
        }
    }
}
