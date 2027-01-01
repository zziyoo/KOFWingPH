using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.Simulation;

public enum SourceImportedProjectilePhase { Active, Hit, Cancel, Remove }
public sealed record SourceImportedProjectileReflection(int Instance,int Frame,int SourceSeat,string SourceOwner,string ReflectorOwner,
    SourceActionEffect Birth,SourceActionEffect Hit,int WaveAnimation,int WaveClock,float WaveX,float WaveY,int WaveFacing,
    int ReflectorAnimation,int ReflectorClock,int ReflectorElement,float ReflectorX,float ReflectorY,int ReflectorFacing,int ReflectorStarted)
{
    internal bool Valid=>Instance>0&&Frame>=0&&SourceSeat is 0 or 1&&SourceOwner is {Length:64}&&ReflectorOwner is {Length:64}&&
        Birth?.ProjectileOrigin is {} origin&&origin.Frame<=Frame&&Hit is {Kind:"hitdef"}&&ReflectorStarted>=0&&ReflectorStarted<=Frame&&
        WaveAnimation>=0&&WaveClock>=0&&ReflectorAnimation>=0&&ReflectorClock>=0&&ReflectorElement>0&&WaveFacing is 1 or -1&&ReflectorFacing==-WaveFacing&&
        float.IsFinite(WaveX)&&float.IsFinite(WaveY)&&float.IsFinite(ReflectorX)&&float.IsFinite(ReflectorY);
}

/// <summary>Native HitOverride contact, not an authored projectile-ownership swap.
/// The incoming projectile is spent as a hit; the catcher buffers an own state
/// and may create a distinct new projectile the following frame.</summary>
public sealed record SourceImportedHelperCatch(int Frame,SourceImportedProjectile Wave,SourceRootHelperBirth Catcher,
    SourceCandidateHelperOverride Override,int Animation,int Clock,int Element,float X,float Y,int Facing)
{
    [JsonIgnore] public int Target=>Override.Source.Values["stateno"].AsInt;
    [JsonIgnore] public int PowerAward=>Wave.Birth.Values["getpower"].AsInt;
    internal bool Valid=>Frame>0&&Wave is {Valid:true,Phase:SourceImportedProjectilePhase.Active,Hits:1,ReflectedFrame:null,HelperCatchInstance:null}&&
        Catcher is {Valid:true,Phase:0,ParentNativeId:null,KeyControl:false}&&Wave.Seat!=Catcher.Seat&&
        Wave.Birth.ProjectileOrigin!.Frame<=Frame&&Override is {Valid:true,ProjectileOnly:true}&&Override.Source.State==Catcher.EntryState&&
        Wave.Birth.Values.TryGetValue("getpower",out var power)&&power.AsInt is >=0 and <=100000&&
        Wave.Birth.Values.GetValueOrDefault("attr").Text=="S,SP"&&Wave.Birth.Values.GetValueOrDefault("hitflag").Text is {} flag&&flag.Contains('M')&&!flag.Contains('+')&&
        Wave.Birth.Values.GetValueOrDefault("ground.type").Text!="NONE"&&Wave.Birth.Values.GetValueOrDefault("air.juggle").AsInt==0&&
        Wave.Birth.Values.GetValueOrDefault("hitpauseattacker").AsInt==0&&
        Target!=Catcher.EntryState&&Animation>=0&&Clock>=0&&Element>0&&float.IsFinite(X)&&Y==0&&Facing==-Wave.Facing;
}

