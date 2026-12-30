using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

// Isolated body verification after an actual physical native contact. The
// native boundary provides the receiver pose, not the subsequent trajectory.
void Check(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
uint Bits(string s)=>BitConverter.SingleToUInt32Bits(float.Parse(s,CultureInfo.InvariantCulture));
int N(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
var bind=File.ReadAllBytes(args[0]);
Check(Convert.ToHexString(SHA256.HashData(bind)).Equals("5D9EA3E20D9666A416EE9D8D95613A0C9A4C605B490BF65529D83465679B7295"),"contact binding identity");
using var doc=JsonDocument.Parse(bind);var b=doc.RootElement;
var body=SourceBorrowedBody.Parse(File.ReadAllBytes(args[1]),S(b,"bodySha256"));
int entry=b.GetProperty("entry").GetInt32(),origin=b.GetProperty("origin").GetInt32();
int pause=b.GetProperty("receiverPause").GetInt32();
uint Eval(JsonElement e)
{
    var a=e.GetProperty("args");uint Arg(int n)=>Eval(a[n]);
    return (S(e,"kind"),S(e,"value")) switch{
        ("number",var v)=>Bits(v),
        ("unary","-")=>SourceFloat32.Negate(Arg(0)),
        ("binary","-")=>SourceFloat32.Add(Arg(0),SourceFloat32.Negate(Arg(1))),
        // This bounded no-MAX physical tape did not activate MAX (var40=0).
        ("call","var") when S(a[0],"kind")=="number"&&S(a[0],"value")=="40"=>0,
        ("call","ifelse")=>SourceFloat32.Sign(Arg(0))!=0?Arg(1):Arg(2),
        _=>throw new InvalidDataException("unsupported contact expression")};
}
var baseX=Eval(b.GetProperty("groundVelocity")[0]);
Check(baseX==Eval(b.GetProperty("airVelocity")[0]),"velocity source branch mismatch");
int cases=0,ticks=0,settlements=0;
foreach(string path in args.Skip(2))
{
    Dictionary<string,string[]>? prev=null;
    BorrowedBodyCursor? cursor=null;
        string label=path;
    bool done=false;
    int lifeBefore=0,frame=0,loss=0;
    foreach(string line in File.ReadLines(path))
    {
        if(!line.StartsWith("Q80 "))continue;
        var row=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var f=row.Skip(2).ToDictionary(w=>w.Split('=',2)[0],w=>w.Split('=',2)[1].Split('/'));
        int n=N(f["D"][0]);label=path+":"+row[1];
        if(cursor==null&&!done&&n==entry)
        {
            Check(prev!=null&&N(prev["D"][0])!=entry&&N(f["A"][0])==origin&&N(f["D"][1])==0,"actual contact entry "+label);
            Check(f["owners"][2]=="false"&&f["owners"][3]=="true","actual owner transfer "+label);
            Check(N(f["shake"][0])==pause&&N(f["pause"][1])==0,"source receiver hitshake and active clock "+label);
            // Native GetHitVar xvel = authored X * -attacker-facing (equal localcoord).
            uint hitX=N(f["A"][9])==1?SourceFloat32.Negate(baseX):baseX;
            Check(hitX==Bits(f["ghv"][0]),"source-derived hit velocity "+label);
            lifeBefore=N(f["life"][1]);Check(N(prev!["life"][1])==lifeBefore,"contact payment should not precede body entry");
            cursor=body.Enter(Bits(f["D"][5]),Bits(f["D"][7]),N(f["D"][9]),N(f["D"][2]),0,true,hitX,pause);
            frame=N(row[1]);cases++;
        }
        else if(cursor!=null)
        {
            var restore=JsonSerializer.Deserialize<BorrowedBodyCursor>(JsonSerializer.Serialize(cursor))!;
            var c=body.Step(cursor);
            Check(c==body.Step(restore),"restore mismatch "+label);
            cursor=c;ticks++;
            Check(c.Ticks==N(row[1])-frame&&N(f["pause"][1])==0,"active body tick "+label);
            Check(c.State==n,"borrowed state "+label);
            if(c.Ticks==1){loss=lifeBefore-N(f["life"][1]);Check(loss>0,"actual contact settlement "+label);settlements++;}
            Check(N(f["life"][1])==lifeBefore-loss,"duplicate damage inside borrowed body "+label);
            if(c.Returned)
            {
                Check(n==5120&&f["owners"][2]=="true","explicit SelfState boundary "+label);
                cursor=null;done=true;break;
            }
            var d=f["D"];
            Check(c.Time==N(d[1])&&c.Animation==N(d[2])&&c.Element==N(d[10]),"authored state/AIR clock "+label);
            Check(c.X==Bits(d[5])&&c.Y==Bits(d[7])&&c.VX==Bits(d[6])&&c.VY==Bits(d[8]),"binary32 body motion "+label);
            Check(f["owners"][2]=="false"&&c.AnimationOwner==(f["owners"][3]=="true"?"receiver":"issuer"),"state/AIR seat ownership "+label);
            Check(c.Mask==N(f["wake1"][0]),"source body protection "+label);
            if(c.State==entry)Check(N(f["shake"][0])==Math.Max(0,pause-c.Ticks),"source hitshake decrement "+label);
        }
        prev=f;
    }
    Check(done,"missing authored return "+path);
}
Console.WriteLine($"{cases} physical contact boundaries, {ticks} shared body ticks/restores, {settlements} once-only observed contact payments; attacker and common wake not executed by Core.");
