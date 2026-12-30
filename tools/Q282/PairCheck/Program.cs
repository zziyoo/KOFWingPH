using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
int N(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
uint B(string s)=>BitConverter.SingleToUInt32Bits(float.Parse(s,CultureInfo.InvariantCulture));
uint Bits(float n)=>BitConverter.SingleToUInt32Bits(n);
float F(uint n)=>BitConverter.UInt32BitsToSingle(n);
void Check(bool b,string name){if(!b)throw new InvalidDataException(name);}
const string cd="c0baf84e56cc897328c35771fa916ec3d6751ac3fc2655eedaa562717fa4b982",pd="f73c4dc58a59aeabcf3d02dfaaab0d280794acbd31a25f3b3099bed9db3ac11f";
var wire=File.ReadAllBytes(args[0]);var pair=File.ReadAllBytes(args[1]);
var gate=SourceBorrowedContactGate.Parse(File.ReadAllBytes(args[2]),"962518a393e54270ff91174465bd912aa28bfdb99382192764e50356ff7d7d74",File.ReadAllBytes(args[3]),File.ReadAllBytes(args[4]));
var wake=SourceOwnedWakeProgram.Parse(File.ReadAllBytes(args[5]),"8d6179056b33dfc83c6d545c8e61a5d4fbfdea74f5666d09b0642b80ae6e0240",File.ReadAllBytes(args[3]),File.ReadAllBytes(args[6]));
var p=new SourceGroundedFollowupPair(pair,pd,wire,cd,Bits(-160),Bits(160),gate);
int count=0,pushes=0,first=0,second=0,third=0,firstWhiffs=0,secondWhiffs=0,frames=0,rejects=0,ground=0,air=0,launch=0,returns=0,wakeFrames=0,ownedFrames=0,closed=0;
foreach(var file in args.Skip(7)){
 var rows=File.ReadLines(file).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2).ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'))).ToArray();
 int begin=Array.FindIndex(rows,x=>N(x["A"][0])==1550);
 var prior=rows[begin-1];var prefix=rows[(begin-8)..(begin+1)].Select(r=>N(r["input"][0])).ToArray();
 var ax=B(prior["A"][5]);var dx=B(prior["D"][5]);var dt=N(prior["D"][1]);var facing=N(prior["A"][9]);
 Check(prior["D"][0]=="0"&&prior["D"][2]=="0"&&B(prior["D"][6])==0,"quiet entry");
 var f=p.Enter(facing,prefix,ax,dx,dt);
 var history=new List<SourceFollowupSample>();
 bool hadFirst=false,hadSecond=false;
 int end=Array.FindIndex(rows,begin,r=>r["D"][0]=="5620");
 Check(end>begin,"missing original third entry");
 for(int i=begin;i<=end;i++){
  var r=rows[i];var a=r["A"];var d=r["D"];
  int hit=N(r["pause"][0])>0&&N(rows[i-1]["pause"][0])==0?N(r["hitdef"][0]):0;
  var sample=new SourceFollowupSample(N(r["input"][0]),hit);
  if(hit!=0){
   try{p.Step(f,sample.Raw,0);throw new InvalidDataException("contact suppressed by caller");}catch(ArgumentException){rejects++;}
  }
  var next=p.Step(f,sample.Raw);
  Check(next==p.Step(f,sample.Raw,sample.ContactId),"independent contact choice");
  var restored=JsonSerializer.Deserialize<SourceGroundedFollowupFrame>(JsonSerializer.Serialize(f))!;
  Check(next==p.Step(restored,sample.Raw,sample.ContactId),"restored step");
  if(f.Receiver.State==5001&&next.Receiver.State==0)returns++;
  f=next;history.Add(sample);
  string label=file+" row "+i;
  Check(f.Attacker.X==B(a[5])&&f.Receiver.X==B(d[5])&&f.Receiver.Y==B(d[7]),$"position {label} A={F(f.Attacker.X)}/{a[5]} D={F(f.Receiver.X)}/{d[5]} Y={F(f.Receiver.Y)}/{d[7]}");
  Check(f.Attacker.State==N(a[0])&&f.Attacker.Time==N(a[1])&&f.Attacker.Element==N(a[10])&&f.Attacker.DrawElement==N(a[11])&&f.Attacker.VX==B(a[6])&&f.Attacker.Pause==N(r["pause"][0]),"actor "+label);
  var g=f.Receiver;
  Check(g.State==N(d[0])&&g.Time==N(d[1])&&g.Animation==N(d[2])&&g.Posture==N(d[4])&&g.Element==N(d[10])&&g.DrawElement==N(d[11])&&g.VX==B(d[6])&&g.VY==B(d[8])&&g.Shake==N(r["shake"][0])&&g.HitTime==N(r["hit"][0]),$"receiver {label} calculated {g} original {string.Join('/',d)} hit {r["hit"][0]}");
  Check(p.VerifyReplay(facing,prefix,ax,dx,dt,history,f)==f,"pair history replay");
  if(hit!=0&&f.Attacker.State==1550){first++;hadFirst=true;}
  if(hit!=0&&f.Attacker.State==1551){second++;hadSecond=true;}
  if(i==end){
   Check(f.Borrowed!=null&&f.Borrowed.ReceiverX==g.X&&f.Borrowed.ReceiverY==g.Y&&f.Borrowed.PeerX==f.Attacker.X&&f.Borrowed.PeerPause==f.Attacker.Pause&&f.Borrowed.ReceiverShake==g.Shake,"computed borrowed handoff");
   third++;
  }else Check(f.Borrowed==null,"premature third entry");
  if(g.State==5001)ground++;
  if(g.State is 5030 or 5035 or 5050)air++;
  if(g.State==5000&&g.Launched)launch++;
  if(f.Overlap!=0)pushes++;frames++;
 }
 if(!hadFirst)firstWhiffs++;if(!hadSecond)secondWhiffs++;
 try{p.VerifyReplay(facing,prefix,ax,dx,dt,history,f with{Receiver=f.Receiver with{Y=0x41a00000}});throw new InvalidDataException("forged Y accepted");}catch(ArgumentException){rejects++;}
 try{p.VerifyReplay(facing,prefix,ax,dx,dt,history,f with{Borrowed=null});throw new InvalidDataException("forged handoff accepted");}catch(ArgumentException){rejects++;}
 try{p.Step(f,0);throw new InvalidDataException("post-handoff step accepted");}catch(ArgumentException){rejects++;}
 var trusted=new SourceOwnedWakeEntry(f.Borrowed!,0,0);
 var tail=wake.Enter(trusted);bool completed=false;
 for(int i=end+1;i<rows.Length;i++){
  var r=rows[i];var a=r["A"];var d=r["D"];string at=file+" row "+i;
  Check(r["input"].All(x=>N(x)==0),"non-neutral borrowed continuation "+at);
  var restored=JsonSerializer.Deserialize<SourceOwnedRecoveryCursor>(JsonSerializer.Serialize(tail))!;
  var next=wake.Step(trusted,tail);
  Check(next==wake.Step(trusted,restored),"borrowed continuation restore "+at);tail=next;
  var x=tail.Peer;var y=tail.Pair.Receiver;var o=tail.Owned;
  Check(tail.Ticks==i-end&&x.State==N(a[0])&&x.Time==N(a[1])&&x.Animation==N(a[2])&&x.Element==N(a[10])&&x.Pause==N(r["pause"][0])&&x.X==B(a[5])&&x.Y==B(a[7])&&x.VX==B(a[6]),"borrowed continuation actor "+at);
  wakeFrames++;
  if(o==null){
   Check(y.State==N(d[0])&&y.Time==N(d[1])&&y.Animation==N(d[2])&&y.Element==N(d[10])&&y.X==B(d[5])&&y.Y==B(d[7])&&y.VX==B(d[6])&&y.VY==B(d[8]),"borrowed continuation receiver "+at);
   Check(r["owners"][2]=="false"&&y.AnimationOwner==(r["owners"][3]=="true"?"receiver":"issuer")&&y.Mask==N(r["wake1"][0]),"borrowed ownership "+at);
  }else{
   ownedFrames++;
   Check(y.Returned&&r["owners"][2]=="true"&&r["owners"][3]=="true","owned wake identity "+at);
   Check(o.State==N(d[0])&&o.Time==N(d[1])&&o.Animation==N(d[2])&&o.Element==N(d[10])&&o.Control==bool.Parse(d[3])&&o.Posture==N(d[4])&&o.X==B(d[5])&&o.Y==B(d[7])&&o.Facing==N(d[9])&&B(d[6])==0&&B(d[8])==0,"owned wake state "+at);
   var masks=r["wake1"].Select(N).ToArray();
   Check(o.Mask0==masks[0]&&o.Time0==masks[1]&&o.Mask1==masks[2]&&o.Time1==masks[3],"owned wake protection "+at);
   if(o.Complete){completed=true;closed++;break;}
  }
 }
 Check(completed,"computed entry did not reach neutral wake completion");
 count++;
}
Check(pushes>0&&first>0&&second>0&&third==count&&firstWhiffs>0&&secondWhiffs>0&&ground>0&&air>0&&returns>0&&closed==count,"insufficient matrix coverage");
Console.WriteLine($"{count} native chains, {frames} computed paired frames/restores, {pushes} pushes, {first}/{second}/{third} first/second/third contacts, {firstWhiffs}/{secondWhiffs} first/second whiffs, {ground} ground recovery, {launch} launch shake, {air} airborne, {returns} standing returns, {rejects} rejects; {wakeFrames} linked borrowed/wake frames including {ownedFrames} owned frames, {closed} complete returns");
