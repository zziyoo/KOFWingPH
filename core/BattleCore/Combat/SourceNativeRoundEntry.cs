using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

/// <summary>One own-actor bounded VarRangeSet or a proved identity-guarded literal VarSet in the selected positive state. Not the native pre-state bank reset.</summary>
public sealed record SourceEntryWrite(int First,int Last,int Operand,bool Floating,bool FirstTeamRound)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public JsonElement? IdentityCondition {get;init;}
    internal IEnumerable<string> Keys(){
        if(First<0 || Last<First || Last>=60 || Floating && Math.Abs((long)Operand)>16_777_216)
            throw new ArgumentException("Unproved native root entry range.");
        return Enumerable.Range(First,Last-First+1).Select(n=>FormattableString.Invariant($"{(Floating?"fvar":"var")}({n})"));
    }
}
public sealed record SourceEntryAnimation(int BeforeWrite,int Slot,int EqualsValue,int Animation)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? LifeEquals {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? AliveEquals {get;init;}
}
public sealed record SourceEntryLife(int BeforeWrite,int BeforeAnimation,string Value);
public sealed class SourceNativeRoundEntry
{
    public int FirstAnimation {get;}
    public int Target {get;}
    // Authored exit explicitly keeps ctrl=0 until the real opening host ends.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool OpeningHost {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public JsonElement? OpeningNeutralDocument {get;}
    internal SourceRootNeutralProgram? OpeningNeutral {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public JsonElement? OpeningSuccessorDocument {get;}
    internal SourceRootNeutralProgram? OpeningSuccessor {get;}
    internal int OpeningExitTarget=>OpeningSuccessor?.State??0;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public JsonElement? OpeningBranchesDocument {get;}
    internal SourceNativeOpeningBranches? OpeningBranches {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? OpeningExitTick {get;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool OpeningExitOnAnimEnd {get;}



    public IReadOnlyList<SourceEntryWrite> Writes {get;}
    // Omit this optional field from the legacy plan identity when no entry animation was authored.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceEntryAnimation>? AnimationSteps {get;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceEntryLife>? LifeSteps {get;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceEntryEffect>? EffectSteps {get;}
    internal SourceNativeRoundEntry(int first,int target,IEnumerable<SourceEntryWrite> writes,IEnumerable<SourceEntryAnimation>? animations=null,IEnumerable<SourceEntryLife>? life=null,IEnumerable<SourceEntryEffect>? effects=null,bool openingHost=false,JsonElement? openingNeutral=null,int? openingExitTick=null,bool openingExitOnAnimEnd=false,JsonElement? openingSuccessor=null,JsonElement? openingBranches=null) {
        FirstAnimation=first;Target=target;OpeningHost=openingHost;Writes=Array.AsReadOnly(writes.Take(33).Select(w=>w with {IdentityCondition=w.IdentityCondition?.Clone()}).ToArray());
        if(first<0 || target is <0 or >9999999 or 5900 || openingNeutral.HasValue!=(openingHost && target!=0) ||
           (openingExitTick.HasValue||openingExitOnAnimEnd)&&!openingNeutral.HasValue ||
           openingExitTick.HasValue&&openingExitOnAnimEnd || openingExitTick is <0 or >3600 ||
           Writes.Count is <1 or >32)throw new ArgumentException("Unproved native root entry.");
        OpeningNeutralDocument=openingNeutral?.Clone();OpeningExitTick=openingExitTick;OpeningExitOnAnimEnd=openingExitOnAnimEnd;
        if(OpeningNeutralDocument is {} intro)OpeningNeutral=SourceRootNeutralProgram.Parse(intro,allowNativeOpeningRandom:true);
        OpeningSuccessorDocument=openingSuccessor?.Clone();
        if(OpeningSuccessorDocument is {} next){
            OpeningSuccessor=SourceRootNeutralProgram.Parse(next);
            if(OpeningNeutral is null || (!OpeningExitTick.HasValue&&!OpeningExitOnAnimEnd) ||
               OpeningSuccessor.State is 0 or 5900 || OpeningSuccessor.State==Target)
                throw new ArgumentException("Unproved distinct source opening successor.");
        }
        OpeningBranchesDocument=openingBranches?.Clone();
        if(OpeningBranchesDocument is {} table){
            if(OpeningNeutral is null||OpeningSuccessor is not null||OpeningExitTick.HasValue||OpeningExitOnAnimEnd)
                throw new ArgumentException("Competing or unowned native opening branch table.");
            OpeningBranches=new(table,OpeningNeutral);
        }
        foreach(var w in Writes){
            _=w.Keys();
            if(w.IdentityCondition.HasValue && (w.Floating || w.FirstTeamRound || w.First!=w.Last))
                throw new ArgumentException("A native identity write is a literal integer VarSet with its complete guard.");
        }
        if(animations is not null) {
            var a=animations.Take(33).ToArray();
            if(a.Length==0 || Writes.Count+a.Length>32 || a.Any(r=>r.BeforeWrite<0 || r.BeforeWrite>Writes.Count ||
                r.Slot is <0 or >=60 || r.EqualsValue is <0 or >9999999 || r.Animation is <0 or >9999999 || r.LifeEquals<0) ||
                a.Zip(a.Skip(1)).Any(pair=>pair.First.BeforeWrite>pair.Second.BeforeWrite))
                throw new ArgumentException("Unproved native root animation order or guard.");
            AnimationSteps=Array.AsReadOnly(a);
        }
        if(life is not null){
            var rows=life.Take(33).ToArray();var a=AnimationSteps??[];
            if(rows.Length<2 || Writes.Count+a.Count+rows.Length>32 || rows[0].Value!="zero" || rows[^1].Value!="maximum" ||
                rows.Any(r=>r.Value is not ("zero" or "maximum") || r.BeforeWrite<0 || r.BeforeWrite>Writes.Count ||
                    r.BeforeAnimation<0 || r.BeforeAnimation>a.Count ||
                    r.BeforeAnimation>0 && a[r.BeforeAnimation-1].BeforeWrite>r.BeforeWrite ||
                    r.BeforeAnimation<a.Count && a[r.BeforeAnimation].BeforeWrite<r.BeforeWrite) ||
                rows.Zip(rows.Skip(1)).Any(p=>p.First.BeforeWrite>p.Second.BeforeWrite || p.First.BeforeAnimation>p.Second.BeforeAnimation))
                throw new ArgumentException("Unproved opening life order or incomplete zero/restore pass.");
            LifeSteps=Array.AsReadOnly(rows);
        }
        if(AnimationSteps?.Any(a=>a.LifeEquals.HasValue || a.AliveEquals.HasValue)==true && LifeSteps is null)
            throw new ArgumentException("Opening Life/Alive reads require the proved life domain.");
        if(effects is not null){
            var e=effects.Take(33).ToArray();int count=Instructions().Count();
            if(e.Length==0 || count+e.Length>32 || e.Any(r=>r.BeforeInstruction<0 || r.BeforeInstruction>count) ||
                e.Zip(e.Skip(1)).Any(p=>p.First.BeforeInstruction>p.Second.BeforeInstruction))
                throw new ArgumentException("Unproved native entry effect order or budget.");
            EffectSteps=Array.AsReadOnly(e);
        }
    }
    internal IEnumerable<(string Kind,int Index)> Instructions(){
        int at=0,lp=0;var steps=AnimationSteps;var lives=LifeSteps;
        for(int i=0;i<=Writes.Count;i++){
            while(lives is not null && lp<lives.Count && lives[lp].BeforeWrite==i){
                var life=lives[lp];
                while(steps is not null && at<life.BeforeAnimation && steps[at].BeforeWrite==i)yield return("animation",at++);
                yield return("life",lp++);
            }
            while(steps is not null && at<steps.Count && steps[at].BeforeWrite==i)yield return("animation",at++);
            if(i<Writes.Count)yield return("write",i);
        }
    }
    internal SourceControllerProgram.Controller? EffectController(int sourceSite){
        if(EffectSteps is not null)for(int i=0;i<EffectSteps.Count;i++)
            if(EffectSteps[i].BeforeInstruction+i==sourceSite)return EffectSteps[i].Controller;
        return null;
    }
    internal static bool OwnEarlyCondition(System.Text.Json.JsonElement expr){
        var kind=expr.GetProperty("kind").GetString();var value=expr.GetProperty("value").GetString();
        return kind switch {
            "number"=>true,
            "rootvar"=>value is "var" or "fvar",
            "binary" or "group" or "unary"=>expr.GetProperty("args").EnumerateArray().All(OwnEarlyCondition),
            _=>false
        };
    }
    internal void Bind(SourceRootIntegerBank? native,SourceRootNeutralProgram? neutral) {
        if(native is null || neutral is null || neutral.State!=(OpeningHost?0:Target) || neutral.InitialAnimation!=FirstAnimation || !neutral.HasAnimation(FirstAnimation) ||
            neutral.Automatic.Length!=0 || neutral.PrefixCopies.Length!=0 || neutral.OpeningPalette is not null ||
            Writes.SelectMany(w=>w.Keys()).Except(native.Keys,StringComparer.Ordinal).Any() ||
            AnimationSteps?.Any(r=>!native.Slots.Contains(r.Slot) || !neutral.HasAnimation(r.Animation))==true)
            throw new ArgumentException("Unbound source root entry actor, native animation, owned writes or target.");
        if(neutral.NativeStandingTurn is {} turn && (!OpeningHost || neutral.State!=0 || !native.Keys.Contains(SourceRootIntegerBank.Key(turn.Slot))))
            throw new ArgumentException("Root standing Turn needs the explicit owned native opening and integer bank.");
        if(OpeningNeutral is {} intro &&
            (intro.State!=Target || !intro.HasFiniteSourceAirClock || !neutral.HasFiniteSourceAirClock ||
             intro.Automatic.Length!=0 || intro.PrefixCopies.Length!=0 || intro.OpeningPalette is not null ||
             !intro.HasAnimation(FirstAnimation) || AnimationSteps?.Any(r=>!intro.HasAnimation(r.Animation))==true ||
             intro.RootModeSlots.Any(key=>!native.Keys.Contains(key)) || !intro.AirIsContainedIn(neutral)))
            throw new ArgumentException("Distinct native opening state needs its own finite, shared authored AIR and root bank.");
        if(OpeningSuccessor is {} successor &&
            (!successor.HasFiniteSourceAirClock || successor.Automatic.Length!=0 || successor.PrefixCopies.Length!=0 ||
             successor.OpeningPalette is not null || successor.RootModeSlots.Any(key=>!native.Keys.Contains(key)) ||
             !OpeningNeutral!.AirIsContainedIn(successor) || !successor.AirIsContainedIn(neutral)))
            throw new ArgumentException("Opening successor needs all inherited source AIR, its own exact clock and native root bank.");
        if(OpeningBranches is {} branches){
            if(branches.ReadSlots.Any(slot=>!native.Keys.Contains(slot))||
               branches.Programs.Any(p=>!p.HasFiniteSourceAirClock||p.Automatic.Length!=0||p.PrefixCopies.Length!=0||
                    p.OpeningPalette is not null||p.RootModeSlots.Any(slot=>!native.Keys.Contains(slot))||
                    !OpeningNeutral!.AirIsContainedIn(p)||!p.AirIsContainedIn(neutral)))
                throw new ArgumentException("Native opening branch needs owned integer guards and all linked independent source AIR.");
        }

    }
}
public sealed partial class SourceObjectPlan
{
    internal SourceNativeRoundEntry? NativeEntry(int seat)=>_scopes.GetValueOrDefault(seat)?.RoundEntry;
    internal bool HasNativeEntries=>_scopes.Values.Any(s=>s.RoundEntry is not null);
    internal bool RequiresNativeOpeningHost=>_scopes.Values.Any(s=>s.RoundEntry?.OpeningHost==true);
    internal bool HasNativeEntryLife=>_scopes.Values.Any(s=>s.RoundEntry?.LifeSteps is not null);

    /// <summary>Bounded own-root zero/maximum LifeSet. Call only inside an admitted opening pass;
    /// array indices carry the native team-indexed outcome effects.</summary>
    public static void ApplyOpeningLife(FighterState[] roots,int seat,bool maximum,bool roundNoDamage=false){
        ArgumentNullException.ThrowIfNull(roots);
        if(roots.Length!=2 || seat is <0 or >1)throw new ArgumentException("Opening life requires exactly two ordinary roots.");
        foreach(var root in roots){root.Validate();(root.SourceEntryLife??throw new ArgumentException("Missing opening life domain.")).Validate(root.MaxHealth);}
        var f=roots[seat];var own=f.SourceEntryLife??throw new ArgumentException("Missing own opening life domain.");
        if(!own.KnockedOut && roundNoDamage)return;
        int life=maximum?f.MaxHealth:0,red=own.RedLife,other=seat^1;
        var opponent=roots[other].SourceEntryLife??throw new ArgumentException("Missing indexed opening life effects.");
        if(life==0){
            if(!own.KnockedOut)opponent=opponent with {WinType=6}; // own root, own idle source library
            red=0;
        }
        // This scoped domain proves the fresh native get-hit source is -2.
        if(seat!=(own.GetHitPlayerNo&1))opponent=opponent with {LastHitter=own.GetHitPlayerNo};
        if(!own.RedLifeEnabled)red=life;
        roots[seat]=f with {Health=life,SourceEntryLife=own with {RedLife=red}};
        roots[other]=roots[other] with {SourceEntryLife=opponent};
        // LifeShare has only this root as a recipient in the admitted ordinary 1v1 host.
        // LifeSet itself never sets KO; a restored positive root reaches the later KO pass.
    }
}
