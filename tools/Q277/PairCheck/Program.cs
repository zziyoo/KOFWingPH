using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

void Check(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
uint B(float f)=>BitConverter.SingleToUInt32Bits(f);
float F(uint bits)=>BitConverter.UInt32BitsToSingle(bits);
uint U(string s)=>B(float.Parse(s,CultureInfo.InvariantCulture));
int N(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
var pair=File.ReadAllBytes(args[0]);var binding=File.ReadAllBytes(args[1]);var body=File.ReadAllBytes(args[2]);
const string pairHash="3ECCAC0959D15AA2B23DA8408A5DF176602CF7D72CC13B6513DAD64F44DDE242";
using var pairDoc=JsonDocument.Parse(pair);var p=pairDoc.RootElement;
Check(Convert.ToHexString(SHA256.HashData(binding)).Equals(S(p,"contactSha256"),StringComparison.OrdinalIgnoreCase),"contact identity");
var program=SourceBorrowedPairProgram.Parse(pair,pairHash,body);
var badWire=pair.ToArray();badWire[0]^=1;
try{SourceBorrowedPairProgram.Parse(badWire,pairHash,body);throw new InvalidDataException("accepted altered product");}
catch(ArgumentException){}
using var bind=JsonDocument.Parse(binding);var b=bind.RootElement;
int entry=b.GetProperty("entry").GetInt32(),origin=b.GetProperty("origin").GetInt32();
int pause=b.GetProperty("receiverPause").GetInt32();
uint Eval(JsonElement e)
{
    var a=e.GetProperty("args");uint Arg(int n)=>Eval(a[n]);
    return (S(e,"kind"),S(e,"value")) switch{
        ("number",var v)=>U(v),("unary","-")=>SourceFloat32.Negate(Arg(0)),
        ("binary","-")=>SourceFloat32.Add(Arg(0),SourceFloat32.Negate(Arg(1))),
        ("call","var") when S(a[0],"kind")=="number"&&S(a[0],"value")=="40"=>0,
        ("call","ifelse")=>SourceFloat32.Sign(Arg(0))!=0?Arg(1):Arg(2),
        _=>throw new InvalidDataException("unsupported contact expression")};
}
var hit=Eval(b.GetProperty("groundVelocity")[0]);
Check(hit==Eval(b.GetProperty("airVelocity")[0]),"ground/air X mismatch");
int cases=0,ticks=0,pushes=0,settlements=0,rejected=0;
foreach(string path in args.Skip(3))
{
    SourceBorrowedPairEntry? trusted=null;SourceBorrowedPairCursor? cursor=null;bool done=false;
    int start=0,life=0,loss=0; Dictionary<string,string[]>? prev=null;
    foreach(string line in File.ReadLines(path))
    {
        if(!line.StartsWith("Q80 "))continue;
        var row=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var f=row.Skip(2).ToDictionary(w=>w.Split('=',2)[0],w=>w.Split('=',2)[1].Split('/'));
        var a=f["A"];var d=f["D"];var where=path+":"+row[1];
        if(cursor==null&&!done&&N(d[0])==entry&&N(d[1])==0)
        {
            Check(prev!=null&&N(prev["D"][0])!=entry&&N(a[0])==origin&&f["owners"][2]=="false"&&f["owners"][3]=="true","physical hit boundary "+where);
            Check(N(f["shake"][0])==pause&&N(f["pause"][1])==0,"receiver clock boundary "+where);
            uint hitX=N(a[9])==1?SourceFloat32.Negate(hit):hit;
            Check(hitX==U(f["ghv"][0]),"source hit X "+where);
            life=N(f["life"][1]);Check(N(prev!["life"][1])==life,"settlement not before contact");
            trusted=new(U(a[5]),U(a[7]),U(a[6]),N(a[9]),N(a[0]),N(a[2]),N(a[1]),N(a[1]),N(f["pause"][0]),N(f["mode"][0]),
                U(d[5]),U(d[7]),N(d[9]),N(d[2]),0,true,hitX,pause);
            cursor=program.Enter(trusted);start=N(row[1]);cases++;
        }
        else if(cursor!=null)
        {
            Check(f["input"].All(x=>N(x)==0),"unsupported non-neutral continuation "+where);
            var restore=JsonSerializer.Deserialize<SourceBorrowedPairCursor>(JsonSerializer.Serialize(cursor))!;
            var next=program.Step(trusted!,cursor);
            Check(next==program.Step(trusted!,restore),"restore mismatch "+where);
            if(next.Ticks==3){
                foreach(var bad in new[]{cursor with{Peer=cursor.Peer with{X=B(F(cursor.Peer.X)+1)}},cursor with{Receiver=cursor.Receiver with{X=B(F(cursor.Receiver.X)+1)}},cursor with{Pushes=cursor.Pushes+1},cursor with{Peer=cursor.Peer with{Clock=cursor.Peer.Clock+1}}}){
                    try{program.Step(trusted!,bad);throw new InvalidDataException("accepted tampered cursor");}
                    catch(ArgumentException){rejected++;}
                }
                try{program.Step(trusted! with{PeerX=B(F(trusted!.PeerX)+1)},cursor);throw new InvalidDataException("accepted altered trusted entry");}
                catch(ArgumentException){rejected++;}
            }
            cursor=next;ticks++;
            var x=next.Peer;var y=next.Receiver;
            Check(next.Ticks==N(row[1])-start,"active ticks "+where);
            Check(x.State==N(a[0])&&x.Time==N(a[1])&&x.Animation==N(a[2])&&x.Element==N(a[10])&&x.Pause==N(f["pause"][0]),"peer state/clock "+where);
            Check(x.X==U(a[5])&&x.Y==U(a[7])&&x.VX==U(a[6]),$"peer position {where}: expected {F(U(a[5])):R}, got {F(x.X):R}");
            Check(y.State==N(d[0]),"receiver state "+where);
            if(next.Ticks==1){loss=life-N(f["life"][1]);Check(loss>0,"observed payment");settlements++;}
            Check(N(f["life"][1])==life-loss,"duplicate observed damage "+where);
            if(next.Overlap!=0){pushes++;Console.WriteLine($"{Path.GetFileName(Path.GetDirectoryName(path))} tick {row[1]} push {F(next.Overlap):R}");}
            if(y.Returned)
            {
                Check(f["owners"][2]=="true"&&y.X==U(d[5])&&y.Y==U(d[7]),"SelfState handoff pose "+where);
                try{program.Step(trusted!,next);throw new InvalidDataException("accepted after SelfState");}
                catch(ArgumentException){rejected++;}
                cursor=null;done=true;break;
            }
            Check(y.Time==N(d[1])&&y.Animation==N(d[2])&&y.Element==N(d[10]),"receiver AIR clock "+where);
            Check(y.X==U(d[5])&&y.Y==U(d[7])&&y.VX==U(d[6])&&y.VY==U(d[8]),$"receiver pose {where}: expected {F(U(d[5])):R}, got {F(y.X):R}");
            Check(f["owners"][2]=="false"&&y.AnimationOwner==(f["owners"][3]=="true"?"receiver":"issuer")&&y.Mask==N(f["wake1"][0]),"borrowed ownership/protection "+where);
        }
        prev=f;
    }
    Check(done,"missing source handoff "+path);
}
Console.WriteLine($"{cases} physical contacts, {ticks} full pair ticks/restores, {pushes} pair push events, {settlements} observed once-only payments, {rejected} receipt/entry/handoff mutations rejected; wrong product rejected.");
Check(cases==10&&ticks==686&&rejected==60,"unexpected matrix");
