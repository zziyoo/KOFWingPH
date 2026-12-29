using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningNegativePeer(int State,int Time,string Type,string Move,int Life,float X,float Y,float VelY,
    float Yaccel,float BackEdge,float FrontEdge,int Hide,int Var24,int Var43,float Float21,float Float35,int[] Effects,bool Ctrl,bool HitShakeOver,float HitYaccel,int HitTime,int SlideTime,int HitDamage,int HitShakeTime,string Name="Zero",string Author="TightRiam",SourceOpeningBank? OwnedBank=null,float HitVelX=0);
public sealed record SourceOpeningNegativeFacts(SourceOpeningRootBoundary Boundary,int Seed,int Power,int Life,int LifeMax,
    int State,int Time,int Anim,int AnimTime,IReadOnlyDictionary<int,int> Elem,int GameTime,string Type,string Move,bool Ctrl,
    float Vx,float Vy,float BodyX,float BodyY,int Attack,float[] AttackMul,int MoveContact,int MoveHit,int MoveGuarded,int MoveReversed,
    int NumEnemy,int NumPartner,int NumProj,int Target10,int Target20,int Target30,int[] Effects,SourceOpeningNegativePeer Peer,int EffectTotal,int EffectMax,float CustomDefense,bool DefenseDelay,int HitAnimType,int HitDamage);
public sealed record SourceOpeningNegativeRequest(int Site,string Kind,int? Id=null,float? Value=null,bool? Allocated=null,float[]? Arguments=null);
public sealed record SourceOpeningRootDraw(int Site,int Before,int After,int Lo,int Hi,int Value);
public sealed record SourceOpeningNegativeReceipt(SourceOpeningBank Bank,int Seed,int Draws,int Power,int Life,float[] AttackMul,
    int[] Effects,SourceOrderedActor[] Created,int[] Fired,SourceOpeningNegativeRequest[] Requests,float CustomDefense,bool DefenseDelay,int EffectTotal,SourceOpeningRootDraw[] RngDraws);

