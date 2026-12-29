using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningNegativeOnePeer(int State,int Time,string Type,string Move,int Life,int Proj,int Var24,float Y,float Vy,string Author,int[] Effects);
public sealed record SourceOpeningNegativeOneFacts(SourceOpeningBank Bank,int Id,int Seat,int Owner,int State,int PreviousState,int Time,int Anim,int AnimTime,
    IReadOnlyDictionary<int,int> Elem,int Phase,int RoundsExisted,bool Alive,bool Hitpause,bool Ctrl,string Type,string Move,int Seed,bool Single,
    int NumEnemy,int NumPartner,int NumProj,int NumTarget,bool InGuardDist,int Facing,float Y,float Vx,float Vy,int Power,int PowerMax,int Life,int LifeMax,
    int MoveContact,int MoveHit,int MoveGuarded,int MoveReversed,float P2BodyX,float P2BodyY,float P2DistX,float P2DistY,int BackEdge,int BackBody,int FrontBody,
    bool HitShakeOver,int HitTime,int[] Effects,SourceOpeningNegativeOnePeer Peer);
public sealed record SourceOpeningNegativeOneWrite(int Site,int Slot,int Value);
public sealed record SourceOpeningNegativeOneReceipt(SourceOpeningBank Bank,int State,int Time,int Anim,int Air,int AnimTime,bool Ctrl,int Seed,int Visited,int[] Fired,
    SourceOpeningNegativeOneWrite[] Writes,SourceOrderedNegativeResult Detector);

