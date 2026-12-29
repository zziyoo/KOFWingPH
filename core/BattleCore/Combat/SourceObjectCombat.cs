using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>One negative mask, or the proved legacy empty positive allow-set.</summary>
internal readonly record struct SourceOwnHitMask(int StateMask,int ClassMask,bool EmptyPositive=false)
{
    private static readonly string[] ClassOrder=["NA","SA","HA","NT","ST","HT","NP","SP","HP"];
    internal bool Excludes(string? livePosture,string? attribute)
    {
        int posture=livePosture switch {"S"=>1,"C"=>2,"A"=>4,_=>0};
        int attack=attribute is {Length:4} && (attribute[0] is 'S' or 'C' or 'A') && attribute[1]==','
            ? Array.IndexOf(ClassOrder,attribute[2..]) : -1;
        if(posture==0 || attack<0)throw new InvalidOperationException("Missing actual source attack posture or HitDef identity.");
        // Empty positive HitBy has no allowed posture/class pair. It is
        // distinct from an empty negative exclusion set.
        return EmptyPositive || (StateMask&posture)!=0 || (ClassMask&(1<<attack))!=0;
    }
}

public sealed class SourceNotHitBy
{
    public int Start { get; }
    public int Duration { get; }
    public string Postures { get; }
    public IReadOnlyList<string> Classes { get; }
    public SourceNotHitBy(int start,int duration,string postures,IEnumerable<string> classes)
    {
        var values=classes.Take(4).ToArray();
        if(start is <0 or >=3600 || duration is <1 or >3600 || start+duration>3600 ||
            string.IsNullOrEmpty(postures) || postures.Any(p=>!"SCA".Contains(p)) ||
            postures.Distinct().Count()!=postures.Length || values.Any(v=>v is not ("NA" or "SA" or "HA")) ||
            values.Distinct().Count()!=values.Length)throw new ArgumentException("Invalid bounded source NotHitBy slot.");
        Start=start;Duration=duration;Postures=postures;Classes=Array.AsReadOnly(values);
    }
    internal bool Excludes(int tick,string? livePosture,string? attr)
    {
        if(tick<Start || tick>=Start+Duration)return false;
        if(livePosture is not ("S" or "C" or "A") || attr is null)
            throw new InvalidOperationException("Missing actual source attack posture or HitDef identity.");
        return Postures.Contains(livePosture,StringComparison.Ordinal) || Classes.Contains(attr[2..]);
    }
}
/// <summary>One authored substate. FirstTick is the object's own absolute motion clock;
/// attack windows are relative to FirstTick, with time/facing never taken from a root move.</summary>
public sealed class SourceObjectCombatPhase
{
    public int FirstTick { get; }
    public int SourceState { get; }
    public int Animation { get; }
    public IReadOnlyList<FixedRect> Hurtboxes { get; }
    public IReadOnlyList<AttackDefinition> Attacks { get; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? SourceHitDefController { get; }

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceNotHitBy? SourceNotHitBy { get; }
    public SourceObjectCombatPhase(int firstTick,int sourceState,int animation,
        IReadOnlyList<FixedRect> hurtboxes,IReadOnlyList<AttackDefinition> attacks,int? sourceHitDefController=null,SourceNotHitBy? sourceNotHitBy=null)
    {
        if(firstTick is <0 or >3599 || sourceState<0 || animation<0 || hurtboxes.Count>16 || attacks.Count>16)
            throw new ArgumentException("Object phase exceeds the supported state, tick or box budget.");
        foreach(var box in hurtboxes)
            if(box.MinX>=box.MaxX || box.MinY>=box.MaxY)
                throw new ArgumentException("Source object requires explicit positive-area hurtboxes.");
        foreach(var attack in attacks)
        {
            if (attack is { ContactSegment: not 0 })
                throw new ArgumentException("Object attacks do not support contactSegment.", nameof(attacks));
            if(attack is null || attack.DynamicDamage is not null || attack.DynamicGuardDamage is not null ||
                attack.RetainedHitDef is not null || attack.DamageAfterPriorContact.HasValue ||
                attack.HitPriority.HasValue || attack.CounterHitBonus is not null)
                throw new ArgumentException("Object attacks currently require bounded static HitDef damage and native outcome data.");
        }
        SourceHitDefController=sourceHitDefController;SourceNotHitBy=sourceNotHitBy;
        FirstTick=firstTick;SourceState=sourceState;Animation=animation;
        Hurtboxes=Array.AsReadOnly(hurtboxes.ToArray());Attacks=Array.AsReadOnly(attacks.ToArray());
    }
}

/// <summary>One genuine local machine state, not an elapsed-lifetime combat phase.</summary>
public sealed class SourceObjectStateCombat
{
    public SourceObjectCombatPhase Phase {get;}
    public IReadOnlyList<IReadOnlyList<FixedRect>> Elements {get;}
    public SourceObjectStateCombat(SourceObjectCombatPhase phase,IEnumerable<IReadOnlyList<FixedRect>> elements)
    {
        var rows=elements.Take(129).Select(e=>(IReadOnlyList<FixedRect>)Array.AsReadOnly(e.Take(17).ToArray())).ToArray();
        if(phase.FirstTick!=0 || phase.Hurtboxes.Count!=0 || phase.SourceNotHitBy is not null || rows.Length is <1 or >128 ||
            rows.Any(e=>e.Count>16 || e.Any(b=>b.MinX>=b.MaxX || b.MinY>=b.MaxY)))
            throw new ArgumentException("Local combat state requires one proved AIR collision timeline.");
        Phase=phase;Elements=Array.AsReadOnly(rows);
    }
}

/// <summary>Narrow independent strike object, with an authored timed phase list and deterministic local motion.
/// Spawn X/velocity X follow spawn-facing; Y/velocity Y are world-up, gravity is a positive downward acceleration.</summary>
public sealed class SourceObjectCombatProfile
{
    public int MaxHealth { get; }
    public IReadOnlyList<SourceObjectCombatPhase> Phases { get; }
    public FixedPoint SpawnX { get; }
    public FixedPoint SpawnY { get; }
    public FixedPoint VelocityX { get; }
    public FixedPoint VelocityY { get; }
    public FixedPoint Gravity { get; }

