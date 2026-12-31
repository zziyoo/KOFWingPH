using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
static uint B(string x)=>uint.Parse(x,NumberStyles.HexNumber,CultureInfo.InvariantCulture);
static int N(string x)=>int.Parse(x,CultureInfo.InvariantCulture);
static uint FB(string x)=>BitConverter.SingleToUInt32Bits(float.Parse(x,CultureInfo.InvariantCulture));
static void Check(bool v,string m){if(!v)throw new Exception(m);}
static void Reject(Action action){try{action();throw new Exception("altered fall accepted");}catch(ArgumentException){}}
const string bp="82a9757a0c9413402898f9f7de08ce9757ac344e00f44f59b1485e35f5098d93";
const string cp="6b5a9f0dd1e4aceb2def515c9569b4d88a97b4de7850ae616418cb6aae02e6cc";
const string fp="b8e556e647582743370a7ba3d7c24e80dac753337a6362b76dd0628b2b142644";
var body=File.ReadAllBytes(args[0]);var capture=File.ReadAllBytes(args[1]);var fall=File.ReadAllBytes(args[2]);
var cap=SourceBoundCaptureProgram.Parse(capture,cp,body,bp);
var program=SourceBoundFallProgram.Parse(fall,fp,capture,cp,body,bp);
Reject(()=>SourceBoundFallProgram.Parse(fall,cp,capture,cp,body,bp));
int count=0,cases=0;
foreach(var path in Directory.GetFiles(args[3],"*.log").Order())
{
    var frames=File.ReadLines(path).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries)
        .Skip(2).ToDictionary(w=>w.Split('=',2)[0],w=>w.Split('=',2)[1].Split('/'))).ToArray();
    int start=Array.FindIndex(frames,f=>f["D"][0]=="1420"&&f["D"][1]=="0");
    if(start<0)continue;
    var entry=frames[start];var pos=entry["body"];
    var root=new SourceBoundCaptureRoot(B(pos[0]),B(pos[1]),B(pos[2]),B(pos[3]),N(entry["A"][9]),N(entry["D"][9]),N(entry["D"][2]),N(entry["life"][1]));
    var acquired=cap.Start(root);while(!acquired.Interrupted)acquired=cap.Step(acquired);
    var cursor=program.Start(acquired);
    Reject(()=>program.Start(acquired with{ReceiverX=acquired.ReceiverX^1}));
    Reject(()=>program.Step(cursor with{Y=cursor.Y^1}));
    int interrupt=start+acquired.Age;
    for(int i=interrupt+1;i<frames.Length;i++)
    {
        var f=frames[i];var prev=cursor;cursor=program.Step(cursor);count++;
        Check(cursor==program.Step(JsonSerializer.Deserialize<SourceBoundFallCursor>(JsonSerializer.Serialize(prev))!), "serialized fall restoration");
        string label=Path.GetFileName(path)+":"+(i-interrupt);
        Check(cursor.State==N(f["D"][0])&&cursor.Time==N(f["D"][1])&&cursor.Animation==N(f["D"][2]),label+$" state {cursor.State}/{cursor.Time}/{cursor.Animation} != {string.Join("/",f["D"].Take(3))}");
        Check(cursor.X==B(f["body"][2])&&cursor.Y==B(f["body"][3])&&cursor.VX==FB(f["D"][6])&&cursor.VY==FB(f["D"][8]),label+$" motion {BitConverter.UInt32BitsToSingle(cursor.X)}/{BitConverter.UInt32BitsToSingle(cursor.Y)}/{BitConverter.UInt32BitsToSingle(cursor.VX)}/{BitConverter.UInt32BitsToSingle(cursor.VY)} != {string.Join("/",f["D"].Skip(5).Take(4))}");
        Check(cursor.Down==N(f["trip1"][0])&&cursor.HitTime==N(f["hit"][0])&&program.CurrentElement(cursor)==N(f["D"][10]),label+$" clocks down={cursor.Down}/{f["trip1"][0]} hit={cursor.HitTime}/{f["hit"][0]} element={program.CurrentElement(cursor)}/{f["D"][10]}");
        Check(cursor.Life==N(f["life"][1])&&f["owners"][2]=="true"&&f["owners"][3]=="true"&&cursor.Control==bool.Parse(f["D"][3]),label+" owner/life/control");
        Check(cursor.Mask0==N(f["wake1"][0])&&cursor.MaskTime0==N(f["wake1"][1])&&cursor.Mask1==N(f["wake1"][2])&&cursor.MaskTime1==N(f["wake1"][3]),label+" wake mask");
        Check(N(f["globalpause"][0])==prev.Pause&&(prev.Pause>0?cursor.Pause==prev.Pause-1:cursor.Pause==0||N(f["globalpause"][1])<0),label+" pause");
        if(cursor.Control){Reject(()=>program.Step(cursor));cases++;break;}
    }
    Check(cursor.Control,"No living return");
}
Console.WriteLine($"{cases} capture interruptions joined to own common wake; {count} exact receiver ticks");
