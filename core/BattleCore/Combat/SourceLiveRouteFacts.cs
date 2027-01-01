using System.Collections.ObjectModel;
using System.Globalization;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

// A live source body, not a native trigger trace. Null marks unproved domains.
// Front and Back are signed local Clsn3 edges including active overrides.
public enum SourceRouteTeamMode { Single, Simul, Turns, Tag }
// Native ghv fields, separate from action collision counters and actual velocities.
public sealed record SourceNativeGetHitFacts(int? HitCount=null,int? HitShakeTime=null,int? AnimType=null,
    int? SlideTime=null,bool? Guarded=null,float? YAccel=null,float? XVelocity=null);
public sealed record SourceLiveRouteBody(string StateType,string MoveType,float? Front,float? Back,
    float? PositionY,float? VelocityY,float Scale,int PowerMax,int LifeMax,int Palette,bool OwnState,bool KeyControl)
{
    public bool Unbound {get;init;}
    // Only the paired host may attest a resolved, same-frame stationary
    // TargetBind projection. It is not an unbound actor or a position-write grant.
    internal bool ResolvedThrowBind {get;init;}
    public bool FlatGround {get;init;}
    public bool P2RootAuthority {get;init;}
    public float? CameraX {get;init;}
    public int? HitPauseLastControllerIndex {get;init;}
    public int? HitShakeOver {get;init;}
    public bool? HitOver {get;init;}
    public int? CanRecover {get;init;}
    public int? MoveReversed {get;init;}
    public int? RoundsExisted {get;init;}
    public int? RoundNo {get;init;}
    public SourceRouteTeamMode? TeamMode {get;init;}
    // Native TeamSide is teamside + 1 (0 = neutral), independent of seat.
    public int? TeamSide {get;init;}
    // Native alive() reads !SCF_ko, not Life > 0.
    public bool? Alive {get;init;}
    // Char.ghv.damage, not cumulative round damage or HitDef raw damage.
    public int? GetHitDamage {get;init;}
    public int? GetHitTime {get;init;}
    public SourceNativeGetHitFacts? GetHitVariables {get;init;}
    // Native camera ScreenPos[0], distinct from camera center.
    public float? ScreenLeft {get;init;}
    public bool? WinKo {get;init;}
    public bool? MatchOver {get;init;} // Native system matchOver, distinct from round state.
    public bool? Win {get;init;}
    public bool? Lose {get;init;}
    public bool? DrawGame {get;init;}
    // Native widthEdge modifiers are separate from Clsn3 player widths.
    public float? EdgeFront {get;init;}
    public float? EdgeBack {get;init;}
    public bool? LegacyEdgeBodyOffsets {get;init;}
    public float? GameWidth {get;init;}
    public float? GameHeight {get;init;}
    public float? RootDrawOffsetX {get;init;}
    public float? RootDrawOffsetY {get;init;}
}
// CurrentTime is native AIR curtime rather than state elapsed time.
public sealed record SourceLiveRouteAir(IReadOnlyList<int>? OwnActions,IReadOnlyList<int> Durations,int CurrentTime,int TotalTime)
{
    public int? CurrentElement {get;init;}
}
// Native root keeps the latest projectile contact, independent of whether the
// projectile still exists. A null history means unknown; a known all-null
// record means no previous contact, not an age of zero.
public enum SourceProjectileContactKind { Hit, Guarded, Cancelled }
public sealed record SourceLiveProjectileHistory(int? Id,int? Time,SourceProjectileContactKind? Kind);
public sealed record SourceLiveRootLabels
{
    public string Archive {get;}
    public string ActionOwner {get;}
    public string Name {get;}
    public string AuthorName {get;}
    internal SourceLiveRootLabels(string archive,string actionOwner,string name,string authorName)
    {
        if(!SourceRootIdentity.ValidText(name)||!SourceRootIdentity.ValidText(authorName))throw new ArgumentException("Unproved source labels.");
        (Archive,ActionOwner,Name,AuthorName)=(archive,actionOwner,name,authorName);
    }
}
public readonly record struct SourceLiveStageBounds(float XMin,float XMax)
{
    public bool Valid=>float.IsFinite(XMin)&&float.IsFinite(XMax)&&XMin<XMax;
}
public sealed record SourceLiveRouteActor(int Seat,string Archive,SourceActualNeutralFrame Root,
    SourceOwnedRound Round,SourceLiveRouteBody Body,SourceLiveRouteAir? Air,
    IReadOnlyList<SourceObjectInstance>? Helpers,IReadOnlyList<int>? ProjectileSourceIds)
{
    public SourceLiveRootLabels? Labels {get;init;}
    public int? NativeActorId {get;init;}
    public SourceLiveStageBounds? StageBounds {get;init;}
    // Complete root target list only when every native target entry and hit ID is known.
    public IReadOnlyList<int>? TargetHitIds {get;init;}
    public int? SingleTargetNativeId {get;init;}
    public IReadOnlyDictionary<int,uint>? FloatVariables {get;init;}
    public SourceExplodsState? Explods {get;init;}
    public SourceLiveProjectileHistory? ProjectileHistory {get;init;}
    public IReadOnlyList<int>? IntegerSlots {get;init;}
    public int BoundaryTick {get;init;}=-1;
    // Read root and round from the authoritative host, not its fixed-point projection.
    public static SourceLiveRouteActor FromHost(int seat,string archive,SourceActualNeutralHostState host,
        SourceLiveRouteBody body,SourceLiveRouteAir? air,IReadOnlyList<SourceObjectInstance>? helpers,
        IReadOnlyList<int>? projectileSourceIds,IReadOnlyList<int>? integerSlots,IReadOnlyDictionary<int,uint>? floatVariables=null,int? nativeActorId=null)
        =>new(seat,archive,host.Root,host.OwnedRound??throw new ArgumentException("Missing owned round."),body,air,helpers,projectileSourceIds)
          {BoundaryTick=host.Frame,IntegerSlots=integerSlots,FloatVariables=floatVariables,NativeActorId=nativeActorId};
}
public static class SourceLiveRouteFacts
{
    private static bool Hex(string s)=>s is {Length:64}&&s.All(Uri.IsHexDigit);
    private static void Need(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    private static bool Finite(float? f)=>!f.HasValue||float.IsFinite(f.Value);
    private static float F(uint bits)=>BitConverter.UInt32BitsToSingle(bits);
    private static void Validate(SourceLiveRouteActor a)
    {
        var r=a.Root;var d=a.Round;var b=a.Body;var air=a.Air;
        Need(a.BoundaryTick>=0&&a.Seat is 0 or 1&&Hex(a.Archive)&&Hex(r.Owner)&&r.State>=0&&r.PreviousState>=0&&r.Time>=0&&r.Animation>=0&&r.AirTime>=0&&r.Facing is -1 or 1&&
             r.Variables.Count==60&&r.ContactFreeze>=0&&SourceFloat32.Finite(r.PositionX)&&SourceFloat32.Finite(r.VelocityX)&&r.Power>=0&&
             b.StateType is "S" or "C" or "A" or "L"&&b.MoveType is "I" or "A" or "H"&&b.Scale>0&&float.IsFinite(b.Scale)&&Finite(b.Front)&&Finite(b.Back)&&b.Front is not <0&&b.Back is not >0&&
             Finite(b.PositionY)&&Finite(b.VelocityY)&&Finite(b.CameraX)&&b.PowerMax>=r.Power&&b.LifeMax>0&&d.Damage>=0&&b.Palette>0,"Invalid source live actor boundary.");
        Need(a.NativeActorId is null or >=0,"Invalid live actor ID.");
        Need(a.SingleTargetNativeId is null||a.SingleTargetNativeId>=0&&a.SingleTargetNativeId!=a.NativeActorId&&a.TargetHitIds?.Count==1,"Invalid single target authority.");
        Need(a.StageBounds is null||a.StageBounds.Value.Valid,"Invalid native stage bounds.");
        Need(Finite(b.ScreenLeft)&&Finite(b.GameWidth)&&Finite(b.GameHeight)&&b.GameWidth is not <=0&&b.GameHeight is not <=0&&Finite(b.RootDrawOffsetX)&&Finite(b.RootDrawOffsetY),"Invalid native draw boundary.");
        Need(Finite(b.EdgeFront)&&Finite(b.EdgeBack),"Nonfinite native Width edge modifier.");
        Need(b.GetHitVariables is null||Finite(b.GetHitVariables.YAccel)&&Finite(b.GetHitVariables.XVelocity),"Nonfinite native gethitvar.");
        Need(b.TeamSide is null or (>=0 and <=2),"Invalid native team side.");
        Need(b.RoundNo is null or >=0,"Invalid native round number.");
        Need(b.RoundsExisted is null or >=0&&(b.TeamMode is null||Enum.IsDefined(b.TeamMode.Value)),"Invalid live team/round history.");
        if(air!=null)Need((air.OwnActions is null||air.OwnActions.Distinct().Count()==air.OwnActions.Count&&air.OwnActions.All(x=>x>=0))&&air.Durations.Count>0&&air.Durations.All(t=>t>=-1)&&air.CurrentTime>=0&&air.TotalTime>=-1&&(air.CurrentElement is null||air.CurrentElement>0&&air.CurrentElement<=air.Durations.Count),"Invalid live AIR cursor.");
        if(a.Labels is {} labels)Need(labels.Archive==a.Archive&&labels.ActionOwner==r.Owner,"Wrong DEF label owner.");
        if(a.Helpers!=null)Need(a.Helpers.All(h=>h.OwnerSeat==a.Seat&&h.RootFighterId==a.Seat&&h.SourceId>=0)&&a.Helpers.Select(h=>h.InstanceId).Distinct().Count()==a.Helpers.Count&&a.Helpers.SequenceEqual(a.Helpers.OrderBy(h=>h.InstanceId)),"Invalid helper inventory.");
        if(a.ProjectileSourceIds!=null)Need(a.ProjectileSourceIds.All(i=>i>=0),"Invalid projectile source ID.");
        if(a.ProjectileHistory is {} history)Need(history is {Id:null,Time:null,Kind:null}||
             history.Id is >=0&&history.Time is >=0&&history.Kind is {} kind&&Enum.IsDefined(kind),"Invalid last projectile contact.");
        if(a.IntegerSlots!=null)Need(a.IntegerSlots.All(i=>i is >=0 and <60)&&a.IntegerSlots.Distinct().Count()==a.IntegerSlots.Count,"Invalid root integer cells.");
        if(a.FloatVariables!=null)Need(a.FloatVariables.All(p=>p.Key is >=0 and <40&&SourceFloat32.Finite(p.Value)),"Invalid root float cells.");
    }
    public static SourceRouteFacts Build(SourceCommandBank bank,SourceLiveRouteActor actor,SourceLiveRouteActor enemy,int roundState,bool globalPaused)
    {
        Validate(actor);Validate(enemy);
        SourceLiveRouteActor Freeze(SourceLiveRouteActor a)=>a with{Helpers=a.Helpers?.ToArray(),ProjectileSourceIds=a.ProjectileSourceIds?.ToArray(),TargetHitIds=a.TargetHitIds?.ToArray(),IntegerSlots=a.IntegerSlots?.ToArray(),FloatVariables=a.FloatVariables?.ToDictionary(p=>p.Key,p=>p.Value),Air=a.Air is {} air?air with{OwnActions=air.OwnActions?.ToArray(),Durations=air.Durations.ToArray()}:null};
        actor=Freeze(actor);enemy=Freeze(enemy);
        Need(actor.BoundaryTick==enemy.BoundaryTick&&actor.Seat!=enemy.Seat&&actor.Archive==bank.Archive&&roundState is >=0 and <=4&&(actor.NativeActorId is null||enemy.NativeActorId is null||actor.NativeActorId!=enemy.NativeActorId),"Mixed boundary or wrong command archive.");
        Need(actor.Body.RoundNo is null||enemy.Body.RoundNo is null||actor.Body.RoundNo==enemy.Body.RoundNo,"Mixed native round number.");
        Need(actor.Body.MatchOver is null||enemy.Body.MatchOver is null||actor.Body.MatchOver==enemy.Body.MatchOver,"Mixed native match outcome.");
        Need(actor.StageBounds is null||enemy.StageBounds is null||actor.StageBounds==enemy.StageBounds,"Mixed native stage boundaries.");
        var ints=new Dictionary<string,int>(StringComparer.Ordinal);var floats=new Dictionary<string,float>(StringComparer.Ordinal);var strings=new Dictionary<string,string>(StringComparer.Ordinal);
        void Add(SourceLiveRouteActor a,SourceLiveRouteActor target,string prefix)
        {
            var r=a.Root;var d=a.Round;var b=a.Body;
            void I(string key,int? x){if(x.HasValue)ints.Add(prefix+key,x.Value);}
            void X(string key,float? x){if(x.HasValue&&float.IsFinite(x.Value))floats.Add(prefix+key,x.Value);}
            void S(string key,string x)=>strings.Add(prefix+key,x);
            I("id",a.NativeActorId);I("teamside",b.TeamSide);I("alive",b.Alive is bool alive?alive?1:0:null);I("gethitvar(damage)",b.GetHitDamage);I("gethitvar(hittime)",b.GetHitTime);I("winko",b.WinKo is bool winKo?winKo?1:0:null);I("matchover",b.MatchOver is bool matchOver?matchOver?1:0:null);I("win",b.Win is bool win?win?1:0:null);I("lose",b.Lose is bool lose?lose?1:0:null);I("ctrl",d.Control?1:0);I("roundstate",roundState);I("roundsexisted",b.RoundsExisted);I("roundno",b.RoundNo);if(b.TeamMode is {} mode){S("teammode",mode.ToString().ToLowerInvariant());if(mode is SourceRouteTeamMode.Single or SourceRouteTeamMode.Turns)I("numpartner",0);}I("stateno",r.State);I("prevstateno",r.PreviousState);I("anim",r.Animation);I("time",r.Time);
            if(b.GetHitVariables is {} hit)
            {
                I("gethitvar(hitcount)",hit.HitCount);I("gethitvar(hitshaketime)",hit.HitShakeTime);
                I("gethitvar(animtype)",hit.AnimType);I("gethitvar(slidetime)",hit.SlideTime);
                I("gethitvar(guarded)",hit.Guarded is bool guarded?guarded?1:0:null);
                float ratio=b.Scale/actor.Body.Scale;
                X("gethitvar(yaccel)",hit.YAccel*ratio);X("gethitvar(xvel)",hit.XVelocity*ratio);
            }
            I("power",r.Power);I("powermax",b.PowerMax);I("life",Math.Max(0,b.LifeMax-d.Damage));I("lifemax",b.LifeMax);I("palno",b.Palette);
            I("facing",r.Facing);I("hitpausetime",r.ContactFreeze);I("hitshakeover",b.HitShakeOver);I("hitover",b.HitOver is bool over?over?1:0:null);I("canrecover",b.CanRecover);I("inguarddist",d.InGuardDistance?1:0);I("ishelper",0);I("numenemy",1);
            I("movecontact",d.MoveContact);I("movehit",d.Guarded?0:d.MoveContact);I("moveguarded",d.Guarded?d.MoveContact:0);I("movereversed",b.MoveReversed);
            foreach(int i in a.IntegerSlots??[])I($"var({i})",r.Variables[i]);
            if(a.FloatVariables!=null)foreach(var p in a.FloatVariables)X($"fvar({p.Key})",F(p.Value));
            if(a.Air is {} air){I("animtime",checked(air.CurrentTime-air.TotalTime));int t=air.CurrentTime;for(int i=1;i<=air.Durations.Count;i++){I($"animelemtime({i})",t);t=checked(t-Math.Max(0,air.Durations[i-1]));}}
            I("numhelper",a.Helpers?.Count);I("numproj",a.ProjectileSourceIds?.Count);I("numtarget",a.TargetHitIds?.Count);
            I("numexplod",a.Explods?.ObservedCount(new SourceExplodOwner(a.Seat,a.Seat)));
            if(a.Labels is {} labels){S("name",labels.Name);S("authorname",labels.AuthorName);}
            X("gamewidth",b.GameWidth);X("gameheight",b.GameHeight);S("statetype",b.StateType);S("movetype",b.MoveType);if(b.P2RootAuthority){if(target.Labels is {} p2labels)S("p2name",p2labels.Name);S("p2statetype",target.Body.StateType);S("p2movetype",target.Body.MoveType);I("p2stateno",target.Root.State);I("p2life",Math.Max(0,target.Body.LifeMax-target.Round.Damage));}
            if(actor.StageBounds is {} bounds&&enemy.StageBounds==bounds)
            {
                float x=F(r.PositionX),left=x-bounds.XMin/b.Scale,right=bounds.XMax/b.Scale-x;
                float ratio=b.Scale/actor.Body.Scale;
                float back=r.Facing<0?right:left,frontEdge=r.Facing>0?right:left;
                I("backedgedist",checked((int)(back*ratio)));
                I("frontedgedist",checked((int)(frontEdge*ratio)));
                float? offset=b.StateType is "S" or "C"||b.LegacyEdgeBodyOffsets==false?0f:
                    b.LegacyEdgeBodyOffsets==true?(b.StateType=="A"?.5f:1f)/b.Scale:null;
                if(offset is float adjust)
                {
                    if(b.EdgeBack is float backWidth)I("backedgebodydist",checked((int)((back-backWidth-adjust)*ratio)));
                    if(b.EdgeFront is float frontWidth)I("frontedgebodydist",checked((int)((frontEdge-frontWidth-adjust)*ratio)));
                }
            }
            if(prefix.Length!=0&&b.Scale!=actor.Body.Scale)return;
            X("vel x",F(r.VelocityX));X("vel y",b.VelocityY);if(b.FlatGround)X("pos y",b.PositionY);
            if(b.CameraX is float camera)X("pos x",F(r.PositionX)-camera/b.Scale);
            if(!b.P2RootAuthority||!(b.Unbound||b.ResolvedThrowBind)||!(target.Body.Unbound||target.Body.ResolvedThrowBind))return;
            float delta=(F(target.Root.PositionX)*target.Body.Scale-F(r.PositionX)*b.Scale)/b.Scale;if(MathF.Abs(delta)<0.0001f)delta=0;
            X("p2dist x",MathF.Truncate(delta*r.Facing));
            if(b.FlatGround&&target.Body.FlatGround&&b.PositionY is float y&&target.Body.PositionY is float ty){float dy=MathF.Truncate((ty*target.Body.Scale-y*b.Scale)/b.Scale);X("p2dist y",dy);X("p2bodydist y",dy);}
            if(b.Front is float front)
            {
                bool useFront=(delta*r.Facing>=0)==(r.Facing!=target.Root.Facing);
                float? edge=useFront?target.Body.Front:target.Body.Back;
                if(edge is float width){float cw=front*r.Facing;float tw=width*target.Root.Facing*(target.Body.Scale/b.Scale);X("p2bodydist x",MathF.Truncate((delta-cw+tw)*r.Facing));}
            }
        }
        Add(actor,enemy,"");Add(enemy,actor,"enemy(0),");Add(enemy,actor,"enemynear(0),");
        if(actor.SingleTargetNativeId is int targetId)
        {
            Need(enemy.NativeActorId==targetId,"Single target does not identify the actual peer.");
            Add(enemy,actor,"target(-1),");
            if(actor.TargetHitIds![0]>=0)Add(enemy,actor,$"target({actor.TargetHitIds[0]}),");
        }
        if(actor.Helpers!=null)
        {
            foreach(var h in actor.Helpers.GroupBy(x=>x.SourceId).Select(x=>x.First()).Concat(actor.Helpers.Take(1)).DistinctBy(x=>x.InstanceId))
                foreach(string prefix in new[]{ $"helper({h.SourceId}),", "helper(0)," }.Distinct())
                {
                    if(prefix=="helper(0),"&&h.InstanceId!=actor.Helpers[0].InstanceId)continue;
                    ints.TryAdd(prefix+"stateno",h.PendingTransfer?.State??h.StateNumber);ints.TryAdd(prefix+"time",h.StateTicks);ints.TryAdd(prefix+"ishelper",1);ints.TryAdd(prefix+"facing",h.Facing==Facing.Right?1:-1);
                    strings.TryAdd(prefix+"statetype",h.Execution.StateType);strings.TryAdd(prefix+"movetype",h.Execution.MoveType);
                    foreach(var p in h.Execution.Variables.Where(p=>p.Key.StartsWith("var(",StringComparison.Ordinal)))ints.TryAdd(prefix+p.Key,p.Value);
                }
        }
        int? Dynamic(string key)
        {
            SourceLiveRouteActor a=actor;
            foreach(var prefix in new[]{"enemy(0),","enemynear(0),"})if(key.StartsWith(prefix,StringComparison.Ordinal)){a=enemy;key=key[prefix.Length..];break;}
            int? Index(string name)=>key.StartsWith(name+"(",StringComparison.Ordinal)&&key.EndsWith(')')&&int.TryParse(key.AsSpan(name.Length+1,key.Length-name.Length-2),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int n)?n:null;
            if(Index("animelemno")==0&&a.Air?.CurrentElement is int elem)return elem;
            if(Index("numhelper") is int h&&a.Helpers!=null)return a.Helpers.Count(o=>h<=0||o.SourceId==h);
            if(Index("numtarget") is int t&&a.TargetHitIds is {} targetIds)return targetIds.Count(id=>t<0||id==t);
            if(Index("numprojid") is int p&&a.ProjectileSourceIds!=null)return a.ProjectileSourceIds.Count(id=>id==Math.Max(0,p));
            if(Index("selfanimexist") is int z&&a.Air?.OwnActions is {} own)return own.Contains(z)?1:0;
            if(Index("numexplod") is int e&&a.Explods!=null)return a.Explods.ObservedCount(new SourceExplodOwner(a.Seat,a.Seat),e);
            if(a.ProjectileHistory is {} history)
            {
                foreach(string timer in new[]{"projcontacttime","projhittime","projguardedtime"})
                    if(Index(timer) is int id)
                    {
                        if(history.Id is not int known||id>0&&known!=id)return -1;
                        bool matches=timer switch{"projcontacttime"=>history.Kind!=SourceProjectileContactKind.Cancelled,
                            "projhittime"=>history.Kind==SourceProjectileContactKind.Hit,
                            _=>history.Kind==SourceProjectileContactKind.Guarded};
                        return matches?history.Time:-1;
                    }
            }
            return null;
        }
        return new(new ReadOnlyDictionary<string,int>(ints),new ReadOnlyDictionary<string,float>(floats),new ReadOnlyDictionary<string,string>(strings),actor.Root.ContactFreeze>0,actor.Body.OwnState,actor.Body.KeyControl,globalPaused,actor.Body.HitPauseLastControllerIndex){ProvenSingleEnemyNames=actor.Body.P2RootAuthority&&enemy.Body.P2RootAuthority&&actor.Body.TeamMode==SourceRouteTeamMode.Single&&enemy.Body.TeamMode==SourceRouteTeamMode.Single,LiveInteger=Dynamic,KnownUndefinedLegacyAnimElem=index=>actor.Air is {} current&&(index<1||index>current.Durations.Count)};
    }
}
