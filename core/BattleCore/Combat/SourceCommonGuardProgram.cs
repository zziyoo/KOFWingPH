using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Stationary grounded public guard controller cursor. A finite
/// start/end uses the control clock including its exact end boundary;
/// a held guard pose saturates its cursor. The caller supplies input
/// and guard-distance observation; no hit, geometry or physics inferred.</summary>
public readonly record struct SourceCommonGuardFrame(int State,int Time,string Posture,string Physics,
    int Animation,int ControlTick,bool Control,bool TerminalRequested=false);
public readonly record struct SourceCommonGuardStep(SourceCommonGuardFrame After,int? FirstTransfer,
    int? SecondTransfer,int? ReturnState);

public sealed class SourceCommonGuardProgram
{
    private const string Source="d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0";
    private const string Bytecode="919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8";
    private static readonly string[] FunctionNames=["IkSys_HiToLoAndLoToHi","IkSys_StopGuarding"];
    private static readonly string[] FunctionDigests=[
        "7d11ab6605bb08bb0d2338640b89da1d889e16aca7ae07fdeb2d90adfa4facf9",
        "722d344815d06bbebe5043ba627c11f2e5508500bd0b6c5fae1e0cf5a55378e4"];
    private static readonly int[] StateIds=[120,130,131,140];
    private static readonly int[] StateLines=[271,291,303,334];
    private static readonly string[] StateDigests=[
        "200ecf690c7f3b480e7ee14a9a868c41d60df3a370c98aef157dcd460a4508b3",
        "5be51d60d5fcf9324673d9878888ca59627b0e9eabe3a88950dbae00e1c5f90a",
        "4976c89d811c4a0a1c198aaf6d15543f7ce90f246892091b674c87ce3235137e",
        "a38093eb22324474760523ebeda5f330ad095399f05f223a6a4c5118450e859d"];
    private static readonly JsonSerializerOptions Wire=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    private readonly Dictionary<string,JsonElement> _functions=new(StringComparer.Ordinal);
    private readonly Dictionary<int,JsonElement> _states=new();
    private readonly Dictionary<int,int> _air=new();
    static void Fields(JsonElement o,params string[] names)
    {
        var expected=names.ToHashSet(StringComparer.Ordinal);
        foreach(var x in o.EnumerateObject())if(!expected.Remove(x.Name))throw new ArgumentException("Unexpected guard field.");
        if(expected.Count!=0)throw new ArgumentException("Missing guard field.");
    }
    static JsonElement Code(JsonElement row,string digest)
    {
        var code=row.GetProperty("instructions");
        if(code.GetRawText().Length>64*1024||
            !SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(code,Wire)).AsSpan().SequenceEqual(Convert.FromHexString(digest)))
            throw new ArgumentException("Unproved guard controller tree.");
        return code.Clone();
    }
    public static SourceCommonGuardProgram Parse(JsonElement doc)
    {
        try{return new(doc);}
        catch(Exception e) when(e is InvalidOperationException or KeyNotFoundException or FormatException or OverflowException or JsonException)
        {throw new ArgumentException("Malformed public guard product.",e);}
    }
    private SourceCommonGuardProgram(JsonElement doc)
    {
        Fields(doc,"program","dependencyClosed","finalLinked");
        if(doc.GetProperty("dependencyClosed").GetBoolean()||doc.GetProperty("finalLinked").GetBoolean())
            throw new ArgumentException("Ground guard has no host proof.");
        var p=doc.GetProperty("program");Fields(p,"format","sourceSha256","bytecodeSha256","functions","states","animations");
        if(p.GetProperty("format").GetInt32()!=1||p.GetProperty("sourceSha256").GetString()!=Source||
            p.GetProperty("bytecodeSha256").GetString()!=Bytecode)throw new ArgumentException("Unproved guard source.");
        var fs=p.GetProperty("functions");if(fs.GetArrayLength()!=2)throw new ArgumentException("Unproved guard function inventory.");
        for(int i=0;i<2;i++)
        {
            var row=fs[i];Fields(row,"name","line","instructions");
            if(row.GetProperty("name").GetString()!=FunctionNames[i]||row.GetProperty("line").GetInt32()!=(i==0?254:264))
                throw new ArgumentException("Unproved guard function identity.");
            _functions.Add(FunctionNames[i],Code(row,FunctionDigests[i]));
        }
        var ss=p.GetProperty("states");if(ss.GetArrayLength()!=4)throw new ArgumentException("Unproved guard states.");
        for(int i=0;i<4;i++)
        {
            var row=ss[i];Fields(row,"state","line","stateType","physics","control","instructions");
            string axis=i==1?"S":i==2?"C":"U";
            if(row.GetProperty("state").GetInt32()!=StateIds[i]||row.GetProperty("line").GetInt32()!=StateLines[i]||
                row.GetProperty("stateType").GetString()!=axis||row.GetProperty("physics").GetString()!=axis||
                (i==3?!row.GetProperty("control").GetBoolean():row.GetProperty("control").ValueKind!=JsonValueKind.Null))
                throw new ArgumentException("Unproved guard header.");
            _states.Add(StateIds[i],Code(row,StateDigests[i]));
        }
        int[] ids=[120,121,130,131,140,141];var aa=p.GetProperty("animations");
        if(aa.GetArrayLength()!=ids.Length)throw new ArgumentException("Incomplete owned guard AIR.");
        for(int i=0;i<ids.Length;i++)
        {
            var row=aa[i];Fields(row,"action","durations");
            int id=row.GetProperty("action").GetInt32();var times=row.GetProperty("durations");
            if(id!=ids[i]||times.GetArrayLength() is <1 or >128)throw new ArgumentException("Unproved guard AIR inventory.");
            int total=0;
            for(int k=0;k<times.GetArrayLength();k++)
            {
                int d=times[k].GetInt32();bool held=id is 130 or 131&&k==times.GetArrayLength()-1;
                if(held?d!=-1:d is <1 or >3600)throw new ArgumentException("Unproved guard AIR duration.");
                total=checked(total+(held?1:d));
            }
            if(total>3600)throw new ArgumentException("Oversized guard AIR.");
            _air.Add(id,total);
        }
    }
    public int Duration(int animation)=>_air.TryGetValue(animation,out int duration)?duration:throw new ArgumentException("Unowned guard AIR.");
    public SourceCommonGuardFrame Enter(bool crouching,bool inheritedControl)
    {
        string p=crouching?"C":"S";
        return new(120,0,p,p,crouching?11:0,0,inheritedControl);
    }
    internal void Validate(SourceCommonGuardFrame f)
    {
        if(f.Posture is not("S" or "C")||f.Physics!=f.Posture||f.Time<0||f.TerminalRequested)
            throw new ArgumentException("Unproved guard cursor.");
        if(f.State==120&&f.Time==0)
        {
            if(f.Animation!=(f.Posture=="C"?11:0)||f.ControlTick!=0)
                throw new ArgumentException("Unproved guard entry receipt.");
            return;
        }
        if(f.Time<1||!_air.TryGetValue(f.Animation,out int duration)||
            f.ControlTick!=Math.Min(f.Time,duration))
            throw new ArgumentException("Unproved guard animation cursor.");
        bool valid=f.State switch
        {
            120=>f.Animation is 120 or 121&&f.Time<=duration,
            130=>f.Animation==130&&f.Posture=="S",
            131=>f.Animation==131&&f.Posture=="C",
            140=>f.Animation is 140 or 141&&f.Time<=duration&&f.Control,
            _=>false
        };
        if(!valid)throw new ArgumentException("Invalid guard state or inherited posture.");
    }
    public SourceCommonGuardStep Step(SourceCommonGuardFrame input,bool holdBack,bool holdDown,bool inGuardDist)
    {
        Validate(input);
        return Execute(input,holdBack,holdDown,inGuardDist);
    }

    // Own StateDef change resets the posture/physics to the new header,
    // inherits the old hit AIR until the 130/131 body changes it, and
    // ctrl=1 is written by the actual 151/153 terminal controller.
    // This is not an independently admissible checkpoint entry.
    internal SourceCommonGuardStep FromHitReturn(SourceCommonGuardHitFrame terminal,int target,
        bool holdBack,bool holdDown,bool inGuardDist)
    {
        if(!terminal.TerminalRequested||!terminal.Control||terminal.VelocityX!=0||
            terminal.State is not(151 or 153)||target!=(terminal.State==151?130:131)||
            terminal.Animation!=(terminal.State==151?150:151)||terminal.ControlTick<0)
            throw new ArgumentException("Unproved source guard hit return.");
        string posture=target==130?"S":"C";
        return Execute(new(target,0,posture,posture,terminal.Animation,terminal.ControlTick,true),
            holdBack,holdDown,inGuardDist);
    }

    private SourceCommonGuardStep Execute(SourceCommonGuardFrame input,bool holdBack,bool holdDown,bool inGuardDist)
    {
        var f=input;int? first=null,second=null,transfer=null;
        int Bool(bool v)=>v?1:0;
        bool Command(string? value)=>value switch{"holdback"=>holdBack,"holddown"=>holdDown,
            _=>throw new ArgumentException("Unproved guard input.")};
        int Eval(JsonElement e)
        {
            string? kind=e[0].GetString(),token=e[1].GetString();
            if(kind=="number")return int.Parse(token!,CultureInfo.InvariantCulture);
            if(kind=="symbol")return token switch
            {
                "time"=>f.Time,"anim"=>f.Animation,"animtime"=>f.ControlTick-Duration(f.Animation),
                "inguarddist"=>Bool(inGuardDist),_=>throw new ArgumentException("Unproved guard symbol.")
            };
            if(kind=="unary"&&token=="!")return Bool(Eval(e[2])==0);
            if(kind!="binary")throw new ArgumentException("Unproved guard expression.");
            if(token is "=" or "!=")
            {
                bool eq=e[2][1].GetString() switch
                {
                    "command"=>Command(e[3][1].GetString()),
                    "statetype"=>f.Posture==e[3][1].GetString(),
                    _=>Eval(e[2])==Eval(e[3])
                };
                return Bool(token=="="?eq:!eq);
            }
            return token switch
            {
                "||"=>Bool(Eval(e[2])!=0||Eval(e[3])!=0),
                "+"=>checked(Eval(e[2])+Eval(e[3])),
                "*"=>checked(Eval(e[2])*Eval(e[3])),
                _=>throw new ArgumentException("Unproved guard operator.")
            };
        }
        void Run(JsonElement code)
        {
            foreach(var op in code.EnumerateArray())
            {
                switch(op[1].GetString())
                {
                    case "call":Run(_functions[op[2].GetString()!]);break;
                    case "if":Run(Eval(op[2])!=0?op[3]:op[4]);break;
                    case "changestate":transfer=Eval(op[2][0][1]);break;
                    case "changeanim":int anim=Eval(op[2][0][1]);_=Duration(anim);f=f with{Animation=anim,ControlTick=0};break;
                    case "statetypeset":
                        foreach(var item in op[2].EnumerateArray())
                        {
                            string axis=item[1].GetString()!;
                            if(axis is not("S" or "C"))throw new ArgumentException("Air guard is outside local scope.");
                            f=item[0].GetString()=="statetype"?f with{Posture=axis}:f with{Physics=axis};
                        }
                        break;
                    default:throw new ArgumentException("Unproved guard controller.");
                }
                // Own ChangeState returns true through StateBlock and
                // BytecodeFunction.Run; the old caller's tail does not run.
                if(transfer.HasValue)return;
            }
        }
        for(int pass=0;pass<3;pass++)
        {
            Run(_states[f.State]);
            if(transfer is not int target)break;
            if(first is null)first=target;else if(second is null)second=target;else throw new ArgumentException("Guard transfer loop.");
            f=target switch
            {
                130=>f with{State=130,Time=0,Posture="S",Physics="S"},
                131=>f with{State=131,Time=0,Posture="C",Physics="C"},
                140=>f with{State=140,Time=0,Control=true},
                _=>throw new ArgumentException("Unproved guard transfer.")
            };
            transfer=null;
        }
        if(transfer.HasValue)throw new ArgumentException("Unresolved guard transfer.");
        // char.go actionRun 12515–12519: AFTER the positive state body,
        // guard-end Time >= anim.totaltime causes native return. It is
        // reported separately, not invented as a ZSS controller or physics.
        if(f.State==140&&f.Time>=Duration(f.Animation))
            return new(f with{TerminalRequested=true},first,second,f.Posture=="C"?11:0);
        var after=f with{Time=checked(f.Time+1),ControlTick=Math.Min(f.ControlTick+1,Duration(f.Animation))};
        Validate(after);return new(after,first,second,null);
    }
}
