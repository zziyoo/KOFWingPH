using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>
/// The match scheduler grants state 180 after recovery and owns phase,
/// command history and global controllers. Only a released input buffer
/// and an actual draw selecting the linked pose may commit.
/// </summary>
internal sealed class SourcePeerVictory
{
    internal const string Digest="1BBB7978A71F5F9FE1B833BF5ED7AC9C518B11B7F4CECEA56590319826EF204F";
    private readonly Dictionary<int,JsonElement> _bodies=new();
    private readonly HashSet<string> _commands;
    private readonly int[] _starts;
    private readonly int _slot;
    internal string ArchiveSha256 {get;}
    internal int HoldTicks {get;}

    private static int Int(JsonElement obj,string key)=>obj.GetProperty(key).GetInt32();
    private static int Number(JsonElement node)=>int.Parse(node.GetProperty("value").GetString()!,
        CultureInfo.InvariantCulture);

    internal SourcePeerVictory(byte[] wire)
    {
        if(wire==null || Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unknown peer victory product.");
        using var source=JsonDocument.Parse(wire);
        var doc=source.RootElement;
        ArchiveSha256=doc.GetProperty("resources").GetProperty("archiveSha256").GetString()!;
        foreach(var body in doc.GetProperty("bodies").EnumerateArray())
            _bodies.Add(Int(body,"state"),body.Clone());
        _commands=doc.GetProperty("commands").GetProperty("keys").EnumerateObject()
            .Select(k=>k.Name).ToHashSet(StringComparer.Ordinal);
        _slot=Int(_bodies[180].GetProperty("controllers")[0].GetProperty("effect"),"slot");
        var flag=_bodies[184].GetProperty("controllers").EnumerateArray()
            .Single(c=>c.GetProperty("kind").GetString()=="assertspecial");
        HoldTicks=checked(1+Number(flag.GetProperty("guard").GetProperty("args")[2]));
        var air=doc.GetProperty("actions").EnumerateArray().Single(a=>Int(a,"action")==184);
        int[] times=air.GetProperty("durations").Deserialize<int[]>()!;
        if(times.Length!=air.GetProperty("frames").GetArrayLength() || times[^1]!=-1 ||
            air.GetProperty("loop").ValueKind!=JsonValueKind.Null)
            throw new ArgumentException("Unsupported peer victory AIR.");
        _starts=new int[times.Length];
        for(int i=1;i<times.Length;i++) _starts[i]=checked(_starts[i-1]+times[i-1]);
    }

    // AIR 184 holds its final element indefinitely. Its total time is -1
    // while the action clock continues advancing on every committed tick.
    internal int Elements(int animation)=>animation==184 ? _starts.Length :
        throw new ArgumentException("Unknown peer victory action.");
    internal int CurTime(int animation,int tick)=>animation==184 && tick>=0 && tick<int.MaxValue ? tick :
        throw new ArgumentException("Unproved peer victory clock.");
    internal int AnimTime(int animation,int tick)=>checked(CurTime(animation,tick)+1);
    internal int ElementTime(int animation,int tick,int element)=>element>=1 && element<=Elements(animation)
        ? CurTime(animation,tick)-_starts[element-1] : throw new ArgumentException("Unknown peer victory element.");
    internal int CurrentElement(int animation,int tick)
    {
        int age=CurTime(animation,tick);
        return Array.FindLastIndex(_starts,start=>start<=age)+1;
    }
    internal int DrawElement(int animation,int tick)=>tick>0 ? CurrentElement(animation,tick-1) :
        throw new ArgumentException("Uncommitted peer victory draw.");

    internal void Validate(SourceActualNeutralFrame f)
    {
        if(f.Facing is not (-1 or 1) || f.Variables.Count!=60 || f.Attack!=null || f.Hit!=null ||
           f.ContactFreeze!=0 || f.VelocityX!=0 ||
           (f.State==180 ? f.PreviousState!=0 || f.Time!=0 || f.Animation!=0 :
             f.State!=184 || f.PreviousState!=180 || f.Animation!=184 || f.Variables[_slot]!=3 ||
             f.Time<=0 || f.Time!=f.AirTime || f.Time==int.MaxValue))
            throw new ArgumentException("Unproved peer victory cursor.");
    }

    private int Eval(JsonElement node,SourceActualNeutralFrame f,IReadOnlySet<string>? commands)
    {
        string op=node.GetProperty("value").GetString()!;
        var args=node.GetProperty("args");
        int A(int i)=>Eval(args[i],f,commands);
        switch(node.GetProperty("kind").GetString())
        {
            case "number": return Number(node);
            case "symbol" when op=="time": return f.Time;
            case "call" when op=="var" && A(0)==_slot: return f.Variables[_slot];
            case "binary" when op=="||": return A(0)!=0 || A(1)!=0 ? 1 : 0;
            case "binary" when op=="=" && args[0].GetProperty("value").GetString()=="command":
                string key=args[1].GetProperty("value").GetString()!;
                if(!_commands.Contains(key)) throw new ArgumentException("Unlinked victory command.");
                return commands?.Contains(key)==true ? 1 : 0;
            case "binary" when op=="=": return A(0)==A(1) ? 1 : 0;
            case "interval" when op=="=[]": return A(0)>=A(1) && A(0)<=A(2) ? 1 : 0;
            case "legacy-animelem" when op=="=":
                return ElementTime(f.Animation,f.AirTime,A(0))==A(1) ? 1 : 0;
            default: throw new ArgumentException("Unlinked peer victory predicate.");
        }
    }

    private SourceActualNeutralFrame Enter(SourceActualNeutralFrame f)
    {
        var header=_bodies[f.State].GetProperty("header");
        if(header.GetProperty("ctrl").GetString()!="0" || header.GetProperty("velset").GetString()!="0,0")
            throw new ArgumentException("Unproved peer victory header.");
        int anim=int.Parse(header.GetProperty("anim").GetString()!,CultureInfo.InvariantCulture);
        return f with{Animation=anim,AirTime=0,VelocityX=0};
    }

    internal bool Step(ref SourceActualNeutralFrame f,int seat,SourceRandomFrame rng,
        List<SourceActualRequest> requests,IReadOnlySet<string>? commands=null)
    {
        if(seat is not (0 or 1) || commands is {Count:>0})
            throw new ArgumentException("Peer victory requires a released command buffer.");
        ArgumentNullException.ThrowIfNull(rng);
        ArgumentNullException.ThrowIfNull(requests);
        Validate(f);
        var current=f;
        if(current.State==180)
        {
            current=Enter(current);
            int[] bank=current.Variables.ToArray();
            current=current with{Variables=Array.AsReadOnly(bank)};
            foreach(var c in _bodies[180].GetProperty("controllers").EnumerateArray())
            {
                if(Eval(c.GetProperty("guard"),current,commands)==0) continue;
                var e=c.GetProperty("effect");
                switch(c.GetProperty("kind").GetString())
                {
                    case "varrandom":
                        bank[Int(e,"slot")]=rng.NextRange(Int(e,"low"),Int(e,"high"));
                        break;
                    case "varset":
                        bank[Int(e,"slot")]=Int(e,"value");
                        break;
                    case "changestate":
                        int target=Int(e,"target");
                        if(target!=184) throw new ArgumentException("Unlinked peer victory selection.");
                        current=Enter(current with{PreviousState=180,State=target,Time=0});
                        break;
                    default: throw new ArgumentException("Unlinked peer victory selector.");
                }
                if(current.State!=180) break;
            }
            if(current.State==180) throw new ArgumentException("Missing peer victory selection.");
        }
        bool asserted=false;
        foreach(var c in _bodies[current.State].GetProperty("controllers").EnumerateArray())
        {
            if(Eval(c.GetProperty("guard"),current,commands)==0) continue;
            var e=c.GetProperty("effect");
            int line=Int(c,"line");
            switch(c.GetProperty("kind").GetString())
            {
                case "playsnd":
                    requests.Add(new(seat,current.State,line,"sound",Int(e,"group"),Int(e,"sample"),Int(e,"channel")));
                    if(e.TryGetProperty("volume",out var volume))
                    {
                        int raw=volume.GetInt32();
                        requests.Add(new(seat,current.State,line,"aux")
                            {Aux=new("sound-volume",line,raw,100+raw*25/128,0,0)});
                    }
                    break;
                case "assertspecial":
                    asserted=e.GetProperty("roundNotOver").GetBoolean();
                    if(!asserted || e.GetProperty("hideBar").GetBoolean())
                        throw new ArgumentException("Unlinked peer victory flags.");
                    requests.Add(new(seat,current.State,line,"aux"){Aux=new("roundnotover",line,1,0,0,0)});
                    break;
                default: throw new ArgumentException("Unhandled peer victory controller.");
            }
        }
        f=current with{Time=checked(current.Time+1),AirTime=checked(current.AirTime+1)};
        return asserted;
    }
}
