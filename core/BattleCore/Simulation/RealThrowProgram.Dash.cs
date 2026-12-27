using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

// Admission for the four observed pad families. This compact receipt records
// physical edges. It carries no result, contact frame, position or victim clock.
public sealed record RootDash(int Tap,int Stop=-1)
{
    internal const int OpeningButton=54, StopTicks=3, Lead=3, TapInterval=3;
    internal int Start => Tap+TapInterval;
    internal int Cast => Stop+StopTicks;
    internal bool Running(int frame) => frame>=Start && (Stop<0 || frame<Stop);
    internal bool Moves(int frame) => frame==Tap || Running(frame) && frame>=Start+Lead;
    internal static readonly FixedPoint RunSpeed=FixedPoint.FromFraction(1621,256);

    // The ordinary solver samples the previous zero-based MovementTicks.
    // State 100 first moves at elapsed 3 and permits a stop at elapsed 13.
    // Unused jump and backdash parameters are required by the movement
    // record. No such pads reach it. Only run/stop is certified here.
    internal static readonly AdvancedMovementDefinition Movement=new(RunSpeed,Lead-1,StopTicks,
        runMinimumFrames:12,doubleTapWindowFrames:10,
        backDashHorizontalSpeed:1,backDashVerticalSpeed:1,backDashGravity:1,
        backDashHorizontalRetention:FixedPoint.FromFraction(1,2),backDashStartupFrames:0,
        backDashLandingFrames:1,downPrefixWindowFrames:0,hyperJumpHorizontalMultiplier:1);

    internal FixedPoint CastX(RootThrowRoute route) =>
        (route.WalkStep*40-route.Source!.Separation)/2+route.WalkStep+RunSpeed*(Stop-Start-Lead);

    internal static ThrowAnimation? Cursor(FighterState actor)
    {
        int t=actor.LogicStateTicks;
        if (actor.LogicState==FighterLogicState.RunStop)
            return new(actor.Id,101,1,t%StopTicks);
        if (actor.LogicState!=FighterLogicState.Running) return null;
        // AIR 100 loops from element 2, with three two-tick elements.
        return t<Lead ? new(actor.Id,100,1,t) : new(actor.Id,100,2+(t-Lead)%6/2,(t-Lead)%2);
    }
}

