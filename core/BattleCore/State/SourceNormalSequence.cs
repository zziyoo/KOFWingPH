using System.Text.Json.Serialization;

namespace NewKOF.BattleCore.State;

/// <summary>Physical directions and committed velocity immediately before X.</summary>
public sealed record SourceWalkRelease(int Forward,int Back,int Time,uint VelocityX,string? Command)
{
    internal const int CoastLimit=6;
}

/// <summary>One physical X consumed by a source transfer. Includes misses,
/// which have no entry in the damage or block ledger.</summary>
public sealed record SourceNormalChoice(int Frame,int Attacker,int State,uint AttackerX,
    uint DefenderX,int IdleAirTime,SourceNormalChoice? Earlier)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceWalkRelease? Motion {get;init;}
    // Prior impact still live when X was read. IdleAirTime is zero until
    // the receiver really enters idle, even for a same-slot return.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? RecoveringFrom {get;init;}
}

/// <summary>Physical samples since a simultaneous Down and X from idle.</summary>
public sealed record SourceWallWalk(int Chord,int Start=-1,int Stop=-1,int Back=-1,int Lift=-1)
{
    // Physical release of the withdrawing root, only if earlier than Stop.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? PeerStop {get;init;}
}

/// <summary>New Forward edge and the X that ends that walk after an unconnected normal.</summary>
public sealed record SourceWhiffWalk(int Start,int Press=-1)
{
    // Observed Back edge. Its subsequent Forward and X are never implied.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? Reverse {get;init;}

    internal int LatestForward(int stop)=>Reverse==stop-1?stop-2:stop-1;
}

