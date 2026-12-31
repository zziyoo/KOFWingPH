using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
static void Check(bool v,string m){if(!v)throw new Exception(m);}
static void Reject(Action a){try{a();throw new Exception("accepted invalid entry");}catch(ArgumentException){}}
static int N(string v)=>int.Parse(v,CultureInfo.InvariantCulture);
static uint B(string v)=>uint.Parse(v,NumberStyles.HexNumber,CultureInfo.InvariantCulture);
static uint FB(string v)=>BitConverter.SingleToUInt32Bits(float.Parse(v,CultureInfo.InvariantCulture));
const string bp="82a9757a0c9413402898f9f7de08ce9757ac344e00f44f59b1485e35f5098d93";
const string cp="6b5a9f0dd1e4aceb2def515c9569b4d88a97b4de7850ae616418cb6aae02e6cc";
const string fp="b8e556e647582743370a7ba3d7c24e80dac753337a6362b76dd0628b2b142644";
var body=File.ReadAllBytes(args[0]);var capture=File.ReadAllBytes(args[1]);var fall=File.ReadAllBytes(args[2]);
var cap=SourceBoundCaptureProgram.Parse(capture,cp,body,bp);
var wake=SourceBoundFallProgram.Parse(fall,fp,capture,cp,body,bp);
var ep=File.ReadAllBytes(args[3]);
const string epPin="39c39f9bf3e387e512a90ec93398afb92297731491d291f9c49115a027f82001";
var entry=SourceBoundEntryProgram.Parse(ep,epPin,capture,cp);
Reject(()=>SourceBoundEntryProgram.Parse(ep,cp,capture,cp));
int cases=0,ticks=0,bound=0,fallTicks=0,excluded=0;
foreach(var path in args.Skip(4).SelectMany(dir=>Directory.GetFiles(dir,"*.log")).Order())
{
    var frames=File.ReadLines(path).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries)
        .Skip(2).ToDictionary(w=>w.Split('=',2)[0],w=>w.Split('=',2)[1].Split('/'))).ToArray();
    int start=Array.FindIndex(frames,f=>f["input"][0]!="0")-1;
    Check(start>=0,"missing physical origin");var f0=frames[start];
    var root=new SourceBoundEntryRoot(B(f0["body"][0]),B(f0["body"][2]),N(f0["A"][9]),N(f0["D"][1]),N(f0["life"][1]));
    var cur=entry.Start(root);
    Reject(()=>entry.Start(root with{IssuerX=FB("0")}));
    if(frames[start+1]["input"][1]!="0"){Reject(()=>entry.Step(cur,(InputBits)N(frames[start+1]["input"][0]),(InputBits)N(frames[start+1]["input"][1])));excluded++;continue;}
    Reject(()=>entry.Step(cur with{IssuerX=cur.IssuerX^1},InputBits.Down,0));
    Reject(()=>entry.Step(cur,InputBits.LightPunch,0));
    var down=entry.Step(cur,InputBits.Down,0);
    Reject(()=>entry.Step(down,InputBits.LightPunch,0));
    var back=entry.Step(down,root.Facing==1?InputBits.Left:InputBits.Right,0);
    Check(back.State==12&&!back.Captured,"release plus back cannot itself dispatch");
    Reject(()=>entry.CaptureRoot(back));
    Reject(()=>entry.Step(back with{BackAge=-1},InputBits.LightPunch,0));

    int i=start+1;
    for(;i<frames.Length;i++)
    {
        var f=frames[i];var before=cur;var key=(InputBits)N(f["input"][0]);cur=entry.Step(before,key,0);ticks++;
        Check(cur==entry.Step(JsonSerializer.Deserialize<SourceBoundEntryCursor>(JsonSerializer.Serialize(before))!,key,0),"entry restore");
        string label=Path.GetFileName(path)+":"+i;
        Check(cur.State==N(f["A"][0])&&cur.Time==N(f["A"][1])&&cur.ReceiverState==N(f["D"][0]),label+$" states {cur.State}/{cur.Time}/{cur.ReceiverState} != {f["A"][0]}/{f["A"][1]}/{f["D"][0]}");
        Check(cur.IssuerX==B(f["body"][0])&&cur.ReceiverX==B(f["body"][2])&&cur.VX==FB(f["A"][6])&&cur.ReceiverVX==FB(f["D"][6]),label+$" motion {BitConverter.UInt32BitsToSingle(cur.IssuerX)}/{BitConverter.UInt32BitsToSingle(cur.ReceiverX)}/{BitConverter.UInt32BitsToSingle(cur.VX)}/{BitConverter.UInt32BitsToSingle(cur.ReceiverVX)} != {f["A"][5]}/{f["D"][5]}/{f["A"][6]}/{f["D"][6]}");
        Check(cur.ReceiverLife==N(f["life"][1])&&cur.ReceiverAnimation==N(f["D"][2])&&cur.HitPause==N(f["pause"][0])&&cur.Shake==N(f["shake"][0]),label+" payment/animation/pause");
        if(cur.Captured)break;
    }
    Check(cur.Captured,"missing actual capture");
    var captured=entry.CaptureRoot(cur);var nf=frames[i];
    Reject(()=>entry.CaptureRoot(cur with{ReceiverX=cur.ReceiverX^1}));
    Reject(()=>entry.Step(cur,0,0));
    Check(captured.PriorReceiverAnimation==N(nf["D"][2])&&captured.ReceiverLife==N(nf["life"][1]),"source-derived capture handoff");
    var c=cap.Start(captured);
    for(i++;!c.Interrupted;i++){
        var before=c;c=cap.Step(c);bound++;var f=frames[i];
        Check(c==cap.Step(JsonSerializer.Deserialize<SourceBoundCaptureCursor>(JsonSerializer.Serialize(before))!),"joined bound restore");
        Check(c.IssuerX==B(f["body"][0])&&c.IssuerY==B(f["body"][1])&&c.ReceiverX==B(f["body"][2])&&c.ReceiverY==B(f["body"][3]),"joined bound motion");
        if(!c.Interrupted)
            Check(c.Body.Body.State==N(f["D"][0])&&c.Body.Body.Time==N(f["D"][1])&&c.Body.Body.Animation==N(f["D"][2])&&c.Body.Body.Element==N(f["D"][10])&&f["owners"][2]=="false"&&f["owners"][3]=="false","joined borrowed state and AIR ownership");
        else Check(f["D"][0]=="5020"&&f["owners"][2]=="true"&&f["owners"][3]=="false"&&N(frames[i+1]["life"][1])==c.Root.ReceiverLife-c.Damage,"joined hit interruption");
    }
    var w=wake.Start(c);
    for(;!w.Control;i++){
        var before=w;w=wake.Step(w);fallTicks++;var f=frames[i];
        Check(w==wake.Step(JsonSerializer.Deserialize<SourceBoundFallCursor>(JsonSerializer.Serialize(before))!),"joined wake restore");
        Check(w.State==N(f["D"][0])&&w.Time==N(f["D"][1])&&w.Animation==N(f["D"][2])&&w.X==B(f["body"][2])&&w.Y==B(f["body"][3])&&w.VX==FB(f["D"][6])&&w.VY==FB(f["D"][8])&&w.Life==N(f["life"][1]),"joined fall motion");
        Check(w.Down==N(f["trip1"][0])&&w.HitTime==N(f["hit"][0])&&wake.CurrentElement(w)==N(f["D"][10])&&w.Control==bool.Parse(f["D"][3])&&f["owners"][2]=="true"&&f["owners"][3]=="true","joined wake clocks and owner");
        Check(w.Mask0==N(f["wake1"][0])&&w.MaskTime0==N(f["wake1"][1])&&w.Mask1==N(f["wake1"][2])&&w.MaskTime1==N(f["wake1"][3]),"joined wake masks");
    }
    cases++;
}
int expected=args.Length==6?34:16;
Check(cases==expected&&excluded==4&&bound==54*expected&&fallTicks==150*expected,"full native matrix");
Console.WriteLine($"{cases} physical entry chains, {ticks} entry ticks/restores, {bound} joined capture ticks, {fallTicks} owned wake ticks; {excluded} guard traces refused");