public sealed record SourceImportedProjectile(int Instance,int Seat,string Owner,SourceActionEffect Birth,int Id,int Animation,int Clock,
    float X,float Y,int Facing,float Vx,float Vy,int Priority,int Hits,int Remaining,int HitAnim,int RemAnim,int CancelAnim,
    float EdgeBound,float StageBound,float AttackMultiplier,SourceActionRange GuardDistance,SourceActionRange GuardHeight,
    SourceImportedProjectilePhase Phase=SourceImportedProjectilePhase.Active,bool Removing=false)
{
    // Native Projectile budgets are consumed on every advancing update,
    // unlike Helper pause-only decrement or Explod's lifetime threshold.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? PauseMoveTimeRemaining {get;init;}
    [JsonIgnore] public int PauseBudget=>PauseMoveTimeRemaining??0;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? ReflectedFrame {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? OriginalOwner {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? HelperCatchInstance {get;init;}
    [JsonIgnore] public int DefinitionSeat=>ReflectedFrame==null?Seat:1-Seat;
    [JsonIgnore] public string DefinitionOwner=>OriginalOwner??Owner;
    [JsonIgnore] internal bool MovesDuringScriptedPause=>PauseBudget>0||PauseBudget==-1;
    private static int InitialPauseBudget(int authored)=>authored<0?authored:Math.Max(authored,unchecked(authored+1));
    private bool ValidPauseBudget()
    {
        if(!Birth.Values.TryGetValue("pausemovetime",out var authored))return PauseMoveTimeRemaining==null;
        int initial=InitialPauseBudget(authored.AsInt);
        return PauseMoveTimeRemaining is int remaining&&(initial<0?remaining==initial:remaining>=0&&remaining<=initial);
    }
    internal bool Valid=>ValidPauseBudget()&&(ReflectedFrame==null?OriginalOwner==null:ReflectedFrame>=Birth.ProjectileOrigin?.Frame&&OriginalOwner is {Length:64})&&Instance>0&&Seat is 0 or 1&&Owner is {Length:64}&&Birth.ProjectileOrigin is {} o&&o.Frame>=o.StartedFrame&&
        Id>=0&&Animation>=0&&Clock>=0&&Facing is 1 or -1&&float.IsFinite(o.X)&&float.IsFinite(o.Y)&&o.Facing is -1 or 1&&float.IsFinite(X)&&float.IsFinite(Y)&&float.IsFinite(Vx)&&float.IsFinite(Vy)&&
        float.IsFinite(AttackMultiplier)&&AttackMultiplier>=0&&Priority>=0&&Hits is 0 or 1&&Remaining>=-1&&EdgeBound>=0&&StageBound>=0&&
        Enum.IsDefined(Phase)&&(!Removing||Phase!=SourceImportedProjectilePhase.Active)&&
        (Phase==SourceImportedProjectilePhase.Active?Hits==1:Phase==SourceImportedProjectilePhase.Remove||Hits==0)&&
        float.IsFinite(GuardDistance.Front)&&float.IsFinite(GuardDistance.Back)&&float.IsFinite(GuardHeight.Front)&&float.IsFinite(GuardHeight.Back);
    internal static SourceImportedProjectile Spawn(int id,int seat,SourceActionBank bank,SourceActionEffect e,float attack)
    {
        var o=e.ProjectileOrigin??throw new InvalidOperationException("Missing source projectile birth coordinates.");
        var v=e.Values;
        int I(string k,int d)=>v.TryGetValue(k,out var x)?x.AsInt:d;
        float F(string k,float d)=>v.TryGetValue(k,out var x)?x.AsFloat:d;
        string T(string k,string d)=>v.TryGetValue(k,out var x)?x.Text??throw new InvalidOperationException("Invalid projectile token."):d;
        if(!bank.OwnsProjectileSite(e)||bank.Profile.ScaleX!=1||bank.Profile.ScaleY!=1||I("projremove",1)!=1||I("projhits",1)!=1||I("projremovetime",-1)<-1||
           F("velocity.2",0)!=0||F("velocity",0)<0||T("postype","P1")!="P1"||T("attr","") is not ("S,SP" or "C,SP" or "A,SP")||
           I("hitpauseattacker",0)!=0||I("guardpauseattacker",0)!=0||v.ContainsKey("p2stateno")||v.ContainsKey("p1stateno")||
           I("numhits",1)!=1||bank.Profile.ProjectileGuardDistance is not {} distance||bank.Profile.ProjectileGuardHeight is not {} height)
            throw new InvalidOperationException("Unlinked source projectile operands.");
        var anim=I("projanim",-1);var hit=I("projhitanim",-1);var rem=I("projremanim",hit);var cancel=I("projcancelanim",rem);
        foreach(int a in new[]{anim,hit,rem,cancel})if(a>=0&&!bank.HasKnownAction(a))throw new InvalidOperationException("Unbound projectile AIR.");
        foreach(int a in new[]{hit,rem,cancel}.Distinct().Where(x=>x>=0))
        {
            var view=bank.ReadAir(a,0);
            if(view.TotalTime is <=0 or >4096)throw new InvalidOperationException("Unlinked projectile removal duration.");
            for(int clock=0;clock<view.TotalTime;clock++)if(bank.ProjectileAirBoxes(a,clock,true).Count!=0)
                throw new InvalidOperationException("Unlinked damaging projectile removal animation.");
        }
        SourceActionRange Override(SourceActionRange r,string k)
            =>v.ContainsKey(k)?new(F(k,r.Front)<0?r.Front:F(k,r.Front),F(k+".2",0)<0?r.Back:F(k+".2",0)):r;
        return new(id,seat,bank.Identity,e,Math.Max(0,I("projid",0)),anim,0,o.X+F("offset",0)*o.Facing,o.Y+F("offset.2",0),o.Facing,F("velocity",0),0,I("projpriority",1),1,I("projremovetime",-1),hit,rem,cancel,F("projedgebound",40),F("projstagebound",40),attack,Override(Override(distance,"guard.dist"),"guard.dist.width"),Override(height,"guard.dist.height")){PauseMoveTimeRemaining=v.TryGetValue("pausemovetime",out var authored)?InitialPauseBudget(authored.AsInt):null};
    }
    internal bool Near(SourceActionCursor d)
    {
        if(Phase!=SourceImportedProjectilePhase.Active||d.Execution.StateType is "A" or "L")return false;
        var dx=(d.X-X)*Facing;var dy=d.Y-Y;
        return dx<GuardDistance.Front&&dx>-GuardDistance.Back&&dy>-GuardHeight.Front&&dy<GuardHeight.Back;
    }
    internal IReadOnlyList<SourceActionLocalBox> Boxes(SourceActionBank bank,bool attack)
        =>WorldBoxes(bank.ProjectileAirBoxes(Animation,Clock,attack));
    internal IReadOnlyList<SourceActionLocalBox> RootCancelHurtBoxes(SourceActionBank bank)
        =>WorldBoxes(bank.ProjectileCancelAirBoxes(Animation,Clock,false));
    internal IReadOnlyList<SourceActionLocalBox> ClashBoxes(SourceActionBank bank)
        =>WorldBoxes(bank.ProjectileClashAirBoxes(Animation,Clock));
    private IReadOnlyList<SourceActionLocalBox> WorldBoxes(IReadOnlyList<SourceActionLocalBox> boxes)
        =>boxes.Select(b=>new SourceActionLocalBox(X+(Facing==1?b.Left:-b.Right),Y+b.Top,X+(Facing==1?b.Right:-b.Left),Y+b.Bottom)).ToArray();
    internal SourceImportedProjectile? Move(SourceActionBank bank,SourceLiveStageBounds bounds)
    {
        var p=this;
        if(p.Phase==SourceImportedProjectilePhase.Active&&(p.Remaining==0||p.X<bounds.XMin-p.EdgeBound||p.X>bounds.XMax+p.EdgeBound||
            p.Vx*p.Facing<0&&p.X<bounds.XMin-p.StageBound||p.Vx*p.Facing>0&&p.X>bounds.XMax+p.StageBound))
            p=p with{Phase=SourceImportedProjectilePhase.Remove};
        if(p.Phase!=SourceImportedProjectilePhase.Active&&!p.Removing)
        {
            int anim=p.Phase switch{SourceImportedProjectilePhase.Hit=>HitAnim,SourceImportedProjectilePhase.Cancel=>CancelAnim,_=>RemAnim};
            if(anim<0)return null;
            p=p with{Removing=true,Animation=anim,Clock=0,Vx=0,Vy=0};
        }
        if(p.Removing&&(bank.ReadAir(p.Animation,p.Clock).TotalTime<=0||bank.ReadAir(p.Animation,p.Clock).Pose.AnimTime==0))return null;
        return p with{X=p.X+p.Vx*p.Facing,Y=p.Y+p.Vy};
    }
    internal SourceImportedProjectile Tick(SourceActionBank bank)
        =>this with{Clock=bank.AdvanceProjectileAir(Animation,Clock),Remaining=Remaining>0?Remaining-1:Remaining,PauseMoveTimeRemaining=PauseMoveTimeRemaining>0?PauseMoveTimeRemaining-1:PauseMoveTimeRemaining};
}
public sealed record SourceImportedProjectileState(int NextId,IReadOnlyList<SourceImportedProjectile> Instances,
    SourceLiveProjectileHistory Left,SourceLiveProjectileHistory Right)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedRootProjectileCancel>? RootCancels {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedProjectileReflection>? Reflections {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SourceImportedHelperCatch>? HelperCatches {get;init;}
    internal static SourceImportedProjectileState Empty=>new(1,[],new(null,null,null),new(null,null,null));
    internal bool Valid=>NextId>0&&Instances is {Count:<=128}&&Instances.All(p=>p.Valid&&p.Instance<NextId)&&Instances.Select(p=>p.Instance).Distinct().Count()==Instances.Count&&Good(Left)&&Good(Right)&&ValidReflections()&&ValidHelperCatches()&&(RootCancels==null||RootCancels.Count is >0 and <=1024&&RootCancels.All(c=>c.Valid&&c.ProjectileInstance<NextId)&&RootCancels.Select(c=>c.ProjectileInstance).Distinct().Count()==RootCancels.Count);
    private bool ValidHelperCatches()
    {
        if(HelperCatches!=null&&(HelperCatches.Count is <=0 or >1024||HelperCatches.Any(r=>!r.Valid||r.Wave.Instance>=NextId)||
            HelperCatches.Select(r=>r.Wave.Instance).Distinct().Count()!=HelperCatches.Count||
            HelperCatches.Select(r=>r.Catcher.InstanceId).Distinct().Count()!=HelperCatches.Count||
            HelperCatches.Select(r=>r.Frame).Distinct().Count()!=HelperCatches.Count))return false;
        foreach(var p in Instances)
        {
            if(HelperCatches?.Any(r=>r.Wave.Instance==p.Instance)==true&&p.Phase==SourceImportedProjectilePhase.Active)return false;
            if(p.HelperCatchInstance is not int id)continue;
            var proof=HelperCatches?.SingleOrDefault(r=>r.Wave.Instance==id);
            if(proof==null||p.Instance<=id||p.DefinitionSeat!=proof.Catcher.Seat||p.DefinitionOwner!=proof.Catcher.ActionOwner||
                p.Birth.State!=proof.Target||p.Birth.Time!=0||p.Birth.ProjectileOrigin!.Frame!=proof.Frame+1||
                p.Birth.ProjectileOrigin.X!=proof.X||p.Birth.ProjectileOrigin.Y!=proof.Y||p.Birth.ProjectileOrigin.Facing!=proof.Facing||
                Instances.Count(w=>w.HelperCatchInstance==id)!=1)return false;
        }
        return true;
    }
    private bool ValidReflections()
    {
        if(Reflections!=null&&(Reflections.Count is <=0 or >1024||Reflections.Any(r=>!r.Valid||r.Instance>=NextId)||
            Reflections.Select(r=>r.Instance).Distinct().Count()!=Reflections.Count))return false;
        foreach(var p in Instances)
        {
            var receipt=Reflections?.SingleOrDefault(r=>r.Instance==p.Instance);
            if(p.ReflectedFrame==null){if(receipt!=null)return false;continue;}
            if(receipt==null||receipt.Frame!=p.ReflectedFrame||receipt.SourceSeat!=p.DefinitionSeat||
               receipt.SourceOwner!=p.DefinitionOwner||receipt.ReflectorOwner!=p.Owner||receipt.Birth.State!=p.Birth.State||
               receipt.Birth.Site!=p.Birth.Site||receipt.Birth.Time!=p.Birth.Time||receipt.Birth.ProjectileOrigin!=p.Birth.ProjectileOrigin||
               !receipt.Birth.Values.OrderBy(x=>x.Key).SequenceEqual(p.Birth.Values.OrderBy(x=>x.Key))||
               p.Facing!=-receipt.WaveFacing)return false;
        }
        return true;
    }
    private static bool Good(SourceLiveProjectileHistory? h)=>h is {Id:null,Time:null,Kind:null}||h is {Id:>=0,Time:>=0,Kind:not null}&&Enum.IsDefined(h.Kind.Value);
    internal SourceLiveProjectileHistory History(int seat)=>seat==0?Left:Right;
    internal IReadOnlyList<int> Ids(int seat)=>Instances.Where(p=>p.Seat==seat).Select(p=>p.Id).ToArray();
    internal bool Near(int seat,SourceActionCursor actor)=>Instances.Any(p=>p.Seat!=seat&&p.Near(actor));
    internal SourceImportedProjectileState Contact(int seat,int id,SourceProjectileContactKind kind)
        =>seat==0?this with{Left=new(id,0,kind)}:this with{Right=new(id,0,kind)};
    internal SourceImportedProjectileState AdvanceHistory()
    {
        SourceLiveProjectileHistory Tick(SourceLiveProjectileHistory h)=>h.Time is int t?h with{Time=checked(t+1)}:h;
        return this with{Left=Tick(Left),Right=Tick(Right)};
    }
}
