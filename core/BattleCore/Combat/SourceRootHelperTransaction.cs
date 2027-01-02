using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

/// <summary>Candidate-only native normal-helper birth. Script ID is not the allocated character ID.
/// The actor starts in the buffered own state; its positive body runs at the helper's turn.</summary>
public sealed record SourceRootHelperBirth(int InstanceId,int NativeId,int SourceId,int Seat,int RootNativeId,
    int EntryState,int CreatedFrame,int Phase,int SourceLine,string Archive,string ActionOwner,string Name,
    float X,float Y,int Facing,bool OwnPalette,int PauseMoveTime,int SuperMoveTime,int LifeMax,int PowerMax)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool KeyControl {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? ParentNativeId {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? CreatorState {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? CreatorSite {get;init;}
    internal int ActualParentId=>ParentNativeId??RootNativeId;
    internal bool Valid=> (ParentNativeId is null || ParentNativeId>=0&&ParentNativeId<NativeId&&ParentNativeId!=RootNativeId)&&InstanceId>0&&NativeId>=0&&SourceId>=0&&Seat is 0 or 1&&RootNativeId>=0&&NativeId!=RootNativeId&&
        EntryState>=0&&CreatedFrame>=0&&(Phase is -3 or -2 or -1&&CreatorState==null&&CreatorSite==null||Phase==0&&ParentNativeId==null&&CreatorState is >=0&&CreatorSite is >=0)&&SourceLine>0&&
        Archive is {Length:64}&&Archive.All(Uri.IsHexDigit)&&ActionOwner is {Length:64}&&ActionOwner.All(Uri.IsHexDigit)&&
        Name is {Length:<=128}&&float.IsFinite(X)&&float.IsFinite(Y)&&Facing is -1 or 1&&PauseMoveTime>=0&&SuperMoveTime>=0&&LifeMax>0&&PowerMax>=0;
}
public sealed record SourceRootHelper(SourceRootHelperBirth Birth,SourceActionCursor Cursor)
{
    internal static bool BoundedHit(SourceRootHelperBirth birth,SourceActionCursor cursor) =>
        cursor.CurrentHit==null||birth.Phase==0&&cursor.ActiveHit is {} hit&&cursor.CurrentHit is {Fault:SourceHitDefFault.None}&&
        cursor.InheritedHit==null&&cursor.ActiveReversal==null&&cursor.Execution.MoveType is "A" or "I"&&
        hit.Values.TryGetValue("attr",out var attr)&&(attr.Text is "S,SP" or "C,SP" or "A,SP" or "A,HP"||
            attr.Text=="S,HP"&&hit.Values.TryGetValue("p2stateno",out var target)&&target.Text==null&&!target.LegacyUndefined&&
            target.AsInt>=0&&target.AsFloat==target.AsInt&&hit.Values.TryGetValue("p2getp1state",out var owner)&&
            owner.Text==null&&!owner.LegacyUndefined&&owner.AsInt==1&&!hit.Values.ContainsKey("p1stateno"));
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? PauseMoveTimeRemaining {get;init;}
    [JsonIgnore] public int PauseBudget=>PauseMoveTimeRemaining??Birth.PauseMoveTime;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? SuperMoveTimeRemaining {get;init;}
    [JsonIgnore] public int SuperBudget=>SuperMoveTimeRemaining??Birth.SuperMoveTime;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public SourceActionContact Contact {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? TargetNativeId {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? TargetHitId {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Unguardable {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceCommandBankCursor? Commands {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceCandidateHitBySlot>? HitBy {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public SourceCandidateHelperPresentation Presentation {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SourceCandidateHelperOverride? HitOverride {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? PendingOverrideInstance {get;init;}
}

/// <summary>The native ID allocator and live, completed helper cursors are explicit checkpoint state.
/// Only this candidate owns the two roots and their idle, keyctrl=0/1 helpers.</summary>
public sealed class SourceRootHelpersState
{
    public int NextInstanceId {get;}
    public int NextNativeId {get;}
    public int MaxPerSeat {get;}
    public IReadOnlyList<SourceRootHelper> Instances {get;}
    [JsonConstructor]
    public SourceRootHelpersState(int nextInstanceId,int nextNativeId,int maxPerSeat,IReadOnlyList<SourceRootHelper> instances)
    {
        ArgumentNullException.ThrowIfNull(instances);
        if(instances.Any(x=>x is null||x.Birth is null||x.Cursor is null||x.Cursor.Execution is null))
            throw new ArgumentException("Incomplete root helper checkpoint.");
        if(nextInstanceId<1||nextNativeId<0||maxPerSeat is <1 or >128||instances.Count>2*maxPerSeat||
           instances.GroupBy(x=>x.Birth.Seat).Any(g=>g.Count()>maxPerSeat)||
           instances.Any(x=>!x.Birth.Valid||x.Birth.InstanceId>=nextInstanceId||x.Birth.NativeId>=nextNativeId||
              x.Cursor.Identity!=x.Birth.ActionOwner||x.Cursor.Frame<=x.Birth.CreatedFrame||x.Cursor.Execution.MoveType is not ("I" or "A")||!SourceRootHelper.BoundedHit(x.Birth,x.Cursor)||x.Cursor.Control||x.Cursor.PowerMax!=x.Birth.PowerMax||
              x.Birth.KeyControl!=(x.Commands!=null)||x.Commands is {} clock&&clock.Frame!=x.Cursor.Frame-x.Birth.CreatedFrame-1||
              x.Contact.Hit<0||x.Contact.Guarded<0||x.Contact.Reversed!=0||x.Contact.Hit>x.Cursor.Frame-x.Birth.CreatedFrame||x.Contact.Guarded>x.Cursor.Frame-x.Birth.CreatedFrame||x.Contact.Hit>0&&x.Contact.Guarded>0||
              x.PauseBudget<0||x.PauseBudget>x.Birth.PauseMoveTime||x.SuperBudget<0||x.SuperBudget>x.Birth.SuperMoveTime||
              (x.TargetNativeId==null)!=(x.TargetHitId==null)||x.TargetNativeId is <0||
              x.PendingOverrideInstance is {} instance&&(instance<=0||x.HitOverride is not {ProjectileOnly:true}||x.Cursor.State!=x.Birth.EntryState||x.Cursor.Execution.MoveType!="I"||x.Birth.KeyControl)||x.HitOverride is {Valid:false}||!SourceCandidateHitBySlot.ValidSlots(x.HitBy)||!SourceCandidateHelperPresentationRules.Valid(x.Presentation))||
           instances.Any(x=>x.Birth.ParentNativeId is int p&&instances.Any(y=>y.Birth.NativeId==p&&y.Birth.Seat!=x.Birth.Seat))||
           instances.Select(x=>x.Birth.NativeId).Distinct().Count()!=instances.Count||
           !instances.Select(x=>x.Birth.InstanceId).SequenceEqual(instances.Select(x=>x.Birth.InstanceId).Distinct().Order()))
            throw new ArgumentException("Invalid native root helper checkpoint.");
        NextInstanceId=nextInstanceId;NextNativeId=nextNativeId;MaxPerSeat=maxPerSeat;
        Instances=Array.AsReadOnly(instances.ToArray());
    }
}
public sealed record SourceRootHelperStep(SourceRootHelperBirth Birth,SourceActionStep Action)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public SourceCandidateHelperPresentation Presentation {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? OverrideProjectileFrom {get;init;}
}
internal sealed class SourceRootHelperTransaction
{
    private sealed record Pending(SourceRootHelperBirth Birth,SourceActionCursor? Cursor,SourceCommandBankCursor? Commands,
        IReadOnlyList<SourceCandidateHitBySlot>? HitBy=null,SourceCandidateHelperPresentation Presentation=default,SourceActionContact Contact=default,int? TargetNativeId=null,int? TargetHitId=null,bool Unguardable=false,int? PauseRemaining=null,SourceCandidateHelperOverride? HitOverride=null,int? PendingOverrideInstance=null,int? SuperRemaining=null);
    private readonly List<Pending> _live;
    private readonly SourceLiveRouteActor[] _actors;
    private readonly SourceUnifiedRootProgram[] _programs;
    private readonly int _capacity;
    private readonly bool _reactionBoundary;
    private readonly bool _admitGroundReaction;
    private readonly int[] _retiredSlots=new int[2];
    // Native DestroySelf marks the character; ID-map removal happens in CharList.update after scans.
    // Preserve only same-frame read authority, never inventory, allocation or parent writes.
    private readonly Dictionary<int,Pending> _retiredParentReads=new();
    // These caches live for exactly one ordered transaction. Replacing a
    // cursor or pending helper after a write creates a new reference and therefore
    // a new snapshot, so parent/peer reads cannot see stale registers.
    private readonly Dictionary<SourceActionCursor,Dictionary<int,int>> _integerSnapshots=new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Pending,SourceActionSubject> _helperSnapshots=new(ReferenceEqualityComparer.Instance);
    private int _next,_native;
    private readonly HashSet<int> _processed=new();
    private readonly List<SourceRootHelperStep> _steps=new();
    private readonly Dictionary<int,(SourceActionEffect Effect,int Facing)> _deferredRootBindings=new();
    private IReadOnlyCollection<string>[]? _rootCommands;
    internal void BindRootCommands(IReadOnlyCollection<string> l,IReadOnlyCollection<string> r)=>_rootCommands=[l,r];
    internal SourceRootHelperTransaction(SourceRootHelpersState before,SourceLiveRouteActor l,SourceLiveRouteActor r,
        SourceUnifiedRootProgram left,SourceUnifiedRootProgram right,SourceCommandSample li,SourceCommandSample ri,bool admitGroundReaction=false)
    {
        _actors=[l,r];_programs=[left,right];_admitGroundReaction=admitGroundReaction;_capacity=before.MaxPerSeat;_next=before.NextInstanceId;_native=before.NextNativeId;
        var inputs=new[]{li,ri};
        _live=before.Instances.Select(h=>
        {
            var opponent=_actors[1-h.Birth.Seat];
            // Native actionPrepare drops ordinary targets that have left hit states;
            // MoveContact remains an independent clock and is not cleared by this.
            if(h.TargetNativeId is int id&&id!=opponent.NativeActorId)
                throw new InvalidOperationException("Unbound helper target native ID.");
            bool keep=opponent.Body.MoveType=="H";
            return new Pending(h.Birth,h.Cursor,h.Commands,h.HitBy,h.Presentation,h.Contact,
                keep?h.TargetNativeId:null,keep?h.TargetHitId:null,h.Unguardable,h.PauseMoveTimeRemaining,h.HitOverride,h.PendingOverrideInstance,h.SuperMoveTimeRemaining);
        }).ToList();
        _reactionBoundary=l.Root.ContactFreeze!=0||r.Root.ContactFreeze!=0||l.Body.MoveType=="H"||r.Body.MoveType=="H";
        if(l.NativeActorId is not int lid||r.NativeActorId is not int rid||lid>=rid||_native<0||
           l.Body.Scale!=1||r.Body.Scale!=1||_reactionBoundary&&!admitGroundReaction||
           l.Helpers is not {Count:0}||r.Helpers is not {Count:0}||
           l.Body.MoveType is not ("I" or "A" or "H")||r.Body.MoveType is not ("I" or "A" or "H"))
            throw new InvalidOperationException("Unproved idle helper seat order or native boundary.");
        foreach(var h in before.Instances)
        {
            var b=h.Birth;var actor=_actors[b.Seat];var bank=_programs[b.Seat].Actions;
            if(actor.Root.ContactFreeze!=0&&!admitGroundReaction||b.RootNativeId!=actor.NativeActorId||b.NativeId==lid||b.NativeId==rid||
               b.Archive!=bank.Archive||b.ActionOwner!=bank.Identity||b.Phase==0&&!bank.OwnsPositiveHelperBirth(b)||h.Cursor.Frame!=actor.BoundaryTick||
               h.Cursor.Execution.MoveType is not ("I" or "A")||!SourceRootHelper.BoundedHit(b,h.Cursor)||h.Cursor.ActiveHit is {} hit&&!bank.OwnsHelperHit(hit)||h.Cursor.Control||h.Cursor.PowerMax!=b.PowerMax)
                throw new InvalidOperationException("Unproved saved native helper owner, clock, or attack-priority scheduling.");
            if(h.HitOverride is {} savedOverride&&!bank.OwnsHelperOverride(savedOverride.Source))
                throw new InvalidOperationException("Unbound saved helper HitOverride.");
            bank.ValidateCursor(h.Cursor);
            if(h.Commands is {} clock)
            {
                var input=inputs[b.Seat];
                if(input.PauseEndBuffer||(!admitGroundReaction&&(input.HitPauseBuffer||input.ExtraTime!=0)))
                    throw new InvalidOperationException("Unproved helper command pause/buffer input.");
                // keyctrl helpers own their command lists (native Char.update); root hitpause
                // buffering is not the helper's own hitpause. No helper contact is admitted here.
                input=input with{HitPauseBuffer=false,PauseEndBuffer=false,ExtraTime=0};
                var commands=_programs[b.Seat].Commands;
                _=commands.ActiveNames(clock);
                int index=_live.FindIndex(x=>x.Birth.InstanceId==b.InstanceId);
                _live[index]=_live[index] with{Commands=commands.Step(clock,input with{Facing=h.Cursor.Facing})};
            }
        }
    }
    internal int Count(int seat,int id=-1)=>_live.Count(h=>h.Birth.Seat==seat&&(id<=0||h.Birth.SourceId==id));
    // DestroySelf excludes the actor from NumHelper immediately, but the native
    // helperIndex is not reusable until CharList.update prunes it.
    internal bool HasCapacity(int seat)=>Count(seat)+_retiredSlots[seat]<_capacity;
    private Dictionary<int,int> Ints(SourceActionCursor c)
    {
        if(_integerSnapshots.TryGetValue(c,out var known))return known;
        var vars=new Dictionary<int,int>(60);
        foreach(var v in c.Execution.Variables)if(v.Key.StartsWith("var(",StringComparison.Ordinal))
            vars.Add(int.Parse(v.Key.AsSpan(4,v.Key.Length-5),System.Globalization.CultureInfo.InvariantCulture),v.Value);
        _integerSnapshots.Add(c,vars);return vars;
    }
    private static Dictionary<int,int> ZeroInts()=>Enumerable.Range(0,60).ToDictionary(i=>i,_=>0);
    private static Dictionary<int,float> ZeroFloats()=>Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f);
    private SourceActionSubject Subject(Pending p)
    {
        if(_helperSnapshots.TryGetValue(p,out var known))return known;
        var subject=CreateSubject(p);_helperSnapshots.Add(p,subject);return subject;
    }
    private SourceActionSubject CreateSubject(Pending p)
    {
        var b=p.Birth;
        // The deferred native header has not yet run. Only known newborn fields are exposed.
        if(p.Cursor is not {} c)return new(b.SourceId,State:b.EntryState,Time:0,
            Animation:b.KeyControl?0:null,MoveType:b.KeyControl?"I":null,StateType:b.KeyControl?"S":null,
            Control:b.KeyControl?true:null,Facing:b.Facing,Life:b.LifeMax,Variables:ZeroInts(),Floats:ZeroFloats()){NativeId=b.NativeId};
        return new(b.SourceId,p.PendingOverrideInstance!=null?p.HitOverride!.Source.Values["stateno"].AsInt:c.State,p.PendingOverrideInstance!=null?0:c.Time,c.Animation,c.Execution.MoveType,c.Execution.StateType,c.Control,c.Facing,
            Life:b.LifeMax,Variables:Ints(c),Floats:c.Floats){NativeId=b.NativeId,HitOver=true,VelocityX=c.VelocityX,VelocityY=c.VelocityY};
    }
    internal IReadOnlyList<SourceActionSubject> Subjects(int seat)=>_live.Where(p=>p.Birth.Seat==seat).Select(Subject).ToArray();
    internal void Create(int seat,int phase,int line,string name,IReadOnlyDictionary<string,SourceActionValue> v,string postype="p1",int? creatorInstance=null,(float X,float Y)? rootPosition=null,int? rootFacing=null,int? sourceState=null,int? sourceSite=null)
    {
        if(_reactionBoundary&&!_admitGroundReaction)throw new InvalidOperationException("Unlinked helper creation during ground reaction.");
        var actor=_actors[seat];var bank=_programs[seat].Actions;
        var creator=creatorInstance is int instance?_live.Single(p=>p.Birth.InstanceId==instance&&p.Birth.Seat==seat):null;
        if(!HasCapacity(seat))throw new InvalidOperationException("Helper capacity changed during allocation.");
        int I(string k)=>v[k].AsInt;
        float F(string k)=>v[k].AsFloat;
        int id=I("id"),state=I("stateno"),face=I("facing"),pause=I("pausemovetime"),super=I("supermovetime");
        if(v.ContainsKey("size.xscale")||v.ContainsKey("size.yscale"))
        {
            if(phase!=0||creator!=null||F("size.xscale")!=1||F("size.yscale")!=1||bank.Profile.ScaleX!=1||bank.Profile.ScaleY!=1)
                throw new InvalidOperationException("Unproved unit native Helper scale override.");
        }
        if(id<0||state<0||face is not (-1 or 1)||pause<0||super<0||
           actor.Body.PositionY is not float py||_next==int.MaxValue)
            throw new InvalidOperationException("Unproved normal-helper operands.");
        if(!bank.States.Contains(state))throw new InvalidOperationException("Unavailable helper body "+state+": "+
            bank.Rejected.FirstOrDefault(r=>r.State==state)?.Reason);
        while(_native==_actors[0].NativeActorId||_native==_actors[1].NativeActorId||_live.Any(x=>x.Birth.NativeId==_native))
        {if(_native==int.MaxValue)throw new InvalidOperationException("Native helper ID exhausted.");_native++;}
        if(_native==int.MaxValue)throw new InvalidOperationException("Native helper ID exhausted.");
        float x,y;int nativeFacing;
        if(postype=="p1")
        {
            int sourceFacing=creator?.Cursor?.Facing??creator?.Birth.Facing??rootFacing??actor.Root.Facing;
            x=(creator?.Cursor?.X??creator?.Birth.X??rootPosition?.X??BitConverter.UInt32BitsToSingle(actor.Root.PositionX))+F("x")*sourceFacing;
            y=(creator?.Cursor?.Y??creator?.Birth.Y??rootPosition?.Y??py)+F("y");nativeFacing=face*sourceFacing;
        }
        else if(postype is "left" or "right"&&actor.Body.ScreenLeft is float edge&&actor.Body.GameWidth is float width)
        {
            x=edge+(postype=="right"?width:0)+F("x");y=F("y");nativeFacing=face;
        }
        else throw new InvalidOperationException("Unproved native helper screen projection.");
        var birth=new SourceRootHelperBirth(_next++,_native++,id,seat,actor.NativeActorId!.Value,state,actor.BoundaryTick,
            phase,line,bank.Archive,bank.Identity,name,x,y,nativeFacing,F("ownpal")!=0,pause,super,actor.Body.LifeMax,actor.Body.PowerMax){KeyControl=v.TryGetValue("keyctrl",out var key)&&key.AsInt==1,ParentNativeId=creator?.Birth.NativeId,CreatorState=sourceState,CreatorSite=sourceSite};
        if(!birth.Valid||phase==0&&!bank.OwnsPositiveHelperBirth(birth))throw new InvalidOperationException("Unproved native helper birth.");
        _live.Add(new(birth,null,birth.KeyControl?_programs[seat].Commands.Begin():null));
    }
    private SourceActionSubject RootSubject(SourceUnifiedRootCursor c,SourceLiveRouteActor actor,SourceCommandBank commands,float cameraX,int? roundState,IReadOnlyCollection<string>? currentCommands=null)
    {
        var a=c.Action;
        return new(c.NativeActorId!.Value,a.State,a.Time,a.Animation,a.Execution.MoveType,a.Execution.StateType,
            a.Control,a.Facing,Math.Max(0,actor.Body.LifeMax-actor.Round.Damage),Ints(a),a.Floats)
            {NativeId=c.NativeActorId,Power=a.Power,HitOver=actor.Body.HitOver,Win=actor.Body.Win,Lose=actor.Body.Lose,TeamSide=actor.Body.TeamSide,TeamMode=actor.Body.TeamMode,DrawGame=roundState is >=0 and <3?false:actor.Body.DrawGame,Palette=actor.Body.Palette,Alive=actor.Body.Alive,LifeMax=actor.Body.LifeMax,PositionX=a.X-cameraX,PositionY=a.Y,VelocityX=a.VelocityX,VelocityY=a.VelocityY,Commands=currentCommands??(actor.Body.KeyControl?commands.ActiveNames(c.Commands):[])};
    }
    private static SourceActionCursor Write(SourceActionCursor a,string slot,SourceActionValue value,bool add)
    {
        var e=a.Execution;
        if(slot.StartsWith("fvar(",StringComparison.Ordinal))
        {
            int n=int.Parse(slot.AsSpan(5,slot.Length-6),System.Globalization.CultureInfo.InvariantCulture);
            var floats=new Dictionary<int,float>(a.Floats);
            float x=value.AsFloat;
            if(add)x+=floats.TryGetValue(n,out float old)?old:throw new InvalidOperationException("Missing parent float.");
            if(!float.IsFinite(x))throw new InvalidOperationException("Nonfinite parent float.");
            floats[n]=x;return a with{Floats=new ReadOnlyDictionary<int,float>(floats)};
        }
        var vars=new Dictionary<string,int>(e.Variables,StringComparer.Ordinal);
        if(add&&!vars.ContainsKey(slot))throw new InvalidOperationException("Missing parent integer.");
        SourceControllerProgram.WriteVariable(vars,slot,value.AsInt,add);
        var after=new SourceActionState(e.MoveId,e.StartedFrame,vars,e.FiredTicks,e.ActiveHitDef,e.MoveType,e.StateType,e.ContactEpoch,e.MotionFiredTicks)
          {RangeTeamAge=e.RangeTeamAge,RepeatCounters=e.RepeatCounters,TerminalRequested=e.TerminalRequested,EvaluatedHitDef=e.EvaluatedHitDef};
        return a with{Execution=after};
    }
    private SourceRouteFacts HelperRoute(Pending helper,SourceUnifiedRootCursor root,SourceActionCursor peer,
        SourceLiveRouteActor actor,SourceActionFacts host,SourceActionBank bank,
        SourceRootExplodTransaction effects,SourceActionSubject rootSubject,SourceActionSubject parent,SourceActionSubject? enemy)
    {
        var b=helper.Birth;var c=helper.Cursor;
        var ints=new Dictionary<string,int>(StringComparer.Ordinal);
        var floats=new Dictionary<string,float>(StringComparer.Ordinal);
        var strings=new Dictionary<string,string>(StringComparer.Ordinal);
        void I(string key,int? value){if(value is int v)ints[key]=v;}
        void F(string key,float? value){if(value is float v)floats[key]=v;}
        I("id",b.NativeId);I("ishelper",1);I("ctrl",c is null||c.Control?1:0);
        I("stateno",c?.State??b.EntryState);I("prevstateno",c?.PreviousState??0);
        I("anim",c?.Animation??0);I("time",c?.Time??0);I("facing",c?.Facing??b.Facing);
        I("roundstate",host.RoundState);I("gametime",host.GameTime);I("pausetime",host.ScriptedPauseTime);I("roundno",actor.Body.RoundNo);
        I("roundsexisted",actor.Body.RoundsExisted);I("teamside",actor.Body.TeamSide);
        I("life",b.LifeMax);I("lifemax",b.LifeMax);I("power",root.Action.Power);I("powermax",b.PowerMax);
        I("palno",actor.Body.Palette);I("alive",1);I("numenemy",enemy!=null?1:null);I("numpartner",0);
        // No committed contacts, targets or projectiles in this bounded idle host.
        foreach(string key in new[]{"hitpausetime","movecontact","movehit","moveguarded","movereversed","numproj","numtarget"})I(key,0);
        I("hitover",1);I("gethitvar(hittime)",-1);I("gethitvar(damage)",0);I("win",actor.Body.Win is bool win?win?1:0:null);
        I("lose",actor.Body.Lose is bool lose?lose?1:0:null);I("matchover",actor.Body.MatchOver is bool matchOver?matchOver?1:0:null);I("winko",actor.Body.WinKo is bool ko?ko?1:0:null);
        bank.BindRouteConstants(ints,floats);
        strings["statetype"]=c?.Execution.StateType??"S";strings["movetype"]=c?.Execution.MoveType??"I";
        strings["teammode"]="single";
        I("p2stateno",peer.State);strings["p2statetype"]=peer.Execution.StateType;strings["p2movetype"]=peer.Execution.MoveType;
        float x=c?.X??b.X,y=c?.Y??b.Y;int facing=c?.Facing??b.Facing;
        F("pos x",x-host.CameraX);F("pos y",y);F("vel x",c?.VelocityX??0);F("vel y",c?.VelocityY??0);
        F("p2dist x",(peer.X-x)*facing);F("p2dist y",peer.Y-y);
        if(enemy!=null&&actor.Body.Scale==1&&c?.Execution.StateType is null or "S" or "C" or "A"&&peer.Execution.StateType is "S" or "C" or "A" or "L")
        {
            var selfBox=bank.PlayerBox(c?.Execution.StateType??"S",c?.Width??default);
            var peerBox=_programs[1-b.Seat].Actions.PlayerBox(peer.Execution.StateType,peer.Width);
            float d=peer.X-x;if(Math.Abs(d)<.0001f)d=0;
            float other=(d*facing>=0)==(peer.Facing!=facing)?peerBox.Right:peerBox.Left;
            float body=(d-selfBox.Right*facing+other*peer.Facing)*facing;
            F("p2bodydist x",bank.TruncatesDistance?MathF.Truncate(body):body);
            F("p2bodydist y",bank.TruncatesDistance?MathF.Truncate(peer.Y-y):peer.Y-y);
        }
        _programs[1-b.Seat].Actions.BindRouteConstants(ints,floats,"enemy(0),");
        _programs[1-b.Seat].Actions.BindRouteConstants(ints,floats,"enemynear(0),");
        bank.BindRouteConstants(ints,floats,"root(0),");bank.BindRouteConstants(ints,floats,"parent(0),");
        F("gamewidth",actor.Body.GameWidth);F("gameheight",actor.Body.GameHeight);
        foreach(var xvar in c is null?ZeroInts():Ints(c))I($"var({xvar.Key})",xvar.Value);
        foreach(var xvar in c is null?ZeroFloats():c.Floats)F($"fvar({xvar.Key})",xvar.Value);
        int anim=c?.Animation??0,airTime=c?.AirTime??0;int? elementCount=null;
        if(c!=null||bank.HasKnownAction(anim))
        {
            var air=bank.ReadAir(anim,airTime,c?.AirElement);
            elementCount=air.Durations.Count;
            I("animtime",checked(airTime-air.TotalTime));
            int t=airTime;
            for(int i=0;i<air.Durations.Count;i++){I($"animelemtime({i+1})",t);t=checked(t-Math.Max(0,air.Durations[i]));}
        }
        void BindSubject(string prefix,SourceActionSubject subject)
        {
            I(prefix+"id",subject.NativeId);I(prefix+"stateno",subject.State);I(prefix+"time",subject.Time);
            I(prefix+"ctrl",subject.Control is bool control?control?1:0:null);I(prefix+"anim",subject.Animation);
            I(prefix+"facing",subject.Facing);I(prefix+"life",subject.Life);I(prefix+"power",subject.Power);I(prefix+"palno",subject.Palette);
            F(prefix+"pos x",subject.PositionX);F(prefix+"pos y",subject.PositionY);
            if(subject.Variables!=null)foreach(var v in subject.Variables)I(prefix+$"var({v.Key})",v.Value);
            if(subject.Floats!=null)foreach(var v in subject.Floats)F(prefix+$"fvar({v.Key})",v.Value);
            if(subject.StateType!=null)strings[prefix+"statetype"]=subject.StateType;
            if(subject.MoveType!=null)strings[prefix+"movetype"]=subject.MoveType;
            I(prefix+"alive",subject.Alive is bool alive?alive?1:0:null);I(prefix+"lifemax",subject.LifeMax);
        }
        BindSubject("root(0),",rootSubject);BindSubject("parent(0),",parent);
        if(enemy!=null){BindSubject("enemy(0),",enemy);BindSubject("enemynear(0),",enemy);}
        int? Inventory(string key)
        {
            int? CountKey(string name,Func<int,int> count)
            {
                if(key==name)return count(-1);
                if(key.StartsWith(name+"(",StringComparison.Ordinal)&&key.EndsWith(')')&&int.TryParse(key.AsSpan(name.Length+1,key.Length-name.Length-2),out int id))return count(id);
                return null;
            }
            return CountKey("numhelper",id=>Count(b.Seat,id))??CountKey("numexplod",effects.Count);
        }
        var subjectCommands=new Dictionary<string,IReadOnlyCollection<string>>{{"root",rootSubject.Commands!},{"parent",parent.Commands!}};
        if(enemy?.Commands is {} commands&&_programs[b.Seat].Commands.Identity==_programs[1-b.Seat].Commands.Identity)
        {subjectCommands["enemy(0)"]=commands;subjectCommands["enemynear(0)"]=commands;}
        return new(ints,floats,strings,false,true,true,false){LiveInteger=Inventory,KnownUndefinedLegacyAnimElem=index=>elementCount is int count&&(index<1||index>count),HelperScriptId=b.SourceId,
            HelperTransaction=this,HelperSeat=b.Seat,HelperCreatorInstance=b.InstanceId,
            SubjectCommands=subjectCommands};
    }
    internal (SourceUnifiedRootCursor Left,SourceUnifiedRootCursor Right,SourceRootHelpersState? State,SourceRandomState? Random,IReadOnlyList<SourceRootHelperStep> Steps,SourceExplodsState Explods)
        Advance(SourceUnifiedRootCursor l,SourceUnifiedRootCursor r,SourceActionFacts lf,SourceActionFacts rf,SourceRandomState? rng,SourceExplodsState staged,bool currentRemovals,int? beforeRootSeat=null,bool scriptedPause=false,SourceActionPose?[]? rootPoses=null,bool superPause=false,int? superOwnerSeat=null,int? frozenAttackHelper=null)
    {
        var roots=new[]{l,r};var rootFacts=new[]{lf,rf};
        var frame=new SourceExplodFrame(staged,preserveRemovals:currentRemovals);
        // Existing actors are ordered from the boundary move type; newborns
        // append and never jump ahead of pre-existing actors in their birth frame.
        bool Eligible(Pending p)
        {
            if(_processed.Contains(p.Birth.InstanceId))return false;
            if(beforeRootSeat is not int seat)return true;
            return p.Cursor?.Execution.MoveType=="A"&&p.Birth.CreatedFrame<_actors[seat].BoundaryTick&&
                (_actors[seat].Body.MoveType!="A"||p.Birth.NativeId<_actors[seat].NativeActorId);
        }
        while(_live.Any(Eligible))
        {
            var h=_live.Where(Eligible).OrderBy(p=>p.Cursor==null?1:0)
                .ThenByDescending(p=>p.Cursor?.Execution.MoveType=="A").ThenBy(p=>p.Birth.NativeId).First();
            _processed.Add(h.Birth.InstanceId);
            var b=h.Birth;int seat=b.Seat;var bank=_programs[seat].Actions;var actor=_actors[seat];var host=rootFacts[seat];
            int? pauseRemaining=h.PauseRemaining;int? superRemaining=h.SuperRemaining;
            int? overrideState=h.PendingOverrideInstance!=null?h.HitOverride!.Source.Values["stateno"].AsInt:null;
            if(overrideState!=null&&(scriptedPause||superPause||beforeRootSeat!=null||host.GlobalPaused||host.HitPause!=0||b.KeyControl||b.ParentNativeId!=null))throw new InvalidOperationException("Unlinked buffered helper HitOverride phase.");
            if(scriptedPause)
            {
                if(beforeRootSeat!=null)throw new InvalidOperationException("Unlinked early native helper scan during scripted Pause.");
                // A key-controlled newborn from a moving existing helper's authored -1
                // controller is appended to the native run order and prepared immediately.
                // Zero-budget or recursively born actors need a separate scheduler proof.
                if(h.Cursor==null&&(b.Phase!=-1||b.ParentNativeId is not int parentId||!b.KeyControl||b.PauseMoveTime<=0||
                    b.CreatedFrame!=actor.BoundaryTick||!_live.Any(p=>p.Birth.NativeId==parentId&&p.Birth.Seat==seat&&
                        p.Birth.CreatedFrame<b.CreatedFrame&&p.Birth.KeyControl&&_processed.Contains(p.Birth.InstanceId))))
                    throw new InvalidOperationException("Unlinked native helper birth during scripted Pause.");
                if(h.Cursor==null&&h.Commands is null)throw new InvalidOperationException("Missing newborn helper command clock.");
                int budget=pauseRemaining??b.PauseMoveTime;
                if(budget<=0)
                {
                    var saved=h.Cursor??throw new InvalidOperationException("Unlinked frozen newborn during scripted Pause.");
                    var frozen=saved with{Frame=checked(saved.Frame+1)};
                    bank.ValidateCursor(frozen);
                    int slot=_live.FindIndex(p=>p.Birth.InstanceId==b.InstanceId);
                    _live[slot]=h with{Cursor=frozen};
                    continue;
                }
                pauseRemaining=budget-1;
            }
            if(superPause)
            {
                int budget=superRemaining??b.SuperMoveTime;
                bool newborn=h.Cursor==null&&superOwnerSeat==seat&&b.CreatedFrame==actor.BoundaryTick&&b.Phase==-1&&
                    b.KeyControl&&h.Commands!=null&&budget>0&&
                    (b.ParentNativeId==null||_live.Any(p=>p.Birth.NativeId==b.ParentNativeId&&p.Birth.Seat==seat&&
                        p.Birth.CreatedFrame<b.CreatedFrame&&p.Birth.KeyControl&&_processed.Contains(p.Birth.InstanceId)&&
                        (p.SuperRemaining??p.Birth.SuperMoveTime)>0));
                bool consumedFrozen=frozenAttackHelper==b.InstanceId&&budget==0&&h.Cursor is {Execution.MoveType:"A",ActiveHit:not null}&&
                    h.Contact.Hit>0&&h.TargetNativeId!=null;
                if(scriptedPause||beforeRootSeat!=null||superOwnerSeat is not (0 or 1)||!newborn&&!consumedFrozen&&(h.Cursor==null||h.Cursor.Execution.MoveType!="I"||h.Cursor.ActiveHit!=null))
                    throw new InvalidOperationException($"Unlinked super-moving helper entry or attack domain: {b.Seat}/{b.SourceId} phase={b.Phase} sourceLine={b.SourceLine} state={h.Cursor?.State} move={h.Cursor?.Execution.MoveType} hit={h.Cursor?.ActiveHit!=null} owner={superOwnerSeat} born={b.CreatedFrame}/{actor.BoundaryTick} parent={b.ParentNativeId} key={b.KeyControl} command={h.Commands!=null} budget={budget}");

                if(budget<=0)
                {
                    var saved=h.Cursor??throw new InvalidOperationException("Unproved frozen newborn helper during SuperPause.");
                    var frozen=saved with{Frame=checked(saved.Frame+1)};
                    bank.ValidateCursor(frozen);
                    int slot=_live.FindIndex(p=>p.Birth.InstanceId==b.InstanceId);_live[slot]=h with{Cursor=frozen};
                    continue;
                }
                superRemaining=budget-1;
            }
            var peer=roots[1-seat].Action;var peerBody=_actors[1-seat];var box=_programs[1-seat].Actions.PlayerBox(peer.Execution.StateType);
            SourceActionSubject RootAt(int target)
            {
                return RootSubject(roots[target],_actors[target],_programs[target].Commands,host.CameraX,host.RoundState,_rootCommands?[target]);
            }
            SourceActionSubject Root()=>RootAt(seat);
            Pending ParentHelper()=>_live.FirstOrDefault(p=>p.Birth.NativeId==b.ActualParentId&&p.Birth.Seat==seat)
                ??throw new InvalidOperationException("Unproved missing native helper parent.");
            SourceActionSubject Parent()
            {
                if(b.ParentNativeId==null)return Root();
                var p=_live.FirstOrDefault(p=>p.Birth.NativeId==b.ActualParentId&&p.Birth.Seat==seat)??
                    (_retiredParentReads.TryGetValue(b.ActualParentId,out var retired)&&retired.Birth.Seat==seat?retired:throw new InvalidOperationException($"Unproved missing native helper parent: {b.SourceId}/{b.NativeId} parent={b.ActualParentId}"));
                var pc=p.Cursor??throw new InvalidOperationException("Unproved pending native helper parent.");
                return Subject(p) with{PositionX=pc.X-host.CameraX,PositionY=pc.Y,Power=roots[seat].Action.Power,
                    Alive=true,LifeMax=p.Birth.LifeMax,Palette=actor.Body.Palette,TeamSide=actor.Body.TeamSide,TeamMode=actor.Body.TeamMode,Win=actor.Body.Win,Lose=actor.Body.Lose,DrawGame=host.RoundState is >=0 and <3?false:actor.Body.DrawGame,
                    Commands=p.Commands is {} clock?_programs[seat].Commands.ActiveNames(clock).ToArray():[]};
            }
            void ParentWrite(string slot,SourceActionValue value,bool add)
            {
                if(b.ParentNativeId==null){roots[seat]=roots[seat] with{Action=Write(roots[seat].Action,slot,value,add)};return;}
                var p=ParentHelper();var pc=p.Cursor??throw new InvalidOperationException("Unproved pending native helper parent write.");
                int pi=_live.FindIndex(x=>x.Birth.InstanceId==p.Birth.InstanceId);
                _live[pi]=p with{Cursor=Write(pc,slot,value,add)};
            }
            var effectContext=new SourceRootExplodTransaction(actor,bank,frame,b,scriptedPause?null:peerBody,scriptedPause?null:peer);
            var context=new SourceActionHelperContext(Parent,Root,ParentWrite,()=>roots[seat].Action.Power,b.SourceId)
            {
                OverrideProjectileState=overrideState,
                ParentAnimElem=b.ParentNativeId==null&&rootPoses?[seat] is {} parentPose&&roots[seat].Action.BorrowedAnimation==null?
                    element=>bank.LegacyElementStart(parentPose,element):null
            };
            // Helpers have independent life and register banks. Power reads redirect to the
            // owning root in the supported single-player team domain.
            if(actor.Body.TeamMode!=SourceRouteTeamMode.Single||host.GlobalPaused||host.HitPause!=0&&!_admitGroundReaction||roots[seat].Action.PowerMax!=b.PowerMax)
                throw new InvalidOperationException("Unproved helper team/pause context.");
            var commandNames=h.Commands is {} clock?_programs[seat].Commands.ActiveNames(clock).ToArray():[];
            // Both roots have already run; in this bounded single-team world,
            // the opposing living root is Enemy(0) and EnemyNear(0).
            IReadOnlyList<SourceActionSubject>? enemies=actor.Body.P2RootAuthority&&peerBody.Body.P2RootAuthority&&
                actor.Body.TeamMode==SourceRouteTeamMode.Single&&peerBody.Body.TeamMode==SourceRouteTeamMode.Single?
                new[]{RootAt(1-seat)}:null;
            IReadOnlyList<SourceActionTarget> targets=[];
            if(h.TargetNativeId is int targetId)
            {
                if(enemies?.SingleOrDefault() is not {} target||target.NativeId!=targetId||h.TargetHitId is not int hitId)
                    throw new InvalidOperationException("Unproved live helper target.");
                targets=[new(hitId,target)];
            }
            var facts=new SourceActionFacts(0,h.Contact,new(peer.X,peer.Y,peer.Facing,peer.State,peer.Execution.StateType,peer.Execution.MoveType,
                Math.Max(0,peerBody.Body.LifeMax-peerBody.Round.Damage),box.Right,-box.Left),commandNames,b.LifeMax,b.LifeMax,
                host.RoundState,actor.Body.Palette,host.GameTime,AutoTurn:false,CameraX:host.CameraX,SharedRandom:rng,Alive:true,
                Subjects:new(Helpers:Subjects(seat),Enemies:enemies,NearestEnemies:enemies,TargetHitIds:targets.Select(t=>t.HitId).ToArray(),ProjectileIds:[],ExplodIds:effectContext.Ids()){Targets=targets},
                HitCounts:h.Cursor?.HitCounts??new(0,0,0),NativeActorId:b.NativeId){AirAwareGroundGuard=host.AirAwareGroundGuard,ScriptedPauseTime=scriptedPause?0:host.ScriptedPauseTime,
                BorrowedHitAuthority=host.ConditionalHelperContact is {} helperContact&&helperContact.NativeId==b.NativeId&&h.Contact.Hit>0?helperContact.Hit:null,HelperContext=context,ExplodContext=effectContext,TeamSide=actor.Body.TeamSide,TeamMode=actor.Body.TeamMode,NumPartner=0,NumEnemy=enemies?.Count,DrawGame=host.RoundState is >=0 and <3?false:actor.Body.DrawGame,HitOver=true,Win=actor.Body.Win,WinKo=actor.Body.WinKo,Lose=actor.Body.Lose,MatchOver=actor.Body.MatchOver};
            SourceActionSelection? selected=overrideState is int targetState?new(bank.Archive,bank.CommandSource,targetState,Definition:bank.Definition,DefinitionSource:bank.DefinitionSource):null;
            if(h.Commands is {} commandClock)
            {
                var route=HelperRoute(h,roots[seat],peer,actor,host,bank,effectContext,Root(),Parent(),enemies?.SingleOrDefault());
                var result=_programs[seat].SelectHelper(commandClock,route,rng);
                var choice=result.Choice;
                if(choice.Status==SourceRouteStatus.Refused)
                    throw new InvalidOperationException($"Helper -1 line {choice.SourceLine}: {choice.Reason}");
                if(choice.Assertions!=SourceRootAssertions.None||choice.DefenseWrite!=null||choice.AttackWrite!=null||
                   choice.SoundStops.Count!=0||choice.SoundPlays.Count!=0||choice.Diagnostics.Count!=0)
                    throw new InvalidOperationException("Unlinked helper -1 effect.");
                if(choice.Status==SourceRouteStatus.Selected)
                {
                    if(h.Cursor==null)throw new InvalidOperationException("Unproved newborn helper -1 state transfer.");
                    selected=new(bank.Archive,bank.CommandSource,choice.State!.Value,choice.Animation,choice.Control,
                        Definition:bank.Definition,DefinitionSource:bank.DefinitionSource);
                }
                rng=result.Random??rng;
                facts=facts with{PriorWrites=new(choice.VariableWrites,choice.FloatWrites),SharedRandom=rng};
            }
            SourceActionStep step;
            if(h.Cursor is {} prior)
                step=bank.Step(prior with{Power=roots[seat].Action.Power},facts,selected);
            else
            {
                var selection=new SourceActionSelection(bank.Archive,bank.CommandSource,b.EntryState,Definition:bank.Definition,DefinitionSource:bank.DefinitionSource);
                var origin=new SourceActionOrigin(b.CreatedFrame,0,"S","I","N",b.KeyControl,b.Facing,b.X,b.Y,0,0,roots[seat].Action.Power,
                    b.PowerMax,ZeroInts(),ZeroFloats(),Animation:b.KeyControl?0:null,Random:rng);
                step=bank.BeginSelected(selection,origin,facts);
            }
            if(step.After.Execution.MoveType is not ("I" or "A")||step.After.Control||!SourceRootHelper.BoundedHit(b,step.After)||step.After.ActiveHit is {} hit&&!bank.OwnsHelperHit(hit)||
                step.Effects.Any(e=>!(e.Kind=="hitdef"&&b.Phase==0&&(e.Values.TryGetValue("attr",out var helperAttr)&&helperAttr.Text==""||bank.OwnsHelperHit(e)))&&!(e.Kind=="projectile"&&overrideState==e.State&&e.Time==0&&bank.OwnsProjectileSite(e))&&!(e.Kind=="playsnd"&&!scriptedPause&&bank.OwnsHelperSound(e))&&
                    !(e.Kind=="superpause"&&h.Contact.Hit>0&&h.TargetNativeId!=null&&h.Cursor?.ActiveHit is {} stopHit&&bank.OwnsHelperHit(stopHit)&&bank.OwnsHelperSuperPause(e))&&
                    !(e.Kind=="envcolor"&&h.Contact.Hit==1&&h.TargetNativeId!=null&&h.Cursor?.ActiveHit is {} flashHit&&bank.OwnsHelperHit(flashHit))&&e.Kind is not ("assertspecial" or "explod" or "removeexplod" or "modifyexplod" or "hitby" or "nothitby" or "hitoverride" or "bindtoroot" or "bindtoparent" or "attackdist")))
                throw new InvalidOperationException($"Helper body needs unlinked combat/effect/command host: {b.SourceId}/{step.After.State} {step.After.Execution.MoveType} effects={string.Join(",",step.Effects.Select(e=>e.Kind))}");
            if(overrideState!=null&&(step.After.State!=overrideState||step.Destroyed||step.Effects.Count(e=>e.Kind=="projectile")!=1))throw new InvalidOperationException("Buffered helper HitOverride did not run its single authored launch.");
            var slots=SourceCandidateHitBySlot.Advance(h.HitBy,step.Effects);
            var hitOverride=SourceCandidateHelperOverride.Advance(h.HitOverride,step.Effects);
            if(hitOverride is {ProjectileOnly:false}&&!step.Destroyed&&
                slots?.Any(s=>s.Exclusion&&s.Postures==7&&s.Attacks==0)!=true)
                throw new InvalidOperationException("Unproved hittable indefinite helper override; no transfer host.");
            var presentation=SourceCandidateHelperPresentationRules.Read(step.Effects);
            var bindings=step.Effects.Where(e=>e.Kind is "bindtoroot" or "bindtoparent").ToArray();
            if(bindings.Length!=0)
            {

                // Native helper binding runs during update(), after positive controllers,
                // and a one-tick nontarget binding is cleared after applying.
                if(step.After.Physics!="N")throw new InvalidOperationException("Unproved bound helper physics.");
                int facing=0;
                foreach(var binding in bindings)
                {
                    int duration=binding.Values.TryGetValue("time",out var time)?time.AsInt:1;
                    if(duration!=1)throw new InvalidOperationException("Unproved multi-tick helper binding.");
                    if(binding.Values.TryGetValue("facing",out var face)&&face.AsInt!=0)facing=Math.Sign(face.AsInt);
                }
                var last=bindings[^1];
                if(beforeRootSeat!=null)
                {
                    if(b.ParentNativeId!=null||step.Destroyed||step.After.ActiveHit is not {} activeBinding||!bank.OwnsHelperHit(activeBinding))
                        throw new InvalidOperationException("Unproved early attack-helper binding update order.");
                    _deferredRootBindings.Add(b.InstanceId,(last,facing));
                }
                else
                {
                    var root=last.Kind=="bindtoparent"&&b.ParentNativeId!=null?ParentHelper().Cursor??throw new InvalidOperationException("Unproved pending bound parent."):roots[seat].Action;
                    if(!step.Destroyed)step=step with{After=BoundTo(step.After,root,last,facing)};
                }
            }
            _steps.Add(new(b,step){Presentation=presentation,OverrideProjectileFrom=h.PendingOverrideInstance});rng=step.After.Random??rng;
            int index=_live.FindIndex(p=>p.Birth.InstanceId==b.InstanceId);
            if(step.Destroyed){_retiredParentReads.Add(b.NativeId,h with{Cursor=step.After});_retiredSlots[seat]++;frame.MarkCandidateHelperRetired(new(seat,seat,b.InstanceId),actor.BoundaryTick);_live.RemoveAt(index);}
            else
            {
                var contact=step.Contact;
                int Age(int n)=>n>0?checked(n+1):0;
                bool unguardable=step.Effects.Any(e=>e.Kind=="assertspecial"&&e.Values.Values.Any(v=>v.Text?.Equals("unguardable",StringComparison.OrdinalIgnoreCase)==true));
                _live[index]=h with{Cursor=step.After,HitBy=slots,HitOverride=hitOverride,PendingOverrideInstance=null,Presentation=presentation,Contact=new(Age(contact.Hit),Age(contact.Guarded),Age(contact.Reversed)),Unguardable=unguardable,PauseRemaining=pauseRemaining,SuperRemaining=superRemaining};
            }
        }
        if(beforeRootSeat==null)
        {
            foreach(var (id,binding) in _deferredRootBindings)
            {
                int liveIndex=_live.FindIndex(h=>h.Birth.InstanceId==id),stepIndex=_steps.FindIndex(h=>h.Birth.InstanceId==id);
                if(liveIndex<0||stepIndex<0||_live[liveIndex].Cursor is not {} cursor)
                    throw new InvalidOperationException("Unproved deferred source helper binding.");
                var h=_live[liveIndex];var bound=BoundTo(cursor,roots[h.Birth.Seat].Action,binding.Effect,binding.Facing);
                _live[liveIndex]=h with{Cursor=bound};
                var saved=_steps[stepIndex];_steps[stepIndex]=saved with{Action=saved.Action with{After=bound}};
            }
            _deferredRootBindings.Clear();
        }
        return (roots[0],roots[1],beforeRootSeat!=null?null:new(_next,_native,_capacity,_live.Select(h=>new SourceRootHelper(h.Birth,h.Cursor!){Commands=h.Commands,HitBy=h.HitBy,HitOverride=h.HitOverride,PendingOverrideInstance=h.PendingOverrideInstance,Presentation=h.Presentation,Contact=h.Contact,TargetNativeId=h.TargetNativeId,TargetHitId=h.TargetHitId,Unguardable=h.Unguardable,PauseMoveTimeRemaining=h.PauseRemaining,SuperMoveTimeRemaining=h.SuperRemaining}).ToArray()),rng,_steps.AsReadOnly(),frame.Snapshot());
    }
    private static SourceActionCursor BoundTo(SourceActionCursor cursor,SourceActionCursor root,SourceActionEffect effect,int facing)
    {
        float x=root.X+root.Facing*effect.Values["x"].AsFloat,y=root.Y+effect.Values["y"].AsFloat;
        if(!float.IsFinite(x)||!float.IsFinite(y))throw new InvalidOperationException("Invalid bound helper position.");
        return cursor with{X=x,Y=y,Facing=facing==0?cursor.Facing:facing*root.Facing};
    }

}
