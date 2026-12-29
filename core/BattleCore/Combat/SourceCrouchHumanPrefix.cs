using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchPrefixCursor(SourceCrouchCommandCursor Commands,int SafeSamples,int Last0,int Last1,int Seen0,int Seen1,int Face0,int Face1,int BoundStart,int BoundSamples,bool UnboundInputSeen);
public sealed record SourceCrouchPrefixRootFacts(int State,string Type,bool Control,int Round,int[] Bank,int Power,int Life,int RootId,bool HelperPresent,bool[]? Known=null);
public sealed record SourceCrouchPrefixReceipt(int Site,int Destination,int Visited,int[] HelperLow);

/// <summary>Authentic first controlled crouch decision, including the prior
/// 74 controllers. A first-round human, normal keyctrl=1 command helper has
/// zero relevant integer latches before an input history that cannot trigger
/// any of their authored setters. This narrowly scoped proof does not schedule
/// the helper or the complete negative states, and refuses subsequent attacks,
/// repeated horizontal edges, changed facing or an unsupported reached effect.
/// Root bank, round and helper presence remain independent boundary facts.</summary>
public sealed class SourceCrouchHumanPrefix
{
    private const string BodyPin="c2ed5d7b4189afeda31dcac0eb80f1cc4c431af180c45706ae66a66b3e23e3ab";
    private const string PhysicalPin="92c476d9a2ce2cad9a613607a2a0c35946fd0494b650b44eb2adfbf00a522309";
    private readonly JsonElement[] _rows;
    private readonly HashSet<int> _slots;
    private readonly SourceCrouchCommandOpening _clock;
    private SourceCrouchHumanPrefix(JsonElement[] rows,HashSet<int> slots,SourceCrouchCommandOpening clock)
    {_rows=rows;_slots=slots;_clock=clock;}
    private static void Need(bool b,string message)=>SourceOrderedActorQueue.Require(b,message);
    private static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static bool Is(JsonElement e,string k,string v)=>S(e,"kind")==k&&S(e,"value")==v;
    private static JsonElement[] A(JsonElement e)=>e.GetProperty("args").EnumerateArray().ToArray();
    private static Dictionary<string,string> Params(JsonElement e)=>e.GetProperty("params").EnumerateArray().ToDictionary(a=>a[0].GetString()!,a=>a[1].GetString()!,StringComparer.Ordinal);
    private static bool NoHelper(JsonElement e)=>Is(e,"unary","!")&&A(e).Length==1&&Is(A(e)[0],"symbol","ishelper");
    private static bool ImpossibleBeforeFirstButton(string raw)
    {
        string[] parts=raw.Split(',',StringSplitOptions.TrimEntries);
        // A single up level or any button is absent from the admitted prefix.
        string[] tokens=parts.SelectMany(x=>x.Split('+',StringSplitOptions.TrimEntries)).Where(x=>!x.StartsWith("~",StringComparison.Ordinal)).Select(x=>Regex.Replace(x,@"^[~/0-9$]+","")).ToArray();
        if(tokens.Any(x=>x is "U" or "UB" or "UF" or "a" or "b" or "c" or "x" or "y" or "z" or "s"))return true;
        // Reviewed repeated directional press commands need a release and a
        // second rising edge of the same relative horizontal level.
        return parts.Length==2&&(parts[0] is "F" or "B")&&parts[0]==parts[1];
    }
    public static SourceCrouchHumanPrefix Parse(byte[] root,byte[] body,byte[] physical,SourceCrouchCommandOpening clock)
    {
        Need(Hash(root)==SourceOpeningRootPositiveProgram.Fingerprint&&Hash(body)==BodyPin&&Hash(physical)==PhysicalPin,"Unreviewed crouch prefix authority");
        using var rd=JsonDocument.Parse(root);using var bd=JsonDocument.Parse(body);using var pd=JsonDocument.Parse(physical);
        var negative=rd.RootElement.GetProperty("negative").EnumerateArray().Single(x=>N(x,"state")==-1).GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
        Need(negative.Length==236&&negative.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,236)),"Original -1 ordering changed");
        var creator=bd.RootElement.GetProperty("creators").EnumerateArray().Single(x=>N(x,"site")==16);var cp=Params(creator);
        Need(cp["helpertype"]=="normal"&&cp["stateno"]=="99999"&&cp["id"]=="99999"&&cp["keyctrl"]=="1","Foreign command helper");
        var definitions=pd.RootElement.GetProperty("definitions").EnumerateArray().GroupBy(x=>S(x,"name")).ToDictionary(g=>g.Key,g=>g.Select(x=>x.GetProperty("entries").EnumerateArray().Single(e=>e[0].GetString()=="command")[1].GetString()!).ToArray(),StringComparer.Ordinal);
        Need(definitions.Values.Sum(x=>x.Length)==88,"Foreign command bank");
        bool Impossible(JsonElement e)
        {
            var a=A(e);
            if(Is(e,"binary","=")&&a.Length==2&&Is(a[0],"symbol","command")&&S(a[1],"kind")=="string")
                return definitions.TryGetValue(S(a[1],"value"),out var d)&&d.All(ImpossibleBeforeFirstButton);
            if(Is(e,"binary","&&"))return a.Any(Impossible);
            if(Is(e,"binary","||"))return a.All(Impossible);
            return false;
        }
        var helper=bd.RootElement.GetProperty("bodies").EnumerateArray().Single(x=>N(x,"state")==99999).GetProperty("rows").EnumerateArray().ToArray();
        Need(helper.Length==88&&helper.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,88)),"Foreign command helper body");
        var slots=new HashSet<int>();
        for(int i=6;i<76;i+=2)
        {
            var set=helper[i];var add=helper[i+1];var p=Params(set);var q=Params(add);
            Need(S(set,"kind")=="varset"&&S(add,"kind")=="varadd"&&p.Count==1&&q.Count==1&&p.Keys.Single()==q.Keys.Single(),"Unproved helper integer writer");
            var key=p.Keys.Single();var match=Regex.Match(key,@"^var\((\d+)\)$");
            Need(match.Success&&slots.Add(int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture)),"Unproved helper slot");int slot=int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
            Need(set.GetProperty("all").EnumerateArray().Any(Impossible)||set.GetProperty("groups").EnumerateArray().All(g=>g.EnumerateArray().Any(Impossible)),"A setter can fire before first permitted input");
            var guard=add.GetProperty("groups")[0][0];var args=A(guard);
            Need(add.GetProperty("all").GetArrayLength()==0&&add.GetProperty("groups").GetArrayLength()==1&&add.GetProperty("groups")[0].GetArrayLength()==1
                &&Is(guard,"binary",">")&&Is(args[0],"call","var")&&Is(A(args[0])[0],"number",slot.ToString(CultureInfo.InvariantCulture))&&Is(args[1],"number","0"),"Zero is not invariant under command decrement");
        }
        Need(slots.Count==35&&helper.Take(6).All(x=>!S(x,"kind").Contains("var",StringComparison.Ordinal))&&helper.Skip(76).All(x=>Params(x).Keys.All(k=>!k.StartsWith("var(",StringComparison.Ordinal))),"Unproved other helper writer");
        // The original normal keyctrl=1 helper runs -1 but not -2/-3. Its
        // three relevant -1 integer writes are human-root-only. All remaining
        // authored integer writes in -1 are outside the command latch bank.
        foreach(var row in negative.Where(r=>S(r,"kind") is "varset" or "varadd" or "varrandom"))
        {
            var p=Params(row);int slot=-1;
            foreach(var key in p.Keys){var m=Regex.Match(key,@"^var\((\d+)\)$");if(m.Success)slot=int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture);}
            if(p.TryGetValue("v",out var v))slot=int.Parse(v,CultureInfo.InvariantCulture);
            if(slots.Contains(slot))Need(row.GetProperty("all").EnumerateArray().Any(NoHelper),"A relevant -1 helper variable can be written");
        }
        // Assign expressions in the authored -1 also write a variable. Verify
        // they cannot write a command latch (original sites assign var(50)).
        void CheckAssignment(JsonElement expr)
        {
            if(Is(expr,"assign",":=")){
                var lhs=A(expr)[0];Need(Is(lhs,"call","var")&&Is(A(lhs)[0],"number",S(A(lhs)[0],"value"))&&!slots.Contains(int.Parse(S(A(lhs)[0],"value"),CultureInfo.InvariantCulture)),"Relevant helper assignment expression");}
            foreach(var child in A(expr))CheckAssignment(child);
        }
        foreach(var row in negative){foreach(var e in row.GetProperty("all").EnumerateArray())CheckAssignment(e);foreach(var g in row.GetProperty("groups").EnumerateArray())foreach(var e in g.EnumerateArray())CheckAssignment(e);}
        return new(negative.Take(78).ToArray(),slots,clock);
    }
    public SourceCrouchPrefixCursor Begin()=>new(_clock.Begin(),0,0,0,0,0,0,0,-1,0,false);
    private static int Mask(SourceOpeningPhysicalState s)
    {
        int[] map=[0,1,4,5,7,8,9,10,11,12,13];
        int mask=0;for(int i=0;i<map.Length;i++)if(s.Ages[map[i]]>0)mask|=1<<i;return mask;
    }
    private static void Validate(SourceCrouchPrefixCursor c)
    {
        Need(c.SafeSamples>=0&&c.SafeSamples<=c.Commands.Tick&&(c.Last0&~2047)==0&&(c.Last1&~2047)==0&&(c.Seen0&~12)==0&&(c.Seen1&~12)==0
            &&(c.Commands.Tick==0?c.Face0==0&&c.Face1==0&&c.Last0==0&&c.Last1==0&&c.Seen0==0&&c.Seen1==0:c.Face0 is 1 or -1&&c.Face1 is 1 or -1),"Foreign first-command prefix state");
        Need(c.Commands.Seat0.Ages.Length==17&&c.Commands.Seat1.Ages.Length==17&&c.Last0==Mask(c.Commands.Seat0)&&c.Last1==Mask(c.Commands.Seat1),"Prefix levels and physical clocks disagree");
        Need(c.BoundSamples>=0&&(c.BoundSamples==0?c.BoundStart==-1:c.BoundStart>=0&&c.BoundStart+c.BoundSamples==c.Commands.Tick),"Noncontinuous motion binding");
    }
    public SourceCrouchPrefixCursor Sample(SourceCrouchPrefixCursor c,int keys0,int keys1,int face0,int face1,SourceCrouchOpeningCursor? motion=null)
    {
        Validate(c);var next=motion==null?_clock.Sample(c.Commands,keys0,keys1,face0,face1):_clock.SampleOpening(c.Commands,keys0,keys1,motion);
        Need(next.LastFace0==face0&&next.LastFace1==face1,"Foreign physical facing");
        int f0=c.Commands.Tick==0?face0:c.Face0,f1=c.Commands.Tick==0?face1:c.Face1;
        // F/F and B/B require two exact cardinal presses. A diagonal
        // transition can produce a second cardinal press even with the
        // horizontal physical key continuously held.
        static int Cardinal(int k)=>(k&15) is 4 or 8?k&12:0;
        int rise0=Cardinal(keys0)&~Cardinal(c.Last0),rise1=Cardinal(keys1)&~Cardinal(c.Last1);
        bool safe=c.SafeSamples==c.Commands.Tick&&(keys0&~14)==0&&(keys1&~14)==0&&(keys0&12)!=12&&(keys1&12)!=12&&(rise0&c.Seen0)==0&&(rise1&c.Seen1)==0&&face0==f0&&face1==f1;
        if(motion==null)Need(c.BoundSamples==0,"Motion-bound source input cannot be detached");
        else Need(motion.Seat0.X<motion.Seat1.X&&face0==1&&face1==-1,"Unproved helper-facing motion lane");
        return new(next,safe?next.Tick:c.SafeSamples,keys0,keys1,c.Seen0|rise0,c.Seen1|rise1,f0,f1,
            motion==null?c.BoundStart:c.BoundSamples==0?c.Commands.Tick:c.BoundStart,motion==null?0:c.BoundSamples+1,c.UnboundInputSeen||motion==null&&(keys0!=0||keys1!=0));
    }
    public string[] Active(SourceCrouchPrefixCursor c,int seat)=>_clock.Active(c.Commands,seat);
    public SourceCrouchPrefixReceipt Evaluate(SourceCrouchPrefixCursor c,int seat,SourceCrouchPrefixRootFacts f)
    {
        Validate(c);Need(c.Commands.Tick>0&&c.SafeSamples>=c.Commands.Tick-1&&c.Commands.LastFace0==c.Face0&&c.Commands.LastFace1==c.Face1,"No proved prior command-helper zero invariant");
        Need(f.State==11&&f.Type=="C"&&f.Control&&f.Round==2&&f.Bank.Length==60&&(f.Known==null||f.Known.Length==60&&f.Known[59])&&f.Bank[59] is -1 or 0&&f.RootId>0&&f.RootId!=69899&&f.HelperPresent,"Unproved controlled crouch boundary");
        var names=Active(c,seat).ToHashSet(StringComparer.Ordinal);
        static int I(object n)=>n is int x?x:throw new ArgumentException("Unproved integer expression");
        static bool T(object n)=>n is int x&&x!=0;
        static int Bool(bool b)=>b?1:0;
        object Eval(JsonElement e,int depth=0)
        {
            Need(depth<100,"Source prefix AST depth");string k=S(e,"kind"),v=S(e,"value");var a=A(e);object E(int i)=>Eval(a[i],depth+1);
            if(k=="number")return int.Parse(v,CultureInfo.InvariantCulture);
            if(k=="string")return v;
            if(k=="symbol")return v switch{"ishelper"=>0,"roundstate"=>f.Round,"stateno"=>f.State,"statetype"=>f.Type,"ctrl"=>Bool(f.Control),"power"=>f.Power,"life"=>f.Life,_=>throw new ArgumentException("Unproved prefix symbol "+v)};
            if(k=="call"&&v=="var"){int slot=I(E(0));Need(slot is >=0 and <60,"Foreign root slot");Need(f.Known==null||f.Known[slot],"Unproved root bank slot "+slot);return f.Bank[slot];}
            if(k=="redirect")
            {
                var who=a[0];var q=a[1];Need(Is(who,"call","helper")&&Is(q,"call","var"),"Unproved helper redirect");
                int hid=I(Eval(A(who)[0],depth+1)),slot=I(Eval(A(q)[0],depth+1));
                Need(hid==99999&&_slots.Contains(slot),"Unproved helper bank slot");return 0;
            }
            if(k=="unary")return v switch{"!"=>Bool(!T(E(0))),"-"=>checked(-I(E(0))),_=>throw new ArgumentException("Unproved unary")};
            if(k=="interval"){int n=I(E(0)),lo=I(E(1)),hi=I(E(2));Need(v is "=[]" or "!=[]","Foreign interval");return Bool((n>=lo&&n<=hi)==(v=="=[]"));}
            if(k=="binary")
            {
                if(Is(a[0],"symbol","command")){Need(S(a[1],"kind")=="string"&&v is "=" or "!=","Foreign named command test");return Bool(names.Contains(S(a[1],"value"))==(v=="="));}
                object l=E(0);if(v=="&&")return Bool(T(l)&&T(E(1)));if(v=="||")return Bool(T(l)||T(E(1)));object r=E(1);
                if(l is string||r is string){Need(l is string&&r is string&&v is "=" or "!=","Unproved string relation");return Bool(StringComparer.OrdinalIgnoreCase.Equals((string)l,(string)r)==(v=="="));}
                int x=I(l),y=I(r);return v switch{"="=>Bool(x==y),"!="=>Bool(x!=y),">"=>Bool(x>y),"<"=>Bool(x<y),">="=>Bool(x>=y),"<="=>Bool(x<=y),"+"=>checked(x+y),"-"=>checked(x-y),"*"=>checked(x*y),"/"=>x/y,_=>throw new ArgumentException("Unproved binary "+v)};
            }
            throw new ArgumentException("Unproved reached prefix operand "+k+"/"+v);
        }
        for(int i=0;i<_rows.Length;i++)
        {
            var row=_rows[i];bool enabled;
            try{enabled=row.GetProperty("all").EnumerateArray().All(e=>T(Eval(e)))&&row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>T(Eval(e))));}
            catch(ArgumentException e){throw new ArgumentException($"Root -1 site {i}: {e.Message}",e);}
            if(!enabled)continue;
            Need(S(row,"kind")=="changestate"&&int.TryParse(Params(row)["value"],out _),"Unproved reached earlier effect");
            return new(i,int.Parse(Params(row)["value"],CultureInfo.InvariantCulture),i+1,new int[4]);
        }
        return new(-1,0,78,new int[4]);
    }
    public SourceCrouchApproachExchangeCursor EnterExchange(SourceCrouchPrefixCursor c,SourceCrouchOpeningCursor motion,int seat,int attackerId,int receiverId,
        SourceCrouchPrefixRootFacts boundary,SourceCrouchOpeningMotionHost opening,SourceCrouchApproachExchangeHost host)
    {
        Need(seat is 0 or 1&&c.Commands.Tick==motion.Tick+1&&c.BoundSamples>0&&!c.UnboundInputSeen&&boundary.RootId==attackerId,"Unproved current prefix ownership");
        var root=seat==0?motion.Seat0:motion.Seat1;
        var facts=boundary with{State=root.State,Type=root.Type,Control=root.Control};
        var receipt=Evaluate(c,seat,facts);
        Need(receipt.Site is >=74 and <=77,"Original ordered prefix did not select a crouch normal");
        Need(facts.Known==null||facts.Known[2],"Unproved root command latch");
        var result=_clock.EnterExchange(c.Commands,motion,seat,attackerId,receiverId,new(facts.Round,facts.Bank[59],facts.Bank[2],true,receipt.HelperLow),opening,host);
        Need(result.Exchange.Attack?.State==receipt.Destination,"Physical selector disagrees with original ordered prefix");
        return result;
    }
}
