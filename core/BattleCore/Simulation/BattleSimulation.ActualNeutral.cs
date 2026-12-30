using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private SourceActualNeutralProgram? _actualNeutral {get;init;}
    private SourceActualNeutralProgram? _actualNeutralSecond {get;init;}
    private bool _mixedWhiff {get;init;}
    private bool _mixedContact {get;init;}
    private bool _mixedPayment {get;init;}
    private bool _mixedRecovery {get;init;}
    private bool _mixedSession {get;init;}
    /// <summary>Explicit hidden source-controlled horizontal duel. The
    /// configuration is a carrier with actual source life/body width; it has
    /// no legacy moves, input recognition or ordinary battle fallback.</summary>
    public static BattleSimulation ForActualNeutral(SourceActualNeutralProgram source,StageDefinition stage)
    {
        ArgumentNullException.ThrowIfNull(source);ArgumentNullException.ThrowIfNull(stage);
        if(source.PublicBirth!=null)throw new ArgumentException("Independent public owners require both roots.");
        if(!source.HasHorizontalInputProof&&!source.HasQuietSource||stage.MaximumFighterSeparation is not null||stage.MinimumFighterSeparation>FixedPoint.FromInt(source.MinimumActualGap)||
            SourceFloat32.Project(SourceFloat32.FromFixed(stage.MinX))!=stage.MinX||SourceFloat32.Project(SourceFloat32.FromFixed(stage.MaxX))!=stage.MaxX)
            throw new ArgumentException("Unproved actual neutral input/geometry host.");
        var carrier=new FighterDefinition("HiddenActualNeutralCarrier",[],[],groundBodyWidths:new GroundBodyWidths(source.SourceFront,source.SourceBack));
        return new BattleSimulation(new FightRoster(carrier,carrier),stage,manageSourceTargets:false){_actualNeutral=source};
    }

    public static BattleSimulation ForActualMixedNeutral(SourceActualNeutralProgram first,SourceActualNeutralProgram second,StageDefinition stage)=>ForActualMixed(first,second,stage,false);
    public static BattleSimulation ForActualMixedWhiff(SourceActualNeutralProgram first,SourceActualNeutralProgram second,StageDefinition stage)=>ForActualMixed(first,second,stage,true);
    public static BattleSimulation ForActualMixedContact(SourceActualNeutralProgram first,SourceActualNeutralProgram second,StageDefinition stage)=>ForActualMixed(first,second,stage,true,true);
    public static BattleSimulation ForActualMixedSettlement(SourceActualNeutralProgram first,SourceActualNeutralProgram second,StageDefinition stage)=>ForActualMixed(first,second,stage,true,true,true);
    public static BattleSimulation ForActualMixedRecovery(SourceActualNeutralProgram first,SourceActualNeutralProgram second,StageDefinition stage)=>ForActualMixed(first,second,stage,true,true,true,true);
    public static BattleSimulation ForActualMixedSession(SourceActualNeutralProgram first,SourceActualNeutralProgram second,StageDefinition stage)=>ForActualMixed(first,second,stage,true,true,true,true,true);
    private static BattleSimulation ForActualMixed(SourceActualNeutralProgram first,SourceActualNeutralProgram second,StageDefinition stage,bool whiff,bool contact=false,bool payment=false,bool recovery=false,bool session=false)
    {
        ArgumentNullException.ThrowIfNull(first);ArgumentNullException.ThrowIfNull(second);ArgumentNullException.ThrowIfNull(stage);
        if(first.HasRecoverySlots!=second.HasRecoverySlots || first.HasFundedPause!=second.HasFundedPause || first.HasWhiffRecast!=second.HasWhiffRecast || first.HasHitFunding!=second.HasHitFunding ||
           first.HasWhiffRecast && stage.MinimumFighterSeparation!=FixedPoint.FromInt(first.SourceFront+second.SourceFront) ||
           first.HasReentry!=second.HasReentry ||
           first.HasBufferRestart!=second.HasBufferRestart ||
           first.HasAfterWhiff!=second.HasAfterWhiff ||
           first.HasReactionWhiff!=second.HasReactionWhiff ||
           first.HasInterruptReaction!=second.HasInterruptReaction || first.HasRecoveryOverlap!=second.HasRecoveryOverlap || first.HasLateWall!=second.HasLateWall || first.HasPartialWall!=second.HasPartialWall || first.HasWallWalk!=second.HasWallWalk ||
           first.HasGroundSeparation!=second.HasGroundSeparation ||
           first.HasPushRecheck!=second.HasPushRecheck ||
           first.HasRunBrake!=second.HasRunBrake ||
           first.HasActiveIntercept!=second.HasActiveIntercept || first.HasThirdScan!=second.HasThirdScan || first.HasWalkIntercept!=second.HasWalkIntercept || first.HasRunWhiff!=second.HasRunWhiff || first.HasAirBrake!=second.HasAirBrake || first.HasAirPush!=second.HasAirPush || first.HasAirIntercept!=second.HasAirIntercept || first.HasAirReply!=second.HasAirReply || first.HasPursuitChoices!=second.HasPursuitChoices || first.HasPursuit!=second.HasPursuit || first.HasNeutralRetreat!=second.HasNeutralRetreat || first.HasGuardMotion!=second.HasGuardMotion || first.HasGuardWalk!=second.HasGuardWalk || first.HasGuardRetake!=second.HasGuardRetake || first.HasGuardStart!=second.HasGuardStart || first.HasContactRelease!=second.HasContactRelease || first.HasStandingReversal!=second.HasStandingReversal || first.HasReversal!=second.HasReversal || first.HasGuardEdges!=second.HasGuardEdges || first.HasLowNormal!=second.HasLowNormal || first.HasCrouchExit!=second.HasCrouchExit || first.HasRoutes!=second.HasRoutes || first.HasLaunch!=second.HasLaunch || first.HasRelease!=second.HasRelease || first.HasReselect!=second.HasReselect || first.HasClose!=second.HasClose || first.HasClose &&
           stage.MinimumFighterSeparation>FixedPoint.FromInt(first.SourceFront+second.SourceFront))
            throw new ArgumentException("Incompatible body geometry.");
        if(first.HasRecast!=second.HasRecast || first.HasContinuous!=second.HasContinuous || first.CastPower!=second.CastPower || first.HasCastRecovery!=second.HasCastRecovery || first.HasCastSession!=second.HasCastSession)throw new ArgumentException("Incompatible opening power.");
        if((first.HasPublicEntry || second.HasPublicEntry) &&
            (!session || first.PublicBirth==null || second.PublicBirth==null ||
             stage.MinX!=FixedPoint.FromInt(-600) || stage.MaxX!=FixedPoint.FromInt(600)))
            throw new ArgumentException("Incompatible public opening programs.");
        SourceActualNeutralProgram.RequireMixedNeutralOwners(first,second,whiff,contact,payment,recovery,session);
        if(stage.MaximumFighterSeparation is not null||stage.MinimumFighterSeparation>FixedPoint.FromInt(contact?(first.HasContinuous?67:69):240)||
            SourceFloat32.Project(SourceFloat32.FromFixed(stage.MinX))!=stage.MinX||SourceFloat32.Project(SourceFloat32.FromFixed(stage.MaxX))!=stage.MaxX)
            throw new ArgumentException("Unproved mixed neutral stage.");
        FighterDefinition Carrier(SourceActualNeutralProgram p,string id)=>new(id,[],[],groundBodyWidths:new GroundBodyWidths(p.SourceFront,p.SourceBack));
        return new BattleSimulation(new FightRoster(Carrier(first,"HiddenActualMixedP1"),Carrier(second,"HiddenActualMixedP2")),stage,manageSourceTargets:false)
            {_actualNeutral=first,_actualNeutralSecond=second,_mixedWhiff=whiff,_mixedContact=contact,_mixedPayment=payment,_mixedRecovery=recovery,_mixedSession=session};
    }

    public BattleState CreatePublicOpeningStart(float p1X,float p2X,int randomSeed)
    {
        bool mixed=_actualNeutralSecond!=null;
        if(_actualNeutral is not {HasPublicEntry:true} p ||
            _stage.MinX!=FixedPoint.FromInt(-600) || _stage.MaxX!=FixedPoint.FromInt(600) ||
            p1X!=-p2X || (mixed ? !_mixedSession || randomSeed!=1 && !(p.HasWhiffRecast && randomSeed==123) || (p.CastPower!=null?p2X!=SourceActualNeutralProgram.CastStartDistance && (p.HasCastSession || p2X!=150 || p.CastPower==0):p2X is not (35 or 38 or 39 or 60))
                               : p2X is not (22 or 35 or 60)))
            throw new ArgumentException("Unproved first-round stage or roster.");
        var a=p.PublicStart(1,p1X);
        var second=_actualNeutralSecond??p;
        var b=second.PublicStart(-1,p2X);
        var rng=SourceRandomState.Begin(randomSeed);
        RequireActualGeometry(a.Root,b.Root);
        SealPublicPair(ref a,ref b,rng);
        var state=new BattleState(0,[a.Project(0,p.SourceLife),b.Project(1,second.SourceLife)],BattleState.CurrentStateVersion)
            {SourceRandom=rng};
        state.ValidateActualNeutralHost();
        return state;
    }

    private static void SealPublicPair(ref SourceActualNeutralHostState a,ref SourceActualNeutralHostState b,
        SourceRandomState random)
    {
        var digest=SourcePublicRound.Digest(a,b,random);
        a=a with{PublicRound=a.PublicRound! with{PairDigest=digest}};
        b=b with{PublicRound=b.PublicRound! with{PairDigest=digest}};
    }

    public BattleState CreateActualNeutralStart(float p1X,float p2X,int randomSeed,int[] p1Variables,int[] p2Variables)
    {
        if(_actualNeutral is not {} source)throw new ArgumentException("No actual neutral source host.");
        // An explicitly supplied already-controlled root entry, not an intro
        // or native birth simulation. Start without historical button edges.
        var second=_actualNeutralSecond??source;bool mixed=_actualNeutralSecond!=null;
        var a=new SourceActualNeutralHostState(source.Enter(1,p1X,p1Variables),0){MixedNeutral=mixed,MixedWhiff=_mixedWhiff,MixedContact=_mixedContact,MixedPayment=_mixedPayment,MixedRecovery=_mixedRecovery,MixedSession=_mixedSession,Punch=source.HasNormalAttack?new():null,ContactGeometry=source.HasContactGeometry,ContactSettlement=source.HasContactSettlement,ContactRecovery=source.HasContactRecovery,ContactSession=source.HasContactSession,AttackProfile=source.AttackProfile,QuietSource=source.HasQuietSource,QuietWalk=source.HasQuietWalk,QuietAttack=source.HasQuietAttack};
        var b=new SourceActualNeutralHostState(second.Enter(-1,p2X,p2Variables),0){MixedNeutral=mixed,MixedWhiff=_mixedWhiff,MixedContact=_mixedContact,MixedPayment=_mixedPayment,MixedRecovery=_mixedRecovery,MixedSession=_mixedSession,Punch=second.HasNormalAttack?new():null,ContactGeometry=second.HasContactGeometry,ContactSettlement=second.HasContactSettlement,ContactRecovery=second.HasContactRecovery,ContactSession=second.HasContactSession,AttackProfile=second.AttackProfile,QuietSource=second.HasQuietSource,QuietWalk=second.HasQuietWalk,QuietAttack=second.HasQuietAttack};
        var state=new BattleState(0,[a.Project(0,source.SourceLife),b.Project(1,second.SourceLife)],BattleState.CurrentStateVersion)
            {SourceRandom=SourceRandomState.Begin(randomSeed)};
        state.ValidateActualNeutralHost();RequireActualGeometry(a.Root,b.Root);return state;
    }

    private void RequireActualGeometry(SourceActualNeutralFrame a,SourceActualNeutralFrame b,SourcePublicCast? cast=null)
    {
        if(_actualNeutral is not {} source||a.Facing!=1||b.Facing!=-1)throw new ArgumentException("Unproved actual neutral facing.");
        float x=BitConverter.UInt32BitsToSingle(a.PositionX),y=BitConverter.UInt32BitsToSingle(b.PositionX);
        float min=BitConverter.UInt32BitsToSingle(SourceFloat32.FromFixed(_stage.MinX)),max=BitConverter.UInt32BitsToSingle(SourceFloat32.FromFixed(_stage.MaxX));
        int margin=Math.Max(source.SourceFront,source.SourceBack);
        var second=_actualNeutralSecond??source;int margin2=Math.Max(second.SourceFront,second.SourceBack);
        if(source.HasOwnedRoot||second.HasOwnedRoot)
        {
            margin=Math.Max(11,margin);margin2=Math.Max(11,margin2);
        }
        // Only the sampled, source-bound withdrawal can pin a receiver.
        if(source.HasWallWalk && cast?.Chain?.Sequence?.Wall is {Start:>=0})
        {
            if(source.HasQuietSource)margin2=0;
            else margin=0;
        }
        float minimum=_actualNeutralSecond!=null?(_mixedContact?source.MixedGap(a):240):source.MinimumActualGap;
        // Minimum observed only during the parent's remaining slide against
        // a shaking target. Never relax standing attack or walk geometry.
        if(source.HasRecast && (a.State==2010 && b.State is 5000 or 150 || b.State==2010 && a.State is 5000 or 150))
            minimum=Math.Max(68.209915f,source.SourceFront+second.SourceFront+1);
        if(source.HasWhiffRecast && cast?.Chain is {Earlier:not null} && (a.State==2010 || b.State==2010))
            minimum=source.HasQuietSource?source.RecastGap(second,b):second.RecastGap(source,a);
        if(source.HasClose && cast?.Recovery is {ReturnFrame:>=0})
        {
            minimum=SourceActualNeutralProgram.InterceptGap(source,second,a,b)??source.SourceFront+second.SourceFront;
            if(cast.Chain?.Sequence?.Launch is {Route.Push:not null} push &&
               (push.Seat==0?a:b).State==203)
                minimum=push.Seat==0?source.LaunchAirFront+second.SourceFront:second.LaunchAirFront+source.SourceFront;
            // Two independently rounded translations can leave a two-ULP
            // residual. The opt-in chase can also retain exact edge contact.
            if(cast.Chain!.Close!.Push!=null || a.CompletedLaunch!=null && (cast.Chain.Sequence?.Push!=null ||
               SourceActualNeutralProgram.TouchingFronts(source,second,a,b)))minimum=MathF.BitDecrement(MathF.BitDecrement(minimum));
        }
        if(x<min+margin||y>max-margin2||y-x<minimum)throw new ArgumentException("Actual neutral outside no-contact/no-wall domain.");
    }
    private static (string[] Commands,SourceActualNeutralHostState History) ActualHorizontal(SourceActualNeutralProgram source,
        SourceActualNeutralHostState prior,InputBits raw,int frame,SourceWalkRelease? motion=null,bool lowBack=false,bool whiffWalk=false)
    {
        if(source.HasQuietSource&&!source.HasQuietWalk){if(raw!=InputBits.None)throw new ArgumentException("Quiet input scope.");return([],prior with{Frame=frame+1});}
        if(source.HasNormalAttack!=(prior.Punch is not null))throw new ArgumentException("Actual normal input owner drift.");
        bool x=source.HasNormalSet&&!source.HasQuietAttack?raw is InputBits.LightPunch or InputBits.LightKick:raw==(source.AttackProfile==230?InputBits.LightKick:InputBits.LightPunch);
        int profile=raw==InputBits.LightKick?230:200;
        if(x)
        {
            if(!source.HasNormalAttack||prior.Punch is not {} punch||motion==null&&!source.AirButton(prior)&&!source.GuardButton(prior)&&(!source.IsolatedPunch(frame,prior.LastForwardFrame,prior.LastBackFrame)||prior.Root.State==20)||!punch.Held&&source.IsAttackState(prior.Root.State))
                throw new ArgumentException("Unproved isolated actual x input.");
            if(source.HasNormalSet&&!source.HasQuietAttack&&punch.LastProfile!=0&&punch.LastProfile!=profile&&
                (punch.Held||frame-punch.LastPressFrame<=source.QuietFrames))
                throw new ArgumentException("Unproved cross-profile command history.");
            string edge=source.HasNormalSet?(profile==230?"a":"x"):source.AttackEdge;
            // A certified walk already excluded every other button and
            // the full horizontal window before the first direction.
            int repeatWindow=motion!=null && prior.Root.State==20?source.AfterPunchWindow:source.QuietFrames;
            if(source.HasQuietAttack&&!punch.Held&&punch.LastPressFrame>=0&&frame-punch.LastPressFrame<=repeatWindow && !source.IsWallRepeat(prior) && !source.IsWhiffPress(prior))
                throw new ArgumentException("Unproved repeated quiet attack.");
            string hold=source.HasNormalSet&&!source.HasQuietAttack?"hold_"+edge:source.AttackHold;
            string[] cmd=punch.Held?[hold]:[edge,hold];
            if(motion?.Command is {} buffered)cmd=[..cmd,buffered];
            return(cmd,prior with{Frame=frame+1,LastDirection=0,Punch=new(true,punch.Held?punch.LastPressFrame:frame)
                {LastProfile=source.HasNormalSet&&!source.HasQuietAttack?profile:0}});
        }
        if(source.HasQuietAttack&&!whiffWalk&&raw!=InputBits.None&&prior.Punch is {LastPressFrame:>=0} past&&(past.Held||frame-past.LastPressFrame<=source.AfterPunchWindow))throw new ArgumentException("Unproved mixed quiet command history.");
        if(raw is not(InputBits.None or InputBits.Left or InputBits.Right))throw new ArgumentException("Unproved actual directional input.");
        int dir=raw==InputBits.None?0:(raw==InputBits.Right?1:-1)*prior.Root.Facing;
        // No vertical or button edge has ever been sampled in this domain.
        // Explicit authored double-tap routes are conservatively refused on
        // a second activation within the source window (+1 boundary guard).
        if(dir!=0&&prior.LastDirection!=dir)
        {
            int last=dir==1?prior.LastForwardFrame:prior.LastBackFrame;
            int window=dir==1?source.ForwardTapWindow:source.BackTapWindow;
            if(last>=0 && frame-last<=window+1 &&
               !(dir==1 && whiffWalk && source.ClearedForwardTap(prior)) &&
               !(dir==1 && source.HasAirIntercept && !source.HasQuietSource && prior.Root.Pursuit?.Run is {Second:-1}) &&
               !(dir==-1 && (lowBack ? source.IsContinuousDownReturn(prior) :
                    source.ExpiredGuardTap(prior) || source.FreshGuardPress(prior) || source.GuardReturnEdge(prior) ||
                    source.HasNeutralRetreat && source.HasQuietSource && prior.PublicRound?.Cast?.Chain?.Sequence?.Neutral is {End:-1})))
                throw new ArgumentException("Actual double-tap route not linked.");
        }
        string[] command=dir==1?["holdfwd"]:dir==-1?["holdback"]:[];
        if(source.HasOwnedRoot&&dir!=0&&prior.LastDirection!=dir)
            command=[..command,dir==1?"fwd":"back"];
        return(command,prior with{Frame=frame+1,LastDirection=dir,Punch=prior.Punch is {} p?p with{Held=false}:null,LastForwardFrame=dir==1?frame:prior.LastForwardFrame,
            LastBackFrame=dir==-1?frame:prior.LastBackFrame});
    }
    private BattleStepResult StepActualNeutral(BattleState state,FrameInput input)
    {
        if(_actualNeutral is not {} source||input.Frame!=state.Frame||
            state.Fighter(0).SourceActualNeutralHost is not {} a||state.Fighter(1).SourceActualNeutralHost is not {} b)
            throw new ArgumentException("Actual neutral host requires matching root snapshot and input frame.");
        state.ValidateActualNeutralHost();
        var second=_actualNeutralSecond??source;bool mixed=_actualNeutralSecond!=null;
        bool Matches(SourceActualNeutralHostState host,SourceActualNeutralProgram p,int seat)=>
            host.MixedNeutral==mixed&&host.MixedWhiff==_mixedWhiff&&host.MixedContact==_mixedContact&&host.MixedPayment==_mixedPayment&&host.MixedRecovery==_mixedRecovery&&host.MixedSession==_mixedSession&&host.QuietAttack==p.HasQuietAttack&&host.QuietWalk==p.HasQuietWalk&&host.QuietSource==p.HasQuietSource&&
            host.AttackProfile==p.AttackProfile&&host.ContactSession==p.HasContactSession&&host.ContactRecovery==p.HasContactRecovery&&
            host.ContactSettlement==p.HasContactSettlement&&host.ContactGeometry==p.HasContactGeometry&&state.Fighter(seat).MaxHealth==p.SourceLife;
        if(!Matches(a,source,0)||!Matches(b,second,1))throw new ArgumentException("Actual carrier life drift.");
        if(source.HasPublicEntry!=(a.PublicRound!=null)||second.HasPublicEntry!=(b.PublicRound!=null))
            throw new ArgumentException("Foreign public opening host.");
        var opening=a.PublicRound;
        var rightOpening=b.PublicRound;
        if(opening!=null && (opening.Birth!=source.PublicBirth || rightOpening?.Birth!=second.PublicBirth ||
            a.Root.Owner!=source.Owner || b.Root.Owner!=second.Owner))
            throw new ArgumentException("Opening slot or seat drift.");
        var ongoing=opening?.Cast?.Chain?.Sequence?.Launch;
        var neutral=opening?.Cast?.Chain?.Sequence?.Neutral;
        bool earning=opening?.Cast?.Chain?.FundingActive==true;
        if((opening?.Cast?.Chain?.Funding?.Window?.ContinueSlots==true)!=source.HasRecoverySlots ||
           (opening?.Cast?.Chain?.Funding?.Window!=null)!=source.HasFundedPause ||
           (opening?.Cast?.Chain?.Funding!=null)!=source.HasHitFunding ||
           (opening?.Cast?.Chain?.Interlude!=null)!=source.HasWhiffRecast ||
           source.HasWhiffRecast && !earning && opening?.Cast?.AfterRise==true && (input.Player1!=0 || input.Player2!=0))
            throw new ArgumentException("Unproved whiff recast session or continuation.");
        if((opening?.Cast?.Chain?.Sequence?.CanReenter==true)!=source.HasReentry ||
           (opening?.Cast?.Chain?.Sequence?.CanBufferRestart==true)!=source.HasBufferRestart ||
           (opening?.Cast?.Chain?.Sequence?.CanAfterWhiff==true)!=source.HasAfterWhiff ||
           (opening?.Cast?.Chain?.Sequence?.CanReactionWhiff==true)!=source.HasReactionWhiff ||
           (opening?.Cast?.Chain?.Sequence?.CanInterruptReaction==true)!=source.HasInterruptReaction ||
           (opening?.Cast?.Chain?.Sequence?.CanRecoveryOverlap==true)!=source.HasRecoveryOverlap ||
           (opening?.Cast?.Chain?.Sequence?.CanLateWall==true)!=source.HasLateWall ||
           (opening?.Cast?.Chain?.Sequence?.CanPartialWall==true)!=source.HasPartialWall ||
           (opening?.Cast?.Chain?.Sequence?.CanWallWalk==true)!=source.HasWallWalk ||
           (opening?.Cast?.Chain?.Sequence?.CanGroundSeparation==true)!=source.HasGroundSeparation ||
           (opening?.Cast?.Chain?.Sequence?.CanPushRecheck==true)!=source.HasPushRecheck ||
           (opening?.Cast?.Chain?.Sequence?.CanRunBrake==true)!=source.HasRunBrake ||
           (opening?.Cast?.Chain?.Sequence?.CanActiveIntercept==true)!=source.HasActiveIntercept ||
           (opening?.Cast?.Chain?.Sequence?.CanThirdScan==true)!=source.HasThirdScan ||
           (opening?.Cast?.Chain?.Sequence?.CanWalkIntercept==true)!=source.HasWalkIntercept ||
           (opening?.Cast?.Chain?.Sequence?.CanRunWhiff==true)!=source.HasRunWhiff ||
               (opening?.Cast?.Chain?.Sequence?.CanAirBrake==true)!=source.HasAirBrake ||
               (opening?.Cast?.Chain?.Sequence?.CanAirPush==true)!=source.HasAirPush ||
           (opening?.Cast?.Chain?.Sequence?.CanIntercept==true)!=source.HasAirIntercept ||
           (opening?.Cast?.Chain?.Sequence?.CanReplyInAir==true)!=source.HasAirReply ||
           (opening?.Cast?.Chain?.Sequence?.CanChoosePursuit==true)!=source.HasPursuitChoices ||
           (opening?.Cast?.Chain?.Sequence?.CanPursue==true)!=source.HasPursuit ||
           (opening?.Cast?.Chain?.Sequence?.CanNeutralRetreat==true)!=source.HasNeutralRetreat ||
           (opening?.Cast?.Chain?.Sequence?.CanGuardMotion==true)!=source.HasGuardMotion ||
           (opening?.Cast?.Chain?.Sequence?.CanGuardWalk==true)!=source.HasGuardWalk ||
           (opening?.Cast?.Chain?.Sequence?.CanGuardRetake==true)!=source.HasGuardRetake ||
           (opening?.Cast?.Chain?.Sequence?.CanGuardStart==true)!=source.HasGuardStart ||
           (opening?.Cast?.Chain?.Sequence?.CanContactRelease==true)!=source.HasContactRelease ||
           (opening?.Cast?.Chain?.Sequence?.CanStandReverse==true)!=source.HasStandingReversal ||
           (opening?.Cast?.Chain?.Sequence?.CanReverse==true)!=source.HasReversal ||
           (opening?.Cast?.Chain?.Sequence?.CanChangeGuard==true)!=source.HasGuardEdges ||
           (opening?.Cast?.Chain?.Sequence?.CanLow==true)!=source.HasLowNormal ||
           (opening?.Cast?.Chain?.Sequence?.CanExit==true)!=source.HasCrouchExit ||
           (opening?.Cast?.Chain?.Sequence?.CanRoute==true)!=source.HasRoutes ||
           (opening?.Cast?.Chain?.Sequence?.CanLaunch==true)!=source.HasLaunch)
            throw new ArgumentException("Directional session owner mismatch.");
        // An isolated downward edge opens one pending command window.
        // No attack is selected until a real X edge passes the owner's -1.
        bool lower=source.HasLowNormal && ongoing==null && opening?.Cast?.AfterRise==true &&
            (a.QuietSource?input.Player2:input.Player1)==InputBits.Down;
        bool pressLow=ongoing is {Crouched:true} && input.Frame==ongoing.Press;
        if(lower && ((a.QuietSource?input.Player1:input.Player2)!=0 || a.Root.CompletedLaunch!=null))
            throw new ArgumentException("Unsupported low attack approach.");
        bool down=false;
        if(ongoing!=null)
        {
            var attack=ongoing.Seat==0?input.Player1:input.Player2;
            var defence=ongoing.Seat==0?input.Player2:input.Player1;
            var back=ongoing.Seat==0?InputBits.Right:InputBits.Left;
            down=defence==(back|InputBits.Down) || defence==InputBits.Down &&
                (ongoing.Route?.Exit!=null || source.HasGuardEdges && ongoing.Route?.Guard!=null);
            if((pressLow ? attack!=(InputBits.Down|InputBits.LightPunch) || defence!=0 && !(source.HasContactRelease && defence==back) : attack!=0) ||
               (ongoing.Route==null
                ? defence!=0 || input.Frame>=SourceLaunch.Limit
                : defence!=0 && defence!=back && !down && !(source.HasReversal && defence==InputBits.LightPunch) || input.Frame>=SourceLaunch.RouteLimit))
                throw new ArgumentException("Outside verified directional recovery.");
        }
        // Maintain horizontal history separately from the source guard's Down input.
        var leftKey=down || lower || pressLow?input.Player1&~InputBits.Down:input.Player1;
        var rightKey=down || lower || pressLow?input.Player2&~InputBits.Down:input.Player2;
        if((opening?.Cast?.Chain?.Sequence?.Release==true)!=source.HasRelease || (opening?.Cast?.Chain?.Sequence!=null)!=source.HasReselect || (opening?.Cast?.Chain?.Close!=null)!=source.HasClose || (opening?.Cast?.Chain!=null)!=source.HasRecast || (opening?.Cast?.Continuous==true)!=source.HasContinuous || (opening?.Cast?.ContinueSession==true)!=source.HasCastSession || opening?.Cast?.StartPower!=source.CastPower || (opening?.Cast?.Recovery!=null)!=source.HasCastRecovery)throw new ArgumentException("Foreign parent cast.");
        if(opening?.Cast is {Chain:not null} repeated)
            source.ValidateRecast(second,repeated,a,b);
        bool wallChord=false;
        if(source.HasWallWalk && opening?.Cast is {AfterRise:true} active)
        {
            var updated=source.SampleWall(second,active,a,b,input);
            opening=opening with{Cast=updated};
            wallChord=updated.Chain!.Sequence!.Wall?.Chord==input.Frame;
            if(wallChord)
            {
                leftKey&=~InputBits.Down;
                rightKey&=~InputBits.Down;
            }
        }
        bool wall=opening?.Cast?.Chain?.Sequence?.Wall!=null;
        if(source.HasGroundSeparation && opening?.Cast is {} previous && neutral is {End:>=0})
            opening=opening with{Cast=source.SampleWithdrawal(previous,a.Root,b.Root,input)};
        if(a.Root.CompletedLaunch!=null && (leftKey==InputBits.Left || rightKey==InputBits.Right) &&
           neutral is not {End:-1} && opening?.Cast?.Chain?.Sequence?.Withdrawal is not {Release:-1})
            throw new ArgumentException("Unlinked retreat after directional recovery.");
        if(source.HasClose && ongoing==null)SourceActualNeutralProgram.SelectClose(ref source,ref second,opening!.Cast!,a.Root,b.Root,input);
        bool entering=opening is {Countdown:>0};
        if(entering && (input.Player1!=0||input.Player2!=0))throw new ArgumentException("Unproved pre-control input.");
        bool casting=!entering && (earning || opening?.Cast is {AfterRise:false});
        if(opening?.Cast is {AfterRise:true})
        {
            void Check(SourceActualNeutralHostState h,InputBits key)
            {
                if(key is not(InputBits.None or InputBits.LightPunch or InputBits.Left or InputBits.Right) ||
                   key==InputBits.LightPunch && h.Punch!.Held)
                    throw new ArgumentException("Unproved follow-up input.");
            }
            Check(a,leftKey);
            Check(b,rightKey);
        }
        if(!entering && !casting && ongoing==null)
        {
            if(!(wall && a.Root.State is 10 or 12) && (!_mixedPayment||a.Root.Hit==null && a.Root.Block==null && !(a.QuietSource && (neutral?.Dash!=null || a.Root.Pursuit?.LivePose!=null))))source.Validate(a.Root);
            if(!(wall && b.Root.State is 10 or 12) && (!_mixedPayment||b.Root.Hit==null && b.Root.Block==null && !(b.QuietSource && (neutral?.Dash!=null || b.Root.Pursuit?.LivePose!=null))))second.Validate(b.Root);
        }
        RequireActualGeometry(a.Root,b.Root,opening?.Cast);
        var leftMotion=source.GuardButton(a)?null:source.ReleaseEdge(a,input.Player1);
        var rightMotion=second.GuardButton(b)?null:second.ReleaseEdge(b,input.Player2);
        var motion=leftMotion??rightMotion;
        if(lower)
        {
            var owner=a.QuietSource?b:a;
            if(owner.Punch is not {Held:false} || owner.LastDirection!=0)
                throw new ArgumentException("Non-neutral low attack entry.");
            motion=new(owner.LastForwardFrame,owner.LastBackFrame,owner.Root.Time,owner.Root.VelocityX,null);
        }
        bool advancing=opening?.Cast?.Chain?.Sequence?.WhiffWalk is {Press:-1};
        var p1=ActualHorizontal(source,a,casting?0:leftKey,state.Frame,leftMotion,down,advancing && a.QuietSource);
        var p2=ActualHorizontal(second,b,casting?0:rightKey,state.Frame,rightMotion,down,advancing && b.QuietSource);
        if(wallChord)
        {
            if(a.QuietSource)p2.Commands=[..p2.Commands,"holddown"];
            else p1.Commands=[..p1.Commands,"holddown"];
        }
        var pair=new SourceActualNeutralPair(a.Root,b.Root,state.SourceRandom!.Value,state.Frame);
        IReadOnlyList<SourceOwnedSchedule>? certificate=null;
        var cast=opening?.Cast;
        bool launching=ongoing!=null || lower || source.HasLaunch && motion?.Command=="fwd_x";
        var stepped=launching?SourceActualNeutralProgram.StepLaunch(source,second,pair,p1.Commands,p2.Commands,ref cast,motion,down)
            :neutral is {End:-1}?SourceActualNeutralProgram.StepNeutralMotion(source,second,pair,p1.Commands,p2.Commands,ref cast,motion)
            :earning?source.StepFunding(second,pair,input,ref cast)
            :casting?source.StepCast(second,pair,input,ref cast):entering?source.OpenPair(second,pair,opening!,rightOpening!,out opening,out rightOpening):source.HasOwnedRoot||second.HasOwnedRoot
            ? SourceActualNeutralProgram.StepOwnedPair(source,second,pair,p1.Commands,p2.Commands,_stage,out certificate)
            : mixed?SourceActualNeutralProgram.StepMixedNeutral(source,second,pair,p1.Commands,p2.Commands,_mixedWhiff,_mixedContact,_mixedPayment,_mixedRecovery,_mixedSession,motion,opening?.Cast?.Chain?.Sequence):source.Step(pair,p1.Commands,p2.Commands);
        if(source.HasCastSession && !launching)
            stepped=SourceActualNeutralProgram.PublishSession(source,second,stepped,ref cast,motion);
        if(source.HasLowNormal)
            stepped=source.PublishMissingSpark(stepped,a.QuietSource?b:a);
        RequireActualGeometry(stepped.After.P1,stepped.After.P2,cast);
        var nextA=p1.History with{Root=stepped.After.P1};var nextB=p2.History with{Root=stepped.After.P2};
        if(cast?.Chain?.Funding is {Normal:>=0} funding && (funding.Normal==state.Frame || cast.Press==state.Frame))
        {
            // The command history is now in the cast cursor. The generic
            // punch latch is live only while the ordinary root owns the slot.
            var latch=funding.Normal==state.Frame?new SourceActualPunchHistory(true,state.Frame):new();
            if(source.HasQuietSource)nextA=nextA with{Punch=latch};
            else nextB=nextB with{Punch=latch};
        }
        if(cast?.Chain is {Attempt:not null} retry && retry.Ready==state.Frame)
        {
            nextA=retry.PublishInput(nextA);
            nextB=retry.PublishInput(nextB);
        }
        if(opening!=null)
        {
            if(mixed && !entering)
            {
                opening=source.AdvancePublicDisplay(opening,0,stepped.Requests) with{Cast=cast};
                rightOpening=second.AdvancePublicDisplay(rightOpening!,1,stepped.Requests) with{Cast=cast};
            }
            nextA=nextA with{PublicRound=opening};
            nextB=nextB with{PublicRound=rightOpening};
            SealPublicPair(ref nextA,ref nextB,stepped.After.Random);
        }
        var next=new BattleState(stepped.After.Frame,[nextA.Project(0,source.SourceLife),nextB.Project(1,second.SourceLife)],BattleState.CurrentStateVersion)
            {SourceRandom=stepped.After.Random};
        next.ValidateActualNeutralHost();
        // Assertions and bank resets have already executed. Preserve them
        // in the ordered diagnostic stream without spending presentation IDs.
        var requests=stepped.Requests.Where(r=>opening==null || r.Aux?.Kind is not
            ("varrangeset" or "intro" or "nobardisplay" or "debug"));
        // This opt-in schema keeps controller-only writes in the ordered
        // request stream. They have already updated the body and child slot.
        if(source.HasWhiffRecast)
            requests=requests.Where(r=>r.Aux?.Kind is not ("width" or "nothitby" or "hitoverride" or "bindtoparent"));
        var events=requests.Select((req,i)=>new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame+i),
            req.Kind switch{"start"=>BattleEventType.MoveStarted,"hitdef"=>BattleEventType.AttackActive,"sound"=>BattleEventType.SourceActualSoundRequested,"aux"=>BattleEventType.SourceActualAuxRequested,
                _=>throw new ArgumentException("Unproved actual source event.")},req.Seat,req.Seat,"source-state-"+req.State,0)
            {ActualSound=req.Kind=="sound"?new ActualSourceSoundCue(req.Group,req.Sample,req.Channel,req.Site):null,ActualAux=req.Aux}).ToList();
        // Damage is committed by each receiving root. Mutual hit reactions
        // have equal action priority and settle in actor ID order.
        void Paid(SourceActualHit? pending,SourceActualHit? after)
        {
            if(pending is not {Paid:false} || after is not {Paid:true})return;
            var owner=pending.Boundary.Attacker==0?source:second;
            events.Add(new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame+events.Count),
                BattleEventType.Hit,pending.Boundary.Attacker,pending.Boundary.Defender,
                "source-state-"+owner.AttackStateForSite(pending.Boundary.SourceSite),pending.Damage));
        }
        if(a.Root.Pursuit?.Hit is {Paid:false} pendingAir && stepped.After.P1.Pursuit?.Hit is {Paid:true})
        {
            var owner=pendingAir.Boundary.Attacker==0?source:second;
            events.Add(new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame+events.Count),
                BattleEventType.Hit,pendingAir.Boundary.Attacker,pendingAir.Boundary.Defender,
                "source-state-"+(a.Root.Pursuit.Choice?.State??owner.AttackStateForSite(pendingAir.Boundary.SourceSite)),pendingAir.Damage));
        }
        if(a.Root.Pursuit?.Run?.Impact is {Paid:false} reply && stepped.After.P1.Pursuit?.Run?.Impact is {Paid:true})
            events.Add(new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame+events.Count),
                reply.Blocked?BattleEventType.Blocked:BattleEventType.Hit,reply.Boundary.Attacker,
                reply.Boundary.Defender,"source-state-600",reply.Damage));
        if(ongoing?.Latest is {Paid:false} strike && cast?.Chain?.Sequence?.Launch?.Latest is {Paid:true})
            events.Add(new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame+events.Count),
                strike.Damage==0?BattleEventType.Blocked:BattleEventType.Hit,strike.Boundary.Attacker,strike.Boundary.Defender,"source-state-"+strike.State,strike.Damage));
        Paid(a.Root.Hit,nextA.Root.Hit);
        Paid(b.Root.Hit,nextB.Root.Hit);
        if(a.PublicRound?.Cast?.Contact is {Paid:false} && cast?.Contact is {Paid:true} settled)
            events.Add(new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame+events.Count),
                settled.Guarded?BattleEventType.Blocked:BattleEventType.Hit,settled.Boundary.Attacker,settled.Boundary.Defender,"source-state-"+cast.Helper!.State,settled.Damage));
        if(!casting && (nextA.Root.Block??nextB.Root.Block)?.Contact is {} guard && guard.Frame==state.Frame)
            events.Add(new BattleEvent(state.Frame,checked(state.Frame*BattleEvent.MaxEventsPerFrame+events.Count),
                BattleEventType.Blocked,guard.Attacker,guard.Defender,"source-state-"+(guard.Attacker==0?source:second).AttackStateForSite(guard.SourceSite),0));
        if(events.Count>BattleEvent.MaxEventsPerFrame)throw new ArgumentException("Actual source event capacity.");
        return new(state.Frame,next.Frame,input,next,events:events){OwnedSchedule=certificate,
            SourceContactWrites=source.HasContinuous?stepped.ContactWrites:null,PublicOpeningRequests=opening!=null?stepped.Requests:null};
    }
}