public sealed partial record RootThrowLedger
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public RootDash? Dash { get; init; }

    private int FirstContact => RootDash.OpeningButton+Contract.Route.Startup;
    private int Stand => FirstContact+Contract.Route.MaxFrames-1;
    private int EarlyStop => Stand+1-Contract.Route.Startup-RootDash.StopTicks;

    // The two possible release timings are one tick apart. A 25- or
    // 26-sample second press gives different distances at each timing.
    private bool ValidStop(RootDash d,int tick) =>
        (tick==EarlyStop || tick==EarlyStop+1) && tick-d.Start is 25 or 26;
    private int FirstTap => EarlyStop-26-RootDash.TapInterval;
    private int LastTap => EarlyStop+1-25-RootDash.TapInterval;

    internal RootThrowLedger AdvanceDash(FrameInput input,int a)
    {
        int t=input.Frame;
        var forward=a==0 ? InputBits.Right : InputBits.Left;
        var back=a==0 ? InputBits.Left : InputBits.Right;
        var key=input.ForPlayer(a);
        InputBits Quarter(int age) => age switch {
            0=>InputBits.Down, 1=>InputBits.Down|back, 2=>back, 3=>InputBits.LightPunch, _=>0
        };
        if (input.ForPlayer(1-a)!=0)
            throw new NotSupportedException("No receiver input in the dash evidence.");
        if (Dash==null && t>=FirstTap && t<=LastTap && key==forward)
            return this with { Dash=new(t) };
        if (Dash is { Stop:-1 } d && key==InputBits.Down && ValidStop(d,t))
            return this with { Dash=d with {Stop=t} };

        InputBits expected=Dash switch {
            null when t<LastTap => t is >=4 and <44 ? forward : Quarter(t-(RootDash.OpeningButton-3)),
            { Stop:-1 } run when t<Math.Min(EarlyStop+1,run.Start+26) => t<run.Start ? 0 : forward,
            { Stop:>=0 } brake => Quarter(t-brake.Stop),
            _=>throw new NotSupportedException("Missed the measured run or brake window.")
        };
        return key==expected ? this : throw new NotSupportedException("Unverified dash input or further cast.");
    }

    internal bool AllowsLate(int issuer,int start,int frame) =>
        issuer==Contract.DashIssuer && Dash is { Stop:>=0 } d && start==d.Cast &&
        LeftReceived+RightReceived==1 && frame-start-Contract.Route.Startup is 1 or 2 &&
        !RootWakeupMask.At(Contract.Route,FirstContact,frame).BlocksThrow;

    private int LateFor(int receiver,int received,int last) =>
        received==2 && Contract.DashIssuer==1-receiver && Dash!=null
            ? last-Dash.Cast-Contract.Route.Startup : 0;

    private void ValidateDash(BattleState s,RootThrowRound round)
    {
        if (Contract.DashIssuer is not int a)
        {
            if (Dash!=null) throw new ArgumentException("Dash outside its session.");
            return;
        }
        int t=s.Frame-1;
        var f=s.Fighter(a);
        int contact=a==0 ? LastRight : LastLeft;
        if (round.Captures is <0 or >2 || round.Captures>0 && (round.Issuer!=a ||
            (a==0 ? LeftReceived : RightReceived)!=0) ||
            (round.Captures==0)!=(t<FirstContact) || round.Captures==1 && contact!=FirstContact)
            throw new ArgumentException("Invalid pursuit history.");
        if (Dash==null)
        {
            if (t>=LastTap || round.Captures>1 || f.LogicState.IsRunningState())
                throw new ArgumentException("Missing run receipt.");
            return;
        }

        var d=Dash;
        bool running=d.Running(t), stopping=d.Stop>=0 && t>=d.Stop && t<d.Cast;
        if (d.Tap<FirstTap || d.Tap>LastTap || d.Tap>t ||
            (d.Stop==-1 ? t>=Math.Min(EarlyStop+1,d.Start+26) : d.Stop>t || !ValidStop(d,d.Stop)) ||
            (f.LogicState==FighterLogicState.Running)!=running || (f.LogicState==FighterLogicState.RunStop)!=stopping ||
            running && (f.MovementTicks!=t-d.Start || f.LogicStateTicks!=f.MovementTicks+1) ||
            stopping && (f.StunRemainingFrames!=d.Cast-t || f.LogicStateTicks!=t-d.Stop+1))
            throw new ArgumentException("Invalid 100/101 receipt or clock.");
        var route=Contract.Route;
        // Validate the receipt from the preserved cast position, enabled
        // window, standing boxes and first throw's 5120 slots. This never
        // creates an acquisition. Only StepOrdinary can settle a ThrowHit.
        int legal=-1;
        if (d.Stop>=0 && t>=d.Cast+route.Startup &&
            route.Source!.StandingOverlap(d.CastX(route),Contract.Envelope,Facing.Right))
            for (int frame=d.Cast+route.Startup;frame<=t && frame<d.Cast+route.Startup+route.Active;frame++)
                if (!RootWakeupMask.At(route,FirstContact,frame).BlocksThrow)
                {
                    legal=frame;
                    break;
                }
        if (round.Captures==1)
        {
            bool casting=d.Stop>=0 && t>=d.Cast && t<d.Cast+route.Startup+route.Active+route.Recovery;
            if (legal>=0 || casting!=f.IsInMove || casting && (f.MoveStartedFrame!=d.Cast ||
                f.PositionX*(int)f.Facing!=d.CastX(route)))
                throw new ArgumentException("Inconsistent pursuit start.");
        }
        else if (d.Stop<0 || LateFor(1-a,2,contact) is not (1 or 2) || contact!=legal ||
            round.Execution is {} e && (e.Grab==null || e.Grab.FromX*e.Grab.Facing!=d.CastX(route) ||
                e.Grab.ToX*e.Grab.Facing!=Contract.Envelope))
            throw new ArgumentException("Invalid late contact.");
    }
}
