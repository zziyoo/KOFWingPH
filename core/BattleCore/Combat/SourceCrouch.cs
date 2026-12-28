using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Stationary human 10/11/12. The caller grants control, schedules
/// negative states between Prepare and Step, and executes 0 on return.</summary>
internal sealed class SourceCrouch
{
    internal const string Digest="C9EDE99137A577C72CB0956E2AC3502B191582DF6637E73FF446AC49FD6290FB";
    private readonly Dictionary<(bool,int),JsonElement> _states=new();
    private readonly Dictionary<(bool,int),int[]> _air=new();
    private readonly float _threshold;
    internal string OwnedArchive {get;}
    internal string PeerArchive {get;}
    internal static bool IsPose(int state)=>state is 10 or 11 or 12;

    internal static JsonDocument Open(byte[] wire)
    {
        if(wire==null || Convert.ToHexString(SHA256.HashData(wire))!=Digest)
            throw new ArgumentException("Unverified crouch and reaction product.");
        return JsonDocument.Parse(wire);
    }

    internal SourceCrouch(byte[] wire)
    {
        using var doc=Open(wire);
        string Load(bool peer)
        {
            var role=doc.RootElement.GetProperty(peer?"peer":"owned");
            foreach(var row in role.GetProperty("crouch").GetProperty("states").EnumerateArray())
                _states.Add((peer,row.GetProperty("state").GetInt32()),row.Clone());
            foreach(var air in role.GetProperty("animations").EnumerateArray())
                _air.Add((peer,air.GetProperty("action").GetInt32()),air.GetProperty("durations").Deserialize<int[]>()!);
            return role.GetProperty("resources").GetProperty("archiveSha256").GetString()!;
        }
        OwnedArchive=Load(false);
        PeerArchive=Load(true);
        _threshold=BitConverter.UInt32BitsToSingle(doc.RootElement.GetProperty("peer").GetProperty("crouch")
            .GetProperty("threshold").GetUInt32());
    }

    private int[] Track(bool foreign,int animation)=>_air.TryGetValue((foreign,animation),out var times) ? times :
        throw new ArgumentException("Unknown crouch animation.");
    internal int Duration(bool foreign,int animation)=>Track(foreign,animation).Sum();
    internal int Elements(bool foreign,int animation)=>Track(foreign,animation).Length;
    internal int AnimTime(bool foreign,int animation,int tick)
    {
        int length=Duration(foreign,animation);
        if(tick<0 || tick>length) throw new ArgumentException("Invalid crouch AIR age.");
        return tick-length;
    }
    internal int ElementTime(bool foreign,int animation,int tick,int element)
    {
        _=AnimTime(foreign,animation,tick);
        var times=Track(foreign,animation);
        if(element<1 || element>times.Length) throw new ArgumentException("Invalid crouch element.");
        return tick-times.Take(element-1).Sum();
    }

    private static void CheckRoot(SourceActualNeutralFrame f,bool foreign)
    {
        if(f.Facing is not (-1 or 1) || f.VelocityX!=0 || f.Time<0 || f.AirTime<0 || f.Variables.Count!=60 ||
           !foreign && f.Variables[59]!=0 || f.Attack!=null || f.Hit!=null || f.ContactFreeze!=0)
            throw new ArgumentException("Crouch requires an unfrozen stationary human root.");
    }

    internal void Validate(SourceActualNeutralFrame f,bool foreign)
    {
        CheckRoot(f,foreign);
        if(!IsPose(f.State) || f.Animation!=f.State || f.Time<=0 ||
           f.State!=11 && f.Time>Duration(foreign,f.State) ||
           f.AirTime!=1+(f.Time-1)%Duration(foreign,f.State))
            throw new ArgumentException("Crouch state and AIR drift.");
    }

    // char.go:12257-12269. A queued transition preserves the outgoing
    // animation for the global pass. The new header runs in actionRun.
    internal SourceActualNeutralFrame Prepare(SourceActualNeutralFrame f,bool foreign,bool down)
    {
        CheckRoot(f,foreign);
        if(f.State!=0) Validate(f,foreign);
        else if(f.Animation!=0) throw new ArgumentException("Unlinked crouch from turn.");
        if((f.State is 10 or 11)==down) return f;
        return f with{PreviousState=f.State,State=down?10:12,Time=0};
    }