    public SourceObjectCombatProfile(int maxHealth,IReadOnlyList<SourceObjectCombatPhase> phases,
        FixedPoint spawnX=default,FixedPoint spawnY=default,FixedPoint velocityX=default,
        FixedPoint velocityY=default,FixedPoint gravity=default)
    {
        if(maxHealth is <1 or >100_000 || phases.Count is <1 or >64 || phases.Any(x=>x is null) ||
            phases[0].FirstTick!=0 || phases.Zip(phases.Skip(1)).Any(p=>p.First.FirstTick>=p.Second.FirstTick) ||
            spawnX < -4096 || spawnX >4096 || spawnY <0 || spawnY>2048 ||
            velocityX < -256 || velocityX>256 || velocityY< -256 || velocityY>256 || gravity<0 || gravity>32)
            throw new ArgumentException("Invalid source object body, motion, or ordered combat phases.");
        if(phases.Count!=1 && phases.Any(p=>p.SourceNotHitBy!=null))
            throw new ArgumentException("Source NotHitBy currently needs a single bounded object state.");
        MaxHealth=maxHealth;Phases=Array.AsReadOnly(phases.ToArray());SpawnX=spawnX;SpawnY=spawnY;
        VelocityX=velocityX;VelocityY=velocityY;Gravity=gravity;
    }

    internal SourceObjectCombatPhase Phase(int tick) =>
        Phases.Last(p=>p.FirstTick<=Math.Max(0,tick));

    internal static ulong GroupBit(int group) => group==0 ? 1UL<<32 : 1UL<<(group-1);

    internal static FixedRect Place(FixedRect box,FixedPoint x,FixedPoint y,Facing facing) =>
        facing==Facing.Right ? new(x+box.MinX,x+box.MaxX,y+box.MinY,y+box.MaxY)
            : new(x-box.MaxX,x-box.MinX,y+box.MinY,y+box.MaxY);

    internal static FixedRect StrikeBox(AttackDefinition attack,FixedPoint x,FixedPoint y,Facing facing) =>
        FixedRect.FromCenter(x+(facing==Facing.Right?attack.OffsetForward:-attack.OffsetForward),
            y+attack.OffsetUp,attack.HalfWidth,attack.HalfHeight);

    internal static IEnumerable<(AttackDefinition Attack,FixedRect Box)> Strikes(SourceObjectInstance item,SourceObjectCombatPhase phase)
    {
        var body=item.Combat!.Value;
        if(body.Tick<0 || body.Health<=0)yield break;
        if(phase.SourceHitDefController is int site &&
            (item.Execution.ActiveHitDef!=site || item.Execution.EvaluatedHitDef is not {Fault:SourceHitDefFault.None}))
            yield break; // Never expose descriptor placeholders or faulted boxes to gameplay/debug views.
        int phaseTick=body.Tick-phase.FirstTick;
        foreach(var attack in phase.Attacks)
            if(phaseTick>=attack.FirstActiveFrame && phaseTick<=attack.LastActiveFrame)
                yield return(attack,StrikeBox(attack,body.X,body.Y,item.Facing));
    }
}

/// <summary>Read-only data for the renderer. Exact authored state and animation timeline, world pose and boxes.</summary>
public sealed record SourceObjectPose(int InstanceId,int OwnerSeat,string DefinitionId,int SourceState,
    int Animation,int AnimationTick,Facing Facing,FixedPoint X,FixedPoint Y,int Health,
    int HitstopRemaining,IReadOnlyList<FixedRect> AttackBoxes,IReadOnlyList<FixedRect> HurtBoxes)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceBirthPalette? BirthPalette { get; init; }
}
