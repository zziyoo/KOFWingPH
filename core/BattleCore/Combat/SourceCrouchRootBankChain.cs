using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchRootBankFacts(int State,int Previous,int Time,int Anim,int AnimTime,string Type,string Move,bool Ctrl,int Face,
    float X,float Y,float Vx,float Vy,int Life,int Power,int Seed,int[] PriorVars,float[] PriorFloats,
    int PeerState,int PeerTime,string PeerType,string PeerMove,bool PeerCtrl,int PeerLife,float PeerX,float PeerY,float PeerVy,string[] Commands,bool[]? PriorKnown=null,bool[]? PriorFloatKnown=null);
public sealed record SourceCrouchDueContactContext(bool Frozen,int Pause,int ContactAge,int HitAge,int GuardAge,int TargetCount,int TargetHitId,int OwnDamage,float OwnHitX,float PeerHitX,int OwnHitShake,float? MeterUpperBound=null,int? PeerHitShake=null,bool? PeerClearEdges=null,int? PeerHitTime=null,int? PeerSlideTime=null,float? PeerHitYAcceleration=null,bool RecoveryHelperZero=false);
public sealed record SourceCrouchRootBankReceipt(int?[] Vars,float?[] Floats,int Seed,int? Power,int? Life,SourceOpeningRootDraw[] Draws,int[] Fired3,int[] Maybe3,int[] Fired2,int[] Maybe2);

