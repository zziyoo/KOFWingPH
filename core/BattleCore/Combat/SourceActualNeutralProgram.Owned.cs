using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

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

    private sealed record OwnedOpponent(SourceActualNeutralProgram Source,float Left,float Right);

    // Both actors run the existing actionPrepare, global scheduler and shared
    // random stream. Passive children run after both roots, even on birth.
    internal static SourceActualNeutralStep StepOwnedPair(SourceActualNeutralProgram first,
        SourceActualNeutralProgram second,SourceActualNeutralPair pair,string[] one,string[] two,StageDefinition stage)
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
        var a=first.Prepare(pair.P1,x);
        var b=second.Prepare(pair.P2,y);
        var trace=new ActualRunTrace();
        var random=new SourceRandomFrame(pair.Random);
        var oa=new OwnedOpponent(first,left,right);
        var ob=new OwnedOpponent(second,left,right);
        a=first.ActRoot(a,b,x,0,pair.Frame,null,second.SourceFront,random,trace,ownedOpponent:ob);
        b=second.ActRoot(b,a,y,1,pair.Frame,null,first.SourceFront,random,trace,ownedOpponent:oa);
        a=first.RunDisplay(a,0,trace);
        b=second.RunDisplay(b,1,trace);
        first.Validate(a);
        second.Validate(b);
        return new(new(a,b,random.State,pair.Frame+1),trace.sites,trace.reads,trace.writes,trace.draws,
            (a.State!=pair.P1.State?1:0)+(b.State!=pair.P2.State?1:0),trace.animWrites)
            {Requests=trace.requests.AsReadOnly()};
    }

    private SourceActualNeutralFrame RunDisplay(SourceActualNeutralFrame f,int seat,ActualRunTrace trace)
    {
        if(f.Owned is not {} o)return f;
        if(o.HelperId==0 || (o.HelperTime==0)!=(o.DisplayIds.Count==0))
            throw new ArgumentException("Lost display ownership.");
        var ids=_display!.Step(seat,o.DisplayIds.ToArray(),f.Variables.ToArray(),f.Power,
            (line,kind,x,y,z,w)=>trace.requests.Add(new(seat,o.HelperId,line,"aux") {Aux=new(kind,line,x,y,z,w)}));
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
        private bool _airGuard,_juggle;
        private uint _float1,_defense;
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
            switch(kind)
            {
                case "null":return;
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
                    _defense=Bits(1f/multiplier);return;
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
                    Aux(kind,_helper);return;
                default:throw new ArgumentException("Unlinked owned global effect.");
            }
        }

        internal SourceActualNeutralFrame Finish(SourceOwnedCommonMotionProgram motion,SourceActualNeutralFrame f,
            HashSet<string> commands)
        {
            if(trace.draws-_draws!=1 || f.Owned!.Ticks!=frame)
                throw new ArgumentException("Global random or time drift.");
            int dir=commands.Contains("holdfwd")?1:commands.Contains("holdback")?-1:0;
            var step=motion.StepPrepared(new(motion.Owner,f.State,f.Time,f.Animation,f.AirTime,
                f.Facing,f.PositionX,f.VelocityX,f.Variables[10],f.Variables[30]),dir);
            if(step.AfterImageTicks!=0 || step.ImmunityTicks!=0)
                throw new ArgumentException("Unlinked owned motion request.");
            var m=step.After;
            bool changed=m.Animation!=f.Animation;
            if(changed)trace.animWrites++;
            var committed=new SourceOwnedGlobalState(frame+1,_float1,_defense,_airGuard,_juggle,
                _helper,f.Owned.HelperTime,f.Owned.DisplayIds,changed?1:f.Owned.DirectionAge+1,
                ((f.Owned.RecentDirections<<2)&0xffffffu)|(dir==0?0u:dir==1?1u:2u),f.Owned.OtherDraws);
            return f with{Time=m.Time,Animation=m.Animation,AirTime=m.AirTime,
                PositionX=m.PositionX,VelocityX=m.VelocityX,Owned=committed};
        }
    }
}
