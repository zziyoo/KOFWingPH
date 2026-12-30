using System.Globalization;
using NewKOF.BattleCore.Combat;
void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
uint B(float x)=>BitConverter.SingleToUInt32Bits(x);
float F(string x)=>float.Parse(x,CultureInfo.InvariantCulture);
int N(string x)=>int.Parse(x,CultureInfo.InvariantCulture);
var raw=File.ReadAllBytes(args[0]);
const string digest="5d9ea3e20d9666a416ee9d8d95613a0c9a4c605b490bf65529d83465679b7295";
var program=SourceContactPaymentProgram.Parse(raw,digest);
var values=new SourceContactRegisters(new Dictionary<int,int>{{6,1},{21,2}},new Dictionary<int,uint>{{7,B(6.5f)},{8,B(15.5f)}},new Dictionary<(int,int),int>{{(40000,0),3}});
var expected=program.Evaluate(values);
Check(expected==new SourceContactNumbers(91,6,46,46,15,15,14,13),"authored arithmetic fixture");
Check(program.Evaluate(values with{Integers=new Dictionary<int,int>{{6,0},{21,2}}}).HitDamage==52,"alternate var6 branch");
Check(expected.BoundedDamage(100,1f,100,1.25)==73,"raw-to-actual damage rounding");
Check(expected.BoundedDamage(70,1f,100,1.25)==70,"life bound");
int rejected=0;
void Reject(Action action){try{action();throw new InvalidDataException("accepted invalid input");}catch(ArgumentException){rejected++;}}
Reject(()=>program.Evaluate(values with{Integers=new Dictionary<int,int>{{6,1}}}));
Reject(()=>program.Evaluate(values with{Floats=new Dictionary<int,uint>{{7,B(float.NaN)},{8,B(1)}}}));
Reject(()=>program.Evaluate(values with{HelperIntegers=new Dictionary<(int,int),int>()}));
Reject(()=>program.Evaluate(values with{HelperIntegers=new Dictionary<(int,int),int>{{(40000,0),200}}}));
Reject(()=>expected.BoundedDamage(100,1,100,0));
var invalid=raw.ToArray();invalid[0]^=1;Reject(()=>SourceContactPaymentProgram.Parse(invalid,digest));
int cases=0;
foreach(var file in args.Skip(1)){
 Dictionary<string,string[]>? prev=null;bool paid=false;int beforeLife=0,beforeAttackerPower=0,beforeDefenderPower=0,loss=0;SourceContactNumbers? terms=null;
 foreach(var line in File.ReadLines(file)){
  if(!line.StartsWith("Q80 "))continue;
  var f=line.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2).ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'));
  if(N(f["D"][0])==5620 && prev!=null && N(prev["D"][0])!=5620){
   var q=f["q279"];
   Check(q.Length==20,"missing physical source registers");
   Check(N(q[2])==0&&N(q[3])==1&&N(q[4])==0&&N(q[5])==0&&N(q[8])==0&&N(q[9])==0,"source eligibility");
   var v=new SourceContactRegisters(new Dictionary<int,int>{{6,N(q[0])},{21,N(q[1])}},new Dictionary<int,uint>{{7,B(F(q[6]))},{8,B(F(q[7]))}},new Dictionary<(int,int),int>{{(40000,0),N(q[5])}});
   var t=program.Evaluate(v);terms=t;
   Check(t==new SourceContactNumbers(N(f["hitdef"][4]),N(f["hitdef"][5]),N(q[13]),N(q[14]),N(q[15]),N(q[16]),N(q[17]),N(q[18])),"raw HitDef values");
   beforeLife=N(f["life"][1]);beforeAttackerPower=N(f["pow"][0]);beforeDefenderPower=N(f["pow"][1]);
   loss=t.BoundedDamage(N(q[19]),F(q[10]),N(q[11]),double.Parse(q[12],CultureInfo.InvariantCulture));
   Check(loss==N(f["ghv"][9])&&beforeLife==N(q[19]),"independent pending damage");
  }else if(terms.HasValue&&!paid){
   Check(N(f["life"][1])==beforeLife-loss&&N(f["pow"][0])==beforeAttackerPower+terms.Value.HitGetPower&&N(f["pow"][1])==beforeDefenderPower+terms.Value.HitGivePower,"once-only next tick payment");
   paid=true;cases++;
  } else if(paid)Check(N(f["life"][1])==beforeLife-loss,"duplicate life payment");
  prev=f;
 }
 Check(paid,"missing hit/payment "+file);
}
Console.WriteLine($"synthetic source calculation, {rejected} invalid inputs rejected; {cases} genuine contacts with raw and settled damage/power matched");
