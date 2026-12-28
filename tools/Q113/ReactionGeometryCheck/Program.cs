using System.Text.Json;
using NewKOF.BattleCore.Combat;
var bytes=File.ReadAllBytes(args[0]);
var query=SourceReactionGeometry.Parse(bytes);
using var data=JsonDocument.Parse(File.ReadAllBytes(args[1]));
int hits=0,n=0,pointHits=0,standingDifferences=0,exclusiveHits=0;
var exclusive=data.RootElement.GetProperty("pointExclusive").EnumerateArray().Select(x=>x.GetInt32()).ToHashSet();
var expected=data.RootElement.GetProperty("results").EnumerateArray();
foreach(var c in data.RootElement.GetProperty("cases").EnumerateArray())
{
 int Int(string name)=>c.GetProperty(name).GetInt32();
 float F(string name)=>c.GetProperty(name).GetSingle();
 var x=query.Probe(Int("attack"),Int("ae"),Int("action"),Int("he"),Int("af"),Int("hf"),F("ax"),F("ay"),F("hx"),F("hy"));
 if(!expected.MoveNext())throw new Exception("Missing native result");
 var exp=expected.Current;n++;
 if(x.Hit!=exp.GetProperty("Hit").GetBoolean() || x.OverlapX!=exp.GetProperty("X").GetUInt32() || x.OverlapY!=exp.GetProperty("Y").GetUInt32()) throw new Exception($"Native discrepancy at {c}");
 if(x.Hit)hits++;
 if(exclusive.Contains(n-1)){if(!x.Hit||Int("action")!=5040||Int("he")!=1)throw new Exception("Missing exclusive native hurt point");exclusiveHits++;}
 if(Int("action")==5040&&Int("he")==1&&x.Hit)pointHits++;
 var neutral=query.Probe(Int("attack"),Int("ae"),0,1,Int("af"),Int("hf"),F("ax"),F("ay"),F("hx"),F("hy"));
 if(x.Hit!=neutral.Hit)standingDifferences++;
}
if(expected.MoveNext())throw new Exception("Extra native result");
if(n==0||hits==0||pointHits==0||standingDifferences==0||exclusiveHits==0||exclusiveHits!=exclusive.Count)throw new Exception("No discriminating evidence");
int rejects=0;
void Reject(Action f){try{f();}catch(ArgumentException){rejects++;return;}throw new Exception("Invalid query accepted");}
var corrupt=(byte[])bytes.Clone();corrupt[0]^=1;Reject(()=>SourceReactionGeometry.Parse(corrupt));
foreach(var bad in new (int a,int ae,int h,int he,int af,int hf,float x,float y,float hx,float hy)[]{(999,1,0,1,1,-1,0,0,0,0),(200,1,999,1,1,-1,0,0,0,0),(200,0,0,1,1,-1,0,0,0,0),(200,1,0,99,1,-1,0,0,0,0),(200,1,0,1,0,-1,0,0,0,0),(200,1,0,1,1,-1,float.NaN,0,0,0),(200,1,5161,1,1,-1,0,0,0,0),(200,1,0,1,1,-1,10001,0,0,0)}) Reject(()=>query.Probe(bad.a,bad.ae,bad.h,bad.he,bad.af,bad.hf,bad.x,bad.y,bad.hx,bad.hy));
Console.WriteLine($"Native rectangle queries {n}, hits {hits}, action 5040 element 1 hits {pointHits}, only-point hits {exclusiveHits}, differs from standing {standingDifferences}, rejects {rejects}");