/// <summary>Original ordered -1 source for quiet human opening/idle only.
/// Source -2 is the bank authority, the current physical clock supplies
/// named commands, and the existing detector program owns creation and latch.
/// Active transfers, targets, AI helper routes and unproved operands refuse.</summary>
public sealed class SourceOpeningRootNegativeOneProgram
{
    public const string Fingerprint=SourceOpeningRootPositiveProgram.Fingerprint;
    public const string OpeningFingerprint=SourceOpeningRootPositiveProgram.OpeningFingerprint;
    private readonly JsonElement[] _rows;
    private SourceOpeningRootNegativeOneProgram(JsonElement[] rows)=>_rows=rows;
    private static void Need(bool ok,string why)=>SourceOrderedActorQueue.Require(ok,why);
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static int B(bool b)=>b?1:0;
    private static int I(object? n)=>n switch{int i=>i,float f when float.IsFinite(f)=>checked((int)f),null=>0,_=>throw new ArgumentException("Unproved -1 integer.")};
    private static float F(object? n)=>n switch{int i=>i,float f=>f,null=>0,_=>throw new ArgumentException("Unproved -1 float.")};
    private static bool T(object? n)=>n switch{int i=>i!=0,float f=>f!=0,null=>false,_=>throw new ArgumentException("Unproved -1 truth.")};
    private static bool Is(JsonElement e,string k,string v)=>S(e,"kind")==k&&S(e,"value")==v;
    public static SourceOpeningRootNegativeOneProgram Parse(byte[] data,string pin)
    {
        Need(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant()==pin,"Unreviewed root -1 source.");
        using var doc=JsonDocument.Parse(data);var d=doc.RootElement;
        Need(N(d,"format")==1&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign -1 source.");
        var rows=d.GetProperty("negative").EnumerateArray().Single(x=>N(x,"state")==-1).GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
        Need(rows.Length==236&&rows.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,236))&&S(rows[86],"kind")=="helper"&&S(rows[95],"kind")=="varset","Unproved negative one row order.");
        return new(rows);
    }
    internal SourceOpeningNegativeOneReceipt Run(SourceOrderedOpeningInputSession host,int id,SourceOpeningNegativeOneFacts f)
    {
        var a=host.Queue.Current(id);var p=f.Peer;var input=host.RootBank(a.Seat);
        Need(a.Slot==0&&a.Key0&&host.Queue.OwnsSource(a.Seat)&&f.Id==id&&f.Seat==a.Seat&&f.Owner==a.Seat&&(f.State is 5900 or 190 or 191 or 192 or 193 or 0||host.WalkLinked&&f.State==20||host.OwnsNormal(f.State)||host.PaymentLinked&&f.State==5000||host.RecoveryLinked&&f.State==5001)&&
            f.Type=="S"&&(f.Move=="I"||host.NormalLinked&&f.Move=="A"||host.PaymentLinked&&f.Move=="H")&&f.Alive&&(!f.Hitpause||host.PaymentLinked)&&f.Single&&f.RoundsExisted==0&&f.Time>=0&&f.Phase is >=0 and <=2&&
            f.NumEnemy==1&&f.NumPartner==0&&f.NumProj==0&&(host.PaymentLinked?(host.RecoveryLinked?f.NumTarget is 0 or 1:f.NumTarget==(f.MoveContact>0?1:0)):f.NumTarget==0)&&(!f.InGuardDist||host.NormalLinked)&&f.Y==0&&(f.Vx==0||host.WalkLinked&&Math.Abs(f.Vx)<=(host.RecoveryLinked?(host.HeavyLinked&&f.State==5001?10.5f:6f):3.16796875f))&&f.Vy==0&&
            (host.PaymentLinked?f.MoveContact==f.MoveHit&&f.MoveHit>=0&&f.MoveHit<=(host.RecoveryLinked?SourceOpeningNormalProgram.HitContactLimit(f.State,host.KickNormalLinked):host.ThawLinked?3:1):f.MoveContact==0&&f.MoveHit==0)&&f.MoveGuarded==0&&f.MoveReversed==0&&(f.Life==f.LifeMax||host.FreezeLinked&&(f.State==5000||host.RecoveryLinked&&(f.State==5001||f.State==0||host.ContinuationLinked&&(f.State==20||host.OwnsNormal(f.State))))&&f.Life>0&&f.Life<f.LifeMax)&&f.LifeMax==1000&&
            p.Type=="S"&&(p.Move=="I"||host.NormalLinked&&p.Move=="A"||host.PaymentLinked&&p.Move=="H")&&p.Life>0&&p.Proj==0&&(p.State is 5900 or 190 or 191 or 192 or 193 or 0||host.WalkLinked&&p.State==20||host.OwnsNormal(p.State)||host.PaymentLinked&&p.State==5000||host.RecoveryLinked&&p.State==5001)&&
            (StringComparer.OrdinalIgnoreCase.Equals(p.Author,"TightRiam")||p.Author=="ikaruga"&&host.Queue.OwnsSource(1-a.Seat))&&f.Seed>0&&f.Seed<int.MaxValue&&
            f.Bank.Vars.SequenceEqual(input.Vars)&&f.Bank.Floats.SequenceEqual(input.Floats)&&input.Vars[59] is -1 or 0,
            "Unproved quiet root -1 boundary.");
        var bank=new SourceOpeningBank((int[])input.Vars.Clone(),(float[])input.Floats.Clone());
        var commands=host.NamedForCurrent(id).ToHashSet(StringComparer.Ordinal);
        var fired=new List<int>();var writes=new List<SourceOpeningNegativeOneWrite>();int visited=0,site=-1;
        int Count(int hid)=>hid<=0?host.Queue.Actors.Count(x=>x.Seat==a.Seat&&x.Slot>0&&!x.Marked):host.Queue.Count(a.Seat,hid);
        object? Eval(JsonElement e,int depth=0)
        {
            Need(depth<100,"-1 AST depth.");string k=S(e,"kind"),v=S(e,"value");var x=e.GetProperty("args");
            object? E(int i)=>Eval(x[i],depth+1);
            if(k=="number")return v.Contains('.')?(object)float.Parse(v,CultureInfo.InvariantCulture):int.Parse(v,CultureInfo.InvariantCulture);
            if(k=="string")return v;
            if(k=="symbol")return v switch{
                "ishelper"=>0,"numenemy"=>f.NumEnemy,"numhelper"=>Count(0),"numpartner"=>f.NumPartner,"numproj"=>f.NumProj,
                "roundstate"=>f.Phase,"stateno"=>f.State,"prevstateno"=>f.PreviousState,"statetype"=>f.Type,"movetype"=>f.Move,
                "p2statetype"=>p.Type,"p2movetype"=>p.Move,"p2life"=>p.Life,"ctrl"=>B(f.Ctrl),"inguarddist"=>B(f.InGuardDist),
                "life"=>f.Life,"lifemax"=>f.LifeMax,"power"=>f.Power,"powermax"=>f.PowerMax,"time"=>f.Time,"anim"=>f.Anim,"animtime"=>f.AnimTime,
                "movecontact"=>f.MoveContact,"movehit"=>f.MoveHit,"moveguarded"=>f.MoveGuarded,"movereversed"=>f.MoveReversed,
                "teammode"=>"single","single"=>"single","turns"=>"turns","pos y"=>f.Y,"vel x"=>f.Vx,"vel y"=>f.Vy,"facing"=>f.Facing,
                "p2bodydist x"=>f.P2BodyX,"p2bodydist y"=>f.P2BodyY,"p2dist x"=>f.P2DistX,"p2dist y"=>f.P2DistY,
                "backedgedist"=>f.BackEdge,"backedgebodydist"=>f.BackBody,"frontedgebodydist"=>f.FrontBody,"hitshakeover"=>B(f.HitShakeOver),"hittime"=>f.HitTime,
                "id"=>id,_=>throw new ArgumentException("Unproved -1 symbol "+v)};
            if(k=="unary"){var n=E(0);return v switch{"!"=>B(!T(n)),"-"=>n is float ff?(object)-ff:checked(-I(n)),_=>throw new ArgumentException("Unproved -1 unary.")};}
            if(k=="interval"){
                var n=E(0);var l=E(1);var h=E(2);Need(v is "=[]" or "!=[]","Unproved -1 interval.");
                bool inside=n!=null&&l!=null&&h!=null&&F(n)>=F(l)&&F(n)<=F(h);return B(v=="=[]"?inside:!inside);
            }
            if(k=="binary"){
                if(Is(x[0],"symbol","command")){Need(S(x[1],"kind")=="string"&&v is "=" or "!=","Unproved -1 command.");return B(commands.Contains(S(x[1],"value"))==(v=="="));}
                var l=E(0);if(v=="&&")return B(T(l)&&T(E(1)));if(v=="||")return B(T(l)||T(E(1)));var r=E(1);
                if(v is "=" or "!=" or "<" or ">" or "<=" or ">="){
                    if(l==null||r==null)return B(v=="!=");
                    if(l is string||r is string){Need(v is "=" or "!=","Unproved -1 string compare.");bool eq=l is string ls&&r is string rs&&StringComparer.OrdinalIgnoreCase.Equals(ls,rs);return B(v=="="?eq:!eq);}
                    int cmp=l is float||r is float?F(l).CompareTo(F(r)):I(l).CompareTo(I(r));
                    return B(v switch{"="=>cmp==0,"!="=>cmp!=0,"<"=>cmp<0,">"=>cmp>0,"<="=>cmp<=0,_=>cmp>=0});
                }
                if(l==null||r==null)return null;
                if(l is float||r is float){float n=F(l),m=F(r);if(v=="/"&&m==0)return null;return v switch{"+"=>n+m,"-"=>n-m,"*"=>n*m,"/"=>n/m,_=>throw new ArgumentException("Unproved -1 float operation.")};}
                int i=I(l),j=I(r);if(v=="/"&&j==0)return null;
                return v switch{"+"=>checked(i+j),"-"=>checked(i-j),"*"=>checked(i*j),"/"=>i/j,_=>throw new ArgumentException("Unproved -1 integer operation.")};
            }
            if(k=="call"){
                if(v=="ifelse")return T(E(0))?E(1):E(2);
                int slot=I(E(0));
                return v switch{"var" when slot>=0&&slot<60=>(object)bank.Vars[slot],"fvar" when slot>=0&&slot<40=>bank.Floats[slot],
                    "ishelper"=>0,"numhelper"=>Count(slot),"numexplod"=>f.Effects.Count(n=>n==slot),
                    "animelemtime"=>f.Elem.TryGetValue(slot,out int dt)?dt:null,"floor"=>checked((int)MathF.Floor(F(E(0)))),
                    _=>throw new ArgumentException("Unproved -1 call "+v)};
            }
            if(k=="legacy-animelem"){
                Need(v==">=","Unproved -1 legacy element comparator.");
                return B(f.Elem.TryGetValue(I(E(0)),out int dt)&&dt>=I(E(1)));
            }
            if(k=="redirect"){
                var who=x[0];var q=x[1];string subject=S(who,"value"),kind=S(q,"kind"),symbol=S(q,"value");var qa=q.GetProperty("args");
                if(subject=="helper"){
                    int hid=I(Eval(who.GetProperty("args")[0],depth+1));Need(kind=="call"&&symbol=="var","Unlinked -1 helper query.");int slot=I(Eval(qa[0],depth+1));var live=host.Queue.LiveHelpers(a.Seat,hid);
                    Need(live.Length==1&&slot>=0&&slot<60,"Unproved -1 helper identity.");
                    if(hid==30000){Need(slot==59,"Unknown detector slot.");return live[0].Var59;}
                    Need(hid is 40000 or 99999 or 7600 or 9900 or 7500 or 7510,"Unlinked -1 helper program "+hid);return host.BodyState(live[0].Id).Vars[slot];
                }
                if(subject=="root"){Need(kind=="symbol"&&symbol=="id","Unlinked -1 root redirect.");return id;}
                Need(subject is "enemy" or "enemynear","Unlinked -1 peer selector.");
                if(S(who,"kind")=="call")Need(I(Eval(who.GetProperty("args")[0],depth+1))==0,"Unproved -1 peer index.");
                if(kind=="symbol")return symbol switch{"stateno"=>p.State,"time"=>p.Time,"statetype"=>p.Type,"movetype"=>p.Move,"life"=>p.Life,"numproj"=>p.Proj,"pos y"=>p.Y,"vel y"=>p.Vy,"authorname"=>p.Author,_=>throw new ArgumentException("Unproved -1 peer symbol "+symbol)};
                Need(kind=="call","Unproved -1 peer call.");
                int ps=I(Eval(qa[0],depth+1));return symbol switch{"var" when ps==24=>p.Var24,"numexplod"=>p.Effects.Count(n=>n==ps),_=>throw new ArgumentException("Unproved -1 peer function "+symbol)};
            }
            throw new ArgumentException("Unproved reached -1 operand "+k+"/"+v);
        }
        bool Guard(int index){site=index;visited++;var r=_rows[index];try{if(f.Hitpause&&!r.GetProperty("params").EnumerateArray().Any(x=>x[0].GetString()=="ignorehitpause"&&x[1].GetString()=="1"))return false;return r.GetProperty("all").EnumerateArray().All(e=>T(Eval(e)))&&r.GetProperty("groups").EnumerateArray().Any(g=>g.EnumerateArray().All(e=>T(Eval(e))));}catch(ArgumentException e){throw new ArgumentException($"Root -1 site {index}: {e.Message}",e);}}
        void Row(int index){
            if(!Guard(index))return;fired.Add(index);var r=_rows[index];string kind=S(r,"kind");
            Need(kind=="varset"&&index is 96 or 103,"Reached unlinked root -1 controller "+index+"/"+kind);
            var ps=r.GetProperty("params").EnumerateArray().ToDictionary(z=>z[0].GetString()!,z=>z[1].GetString()!);
            int slot=index==96?58:51;int val=int.Parse(ps[$"var({slot})"],CultureInfo.InvariantCulture);
            bank.Vars[slot]=val;writes.Add(new(index,slot,val));
        }
        for(int i=0;i<86;i++){
            if(host.NormalLinked&&(i==67||host.NearNormalLinked&&i==66||host.KickNormalLinked&&i==70||host.FarKickLinked&&i==71||host.NearHeavyPunchFirstLinked&&i==68||host.HeavyLinked&&i==69||host.NearHeavyKickLinked&&i==72||host.FarHeavyKickLinked&&i==73)){if(!Guard(i))continue;
                Need(f.State==0&&f.Ctrl&&f.Move=="I"&&(input.Vars[59]==-1||i==73&&host.FarHeavyKickLinked&&input.Vars[59]==0)&&(i==73?f.P2BodyX>48&&commands.Contains("b"):i==72?f.P2BodyX<=48&&commands.Contains("b"):i is 68 or 69?(i==68?f.P2BodyX<=34:f.P2BodyX>34)&&commands.Contains("y"):i is 70 or 71?(i==70?f.P2BodyX<=28:f.P2BodyX>28)&&commands.Contains("a"):(i==66?f.P2BodyX<=16:f.P2BodyX>16)&&commands.Contains("x")),"Unproved original far normal transfer.");
                int target=int.Parse(_rows[i].GetProperty("params").EnumerateArray().Single(x=>x[0].GetString()=="value")[1].GetString()!);Need(host.OwnsNormal(target),"Unlinked source-selected state");fired.Add(i);var early=host.Queue.NegativeSelectedLight(id,target,host.NearNormalLinked,host.KickNormalLinked,host.FarKickLinked,host.HeavyLinked,host.NearHeavyKickLinked,host.FarHeavyKickLinked,host.NearHeavyPunchFirstLinked);return new(bank,target,0,f.Anim,f.Elem[1],f.AnimTime,f.Ctrl,f.Seed,visited,fired.ToArray(),writes.ToArray(),early);
            }Row(i);
        }
        bool creates=Guard(86);if(creates)fired.Add(86);bool copies=false;
        var result=host.Queue.NegativeOrdered(id,child=>{
            Need((child!=null)==creates,"-1 detector create guard disagreement.");
            for(int i=87;i<95;i++)Row(i);
            copies=Guard(95);if(copies)fired.Add(95);
        },f.Hitpause);
        Need(copies==(result.Write!=null),"-1 detector copy guard disagreement.");
        if(result.Write!=null){
            bank.Vars[59]=host.Queue.Actor(id).Var59;writes.Add(new(95,59,bank.Vars[59]));
        }
        for(int i=96;i<236;i++)Row(i);
        return new(bank,f.State,f.Time,f.Anim,f.Elem[1],f.AnimTime,f.Ctrl,f.Seed,visited,fired.ToArray(),writes.ToArray(),result);
    }
}