/// <summary>Reviewed actual root -2 row interpreter in the quiet first-round
/// domain. Source helper creation executes in the existing ordered host at
/// its original row group, not in a separate simulated actor registry. Root
/// -3 input, peer/world facts, logical marker allocation and external RNG
/// prefix are explicit boundaries; no full authoritative battle claim.</summary>
public sealed class SourceOpeningRootNegativeProgram
{
    private const string Reviewed="e90ccaa2e1e3672a757b90efddb78544a00834da477cddacecd723abf0f3f83e";
    private const string BodyPin="c2ed5d7b4189afeda31dcac0eb80f1cc4c431af180c45706ae66a66b3e23e3ab";
    private sealed record Row(int Site,string Kind,JsonElement All,JsonElement Groups,Dictionary<string,string> Params,JsonElement Effect);
    private readonly Row[] _rows;
    public string Fingerprint=>Reviewed;
    public string OpeningFingerprint=>BodyPin;
    private SourceOpeningRootNegativeProgram(Row[] rows)=>_rows=rows;
    private static void Need(bool condition,string detail)=>SourceOrderedActorQueue.Require(condition,detail);
    private static string S(JsonElement e,string key)=>e.GetProperty(key).GetString()!;
    private static int N(JsonElement e,string key)=>e.GetProperty(key).GetInt32();
    public static SourceOpeningRootNegativeProgram Parse(byte[] product,string pin)
    {
        Need(pin==Reviewed&&Convert.ToHexString(SHA256.HashData(product)).ToLowerInvariant()==pin,"Unreviewed root -2 source.");
        using var doc=JsonDocument.Parse(product);var d=doc.RootElement;
        Need(N(d,"format")==1&&S(d,"body")==BodyPin&&S(d,"opening")=="1102cdeafaa905b679f0d5cbd1b0cd7fe703e4a80c40c847a326b037b2d0fc14"
            &&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign root -2 authority.");
        var extra=d.GetProperty("extraCreators").EnumerateArray().ToArray();
        Need(extra.Select(e=>N(e,"id")).SequenceEqual(new[]{7530,8100})&&extra.All(e=>S(e.GetProperty("header"),"movetype")=="I"),"Unproved extra creator header.");
        var rows=d.GetProperty("rows").EnumerateArray().Select(r=>new Row(N(r,"site"),S(r,"kind"),r.GetProperty("all").Clone(),r.GetProperty("groups").Clone(),
            r.GetProperty("params").EnumerateArray().ToDictionary(p=>p[0].GetString()!,p=>p[1].GetString()!,StringComparer.Ordinal),r.GetProperty("effect").Clone())).ToArray();
        Need(rows.Length==193&&rows.Select(r=>r.Site).SequenceEqual(Enumerable.Range(0,193)),"Root -2 source row ordering.");
        return new(rows);
    }
    private sealed class Context
    {
        public readonly SourceOpeningNegativeFacts Facts;
        public readonly SourceOrderedOpeningInputSession Host;
        public readonly int RootId;
        public readonly SourceOpeningBank Bank;
        public readonly HashSet<string> Commands;
        public readonly List<int> Effects;
        public readonly List<SourceOpeningNegativeRequest> Requests=[];
        public readonly List<int> Fired=[];
        public readonly List<SourceOpeningRootDraw> RngDraws=[];public int CurrentSite;
        public readonly List<SourceOrderedActor> Created=[];
        public readonly float[] AttackMul;
        public int Seed,Draws,Power,Life,EffectTotal;
        public float CustomDefense;public bool DefenseDelay;
        public Dictionary<int,int>? ShadowCounts;
        public Context(SourceOpeningNegativeFacts facts,SourceOrderedOpeningInputSession host,int root)
        {
            Facts=facts;Host=host;RootId=root;Bank=new((int[])facts.Boundary.Vars.Clone(),(float[])facts.Boundary.Floats.Clone());
            Commands=host.NamedForCurrent(root).ToHashSet(StringComparer.Ordinal);
            Effects=facts.Effects.ToList();Seed=facts.Seed;Power=facts.Power;Life=facts.Life;AttackMul=(float[])facts.AttackMul.Clone();EffectTotal=facts.EffectTotal;CustomDefense=facts.CustomDefense;DefenseDelay=facts.DefenseDelay;
        }
        public int Draw(int lo,int hi){
            Need(Seed>0&&Seed<int.MaxValue&&lo>=0&&lo<=hi&&hi<=1000,"Unproved root RNG range.");
            int before=Seed;int w=Seed/127773;Seed=checked((Seed-w*127773)*16807-w*2836);
            if(Seed<=0)Seed+=int.MaxValue-(Seed==0?1:0);
            int value=lo+Seed/(int.MaxValue/(hi-lo+1)+1);Draws++;RngDraws.Add(new(CurrentSite,before,Seed,lo,hi,value));return value;
        }
        public int Count(int id)=>ShadowCounts is {} s&&s.TryGetValue(id,out int n)?n:Host.Queue.Count(Facts.Boundary.Seat,id);
        public SourceOpeningActorBody Config(){
            var a=Host.Queue.LiveHelpers(Facts.Boundary.Seat,40000);
            Need(a.Length==1,"Missing or ambiguous source Config.");
            return Host.BodyState(a[0].Id);
        }
    }
    private static int I(object? n)=>n switch{int i=>i,float f when float.IsFinite(f)=>checked((int)f),null=>0,_=>throw new ArgumentException("Unproved root integer.")};
    private static float F(object? n)=>n switch{int i=>i,float f when float.IsFinite(f)=>f,null=>0,_=>throw new ArgumentException("Unproved root float.")};
    private static bool T(object? n)=>n switch{int i=>i!=0,float f=>f!=0,null=>false,string=>false,_=>throw new ArgumentException("Unproved root truth.")};
    private static int B(bool b)=>b?1:0;
    private static bool Is(JsonElement e,string k,string v)=>S(e,"kind")==k&&S(e,"value")==v;
    private static object Num(string v)=>v.Contains('.')?(object)float.Parse(v,CultureInfo.InvariantCulture):int.Parse(v,CultureInfo.InvariantCulture);
    private static int Slot(JsonElement e){Need(S(e,"kind")=="number","Unproved variable slot.");return I(Num(S(e,"value")));}
    private static object Bank(JsonElement e,int[] ints,float[] floats){
        Need(S(e,"kind")=="call"&&e.GetProperty("args").GetArrayLength()==1,"Unproved bank redirect.");
        int n=Slot(e.GetProperty("args")[0]);return S(e,"value") switch{"var" when n>=0&&n<60=>(object)ints[n],"fvar" when n>=0&&n<40=>floats[n],_=>throw new ArgumentException("Foreign bank slot.")};
    }
    private static object Compare(string op,object? a,object? b)
    {
        if(a is string||b is string){
            bool eq=a is string x&&b is string y&&StringComparer.OrdinalIgnoreCase.Equals(x,y);
            Need(op is "=" or "!=","Unproved ordered string comparison.");return B(op=="="?eq:!eq);
        }
        int cmp=a is float||b is float?F(a).CompareTo(F(b)):I(a).CompareTo(I(b));
        return B(op switch{"="=>cmp==0,"!="=>cmp!=0,"<"=>cmp<0,">"=>cmp>0,"<="=>cmp<=0,">="=>cmp>=0,_=>throw new ArgumentException("Unknown comparison.")});
    }
    private static object? MathOp(string op,object? a,object? b)
    {
        if(a is not float&&b is not float){
            int x=I(a),y=I(b);
            if((op=="/"||op=="%")&&y==0)return null;
            return op switch{"+"=>(object)checked(x+y),"-"=>checked(x-y),"*"=>checked(x*y),"/"=>x/y,"%"=>x%y,"**"=>checked((int)Math.Pow(x,y)),_=>throw new ArgumentException("Unknown root arithmetic "+op)};
        }
        float u=F(a),v=F(b);if((op=="/"||op=="%")&&v==0)return null;
        float r=op switch{"+"=>u+v,"-"=>u-v,"*"=>u*v,"/"=>u/v,"%"=>u%v,"**"=>MathF.Pow(u,v),_=>throw new ArgumentException("Unknown root arithmetic "+op)};
        Need(float.IsFinite(r),"Nonfinite root arithmetic.");return r;
    }
    private static object? Peer(JsonElement e,Context c)
    {
        var p=c.Facts.Peer;string k=S(e,"kind"),v=S(e,"value");var args=e.GetProperty("args");
        if(k=="symbol")return v switch{
            "name"=>p.Name,"authorname"=>p.Author,"stateno"=>p.State,"time" or "statetime"=>p.Time,"statetype"=>p.Type,"movetype"=>p.Move,
            "life"=>p.Life,"pos x"=>p.X,"pos y"=>p.Y,"vel y"=>p.VelY,"backedgedist"=>p.BackEdge,"frontedgedist"=>p.FrontEdge,
            "backedgebodydist" when c.Host.RecoveryLinked=>(int)(p.BackEdge-16),"frontedgebodydist" when c.Host.RecoveryLinked=>(int)(p.FrontEdge-15),
            "ctrl"=>B(p.Ctrl),"hitshakeover"=>B(p.HitShakeOver),"teammode"=>"single",_=>throw new ArgumentException("Unproved peer symbol "+v)};
        Need(k=="call"&&args.GetArrayLength()==1,"Unproved peer call.");
        if(v=="const"){Need(Is(args[0],"symbol","movement.yaccel"),"Foreign peer constant");return p.Yaccel;}
        if(v=="gethitvar")return S(args[0],"value") switch{"yaccel"=>(object)p.HitYaccel,"hittime"=>p.HitTime,"slidetime"=>p.SlideTime,"damage"=>p.HitDamage,"hitshaketime"=>p.HitShakeTime,"xvel"=>p.HitVelX,_=>throw new ArgumentException("Foreign peer hit fact")};
        int i=Slot(args[0]);return v switch{
            "var" when p.OwnedBank!=null&&i>=0&&i<60=>p.OwnedBank.Vars[i],"fvar" when p.OwnedBank!=null&&i>=0&&i<40=>p.OwnedBank.Floats[i],"var" when i==24=>p.Var24,"var" when i==37=>p.Hide,"var" when i==43=>p.Var43,
            "fvar" when i==21=>p.Float21,"fvar" when i==35=>p.Float35,"numexplod"=>p.Effects.Count(x=>x==i),
            _=>throw new ArgumentException("Unproved peer call "+v+"/"+i)};
    }
    private static object? Eval(JsonElement e,Context c,int depth=0)
    {
        Need(depth<100,"Root AST depth.");
        string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");var f=c.Facts;var b=f.Boundary;
        object? E(int i)=>Eval(a[i],c,depth+1);
        switch(k){
            case "number":return Num(v);
            case "string":return v;
            case "symbol":return v switch{
                "alive"=>B(b.Alive),"ishelper"=>0,"numenemy"=>f.NumEnemy,"numpartner"=>f.NumPartner,"numproj"=>f.NumProj,
                "roundstate"=>b.Phase,"roundno"=>1,"roundsexisted"=>b.RoundsExisted,"stateno"=>f.State,"p2stateno"=>f.Peer.State,
                "statetype"=>f.Type,"movetype"=>f.Move,"p2statetype"=>f.Peer.Type,"p2movetype"=>f.Peer.Move,
                "time"=>f.Time,"gametime"=>f.GameTime,"anim"=>f.Anim,"animtime"=>f.AnimTime,"ctrl"=>B(f.Ctrl),
                "movecontact"=>f.MoveContact,"movehit"=>f.MoveHit,"moveguarded"=>f.MoveGuarded,"movereversed"=>f.MoveReversed,
                "life"=>c.Life,"lifemax"=>f.LifeMax,"power"=>c.Power,"palno"=>b.Pal,"p2name"=>f.Peer.Name,"p4name"=>"",
                "teammode"=>"single","single"=>"single","simul"=>"simul","turns"=>"turns",
                "pos x"=>b.X,"pos y"=>b.Y,"vel x"=>f.Vx,"vel y"=>f.Vy,"facing"=>b.Facing,"p2bodydist x"=>f.BodyX,"p2bodydist y"=>f.BodyY,
                "hitpausetime"=>B(b.Hitpause),"projcontact" or "projhit" or "projguarded" or "matchover" or "winko" or "lose"=>0,
                "random"=>c.Draw(0,999),_=>throw new ArgumentException("Unproved root operand "+v)};
            case "unary":var operand=E(0);return v switch{"!"=>B(!T(operand)),"+"=>operand,"-"=>operand is float n?(object)-n:checked(-I(operand)),_=>throw new ArgumentException("Unknown unary root.")};
            case "binary":
                if(Is(a[0],"symbol","command")){
                    Need(S(a[1],"kind")=="string"&&v is "=" or "!=","Unproved CMD query.");
                    return B(c.Commands.Contains(S(a[1],"value"))==(v=="="));
                }
                object? left=E(0);
                if(v=="&&")return B(T(left)&&T(E(1)));
                if(v=="||")return B(T(left)||T(E(1)));
                object? right=E(1);
                return v is "=" or "!=" or "<" or ">" or "<=" or ">="?Compare(v,left,right):MathOp(v,left,right);
            case "interval":
                var x=E(0);var lo=E(1);var hi=E(2);
                bool inside=T(Compare(v[^2]=='['?">=":">",x,lo))&&T(Compare(v[^1]==']'?"<=":"<",x,hi));
                return B(v.StartsWith("=")?inside:!inside);
            case "group":return v=="&&"?B(a.EnumerateArray().All(y=>T(Eval(y,c,depth+1)))):B(a.EnumerateArray().Any(y=>T(Eval(y,c,depth+1))));
            case "assign":
                Need(v==":="&&S(a[0],"kind")=="call","Unproved mutable root trigger.");
                int slot=Slot(a[0].GetProperty("args")[0]);object? value=E(1);
                string name=S(a[0],"value");
                if(name=="var"){Need(slot>=0&&slot<60&&slot!=59,"Unproved root trigger integer write");return c.Bank.Vars[slot]=I(value);}
                Need(name=="fvar"&&slot>=0&&slot<40,"Unproved root trigger float write");return c.Bank.Floats[slot]=F(value);
            case "call":
                switch(v){
                    case "var":case "fvar":return Bank(e,c.Bank.Vars,c.Bank.Floats);
                    case "numhelper":return c.Count(I(E(0)));
                    case "numexplod":return c.Effects.Count(i=>i==I(E(0)));
                    case "numtarget":return I(E(0)) switch{0=>f.Target10+f.Target20+f.Target30,10=>f.Target10,20=>f.Target20,30=>f.Target30,_=>throw new ArgumentException("Foreign target query.")};
                    case "projguardedtime":case "projhittime":
                        Need(c.Host.ThawLinked&&f.NumProj==0&&I(E(0))==1000,"Unproved projectile contact clock.");return -1;
                    case "ishelper":return 0;
                    case "animelemtime":return f.Elem.TryGetValue(I(E(0)),out int et)?et:null;
                    case "const":Need(Is(a[0],"symbol","data.attack"),"Foreign root constant");return f.Attack;
                    case "gethitvar":return S(a[0],"value") switch{"animtype"=>f.HitAnimType,"damage"=>f.HitDamage,_=>throw new ArgumentException("Unproved hit fact")};
                    case "ifelse":case "cond":return T(E(0))?E(1):E(2);
                    case "floor":return checked((int)MathF.Floor(F(E(0))));
                    case "ceil":return checked((int)MathF.Ceiling(F(E(0))));
                    case "abs":var n=E(0);return n is float ff?(object)MathF.Abs(ff):Math.Abs(I(n));
                    default:throw new ArgumentException("Unproved reached root call "+v);
                }
            case "redirect":
                if(Is(a[0],"symbol","enemy")||Is(a[0],"symbol","enemynear")||
                    (Is(a[0],"call","enemy")||Is(a[0],"call","enemynear"))&&I(Eval(a[0].GetProperty("args")[0],c,depth+1))==0)return Peer(a[1],c);
                if(Is(a[0],"call","helper")){
                    int id=Slot(a[0].GetProperty("args")[0]);if(c.Host.PaymentLinked&&id==99999){var helpers=c.Host.Queue.LiveHelpers(c.Facts.Boundary.Seat,id);Need(helpers.Length==1,"Unproved source recovery helper.");var h=c.Host.BodyState(helpers[0].Id);return Bank(a[1],h.Vars,h.Floats);}
                    Need(id==40000,"Unproved root helper reference.");
                    var cfg=c.Config();return Bank(a[1],cfg.Vars,cfg.Floats);
                }
                throw new ArgumentException("Unproved root redirect "+a[0]);
            default:throw new ArgumentException("Unproved root AST "+k);
        }
    }
    private static bool Fires(Row r,Context c)=>r.All.EnumerateArray().All(x=>T(Eval(x,c)))&&r.Groups.EnumerateArray().Any(g=>g.EnumerateArray().All(x=>T(Eval(x,c))));
    private static readonly int[] CreatorIds=[40000,7600,99999,9900,7500,7510];
    private void Creators(Context c)
    {
        // The six ordinary source creators run in their existing ordered host
        // block, after rows 0-13. Row 17 is an actual Null controller.
        var f=c.Facts;var b=f.Boundary;
        var counts=CreatorIds.ToDictionary(i=>i,i=>c.Count(i));
        var created=c.Host.CreateFromRoot(c.RootId,b with {Vars=c.Bank.Vars,Floats=c.Bank.Floats});
        c.Created.AddRange(created);
        c.ShadowCounts=counts;
        foreach(var r in _rows.Skip(14).Take(7)){
            c.CurrentSite=r.Site;bool fired=(!b.Hitpause||r.Params.GetValueOrDefault("ignorehitpause")=="1")&&Fires(r,c);if(!fired)continue;c.Fired.Add(r.Site);
            if(r.Kind=="null")continue;
            Need(r.Kind=="helper","Unexpected source creator block");
            int id=I(Eval(r.Effect.GetProperty("id"),c));
            var actor=created.SingleOrDefault(x=>x.Source==id);
            c.Requests.Add(new(r.Site,r.Kind,id,Allocated:actor is not null));
            if(actor is not null)counts[id]++;
        }
        c.ShadowCounts=null;
        Need(created.All(a=>c.Requests.Any(r=>r.Kind=="helper"&&r.Id==a.Source&&r.Allocated==true))
            &&counts.All(x=>c.Count(x.Key)==x.Value),"Source creator block output drift.");
    }
    internal SourceOpeningNegativeReceipt Run(SourceOrderedOpeningInputSession host,int rootId,SourceOpeningNegativeFacts f)
    {
        ArgumentNullException.ThrowIfNull(f);
        var b=f.Boundary;var p=f.Peer;
        Need((f.State is 5900 or 190 or 191 or 192 or 193 or 0||host.WalkLinked&&f.State==20||host.OwnsNormal(f.State)||host.PaymentLinked&&f.State==5000||host.RecoveryLinked&&f.State==5001)&&(p.State is 5900 or 190 or 191 or 192 or 193 or 0||host.WalkLinked&&p.State==20||host.OwnsNormal(p.State)||host.PaymentLinked&&p.State==5000||host.RecoveryLinked&&p.State==5001)
            &&f.Type=="S"&&(f.Move=="I"||host.NormalLinked&&f.Move=="A"||host.PaymentLinked&&f.Move=="H")&&p.Type=="S"&&(p.Move=="I"||host.NormalLinked&&p.Move=="A"||host.PaymentLinked&&p.Move=="H")&&b.RoundsExisted==0&&b.Phase is >=0 and <=2
            &&b.Alive&&(!b.Hitpause||host.PaymentLinked)&&(f.Life==f.LifeMax||host.FreezeLinked&&(f.State==5000||host.RecoveryLinked&&(f.State==5001||f.State==0||host.ContinuationLinked&&(f.State==20||host.OwnsNormal(f.State))))&&f.Life>0&&f.Life<f.LifeMax)&&p.Life>0&&f.NumEnemy==1&&f.NumPartner==0
            &&f.NumProj==0&&(host.PaymentLinked?(host.RecoveryLinked?f.Target10 is 0 or 1:f.Target10==(f.MoveContact>0?1:0))&&f.MoveHit==f.MoveContact&&f.MoveContact>=0&&f.MoveContact<=(host.RecoveryLinked?SourceOpeningNormalProgram.HitContactLimit(f.State,host.KickNormalLinked):host.ThawLinked?3:1):f.Target10==0&&f.MoveContact==0&&f.MoveHit==0)&&f.Target20==0&&f.Target30==0&&f.MoveGuarded==0&&f.MoveReversed==0
            &&f.Power is >=0 and <=3000&&f.Seed>0&&f.Seed<int.MaxValue&&f.Attack>0&&f.AttackMul.Length==4&&f.AttackMul.All(float.IsFinite)
            &&b.Vars.Length==60&&b.Floats.Length==40&&b.Floats.All(float.IsFinite)&&f.EffectTotal>=f.Effects.Length&&f.EffectMax>0&&float.IsFinite(f.CustomDefense)&&f.CustomDefense>0,"Unproved quiet root -2 boundary.");
        var c=new Context(f,host,rootId);
        foreach(var r in _rows){
            try{
                c.CurrentSite=r.Site;if(r.Site==14){Creators(c);continue;}
                if(r.Site is >14 and <=20)continue;
                if(b.Hitpause&&r.Params.GetValueOrDefault("ignorehitpause")!="1")continue;
                if(!Fires(r,c))continue;c.Fired.Add(r.Site);
                if(r.Kind=="playsnd"){Need(host.FreezeLinked&&f.State==5000&&f.Time==1&&r.Site==141&&r.Params["value"]=="s11,1 + (GetHitVar(AnimType) >= 1)"&&r.Params["channel"]=="12"&&(f.HitAnimType==0||host.HeavyLinked&&f.HitAnimType==2),"Unproved receiver sound request.");c.Requests.Add(new(r.Site,r.Kind,Arguments:[11,f.HitAnimType>=1?2:1,12]));continue;}
                if(r.Kind=="afterimage"){Need(host.PaymentLinked&&f.Move=="H"&&r.Site==136&&r.Params.GetValueOrDefault("time")=="1","Unproved receiver afterimage request.");c.Requests.Add(new(r.Site,r.Kind,Value:1));continue;}
                if(r.Kind=="nothitby"){Need(host.PaymentLinked&&b.Hitpause&&r.Site==122&&r.Params.GetValueOrDefault("value")=="SCA","Unproved paused NotHitBy request.");c.Requests.Add(new(r.Site,r.Kind,Value:1,Arguments:[7]));continue;}
                var e=r.Effect;Need(e.ValueKind==JsonValueKind.Object,"Unproved reached source controller "+r.Kind);
                switch(r.Kind){
                    case "null":break;
                    case "varset":case "varadd":
                        int slot=N(e,"slot");bool add=r.Kind=="varadd";object? value=Eval(e.GetProperty("value"),c);
                        if(e.GetProperty("float").GetBoolean()){Need(slot>=0&&slot<40,"Foreign float slot");c.Bank.Floats[slot]=(add?c.Bank.Floats[slot]:0)+F(value);}
                        else{Need(slot>=0&&slot<60&&slot!=59,"Foreign integer slot");c.Bank.Vars[slot]=checked((add?c.Bank.Vars[slot]:0)+I(value));}
                        break;
                    case "varrandom":
                        int si=N(e,"slot");Need(si>=0&&si<60&&si!=59,"Foreign random target");
                        c.Bank.Vars[si]=c.Draw(N(e,"lo"),N(e,"hi"));c.Requests.Add(new(r.Site,r.Kind,si,c.Bank.Vars[si]));break;
                    case "lifeset":
                        c.Life=I(Eval(e.GetProperty("value"),c));Need(c.Life>0&&c.Life<=f.LifeMax,"Unproved root LifeSet.");
                        c.Requests.Add(new(r.Site,r.Kind,Value:c.Life));break;
                    case "powerset":
                        c.Power=I(Eval(e.GetProperty("value"),c));Need(c.Power is >=0 and <=3000,"Unproved root power request.");
                        c.Requests.Add(new(r.Site,r.Kind,Value:c.Power));break;
                    case "explod":
                        int eid=I(Eval(e.GetProperty("id"),c));
                        Need(r.Site==0&&eid==78412&&!c.Effects.Contains(eid),"Unproved source marker");
                        // In this proved quiet original fixture the logical
                        // marker allocates; never render its absent AIR sprite.
                        bool allocated=c.EffectTotal<f.EffectMax;
                        if(allocated){c.Effects.Add(eid);c.EffectTotal++;}
                        c.Requests.Add(new(r.Site,r.Kind,eid,Allocated:allocated));break;
                    case "attackmulset":
                        float mul=F(Eval(e.GetProperty("value"),c));Array.Fill(c.AttackMul,mul);c.Requests.Add(new(r.Site,r.Kind,Value:mul));break;
                    case "defencemulset":
                        float dv=F(Eval(e.GetProperty("value"),c));Need(dv>0,"Unproved source defence multiplier");
                        // Native MUGEN compatibility defaults: reciprocal and on-hit.
                        c.CustomDefense=1f/dv;c.DefenseDelay=true;
                        c.Requests.Add(new(r.Site,r.Kind,Value:dv));break;
                    case "helper":
                        int hid=I(Eval(e.GetProperty("id"),c));
                        bool key=r.Params["keyctrl"]=="1";
                        Need(r.Site==135&&hid==8100&&key||r.Site==26&&hid==7530&&!key,"Unlinked reached root helper.");
                        var child=c.Host.Queue.Spawn(c.RootId,hid,SourceOrderedActorQueue.Idle,key);
                        if(child is not null)c.Created.Add(child);
                        c.Requests.Add(new(r.Site,r.Kind,hid,Allocated:child is not null));break;
                    case "removeexplod":
                        int rem=I(Eval(e.GetProperty("id"),c));c.Effects.RemoveAll(x=>x==rem);c.Requests.Add(new(r.Site,r.Kind,rem));break;
                    case "displaytoclipboard":case "appendtoclipboard":
                        c.Requests.Add(new(r.Site,r.Kind,Arguments:e.GetProperty("values").EnumerateArray().Select(x=>F(Eval(x,c))).ToArray()));break;
                    case "assertspecial":case "stopsnd":
                        c.Requests.Add(new(r.Site,r.Kind));break;
                    default:throw new ArgumentException("Unlinked reached root request "+r.Kind);
                }
            }catch(ArgumentException ex){throw new ArgumentException($"Root -2 site {r.Site}: {ex.Message}",ex);}
        }
        Need(c.Bank.Floats.All(float.IsFinite),"Nonfinite root bank.");
        return new(c.Bank,c.Seed,c.Draws,c.Power,c.Life,c.AttackMul,c.Effects.ToArray(),c.Created.ToArray(),c.Fired.ToArray(),c.Requests.ToArray(),c.CustomDefense,c.DefenseDelay,c.EffectTotal,c.RngDraws.ToArray());
    }
}
