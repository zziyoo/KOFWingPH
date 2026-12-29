using System.Collections.ObjectModel;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Strict opt-in compiler product consumer for the proved native
/// detector slice. It interprets the source predicates and requests, not
/// observed outcomes. Other source controllers remain separate authorities.</summary>
public sealed class SourceOrderedDetectorProgram
{
    private sealed record Row(int Site,string Kind,JsonElement All,JsonElement Groups,IReadOnlyDictionary<string,string> Params);
    private readonly Row _create,_copy;
    private readonly Row[] _body;
    private readonly HashSet<string> _commands;
    public string Fingerprint {get;}
    public string CommandFingerprint {get;}
    private SourceOrderedDetectorProgram(string pin,string commandPin,Row create,Row copy,Row[] body,HashSet<string> names)
    {Fingerprint=pin;CommandFingerprint=commandPin;_create=create;_copy=copy;_body=body;_commands=names;}
    private static void Need(bool ok,string why)=>SourceOrderedActorQueue.Require(ok,why);
    // This specific compiled program is the proved original Terry detector.
    // The scheduler itself is reusable; a different source slice needs a new
    // independent compiler/native acceptance receipt, not a caller-invented pin.
    private const string ReviewedDetector="85adfd537e0ddcaa002fc29ddac20d4ce37cc6384a6ad90c4ca7166356a6c0fe";
    private const string ReviewedCommand="16bd6ada2851c79eb8434b4196d2926f6e91c604de602cab3f96b567cf8385c5";
    private static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    private static bool Sha(string x)=>x.Length==64&&x.All(c=>c is >='0' and <='9' or >='a' and <='f');
    private static readonly IReadOnlyDictionary<string,string> NativePins=new Dictionary<string,string>(StringComparer.Ordinal){
        ["src/compiler.go"]="34d82a65dac5e51077781833ef0c76f3a6790216dfd71a7afcb9237dc2adf6fb",
        ["src/bytecode.go"]="919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8",
        ["src/char.go"]="57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed",
        ["src/common.go"]="1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b",
        ["src/anim.go"]="6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2",
        ["src/system.go"]="cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1"
    };
    private static void Fields(JsonElement e,params string[] fields)
    {
        Need(e.ValueKind==JsonValueKind.Object&&e.EnumerateObject().Count()==fields.Length
            &&e.EnumerateObject().Select(x=>x.Name).ToHashSet(StringComparer.Ordinal).SetEquals(fields),"Unproved detector object schema.");
    }
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()??throw new ArgumentException("Expected source string.");
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static IReadOnlyDictionary<string,string> Params(JsonElement e)
    {
        var p=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var pair in e.EnumerateArray())
        {
            Need(pair.ValueKind==JsonValueKind.Array&&pair.GetArrayLength()==2,"Invalid source parameter.");
            Need(p.TryAdd(pair[0].GetString()!,pair[1].GetString()!),"Duplicate source parameter.");
        }
        return new ReadOnlyDictionary<string,string>(p);
    }
    private static Row ReadRow(JsonElement e)
    {
        Fields(e,"site","line","kind","all","groups","params");
        var all=e.GetProperty("all").Clone();var groups=e.GetProperty("groups").Clone();
        Need(groups.ValueKind==JsonValueKind.Array&&groups.GetArrayLength()>0&&groups.GetArrayLength()<=32
            &&all.ValueKind==JsonValueKind.Array,"Unproved trigger grouping.");
        return new(N(e,"site"),S(e,"kind"),all,groups,Params(e.GetProperty("params")));
    }
    private static bool P(Row r,string k,string value)=>r.Params.TryGetValue(k,out string? v)&&v==value;
    public static SourceOrderedDetectorProgram Parse(byte[] product,string pin,byte[] commandProduct)
    {
        ArgumentNullException.ThrowIfNull(product);ArgumentNullException.ThrowIfNull(commandProduct);
        Need(product.Length<1000000&&commandProduct.Length<1000000&&pin==ReviewedDetector&&pin==Hash(product)&&Hash(commandProduct)==ReviewedCommand,"Changed or unreviewed detector product.");
        try
        {
            using var pd=JsonDocument.Parse(product);using var cd=JsonDocument.Parse(commandProduct);
            var p=pd.RootElement;var c=cd.RootElement;
            Fields(p,"format","archive","opening","command","native","create","copy","priorNormal","move","dependencyClosed","finalLinked");
            Need(N(p,"format")==1&&N(c,"format")==1&&!p.GetProperty("dependencyClosed").GetBoolean()&&!p.GetProperty("finalLinked").GetBoolean()
                &&!c.GetProperty("dependencyClosed").GetBoolean()&&!c.GetProperty("finalLinked").GetBoolean()
                &&S(p,"command")==Hash(commandProduct)&&S(p,"archive")==S(c,"archive")&&N(p,"move")==SourceOrderedActorQueue.Attack,
                "Foreign detector source product.");
            var native=p.GetProperty("native");
            Fields(native,NativePins.Keys.ToArray());
            Need(NativePins.All(k=>S(native,k.Key)==k.Value)&&Sha(S(p,"archive"))&&Sha(S(p,"opening")),"Foreign native or archive authority.");
            var a=ReadRow(p.GetProperty("create"));var b=ReadRow(p.GetProperty("copy"));var early=ReadRow(p.GetProperty("priorNormal"));
            Need(a.Site==86&&a.Kind=="helper"&&P(a,"id","30000")&&P(a,"stateno","30000")&&P(a,"keyctrl","1")&&!a.Params.ContainsKey("ignorehitpause")
                &&p.GetProperty("create").GetRawText()==c.GetProperty("creators")[1].GetRawText()
                &&b.Site==95&&b.Kind=="varset"&&b.Params.Count==2&&P(b,"var(59)","Helper(30000),var(59)")&&P(b,"ignorehitpause","1")
                &&early.Site==67&&early.Kind=="changestate"&&P(early,"value","200"),"Unproved actual source sites.");
            var d=c.GetProperty("aiBody");
            var header=Params(d.GetProperty("header"));
            Need(N(d,"state")==30000&&header.Count==3&&header.TryGetValue("movetype",out var move)&&move=="A"
                &&header.TryGetValue("ctrl",out var ctrl)&&ctrl=="0"&&header.TryGetValue("anim",out var anim)&&anim=="0","Detector state header differs.");
            var body=d.GetProperty("rows").EnumerateArray().Select(ReadRow).ToArray();
            Need(body.Length==7&&body.Select(r=>r.Site).SequenceEqual(Enumerable.Range(0,7))
                &&body.Select(r=>r.Kind).SequenceEqual(new[]{"selfstate","assertspecial","hitby","attackdist","varset","varset","destroyself"})
                &&P(body[0],"value","0")&&P(body[1],"flag","Invisible")&&P(body[2],"value","")&&P(body[2],"value2","")
                &&P(body[3],"value","0")&&P(body[4],"var(59)","-1")&&P(body[5],"var(59)","1")&&body[6].Params.Count==0,
                "Unproved detector body effects.");
            var names=c.GetProperty("definitions").EnumerateArray().Select(x=>S(x,"name")).ToHashSet(StringComparer.Ordinal);
            Need(names.Count is >0 and <=128,"Invalid source named command bank.");
            var result=new SourceOrderedDetectorProgram(pin,Hash(commandProduct),a,b,body,names);
            foreach(var r in body.Concat(new[]{a,b}))
            {
                foreach(var e in r.All.EnumerateArray())result.Validate(e,0);
                foreach(var g in r.Groups.EnumerateArray())foreach(var e in g.EnumerateArray())result.Validate(e,0);
            }
            return result;
        }
        catch(Exception e) when(e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException)
        {throw new ArgumentException("Malformed detector source product.",e);}
    }
    private static bool Is(JsonElement e,string kind,string value)=>S(e,"kind")==kind&&S(e,"value")==value;
    private void Validate(JsonElement e,int depth)
    {
        Need(depth<80,"Detector operand depth.");
        Fields(e,"kind","value","args");var k=S(e,"kind");var v=S(e,"value");var a=e.GetProperty("args");int n=a.GetArrayLength();
        switch(k)
        {
            case "number":Need(n==0&&int.TryParse(v,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out _),"Unproved numeric operand.");return;
            case "symbol":Need(n==0&&v is "ishelper" or "roundstate","Unproved bare operand.");return;
            case "unary":Need(n==1&&v=="!","Unproved unary operator.");Validate(a[0],depth+1);return;
            case "binary":
                Need(n==2&&v is "&&" or "||" or "=" or "!=" or ">" or "<" or ">=" or "<=","Unproved source binary operator.");
                if(Is(a[0],"symbol","command"))
                {
                    Fields(a[0],"kind","value","args");Fields(a[1],"kind","value","args");
                    Need(v is "=" or "!="&&S(a[1],"kind")=="string"&&_commands.Contains(S(a[1],"value"))&&a[0].GetProperty("args").GetArrayLength()==0&&a[1].GetProperty("args").GetArrayLength()==0,
                        "Unproved named command comparison.");return;
                }
                Validate(a[0],depth+1);Validate(a[1],depth+1);return;
            case "call":
                Need(n==1&&((v=="var"&&Is(a[0],"number","59"))||(v=="numhelper"&&Is(a[0],"number","30000"))),"Unproved detector accessor.");
                Validate(a[0],depth+1);return;
            case "redirect":
                Need(n==2&&v==""&&Is(a[1],"call","var")&&(Is(a[0],"symbol","root")||Is(a[0],"call","helper")),"Unproved redirect.");
                Fields(a[0],"kind","value","args");
                if(Is(a[0],"call","helper"))Need(a[0].GetProperty("args").GetArrayLength()==1&&Is(a[0].GetProperty("args")[0],"number","30000"),"Foreign helper redirect.");
                else Need(a[0].GetProperty("args").GetArrayLength()==0,"Foreign root redirect.");
                Validate(a[1],depth+1);return;
            default:throw new ArgumentException("Unsupported detector operand "+k);
        }
    }
    private sealed record EvalContext(SourceOrderedActorQueue Queue,int Caller,int Phase,HashSet<string> Commands,List<int> Counts);
    private int Eval(JsonElement e,EvalContext c)
    {
        string kind=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");var caller=c.Queue.Actor(c.Caller);
        int Bool(bool x)=>x?1:0;
        switch(kind)
        {
            case "number":return int.Parse(v,CultureInfo.InvariantCulture);
            case "symbol":return v=="ishelper"?Bool(caller.Slot>0):c.Phase;
            case "unary":return Bool(Eval(a[0],c)==0);
            case "call":
                if(v=="var")return caller.Var59;
                int count=c.Queue.Count(caller.Seat,30000);c.Counts.Add(count);return count;
            case "redirect":
                if(Is(a[0],"symbol","root"))return c.Queue.Root(caller.Seat).Var59;
                var live=c.Queue.LiveHelpers(caller.Seat,30000);Need(live.Length==1,"Ambiguous detector identity.");return live[0].Var59;
            case "binary":
                if(Is(a[0],"symbol","command"))return Bool(c.Commands.Contains(S(a[1],"value"))==(v=="="));
                int left=Eval(a[0],c);
                if(v=="&&")return Bool(left!=0&&Eval(a[1],c)!=0);
                if(v=="||")return Bool(left!=0||Eval(a[1],c)!=0);
                int right=Eval(a[1],c);
                return Bool(v switch{"="=>left==right,"!="=>left!=right,">"=>left>right,"<"=>left<right,">="=>left>=right,"<="=>left<=right,_=>throw new ArgumentException("Unproved operator.")});
            default:throw new ArgumentException("Unproved detector evaluation.");
        }
    }
    private bool Fired(Row r,EvalContext c)=>r.All.EnumerateArray().All(e=>Eval(e,c)!=0)
      &&r.Groups.EnumerateArray().Any(g=>g.EnumerateArray().All(e=>Eval(e,c)!=0));
    internal SourceOrderedNegativeResult RunNegative(SourceOrderedActorQueue q,SourceOrderedActor caller,bool hitpause,int? earlyTransfer,Action<SourceOrderedActor?>? between=null,bool nearLight=false,bool kickLight=false,bool farKick=false,bool heavy=false,bool nearHeavyKick=false,bool farHeavyKick=false,bool nearHeavyPunchFirst=false)
    {
        Need(q.OwnsSource(caller.Seat)&&caller.Key0&&!caller.Marked&&(earlyTransfer==null||SourceOpeningNormalProgram.IsLightState(earlyTransfer.Value,nearLight,kickLight,farKick,heavy,nearHeavyKick,farHeavyKick,nearHeavyPunchFirst)),"Unproved negative entry.");
        if(earlyTransfer.HasValue)
        {
            Need(caller.Slot==0&&(caller.Var59==-1||farHeavyKick&&earlyTransfer.Value==240&&caller.Var59==0)&&!hitpause,"Unproved earlier normal transfer.");
            return new(Array.Empty<int>(),null,null);
        }
        var ctx=new EvalContext(q,caller.Id,0,new(StringComparer.Ordinal),new());SourceOrderedActor? child=null;SourceDetectorBankWrite? write=null;
        if(!hitpause&&Fired(_create,ctx))child=q.SpawnOwned(caller.Id,30000,SourceOrderedActorQueue.Idle,true);
        between?.Invoke(child);
        if(Fired(_copy,ctx))
        {
            var h=q.LiveHelpers(caller.Seat,30000);Need(h.Length==1&&h[0].Var59 is -1 or 1,"Unproved detector latch.");
            write=new(caller.Var59,h[0].Var59);q.SetVar59(caller.Id,h[0].Var59);
        }
        return new(ctx.Counts.AsReadOnly(),child,write);
    }
    internal SourceOrderedDetectorResult RunBody(SourceOrderedActorQueue q,SourceOrderedActor a,int phase,IEnumerable<string> commands)
    {
        Need(a.Source==30000&&q.OwnsSource(a.Seat)&&a.Slot>0&&!a.Marked&&phase is >=0 and <=2,"Unproved detector body.");
        var input=commands.ToArray();var names=input.ToHashSet(StringComparer.Ordinal);
        Need(names.Count==input.Length&&names.IsSubsetOf(_commands),"Unlinked named source command.");
        q.CommitDetectorHeader(a.Id);
        var ctx=new EvalContext(q,a.Id,phase,names,new());var visits=new List<bool>();var requests=new List<SourceDetectorRequest>();bool destroy=false;
        foreach(var r in _body)
        {
            bool fire=Fired(r,ctx);visits.Add(fire);if(!fire)continue;
            switch(r.Kind)
            {
                case "selfstate":throw new ArgumentException("Detector body must not be root.");
                case "varset":q.SetVar59(a.Id,int.Parse(r.Params["var(59)"],CultureInfo.InvariantCulture));break;
                case "destroyself":q.MarkDetector(a.Id);destroy=true;break;
                case "assertspecial":case "hitby":case "attackdist":break;
                default:throw new ArgumentException("Unproved detector request.");
            }
            requests.Add(new(r.Site,r.Kind,r.Params));
        }
        return new(q.Actor(a.Id).Var59,destroy,visits.AsReadOnly(),requests.AsReadOnly());
    }
}
