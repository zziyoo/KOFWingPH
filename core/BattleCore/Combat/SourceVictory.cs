using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// Source-owned positive victory bodies and normal-mode gauge. The match
/// scheduler owns the initial SelfState, global controllers, helper slots
/// and round transition. AIR ages and the shared RNG remain in snapshots.
/// </summary>
internal sealed class SourceVictory
{
    internal const string Digest="F343AC6C6E1BA7C731C1609F9C1EE0F10918F8909665CFA069E4308DB64C17DD";
    private readonly Dictionary<int,JsonElement> _bodies=new();
    private readonly Dictionary<int,Air> _air=new();
    private readonly SourceOwnedDisplay _display;
    private readonly Dictionary<(int Seat,int Stocks),int[]> _ids=new();
    private readonly int _slot;
    internal string ArchiveSha256 {get;}
    internal int HoldTicks {get;}
    internal int MeterLine {get;}
    internal int MeterState=>_display.State;

    private static int Int(JsonElement obj,string key)=>obj.GetProperty(key).GetInt32();

    private sealed class Air
    {
        internal readonly int[] Starts;
        internal readonly int Total, PreLoop;
        internal Air(JsonElement row)
        {
            int[] times=row.GetProperty("durations").Deserialize<int[]>()!;
            if (times.Length==0 || times.Length!=row.GetProperty("frames").GetArrayLength())
                throw new ArgumentException("Missing win AIR frames.");
            Starts=new int[times.Length];
            for (int i=1;i<times.Length;i++) Starts[i]=checked(Starts[i-1]+times[i-1]);
            var marker=row.GetProperty("loop");
            PreLoop=marker.ValueKind==JsonValueKind.Null ? 0 : Starts[marker.GetInt32()];
            Total=times[^1]==-1 ? -1 : times.Sum();
        }

        // anim.go Animation.Action wraps only after the total-time boundary.
        // A held last frame leaves curtime increasing with totaltime = -1.
        internal int Clock(int tick)
        {
            if (tick<0 || tick==int.MaxValue) throw new ArgumentException("Unproved victory AIR age.");
            return Total<0 || tick<=Total ? tick : PreLoop+1+(tick-Total-1)%(Total-PreLoop);
        }

        internal int Element(int tick)
        {
            int t=Clock(tick);
            if (t==Total) t=PreLoop;
            return Array.FindLastIndex(Starts,n=>n<=t)+1;
        }
    }

