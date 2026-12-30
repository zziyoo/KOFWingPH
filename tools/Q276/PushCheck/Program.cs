using System.Globalization;
using System.Text.Json;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;

uint B(float x)=>BitConverter.SingleToUInt32Bits(x);
float F(uint x)=>BitConverter.UInt32BitsToSingle(x);
uint U(string x)=>B(float.Parse(x,CultureInfo.InvariantCulture));
int I(string x)=>int.Parse(x,CultureInfo.InvariantCulture);
void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
SourcePushRect Rect(JsonElement a)=>new(a[0].GetInt32(),a[1].GetInt32(),a[2].GetInt32(),a[3].GetInt32());
var raw=File.ReadAllBytes(args[0]);
Check(Convert.ToHexString(SHA256.HashData(raw))=="F57D3C1AC9DB29A4EA5948DE836081E6E45478627B3F97D17A30C8AD3086EFC3","source geometry identity");
using var doc=JsonDocument.Parse(raw);
var geometry=doc.RootElement;
var entries=geometry.GetProperty("entries").EnumerateArray().ToDictionary(x=>x.GetProperty("state").GetInt32());
SourcePushActor Actor(string[] fields,uint x,uint y) {
    var entry=entries[I(fields[0])];
    int action=I(fields[2]),elem=I(fields[10]);
    Check(action==entry.GetProperty("action").GetInt32(),"wrong action");
    var hurt=geometry.GetProperty("tracks").GetProperty(action.ToString())[elem-1].EnumerateArray().Select(Rect).ToArray();
    return new(x,y,I(fields[9]),Rect(entry.GetProperty("size")),hurt);
}
float NextVelocity(string[] p)
{
    var entry=entries[I(p[0])];int t=I(p[1]);
    var durations=entry.GetProperty("durations").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    float ElemTime(int n){Check(n>0&&n<=durations.Length,"unproved AIR element");return t-durations.Take(n-1).Sum();}
    float Eval(JsonElement expr){
        var args=expr.GetProperty("args");string kind=expr.GetProperty("kind").GetString()!,value=expr.GetProperty("value").GetString()!;
        float A(int n)=>Eval(args[n]);float Bool(bool b)=>b?1:0;
        return kind switch {
            "number"=>float.Parse(value,CultureInfo.InvariantCulture),
            "call" when value=="animelemtime"=>ElemTime((int)A(0)),
            "legacy-animelem" when value=="="=>Bool(ElemTime((int)A(0))==A(1)),
            "binary" or "group"=>value switch{">="=>Bool(A(0)>=A(1)),"<"=>Bool(A(0)<A(1)),"&&"=>Bool(A(0)!=0&&A(1)!=0),"||"=>Bool(A(0)!=0||A(1)!=0),_=>throw new InvalidDataException("unsupported operator")},
            _=>throw new InvalidDataException("unsupported authored expression")};
    }
    float v=F(U(p[6]));
    foreach(var c in entry.GetProperty("motion").EnumerateArray()){
        if(Eval(c.GetProperty("condition"))==0)continue;
        var x=c.GetProperty("expressions").EnumerateArray().Single();
        Check(x.GetProperty("field").GetString()=="x","unproved movement axis");
        float n=Eval(x.GetProperty("ast"));
        v=c.GetProperty("kind").GetString() switch{"velset"=>n,"velmul"=>v*n,"veladd"=>v+n,_=>throw new InvalidDataException("unsupported motion")};
    }
    return v;
}
int ticks=0,pushes=0,cases=0;
foreach(string path in args.Skip(1)){
    Dictionary<string,string[]>? prev=null; bool active=false;
    foreach(string line in File.ReadLines(path)){
        if(!line.StartsWith("Q80 "))continue;
        var row=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var f=row.Skip(2).ToDictionary(w=>w.Split('=',2)[0],w=>w.Split('=',2)[1].Split('/'));
        if(I(f["D"][0])==5620&&I(f["D"][1])==0){active=true;cases++;}
        else if(active&&I(f["D"][0])==5620){
            var pa=prev!["A"];var pd=prev["D"];var a=f["A"];var d=f["D"];
            Check(I(a[0])==1552&&I(a[10])==7,"unsupported source movement element");
            var vx=prev["pause"][0]=="0"?NextVelocity(pa):F(U(pa[6]));
            Check(B(vx)==U(a[6]),"authored velocity");
            uint ax=prev["pause"][0]=="0"?B(F(U(pa[5]))+I(a[9])*vx):U(pa[5]);
            uint dx=U(pd[5]);
            Check(U(pd[7])==U(d[7])&&U(pa[7])==U(a[7]),"unexpected vertical motion");
            var first=Actor(a,ax,U(pa[7]));var second=Actor(d,dx,U(pd[7]));
            var result=SourcePushGeometry.Resolve(first,second,B(-160),B(160));
            Check(result.FirstX==U(a[5])&&result.SecondX==U(d[5]),"native push mismatch "+path+":"+row[1]);
            if(result.Overlap!=0){pushes++;Console.WriteLine($"{Path.GetFileName(Path.GetDirectoryName(path))} tick {row[1]} overlap={F(result.Overlap):R}");}
            ticks++;
        }else if(active){active=false;break;}
        prev=f;
    }
}
Console.WriteLine($"{cases} physical entries, {ticks} active host geometry ticks, {pushes} nonzero pushes.");
Check(cases==10&&ticks==130&&pushes==2,"unexpected matrix");

var rect=new SourcePushRect(-10,-60,10,0);
var left=new SourcePushActor(B(-5),B(0),1,rect,new[]{rect});
var right=new SourcePushActor(B(5),B(0),-1,rect,new[]{rect});
var simple=SourcePushGeometry.Resolve(left,right,B(-160),B(160));
Check(simple.FirstX==B(-10)&&simple.SecondX==B(10)&&simple.Overlap==B(10),"equal split");
var mirror=SourcePushGeometry.Resolve(right,left,B(-160),B(160));
Check(mirror.FirstX==simple.SecondX&&mirror.SecondX==simple.FirstX&&mirror.Overlap==simple.Overlap,"seat reversal");
var disabled=SourcePushGeometry.Resolve(left with{Enabled=false},right,B(-160),B(160));
Check(disabled.FirstX==left.X&&disabled.SecondX==right.X&&disabled.Overlap==0,"disabled");
var separated=SourcePushGeometry.Resolve(left,right with{Hurt=Array.Empty<SourcePushRect>()},B(-160),B(160));
Check(separated.Overlap==0,"missing hurt");
var airborne=SourcePushGeometry.Resolve(left,right with{Y=B(-61)},B(-160),B(160));
Check(airborne.Overlap==0,"vertical separation");
var corner=SourcePushGeometry.Resolve(left with{X=B(-160)},right with{X=B(-150)},B(-160),B(160));
Check(corner.FirstX==B(-160)&&corner.SecondX==B(-140),"corner transfer");
var cornerMirror=SourcePushGeometry.Resolve(right with{X=B(160)},left with{X=B(150)},B(-160),B(160));
Check(cornerMirror.FirstX==B(160)&&cornerMirror.SecondX==B(140),"mirrored corner transfer");
int rejected=0;
foreach(var bad in new[]{left with{Facing=0},left with{X=B(float.NaN)},left with{X=right.X},left with{Size=new(5,0,-5,0)}}){
    try{SourcePushGeometry.Resolve(bad,right,B(-160),B(160));}
    catch(ArgumentException){rejected++;}
}
Check(rejected==4,"invalid geometry rejection");
Console.WriteLine("7 controlled geometry checks, 4 invalid input rejections.");
