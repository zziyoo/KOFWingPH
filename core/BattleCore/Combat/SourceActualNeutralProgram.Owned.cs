using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Measurements of controllers actually visited and trigger fields actually read.
/// Velocity is sampled before the positive StateDef applies any entry reset.</summary>
public readonly record struct SourceOwnedSchedule(int Seat,int PreparedState,int PreparedTime,uint PriorVelocity,
    int MinusThree,int MinusTwo,int MinusOne,int GuardFields,int Effects,int RandomSite,int RandomValue,
    int DisplayVisits=0,int DisplayFired=0,int DisplaySlot=-1,bool Newborn=false);

public sealed partial class SourceActualNeutralProgram
{
    // Admission pins only. No character name or source line chooses a trigger,
    // an animation, a transfer or a global write.
    internal const string OwnedDigest = "2F5610133A1D2C04889B7D1BE5A9225AC9F9B3FC21C7FF8CFB20CB373D1B0F9A";
    private readonly SourceOwnedCommonMotionProgram? _ownedMotion;
    private readonly SourceOwnedDisplay? _display;
    internal bool HasOwnedRoot => _ownedMotion!=null;

    public static SourceActualNeutralProgram ParseOwned(byte[] root, byte[] motion)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(motion);
        string digest = Convert.ToHexString(SHA256.HashData(root));
        if(digest!=OwnedDigest) throw new ArgumentException("Unproved global source product.");
        using var document = JsonDocument.Parse(root);
        var d = document.RootElement;
        if(d.GetProperty("motionSha256").GetString()!=Convert.ToHexString(SHA256.HashData(motion)).ToLowerInvariant())
            throw new ArgumentException("Foreign common state library.");
        return new(d, SourceOwnedCommonMotionProgram.Parse(motion),digest);
    }

    private SourceActualNeutralProgram(JsonElement d,SourceOwnedCommonMotionProgram motion,string digest)
    {
        _owner=digest;
        _archiveSha256=d.GetProperty("archiveSha256").GetString()!;
        _ownedMotion=motion;
        _display=new(d.GetProperty("display"));
        var carrier=d.GetProperty("carrier");
        SourceLife=carrier.GetProperty("life").GetInt32();
        SourceFront=carrier.GetProperty("front").GetInt32();
        SourceBack=carrier.GetProperty("back").GetInt32();
        var commands=d.GetProperty("commands").EnumerateArray().ToArray();
        _commands=commands.Select(c=>c.GetProperty("name").GetString()!).ToHashSet(StringComparer.Ordinal);
        int Window(string role)=>int.Parse(commands.Single(c=>c.GetProperty("role").GetString()==role)
            .GetProperty("time").GetString()!,System.Globalization.CultureInfo.InvariantCulture);
        ForwardTapWindow=Window("FF");
        BackTapWindow=Window("BB");
        HasHorizontalInputProof=true;
        foreach(var row in d.GetProperty("states").EnumerateArray())
            _states.Add(row.GetProperty("state").GetInt32(),row.GetProperty("controllers").Clone());
    }

    private sealed record OwnedOpponent(SourceActualNeutralProgram Source,float Left,float Right,Action<int,int> Spawn);

    // Only idle players (4) and their independent idle display helpers (2)
    // are admitted. The two roots have increasing IDs, and all helpers are
    // born once in that same order. A helper ID is local to its creator.
    private readonly record struct OwnedSlot(int Seat,int Helper=0,bool Newborn=false)
    {
        public int Priority=>Helper==0?4:2;
    }

    // Both actors run the existing actionPrepare, global scheduler and shared
    // random stream. Passive children run after both roots, even on birth.
    internal static SourceActualNeutralStep StepOwnedPair(SourceActualNeutralProgram first,
        SourceActualNeutralProgram second,SourceActualNeutralPair pair,string[] one,string[] two,StageDefinition stage,
        out IReadOnlyList<SourceOwnedSchedule>? observations)
    {
        bool mixed=!ReferenceEquals(first,second);
        if(mixed)RequireMixedNeutralOwners(first,second);
        if(pair.Frame<0 || pair.Frame>=(mixed?112:600) || pair.P1.Facing!=1 || pair.P2.Facing!=-1 ||
           !first.HasOwnedRoot && !second.HasOwnedRoot || first.HasNormalAttack || second.HasNormalAttack)
            throw new ArgumentException("Unproved owned horizontal duel.");
        float left=F(SourceFloat32.FromFixed(stage.MinX)),right=F(SourceFloat32.FromFixed(stage.MaxX));
        var x=one.ToHashSet(StringComparer.Ordinal);
        var y=two.ToHashSet(StringComparer.Ordinal);
        void Check(SourceActualNeutralProgram program,SourceActualNeutralFrame f,HashSet<string> cmd)
        {
            program.Validate(f);
            if(f.Time>pair.Frame || f.State is not (0 or 20) || f.Hit!=null || f.Attack!=null ||
                f.Session!=null || f.Power!=0 || f.ContactFreeze!=0 ||
                program.HasQuietSource && (pair.Frame<2 && cmd.Count!=0 || f.Variables[22]!=(pair.Frame>=2?program.SourceLife:0)) ||
                cmd.Any(s=>s is not ("holdfwd" or "holdback") && !(program.HasOwnedRoot && s is "fwd" or "back")))
                throw new ArgumentException("Unproved owned duel input, state or opponent.");
            if(f.Owned is {} state)program._ownedMotion!.ValidateCommitted(f,state.DirectionAge);
        }
        Check(first,pair.P1,x);
        Check(second,pair.P2,y);
        var queue=new List<OwnedSlot>(4){new(0),new(1)};
        if(pair.P1.Owned is {HelperId:>0} h1)queue.Add(new(0,h1.HelperId));
        if(pair.P2.Owned is {HelperId:>0} h2)queue.Add(new(1,h2.HelperId));
        queue.Sort((s,t)=>s.Priority!=t.Priority?t.Priority.CompareTo(s.Priority):s.Seat.CompareTo(t.Seat));
        var a=pair.P1;
        var b=pair.P2;
        void PrepareChild(OwnedSlot slot)
        {
            // A passive, unpaused child has no key-controlled transitions.
            // A new one is prepared by helperInit, outside the initial pass.
            var display=(slot.Seat==0?first:second)._display;
            var child=(slot.Seat==0?pair.P1:pair.P2).Owned;
            if(display==null || child==null || slot.Helper!=display.State ||
               (slot.Newborn ? child.HelperId!=0 || child.Ticks!=0 :
                   child.HelperId!=slot.Helper || child.HelperTime!=pair.Frame || child.HelperTime==0))
                throw new ArgumentException("Unproved passive action slot.");
        }
        foreach(var slot in queue)
        {
            if(slot.Helper!=0)PrepareChild(slot);
            else if(slot.Seat==0)a=first.Prepare(a,x);
            else b=second.Prepare(b,y);
        }
        void Spawn(int seat,int id)
        {
            if(queue.Any(s=>s.Helper!=0 && s.Seat==seat))
                throw new ArgumentException("Duplicate passive action slot.");
            var slot=new OwnedSlot(seat,id,true);
            queue.Add(slot);
            PrepareChild(slot);
        }
        var trace=new ActualRunTrace{owned=[]};
        var random=new SourceRandomFrame(pair.Random);
        var oa=new OwnedOpponent(first,left,right,Spawn);
        var ob=new OwnedOpponent(second,left,right,Spawn);
        // Re-read Count on every turn. Appended children act after all
        // already scheduled actors without re-sorting or waiting a tick.
        for(int i=0;i<queue.Count;i++)
        {
            var slot=queue[i];
            if(slot.Seat==0)
                a=slot.Helper==0?first.ActRoot(a,b,x,0,pair.Frame,null,second.SourceFront,random,trace,ownedOpponent:ob)
                    :first.RunDisplay(a,slot,i,trace);
            else
                b=slot.Helper==0?second.ActRoot(b,a,y,1,pair.Frame,null,first.SourceFront,random,trace,ownedOpponent:oa)
                    :second.RunDisplay(b,slot,i,trace);
        }
        first.Validate(a);
        second.Validate(b);
        observations=trace.owned.AsReadOnly();
        return new(new(a,b,random.State,pair.Frame+1),trace.sites,trace.reads,trace.writes,trace.draws,
            (a.State!=pair.P1.State?1:0)+(b.State!=pair.P2.State?1:0),trace.animWrites)
            {Requests=trace.requests.AsReadOnly()};
    }

    private SourceActualNeutralFrame RunDisplay(SourceActualNeutralFrame f,OwnedSlot slot,int position,ActualRunTrace trace)
    {
        int seat=slot.Seat;
        if(f.Owned is not {} o || o.HelperId!=slot.Helper ||
           (o.HelperTime==0)!=slot.Newborn || slot.Newborn!=(o.DisplayIds.Count==0))
            throw new ArgumentException("Lost display ownership.");
        var ids=_display!.Step(seat,o.DisplayIds.ToArray(),f.Variables.ToArray(),f.Power,
            (line,kind,x,y,z,w)=>trace.requests.Add(new(seat,o.HelperId,line,"aux") {Aux=new(kind,line,x,y,z,w)}),
            out int visits,out int fired);
        int index=trace.owned!.FindIndex(row=>row.Seat==seat);
        trace.owned[index]=trace.owned[index] with{DisplayVisits=visits,DisplayFired=fired,
            DisplaySlot=position,Newborn=slot.Newborn};
        return f with{Owned=o with{HelperTime=o.HelperTime+1,DisplayIds=Array.AsReadOnly(ids),
            OtherDraws=checked(o.OtherDraws+trace.draws-1)}};
    }

    // All mutable fields belong to one speculative actor pass. No cache or
    // request is published if a later guard, controller or boundary fails.
    private sealed class OwnedPass(SourceActualNeutralProgram program,SourceActualNeutralFrame actor,SourceActualNeutralFrame opponent,
        OwnedOpponent? other,int seat,int frame,ActualRunTrace trace)
    {
        private readonly OwnedOpponent _other=other??throw new ArgumentException("Missing source opponent.");
        private readonly int _draws=trace.draws;
        private int _helper=actor.Owned!.HelperId;
        private bool _airGuard,_juggle,_defenseOnHit;
        private uint _float1,_defense;
        private int _minusThree,_minusTwo,_minusOne,_guards,_effects,_randomSite,_randomValue;
        internal void ObserveGuard()=>_guards++;
        internal void ObserveDraw(int site,int value)=>(_randomSite,_randomValue)=(site,value);
        internal void ObserveSite(int state)
        {
            switch(state)
            {
                case -3 when _minusTwo==0 && _minusOne==0:_minusThree++;break;
                case -2 when _minusThree>0 && _minusOne==0:_minusTwo++;break;
                case -1 when _minusTwo>0:_minusOne++;break;
                default:throw new ArgumentException("Unproved owned root run order.");
            }
        }

        private static float Number(object v)=>v is float n && float.IsFinite(n)?n:
            throw new ArgumentException("Unproved numeric global operand.");

        internal object? Resolve(string kind,string key,JsonElement args,Func<JsonElement,object> eval)
        {
            if(kind=="symbol")
                return key switch
                {
                    "life"=>(float)program.SourceLife,
                    "roundsexisted" or "hitpausetime" or "winko" or "inguarddist" or "numtarget"=>0f,
                    "palno" or "numenemy"=>1f,
                    "teamside"=>(float)(seat+1),
                    "gametime"=>(float)frame,
                    "teammode"=>"single","turns"=>"turns",
                    _=>null
                };
            if(kind=="call")
            {
                if(key=="numhelper")return Number(eval(args[0]))==_helper && _helper!=0?1f:0f;
                if(key=="gethitvar" && args[0].GetProperty("value").GetString()=="damage")return 0f;
            }
            if(kind=="redirect" && args[0].GetProperty("kind").GetString()=="call" &&
                args[0].GetProperty("value").GetString()=="enemynear" &&
                Number(eval(args[0].GetProperty("args")[0]))==0 && args[1].GetProperty("kind").GetString()=="symbol")
                return args[1].GetProperty("value").GetString() switch
                {
                    "life"=>(float)_other.Source.SourceLife,"ctrl"=>1f,"facing"=>(float)opponent.Facing,
                    "statetype"=>"S","movetype"=>"I",
                    "backedgebodydist"=>(float)(int)(opponent.Facing==1?
                        F(opponent.PositionX)-_other.Left:_other.Right-F(opponent.PositionX)),
                    _=>throw new ArgumentException("Reached unproved enemy redirect.")
                };
            // An out-of-range legacy AnimElemTime is undefined. The compiled
            // comparison yields false, including on the eager side of &&.
            if(kind=="legacy-animelem" && Number(eval(args[0]))>program._ownedMotion!.Elements(actor.Animation))
                return 0f;
            return null;
        }

        internal void Apply(int state,int line,string kind,JsonElement effect,int[] bank,Func<JsonElement,object> eval)
        {
            void Aux(string name,int x)=>trace.requests.Add(new(seat,state,line,"aux"){Aux=new(name,line,x,0,0,0)});
            float Value()=>Number(eval(effect.GetProperty("expression")));
            if(kind=="null")return;
            _effects++;
            switch(kind)
            {
                case "assertspecial":
                    switch(effect.GetProperty("flag").GetString())
                    {
                        case "noairguard":_airGuard=true;return;
                        case "nojugglecheck":_juggle=true;return;
                        default:throw new ArgumentException("Unproved assertion.");
                    }
                case "defencemulset":
                    float multiplier=Value();
                    if(multiplier!=1)throw new ArgumentException("Unproved defence transition.");
                    // Legacy CNS defaults to reciprocal and onHit=true.
                    _defense=Bits(1f/multiplier);
                    _defenseOnHit=true;
                    return;
                case "varset":
                    int slot=effect.GetProperty("slot").GetInt32();
                    float v=Value();
                    if(effect.GetProperty("bank").GetString()=="fvar" && slot==1)_float1=Bits(v);
                    else if(effect.GetProperty("bank").GetString()=="var" && slot is 8 or 9 && v==MathF.Truncate(v))
                        bank[slot]=checked((int)v);
                    else throw new ArgumentException("Unproved mode or bank transition.");
                    trace.writes++;return;
                case "stopsnd":Aux(kind,effect.GetProperty("channel").GetInt32());return;
                case "helper":
                    if(_helper!=0 || frame!=0 || effect.GetProperty("keyCtrl").GetBoolean())
                        throw new ArgumentException("Unproved helper life or authority.");
                    _helper=effect.GetProperty("id").GetInt32();
                    _other.Spawn(seat,_helper);
                    Aux(kind,_helper);return;
                default:throw new ArgumentException("Unlinked owned global effect.");
            }
        }

        internal SourceActualNeutralFrame Finish(SourceOwnedCommonMotionProgram motion,SourceActualNeutralFrame f,
            HashSet<string> commands)
        {
            if(trace.draws-_draws!=1 || f.Owned!.Ticks!=frame)
                throw new ArgumentException("Global random or time drift.");
            trace.owned!.Add(new(seat,f.State,f.Time,f.VelocityX,_minusThree,_minusTwo,_minusOne,
                _guards,_effects,_randomSite,_randomValue));
            int dir=commands.Contains("holdfwd")?1:commands.Contains("holdback")?-1:0;
            var step=motion.StepPrepared(new(motion.Owner,f.State,f.Time,f.Animation,f.AirTime,
                f.Facing,f.PositionX,f.VelocityX,f.Variables[10],f.Variables[30]),dir);
            if(step.AfterImageTicks!=0 || step.ImmunityTicks!=0)
                throw new ArgumentException("Unlinked owned motion request.");
            var m=step.After;
            bool changed=m.Animation!=f.Animation;
            if(changed)trace.animWrites++;
            var committed=new SourceOwnedGlobalState(frame+1,_float1,_defense,_defenseOnHit,_airGuard,_juggle,
                _helper,f.Owned.HelperTime,f.Owned.DisplayIds,changed?1:f.Owned.DirectionAge+1,
                ((f.Owned.RecentDirections<<2)&0xffffffu)|(dir==0?0u:dir==1?1u:2u),f.Owned.OtherDraws);
            return f with{Time=m.Time,Animation=m.Animation,AirTime=m.AirTime,
                PositionX=m.PositionX,VelocityX=m.VelocityX,Owned=committed};
        }
    }
}
