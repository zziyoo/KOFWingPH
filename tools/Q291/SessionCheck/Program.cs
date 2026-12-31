using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
static void Check(bool v,string m){if(!v)throw new Exception(m);}
static void Reject(Action a){try{a();throw new Exception("accepted invalid session");}catch(ArgumentException){}}
static int N(string v)=>int.Parse(v,CultureInfo.InvariantCulture);
static uint B(string v)=>uint.Parse(v,NumberStyles.HexNumber,CultureInfo.InvariantCulture);
static uint FB(string v)=>BitConverter.SingleToUInt32Bits(float.Parse(v,CultureInfo.InvariantCulture));
const string issuer="f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb",receiver="1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390";
var session=SourceAdmittedMixedRouteProgram.LoadPartialBoundSession(args[0],issuer,receiver);
string scratch=Path.Combine(Path.GetTempPath(),"source-bound-check-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
try
{
    foreach(var f in Directory.GetFiles(args[0]))File.Copy(f,Path.Combine(scratch,Path.GetFileName(f)));
    var bad=Path.Combine(scratch,"guard.json");File.AppendAllText(bad," ");
    Reject(()=>SourceAdmittedMixedRouteProgram.LoadPartialBoundSession(scratch,issuer,receiver));
    File.Copy(Path.Combine(args[0],"guard.json"),bad,true);
    File.WriteAllText(Path.Combine(scratch,"unexpected.json"),"{}");
    Reject(()=>SourceAdmittedMixedRouteProgram.LoadPartialBoundSession(scratch,issuer,receiver));
}
finally{Directory.Delete(scratch,true);}
var v3=SourceAdmittedMixedRouteProgram.LoadPartialBoundSession(args[1],issuer,receiver);
Reject(()=>SourceAdmittedMixedRouteProgram.LoadPartialBoundSession(args[0],receiver,issuer));
int ticks=0,completed=0,guarded=0;
foreach(var path in args.Skip(2).SelectMany(dir=>Directory.GetFiles(dir,"*.log")).Order())
{
    var rows=File.ReadLines(path).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries)
        .Skip(2).ToDictionary(w=>w.Split('=',2)[0],w=>w.Split('=',2)[1].Split('/'))).ToArray();
    int start=Array.FindIndex(rows,f=>f["input"][0]!="0")-1;
    var f0=rows[start];var root=new SourceBoundEntryRoot(B(f0["body"][0]),B(f0["body"][2]),N(f0["A"][9]),N(f0["D"][1]),N(f0["life"][1]));
    var c=session.Start(root);
    SourceBoundMixedSessionCursor? old=rows[start+1]["input"][1]=="0"?v3.Start(root):null;
    Reject(()=>session.Step(c with{Ticks=1},InputBits.Down,0));
    var gkey=root.Facing==1?InputBits.Right:InputBits.Left;
    Reject(()=>v3.Step(v3.Start(root),InputBits.Down,gkey));
    Reject(()=>session.Step(c,InputBits.Down,gkey==InputBits.Left?InputBits.Right:InputBits.Left));
    for(int i=start+1;i<rows.Length;i++)
    {
        var f=rows[i];var key=(InputBits)N(f["input"][0]);var peer=(InputBits)N(f["input"][1]);var before=c;
        c=session.Step(c,key,peer);ticks++;
        if(old!=null){old=v3.Step(old,key,peer);Check(old==(c with{Profile=old.Profile}),"v3/v4 neutral cursor parity");}
        Check(c==session.Step(JsonSerializer.Deserialize<SourceBoundMixedSessionCursor>(JsonSerializer.Serialize(before))!,key,peer),"session restore");
        string label=Path.GetFileName(path)+":"+i;
        if(c.Entry is {} e)
        {
            Check(e.State==N(f["A"][0])&&e.Time==N(f["A"][1])&&e.ReceiverState==N(f["D"][0]),label+$" entry state {e.State}/{e.Time}/{e.ReceiverState} != {f["A"][0]}/{f["A"][1]}/{f["D"][0]}");
            Check(e.IssuerX==B(f["body"][0])&&e.ReceiverX==B(f["body"][2])&&e.VX==FB(f["A"][6])&&e.ReceiverVX==FB(f["D"][6]),label+$" entry X {BitConverter.UInt32BitsToSingle(e.IssuerX)}/{BitConverter.UInt32BitsToSingle(e.ReceiverX)}/{BitConverter.UInt32BitsToSingle(e.ReceiverVX)} vs {f["A"][5]}/{f["D"][5]}/{f["D"][6]}");
            Check(e.ReceiverLife==N(f["life"][1])&&e.ReceiverAnimation==N(f["D"][2])&&e.HitPause==N(f["pause"][0])&&e.Shake==N(f["shake"][0]),label+" entry life/animation/pause");
            if(e.GuardRoute)Check(e.ReceiverTime==N(f["D"][1])&&e.GuardMask==N(f["wake1"][0]),label+" guard clock/mask");
        }
        else if(c.Capture is {} b)
        {
            Check(b.IssuerX==B(f["body"][0])&&b.ReceiverX==B(f["body"][2])&&b.ReceiverY==B(f["body"][3]),label+" capture motion");
            if(b.Age==0){Check(f["A"][0]=="1415"&&f["D"][0]=="1420"&&c.EntryReceipt!.ReceiverLife==N(f["life"][1]),label+" derived capture entry");Reject(()=>session.Step(c with{EntryReceipt=c.EntryReceipt! with{IssuerX=c.EntryReceipt!.IssuerX^1}},0,0));Reject(()=>session.Step(c,InputBits.LightPunch,0));}
            if(!b.Interrupted&&b.Age>0)Check(b.Body.Body.Time==N(f["D"][1])&&b.Body.Body.State==N(f["D"][0])&&b.Body.Body.Animation==N(f["D"][2])&&b.Body.Body.Element==N(f["D"][10])&&f["owners"][2]=="false"&&f["owners"][3]=="false",label+" borrowed owner");
        }
        else if(c.Fall is {} w)
        {
            Check(w.State==N(f["D"][0])&&w.Time==N(f["D"][1])&&w.Animation==N(f["D"][2])&&w.X==B(f["body"][2])&&w.Y==B(f["body"][3])&&w.VX==FB(f["D"][6])&&w.VY==FB(f["D"][8])&&w.Life==N(f["life"][1]),label+" owned fall");
            if(w.WallAge==0){Check(f["owners"][2]=="true"&&f["owners"][3]=="false",label+" interruption state/AIR owners");Reject(()=>session.Step(c with{Interruption=c.Interruption! with{Damage=1}},0,0));}
            else Check(w.Down==N(f["trip1"][0])&&w.HitTime==N(f["hit"][0])&&w.Control==bool.Parse(f["D"][3])&&f["owners"][2]=="true"&&f["owners"][3]=="true"&&w.Mask0==N(f["wake1"][0])&&w.MaskTime0==N(f["wake1"][1])&&w.Mask1==N(f["wake1"][2])&&w.MaskTime1==N(f["wake1"][3]),label+" wake owner/masks");
        }
        if(c.Done)
        {
            if(c.Entry is {} g){Check(g.State==0&&g.ReceiverState==140&&g.ReceiverLife==997&&g.GuardBlockedCapture&&bool.Parse(f["A"][3])&&bool.Parse(f["D"][3]),label+" guard terminal");guarded++;}
            else{Check(c.Fall!.Control,label+" wake terminal");completed++;}
            Reject(()=>session.Step(c,0,0));break;
        }
    }
    Check(c.Done,"missing terminal");
}
Check(completed==34&&guarded==(args.Length==5?24:4),$"complete matrix {completed}/{guarded}");
Console.WriteLine($"{completed} capture/wake and {guarded} guarded neutral return sessions, {ticks} unified exact-restoration ticks");
