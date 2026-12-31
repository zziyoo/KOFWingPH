using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Explicit caller-owned source register observations, not an autonomous root snapshot.</summary>
public sealed record SourceContactRegisters(IReadOnlyDictionary<int,int> Integers,IReadOnlyDictionary<int,uint> Floats,
    IReadOnlyDictionary<(int Helper,int Slot),int> HelperIntegers);

public readonly record struct SourceContactNumbers(int HitDamage,int GuardDamage,int HitGetPower,int GuardGetPower,
    int HitGivePower,int GuardGivePower,int AttackerPause,int ReceiverPause)
{
    /// <summary>Living, kill-enabled, ordinary unguarded native damage only. Does not mutate either fighter.</summary>
    public int BoundedDamage(int life,SourceRootAttack attack,int attackBase,double finalDefense)
        =>BoundedDamage(life,attack.Value,attackBase,finalDefense);
    public int BoundedDamage(int life,float attackMultiplier,int attackBase,double finalDefense)
    {
        if(life<=0||HitDamage<0||!float.IsFinite(attackMultiplier)||attackMultiplier<0||attackBase<0||
            !double.IsFinite(finalDefense)||finalDefense<=0)throw new ArgumentException("Invalid native damage inputs.");
        float factor=attackMultiplier*(attackBase/100f);
        if(!float.IsFinite(factor))throw new ArgumentException("Attack multiplier overflow.");
        if(HitDamage==0||factor==0)return 0;
        double damage=HitDamage*((double)factor/finalDefense);
        if(damage>0&&damage<1)damage=1;
        return checked((int)Math.Round(Math.Min(life,damage),MidpointRounding.AwayFromZero));
    }
}

/// <summary>Strict, digest-bound HitDef expression slice. Registers and collision eligibility remain host responsibilities.</summary>
public sealed class SourceContactPaymentProgram
{
    private readonly Func<SourceContactRegisters,uint>[] _values;
    private readonly int _receiverPause;
    private SourceContactPaymentProgram(Func<SourceContactRegisters,uint>[] values,int pause)
    {_values=values;_receiverPause=pause;}
    static uint B(float n)=>BitConverter.SingleToUInt32Bits(n);
    static float F(uint n)=>BitConverter.UInt32BitsToSingle(n);
    static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static void Need(bool value,string message){if(!value)throw new ArgumentException(message);}
    static uint Finite(uint value){Need(SourceFloat32.Finite(value),"Nonfinite source register.");return value;}
    static uint Integer(int n){Need(Math.Abs((long)n)<=16777216,"Unsupported source integer magnitude.");return B(n);}
    static int Slot(JsonElement node)
    {
        Need(S(node,"kind")=="number"&&node.GetProperty("args").GetArrayLength()==0&&
            int.TryParse(S(node,"value"),NumberStyles.None,CultureInfo.InvariantCulture,out _),"Unsupported source slot.");
        return int.Parse(S(node,"value"),CultureInfo.InvariantCulture);
    }
    static Func<SourceContactRegisters,uint> Compile(JsonElement node,int depth=0)
    {
        Need(depth<=16,"Source expression nesting limit.");
        var kind=S(node,"kind");var value=S(node,"value");var args=node.GetProperty("args").EnumerateArray().ToArray();
        if(kind=="number"&&args.Length==0)
        {
            Need(float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&float.IsFinite(n),"Invalid source literal.");
            return _=>B(n);
        }
        if(kind=="call"&&value=="var"&&args.Length==1)
        {
            int slot=Slot(args[0]);return x=>x.Integers.TryGetValue(slot,out var n)?Integer(n):throw new ArgumentException("Missing source integer.");
        }
        if(kind=="call"&&value=="fvar"&&args.Length==1)
        {
            int slot=Slot(args[0]);return x=>x.Floats.TryGetValue(slot,out var n)?Finite(n):throw new ArgumentException("Missing source float.");
        }
        if(kind=="redirect"&&args.Length==2&&S(args[0],"kind")=="call"&&S(args[0],"value")=="helper"&&
            S(args[1],"kind")=="call"&&S(args[1],"value")=="var")
        {
            var left=args[0].GetProperty("args");var right=args[1].GetProperty("args");
            Need(left.GetArrayLength()==1&&right.GetArrayLength()==1,"Unsupported helper redirect.");
            int helper=Slot(left[0]),slot=Slot(right[0]);
            return x=>x.HelperIntegers.TryGetValue((helper,slot),out var n)?Integer(n):throw new ArgumentException("Missing owned helper slot.");
        }
        var p=args.Select(a=>Compile(a,depth+1)).ToArray();
        if(kind=="binary"&&p.Length==2)return value switch
        {
            "+"=>x=>SourceFloat32.Add(p[0](x),p[1](x)),
            "-"=>x=>SourceFloat32.Add(p[0](x),SourceFloat32.Negate(p[1](x))),
            "*"=>x=>SourceFloat32.Multiply(p[0](x),p[1](x)),
            _=>throw new ArgumentException("Unsupported source binary operator.")
        };
        if(kind=="call"&&value=="floor"&&p.Length==1)return x=>B(MathF.Floor(F(p[0](x))));
        if(kind=="call"&&value=="ifelse"&&p.Length==3)return x=>
        {
            var condition=p[0](x);var yes=p[1](x);var no=p[2](x);
            return SourceFloat32.Sign(condition)!=0?yes:no;
        };
        throw new ArgumentException("Unsupported source HitDef expression.");
    }
    public static SourceContactPaymentProgram Parse(byte[] wire,string expectedDigest)
    {
        Need(Convert.ToHexString(SHA256.HashData(wire)).Equals(expectedDigest,StringComparison.OrdinalIgnoreCase),"Wrong contact source identity.");
        using var doc=JsonDocument.Parse(wire);var d=doc.RootElement;
        Need(S(d,"schema")=="physical-borrow-contact-binding-v1"&&S(d,"dispatch")=="issuer","Unsupported contact binding.");
        var p=new List<Func<SourceContactRegisters,uint>>();
        foreach(string k in new[]{"damage","getpower","givepower"})
        {
            var a=d.GetProperty(k);Need(a.GetArrayLength()==2,"Incomplete source payment pair.");
            p.AddRange(a.EnumerateArray().Select(x=>Compile(x)));
        }
        p.Add(Compile(d.GetProperty("issuerPause")));
        int pause=d.GetProperty("receiverPause").GetInt32();
        Need(pause is >=0 and <=120,"Invalid source receiver pause.");
        return new(p.ToArray(),pause);
    }
    public SourceContactNumbers Evaluate(SourceContactRegisters registers)
    {
        ArgumentNullException.ThrowIfNull(registers);
        var v=_values.Select(p=>F(Finite(p(registers)))).ToArray();
        Need(v.All(n=>n>=0&&n<2147483648f&&MathF.Truncate(n)==n)&&v[6]<=120,"Unsupported source payment result.");
        var n=v.Select(x=>checked((int)x)).ToArray();
        return new(n[0],n[1],n[2],n[3],n[4],n[5],n[6],_receiverPause);
    }
}
