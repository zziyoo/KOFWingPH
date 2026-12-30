using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

// Intro is the engine's signed clock. Wins belongs to the owned library,
// independent of seat assignment. PeerWins belongs to the other library.
public sealed record SourceMatchClock(int Number,int StartFrame,int Phase,int Intro,
    int WinWait,int WinPose,int Wins,int SlowTime,int PlayTime=0,int FadeTime=0,
    bool RoundNotOver=false,bool Over=false)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int PeerWins {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int PastSkippedDraws {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceGlobalPause? Pause {get;init;}
}

public sealed record SourceMatchDefense(uint Final=0x3f800000,uint Fall=0x3f800000);

// The birth frame selects the current AIR tick even during owner hitpause.
// Separate receipts permit overlapping sparks on a cancel.
public readonly record struct SourceMatchSpark(int Action,int Birth,int Duration);

// An authored attack can replace its HitDef without re-entering the state.
// Each contact belongs to one use of one site, even after the body retires.
public readonly record struct SourceNormalSite(int Entry,int Line,int Activation);
public readonly record struct SourceNormalFilter(int Entry,int Line,int Issued,int Mask,int Time);
public sealed record SourceBorrowedContactOrigin(string Body,int Entry,uint X,int Facing,int Animation);

public readonly record struct SourceNormalContact(int State,int Frame,bool Guarded)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceNormalSite? Site {get;init;}
    // Recorded by the actual directed hit, not by a detached receiver caller.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceBorrowedContactOrigin? BorrowOrigin {get;init;}
}
public sealed record SourceNormalBank(string Commands,string Moves,string Crouch,string? Button,
    string Posture,IReadOnlyList<SourceNormalContact> Contacts)
{
    public IReadOnlyList<SourceNormalContact> Contacts {get;init;}=Array.AsReadOnly(Contacts.ToArray());
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceNormalFilter? Filter {get;init;}

    // Target identity survives successive contacts while the defender
    // remains in MoveType H. Each new physical entry starts a new epoch.
    internal int Acquisition(int frame)
    {
        if(Moves!=SourceGroundNormals.ExchangeDigest||Contacts.LastOrDefault() is not {Site:{} last} hit||
            hit.Frame!=frame)return frame;
        return Contacts.First(c=>c.Site?.Entry==last.Entry).Frame;
    }
}