/// <summary>Conservative original quiet crouch negative-stage bank execution.
/// Unobserved configuration/helper/effect queries remain unknown. Source writers,
/// mutable guards and RNG draws are evaluated in order; unsupported effects are
/// rejected if they could hide a write or draw. Not a whole scheduler.</summary>
public sealed class SourceCrouchRootBankChain
{
    private const string Root2Pin="e90ccaa2e1e3672a757b90efddb78544a00834da477cddacecd723abf0f3f83e";
    private const string MetaPin="fdeb4806ed60adf7f6cb35fe31468cf137efd77a9ac0c02128dfe6006bb55b45";
    private readonly JsonElement[] _three,_two,_one;
    private readonly string _name,_author;
    private readonly int _life,_power,_attack;
    private readonly float _yaccel;
    private static string H(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    private static void Need(bool v,string m)=>SourceOrderedActorQueue.Require(v,m);
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static JsonElement[] A(JsonElement e)=>e.GetProperty("args").EnumerateArray().ToArray();
    private static bool Is(JsonElement e,string k,string v)=>S(e,"kind")==k&&S(e,"value")==v;
    private static int? I(object? v)=>v switch{int i=>i,float f when float.IsFinite(f)=>checked((int)f),_=>null};
    private static float? F(object? v)=>v switch{int i=>i,float f when float.IsFinite(f)=>f,_=>null};
    private static bool? T(object? v)=>v switch{int i=>i!=0,float f=>f!=0,string=>false,_=>null};
    private static int B(bool b)=>b?1:0;
    private static object? Bool(bool? b)=>b.HasValue?B(b.Value):null;
    private SourceCrouchRootBankChain(JsonElement[] a,JsonElement[] b,JsonElement[] one,JsonElement m)
    {_three=a;_two=b;_one=one;_name=S(m,"name");_author=S(m,"author");_life=N(m,"life");_power=N(m,"power");_attack=N(m,"attack");_yaccel=m.GetProperty("yaccel").GetSingle();}
    public static SourceCrouchRootBankChain Parse(byte[] root,byte[] root2,byte[] meta)
    {
        Need(H(root)==SourceOpeningRootPositiveProgram.Fingerprint&&H(root2)==Root2Pin&&H(meta)==MetaPin,"Unreviewed root-bank authority");
        using var a=JsonDocument.Parse(root);using var b=JsonDocument.Parse(root2);using var m=JsonDocument.Parse(meta);
        var x=a.RootElement.GetProperty("negative").EnumerateArray().Single(x=>N(x,"state")==-3).GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
        var y=b.RootElement.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
        Need(x.Length==15&&y.Length==193&&x.Select(r=>N(r,"site")).SequenceEqual(Enumerable.Range(0,15))&&y.Select(r=>N(r,"site")).SequenceEqual(Enumerable.Range(0,193)),"Changed authored negative order");
        var one=a.RootElement.GetProperty("negative").EnumerateArray().Single(x=>N(x,"state")==-1).GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
        Need(one.Length==236&&one.Select(r=>N(r,"site")).SequenceEqual(Enumerable.Range(0,236)),"Changed root -1 order");
        return new(x,y,one,m.RootElement);
    }
    private static bool Equal(object? a,object? b)
    {
        if(a==null||b==null)return a==null&&b==null;
        if(a is float||b is float)return F(a).HasValue&&F(b).HasValue&&BitConverter.SingleToUInt32Bits(F(a)!.Value)==BitConverter.SingleToUInt32Bits(F(b)!.Value);
        return a.Equals(b);
    }
    private sealed class Context
    {
        public readonly SourceCrouchRootBankFacts Facts;
        public readonly int?[] Vars;public readonly float?[] Floats;public int Seed,Site;
        public int? Power,Life;public bool Late;public SourceCrouchDueContactContext? Due;public QuietCarry? GroundPeer;
        public readonly List<SourceOpeningRootDraw> Draws=[];
        public readonly HashSet<string> Commands;
        public Context(SourceCrouchRootBankFacts f){Facts=f;Vars=f.PriorVars.Select((v,i)=>f.PriorKnown==null||f.PriorKnown[i]?(int?)v:null).ToArray();Floats=f.PriorFloats.Select((v,i)=>f.PriorFloatKnown==null||f.PriorFloatKnown[i]?(float?)v:null).ToArray();Seed=f.Seed;Power=f.Power;Life=f.Life;Commands=f.Commands.ToHashSet(StringComparer.Ordinal);}
        public int Draw(int lo,int hi,bool uncertain)
        {
            Need(!uncertain&&Seed>0&&Seed<int.MaxValue&&lo>=0&&lo<=hi&&hi<=1000,"Unproved conditional RNG draw");
            int prior=Seed,w=Seed/127773;Seed=checked((Seed-w*127773)*16807-w*2836);if(Seed<=0)Seed+=int.MaxValue-(Seed==0?1:0);
            int value=lo+Seed/(int.MaxValue/(hi-lo+1)+1);Draws.Add(new(Site,prior,Seed,lo,hi,value));return value;
        }
        public object? Bank(bool floating,int slot){Need(slot>=0&&slot<(floating?40:60),"Foreign root bank slot");return floating?(object?)Floats[slot]:Vars[slot];}
        public object? Write(bool floating,int slot,object? value,bool uncertain)
        {
            object? old=Bank(floating,slot);
            if(floating&&slot is 10 or 13&&Due?.MeterUpperBound is float bound){
                // This bound carries from the last fully known first due body.
                // The only admitted writers reset to zero or decrement by 100.
                // Positive additions would break the proof and must be rejected.
                Need(Site is 75 or 76 or 77 or 78 or 92 or 93 or 94 or 95,"Unproved bounded meter writer "+Site);
                if(F(value) is float known)Need(known<=bound,"Meter exceeds carried upper bound");
                else Need((slot==10&&Site==77)||(slot==13&&Site==94),"Unproved masked meter expression");
            }
            if(uncertain&&!Equal(old,value))value=null;
            if(floating){Floats[slot]=F(value);return Floats[slot];}
            Vars[slot]=I(value);return Vars[slot];
        }
    }
    private static object? Compare(string op,object? a,object? b)
    {
        if(a==null||b==null)return null;
        int c;
        if(a is string sa&&b is string sb)c=StringComparer.OrdinalIgnoreCase.Compare(sa,sb);
        else if(F(a).HasValue&&F(b).HasValue)c=(a is float||b is float)?F(a)!.Value.CompareTo(F(b)!.Value):I(a)!.Value.CompareTo(I(b)!.Value);
        else return null;
        return B(op switch{"="=>c==0,"!="=>c!=0,">"=>c>0,"<"=>c<0,">="=>c>=0,"<="=>c<=0,_=>throw new ArgumentException("Unknown comparison")});
    }
    private static object? MathOp(string op,object? a,object? b)
    {
        if(!F(a).HasValue||!F(b).HasValue)return null;
        if(a is float||b is float){float x=F(a)!.Value,y=F(b)!.Value;return (op is "/" or "%")&&y==0?null:op switch{"+"=>x+y,"-"=>x-y,"*"=>x*y,"/"=>x/y,"%"=>x%y,_=>null};}
        int i=I(a)!.Value,j=I(b)!.Value;return (op is "/" or "%")&&j==0?null:op switch{"+"=>(object)checked(i+j),"-"=>checked(i-j),"*"=>checked(i*j),"/"=>i/j,"%"=>i%j,_=>null};
    }
    private static bool? And(bool? a,bool? b)=>a==false||b==false?false:a==true&&b==true?true:null;
    private static bool? Or(bool? a,bool? b)=>a==true||b==true?true:a==false&&b==false?false:null;
    private bool? Group(IEnumerable<JsonElement> es,Context c,bool and,bool conditional=false)
    {
        bool? result=and;foreach(var e in es){
            if(and&&result==false||!and&&result==true)break;
            var v=T(Eval(e,c,conditional||result==null));result=and?And(result,v):Or(result,v);
        }return result;
    }
    private static bool Silent(JsonElement e)=>!Is(e,"symbol","random")&&S(e,"kind")!="assign"&&A(e).All(Silent);
    private static object? Unknown(JsonElement e){Need(Silent(e),"Unsupported subtree can mutate bank or RNG");return null;}
    private object? Peer(JsonElement e,Context c)
    {
        var f=c.Facts;string k=S(e,"kind"),v=S(e,"value");
        if(k=="symbol")return v switch{"name"=>_name,"authorname"=>_author,"stateno"=>f.PeerState,"time" or "statetime"=>f.PeerTime,"statetype"=>f.PeerType,"movetype"=>f.PeerMove,"ctrl"=>B(f.PeerCtrl),"alive" when c.Due!=null=>B(f.PeerLife>0),"hitshakeover" when c.Due?.PeerHitShake is int ph=>B(ph<=0),"life"=>f.PeerLife,"pos x"=>f.PeerX,"pos y"=>f.PeerY,"vel y"=>f.PeerVy,"numproj"=>0,"teammode"=>"single",_=>Unknown(e)};
        if(k=="call"&&v=="const"&&Is(A(e)[0],"symbol","movement.yaccel"))return _yaccel;
        // The two original single-opponent life guards multiply the identity
        // test by fvar(21/35). Only this paired ground host owns the peer
        // bank at the actual chronological read. Old domains stay masked.
        if(c.GroundPeer is {} bank&&k=="call"&&v=="fvar"&&Is(A(e)[0],"number",c.Site==183?"21":"35")&&c.Site is 183 or 185)
            return bank.Floats[c.Site==183?21:35];
        if(c.Due is {} due&&k=="call"&&v=="gethitvar"&&Is(A(e)[0],"symbol","xvel"))return due.PeerHitX;
        if(c.Due?.PeerHitShake is int shake&&k=="call"&&v=="gethitvar"&&Is(A(e)[0],"symbol","hitshaketime"))return shake;
        if(c.Due?.PeerHitTime is int ht&&k=="call"&&v=="gethitvar"&&Is(A(e)[0],"symbol","hittime"))return ht;
        if(c.Due?.PeerSlideTime is int slide&&k=="call"&&v=="gethitvar"&&Is(A(e)[0],"symbol","slidetime"))return slide;
        if(c.Due?.PeerHitYAcceleration is float acc&&k=="call"&&v=="gethitvar"&&Is(A(e)[0],"symbol","yaccel"))return acc;
        return Unknown(e);
    }
    private object? Eval(JsonElement e,Context c,bool conditional=false,int depth=0)
    {
        Need(depth<100,"Root source depth");string k=S(e,"kind"),v=S(e,"value");var a=A(e);var f=c.Facts;
        object? E(int i,bool u=false)=>Eval(a[i],c,conditional||u,depth+1);
        if(k=="number")return v.Contains('.')?(object)float.Parse(v,CultureInfo.InvariantCulture):int.Parse(v,CultureInfo.InvariantCulture);
        if(k=="string")return v;
        if(k=="symbol")return v switch{"alive"=>1,"ishelper"=>0,"numenemy"=>1,"numpartner"=>0,"numproj"=>0,"numtarget"=>c.Due?.TargetCount??0,"roundstate"=>2,"roundno"=>1,"roundsexisted"=>0,
            "stateno"=>f.State,"prevstateno"=>f.Previous,"p2stateno"=>f.PeerState,"statetype"=>f.Type,"movetype"=>f.Move,"p2statetype"=>f.PeerType,"p2movetype"=>f.PeerMove,
            "time"=>f.Time,"anim"=>f.Anim,"animtime"=>f.AnimTime,"ctrl"=>B(f.Ctrl),"life"=>c.Life,"lifemax"=>_life,"power"=>c.Power,"powermax"=>_power,
            "p2name"=>_name,"p4name"=>"","teammode"=>"single","single"=>"single","simul"=>"simul","turns"=>"turns","pos x"=>f.X,"pos y"=>f.Y,"vel x"=>f.Vx,"vel y"=>f.Vy,"facing"=>f.Face,
            "movecontact"=>c.Due?.ContactAge??0,"movehit"=>c.Due?.HitAge??0,"moveguarded"=>c.Due?.GuardAge??0,"hitpausetime"=>c.Due?.Pause??0,"hitshakeover" when c.Due is {} h=>B(h.OwnHitShake<=0),
            "movereversed" or "projcontact" or "projhit" or "projguarded" or "matchover" or "winko" or "lose"=>0,
            "random"=>c.Draw(0,999,conditional),"S" or "C" or "A" or "L" or "I" or "H" when c.Late=>v,_=>Unknown(e)};
        if(k=="binary"){
            if(Is(a[0],"symbol","command")&&S(a[1],"kind")=="string"&&v is "=" or "!=")return B(c.Commands.Contains(S(a[1],"value"))==(v=="="));
            var l=E(0);if(v=="&&"){var t=T(l);return t==false?0:Bool(And(t,T(E(1,t==null))));}
            if(v=="||"){var t=T(l);return t==true?1:Bool(Or(t,T(E(1,t==null))));}
            var r=E(1);
            // An open-field exterior predicate, not an invented distance.
            // Only the exact <=0 back/front edge queries in PosAdd site117
            // are false under an independently admitted clear-edge boundary.
            if(l==null&&c.Site==117&&v=="<="&&F(r)==0&&c.Due?.PeerClearEdges==true&&Is(a[0],"redirect","")&&Is(A(a[0])[0],"call","enemynear")&&
                Is(A(A(a[0])[0])[0],"call","var")&&Is(A(A(A(a[0])[0])[0])[0],"number","58")&&I(c.Bank(false,58))==0&&
                (Is(A(a[0])[1],"symbol","backedgebodydist")||Is(A(a[0])[1],"symbol","frontedgebodydist")))return 0;
            // Only the two original -3 stun/guard threshold predicates can
            // consume the abstract upper bound. No unknown exact value is fed.
            if(l==null&&v==">="&&c.Due?.MeterUpperBound is float max&&F(r)==10400&&max<10400&&Is(a[0],"call","fvar")&&
                ((c.Site==1&&Is(A(a[0])[0],"number","10"))||(c.Site==2&&Is(A(a[0])[0],"number","13"))))return 0;
            return v is "=" or "!=" or "<" or ">" or "<=" or ">="?Compare(v,l,r):MathOp(v,l,r);
        }
        if(k=="unary"){var n=E(0);return v switch{"!"=>Bool(T(n).HasValue?!T(n)!.Value:null),"+"=>n,"-"=>n is float fl?(object)-fl:I(n).HasValue?-I(n)!.Value:null,_=>Unknown(e)};}
        if(k=="interval"){var n=E(0);var lo=E(1);var hi=E(2);var inside=And(T(Compare(v[^2]=='['?">=":">",n,lo)),T(Compare(v[^1]==']'?"<=":"<",n,hi)));return Bool(v.StartsWith("=")?inside:inside.HasValue?!inside.Value:null);}
        if(k=="group")return Bool(Group(a,c,v=="&&",conditional));
        if(k=="assign"){Need(Is(a[0],"call","var")||Is(a[0],"call","fvar"),"Unproved assignment target");int slot=int.Parse(S(A(a[0])[0],"value"),CultureInfo.InvariantCulture);return c.Write(S(a[0],"value")=="fvar",slot,E(1),conditional);}
        if(k=="redirect"){
            // Exact receiver command-helper recovery dependency. The admitted
            // caller has proven x+a never recognized from initial input,
            // including helper birth with zero bank and both var(6) writers.
            if(c.Due?.RecoveryHelperZero==true&&c.Site==36&&Is(a[0],"call","helper")&&Is(A(a[0])[0],"number","99999")&&Is(a[1],"call","var")&&Is(A(a[1])[0],"number","6")){
                Need(I(c.Bank(false,59)) is -1 or 0&&!c.Facts.Commands.Contains("recovery",StringComparer.Ordinal),"Unproved human recovery absence");
                return 0;
            }
            if(c.Due is {TargetCount:1} target&&(Is(a[0],"symbol","target")||Is(a[0],"call","target")&&I(Eval(A(a[0])[0],c,conditional,depth+1))==target.TargetHitId))return Peer(a[1],c);
            if(Is(a[0],"symbol","enemy")||Is(a[0],"symbol","enemynear")||
                (Is(a[0],"call","enemy")||Is(a[0],"call","enemynear"))&&I(Eval(A(a[0])[0],c,conditional,depth+1))==0)return Peer(a[1],c);
            return Unknown(e);
        }
        if(k=="call"){
            if(v is "var" or "fvar"){int? i=I(E(0));return i.HasValue?c.Bank(v=="fvar",i.Value):null;}
            if(v=="ifelse"||v=="cond"){bool? t=T(E(0));if(t.HasValue)return E(t.Value?1:2);var x=E(1,true);var y=E(2,true);return Equal(x,y)?x:null;}
            if(v=="const"&&Is(a[0],"symbol","data.attack"))return _attack;
            if(v=="gethitvar"&&S(a[0],"value")=="damage")return c.Due?.OwnDamage??0;
            if(c.Due is {} due&&v=="gethitvar"&&S(a[0],"value")=="xvel")return due.OwnHitX;
            if(c.Due is {} dc&&v=="numtarget"){Need(Silent(e),"Unproved effect in target operand");var id=I(E(0));return id.HasValue?B(dc.TargetCount==1&&dc.TargetHitId==id.Value):null;}
            if(v=="numtarget"||v=="ishelper"){Need(Silent(e),"Unproved effect in count operand");return 0;}
            if(v is "projhittime" or "projguardedtime"){Need(Silent(e),"Unproved effect in projectile operand");return -1;}
            if(v=="floor"||v=="ceil"){var n=F(E(0));return n.HasValue?checked((int)(v=="floor"?MathF.Floor(n.Value):MathF.Ceiling(n.Value))):null;}
            if(v=="abs"){var n=E(0);return n is float fl?(object)MathF.Abs(fl):I(n).HasValue?Math.Abs(I(n)!.Value):null;}
            return Unknown(e);
        }
        return Unknown(e);
    }
    private bool? Guard(JsonElement row,Context c)
    {
        var all=Group(row.GetProperty("all").EnumerateArray(),c,true);if(all==false)return false;
        bool? groups=false;foreach(var g in row.GetProperty("groups").EnumerateArray()){
            if(groups==true)break;groups=Or(groups,Group(g.EnumerateArray(),c,true,all==null||groups==null));}
        return And(all,groups);
    }
    private void Apply(JsonElement row,Context c,bool uncertain)
    {
        string kind=S(row,"kind");var ps=row.GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);
        if(kind is "varset" or "varadd"){
            bool floating;int slot;object? value;
            if(row.TryGetProperty("effect",out var e)&&e.ValueKind==JsonValueKind.Object){floating=e.GetProperty("float").GetBoolean();slot=N(e,"slot");value=Eval(e.GetProperty("value"),c,uncertain);}
            else if(c.Late&&kind=="varset"&&c.Site is 100 or 102&&ps.Count==3&&ps.GetValueOrDefault("v")=="53"&&ps.GetValueOrDefault("value")== (c.Site==100?"-1":"12")&&ps.GetValueOrDefault("ignorehitpause")=="1"){floating=false;slot=53;value=int.Parse(ps["value"],CultureInfo.InvariantCulture);}
            else{var q=ps.Single(p=>p.Key.StartsWith("var(",StringComparison.Ordinal));floating=false;slot=int.Parse(q.Key[4..^1],CultureInfo.InvariantCulture);value=int.Parse(q.Value,CultureInfo.InvariantCulture);}
            if(kind=="varadd")value=MathOp("+",c.Bank(floating,slot),value);c.Write(floating,slot,value,uncertain);return;
        }
        if(kind=="varrandom"){
            var e=row.GetProperty("effect");int value=c.Draw(N(e,"lo"),N(e,"hi"),uncertain);c.Write(false,N(e,"slot"),value,false);return;
        }
        if(kind is "powerset" or "lifeset"){
            var v=I(Eval(row.GetProperty("effect").GetProperty("value"),c,uncertain));if(kind=="powerset")c.Power=uncertain&&c.Power!=v?null:v;else c.Life=uncertain&&c.Life!=v?null:v;return;
        }
        Need(ps.Values.All(v=>!v.Contains(":=",StringComparison.Ordinal)&&!System.Text.RegularExpressions.Regex.IsMatch(v,@"\brandom\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase)),"Unrepresented mutable controller parameter");
        if(kind=="poweradd"){c.Power=null;return;}
        if(kind=="lifeadd"){c.Life=null;return;}
        Need(kind is not("changestate" or "selfstate" or "targetstate" or "pause" or "posadd"),"Unproved state/position-changing source controller "+kind);
        if(row.TryGetProperty("effect",out var ef)&&ef.ValueKind==JsonValueKind.Object){
            foreach(var prop in ef.EnumerateObject())if(prop.Name is "value" or "id")Eval(prop.Value,c,uncertain);else if(prop.Name=="values")foreach(var e in prop.Value.EnumerateArray())Eval(e,c,uncertain);
        }
    }
    // Native controller tracing reports conditional execution sites; unconditional
    // source rows can be folded into bytecode and have no separate controller event.
    // Their bank effects and RNG remain independently compared.
    public bool DueTraceSite(int minus,int site)
    {
        var rows=minus==-3?_three:_two;
        var row=rows.Single(r=>N(r,"site")==site);
        // Null controllers do not have a separate body action to trace.
        // Conditional trigger assignments (e.g. sites 47 and 55) still
        // update the computed bank and are checked bit-exactly. Every
        // observed event must still correspond to an admitted source site.
        if(S(row,"kind")=="null")return false;
        var all=row.GetProperty("all").EnumerateArray().ToArray();
        var gs=row.GetProperty("groups").EnumerateArray().ToArray();
        return !(all.Length==0&&gs.Length==1&&gs[0].EnumerateArray().FirstOrDefault() is var first&&first.ValueKind==JsonValueKind.Object&&Is(first,"number","1"));
    }
    private static bool DueEligible(JsonElement row,Context c)=>c.Due?.Frozen!=true||row.GetProperty("params").EnumerateArray().Any(p=>p[0].GetString()=="ignorehitpause"&&p[1].GetString()=="1");
    private (int[],int[]) Run(JsonElement[] rows,Context c)
    {
        var fired=new List<int>();var maybe=new List<int>();
        foreach(var row in rows){if(!DueEligible(row,c))continue;c.Site=N(row,"site");try{var g=Guard(row,c);if(g==false)continue;if(g==true)fired.Add(c.Site);else maybe.Add(c.Site);Apply(row,c,g==null);}catch(ArgumentException ex){throw new ArgumentException($"Source root negative site {c.Site}: {ex.Message}",ex);}}
        return(fired.ToArray(),maybe.ToArray());
    }

    public void ProveQuietContinuation(byte[] sourceOpening)
    {
        Need(H(sourceOpening)=="238dc57a6be4c74cc4ea43ceff32213c442a652af4646644762c40a64bca41da","Unreviewed positive neutral authority");
        using var d=JsonDocument.Parse(sourceOpening);var rows=d.RootElement.GetProperty("states").EnumerateArray().ToArray();
        Need(rows.Select(x=>N(x,"state")).Order().SequenceEqual(new[]{0,10,11,20}),"Unproved positive continuation state set");
        foreach(var row in rows.SelectMany(x=>x.GetProperty("rows").EnumerateArray()))
        {
            Need(S(row,"kind") is "velset" or "changeanim" or "changestate" or "destroyself" or "afterimage" or "turn","Unproved neutral positive bank writer");
            Need(!row.GetRawText().Contains("random",StringComparison.OrdinalIgnoreCase)&&!row.GetRawText().Contains(":=",StringComparison.Ordinal),"Unproved neutral positive mutation");
        }
        static bool Ai(JsonElement e)=>Is(e,"binary","=")&&Is(A(e)[0],"call","var")&&Is(A(A(e)[0])[0],"number","59")&&Is(A(e)[1],"number","1");
        foreach(var row in _one){
            var all=row.GetProperty("all").EnumerateArray().ToArray();
            bool mutable=all.Any(x=>!Silent(x))||row.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().Any(x=>!Silent(x)))||
                row.GetProperty("params").EnumerateArray().Any(p=>p[1].GetString()!.Contains(":=",StringComparison.Ordinal)||System.Text.RegularExpressions.Regex.IsMatch(p[1].GetString()!,@"\brandom\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase));
            if(mutable){int i=Array.FindIndex(all,Ai);Need(i>=0&&all.Take(i).All(Silent),"Unproved earlier human -1 bank or RNG operand at "+N(row,"site"));}
        }
    }
    public sealed record QuietCarry(int?[] Vars,float?[] Floats,int[] Writes,int Seed);
    /// <summary>Late bank effects for an externally admitted no-selection quiet
    /// human root. The detector effect is owned by the authenticated detector queue;
    /// all other authored variable writers are independently evaluated. Source
    /// positive neutral silence is separately pinned. No full -1 state selection is claimed.</summary>
    public QuietCarry ContinueQuietBank(SourceCrouchRootBankFacts facts,SourceCrouchRootBankReceipt r,int? detectorWrite,byte[] sourceOpening)
    {
        ProveQuietContinuation(sourceOpening);
        Need(r.Vars[59] is -1 or 0&&detectorWrite is null or -1,"Unproved human detector latch");
        var c=new Context(facts with{PriorVars=r.Vars.Select(v=>v??0).ToArray(),PriorFloats=r.Floats.Select(v=>v??0).ToArray(),PriorKnown=r.Vars.Select(v=>v.HasValue).ToArray(),PriorFloatKnown=r.Floats.Select(v=>v.HasValue).ToArray(),Seed=r.Seed});
        c.Late=true;c.Power=r.Power;c.Life=r.Life;var sites=new List<int>();
        foreach(var row in _one.Where(x=>S(x,"kind") is "varset" or "varadd" or "varrandom"))
        {
            c.Site=N(row,"site");
            if(c.Site==95){if(detectorWrite.HasValue){c.Write(false,59,detectorWrite.Value,false);sites.Add(95);}continue;}
            var g=Guard(row,c);Need(g.HasValue,"Unproved late bank guard at "+c.Site);
            if(g==false)continue;
            Need(c.Site is 96 or 103,"Unexpected quiet human root bank writer "+c.Site);Apply(row,c,false);sites.Add(c.Site);
        }
        Need(c.Seed==r.Seed&&c.Draws.Count==0,"Quiet late bank path consumed RNG");
        return new(c.Vars,c.Floats,sites.ToArray(),c.Seed);
    }
    // The new proof boundary is limited to actual uninterrupted grounded
    // crouch-normal attacks, and the peer's authored neutral/guard preparation.
    // No hit, target, helper, pause, or receiver admission is inferred here.
    private static bool PreContactState(int state,string type,string move,bool ctrl) =>
        state switch {
            400 or 410 or 430 or 440 => type=="C"&&(move is "A" or "I")&&!ctrl,
            0 or 10 or 11 or 20 or 120 or 130 or 131 => (type is "S" or "C")&&move=="I"&&ctrl,
            _=>false
        };
    private void AdmitPreContact(SourceCrouchRootBankFacts f,bool beforeCollision)
    {
        Need(beforeCollision&&PreContactState(f.State,f.Type,f.Move,f.Ctrl)&&
            PreContactState(f.PeerState,f.PeerType,f.PeerMove,f.PeerCtrl)&&
            !(f.State>=400&&f.PeerState>=400)&&
            f.Y==0&&f.Vy==0&&f.PeerY==0&&f.PeerVy==0&&f.Life==_life&&f.PeerLife==_life&&
            f.PriorVars.Length==60&&f.PriorFloats.Length==40&&
            (f.PriorKnown==null||f.PriorKnown.Length==60)&&
            (f.PriorFloatKnown==null||f.PriorFloatKnown.Length==40)&&
            f.PriorFloats.All(float.IsFinite)&&f.PriorVars[59] is -1 or 0&&
            (f.PriorKnown==null||f.PriorKnown[59])&&f.Seed>0&&f.Seed<int.MaxValue,
            "Unproved pre-contact grounded root bank boundary");
    }
    public SourceCrouchRootBankReceipt ExecutePreContact(SourceCrouchRootBankFacts f,bool beforeCollision)
    {
        AdmitPreContact(f,beforeCollision);
        var c=new Context(f);var(a,b)=Run(_three,c);var(d,e)=Run(_two,c);
        return new(c.Vars,c.Floats,c.Seed,c.Power,c.Life,c.Draws.ToArray(),a,b,d,e);
    }
    public void ProvePreContactContinuation(byte[] sourceOpening,byte[] approach,byte[] attack)
    {
        ProveQuietContinuation(sourceOpening);
        Need(H(approach)=="1b9ba95c783cf9dd5766bed120710f45ce3c642cc3d36a09b970d2d3179362a8"&&H(attack)==SourceGroundNormalBodyProgram.CrouchFingerprint,
            "Unreviewed positive guard or crouch attack authority");
        using var g=JsonDocument.Parse(approach);using var b=JsonDocument.Parse(attack);
        var guards=g.RootElement.GetProperty("states").EnumerateArray().Where(x=>N(x,"state") is 120 or 130 or 131).ToArray();
        Need(guards.Length==3,"Unproved guard positive states");
        foreach(var row in guards.SelectMany(x=>x.GetProperty("rows").EnumerateArray())){
            Need(S(row,"kind") is "ctrlset" or "turn" or "changeanim" or "statetypeset" or "changestate","Unproved positive guard bank writer");
            Need(!row.GetRawText().Contains("random",StringComparison.OrdinalIgnoreCase)&&!row.GetRawText().Contains(":=",StringComparison.Ordinal),"Unproved guard bank or RNG mutation");
        }
        var bodies=b.RootElement.GetProperty("states").EnumerateArray().ToArray();
        Need(bodies.Select(x=>N(x,"state")).Order().SequenceEqual(new[]{400,410,430,440}),"Unproved attack positive body set");
        // All authored attack parameter bank references are literal slots; the
        // root slots not proved by the negative evaluator cannot be consumed.
        static void CheckBankReferences(JsonElement e){
            if(e.ValueKind==JsonValueKind.Object){
                if(e.TryGetProperty("kind",out var k)&&k.GetString()=="call"&&e.TryGetProperty("value",out var v)&&v.GetString()=="var"){
                    var a=e.GetProperty("args").EnumerateArray().ToArray();
                    Need(a.Length==1&&S(a[0],"kind")=="number"&&int.TryParse(S(a[0],"value"),out int slot)&&slot is >=0 and <60&&slot is not(1 or 36 or 37),
                        "Unproved attack AST masked variable reference");
                }
                foreach(var p in e.EnumerateObject())CheckBankReferences(p.Value);
            }
            else if(e.ValueKind==JsonValueKind.Array)foreach(var item in e.EnumerateArray())CheckBankReferences(item);
        }
        foreach(var row in bodies.SelectMany(x=>x.GetProperty("rows").EnumerateArray())){
            CheckBankReferences(row);string raw=row.GetRawText();
            foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(raw,@"(?<!f)\bvar\s*\(([^)]*)\)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                Need(int.TryParse(m.Groups[1].Value,out int slot)&&slot is >=0 and <60&&slot is not(1 or 36 or 37),"Unproved masked attack variable reference");
        }
    }
    public QuietCarry ContinuePreContactBank(SourceCrouchRootBankFacts facts,SourceCrouchRootBankReceipt r,int? detectorWrite,byte[] sourceOpening,bool beforeCollision)
    {
        AdmitPreContact(facts,beforeCollision);
        // Only the earlier selection is handled externally by the authentic
        // selector. Remaining mutable -1 guards use the same human proof.
        return ContinueQuietBank(facts,r,detectorWrite,sourceOpening);
    }

    /// <summary>Actual first-due contact scheduler only: the frozen source
    /// attacker and freshly admitted H receiver. Known slots and RNG continue
    /// from the previous source-owned frontier; detector no-copy is an admitted
    /// exterior condition, not an observed later bank.
    /// </summary>
    public (SourceCrouchRootBankReceipt Negative,QuietCarry Carry,int[] MaybeLateWrites) ExecuteFirstDue(SourceCrouchRootBankFacts f,SourceCrouchDueContactContext d,bool detectorNoCopy)
    {
        static bool Attack(int state,string type,string move,bool ctrl)=>(state is 400 or 410 or 430 or 440)&&type=="C"&&move=="A"&&!ctrl;
        static bool Receive(int state,string type,string move,bool ctrl)=>(state is 150 or 152 or 5000 or 5070)&&(type is "S" or "C")&&move=="H"&&!ctrl;
        Need(detectorNoCopy&&f.PriorVars.Length==60&&f.PriorFloats.Length==40&&f.PriorKnown?.Length==60&&f.PriorFloatKnown?.Length==40&&
            f.PriorKnown[59]&&f.PriorVars[59] is -1 or 0&&f.PriorFloats.All(float.IsFinite)&&
            f.Y==0&&f.Vy==0&&f.PeerY==0&&f.PeerVy==0&&f.Life==_life&&f.PeerLife==_life&&f.Seed>0&&f.Seed<int.MaxValue&&
            float.IsFinite(d.OwnHitX)&&float.IsFinite(d.PeerHitX)&&d.OwnDamage>=0&&d.OwnHitShake>=0&&
            (d.Frozen?Attack(f.State,f.Type,f.Move,f.Ctrl)&&Receive(f.PeerState,f.PeerType,f.PeerMove,f.PeerCtrl)&&f.PeerTime==0&&
                d.Pause==11&&d.ContactAge==1&&d.HitAge+d.GuardAge==1&&d.HitAge is 0 or 1&&d.GuardAge is 0 or 1&&d.TargetCount==1&&d.OwnDamage==0&&d.OwnHitX==0&&d.OwnHitShake==0:
                Receive(f.State,f.Type,f.Move,f.Ctrl)&&Attack(f.PeerState,f.PeerType,f.PeerMove,f.PeerCtrl)&&f.Time==0&&
                d.Pause==0&&d.ContactAge==0&&d.HitAge==0&&d.GuardAge==0&&d.TargetCount==0&&d.PeerHitX==0&&d.OwnHitShake is 11 or 13),
            "Unproved first-due dual-root admission");
        return RunContactStages(f,d);
    }
    /// <summary>Already-paid continuation during the strictly bounded ten-tick
    /// frozen attacker interval and the matching authored receiver shake.
    /// No new collision, foreign receiver phase, or motion is admitted.</summary>
    public (SourceCrouchRootBankReceipt Negative,QuietCarry Carry,int[] MaybeLateWrites) ExecuteFrozenContinuation(SourceCrouchRootBankFacts f,SourceCrouchDueContactContext d,int jointPause,bool detectorNoCopy)
    {
        static bool Attack(int state,string type,string move,bool ctrl)=>(state is 400 or 410 or 430 or 440)&&type=="C"&&move=="A"&&!ctrl;
        static bool Receive(int state,string type,string move,bool ctrl)=>move=="H"&&!ctrl&&(state switch{150 or 5000=>type=="S",152=>type=="C",5070=>type=="A",_=>false});
        Need((d.MeterUpperBound==null||d.MeterUpperBound is float fb&&float.IsFinite(fb)&&fb>=0&&fb<10400)&&detectorNoCopy&&jointPause is >=1 and <=10&&f.PriorVars.Length==60&&f.PriorFloats.Length==40&&f.PriorKnown?.Length==60&&f.PriorFloatKnown?.Length==40&&
            f.PriorKnown[59]&&f.PriorVars[59] is -1 or 0&&f.PriorFloats.All(float.IsFinite)&&f.Y==0&&f.Vy==0&&f.PeerY==0&&f.PeerVy==0&&
            f.Life>0&&f.Life<=_life&&f.PeerLife>0&&f.PeerLife<=_life&&f.Power>=0&&f.Power<=_power&&f.Seed>0&&f.Seed<int.MaxValue&&
            float.IsFinite(d.OwnHitX)&&float.IsFinite(d.PeerHitX)&&d.OwnDamage==0&&
            (d.Frozen?Attack(f.State,f.Type,f.Move,f.Ctrl)&&Receive(f.PeerState,f.PeerType,f.PeerMove,f.PeerCtrl)&&f.Life==_life&&f.PeerTime==11-jointPause&&
                d.Pause==jointPause&&d.ContactAge==1&&d.HitAge+d.GuardAge==1&&d.HitAge is 0 or 1&&d.GuardAge is 0 or 1&&d.TargetCount==1&&d.OwnHitX==0&&d.OwnHitShake==0:
                Receive(f.State,f.Type,f.Move,f.Ctrl)&&Attack(f.PeerState,f.PeerType,f.PeerMove,f.PeerCtrl)&&f.PeerLife==_life&&f.Time==11-jointPause&&
                d.Pause==0&&d.ContactAge==0&&d.HitAge==0&&d.GuardAge==0&&d.TargetCount==0&&d.PeerHitX==0&&
                d.OwnHitShake is >=1 and <=12&&(d.OwnHitShake+f.Time is 11 or 13)),"Unproved paid frozen dual-root continuation");
        return RunContactStages(f,d);
    }
    /// <summary>Post-freeze paid roots through the receiver's authored shake
    /// transition. The peer attack's already-stepped cursor is supplied for
    /// the receiver root, so ordered movetype and RNG cannot lag a frame.</summary>
    public (SourceCrouchRootBankReceipt Negative,QuietCarry Carry,int[] MaybeLateWrites) ExecuteThawedShake(SourceCrouchRootBankFacts f,SourceCrouchDueContactContext d,bool attacker,bool detectorNoCopy)
    {
        static bool Attack(int state,string type,string move,bool ctrl)=>(state is 400 or 410 or 430 or 440)&&type=="C"&&(move is "A" or "I")&&!ctrl;
        static bool Receive(int state,string type,string move,bool ctrl)=>move=="H"&&!ctrl&&(state switch{150 or 5000=>type=="S",152=>type=="C",5070=>type=="A",_=>false});
        Need(detectorNoCopy&&d.PeerClearEdges==true&&d.PeerHitTime.HasValue&&d.PeerHitShake is >=0 and <=2&&!d.Frozen&&d.Pause==0&&d.OwnDamage==0&&f.PriorVars.Length==60&&f.PriorFloats.Length==40&&f.PriorKnown?.Length==60&&f.PriorFloatKnown?.Length==40&&
            f.PriorKnown[59]&&f.PriorVars[59] is -1 or 0&&f.PriorFloats.All(float.IsFinite)&&f.Y==0&&f.Vy==0&&f.PeerY==0&&f.PeerVy==0&&
            f.Life>0&&f.Life<=_life&&f.PeerLife>0&&f.PeerLife<=_life&&f.Power>=0&&f.Power<=_power&&f.Seed>0&&f.Seed<int.MaxValue&&float.IsFinite(d.OwnHitX)&&float.IsFinite(d.PeerHitX)&&
            (attacker?Attack(f.State,f.Type,f.Move,f.Ctrl)&&Receive(f.PeerState,f.PeerType,f.PeerMove,f.PeerCtrl)&&f.Life==_life&&f.PeerTime is >=11 and <=13&&
                d.MeterUpperBound is float mb&&float.IsFinite(mb)&&mb>=0&&mb<10400&&d.ContactAge==f.PeerTime-10&&(d.HitAge==d.ContactAge&&d.GuardAge==0||d.GuardAge==d.ContactAge&&d.HitAge==0)&&d.TargetCount==1&&d.TargetHitId is 10 or 20&&d.OwnHitX==0&&d.OwnHitShake==0&&d.PeerHitTime>=0&&d.PeerHitShake+f.PeerTime is 11 or 13:
                Receive(f.State,f.Type,f.Move,f.Ctrl)&&Attack(f.PeerState,f.PeerType,f.PeerMove,f.PeerCtrl)&&f.PeerLife==_life&&f.Time is >=11 and <=13&&d.PeerHitShake==0&&d.PeerHitTime==-1&&
                d.ContactAge==0&&d.HitAge==0&&d.GuardAge==0&&d.TargetCount==0&&d.PeerHitX==0&&d.OwnHitShake is >=0 and <=2&&d.OwnHitShake+f.Time is 11 or 13),
            "Unproved paid thawed shake root admission");
        return RunContactStages(f,d);
    }
    /// <summary>Paid, unpaused H recovery before the receiver resumes its
    /// ordinary root. The peer attack may have already handed off to crouch
    /// on this tick; its real authored return is an input to the second root.
    /// Ground/guard/flight local trajectory is supplied by the receiver host.</summary>
    public (SourceCrouchRootBankReceipt Negative,QuietCarry Carry,int[] MaybeLateWrites) ExecutePaidRecovery(SourceCrouchRootBankFacts f,SourceCrouchDueContactContext d,bool attacker,bool detectorNoCopy)
    {
        static bool Attack(int state,string type,string move,bool ctrl)=>(state is 400 or 410 or 430 or 440)&&type=="C"&&(move is "A" or "I")&&!ctrl;
        static bool Receive(int state,string type,string move,bool ctrl)=>move=="H"&&!ctrl&&(state switch{151 or 5001=>type=="S",153=>type=="C",5071=>type=="A",_=>false});
        Need(detectorNoCopy&&d.PeerClearEdges==true&&d.PeerHitTime.HasValue&&d.PeerHitShake==0&&d.OwnHitShake==0&&!d.Frozen&&d.Pause==0&&d.OwnDamage==0&&
            f.PriorVars.Length==60&&f.PriorFloats.Length==40&&f.PriorKnown?.Length==60&&f.PriorFloatKnown?.Length==40&&
            f.PriorKnown[59]&&f.PriorVars[59] is -1 or 0&&f.PriorFloats.All(float.IsFinite)&&
            new[]{f.X,f.Y,f.Vx,f.Vy,f.PeerX,f.PeerY,f.PeerVy,d.OwnHitX,d.PeerHitX}.All(float.IsFinite)&&
            f.Life>0&&f.Life<=_life&&f.PeerLife>0&&f.PeerLife<=_life&&f.Power>=0&&f.Power<=_power&&f.Seed>0&&f.Seed<int.MaxValue&&
            (attacker?Attack(f.State,f.Type,f.Move,f.Ctrl)&&Receive(f.PeerState,f.PeerType,f.PeerMove,f.PeerCtrl)&&f.Life==_life&&f.Y==0&&f.Vy==0&&
                d.MeterUpperBound is float mb&&float.IsFinite(mb)&&mb>=0&&mb<10400&&d.ContactAge>0&&
                (d.HitAge==d.ContactAge&&d.GuardAge==0||d.GuardAge==d.ContactAge&&d.HitAge==0)&&d.TargetCount==1&&d.TargetHitId is 10 or 20&&
                d.OwnHitX==0&&d.PeerHitTime>=-1&&(f.PeerState!=5001||d.PeerSlideTime is >=0)&&(f.PeerState!=5071||d.PeerHitYAcceleration is float ya&&float.IsFinite(ya)&&ya>0):
                Receive(f.State,f.Type,f.Move,f.Ctrl)&&(Attack(f.PeerState,f.PeerType,f.PeerMove,f.PeerCtrl)||f.PeerState==11&&f.PeerType=="C"&&f.PeerMove=="I"&&f.PeerCtrl)&&
                f.PeerLife==_life&&f.PeerY==0&&f.PeerVy==0&&d.PeerHitTime==-1&&d.ContactAge==0&&d.HitAge==0&&d.GuardAge==0&&d.TargetCount==0&&d.PeerHitX==0),
            "Unproved paid H recovery root admission");
        return RunContactStages(f,d);
    }
    /// <summary>Paid return after the receiver no longer owns a hurt root.
    /// Both actors are idle by MoveType, but the attacking body may still be
    /// uncontrollable. No target identity, freeze, damage debt or later source
    /// selection is admitted. Caller supplies the actual ordered peer body.</summary>
    public (SourceCrouchRootBankReceipt Negative,QuietCarry Carry,int[] MaybeLateWrites) ExecutePaidIdle(SourceCrouchRootBankFacts f,SourceCrouchDueContactContext d,bool attacker,bool detectorNoCopy)
    {
        static bool Attack(int state,string type,bool ctrl)=>state is 400 or 410 or 430 or 440&&type=="C"&&!ctrl;
        static bool Receive(int state,string type,bool ctrl)=>ctrl&&(state is 0 or 20?type=="S":state is 11 or 140&&type=="C");
        Need(detectorNoCopy&&d.PeerClearEdges==true&&d.PeerHitTime==-1&&d.PeerHitShake==0&&d.OwnHitShake==0&&!d.Frozen&&d.Pause==0&&d.OwnDamage==0&&d.TargetCount==0&&d.TargetHitId==0&&
            f.Move=="I"&&f.PeerMove=="I"&&f.PriorVars.Length==60&&f.PriorFloats.Length==40&&f.PriorKnown?.Length==60&&f.PriorFloatKnown?.Length==40&&f.PriorKnown[59]&&f.PriorVars[59] is -1 or 0&&f.PriorFloats.All(float.IsFinite)&&
            f.Y==0&&f.Vy==0&&f.PeerY==0&&f.PeerVy==0&&new[]{f.X,f.Vx,f.PeerX,d.OwnHitX,d.PeerHitX}.All(float.IsFinite)&&f.Life>0&&f.Life<=_life&&f.PeerLife>0&&f.PeerLife<=_life&&f.Power>=0&&f.Power<=_power&&f.Seed>0&&f.Seed<int.MaxValue&&
            (attacker?Attack(f.State,f.Type,f.Ctrl)&&Receive(f.PeerState,f.PeerType,f.PeerCtrl)&&f.Life==_life&&f.Vx==0&&d.OwnHitX==0&&d.ContactAge>0&&
                (d.HitAge==d.ContactAge&&d.GuardAge==0||d.GuardAge==d.ContactAge&&d.HitAge==0)&&d.MeterUpperBound is float mb&&float.IsFinite(mb)&&mb>=0&&mb<10400:
                Receive(f.State,f.Type,f.Ctrl)&&(Attack(f.PeerState,f.PeerType,f.PeerCtrl)||f.PeerState==11&&f.PeerType=="C"&&f.PeerCtrl)&&f.PeerLife==_life&&
                d.ContactAge==0&&d.HitAge==0&&d.GuardAge==0&&d.PeerHitX==0),"Unproved paid idle root admission");
        return RunContactStages(f,d);
    }
    /// <summary>Receiver tail after the authored attack has returned to
    /// source crouch. Target custody follows actual hurt/idle reaction, not
    /// the old attack ledger. All source motion and command facts remain
    /// caller-owned, and the original edge-writing controller must be
    /// demonstrably inactive without an invented edge distance.</summary>
    public (SourceCrouchRootBankReceipt Negative,QuietCarry Carry,int[] MaybeLateWrites) ExecutePaidTail(SourceCrouchRootBankFacts f,SourceCrouchDueContactContext d,bool attacker,bool detectorNoCopy)
    {
        static bool A(int s,string t,string m,bool c)=>s==11&&t=="C"&&m=="I"&&c;
        static bool R(int s,string t,string m,bool c)=>s switch{
            5001=>t=="S"&&m=="H"&&!c,
            5071=>t=="A"&&m=="H"&&!c,
            5100 or 5101 or 5110=>t=="L"&&m=="H"&&!c,
            5120=>t=="L"&&m=="I"&&!c,
            0 or 20=>t=="S"&&m=="I"&&c,
            11 or 140=>t=="C"&&m=="I"&&c,_=>false};
        Need(detectorNoCopy&&d.PeerClearEdges==true&&!d.Frozen&&d.Pause==0&&d.OwnDamage==0&&d.OwnHitShake==0&&d.PeerHitShake==0&&d.PeerHitTime.HasValue&&d.ContactAge==0&&d.HitAge==0&&d.GuardAge==0&&
            f.PriorVars.Length==60&&f.PriorFloats.Length==40&&f.PriorKnown?.Length==60&&f.PriorFloatKnown?.Length==40&&f.PriorKnown[59]&&f.PriorVars[59] is -1 or 0&&f.PriorFloats.All(float.IsFinite)&&
            new[]{f.X,f.Y,f.Vx,f.Vy,f.PeerX,f.PeerY,f.PeerVy,d.OwnHitX,d.PeerHitX}.All(float.IsFinite)&&
            f.Life>0&&f.Life<=_life&&f.PeerLife>0&&f.PeerLife<=_life&&f.Power>=0&&f.Power<=_power&&f.Seed>0&&f.Seed<int.MaxValue&&
            (attacker?A(f.State,f.Type,f.Move,f.Ctrl)&&R(f.PeerState,f.PeerType,f.PeerMove,f.PeerCtrl)&&f.Life==_life&&f.Y==0&&f.Vx==0&&f.Vy==0&&d.OwnHitX==0&&!d.RecoveryHelperZero&&
                d.TargetCount==(f.PeerMove=="H"?1:0)&&(d.TargetCount==0?d.TargetHitId==0:d.TargetHitId is 10 or 20)&&
                d.MeterUpperBound is float mb&&float.IsFinite(mb)&&mb>=0&&mb<10400&&
                (f.PeerState!=5001||d.PeerSlideTime is >=0):
                R(f.State,f.Type,f.Move,f.Ctrl)&&A(f.PeerState,f.PeerType,f.PeerMove,f.PeerCtrl)&&f.PeerLife==_life&&f.PeerY==0&&f.PeerVy==0&&d.PeerHitX==0&&d.PeerHitTime==-1&&d.TargetCount==0&&d.TargetHitId==0&&d.RecoveryHelperZero&&f.PriorKnown[4]&&f.PriorVars[4]==0),"Unproved paid receiver-tail root admission");
        return RunContactStages(f,d,true);
    }
    private (SourceCrouchRootBankReceipt Negative,QuietCarry Carry,int[] MaybeLateWrites) RunContactStages(SourceCrouchRootBankFacts f,SourceCrouchDueContactContext d,bool tail=false)
    {
        var c=new Context(f){Due=d};var(a,b)=Run(_three,c);var(e,g)=Run(_two,c);
        var receipt=new SourceCrouchRootBankReceipt(c.Vars.ToArray(),c.Floats.ToArray(),c.Seed,c.Power,c.Life,c.Draws.ToArray(),a,b,e,g);
        c.Late=true;var sites=new List<int>();var maybeSites=new List<int>();
        foreach(var row in _one.Where(x=>S(x,"kind") is "varset" or "varadd" or "varrandom"))
        {
            if(!DueEligible(row,c))continue;
            c.Site=N(row,"site");if(c.Site==95)continue;
            var pass=Guard(row,c);
            if(pass==false)continue;
            // Command helper 99999 recovery query is not source-owned yet. Only
            // these bounded literal var(3) writes can be conditionally admitted;
            // preserve the unknown mask rather than reading observed future var(3).
            if(!pass.HasValue){Need(c.Site is 47 or 50 or 54,"Unproved first-due late bank guard at "+c.Site);Apply(row,c,true);maybeSites.Add(c.Site);continue;}
            Need(c.Site is 47 or 50 or 54 or 96 or 103||tail&&c.Site is 100 or 102,"Unproved first-due late writer "+c.Site);Apply(row,c,false);sites.Add(c.Site);
        }
        Need(c.Seed==receipt.Seed&&c.Draws.Count==receipt.Draws.Length,"First-due late writer consumed RNG");
        return(receipt,new(c.Vars,c.Floats,sites.ToArray(),c.Seed),maybeSites.ToArray());
    }

    public SourceCrouchRootBankReceipt Execute(SourceCrouchRootBankFacts f)
    {
        Need(f.State==11&&f.Type=="C"&&f.PriorKnown==null&&f.PriorFloatKnown==null,"Unproved historical crouch bank boundary");
        return ExecuteQuiet(f);
    }
    /// <summary>Additional controlled idle-root lanes; explicit prior-bank masks retain
    /// unresolved slots without injecting future observation values.</summary>
    public SourceCrouchRootBankReceipt ExecuteQuiet(SourceCrouchRootBankFacts f)=>ExecuteQuietCore(f,null);
    internal SourceCrouchRootBankReceipt ExecuteGroundPosture(SourceCrouchRootBankFacts f,QuietCarry peer)=>ExecuteQuietCore(f,peer);
    private SourceCrouchRootBankReceipt ExecuteQuietCore(SourceCrouchRootBankFacts f,QuietCarry? peer)
    {
        Need((f.State is 0 or 10 or 11 or 20||peer!=null&&f.State==12&&f.Previous is 10 or 11&&(f.Time==0&&f.Type=="C"||f.Time is >=1 and <=4&&f.Type=="S"))&&f.Type is "S" or "C"&&f.Move=="I"&&f.Ctrl&&f.Y==0&&f.Vy==0&&f.PeerMove=="I"&&f.PeerType is "S" or "C"&&f.PeerY==0&&f.PeerVy==0&&f.PeerLife==_life&&f.Life==_life&&f.PriorVars.Length==60&&f.PriorFloats.Length==40&&(f.PriorKnown==null||f.PriorKnown.Length==60)&&(f.PriorFloatKnown==null||f.PriorFloatKnown.Length==40)&&f.PriorFloats.All(float.IsFinite)&&f.PriorVars[59] is -1 or 0&&f.Seed>0&&f.Seed<int.MaxValue,"Unproved quiet crouch bank boundary");
        var c=new Context(f){GroundPeer=peer};var(a,b)=Run(_three,c);var(d,e)=Run(_two,c);
        return new(c.Vars,c.Floats,c.Seed,c.Power,c.Life,c.Draws.ToArray(),a,b,d,e);
    }
}
