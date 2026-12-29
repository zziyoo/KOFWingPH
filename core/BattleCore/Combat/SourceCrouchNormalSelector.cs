using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Current source -1 boundary facts after an independently verified
/// earlier selector prefix. This slice does not own physical recognition,
/// helper execution, or the remainder of the global negative state.</summary>
public sealed record SourceCrouchSelectorFacts(int State,string Type,bool Control,int RoundState,
    int Var59,int Var2,bool Hitpause,bool PrefixAccepted,string[] Commands,int[]? HelperBank);
public sealed record SourceCrouchSelection(int Site,int State);
public sealed record SourceCrouchEntry(SourceCrouchSelection Selection,SourceGroundNormalInput Input,SourceGroundNormalResult Body);

/// <summary>Authenticated ordered human crouch selection on controlled state 11.
/// Evaluates original guards; no guessed fallback for unsupported contexts.</summary>
public sealed class SourceCrouchNormalSelector
{
    public const string Fingerprint="b119c28fbe508c9301066caafea44c9a60d373ee1c5e6935a704edef3c3c6329";
    private readonly JsonElement[] _rows;
    private SourceCrouchNormalSelector(JsonElement[] rows)=>_rows=rows;
    private static void Require(bool condition,string why)=>SourceOrderedActorQueue.Require(condition,why);
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static bool T(object? value)=>value is int i&&i!=0;
    private static int I(object? value)=>value is int i?i:throw new ArgumentException("Unproved selector integer");
    private static int B(bool v)=>v?1:0;
    public static SourceCrouchNormalSelector Parse(byte[] product,string pin)
    {
        Require(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(product)).ToLowerInvariant()==pin,"Unreviewed crouch selector product");
        using var doc=JsonDocument.Parse(product);var d=doc.RootElement;
        Require(N(d,"format")==1&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign selector product");
        var rows=d.GetProperty("sites").EnumerateArray().Select(x=>x.Clone()).ToArray();
        Require(rows.Select(r=>N(r,"site")).SequenceEqual(new[]{74,75,76,77})&&rows.All(r=>S(r,"kind")=="changestate"),"Unproved selector order");
        return new(rows);
    }
    public SourceCrouchSelection? Select(SourceCrouchSelectorFacts f)
    {
        Require(f.State==11&&f.Type=="C"&&f.Control&&f.RoundState==2&&f.Var59 is -1 or 0&&!f.Hitpause&&f.PrefixAccepted&&
            f.Commands!=null&&f.Commands.All(c=>!string.IsNullOrEmpty(c))&&(f.HelperBank==null||f.HelperBank.Length==4),"Unproved crouch selector boundary");
        var names=f.Commands!.ToHashSet(StringComparer.Ordinal);
        object? Evaluate(JsonElement e,int depth=0)
        {
            Require(depth<60,"Unproved selector expression depth");
            string k=S(e,"kind"),v=S(e,"value");var args=e.GetProperty("args");
            object? E(int at)=>Evaluate(args[at],depth+1);
            if(k=="number")return int.Parse(v,CultureInfo.InvariantCulture);
            if(k=="string")return v;
            if(k=="symbol")return v switch{
                "ishelper"=>0,"roundstate"=>f.RoundState,"statetype"=>f.Type,"stateno"=>f.State,"ctrl"=>B(f.Control),
                _=>throw new ArgumentException("Unproved selector symbol "+v)};
            if(k=="call"&&v=="var")
                return I(E(0)) switch{59=>f.Var59,2=>f.Var2,_=>throw new ArgumentException("Unproved selector root variable")};
            if(k=="redirect")
            {
                var source=args[0];var prop=args[1];
                Require(S(source,"kind")=="call"&&S(source,"value")=="helper"&&S(source.GetProperty("args")[0],"value")=="99999"&&
                    S(prop,"kind")=="call"&&S(prop,"value")=="var","Unproved selector helper redirect");
                int slot=int.Parse(S(prop.GetProperty("args")[0],"value"),CultureInfo.InvariantCulture);
                Require(slot is >=0 and <4,"Unproved selector helper slot");
                return f.HelperBank==null?null:f.HelperBank[slot];
            }
            if(k=="unary"&&v=="!")return B(!T(E(0)));
            if(k=="interval"&&v=="=[]")return B(I(E(0))>=I(E(1))&&I(E(0))<=I(E(2)));
            if(k=="binary")
            {
                if(S(args[0],"kind")=="symbol"&&S(args[0],"value")=="command")
                {
                    Require(v=="="&&S(args[1],"kind")=="string","Unproved selector command test");
                    return B(names.Contains(S(args[1],"value")));
                }
                var x=E(0);
                if(v=="&&")return B(T(x)&&T(E(1)));
                if(v=="||")return B(T(x)||T(E(1)));
                var y=E(1);
                // Undefined helper redirection is never a positive numeric test.
                if(x==null||y==null)return B(v=="!=");
                if(x is string||y is string)
                {
                    Require(v is "=" or "!=","Unproved selector string comparison");
                    bool equal=x is string a&&y is string b&&StringComparer.OrdinalIgnoreCase.Equals(a,b);
                    return B(v=="="?equal:!equal);
                }
                int l=I(x),r=I(y);
                return B(v switch{"="=>l==r,"!="=>l!=r,">"=>l>r,">="=>l>=r,_=>throw new ArgumentException("Unproved selector comparison")});
            }
            // Uncontrolled cancel guards may contain animation element tests.
            // They are intentionally not executed by this control-only slice.
            throw new ArgumentException("Unproved reached selector operand "+k+"/"+v);
        }
        foreach(var row in _rows)
        {
            if(!row.GetProperty("all").EnumerateArray().All(e=>T(Evaluate(e))))continue;
            if(!row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>T(Evaluate(e)))))continue;
            int destination=int.Parse(row.GetProperty("params").EnumerateArray().Single(p=>p[0].GetString()=="value")[1].GetString()!,CultureInfo.InvariantCulture);
            Require(destination is 400 or 410 or 430 or 440,"Unproved crouch selector destination");
            return new(N(row,"site"),destination);
        }
        return null;
    }
    /// <summary>Link a verified controlled selection to authored first body.
    /// Banks and RNG are owned by the caller at pre--1. No contact is fabricated.</summary>
    public SourceCrouchEntry? Enter(SourceCrouchSelectorFacts f,SourceGroundNormalBodyProgram body,
        SourceOpeningBank bank,int seed,int facing,int config0,string peerMove)
    {
        Require(bank.Vars.Length==60&&bank.Floats.Length==40&&bank.Vars[59]==f.Var59&&bank.Vars[2]==f.Var2,
            "Selector and root bank disagree");
        var selection=Select(f);
        if(selection==null)return null;
        var input=new SourceGroundNormalInput(selection.State,0,selection.State,0,"A",facing,seed,bank,config0,
            f.RoundState,peerMove,false,0,0,0,0,[]);
        return new(selection,input,body.Run(input));
    }
}