public sealed record SourceMatchSeat(string Owner,SourceMatchClock Clock,uint StartX,int StartFacing,
    IReadOnlyList<SourceMatchSpark> Sparks,int OpeningPower=0,int FlashTime=-1,int LastDown=-1,SourceKnockoutFrame? Knockout=null,SourceJumpFrame? Jump=null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceSpecialBank? Special {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceCaptureFrame? Capture {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceNormalBank? Normals {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? SweepOwner {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? BorrowOwner {get;init;}
    private IReadOnlyList<SourceBorrowedNormalReceipt>? _borrowHistory;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceBorrowedNormalReceipt>? BorrowHistory
    {get=>_borrowHistory;init=>_borrowHistory=value==null?null:Array.AsReadOnly(value.ToArray());}
    private IReadOnlyList<SourceSweepReceipt>? _sweepHistory;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceSweepReceipt>? SweepHistory
    {get=>_sweepHistory;init=>_sweepHistory=value==null?null:Array.AsReadOnly(value.ToArray());}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? AirOwner {get;init;}
    // Null denotes the legacy authority. The contact library admits a
    // single airborne payment per round, retaining it after landing.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? AirHitFrame {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? PeerVictoryOwner {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? OwnedKoOwner {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceKnockoutFrame? OwnedKnockout {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int KoExplod {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceMatchDefense? Defense {get;init;}
    [JsonIgnore] public uint FinalDefense=>Defense?.Final??0x3f800000;
    [JsonIgnore] public uint FallDefense=>Defense?.Fall??0x3f800000;
    // Only the dual-finish products prove the longer second round and
    // all fifty contacts. Q80 and air-only readers retain their old limits.
    internal SourceKnockoutFrame? Lethal=>Knockout??OwnedKnockout;
    internal int FrameLimit=>PeerVictoryOwner==null?MaxFrames:PeerFrames;
    internal int ContactLimit=>PeerVictoryOwner==null?MaxContacts:50;
    public IReadOnlyList<SourceMatchSpark> Sparks {get;init;}=Array.AsReadOnly(Sparks.ToArray());
    internal const int MaxFrames=4096, MaxContacts=32, PeerFrames=5794;
    internal int MeterBirth=>Clock.Number==1?1:Clock.StartFrame;

    internal FighterState Project(FighterState f)
    {
        if(Special is {} b)
        {
            if(b.StateOwner!=b.Seat&&Capture!=null&&f.SourceActualNeutralHost!.Root.State==1406)
            {
                // Keep the native crossing sample in the bank. The fighter
                // projection stops at the floor until next tick's SelfState.
                var y=SourceFloat32.Project(SourceFloat32.Negate(b.PositionY));
                return f with{LogicState=FighterLogicState.AirHitstun,
                    PositionY=y<FixedPoint.Zero?FixedPoint.Zero:y,
                    VelocityY=SourceFloat32.Project(SourceFloat32.Negate(b.VelocityY))};
            }
            if(b.StateOwner!=b.Seat)
                return f with{LogicState=FighterLogicState.Thrown,
                    PositionY=SourceFloat32.Project(SourceFloat32.Negate(b.PositionY))};
            if(b.Recovery is {} live)
                return f with{LogicState=f.SourceActualNeutralHost!.Root.State==5120?
                    FighterLogicState.Wakeup:FighterLogicState.Knockdown,
                    PositionY=SourceFloat32.Project(SourceFloat32.Negate(live.PositionY)),
                    VelocityY=SourceFloat32.Project(SourceFloat32.Negate(live.VelocityY)),
                    StunRemainingFrames=Math.Max(1,live.DownTime)};
        }
        if(Jump is {} jump)
        {
            var body=f.SourceActualNeutralHost!.Root;
            return body.State switch
            {
                40=>f with{LogicState=FighterLogicState.PreJump,PhaseRemainingFrames=6-body.Time},
                50 or 600=>f with{LogicState=FighterLogicState.Airborne,AirAttackUsed=body.State==600,
                    JumpKind=body.Variables[4]==1?JumpKind.ShortHop:JumpKind.HighJump,
                    PositionY=SourceFloat32.Project(SourceFloat32.Negate(jump.PositionY)),
                    VelocityY=SourceFloat32.Project(SourceFloat32.Negate(jump.VelocityY))},
                52=>f with{LogicState=FighterLogicState.Landing,StunRemainingFrames=6-body.Time},
                _=>throw new ArgumentException("Jump without airborne or landing body.")
            };
        }
        if(Lethal is not {} ko)return f;
        if(ko.Posture=="A")
            return f with{LogicState=FighterLogicState.AirHitstun,
                PositionY=SourceFloat32.Project(SourceFloat32.Negate(ko.PositionY)),
                VelocityY=SourceFloat32.Project(SourceFloat32.Negate(ko.VelocityY))};
        return f with{PositionY=SourceFloat32.Project(SourceFloat32.Negate(ko.PositionY)),
            VelocityY=SourceFloat32.Project(SourceFloat32.Negate(ko.VelocityY)),
            LogicState=ko.Posture=="L"?FighterLogicState.Knockdown:FighterLogicState.Hitstun,
            StunRemainingFrames=Math.Max(1,ko.Hit+ko.Shake)};
    }
}

public sealed partial record SourceOwnedRound
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceMatchSeat? Match {get;init;}

    internal static void CheckMatch(BattleState state,SourceOwnedRound a,SourceOwnedRound b)
    {
        var own=a.Foreign?b:a;
        var peer=a.Foreign?a:b;
        if(own.Match is not {} x||peer.Match is not {} y||x.Clock is not {} c||y.Clock!=c||
           x.Owner!=SourceActualNeutralProgram.MatchDigest||x.Owner!=y.Owner||
           own.Duel?.RollOwner==null||peer.Duel?.RollOwner==null||x.Knockout!=null||y.FlashTime!=-1||y.Jump!=null||
           x.BorrowOwner!=y.BorrowOwner||x.BorrowOwner!=null&&!SourceGroundNormals.HasBorrowOwner(x.BorrowOwner)||
           x.BorrowOwner!=SourceGroundNormals.GenericBorrowDigest&&
               (x.Normals?.Contacts.Any(c=>c.BorrowOrigin!=null)==true||y.Normals?.Contacts.Any(c=>c.BorrowOrigin!=null)==true)||
           x.BorrowOwner==null&&(x.BorrowHistory!=null||y.BorrowHistory!=null||own.BorrowedNormal!=null||peer.BorrowedNormal!=null)||
           x.BorrowOwner!=null&&x.SweepOwner==null||x.BorrowHistory!=null||y.BorrowHistory?.Count>50||
           x.SweepOwner!=y.SweepOwner||x.SweepOwner is not(null or SourceGroundNormals.SweepDigest)||
           x.SweepOwner==null&&(x.SweepHistory!=null||y.SweepHistory!=null)||
           x.SweepHistory is {} sh&&sh.Count>50||y.SweepHistory is {} ph&&ph.Count>50||
           x.PeerVictoryOwner!=y.PeerVictoryOwner||x.PeerVictoryOwner is not(null or SourcePeerVictory.Digest)||
           x.OwnedKoOwner!=y.OwnedKoOwner||x.OwnedKoOwner!=(x.PeerVictoryOwner==null?null:SourceOwnedKnockout.Digest)||
           x.PeerVictoryOwner==null&&(c.PeerWins!=0||c.PastSkippedDraws!=0||x.OwnedKnockout!=null)||
           x.PeerVictoryOwner!=null&&x.AirOwner==null||y.OwnedKnockout!=null||y.Defense!=null||y.KoExplod!=0||
           x.OwnedKnockout==null&&x.KoExplod!=0||(x.PeerVictoryOwner!=null)!=(x.Defense!=null)||
           c.PastSkippedDraws<0||c.PastSkippedDraws>2*c.StartFrame||
           (x.Capture==null)!=(y.Capture==null)||(x.Capture==null)!=(c.Pause==null)||
           x.Capture!=null&&(x.Special==null||y.Special==null)||
           c.Pause is {} pause&&(pause.Remaining is <0 or >2||pause.Frozen<0||pause.Frozen>state.Frame-c.StartFrame||
              pause.Requests<0||pause.Requests>state.Frame-c.StartFrame||
              (pause.Requests==0?pause!=new SourceGlobalPause():
                 pause.Issuer!=y.Special!.Seat||!pause.Background||pause.Buffer is not (-3 or 2)||
                 pause.Buffer<0&&pause.Remaining!=0||pause.Frozen!=2L*pause.Requests-
                 (pause.Buffer<0?2:Math.Max(0,pause.Remaining-1))))||
           (x.Normals==null)!=(y.Normals==null)||x.Normals!=null&&x.PeerVictoryOwner==null||
           x.AirOwner is not(null or SourceJump.AirDigest)||x.AirOwner!=y.AirOwner||
           x.Jump?.Air!=null&&x.AirOwner==null||y.AirHitFrame!=null||
           x.AirHitFrame is int edge&&(x.AirOwner==null||edge< -1||edge>=state.Frame||
               edge>=0&&(edge<c.StartFrame||own.LastContact<edge||own.Hits==0||peer.Received==0))||
           x.Jump is {} jump&&(c.Phase!=2||y.Knockout!=null||own.Control!=jump.Control||jump.ActiveTicks<1||
               jump.ActiveTicks>state.Frame-c.StartFrame||own.Reaction!=null||own.Guard!=null||own.GuardHit!=null)||
           !SourceFloat32.Finite(x.StartX)||!SourceFloat32.Finite(y.StartX)||
           x.StartFacing is not (-1 or 1)||x.StartFacing!=-y.StartFacing||
           (BitConverter.UInt32BitsToSingle(y.StartX)-BitConverter.UInt32BitsToSingle(x.StartX))*x.StartFacing<34||
           c.Number is <1 or >2||c.StartFrame<0||(c.StartFrame==0)!=(c.Number==1)||
           c.StartFrame>state.Frame||c.Number==2&&c.StartFrame==state.Frame||
           c.Number==1&&(x.OpeningPower!=0||y.OpeningPower!=0)||
           x.OpeningPower is <0 or >=3000||y.OpeningPower is <0 or >=3000||
           own.Countdown!=Math.Max(0,c.Intro)||c.Intro is <-256 or >5||
           c.Phase!=(c.Intro>3?0:c.Intro>0?1:c.Intro==0?2:c.Intro>=-45?3:4)||
           c.Over!=(c.Intro==-256)||c.Wins is <0 or >2||c.PeerWins is <0 or >2||c.Wins+c.PeerWins!=c.Number-(c.Intro<=-10?0:1)||
           c.SlowTime is <0 or >60||c.PlayTime<0||c.PlayTime>state.Frame-c.StartFrame||c.FadeTime is <0 or >30||
           c.WinPose is <-400 or >45||c.WinWait is <0 or >900||
           (c.Phase<4&&c.WinPose!=45)||c.Phase==4&&(own.Control||peer.Control)||
           (c.Phase>2&&x.OwnedKnockout==null)!=(x.FlashTime>0)||x.FlashTime is 0 or < -1||
           c.Phase>2&&x.OwnedKnockout==null&&(peer.Damage!=1200||x.FlashTime!=y.Knockout?.ActiveTicks-1)||
           y.Knockout is {} ko&&(peer.Control||peer.Reaction!=null||ko.ActiveTicks<0||ko.ActiveTicks>state.Frame||
              (peer.Damage==1200)!=(ko.ActiveTicks>0))||
           x.OwnedKnockout is {} fatal&&(own.Control||own.Reaction!=null||x.Jump!=null||y.Knockout!=null||
              fatal.ActiveTicks<0||fatal.ActiveTicks>state.Frame||(own.Damage==1500)!=(fatal.ActiveTicks>0)||
              c.Phase>2&&own.Damage!=1500)||
           own.Damage==1500&&x.OwnedKnockout==null||own.Damage is <0 or >1500||peer.Damage is <0 or >1200||peer.Damage==1200&&y.Knockout==null||
           state.Round.IsFinished!=c.Over||c.Over&&state.Round!=RoundState.FromFinalHealth(
               RoundState.InProgress,state.Fighter(0).Health,state.Fighter(1).Health))
            throw new ArgumentException("Invalid source match clocks, receipts or result.");
    }
}