    internal SourceActualNeutralFrame Step(SourceActualNeutralFrame f,bool foreign)
    {
        CheckRoot(f,foreign);
        if(!IsPose(f.State)) throw new ArgumentException("Missing crouch body.");
        if(f.Time>0) Validate(f,foreign);
        for(int pass=0;pass<2;pass++)
        {
            var body=_states[(foreign,f.State)];
            if(f.Time==0) f=f with{Animation=body.GetProperty("animation").GetInt32(),AirTime=0};
            var code=body.GetProperty("instructions");
            int? target=foreign ? Public(code,ref f) : Owned(code,ref f);
            if(target!=null)
            {
                if((f.State,target.Value) is not ((10,11) or (12,0)))
                    throw new ArgumentException("Unlinked crouch transfer.");
                f=f with{State=target.Value,PreviousState=f.State,Time=0};
                if(f.State==0) return f;
                continue;
            }
            int airTime=f.AirTime%Duration(foreign,f.Animation)+1;
            f=f with{Time=checked(f.Time+1),AirTime=airTime};
            Validate(f,foreign);
            return f;
        }
        throw new ArgumentException("Crouch transfer cycle.");
    }

    private int? Public(JsonElement code,ref SourceActualNeutralFrame frame)
    {
        var f=frame;
        float Read(JsonElement e)
        {
            float A(int i)=>Read(e[i]);
            return (e[0].GetString(),e[1].GetString()) switch
            {
                ("number",var n)=>float.Parse(n!,CultureInfo.InvariantCulture),
                ("symbol","time")=>f.Time,
                ("symbol","anim")=>f.Animation,
                ("symbol","animtime")=>AnimTime(true,f.Animation,f.AirTime),
                ("call","const") when e[2][1].GetString()=="movement.crouch.friction.threshold"=>_threshold,
                ("call","abs") when e[2][1].GetString()=="vel x"=>Math.Abs(BitConverter.UInt32BitsToSingle(f.VelocityX)),
                ("binary","=")=>A(2)==A(3)?1:0,
                ("binary","<")=>A(2)<A(3)?1:0,
                ("binary","&&")=>A(2)!=0 && A(3)!=0?1:0,
                _=>throw new ArgumentException("Invalid public crouch predicate.")
            };
        }
        int? Run(JsonElement ops)
        {
            foreach(var op in ops.EnumerateArray())
            {
                switch(op[1].GetString())
                {
                    case "if":
                        if(Run(Read(op[2])!=0 ? op[3] : op[4]) is int target) return target;
                        break;
                    case "velmul":
                        f=f with{VelocityX=SourceFloat32.Multiply(f.VelocityX,
                            BitConverter.SingleToUInt32Bits(Read(op[2][0][1])))};
                        break;
                    case "velset" when Read(op[2][0][1])==0: f=f with{VelocityX=0};break;
                    case "changestate": return checked((int)Read(op[2][0][1]));
                    default: throw new ArgumentException("Unlinked public crouch effect.");
                }
            }
            return null;
        }
        var result=Run(code);
        frame=f;
        return result;
    }

    private int? Owned(JsonElement code,ref SourceActualNeutralFrame frame)
    {
        var f=frame;
        int Read(JsonElement node)
        {
            string op=node.GetProperty("value").GetString()!;
            int A(int i)=>Read(node.GetProperty("args")[i]);
            return (node.GetProperty("kind").GetString(),op) switch
            {
                ("number",_)=>int.Parse(op,CultureInfo.InvariantCulture),
                ("symbol","time")=>f.Time,
                ("symbol","ishelper")=>0,
                ("symbol","anim")=>f.Animation,
                ("symbol","animtime")=>AnimTime(false,f.Animation,f.AirTime),
                ("call","var") when A(0)==59=>f.Variables[59],
                ("binary","=")=>A(0)==A(1)?1:0,
                ("binary","&&")=>(A(0)!=0 & A(1)!=0)?1:0,
                _=>throw new ArgumentException("Invalid owned crouch predicate.")
            };
        }
        bool All(JsonElement group)=>group.EnumerateArray().All(e=>Read(e)!=0);
        foreach(var op in code.EnumerateArray())
        {
            if(!All(op.GetProperty("all")) || !op.GetProperty("groups").EnumerateArray().Any(All)) continue;
            var e=op.GetProperty("effect");
            switch(op.GetProperty("kind").GetString())
            {
                case "velmul":
                    f=f with{VelocityX=SourceFloat32.Multiply(f.VelocityX,e.GetProperty("x").GetUInt32())};
                    break;
                case "changestate":
                    frame=f;
                    return Read(e.GetProperty("value"));
                default: throw new ArgumentException("Unlinked helper, turn or crouch effect.");
            }
        }
        frame=f;
        return null;
    }
}
