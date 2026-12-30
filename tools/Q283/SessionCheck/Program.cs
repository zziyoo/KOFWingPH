using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
int N(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
uint B(string s)=>BitConverter.SingleToUInt32Bits(float.Parse(s,CultureInfo.InvariantCulture));
void Check(bool b,string label){if(!b)throw new InvalidDataException(label);}
var program=SourceAdmittedRouteProgram.Load(args[0]);
int cases=0,ticks=0,prefixTicks=0,tailTicks=0,restores=0,closed=0,refusals=0;
void Reject(Action work){try{work();throw new InvalidDataException("unsupported operation accepted");}catch(ArgumentException){refusals++;}}
// The ordinary package loader must refuse incomplete or modified products,
 // even when an attacker adjusts a manifest hash to match a changed member.
var scratch=Directory.CreateTempSubdirectory("source-route-check-");
try
{
 foreach(var f in Directory.EnumerateFiles(args[0]))File.Copy(f,Path.Combine(scratch.FullName,Path.GetFileName(f)));
 var member=Path.Combine(scratch.FullName,"chain.json");
 var original=File.ReadAllBytes(member);
 File.Delete(member);Reject(()=>SourceAdmittedRouteProgram.Load(scratch.FullName));
 File.WriteAllBytes(member,original);
 var bad=original.ToArray();bad[0]^=1;File.WriteAllBytes(member,bad);
 Reject(()=>SourceAdmittedRouteProgram.Load(scratch.FullName));
 var manifest=Path.Combine(scratch.FullName,"manifest.json");var manifestText=File.ReadAllText(manifest);
 string sha=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bad)).ToLowerInvariant();
 File.WriteAllText(manifest,manifestText.Replace("c0baf84e56cc897328c35771fa916ec3d6751ac3fc2655eedaa562717fa4b982",sha));
 Reject(()=>SourceAdmittedRouteProgram.Load(scratch.FullName));
 File.WriteAllText(manifest,manifestText);File.WriteAllBytes(member,original);
 File.WriteAllText(Path.Combine(scratch.FullName,"unexpected.json"),"{}");Reject(()=>SourceAdmittedRouteProgram.Load(scratch.FullName));
 File.Delete(Path.Combine(scratch.FullName,"unexpected.json"));
 Check(SourceAdmittedRouteProgram.Load(scratch.FullName).Identity==program.Identity,"restored package identity");
}
finally{scratch.Delete(true);}
foreach(var file in args.Skip(1))
{
 var rows=File.ReadLines(file).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2).ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'))).ToArray();
 int begin=Array.FindIndex(rows,r=>N(r["A"][0])==1550);
 var prior=rows[begin-1];var prefix=Convert.ToHexString(rows[(begin-8)..(begin+1)].Select(r=>checked((byte)N(r["input"][0]))).ToArray());
 var root=new SourceAdmittedRouteEntry(program.Archive,N(prior["A"][9]),B(prior["A"][5]),B(prior["D"][5]),N(prior["D"][1]),prefix,2,0,0,true,true,true,true,0,0,0);
 var live=program.Start(root);
 Reject(()=>program.Start(root with{ReceiverMode=2}));
 Reject(()=>program.Start(root with{ReceiverQuiet=false}));
 Reject(()=>program.Start(root with{MaxVar=1}));
 Reject(()=>live.Step(0,16));
 Reject(()=>live.Step(0,0)); // First input belongs to root prefix, cannot silently discard it.
 bool hadBorrowed=false,done=false;
 for(int i=begin;i<rows.Length;i++)
 {
  var r=rows[i];var a=r["A"];var d=r["D"];
  var frame=live.Step(N(r["input"][0]),N(r["input"][1]));ticks++;
  string at=file+":"+i;bool wasBorrowed=hadBorrowed;
  if(frame.Tail==null||frame.Tail.Ticks==0)
  {
   prefixTicks++;
   var x=frame.Front.Attacker;var y=frame.Front.Receiver;
   Check(x.State==N(a[0])&&x.Time==N(a[1])&&x.Animation==N(a[2])&&x.Element==N(a[10])&&x.DrawElement==N(a[11])&&x.X==B(a[5])&&x.VX==B(a[6])&&x.Pause==N(r["pause"][0]),"front actor "+at);
   Check(y.State==N(d[0])&&y.Time==N(d[1])&&y.Animation==N(d[2])&&y.Posture==N(d[4])&&y.Element==N(d[10])&&y.DrawElement==N(d[11])&&y.X==B(d[5])&&y.Y==B(d[7])&&y.VX==B(d[6])&&y.VY==B(d[8])&&y.Shake==N(r["shake"][0])&&y.HitTime==N(r["hit"][0]),"front receiver "+at);
   if(frame.Tail!=null){Check(y.State==5620&&frame.Front.Borrowed!=null,"borrowed entry "+at);hadBorrowed=true;}
  }else
  {
   tailTicks++;var t=frame.Tail;var x=t.Peer;var y=t.Pair.Receiver;var o=t.Owned;
   Check(x.State==N(a[0])&&x.Time==N(a[1])&&x.Animation==N(a[2])&&x.Element==N(a[10])&&x.Pause==N(r["pause"][0])&&x.X==B(a[5])&&x.Y==B(a[7])&&x.VX==B(a[6]),"tail actor "+at);
   if(o==null)Check(y.State==N(d[0])&&y.Time==N(d[1])&&y.Animation==N(d[2])&&y.Element==N(d[10])&&y.X==B(d[5])&&y.Y==B(d[7])&&y.VX==B(d[6])&&y.VY==B(d[8]),"tail receiver "+at);
   else
   {
    Check(o.State==N(d[0])&&o.Time==N(d[1])&&o.Animation==N(d[2])&&o.Element==N(d[10])&&o.Control==bool.Parse(d[3])&&o.Posture==N(d[4])&&o.X==B(d[5])&&o.Y==B(d[7])&&o.Facing==N(d[9]),"own wake "+at);
    var masks=r["wake1"].Select(N).ToArray();Check(o.Mask0==masks[0]&&o.Time0==masks[1]&&o.Mask1==masks[2]&&o.Time1==masks[3],"wake protection "+at);
   }
  }
  Check(frame.Frame==i-begin+1,"session clock");
  if((i-begin)%10==0||!wasBorrowed&&hadBorrowed||frame.Complete){
   var serialized=JsonSerializer.Deserialize<SourceAdmittedRouteSnapshot>(JsonSerializer.Serialize(frame))!;
   live=program.Restore(root,serialized);Check(live.Snapshot==frame,"restored session "+at);restores++;
  }
  if(frame.Complete){
   Reject(()=>live.Step(0,0));
   Reject(()=>program.Restore(root,frame with{History=frame.History[..^2]}));
   Reject(()=>program.Restore(root,frame with{RootIdentity="forged"}));
   Reject(()=>program.Restore(root,frame with{Front=frame.Front with{Receiver=frame.Front.Receiver with{X=0}}}));
   Reject(()=>program.Restore(root,frame with{Tail=null}));
   closed++;done=true;break;
  }
 }
 Check(done&&hadBorrowed,"session failed to close");cases++;
}
Check(cases==10&&prefixTicks==494&&tailTicks==1016&&closed==10,"incomplete native session matrix");
Console.WriteLine($"{cases} packaged native sessions, {ticks} raw-input frames ({prefixTicks} front + {tailTicks} tail), {restores} deterministic snapshot replays, {refusals} input/receipt refusals, {closed} completed returns");
