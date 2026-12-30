using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
namespace NewKOF.BattleCore.State;

/// <summary>Exclusive opt-in actual source root. Native binary32 is the
/// authoritative position and velocity; FighterState is its read-only
/// fixed-position/no-legacy-velocity projection.</summary>
public sealed record SourceActualNeutralHostState(SourceActualNeutralFrame Root,int Frame,int LastDirection=0,int LastForwardFrame=-1,int LastBackFrame=-1)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceActualPunchHistory? Punch {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ContactGeometry {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ContactSettlement {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ContactRecovery {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ContactSession {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int AttackProfile {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool QuietSource {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool QuietWalk {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool QuietAttack {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MixedNeutral {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MixedWhiff {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MixedContact {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MixedPayment {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MixedRecovery {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MixedSession {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceOwnedRound? OwnedRound {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourcePublicRound? PublicRound {get;init;}
    private SourceLaunch? Launch=>PublicRound?.Cast?.Chain?.Sequence?.Launch;
    private SourceAirPose? AirPose=>QuietSource && Root.Pursuit?.LivePose is {} air?air:null;
    private SourceReplyImpact? RunStun=>!QuietSource && Root.Pursuit?.Run?.Impact is {Target:true} h?h:null;
    private SourceGuardDash? Dash=>QuietSource?Launch?.Route?.Dash??
        PublicRound?.Cast?.Chain?.Sequence?.Neutral?.Dash:null;
    // Public projection validates the source position/velocity on both seats.
    // An airborne StateDef can begin on the floor or cross it before its next body.
    internal bool HasRetreatAir=>AirPose is {State:5040} || Dash is {Land:-1} && Root.State==105 &&
        PublicRound?.Cast?.Chain?.Sequence?.CanGuardWalk==true;
    private SourceLiveRecoveryFrame? Fall=>QuietSource && Launch is {ReturnFrame:<0} q?q.Recovery:!QuietSource && PublicRound?.Cast?.Recovery is {ReturnFrame:<0} c?c.Cursor:null;
    internal FighterState Project(int id,int life)=>OwnedRound is {} r?r.Project(this,id,life):FighterState.Create(id,life,0,Root.Facing==1?Facing.Right:Facing.Left) with
    {
        PositionY=AirPose is {} flight?SourceFloat32.Project(SourceFloat32.Negate(flight.Y)):Dash is {} jump?SourceFloat32.Project(SourceFloat32.Negate(jump.Y)):!QuietSource && Launch!=null?SourceFloat32.Project(SourceFloat32.Negate(Launch.Y)):Fall is {} fall?SourceFloat32.Project(SourceFloat32.Negate(fall.PositionY)):FixedPoint.Zero,
        VelocityY=AirPose is {} impulse?SourceFloat32.Project(SourceFloat32.Negate(impulse.Vy)):Dash is {} air?SourceFloat32.Project(SourceFloat32.Negate(air.Vy)):!QuietSource && Launch!=null?SourceFloat32.Project(SourceFloat32.Negate(Launch.Vy)):Fall is {} motion?SourceFloat32.Project(SourceFloat32.Negate(motion.VelocityY)):FixedPoint.Zero,
        PositionX=SourceFloat32.Project(Root.PositionX),Power=Root.Power,LogicStateTicks=Root.Time,SourceActualNeutralHost=this,
        Health=life-(PublicRound?.Cast?.Chain?.Funding?.Receipt is {} normal && normal.Boundary.Defender==id?normal.Damage:0)
            -(!QuietSource && Root.Pursuit?.Run?.Impact is {Paid:true} incoming?incoming.Damage:0)-(QuietSource && Root.Pursuit?.Hit is {Paid:true} strike?strike.Damage:0)-(QuietSource?(Launch??Root.CompletedLaunch)?.PaidDamage??0:0)-(PublicRound?.Cast?.Chain?.Earlier?.Payment is {} earlier && earlier.Boundary.Defender==id?earlier.Damage:0)
            -(Root.Exchanges?.Damage(id)??0)-(PublicRound?.Cast?.Contact is {Paid:true} paid && paid.Boundary.Defender==id?paid.Damage:0)-(Root.Session??[]).Where(h=>h.Boundary.Defender==id).Sum(h=>h.Damage)-(Root.Hit is {Paid:true} h?h.Damage:0),HitstopRemainingFrames=Root.ContactFreeze,
        AuthoredAirMotion=AirPose is {State:5040 or 600} || Dash!=null && Root.State==105 || Launch!=null && Root.State==203,
        LogicState=!QuietSource && PublicRound?.Cast?.Chain?.Sequence?.Wall!=null && Root.State==10
            ?FighterLogicState.Crouching:RunStun is {} received?(received.Blocked?FighterLogicState.Blockstun:FighterLogicState.Hitstun):
            AirPose is {Hurt:true}?FighterLogicState.AirHitstun:AirPose is {State:5040 or 600} || Dash!=null && Root.State==105 || Launch!=null && Root.State==203?FighterLogicState.Airborne:Root.Block?.Impact!=null || Launch!=null && Root.State is 150 or 151 or 152 or 153?FighterLogicState.Blockstun:Fall!=null?Root.State switch
        {
            5035 when Launch!=null=>FighterLogicState.AirHitstun,
            5030 or 5050=>FighterLogicState.AirHitstun,5120=>FighterLogicState.Wakeup,
            _=>FighterLogicState.Knockdown
        }:Launch!=null && Root.State==5001 || Root.State==5000 && PublicRound?.Cast!=null || Root.Hit is {Clock.Reaction.TerminalRequested:false}?FighterLogicState.Hitstun:FighterLogicState.Standing,
        StunRemainingFrames=RunStun is {} rcv?2+(rcv.Ground?.Shake??rcv.Guard!.Value.Shake)+Math.Max(0,rcv.Ground?.Hit??rcv.Guard!.Value.Hit):Launch is {} active && Root.State is 5000 or 5001 or 150 or 151 or 152 or 153?2+active.Shake+Math.Max(0,active.Hit):Root.Block?.Impact is {} guard?2+guard.Shake+Math.Max(0,guard.Hit):Fall!=null && Root.State>=5100?Math.Max(1,Fall.DownTime):Root.Hit==null && Root.State==5000 && PublicRound?.Cast?.Contact is {} receipt?Math.Max(1,receipt.Shake-Root.Time):Root.Hit is {Clock.Reaction.TerminalRequested:false} hit?2+hit.Clock.Shake+Math.Max(0,hit.Clock.Hit):0
    };
    internal void ValidateProjection(FighterState fighter)
    {
        if((Root?.Exchanges!=null || Root?.Hit?.Origin?.Mutual==true) &&
           PublicRound?.Cast is not {Continuous:true,AfterRise:true})
            throw new ArgumentException("Unexpected linked exchange.");
        if(Root?.CompletedLaunch!=null && PublicRound?.Cast?.Chain?.Sequence?.CanRoute!=true)throw new ArgumentException("Unbound directional history.");
        if(Root?.Block!=null && PublicRound?.Cast?.AfterRise!=true && PublicRound?.Cast?.Chain==null)
            throw new ArgumentException("Guard without an admitted helper session.");
        if((PublicRound?.Cast is {AfterRise:true} or {Chain.FundingSuspended:true})!=(Root?.PrecedingHelper!=null) ||
           (Root?.PrecedingHelper!=null)!=(Root?.Signals!=null))
            throw new ArgumentException("Incompatible helper payment history.");
        if(PublicRound!=null)
        {
            PublicRound.Validate(this,fighter);
            if(Launch is {} launch)
            {
                launch.Validate(this,fighter);
                return;
            }
            if(PublicRound.Countdown>0 || PublicRound.Cast is {AfterRise:false})return;
            if(Root?.Block is {ReturnFrame:<0} guard)
            {
                if(Root.State is not(120 or 130 or 140 or 150 or 151) || Root.Hit!=null ||
                   Root.Attack!=null || Root.ContactFreeze!=0 || Root.Session!=null && PublicRound.Cast?.Continuous!=true ||
                   (guard.Impact!=null)!=(Root.State is 150 or 151) || (guard.Pose==null)!=(guard.Impact!=null) ||
                   Root.Variables is not {Count:60} || Root.Variables.Where((v,i)=>!(PublicRound.Cast?.Continuous==true && QuietSource && i==4 && v is >=0 and <=30) && v!=(QuietSource&&i==22?1000:0)).Any() ||
                   Root.Time<0 || Root.Time>Frame || !SourceFloat32.Finite(Root.PositionX) ||
                   !SourceFloat32.Finite(Root.VelocityX) || fighter!=Project(fighter.Id,fighter.MaxHealth))
                    throw new ArgumentException("Unproved public guard projection.");
                return;
            }
        }
        if(OwnedRound is {} round)
        {
            round.CheckSeat(this,fighter);
            return;
        }
        var chain=PublicRound?.Cast?.Chain;
        bool retreat=QuietSource && MixedSession && chain?.Sequence is
            {CanNeutralRetreat:true,Neutral:{End:-1,Dash:{} jump}} &&
            Root is {State:105 or 106,Attack:null,Hit:null,Block:null,ContactFreeze:0} &&
            Root.State==Root.Animation && Root.Time==Root.AirTime && Root.Time>0 &&
            (Root.State==105?jump.Land==-1 && Root.PreviousState==20 && Root.Time==Frame-jump.Press:
             jump.Land>jump.Press && Root.PreviousState==105 && Root.Time==Frame-jump.Land &&
             jump.Y==0 && jump.Vy==0 && Root.VelocityX==0);
        if(AirPose is {} p)
        {
            if(!MixedSession || chain?.Sequence is not {CanPursue:true,Neutral.End:-1} ||
               Root is not {Hit:null,Attack:null,Block:null} || Root.ContactFreeze!=(Root.Pursuit?.Run?.Impact?.Freeze??0) ||
               Root.State!=p.State || Root.Time!=p.Time || Root.PreviousState!=p.Previous ||
               Root.Animation!=p.Animation || Root.AirTime!=p.AirTime || Root.PositionX!=p.X ||
               Root.VelocityX!=p.Vx || !SourceFloat32.Finite(p.Y) || !SourceFloat32.Finite(p.Vy) ||
               p.State==600 && Root.Pursuit?.Hit?.Reply?.Active!=true ||
               p.State is not (5020 or 5030 or 5040 or 600 or 52) || p.State==5020 && p.Time==0 &&
               Root.Pursuit!.Hit!.Boundary.Frame!=Frame-1)
                throw new ArgumentException("Invalid source air response.");
            retreat=true;
        }
        bool running=!QuietSource && chain?.Sequence?.CanIntercept==true && Root?.Pursuit?.Run is {Running:true,Body:{} rp} &&
            rp.Matches(Root) && Root is {Attack:null,Hit:null,Block:null,ContactFreeze:0};
        int normal=!QuietSource && Root?.Pursuit is {Choice.State:201} pursuit && Root.Attack?.EntryFrame==pursuit.Press?201:
            QuietSource && (chain?.Sequence?.Last?.State??chain?.Close?.Selected)==205?205:200;
        bool wall=chain?.Sequence?.Wall!=null;
        if(wall && !QuietSource && Root?.State is 10 or 12)retreat=true;
        int sessionLimit=Root?.CompletedLaunch!=null || wall?SourceLaunch.RouteLimit:PublicRound?.Cast?.Chain==null?600:PublicRound.Cast.RecastLimit;
        if(Root is null||Frame<0||Root.Owner is not {Length:64} hash||!hash.All(Uri.IsHexDigit)||
            MixedSession&&!MixedRecovery||MixedRecovery&&!MixedPayment||MixedPayment&&!MixedContact||MixedContact&&!MixedWhiff||MixedWhiff&&(!MixedNeutral||Root.Attack is {} mixedAttack&&Punch?.LastPressFrame!=mixedAttack.EntryFrame)||MixedNeutral&&((Punch!=null)!=MixedWhiff||ContactGeometry!=MixedContact||ContactSettlement!=MixedPayment||ContactRecovery!=MixedRecovery||ContactSession!=MixedSession||AttackProfile!=0||!MixedWhiff&&Root.Attack!=null||!MixedPayment&&(Root.Hit!=null||Root.ContactFreeze!=0)||!MixedSession&&Root.Session!=null||MixedContact&&!MixedSession&&Root.State==20||!retreat&&!running&&Root.State is not(0 or 20)&&!(MixedWhiff&&Root.State==normal)&&!(MixedPayment&&Root.State==5000)&&!(MixedRecovery&&Root.State==5001)||Frame>(MixedSession?sessionLimit:112)||!MixedPayment&&Root.Power!=0)||QuietWalk&&(!QuietSource||Frame>0&&Root.Time==0&&AirPose==null&&!(ContactSettlement&&Root.Hit is {Paid:false})&&!(ContactRecovery&&Root.Hit is {Clock.Reaction.TerminalRequested:false}))||QuietAttack&&(!QuietWalk||Punch==null||Root.Attack is {} quietActive&&Punch.LastPressFrame!=quietActive.EntryFrame)||QuietSource&&((Punch!=null)!=QuietAttack||ContactGeometry&&!QuietAttack||ContactSettlement&&(!QuietAttack||ContactSession&&AttackProfile!=57&&!MixedSession)||
                (QuietWalk?(!retreat&&Root.State is not(0 or 20)&&!(QuietAttack&&(Root.State==normal||AttackProfile is 205 or 56 or 57&&Root.State==205))&&!(ContactSettlement&&Root.State==5000)&&!(ContactRecovery&&Root.State==5001)||Frame>(AttackProfile==57||MixedSession?sessionLimit:112)):(Root.State!=0||Frame>30)))||AttackProfile is not(0 or 201 or 205 or 230 or 48 or 49 or 56 or 57)||AttackProfile==57&&(!QuietAttack||!ContactRecovery||!ContactSession)||AttackProfile is 205 or 56&&(!QuietAttack||!ContactRecovery||ContactSession)||AttackProfile!=0&&AttackProfile is not(205 or 56)&&!ContactSession||ContactSession&&!ContactRecovery||!ContactSession&&Root.Session!=null||ContactRecovery&&!ContactSettlement||ContactSettlement&&!ContactGeometry||ContactGeometry&&Punch is null||!retreat&&!running&&Root.State is not(0 or 20 or 5000 or 5001)&&Root.State!=(AttackProfile is 201 or 205 or 230?AttackProfile:normal)&&!(AttackProfile is 48 or 49&&Root.State==230)&&!(AttackProfile==49&&Root.State==201)&&!(AttackProfile is 56 or 57&&Root.State==205)||
            (!running&&Root.State is 5000 or 5001)!=(Root.Hit is {Clock.Reaction.TerminalRequested:false})||Root.Hit is {Clock.Reaction.TerminalRequested:true}&&(!ContactRecovery||Root.State!=0)||!ContactSettlement&&(Root.Hit!=null||Root.ContactFreeze!=0)||(Root.State==(AttackProfile is 201 or 205 or 230?AttackProfile:normal)||AttackProfile is 48 or 49&&Root.State==230||AttackProfile==49&&Root.State==201)&&Punch is null||
            Punch is {} punch&&(AttackProfile is 48 or 49?(punch.LastPressFrame>=0?punch.LastProfile is not(200 or 230):punch.LastProfile!=0):punch.LastProfile!=0)||
            AttackProfile is 48 or 49&&Root.Attack is {} active&&(Punch?.LastProfile!=(Root.State==201?200:Root.State)||Punch?.LastPressFrame!=active.EntryFrame)||
            Punch is {} history&&(history.LastPressFrame< -1||history.LastPressFrame>=Frame||history.Held&&history.LastPressFrame<0)||Root.Facing is not(-1 or 1)||Root.Time<0||Root.Time>Frame||
            Root.Variables is not {Count:60}||!SourceFloat32.Finite(Root.PositionX)||!SourceFloat32.Finite(Root.VelocityX)||
            LastDirection is <-1 or >1||LastForwardFrame< -1||LastBackFrame< -1||LastForwardFrame>=Frame||LastBackFrame>=Frame||
            LastDirection==1&&LastForwardFrame!=Frame-1||LastDirection==-1&&LastBackFrame!=Frame-1||
            LastForwardFrame>=0&&LastForwardFrame==LastBackFrame||fighter!=Project(fighter.Id,fighter.MaxHealth))
            throw new ArgumentException("Actual neutral host projection drift.");
    }
}

public sealed record SourceActualPunchHistory(bool Held=false,int LastPressFrame=-1)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int LastProfile {get;init;}
}