    internal SourceVictory(byte[] wire)
    {
        if (wire==null || Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unknown victory product.");
        using var source=JsonDocument.Parse(wire);
        var d=source.RootElement;
        ArchiveSha256=d.GetProperty("resources").GetProperty("archiveSha256").GetString()!;
        foreach (var row in d.GetProperty("actions").EnumerateArray())
            _air.Add(Int(row,"action"),new Air(row));
        foreach (var body in d.GetProperty("bodies").EnumerateArray())
            _bodies.Add(Int(body,"state"),body.Clone());
        HoldTicks=1+_bodies.Values.SelectMany(b=>b.GetProperty("controllers").EnumerateArray())
            .Where(c=>c.GetProperty("kind").GetString()=="assertspecial")
            .Select(c=>int.Parse(c.GetProperty("guard").GetProperty("args")[2].GetProperty("value").GetString()!,
                CultureInfo.InvariantCulture)).Distinct().Single();
        _slot=Int(_bodies[180].GetProperty("controllers")[0].GetProperty("effect"),"slot");
        _display=new(d.GetProperty("display"));
        var birth=d.GetProperty("birth");
        MeterLine=Int(birth,"line");
        if (Int(birth.GetProperty("effect"),"state")!=MeterState)
            throw new ArgumentException("Unbound victory meter.");
        // Derive each reachable committed set through the same 69 ordered
        // controllers, including retirement and a fresh post-reset display.
        int[] bank=new int[60];
        for (int seat=0;seat<2;seat++)
        {
            int[] prior=[];
            for (int stocks=0;stocks<3;stocks++)
            {
                int power=stocks*1000;
                var ids=_display.RunMatch(seat,prior,bank,power,2,0,null,out _,out _);
                if (ids.Length!=2+stocks ||
                    !ids.SequenceEqual(_display.RunMatch(seat,[],bank,power,2,0,null,out _,out _)) ||
                    !ids.SequenceEqual(_display.RunMatch(seat,ids,bank,power+999,2,200,null,out _,out _)) ||
                    _display.RunMatch(seat,ids,bank,power,3,200,null,out _,out _).Length!=0)
                    throw new ArgumentException("Unverified meter lifetime.");
                _ids.Add((seat,stocks),ids);
                prior=ids;
            }
        }
    }

    private Air Track(int animation)=>_air.TryGetValue(animation,out var a)?a:
        throw new ArgumentException("Unknown win AIR.");
    internal int CurTime(int animation,int tick)=>Track(animation).Clock(tick);
    internal int AnimTime(int animation,int tick)=>CurTime(animation,tick)-Track(animation).Total;
    internal int Elements(int animation)=>Track(animation).Starts.Length;
    internal int ElementTime(int animation,int tick,int element)
    {
        var a=Track(animation);
        if (element<1 || element>a.Starts.Length) throw new ArgumentException("Unknown win element.");
        return a.Clock(tick)-a.Starts[element-1];
    }
    internal int CurrentElement(int animation,int tick)=>Track(animation).Element(tick);
    internal int DrawElement(int animation,int tick)=>tick>0 ? Track(animation).Element(tick-1) :
        throw new ArgumentException("Uncommitted win draw.");

    private int Eval(JsonElement e,SourceActualNeutralFrame f)
    {
        string op=e.GetProperty("value").GetString()!;
        var args=e.GetProperty("args");
        int A(int i)=>Eval(args[i],f);
        return e.GetProperty("kind").GetString() switch
        {
            "number"=>int.Parse(op,CultureInfo.InvariantCulture),
            "symbol" when op=="time"=>f.Time,
            "call" when op=="var" && A(0)==_slot=>f.Variables[_slot],
            "binary" when op=="+"=>checked(A(0)+A(1)),
            "binary" when op=="="=>A(0)==A(1)?1:0,
            "interval" when op=="=[]"=>A(0)>=A(1) && A(0)<=A(2)?1:0,
            "legacy-animelem" when op=="="=>ElementTime(f.Animation,f.AirTime,A(0))==A(1)?1:0,
            _=>throw new ArgumentException("Unproved victory operand.")
        };
    }

    internal void Validate(SourceActualNeutralFrame f)
    {
        if (f.Facing is not (-1 or 1) || f.Variables.Count!=60 || f.Time<0 ||
            f.Attack!=null || f.Hit!=null || f.ContactFreeze!=0 ||
            (f.State==180 ? f.Time!=0 :
                f.State is not (181 or 182) || f.PreviousState!=180 || f.State!=181+f.Variables[_slot] ||
                f.Animation!=f.State-1 || f.Time==0 || f.AirTime!=f.Time || f.VelocityX!=0))
            throw new ArgumentException("Unproved victory root or animation.");
    }

    // Return the paired RoundNotOver and NoBarDisplay assertion for this
    // tick. The parent clears transient flags before the next action.
    internal bool Step(ref SourceActualNeutralFrame f,int seat,SourceRandomFrame rng,List<SourceActualRequest> requests)
    {
        if (seat is not (0 or 1)) throw new ArgumentException("Invalid victory seat.");
        ArgumentNullException.ThrowIfNull(rng);
        ArgumentNullException.ThrowIfNull(requests);
        Validate(f);
        bool asserted=false;
        for (int pass=0;pass<2;pass++)
        {
            bool changed=false;
            foreach (var c in _bodies[f.State].GetProperty("controllers").EnumerateArray())
            {
                if (Eval(c.GetProperty("guard"),f)==0) continue;
                var e=c.GetProperty("effect");
                int line=Int(c,"line");
                switch (c.GetProperty("kind").GetString())
                {
                    case "varrandom":
                        int[] bank=f.Variables.ToArray();
                        bank[Int(e,"slot")]=rng.NextRange(Int(e,"low"),Int(e,"high"));
                        f=f with {Variables=Array.AsReadOnly(bank)};
                        break;
                    case "changestate":
                        int target=Eval(e.GetProperty("target"),f);
                        if (f.State!=180 || target is not (181 or 182))
                            throw new ArgumentException("Unlinked victory route.");
                        var header=_bodies[target].GetProperty("header");
                        if (header.GetProperty("ctrl").GetString()!="0" || header.GetProperty("velset").GetString()!="0,0")
                            throw new ArgumentException("Unproved win header.");
                        var animation=int.Parse(header.GetProperty("anim").GetString()!,CultureInfo.InvariantCulture);
                        f=f with {PreviousState=f.State,State=target,Time=0,Animation=animation,AirTime=0,VelocityX=0};
                        changed=true;
                        break;
                    case "playsnd":
                        requests.Add(new(seat,f.State,line,"sound",Int(e,"group"),Int(e,"sample"),Int(e,"channel")));
                        break;
                    case "assertspecial":
                        asserted=e.GetProperty("roundNotOver").GetBoolean();
                        if (e.GetProperty("hideBar").GetBoolean()!=asserted)
                            throw new ArgumentException("Independent victory assertions require a host link.");
                        requests.Add(new(seat,f.State,line,"aux"){Aux=new("roundnotover",line,asserted?1:0,asserted?1:0,0,0)});
                        break;
                    default: throw new ArgumentException("Unhandled victory controller.");
                }
                if (changed) break;
            }
            if (changed) continue;
            if (f.State==180) throw new ArgumentException("Missing victory selector.");
            f=f with {Time=checked(f.Time+1), AirTime=checked(f.AirTime+1)};
            return asserted;
        }
        throw new ArgumentException("Victory transfer loop.");
    }

    private static void CheckDisplay(int seat,int power,int phase,int rootState)
    {
        if (seat is not (0 or 1) || power is <0 or >=3000 || phase is <0 or >4 ||
            rootState is <0 or 900 or 950)
            throw new ArgumentException("Unproved match gauge domain.");
    }

    internal void ValidateDisplay(int seat,IReadOnlyList<int> ids,int power,int phase,int rootState)
    {
        CheckDisplay(seat,power,phase,rootState);
        if (ids==null || (phase==2 ? !ids.SequenceEqual(_ids[(seat,power/1000)]) : ids.Count!=0))
            throw new ArgumentException("Committed match gauge drift.");
    }

    internal int[] StepDisplay(int seat,int[] prior,int[] bank,int power,int roundState,int rootState,
        Action<int,string,int,int,int,int> request,out int visits,out int fired)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckDisplay(seat,power,roundState,rootState);
        // A post-payment tick can still carry the preceding stock count.
        // An empty set is legal after the host retires and recreates 8000.
        if (prior==null || prior.Length!=0 && (roundState<2 || prior.Length is <2 or >4 ||
            prior.Length-2>power/1000 || !prior.SequenceEqual(_ids[(seat,prior.Length-2)])))
            throw new ArgumentException("Unproved prior display ownership or stocks.");
        var result=_display.RunMatch(seat,prior,bank,power,roundState,rootState,request,out visits,out fired);
        ValidateDisplay(seat,result,power,roundState,rootState);
        return result;
    }
}