public sealed record SourceNormalSequence(SourceNormalChoice? Last=null,SourceBodyPush? Push=null)
{
    internal const int ReleaseContacts=6;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool Release {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanLaunch {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanRoute {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanExit {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanLow {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanChangeGuard {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanReverse {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanStandReverse {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanContactRelease {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanGuardStart {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanGuardRetake {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanGuardWalk {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanGuardMotion {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanNeutralRetreat {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanPursue {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanChoosePursuit {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanReplyInAir {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanIntercept {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanAirPush {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanAirBrake {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanRunWhiff {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanWalkIntercept {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanThirdScan {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanActiveIntercept {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanRunBrake {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanPushRecheck {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanGroundSeparation {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanWallWalk {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanPartialWall {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanLateWall {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanRecoveryOverlap {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanInterruptReaction {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanReactionWhiff {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanAfterWhiff {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanBufferRestart {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool CanReenter {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceWhiffWalk? WhiffWalk {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceWallWalk? Wall {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceBackRun? Withdrawal {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceNeutralMotion? Neutral {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceLaunch? Launch {get;init;}
    internal int ButtonLimit=>Release?ReleaseContacts-1:4;
}

public sealed partial record SourceRecast
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceNormalSequence? Sequence {get;init;}

    private void ValidateSequence(SourceActualNeutralHostState h)
    {
        if(Sequence==null)return;
        if(Close==null || (Ready<0)!=(Sequence.Last==null) || Sequence.Push!=null && Ready<0)
            throw new ArgumentException("Missing standing sequence.");
        int seat=h.Root.Facing==1?0:1;
        var launch=Sequence.Launch??h.Root.CompletedLaunch;
        var approach=launch?.Route;
        if(Sequence.CanGuardStart && h.QuietSource && approach is
           {BackStep:false,GuardStart:-1,GuardSample:{State:0} struck} &&
           (approach.BackAfterHit ? h.LastBackFrame!=struck.Frame+1 : h.LastBackFrame>=launch!.Start))
            throw new ArgumentException("Unbound shake input.");
        if(Sequence.CanGuardMotion && !Sequence.CanGuardWalk || approach?.Exit?.Renewed!=null &&
           (!Sequence.CanGuardMotion || approach.BackClock==null) ||
           Sequence.CanGuardWalk && !Sequence.CanGuardRetake || !Sequence.CanGuardWalk && approach?.Dash!=null ||
           Sequence.CanGuardRetake && !Sequence.CanGuardStart ||
           !Sequence.CanGuardRetake && approach?.BackClock!=null ||
           Sequence.CanGuardStart && !Sequence.CanContactRelease ||
           !Sequence.CanGuardStart && (approach?.GuardSample?.State==120 || approach?.BackAfterHit==true) ||
           Sequence.CanContactRelease && !Sequence.CanStandReverse ||
           !Sequence.CanContactRelease && (approach?.BackStep==true || approach?.GuardSample!=null))
            throw new ArgumentException("Foreign contact guard receipt.");
        if(Sequence.WhiffWalk is {} walk && (!Sequence.CanAfterWhiff || walk.Start<=Ready ||
           walk.Start>=h.Frame || walk.Press< -1 || walk.Press>=h.Frame ||
           Sequence.Last==null || Sequence.Push!=null || Sequence.Launch!=null ||
           (walk.Press<0?walk.Start<=Sequence.Last.Frame:
              walk.Press<=walk.Start || walk.Press!=Sequence.Last.Frame || Sequence.Last.Earlier==null)))
            throw new ArgumentException("Unbound walk after a miss.");
        if(Sequence.CanReenter && !Sequence.CanBufferRestart ||
           Sequence.WhiffWalk is {Reverse:int away} turned &&
              (!Sequence.CanReenter || Sequence.Wall!=null || away!=turned.Start+1 ||
               away>=h.Frame || (turned.Press<0?h.Frame>away+2:turned.Press!=away+2)))
            throw new ArgumentException("Unbound command reversal.");
        if(Sequence.CanBufferRestart && Sequence is {Wall:null,WhiffWalk:{} renewed} && h.QuietSource &&
           (Attempt==null || h.LastBackFrame!=(renewed.Reverse??Attempt.Turn-1) ||
            h.LastForwardFrame!=renewed.LatestForward(renewed.Press<0?h.Frame:renewed.Press)))
            throw new ArgumentException("Changed consumed input.");
        if(Sequence.CanBufferRestart && !Sequence.CanAfterWhiff ||
           Sequence.CanAfterWhiff && !Sequence.CanReactionWhiff ||
           Sequence.CanReactionWhiff && !Sequence.CanInterruptReaction ||
           Sequence.CanInterruptReaction && !Sequence.CanRecoveryOverlap ||
           Sequence.CanRecoveryOverlap && !Sequence.CanLateWall ||
           Sequence.CanLateWall && !Sequence.CanPartialWall || Sequence.CanPartialWall && !Sequence.CanWallWalk ||
           Sequence.CanWallWalk && !Sequence.CanGroundSeparation ||
           Sequence.CanGroundSeparation && !Sequence.CanPushRecheck ||
           Sequence.CanPushRecheck && !Sequence.CanRunBrake ||
           Sequence.CanRunBrake && !Sequence.CanActiveIntercept ||
           Sequence.CanActiveIntercept && !Sequence.CanThirdScan ||
           h.Root.Pursuit?.Run?.Far is {ActiveTick:not 0} late &&
           (!Sequence.CanActiveIntercept || !late.LateStart || late.Walking || late.ActiveTick<1 ||
            late.ActiveTick>Combat.SourceFarRun.ActiveLimit(Sequence.CanRunBrake)) ||
           Sequence.CanThirdScan && !Sequence.CanWalkIntercept ||
           !Sequence.CanThirdScan && h.Root.Pursuit?.Run?.Far?.LateStart==true ||
           Sequence.CanWalkIntercept && !Sequence.CanRunWhiff ||
           !Sequence.CanWalkIntercept && h.Root.Pursuit?.Run is {Far.Walking:true} or {Impact.HitBeforeBrake:true} ||
           Sequence.CanRunWhiff && !Sequence.CanAirBrake || h.Root.Pursuit?.Run?.Far!=null && !Sequence.CanRunWhiff ||
           Sequence.CanAirBrake && !Sequence.CanAirPush || h.Root.Pursuit?.Run?.Release!=null && !Sequence.CanAirBrake ||
           Sequence.CanAirPush && !Sequence.CanIntercept || h.Root.Pursuit?.Run?.Push!=null && !Sequence.CanAirPush ||
           Sequence.CanIntercept && !Sequence.CanReplyInAir || h.Root.Pursuit?.Run!=null && !Sequence.CanIntercept ||
           Sequence.CanReplyInAir && !Sequence.CanChoosePursuit || Sequence.CanChoosePursuit && !Sequence.CanPursue ||
           h.Root.Pursuit is {} chase && ((chase.Choice!=null)!=(Sequence.CanChoosePursuit && chase.Press>=0) ||
               chase.Drive!=null && (!Sequence.CanChoosePursuit || chase.Hit==null)) ||
           Sequence.CanPursue && !Sequence.CanNeutralRetreat ||
           h.Root.Pursuit!=null && (!Sequence.CanPursue || Sequence.Neutral==null))
            throw new ArgumentException("Unbound aerial attack.");
        if(Sequence.CanNeutralRetreat && !Sequence.CanGuardMotion ||
           (Sequence.Neutral!=null)!=(Sequence.CanNeutralRetreat && SourceNeutralMotion.Eligible(h.Root.CompletedLaunch)))
            throw new ArgumentException("Unbound neutral retreat history.");
        if(h.QuietSource)Sequence.Neutral?.CheckInput(h);
        var reversal=approach?.Reversal;
        if(Sequence.CanStandReverse && !Sequence.CanReverse || !Sequence.CanStandReverse && reversal?.LockedDistance!=null ||
           reversal!=null && !Sequence.CanReverse || Sequence.CanReverse && !Sequence.CanChangeGuard)
            throw new ArgumentException("Unbound reversal history.");
        int previous=h.Frame,count=0;
        int lastButton=-1,forward=h.LastForwardFrame,back=h.LastBackFrame;
        for(var entry=Sequence.Last;entry!=null;entry=entry.Earlier)
        {
            bool reply=reversal?.Entry==entry.Frame;
            if(++count>Sequence.ButtonLimit || (entry.Motion!=null)!=(Sequence.Release && entry.Earlier!=null && !reply) ||
               entry.Frame>=previous || entry.Frame<Ready || entry.Attacker is not (0 or 1) ||
               entry.State is not (200 or 205) || entry.State==205 && (entry.Attacker==seat)!=h.QuietSource ||
               (entry.RecoveringFrom is int impact
                    ? !Sequence.CanRecoveryOverlap || Sequence.Wall?.PeerStop==null || entry.IdleAirTime!=0 ||
                      entry.Earlier?.Earlier==null || impact<=entry.Earlier.Frame || impact>=entry.Frame
                    : entry.IdleAirTime<1) || entry.Earlier==null && (entry.Frame!=Ready || entry.State!=Close.Selected ||
                  (entry.Attacker==seat)!=h.QuietSource || entry.AttackerX!=Close.OwnerX || entry.DefenderX!=Close.PeerX))
                throw new ArgumentException("Unverified normal order.");
            if(entry.Attacker==seat)
            {
                if(entry.Motion is {} m)
                {
                    // When walking resumes after a button the later edge
                    // supersedes that cursor, never an earlier direction.
                    if(m.Forward>forward || m.Back>back || forward<entry.Frame && m.Forward!=forward ||
                       back<entry.Frame && m.Back!=back)
                        throw new ArgumentException("Release input history drift.");
                    forward=m.Forward;
                    back=m.Back;
                }
                if(lastButton<0)lastButton=entry.Frame;
            }
            previous=entry.Frame;
        }
        if(Sequence.CanChangeGuard && !Sequence.CanLow || Sequence.CanLow && !Sequence.CanExit || Sequence.CanExit && !Sequence.CanRoute || Sequence.CanRoute && !Sequence.CanLaunch || Sequence.CanLaunch && !Sequence.Release || Sequence.Launch!=null && !Sequence.CanLaunch)
            throw new ArgumentException("Unbound directional follow-up.");
        if(Sequence.Wall is {} wall)
        {
            if(wall.PeerStop is int stopped && (!Sequence.CanPartialWall || stopped<=wall.Start || stopped>=h.Frame ||
                    wall.Stop>=0 && stopped>=wall.Stop) ||
               !Sequence.CanWallWalk || Sequence.Neutral!=null || Sequence.Withdrawal!=null || launch!=null ||
               Ready<0 || wall.Chord<=Ready || wall.Chord>=h.Frame || Sequence.Last==null ||
               Sequence.Last.Earlier?.Earlier!=null && (!Sequence.CanLateWall || wall.PeerStop==null) ||
               !h.QuietSource && lastButton!=-1)
                throw new ArgumentException("Unbound screen walk receipt.");
            if(!h.QuietSource)lastButton=wall.Chord;
        }
        if(Sequence.Launch is {} q && !h.QuietSource)
        {
            if(lastButton!=-1 || q.Motion.Forward!=h.LastForwardFrame || q.Motion.Back!=h.LastBackFrame)
                throw new ArgumentException("Missing launch direction.");
            lastButton=q.Press<h.Frame?q.Press:-1;
        }
        if(h.Root.CompletedLaunch is {} old)
        {
            if(Sequence.CanLow!=old.Crouched || !Sequence.CanLow && Sequence.CanExit!=(old.Route?.Exit!=null) || !Sequence.CanRoute || Sequence.Launch!=null || old.Route is not {End:>=0} route ||
                old.Start>=route.End || route.End>=h.Frame || old.Seat!=(h.QuietSource?1-seat:seat) ||
                old.Latest is {Paid:false} || old.Recovery is {ThrowImmune:>0} or {AllImmune:>0} ||
                route.ActiveDamage!=0 || route.Guard!=null || route.Pose!=null)
                throw new ArgumentException("Invalid completed directional attack.");
            old.CheckSeal();
            if(!h.QuietSource && lastButton<0)lastButton=old.Press;
            bool matched=false;
            for(var n=Sequence.Last;n!=null;n=n.Earlier)
            {
                if(n.Frame==reversal?.Entry)
                {
                    if(n.Attacker==old.Seat || n.Earlier is not {Earlier:null} || n.State!=200 ||
                       n.AttackerX!=reversal.Origin || n.DefenderX!=old.AttackerX || (!Sequence.CanGuardMotion || route.BackClock==null) && n.IdleAirTime!=1 || n.Frame>route.End)
                        throw new ArgumentException("Mismatched reversal entry.");
                    matched=true;
                }
                else if(n.Earlier==null?n.State!=205 || n.Frame>=old.Start:n.Frame<=route.End)
                    throw new ArgumentException("Overlapping attack history.");
            }
            if(matched!=(reversal is {Entry:>=0}))throw new ArgumentException("Missing reversal selection.");
        }
        if(h.Root.Pursuit?.Hit?.Reply is {} aerial)
        {
            if(!Sequence.CanReplyInAir || h.Root.Pursuit.Drive!=null || aerial.Press>=h.Frame ||
               aerial.Press<=h.Root.Pursuit.Hit.Boundary.Frame || count+2>Sequence.ButtonLimit ||
               h.QuietSource && aerial.Active!=(h.Root.State==600))
                throw new ArgumentException("Invalid aerial reply history.");
            if(h.QuietSource)lastButton=Math.Max(lastButton,aerial.Press);
        }
        if(Sequence.Withdrawal is {} backRun && (!Sequence.CanGroundSeparation ||
           Sequence.Neutral is not {End:>=0} ground || h.Root.Pursuit?.Run is not
               {Far.ActiveTick:>0,Impact:null,Body.Previous:101} ||
           !Combat.SourceActualNeutralProgram.ValidWithdrawal(backRun,ground.End,h.Frame)))
            throw new ArgumentException("Invalid post-push direction clock.");
        bool pursuing=!h.QuietSource && h.Root.Pursuit is {Press:>=0};
        if(pursuing)
        {
            var p=h.Root.Pursuit!;
            if(p.Press>=h.Frame || p.Edge==null || (p.Run is {} run ? !run.ValidHistory(h,Sequence.Withdrawal) :
               p.Edge.Forward!=h.LastForwardFrame || p.Edge.Back!=h.LastBackFrame) || count>=Sequence.ButtonLimit)
                throw new ArgumentException("Lost pursuit input.");
            lastButton=Math.Max(lastButton,p.Press);
        }
        if(h.QuietSource && reversal is {Press:>=0})
            lastButton=Math.Max(lastButton,reversal.Press);
        if(Ready>=0 && (h.Punch?.LastPressFrame!=lastButton || h.Punch.Held!=(lastButton==h.Frame-1) ||
           h.Root.Attack is {} active && !(pursuing && active.EntryFrame==h.Root.Pursuit!.Press && h.Root.State==(h.Root.Pursuit.Choice?.State??200)) && !(Sequence.Launch!=null && h.QuietSource && reversal?.Entry==active.EntryFrame) && (Sequence.Last!.Attacker!=seat ||
               active.EntryFrame!=Sequence.Last.Frame || h.Root.State!=Sequence.Last.State)))
            throw new ArgumentException("Unverified normal input receipt.");
    }
}
