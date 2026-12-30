using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
static uint B(string text)=>BitConverter.SingleToUInt32Bits(float.Parse(text,CultureInfo.InvariantCulture));
static int N(string text)=>int.Parse(text,CultureInfo.InvariantCulture);
void Reject(Action a){try{a();throw new Exception("accepted forged cursor");}catch(ArgumentException){}}
if(args[0]=="native-entry")
{
    var body=SourceBorrowedBody.Parse(File.ReadAllBytes(args[1]),args[2]);
    int nativeRuns=0,total=0;
    foreach(string file in Directory.GetFiles(args[3],"*.log").Order())
    {
        BorrowedBodyCursor? z=null;bool returned=false;
        foreach(string line in File.ReadLines(file))
        {
            if(line.StartsWith("Q273ENTRY "))
            {
                var a=line.Split(' ');
                z=body.Enter(B(a[3]),B(a[4]),N(a[5]),N(a[2]),N(a[6]),true,0,0);
                nativeRuns++;continue;
            }
            if(z is null||!line.StartsWith("Q80 "))continue;
            var f=line.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2)
                .ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'));
            var d=f["A"];var restore=JsonSerializer.Deserialize<BorrowedBodyCursor>(JsonSerializer.Serialize(z))!;
            var next=body.Step(z);Check(next==body.Step(restore),"native borrowed restore");z=next;total++;
            string label=Path.GetFileName(file)+":"+line.Split(' ')[1];
            Check(z.State==N(d[0]),label+" state");
            if(z.Returned)
            {
                Check(d[3]=="true"&&bool.Parse(f["owners"][0])&&z.ReturnControl==1,label+" selfstate ownership and control");
                returned=true;break;
            }
            Check(z.Time==N(d[1])&&z.Animation==N(d[2])&&z.Element==N(d[10]),label+" AIR clock");
            Check(z.X==B(d[5])&&z.Y==B(d[7])&&z.VX==B(d[6])&&z.VY==B(d[8]),label+" motion");
            Check(!bool.Parse(f["owners"][0])&&z.AnimationOwner==(bool.Parse(f["owners"][1])?"receiver":"issuer"),label+" owner");
        }
        Check(returned,file+" missing selfstate");
    }
    Check(nativeRuns==2,"missing native entry cases");Console.WriteLine($"{nativeRuns} native controlled entries; {total} steps/restores, not physical attacks");
    return;
}
if(args[0]=="controlled")
{
    var p=File.ReadAllBytes(args[1]);
    var body=SourceBorrowedBody.Parse(p,args[2]);
    var forged=p.ToArray();forged[^1]^=1;Reject(()=>SourceBorrowedBody.Parse(forged,args[2]));
    int state=N(args[3]),prior=N(args[4]);bool terry=state==5620;
    int runs=0,controlledSteps=0;
    foreach(int facing in new[]{-1,1})
    foreach(bool alive in new[]{false,true})
    foreach(float x in new[]{-159f,0f,159f})
    {
        var z=body.Enter(BitConverter.SingleToUInt32Bits(x),0,facing,prior,0,alive,0,terry?4:0);
        var initial=z;var seen=new HashSet<int>();int n=0;
        while(!z.Returned && n++<200)
        {
            seen.Add(z.State);
            var restore=JsonSerializer.Deserialize<BorrowedBodyCursor>(JsonSerializer.Serialize(z))!;
            var next=body.Step(z);Check(next==body.Step(restore),"controlled restore");
            Reject(()=>body.Step(z with {Time=z.Time+1}));
            if(terry && next.State==5622 && next.Time>=21 && !next.Returned)Check(next.AnimationOwner=="receiver"&&next.Animation==5110,"own AIR");
            z=next;
        }
        Check(z.Returned && z.State==(terry?(alive?5120:5150):0),"controlled return");
        Check(z.ReturnControl==(terry?null:1),"preserved authored return control");
        Check(terry?seen.SetEquals(new[]{5620,5621,5622}):seen.SetEquals(new[]{state}),"controlled state chain");
        Reject(()=>body.Step(z));Reject(()=>body.Step(initial with {AnimationOwner="issuer"}));
        runs++;controlledSteps+=n;
    }
    Console.WriteLine($"{runs} controlled source-only paths, {controlledSteps} steps and restores; no native witness claimed");
    return;
}
var wire=File.ReadAllBytes(args[0]);
var clock=SourceBorrowedBody.Parse(wire,args[1]);
int contacts=0,steps=0;
foreach(var path in Directory.GetFiles(args[2],"*.gz").Order())
{
    BorrowedBodyCursor? c=null;
    using var gz=new GZipStream(File.OpenRead(path),CompressionMode.Decompress);
    using var reader=new StreamReader(gz);
    while(reader.ReadLine() is string line)
    {
        if(!line.StartsWith("Q80 "))continue;
        var f=line.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2)
            .ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'));
        var d=f["D"];string label=Path.GetFileName(path)+":"+line.Split(' ')[1];
        if(c is null)
        {
            if(N(d[0])!=231||N(d[1])!=0)continue;
            contacts++;
            c=clock.Enter(B(d[5]),B(d[7]),N(d[9]),N(d[2]),0,true,0,0);
            Reject(()=>clock.Step(c with {State=232}));
            Reject(()=>clock.Step(c with {Identity="wrong"}));
        }
        else
        {
            var restored=JsonSerializer.Deserialize<BorrowedBodyCursor>(JsonSerializer.Serialize(c))!;
            var next=clock.Step(c);
            Check(next==clock.Step(restored),label+" replay");c=next;steps++;
        }
        Check(c.State==N(d[0]),label+" state");
        if(c.Returned){Check(c.State==5120,label+" owner return");c=null;break;}
        Check(c.Time==N(d[1])&&c.Animation==N(d[2]),label+" state/time/animation");
        Check(c.X==B(d[5])&&c.Y==B(d[7])&&c.VX==B(d[6])&&c.VY==B(d[8]),label+" motion");
        Check(c.AnimationOwner==(bool.Parse(f["owners"][3])?"receiver":"issuer"),label+" AIR owner");
        if(c.Ticks>0){Check(c.Element==N(d[10]),label+" AIR element"); Check(c.Mask==N(f["wake1"][0]),label+" active protection");}
    }
    Check(c is null,"did not return");
}
Check(contacts==10,"missing actual hits");Console.WriteLine($"{contacts} hits; {steps} borrowed steps and exact restores, native boundary only");
