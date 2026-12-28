using System.Text.Json;
using NewKOF.BattleCore.Combat;
var p=SourceRugalNormalGeometry.Parse(File.ReadAllBytes(args[0]));
using var doc=JsonDocument.Parse(File.ReadAllBytes(args[1]));
var cases=doc.RootElement.GetProperty("cases").EnumerateArray().ToArray();
var native=doc.RootElement.GetProperty("results").EnumerateArray().ToArray();
int hits=0,points=0,pointHits=0,rejects=0;
void Reject(Action a){try{a();throw new Exception("invalid geometry accepted");}catch(ArgumentException){rejects++;}}
if(cases.Length!=native.Length)throw new Exception("native count");
for(int i=0;i<cases.Length;i++)
{
 var c=cases[i];var e=native[i];int N(string key)=>c.GetProperty(key).GetInt32();
 var a=p.Probe(N("state"),N("element"),N("attack"),N("hurt"),N("face"),c.GetProperty("gap").GetSingle());
 if(a.Hit!=e.GetProperty("Hit").GetBoolean()||a.OverlapX!=e.GetProperty("X").GetUInt32()||a.OverlapY!=e.GetProperty("Y").GetUInt32())
  throw new Exception($"native mismatch {i}: {c} expected {e} got {a}");
 if(a.Hit)hits++;
 if(N("state")==215&&N("element") is >=7 and <=11&&N("hurt")==1){points++;if(a.Hit)pointHits++;}
}
Reject(()=>p.Probe(215,7,0,1,0,159));
Reject(()=>p.Probe(215,7,0,1,1,float.NaN));
Reject(()=>p.Probe(215,7,1,1,1,159));
Reject(()=>p.Probe(215,999,0,1,1,159));
Reject(()=>p.Probe(999,7,0,1,1,159));
foreach(int face in new[]{-1,1})
{
 var middle=p.Probe(215,7,0,1,face,159);
 if(!middle.Hit||BitConverter.UInt32BitsToSingle(middle.OverlapX)!=12f||BitConverter.UInt32BitsToSingle(middle.OverlapY)!=2f)throw new Exception("actual point overlap");
 foreach(float gap in new[]{147f,175f})if(!p.Probe(215,7,0,1,face,gap).Hit)throw new Exception("inclusive point edge");
 foreach(float gap in new[]{146.75f,175.25f})if(p.Probe(215,7,0,1,face,gap).Hit)throw new Exception("outside point");
}
Console.WriteLine($"geometry {cases.Length} native AABB cases, {hits} contacts, {points} actual point samples ({pointHits} contacts), {rejects} rejects");
