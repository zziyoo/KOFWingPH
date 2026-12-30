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
var wake=File.ReadAllBytes(args[0]);var pair=File.ReadAllBytes(args[1]);var binding=File.ReadAllBytes(args[2]);var body=File.ReadAllBytes(args[3]);var gateWire=File.ReadAllBytes(args[4]);
const string wakeHash="8D6179056B33DFC83C6D545C8E61A5D4FBFDEA74F5666D09B0642B80AE6E0240";
using var wakeDoc=JsonDocument.Parse(wake);var w=wakeDoc.RootElement;
using var pairDoc=JsonDocument.Parse(pair);var p=pairDoc.RootElement;
Check(Convert.ToHexString(SHA256.HashData(binding)).Equals(S(p,"contactSha256"),StringComparison.OrdinalIgnoreCase),"contact identity");
var program=SourceOwnedWakeProgram.Parse(wake,wakeHash,pair,body);
const string gateHash="962518A393E54270FF91174465BD912AA28BFDB99382192764E50356FF7D7D74";
var gate=SourceBorrowedContactGate.Parse(gateWire,gateHash,pair,binding);
var badGate=gateWire.ToArray();badGate[0]^=1;
try{SourceBorrowedContactGate.Parse(badGate,gateHash,pair,binding);throw new InvalidDataException("accepted altered gate");}catch(ArgumentException){}
var badWire=wake.ToArray();badWire[0]^=1;
try{SourceOwnedWakeProgram.Parse(badWire,wakeHash,pair,body);throw new InvalidDataException("accepted altered wake product");}catch(ArgumentException){}
using var bind=JsonDocument.Parse(binding);var b=bind.RootElement;
int entry=b.GetProperty("entry").GetInt32(),origin=b.GetProperty("origin").GetInt32(),pause=b.GetProperty("receiverPause").GetInt32();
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
int cases=0,ticks=0,ownTicks=0,pushes=0,settlements=0,rejected=0,controls=0,gateRejects=0;
foreach(string path in args.Skip(5))
{
    SourceOwnedWakeEntry? trusted=null;SourceOwnedRecoveryCursor? cursor=null;bool done=false,wasControl=false;
    int start=0,life=0,loss=0;Dictionary<string,string[]>? prev=null;
    foreach(string line in File.ReadLines(path))
    {
        if(!line.StartsWith("Q80 "))continue;
        var row=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var f=row.Skip(2).ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'));
        var a=f["A"];var d=f["D"];var where=path+":"+row[1];
        if(cursor==null&&!done&&N(d[0])==entry&&N(d[1])==0)
        {
            Check(prev!=null&&N(prev["D"][0])!=entry&&N(a[0])==origin&&f["owners"][2]=="false"&&f["owners"][3]=="true","physical hit boundary "+where);
            Check(N(f["shake"][0])==pause&&N(f["pause"][1])==0,"receiver clock boundary "+where);
            uint hitX=N(a[9])==1?SourceFloat32.Negate(hit):hit;Check(hitX==U(f["ghv"][0]),"source hit X");
            life=N(f["life"][1]);Check(N(prev!["life"][1])==life,"settlement before contact");
            var candidate=new SourceBorrowedContactCandidate(S(b,"owner"),S(b,"receiver"),N(a[0]),N(a[2]),N(prev["A"][1]),N(a[11]),N(f["hitdef"][0]),
                U(a[5]),U(a[7]),N(a[9]),N(f["mode"][0]),N(prev["D"][0]),N(d[2]),N(d[11]),N(d[4]),U(d[5]),U(d[7]),N(d[9]),true,true,false,false,false,0,0,0);
            var pairEntry=gate.Admit(candidate);
            Check(pairEntry.PeerTime==N(a[1])&&pairEntry.PeerVX==U(a[6])&&pairEntry.PeerPause==N(f["pause"][0])&&pairEntry.HitX==U(f["ghv"][0])&&pairEntry.ReceiverShake==N(f["shake"][0]),"source contact boundary "+where);
            foreach(var bad in new[]{candidate with{Issuer="wrong"},candidate with{HitId=candidate.HitId+1},candidate with{PreClock=0},candidate with{ReceiverX=B(-F(candidate.ReceiverX))},candidate with{Guarded=true},candidate with{AttackVar12=1},candidate with{MaxVar=1},candidate with{PauseHelper=1},candidate with{Eligible=false},candidate with{PreClock=candidate.PreClock+1},candidate with{PeerMode=candidate.PeerMode+1},candidate with{CollisionElement=candidate.CollisionElement+1},candidate with{ReceiverElement=0}}){
                try{gate.Admit(bad);throw new InvalidDataException("accepted mutated contact gate "+where+" "+bad);}catch(ArgumentException){gateRejects++;}
            }
            trusted=new(pairEntry,N(f["mode"][1]),w.GetProperty("sysvar").GetInt32());
            cursor=program.Enter(trusted);start=N(row[1]);cases++;
            try{program.Enter(trusted with{WakeSysvar=1});throw new InvalidDataException("accepted unproved alternate wake");}catch(ArgumentException){rejected++;}
        }
        else if(cursor!=null)
        {
            Check(f["input"].All(x=>N(x)==0),"unsupported non-neutral continuation "+where);
            var restored=JsonSerializer.Deserialize<SourceOwnedRecoveryCursor>(JsonSerializer.Serialize(cursor))!;
            var next=program.Step(trusted!,cursor);
            Check(next==program.Step(trusted!,restored),"restore "+where);
            if(cursor.Owned!=null&&cursor.Owned.Time==2)
            {
                foreach(var bad in new[]{cursor with{Owned=cursor.Owned with{X=B(F(cursor.Owned.X)+1)}},cursor with{Owned=cursor.Owned with{Time1=cursor.Owned.Time1+1}},cursor with{Owned=cursor.Owned with{Control=!cursor.Owned.Control}},cursor with{Peer=cursor.Peer with{Clock=cursor.Peer.Clock+1}}})
                {try{program.Step(trusted!,bad);throw new InvalidDataException("accepted mutated own receipt");}catch(ArgumentException){rejected++;}}
            }
            cursor=next;ticks++;
            var x=next.Peer;var y=next.Pair.Receiver;var o=next.Owned;
            Check(next.Ticks==N(row[1])-start,"active ticks "+where);
            Check(x.State==N(a[0])&&x.Time==N(a[1])&&x.Animation==N(a[2])&&x.Element==N(a[10])&&x.Pause==N(f["pause"][0]),"peer state/clock "+where);
            Check(x.X==U(a[5])&&x.Y==U(a[7])&&x.VX==U(a[6]),"peer pose "+where);
            if(next.Ticks==1){loss=life-N(f["life"][1]);Check(loss>0,"observed payment");settlements++;}
            Check(N(f["life"][1])==life-loss,"duplicate damage "+where);
            if(next.Overlap!=0)pushes++;
            if(o==null)
            {
                Check(y.State==N(d[0])&&y.Time==N(d[1])&&y.Animation==N(d[2])&&y.Element==N(d[10]),"borrowed clock "+where);
                Check(y.X==U(d[5])&&y.Y==U(d[7])&&y.VX==U(d[6])&&y.VY==U(d[8]),"borrowed pose "+where);
                Check(f["owners"][2]=="false"&&y.AnimationOwner==(f["owners"][3]=="true"?"receiver":"issuer")&&y.Mask==N(f["wake1"][0]),"borrowed ownership/protection "+where);
                continue;
            }
            ownTicks++;
            Check(y.Returned&&f["owners"][2]=="true"&&f["owners"][3]=="true","own state/AIR ownership "+where);
            Check(o.State==N(d[0])&&o.Time==N(d[1])&&o.Animation==N(d[2])&&o.Element==N(d[10])&&o.Control==bool.Parse(d[3])&&o.Posture==N(d[4]),"own wake/idle clock "+where);
            Check(o.X==U(d[5])&&o.Y==U(d[7])&&U(d[6])==0&&U(d[8])==0&&o.Facing==N(d[9]),"own wake pose "+where);
            var masks=f["wake1"].Select(N).ToArray();
            Check(o.Mask0==masks[0]&&o.Time0==masks[1]&&o.Mask1==masks[2]&&o.Time1==masks[3],"own immunity clock "+where);
            if(o.Control&&!wasControl){controls++;wasControl=true;}
            if(o.Complete)
            {
                try{program.Step(trusted!,cursor);throw new InvalidDataException("accepted after protection expired");}catch(ArgumentException){rejected++;}
                done=true;break;
            }
        }
        prev=f;
    }
    Check(done,"missing certified neutral wake return "+path);
}
Console.WriteLine($"{cases} physical contacts; {ticks} paired ticks/restores incl {ownTicks} own wake and neutral-protection ticks; {pushes} pushes; {controls} controllable returns; {settlements} observed once-only payments; {rejected} invalid receipts/branches rejected; {gateRejects} invalid contact candidates rejected.");
Check(cases==10&&ticks==1016&&ownTicks==340&&controls==10&&rejected==100&&gateRejects==130,"unexpected matrix");
