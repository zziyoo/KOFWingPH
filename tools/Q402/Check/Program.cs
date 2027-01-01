using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir){
 byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var m=F("source-unified-root.json");
 return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var banks=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(args[0],"banks",i.ToString()))).ToArray();
var r=banks[2].Actions;
Need(new[]{1200,1250,1210,1211,1212,1213,1215,1220,1221,1222}.All(r.States.Contains),"carry graph bodies");
Need(new[]{1220,1221,1222}.All(r.BorrowedReactionCandidates.Contains),"captured states authenticated");
Need(SourceActionBank.FrontEdgeBodyDistance(new(-160,160),120,1,15)==25&&
    SourceActionBank.FrontEdgeBodyDistance(new(-160,160),-120,-1,15)==25&&
    SourceActionBank.FrontEdgeBodyDistance(new(-160,160),144.5f,1,15)==0&&
    SourceActionBank.FrontEdgeBodyDistance(new(-160,160),-144.5f,-1,15)==0,"native directional edge truncation");
Console.WriteLine("PASS five banks parse; original delayed capture graph and all three borrowed receiver states");
