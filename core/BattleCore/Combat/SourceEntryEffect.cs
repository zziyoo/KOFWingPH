using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

/// <summary>One bounded, creator-owned effect in the real root entry controller pass.</summary>
public sealed class SourceEntryEffect
{
    public int BeforeInstruction {get;}
    public JsonElement Condition {get;}
    public IReadOnlyDictionary<string,JsonElement> Values {get;}
    internal SourceControllerProgram.Controller Controller {get;}
    internal IReadOnlyDictionary<string,int> Operands {get;}
    private static readonly HashSet<string> Fields=new(["anim","id","x","y","facing","bindtime","removetime","pausemovetime","supermovetime","target","length","loopstart","ignorehitpause"],StringComparer.Ordinal);
    internal SourceEntryEffect(int before,JsonElement condition,IReadOnlyDictionary<string,JsonElement> values){
        BeforeInstruction=before;Condition=condition.Clone();ValidatePredicate(Condition);
        var copy=values.ToDictionary(p=>p.Key,p=>p.Value.Clone(),StringComparer.Ordinal);
        var ints=copy.ToDictionary(p=>p.Key,p=>Literal(p.Value),StringComparer.Ordinal);
        if(!Fields.IsSubsetOf(copy.Keys) || copy.Keys.Any(k=>!Fields.Contains(k) && k!="terminalhold" && !SourceScreenLeftTop.Fields.Contains(k)))
            throw new ArgumentException("Unproved opening Explod fields.");
        if(ints["target"]!=3)throw new ArgumentException("Opening effects require the proved left-screen projection.");
        try{SourceExplodFrame.ValidateOperands(ints);}catch(Exception ex) when(ex is InvalidOperationException or KeyNotFoundException){throw new ArgumentException("Unproved opening Explod operands.",ex);}
        Values=new ReadOnlyDictionary<string,JsonElement>(copy);Operands=new ReadOnlyDictionary<string,int>(ints);
        Controller=new("explod",Condition,1,ints["ignorehitpause"]!=0,Values){Screen=ints["target"]==3?SourceScreenLeftTop.From(ints):null};
    }
    private static int Literal(JsonElement n){
        Only(n);var a=n.GetProperty("args");string? raw=n.GetProperty("value").GetString();
        if(n.GetProperty("kind").GetString()!="number" || a.GetArrayLength()!=0 ||
            !int.TryParse(raw,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int v) || raw!=v.ToString(CultureInfo.InvariantCulture))
            throw new ArgumentException("Opening effect requires canonical literal int32 operands.");
        return v;
    }
    private static void Only(JsonElement n){
        if(n.ValueKind!=JsonValueKind.Object || n.EnumerateObject().Count()!=3 || n.EnumerateObject().Select(p=>p.Name).Distinct().Count()!=3 ||
            n.EnumerateObject().Any(p=>p.Name is not ("kind" or "value" or "args")))throw new ArgumentException("Invalid opening effect expression shape.");
    }
    private static void ValidatePredicate(JsonElement root){
        int count=0;
        void Walk(JsonElement n,int depth){
            Only(n);if(++count>64 || depth>16)throw new ArgumentException("Opening effect predicate budget exceeded.");
            var a=n.GetProperty("args");string? k=n.GetProperty("kind").GetString(),op=n.GetProperty("value").GetString();int length=a.GetArrayLength();
            bool valid=k switch {
                "number"=>length==0,
                "symbol"=>length==0 && op is "time" or "roundno" or "roundsexisted",
                "numexplod"=>op=="" && length==1 && Literal(a[0])>=-1,
                "unary"=>op=="!" && length==1,
                "group"=>length==2 && op is "&&" or "||",
                "binary"=>length==2 && op is "=" or "!=" or "<" or ">" or "<=" or ">=" or "&&" or "||",
                _=>false};
            if(!valid)throw new ArgumentException("Unproved opening effect predicate.");
            if(k=="number")_=Literal(n);
            foreach(var child in a.EnumerateArray())Walk(child,depth+1);
        }
        Walk(root,0);
    }
    internal bool Eligible(int round,int age,SourceExplodFrame effects,SourceExplodOwner owner){
        int Eval(JsonElement n){
            string? k=n.GetProperty("kind").GetString(),v=n.GetProperty("value").GetString();var a=n.GetProperty("args");
            if(k=="number")return Literal(n);
            if(k=="symbol")return v switch {"time"=>0,"roundno"=>round,"roundsexisted"=>age,_=>throw new InvalidOperationException()};
            if(k=="numexplod")return effects.Count(owner,Literal(a[0]));
            if(k=="unary")return Eval(a[0])==0?1:0;
            int left=Eval(a[0]);
            if(k=="group" && (v=="&&" && left==0 || v=="||" && left!=0))return left==0?0:1;
            int right=Eval(a[1]);bool truth=v switch {"="=>left==right,"!="=>left!=right,"<"=>left<right,">"=>left>right,"<="=>left<=right,">="=>left>=right,"&&"=>left!=0&&right!=0,"||"=>left!=0||right!=0,_=>throw new InvalidOperationException()};
            return truth?1:0;
        }
        return Eval(Condition)!=0;
    }
}
