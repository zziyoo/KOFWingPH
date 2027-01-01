using System.Text.Json.Serialization;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

public enum SourceExplodExit { Explicit, AnimationEnd, Lifetime, RoundEnd, OwnerHit }
public sealed record SourceExplodRemoval(int InstanceId, SourceExplodExit Reason);

/// <summary>Creator identity is exact: a helper's effects do not become its root's effects.</summary>
public readonly record struct SourceExplodOwner(int Seat, int RootId, int? HelperId = null);

/// <summary>Last genuinely advancing world frame and non-advancing interval before it.
/// Trailing frozen frames do not mutate this witness. No historical clock is invented for old finite clips.</summary>
public sealed record SourceExplodProgress(int LastAdvanceFrame,int SkippedBeforeAdvance) {
    internal SourceExplodProgress Advance(int worldFrame) {
        if(worldFrame<=LastAdvanceFrame)throw new InvalidOperationException("Explod clock did not advance to a later world frame.");
        return new(worldFrame,checked((int)((long)SkippedBeforeAdvance+worldFrame-LastAdvanceFrame-1)));
    }
}

/// <summary>Opt-in screen projection. Its logical anchor is the fight screen top-left,
/// never a world/camera or fighter coordinate. Both axis values are exact multiples of 1/1024.</summary>
public sealed record SourceScreenLeftTop(int ScaleX1024,int ScaleY1024,int SourceWidth,string AirLayout) {
    public const int Unit=1024, Maximum=2048*Unit;
    internal static readonly string[] AirWords=Enumerable.Range(0,8).Select(i=>"screenair"+i).ToArray();
    internal static readonly HashSet<string> Fields=new(AirWords.Concat(["screenscalex","screenscaley","screenlocalcoord"]),StringComparer.Ordinal);
    internal static SourceScreenLeftTop From(IReadOnlyDictionary<string,int> v)=>new(v["screenscalex"],v["screenscaley"],v["screenlocalcoord"],
        string.Concat(AirWords.Select(k=>unchecked((uint)v[k]).ToString("x8",System.Globalization.CultureInfo.InvariantCulture))));
    internal bool IsValid()=>Valid(ScaleX1024,ScaleY1024) && SourceWidth==320 && AirLayout is {Length:64} && AirLayout.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
    public static bool Valid(int x,int y)=>x is >0 and <=Maximum && y is >0 and <=Maximum;
}
/// <summary>Candidate helper provenance survives destruction; its logical ID is never reused.</summary>
public sealed record SourceCandidateExplodHelper(int InstanceId,int RootNativeId,int BirthFrame,int? RetiredFrame=null)
{
    internal bool Valid=>InstanceId>0&&RootNativeId>=0&&BirthFrame>=0&&(RetiredFrame is null||RetiredFrame>=BirthFrame);
}
public sealed record SourceExplodRandomOffset(float ExtentX,float ExtentY,float OffsetX,float OffsetY)
{
    internal bool Valid=>float.IsFinite(ExtentX)&&float.IsFinite(ExtentY)&&float.IsFinite(OffsetX)&&float.IsFinite(OffsetY)&&
        ExtentX is >=0 and <=4096&&ExtentY is >=0 and <=4096&&Math.Abs(OffsetX)<=ExtentX/2&&Math.Abs(OffsetY)<=ExtentY/2;
}
/// <summary>Candidate-controller visual provenance, retaining native screen-side or P1 coordinates.</summary>
public sealed record SourceRootExplodVisual(int NativeActorId,int Phase,int SourceLine,bool ScreenLeft,
    float X,float Y,float ScaleX,float ScaleY,bool OwnPalette,bool OnTop,int SpritePriority,string Archive,string ActionOwner)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool ScreenRight {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RemoveOnGetHit {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool BackAnchor {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool ExplicitZeroShadow {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceExplodRandomOffset? RandomOffset {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceCandidateExplodHelper? Helper {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool PeerAnchor {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? PeerNativeActorId {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int InitialBindTime {get;init;}
    [JsonIgnore] public bool Screen=>ScreenLeft||ScreenRight;
    internal bool Valid=>NativeActorId>=0&&Phase is -3 or -2 or -1 or 0&&SourceLine>0&&!(ScreenLeft&&ScreenRight)&&(!PeerAnchor||!Screen)&&(PeerAnchor&&(Helper!=null||PeerNativeActorId!=null)?PeerNativeActorId is >=0&&PeerNativeActorId!=NativeActorId&&PeerNativeActorId!=Helper?.RootNativeId:PeerNativeActorId==null)&&
        (RandomOffset==null||RandomOffset.Valid&&Phase==0&&PeerAnchor&&Helper!=null&&!Screen)&&(!ExplicitZeroShadow||Phase==0&&Helper==null)&&(!BackAnchor||Phase==0&&Helper!=null&&Screen&&InitialBindTime==1&&X==0&&Y==0)&&(!RemoveOnGetHit||Phase==0&&(Helper==null||BackAnchor))&&(Helper is null||Phase==0&&Helper.Valid&&NativeActorId!=Helper.RootNativeId)&&
        (InitialBindTime==0||InitialBindTime==1&&Phase==0&&Helper!=null&&!PeerAnchor&&(!Screen||BackAnchor)||InitialBindTime is >=2 and <=3600&&Phase==0&&!Screen&&!PeerAnchor&&Helper==null)&&
        float.IsFinite(X)&&float.IsFinite(Y)&&float.IsFinite(ScaleX)&&float.IsFinite(ScaleY)&&ScaleX>=0&&ScaleY>=0&&
        Math.Abs(X)<=1000000&&Math.Abs(Y)<=1000000&&Archive is {Length:64}&&Archive.All(Uri.IsHexDigit)&&
        ActionOwner is {Length:64}&&ActionOwner.All(Uri.IsHexDigit);
}
public readonly record struct SourceExplodFloatAnchor(uint X,uint Y)
{
    internal bool Valid=>SourceFloat32.Finite(X)&&SourceFloat32.Finite(Y)&&Math.Abs(BitConverter.UInt32BitsToSingle(X))<=1000000&&Math.Abs(BitConverter.UInt32BitsToSingle(Y))<=1000000;
    internal bool NonExact=>SourceFloat32.Compare(SourceFloat32.FromFixed(SourceFloat32.Project(X)),X)!=0||SourceFloat32.Compare(SourceFloat32.FromFixed(SourceFloat32.Project(Y)),Y)!=0;
    public float WorldX(int offset,Facing facing)=>BitConverter.UInt32BitsToSingle(X)+offset*(facing==Facing.Right?1:-1);
    public float WorldY(int offset)=>BitConverter.UInt32BitsToSingle(Y)-offset;
}
/// <summary>Source AIR length and loop boundary are compiled data, independent of a visual node.</summary>
public sealed record SourceExplodInstance(int InstanceId, SourceExplodOwner Owner, int SourceId,
    int SourceState, int ControllerSite, string? CreatorDefinition, int CreatedFrame,
    int Animation, int AnimationLength, int LoopStart, int RemoveTime, int Time,
    FixedPoint X, FixedPoint Y, Facing Facing, Facing AnchorFacing, int FacingFactor, int BindTarget, int? BindHelperId,
    int BindTime, int OffsetX, int OffsetY, int PauseMoveTime, int SuperMoveTime,
    bool IgnoreHitPause)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool TerminalHold { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceExplodProgress? HeldProgress {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceScreenLeftTop? ScreenLeftTop {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceRootExplodVisual? RootVisual {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceExplodFloatAnchor? FloatAnchor {get;init;}
    [JsonIgnore] public int AnimationTick => Time == 0 ? 0 : TerminalHold ? Math.Min(Time-1,AnimationLength-1) :
        Time - 1 < AnimationLength ? Time - 1 : LoopStart + (Time - 1 - LoopStart) % (AnimationLength - LoopStart);
}

/// <summary>Source-authorized fightfx creation request without a supplied common AIR/SFF.
    /// This is not a live animation or an inferred lifetime.</summary>
public sealed record SourceExternalFightFx(int Seat,int NativeId,int Frame,int State,int Site,int Line,int Animation,bool Under,
    float X,float Y,int Facing,string Archive,string ActionOwner)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceActionEffect? AuthoredExplod {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? DefinitionArchive {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? DefinitionOwner {get;init;}
    internal bool Valid=>Seat is 0 or 1&&NativeId>=0&&Frame>=0&&Site is >=0 and <=65535&&Line>0&&
        (AuthoredExplod==null?State is 5100 or 5110&&Animation is >=60 and <=62:
            AuthoredExplod.Kind=="fightfxexplod"&&AuthoredExplod.State==State&&AuthoredExplod.Site==Site&&AuthoredExplod.Line==Line&&
            Animation>=0&&AuthoredExplod.Values.Count==16&&AuthoredExplod.Values.GetValueOrDefault("anim").AsInt==Animation&&AuthoredExplod.Values.GetValueOrDefault("postype").Text=="P1")&&float.IsFinite(X)&&float.IsFinite(Y)&&Math.Abs(X)<=1000000&&Math.Abs(Y)<=1000000&&Facing is -1 or 1&&
        Archive is {Length:64}&&Archive.All(Uri.IsHexDigit)&&ActionOwner is {Length:64}&&ActionOwner.All(Uri.IsHexDigit)&&
        (DefinitionOwner==null?DefinitionArchive==null:AuthoredExplod!=null&&DefinitionOwner!=ActionOwner&&
            DefinitionOwner is {Length:64}&&DefinitionOwner.All(Uri.IsHexDigit)&&DefinitionArchive is {Length:64}&&DefinitionArchive.All(Uri.IsHexDigit));
}

/// <summary>Immutable round domain. A null domain leaves all historical checkpoints unchanged.</summary>
public sealed class SourceExplodsState
{
    public const int Capacity = 128;
    public int NextInstanceId { get; }
    public IReadOnlyList<SourceExplodInstance> Instances { get; }
    public IReadOnlyList<SourceExplodRemoval> Removals { get; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceExternalFightFx>? ExternalFightFx {get;}

    [JsonConstructor]
    public SourceExplodsState(int nextInstanceId, IReadOnlyList<SourceExplodInstance> instances,
        IReadOnlyList<SourceExplodRemoval> removals,IReadOnlyList<SourceExternalFightFx>? externalFightFx=null)
    {
        if (nextInstanceId < 1 || instances.Count+(externalFightFx?.Count??0) > Capacity || removals.Count > Capacity * 2||
            externalFightFx is {} ext&&(ext.Count==0||ext.Any(e=>!e.Valid)||ext.Distinct().Count()!=ext.Count))
            throw new ArgumentException("Invalid Explod domain capacity or allocator.");
        int last = 0;
        foreach (var e in instances) {
            if (e.InstanceId <= last || e.InstanceId >= nextInstanceId || e.SourceId < 0 && !(e.SourceId==-1&&e.RootVisual is {Screen:false} anon&&(e.Owner.HelperId==null||anon is {InitialBindTime:1,Helper:not null,PeerAnchor:false} or {RandomOffset:not null,Helper:not null,PeerAnchor:true})) ||
                e.Owner.Seat is not (0 or 1) || e.Owner.RootId < 0 || e.Owner.HelperId is <= 0 ||
                e.SourceState < 0 || e.ControllerSite<0 || e.ControllerSite>(e.RootVisual is null?127:65535) || e.CreatedFrame < 0 ||
                e.Animation < 0 || e.AnimationLength is < 1 or > 3600 || e.LoopStart < 0 || e.LoopStart >= e.AnimationLength ||
                e.TerminalHold && e.LoopStart!=0 || e.TerminalHold!=(e.HeldProgress!=null) ||
                e.RemoveTime < -2 || e.Time < 0 || (e.RemoveTime>=0 && e.Time>Math.Max(1,e.RemoveTime)) ||
                (e.RemoveTime==-2 && !e.TerminalHold && e.Time>e.AnimationLength) || e.BindTime < -1 || e.BindTarget is < 0 or > 4 ||
                (e.BindTarget==4)!=(e.RootVisual?.Screen==true) ||
                e.FloatAnchor is {} fa&&(e.RootVisual is null||e.RootVisual.Screen||!fa.Valid||!fa.NonExact||e.X!=SourceFloat32.Project(fa.X)+FixedPoint.FromInt(e.OffsetX)*(e.AnchorFacing==Facing.Right?1:-1)||e.Y!=SourceFloat32.Project(fa.Y)-FixedPoint.FromInt(e.OffsetY)) ||
                e.RootVisual is {} rootVisual && (!rootVisual.Valid||e.Owner.HelperId!=rootVisual.Helper?.InstanceId||e.BindTarget!=(rootVisual.Screen?4:rootVisual.PeerAnchor?2:0)||rootVisual.PeerAnchor&&(e.OffsetX!=0||e.OffsetY!=0||e.SourceId<0&&rootVisual.RandomOffset==null||
                 e.BindTime==-1&&(rootVisual.Helper!=null||rootVisual.Phase!=0||rootVisual.PeerNativeActorId==null)||
                 rootVisual.Helper==null&&e.BindTime!=-1&&rootVisual.PeerNativeActorId!=null)||rootVisual.PeerAnchor&&rootVisual.Helper!=null&&e.BindTime!=Math.Max(0,1-e.Time)||
                 (rootVisual.InitialBindTime>0?e.BindTime!=Math.Max(0,rootVisual.InitialBindTime-e.Time):e.BindTime!=-1&&!(e.BindTime is 0 or 1&&!rootVisual.Screen&&(e.Owner.HelperId==null||rootVisual.PeerAnchor)))||e.BindHelperId!=(rootVisual.Screen||rootVisual.PeerAnchor?null:e.Owner.HelperId)||e.ScreenLeftTop!=null||
                 rootVisual.Helper is {} creator&&(e.CreatorDefinition!=rootVisual.ActionOwner||creator.BirthFrame>e.CreatedFrame||
                     creator.RetiredFrame<e.CreatedFrame)||
                 rootVisual.Screen&&(e.OffsetX!=0||e.OffsetY!=0||e.X!=FixedPoint.Zero||e.Y!=FixedPoint.Zero||rootVisual.BackAnchor&&e.Facing!=(rootVisual.ScreenRight?Facing.Left:Facing.Right))) ||
                (e.BindTarget==3)!=(e.ScreenLeftTop is not null) || e.ScreenLeftTop is {} screen &&
                (!screen.IsValid() || e.LoopStart!=0 || e.BindTime!=-1 || e.BindHelperId!=null ||
                 e.OffsetX!=0 || e.OffsetY!=0 || e.Facing!=Facing.Right || e.AnchorFacing!=Facing.Right || e.FacingFactor!=1 ||
                 e.X!=FixedPoint.Zero || e.Y!=FixedPoint.Zero) ||
                e.BindHelperId is <= 0 || e.Facing is not (Facing.Left or Facing.Right) || e.AnchorFacing is not (Facing.Left or Facing.Right) || e.FacingFactor is not (-1 or 1) ||
                e.OffsetX is < -1000000 or > 1000000 || e.OffsetY is < -1000000 or > 1000000 ||
                e.PauseMoveTime < -2 || e.SuperMoveTime < -2 ||
                e.Owner.HelperId.HasValue != (e.CreatorDefinition is not null))
                throw new ArgumentException("Invalid Explod instance or source provenance.");
            last = e.InstanceId;
        }
        if (removals.Any(r => r.InstanceId < 1 || r.InstanceId >= nextInstanceId || !Enum.IsDefined(r.Reason)) ||
            removals.Select(r => r.InstanceId).Distinct().Count() != removals.Count ||
            removals.Any(r => instances.Any(e => e.InstanceId == r.InstanceId)))
            throw new ArgumentException("Invalid Explod removal receipt.");
        NextInstanceId = nextInstanceId;
        Instances = Array.AsReadOnly(instances.ToArray());
        Removals = Array.AsReadOnly(removals.ToArray());
        ExternalFightFx=externalFightFx==null?null:Array.AsReadOnly(externalFightFx.ToArray());
    }

    public int? ObservedCount(SourceExplodOwner owner,int sourceId=-1) =>
        owner.HelperId==null&&sourceId<=0&&ExternalFightFx?.Any(e=>e.Seat==owner.Seat)==true?null:
        Instances.Count(e=>e.Owner==owner&&e.SourceId>=0&&(sourceId<0||e.SourceId==sourceId));
    public int Count(SourceExplodOwner owner,int sourceId=-1) =>
        ObservedCount(owner,sourceId)??throw new InvalidOperationException("Unresolved common fightfx lifetime in Explod count.");

    internal void ValidateFrame(int frame, IReadOnlyList<FighterState> fighters)
    {
        if(ExternalFightFx!=null)throw new ArgumentException("Unresolved common fightfx requires unified match admission.");
        foreach (var e in Instances) {
            if (e.RootVisual!=null)throw new ArgumentException("Ordered root Explod requires unified match admission.");
            if (e.CreatedFrame >= frame || e.Time > frame - e.CreatedFrame || fighters[e.Owner.Seat].Id != e.Owner.RootId)
                throw new ArgumentException("Explod checkpoint exceeds its creator or logical clock.");
            if(e.HeldProgress is {} clock &&
                (clock.LastAdvanceFrame>=frame || clock.LastAdvanceFrame<e.CreatedFrame-1 || clock.SkippedBeforeAdvance<0 ||
                 (e.Time==0 && (clock.LastAdvanceFrame!=e.CreatedFrame-1 || clock.SkippedBeforeAdvance!=0)) ||
                 (long)clock.LastAdvanceFrame-e.CreatedFrame+1-clock.SkippedBeforeAdvance!=e.Time))
                throw new ArgumentException("Held Explod age disagrees with its observed world clock.");
        }
    }

    internal SourceExplodsState Finish() => new(NextInstanceId, [],
        Instances.Select(e => new SourceExplodRemoval(e.InstanceId, SourceExplodExit.RoundEnd)).ToArray());
}
