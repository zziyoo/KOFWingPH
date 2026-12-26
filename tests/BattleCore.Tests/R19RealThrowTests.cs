using System.Text;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19RealThrowTests
{
    // No fallback to a hand-authored program when the private archive is absent.
    public sealed class ImageTheoryAttribute : TheoryAttribute
    {
        public ImageTheoryAttribute()
        {
            if (Environment.GetEnvironmentVariable("R19_REAL_PROGRAM")==null)
                Skip="Compile the authorized archive with --root-throw-1500 --hidden first.";
        }
    }

    private static byte[] Image() => File.ReadAllBytes(Environment.GetEnvironmentVariable("R19_REAL_PROGRAM")!);
    private static readonly RootThrowContract Profile=new("First","Second");

    [Fact]
    public void NoFixtureOrBareProvenanceCanBeLinked()
    {
        Assert.Throws<InvalidDataException>(()=>RealThrowProgram.Link([]));
        Assert.Throws<InvalidDataException>(()=>RealThrowProgram.Link("{\"Hidden\":true}"u8));
        Assert.Throws<ArgumentException>(()=>SourceRootThrowPair.OpenContract(true,
            Profile with {ProgramId=RealThrowProgram.ImageSha256}));
    }

    private static FrameInput Pad(int t,int seat,int walk)
    {
        var forward=seat==0 ? InputBits.Right : InputBits.Left;
        var back=seat==0 ? InputBits.Left : InputBits.Right;
        var keys=t switch {
            51 => InputBits.Down, 52 => InputBits.Down|back, 53 => back, 54 => InputBits.LightPunch,
            _ when t>=4 && t<4+walk => forward, _ => InputBits.None
        };
        return seat==0 ? new(t,keys,0) : new(t,0,keys);
    }

    [ImageTheory]
    [InlineData(0,11,false)]
    [InlineData(1,11,false)]
    [InlineData(0,12,true)]
    [InlineData(1,12,true)]
    public void SourceActiveWindowAndSettledHitOwnBothPendingStates(int a,int walk,bool hit)
    {
        var program=RealThrowProgram.Link(Image());
        var match=program.Open(true,Profile);
        match.StepExact(94,t=>Pad(t,a,walk));
        Assert.Null(match.CurrentState.SourceTargets);
        match.StepExact(1,t=>Pad(t,a,walk));
        var step=match.LastCommittedStep!;
        Assert.Equal(hit,step.Events.Any(x=>x.Type==BattleEventType.ThrowHit && x.Amount==0));
        if (!hit)
        {
            for (int i=0;i<3;i++)
            {
                Assert.Equal(FighterLogicState.Active,match.CurrentState.Fighter(a).LogicState);
                Assert.Null(match.CurrentState.SourceTargets);
                match.StepExact(1,FrameInput.Empty);
            }
            Assert.Equal(FighterLogicState.Recovery,match.CurrentState.Fighter(a).LogicState);
            return;
        }
        var e=step.State.RootThrow!.Execution!;
        var link=Assert.Single(step.State.SourceTargets!);
        Assert.Equal((a,1-a,1500,94),(link.AttackerSeat,link.TargetSeat,link.HitId!.Value,link.AcquiredFrame));
        Assert.Equal((1501,1502,a,true),(e.IssuerState,e.StateNumber,e.LibrarySeat,e.Pending));
        Assert.Null(e.BoundTo);
        var wire=BattleCheckpoint.Write(step.State);
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(wire));
        var restored=program.Restore(wire);
        Assert.Throws<ArgumentException>(()=>SourceRootThrowPair.OpenContract(true,Profile,restored));
        Assert.Throws<ArgumentException>(()=>program.Open(false,Profile,restored));
        Assert.Throws<ArgumentException>(()=>program.Open(true,Profile with {Left="Other"},restored));
        match=program.Open(true,Profile,restored);
        match.StepExact(1,FrameInput.Empty);
        var bind=match.CurrentState.RootThrow!.Execution!;
        Assert.Equal(a,bind.BoundTo);
        Assert.Equal(85,(bind.X-bind.IssuerX.ToDouble())*(a==0 ? 1 : -1));
        match.StepExact(1,FrameInput.Empty);
        Assert.Null(match.CurrentState.RootThrow!.Execution!.BoundTo);
    }

    [ImageTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void CannotCounterfeitTheHeldBodyOrReplayThePaidEdge(int a)
    {
        var program=RealThrowProgram.Link(Image());
        var match=program.Open(true,Profile);
        match.StepExact(197,t=>Pad(t,a,15));
        var paid=match.CurrentState;
        var round=paid.RootThrow!;
        var e=round.Execution!;
        Assert.Equal((-221,221,196),(e.Payment!.Request,e.Payment.Damage,e.Payment.Frame));
        Assert.Single(match.LastCommittedStep!.Events.Where(x=>x.Type==BattleEventType.ThrowDamage));
        void Reject(SourceRootThrowExecution forged) => Assert.Throws<ArgumentException>(()=>
            BattleCheckpoint.Write(paid with { RootThrow=round with { Execution=forged } }));
        Reject(e with { Payment=null });
        Reject(e with { Payment=e.Payment with { Damage=0 } });
        Reject(e with { LibrarySeat=1-a, StateNumber=5100 });
        Reject(e with { Grab=e.Grab with { HitId=800 } });
        Reject(e with { Grab=e.Grab with { Issuer=1-a } });
        var restored=program.Open(true,Profile,program.Restore(BattleCheckpoint.Write(paid)));
        restored.StepExact(1,FrameInput.Empty);
        Assert.DoesNotContain(restored.LastCommittedStep!.Events,x=>x.Type==BattleEventType.ThrowDamage);
        Assert.Equal(1279,restored.CurrentState.Fighter(1-a).Health);
        Assert.Throws<NotSupportedException>(()=>restored.StepExact(1,t=>
            a==0 ? new(t,0,InputBits.LightPunch) : new(t,InputBits.LightPunch,0)));
    }

    [ImageTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void RefuseConcurrentAttackersOutsideTheCertifiedHitDefDomain(int a)
    {
        var match=RealThrowProgram.Link(Image()).Open(true,Profile);
        Assert.Throws<NotSupportedException>(()=>match.StepExact(95,t=>new(
            t,Pad(t,0,a==0 ? 12 : 0).Player1,Pad(t,1,a==1 ? 12 : 0).Player2)));
        Assert.Null(match.CurrentState.SourceTargets);
    }

    [ImageTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void LinkedWireMustPreserveBothOpeningPositions(int a)
    {
        var program=RealThrowProgram.Link(Image());
        var match=program.Open(true,Profile);
        var image=JsonNode.Parse(BattleCheckpoint.Write(match.CurrentState))!;
        var f=image["Fighters"]![a]!["State"]!;
        f["PositionX"]=f["PositionX"]!.GetValue<long>()/2;
        Assert.Throws<ArgumentException>(()=>program.Restore(Encoding.UTF8.GetBytes(image.ToJsonString())));
    }

    [ImageTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void DoNotAssumeTheWakeupThrowImmunityHasExpired(int a)
    {
        // Chase the first return and start a second cast before the receiver
        // rises. Its first active frame would be only 11 ticks after standing.
        var match=RealThrowProgram.Link(Image()).Open(true,Profile);
        match.StepExact(292,t=>Pad(t,a,40));
        var forward=a==0 ? InputBits.Right : InputBits.Left;
        FrameInput Chase(int t)
        {
            if (t<340) return a==0 ? new(t,forward,0) : new(t,0,forward);
            return Pad(t-289,a,0) with {Frame=t};
        }
        Assert.Throws<NotSupportedException>(()=>match.StepExact(92,Chase));
        Assert.Equal(1,match.CurrentState.RootThrow!.Captures);
    }

    [ImageTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void RejectMovingReceiverBeforePublishingAContact(int a)
    {
        var match=RealThrowProgram.Link(Image()).Open(true,Profile);
        match.StepExact(94,t=>Pad(t,a,15));
        Assert.Throws<NotSupportedException>(()=>match.StepExact(1,t=>
            a==0 ? new(t,0,InputBits.Left) : new(t,InputBits.Right,0)));
        Assert.Equal(94,match.CurrentState.Frame);
        Assert.Null(match.CurrentState.SourceTargets);
    }

    [ImageTheory]
    [InlineData("Entry","Attr",257)]
    [InlineData("Route","Borrowed",1501)]
    [InlineData("Route","Offset",86)]
    [InlineData("Route","PaymentTick",102)]
    [InlineData("Payment","Divisor",144)]
    [InlineData("Motion","PauseModulus",3)]
    public void AlteredBodyCannotReuseAnArchiveReceipt(string section,string field,int replacement)
    {
        var image=Image();
        var body=JsonNode.Parse(image)!;
        var old=body[section]![field]!.GetValue<int>();
        Assert.NotEqual(old,replacement);
        var text=Encoding.UTF8.GetString(image);
        var changed=text.Replace($"\"{field}\": {old}",$"\"{field}\": {replacement}");
        Assert.NotEqual(text,changed);
        Assert.Throws<InvalidDataException>(()=>RealThrowProgram.Link(Encoding.UTF8.GetBytes(changed)));
    }
}
