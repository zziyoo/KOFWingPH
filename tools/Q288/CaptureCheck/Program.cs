using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
static void Check(bool value,string where){if(!value)throw new InvalidDataException(where);}
static void Reject(Action a){try{a();throw new InvalidDataException("accepted altered capture receipt");}catch(ArgumentException){}}
static uint B(string x)=>uint.Parse(x,NumberStyles.HexNumber,CultureInfo.InvariantCulture);
static int N(string x)=>int.Parse(x,CultureInfo.InvariantCulture);
const string bodyPin="82a9757a0c9413402898f9f7de08ce9757ac344e00f44f59b1485e35f5098d93";
const string capturePin="6b5a9f0dd1e4aceb2def515c9569b4d88a97b4de7850ae616418cb6aae02e6cc";
var body=File.ReadAllBytes(args[0]);var wire=File.ReadAllBytes(args[1]);
var program=SourceBoundCaptureProgram.Parse(wire,capturePin,body,bodyPin);
Reject(()=>SourceBoundCaptureProgram.Parse(wire,bodyPin,body,bodyPin));
var cases=0;var guards=0;var count=0;var interrupts=0;
foreach(var path in Directory.GetFiles(args[2],"*.log").Order())
{
    var rows=File.ReadLines(path).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries)).ToArray();
    var frames=rows.Select(r=>r.Skip(2).ToDictionary(w=>w.Split('=',2)[0],w=>w.Split('=',2)[1].Split('/'))).ToArray();
    int start=Array.FindIndex(frames,f=>f["D"][0]=="1420"&&f["D"][1]=="0");
    if(start<0){Check(path.Contains("-1"),"unexpected missing capture");guards++;continue;}
    cases++;
    var entry=frames[start];var pos=entry["body"];var life=N(entry["life"][1]);
    Check(entry["A"][0]=="1415"&&entry["A"][1]=="0"&&entry["owners"][2]=="false","native genuine capture root");
    var root=new SourceBoundCaptureRoot(B(pos[0]),B(pos[1]),B(pos[2]),B(pos[3]),N(entry["A"][9]),N(entry["D"][9]),N(entry["D"][2]),life);
    var cursor=program.Start(root);
    Reject(()=>program.Step(cursor with{IssuerX=cursor.IssuerX^1}));
    for(int i=start+1;i<frames.Length;i++)
    {
        var f=frames[i];string label=Path.GetFileName(path)+":"+rows[i][1];
        var before=cursor;
        cursor=program.Step(before);count++;
        Check(cursor==program.Step(JsonSerializer.Deserialize<SourceBoundCaptureCursor>(JsonSerializer.Serialize(before))!),label+" serialized replay");
        Check(cursor.IssuerX==B(f["body"][0])&&cursor.IssuerY==B(f["body"][1])&&cursor.ReceiverX==B(f["body"][2])&&cursor.ReceiverY==B(f["body"][3]),label+" source bind and position");
        Check(cursor.Age==N(f["A"][1])&&f["A"][0]=="1415",label+" issuer age");
        if(cursor.Interrupted)
        {
            Check(cursor.Damage==50&&f["D"][0]=="5020"&&f["D"][1]=="0"&&f["owners"][2]=="true"&&f["owners"][3]=="false"&&f["D"][2]=="1420",label+" external ordinary hit interrupts borrowed state, AIR still foreign");
            Check(N(f["life"][1])==life&&N(frames[i+1]["life"][1])==life-cursor.Damage,label+" next-tick native payment");
            Check(frames[i+1]["D"][0]=="5030"&&frames[i+1]["owners"][3]=="true",label+" native receiver owns following AIR");
            Check(frames.Skip(i+1).Any(x=>x["D"][0]=="5100")&&frames.Skip(i+1).Any(x=>x["D"][0]=="5120"),label+" native living wake observation");
            Reject(()=>program.Step(cursor));interrupts++;break;
        }
        Check(cursor.Body.Body.Time==N(f["D"][1])&&cursor.Body.Body.State==N(f["D"][0])&&cursor.Body.Body.Animation==N(f["D"][2])&&cursor.Body.Body.Element==N(f["D"][10])&&f["owners"][2]=="false"&&f["owners"][3]=="false",label+" borrowed clock and AIR owner");
    }
    Check(cursor.Interrupted,"missing source-derived strike handoff");
}
Check(cases==16&&guards==4&&count==864&&interrupts==16,"incomplete independent native capture matrix");
Console.WriteLine($"{cases} actual capture origins, {guards} guard-only traces; {count} source-derived bound ticks/restores, {interrupts} ordinary-hit ownership interruptions, no common wake execution claim");
