using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
int N(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
uint B(string s)=>BitConverter.SingleToUInt32Bits(float.Parse(s,CultureInfo.InvariantCulture));
uint Bits(float n)=>BitConverter.SingleToUInt32Bits(n);
void Check(bool b,string name){if(!b)throw new InvalidDataException(name);}
const string cd="c0baf84e56cc897328c35771fa916ec3d6751ac3fc2655eedaa562717fa4b982",pd="7b9962b83c8768b91b2e1455797959ac0f14d0504b6e361dcdaeb430d2010b24";
var wire=File.ReadAllBytes(args[0]);var pair=File.ReadAllBytes(args[1]);
var p=new SourceGroundedFollowupPair(pair,pd,wire,cd,Bits(-160),Bits(160));
int count=0,pushes=0,contacts=0,whiffs=0,frames=0,rejects=0,ground=0;
foreach(var file in args.Skip(2)){
 var rows=File.ReadLines(file).Where(l=>l.StartsWith("Q80 ")).Select(l=>l.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2).ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'))).ToArray();
 int begin=Array.FindIndex(rows,x=>N(x["A"][0])==1550);
 var prior=rows[begin-1];var prefix=rows[(begin-8)..(begin+1)].Select(r=>N(r["input"][0])).ToArray();
 var ax=B(prior["A"][5]);var dx=B(prior["D"][5]);var dt=N(prior["D"][1]);var facing=N(prior["A"][9]);
 Check(prior["D"][0]=="0"&&prior["D"][2]=="0"&&B(prior["D"][6])==0,"quiet entry");
 var f=p.Enter(facing,prefix,ax,dx,dt);
 var history=new List<SourceFollowupSample>();
 bool hadFirst=false;
 for(int i=begin;i<rows.Length;i++){
  var r=rows[i];if(r["A"][0]=="1552")break;
  var a=r["A"];var d=r["D"];
  int hit=N(r["pause"][0])>0&&N(rows[i-1]["pause"][0])==0?N(r["hitdef"][0]):0;
  if(hit==50){try{p.Step(f,N(r["input"][0]));throw new InvalidDataException("silent acceptance of second contact");}catch(ArgumentException e){Check(e.Message.Contains("Second source contact"),e.Message);rejects++;}break;}
  var sample=new SourceFollowupSample(N(r["input"][0]),hit);
  if(hit==30){
   try{p.Step(f,sample.Raw,0);throw new InvalidDataException("first contact suppressed by caller");}catch(ArgumentException){rejects++;}
  }
  var next=p.Step(f,sample.Raw);
  Check(next==p.Step(f,sample.Raw,sample.ContactId),"independent contact choice");
  var restored=JsonSerializer.Deserialize<SourceGroundedFollowupFrame>(JsonSerializer.Serialize(f))!;
  Check(next==p.Step(restored,sample.Raw,sample.ContactId),"restored step");
  f=next;history.Add(sample);
  string label=file+" row "+i;
  Check(f.Attacker.X==B(a[5])&&f.Receiver.X==B(d[5]),$"position {label} A={BitConverter.UInt32BitsToSingle(f.Attacker.X)}/{a[5]} D={BitConverter.UInt32BitsToSingle(f.Receiver.X)}/{d[5]}");
  Check(f.Attacker.State==N(a[0])&&f.Attacker.Time==N(a[1])&&f.Attacker.Element==N(a[10])&&f.Attacker.DrawElement==N(a[11])&&f.Attacker.VX==B(a[6])&&f.Attacker.Pause==N(r["pause"][0]),"actor "+label);
  var g=f.Receiver;
  Check(g.State==N(d[0])&&g.Time==N(d[1])&&g.Animation==N(d[2])&&g.Element==N(d[10])&&g.DrawElement==N(d[11])&&g.VX==B(d[6])&&g.Shake==N(r["shake"][0])&&g.HitTime==N(r["hit"][0]),$"receiver {label} calculated {g} original {string.Join('/',d)} hit {r["hit"][0]}");
  Check(p.VerifyReplay(facing,prefix,ax,dx,dt,history,f)==f,"pair history replay");
  if(hit!=0){contacts++;hadFirst=true;}
  if(g.State==5001)ground++;
  if(f.Overlap!=0)pushes++;frames++;
 }
 if(!hadFirst)whiffs++;
 try{p.VerifyReplay(facing,prefix,ax,dx,dt,history,f with{Receiver=f.Receiver with{X=0}});throw new InvalidDataException("forged position accepted");}catch(ArgumentException){rejects++;}
 try{p.Step(f,0,50);throw new InvalidDataException("later contact accepted");}catch(ArgumentException){rejects++;}
 count++;
}
Check(pushes>0&&contacts>0&&whiffs>0&&ground>0,"insufficient matrix coverage");
Console.WriteLine($"{count} native prefixes, {frames} independently computed paired frames/restores, {pushes} pushes, {contacts} admitted first contacts, {whiffs} first-whiff paths, {ground} ground recovery frames, {rejects} rejects");
