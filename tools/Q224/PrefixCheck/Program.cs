using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
var det=File.ReadAllBytes(args[0]);var cmd=File.ReadAllBytes(args[1]);var body=File.ReadAllBytes(args[2]);var phy=File.ReadAllBytes(args[3]);var root=File.ReadAllBytes(args[5]);
var detector=SourceOrderedDetectorProgram.Parse(det,Hash(det),cmd);
var bodies=SourceOrderedOpeningBodyProgram.Parse(body,Hash(body),detector);
var host=SourceCrouchHumanPrefix.Parse(root,body,phy,new SourceCrouchCommandOpening(SourceOpeningPhysicalCommandClock.Parse(phy,Hash(phy),detector,bodies)));
var oracle=new PrefixOracle(args[4],args[6],host);
foreach(var route in oracle.Routes)
{
    var c=oracle.Begin(route);
    for(int t=308;t<=366;t++)c=oracle.Step(route,c,t,1,-1);
    oracle.Complete(route,c);
}
oracle.Finish();
// Synthetic guards, separate from native actual receipts.
int rejects=0;
void Refuse(Action a){try{a();}catch(ArgumentException){rejects++;return;}throw new Exception("Expected unsupported prefix rejection");}
var facts=oracle.SelectedFacts("0-x-near",0);
var early=host.Sample(host.Begin(),32|256,0,1,-1);
var priority=host.Evaluate(early,0,facts);
if(priority.Site!=56||priority.Destination!=250)throw new Exception($"Earlier standing CD priority was not derived: {priority}");
Refuse(()=>host.Evaluate(host.Sample(early,0,0,1,-1),0,facts));
var repeated=host.Sample(host.Begin(),8,0,1,-1);
repeated=host.Sample(repeated,0,0,1,-1);repeated=host.Sample(repeated,8,0,1,-1);repeated=host.Sample(repeated,0,0,1,-1);
Refuse(()=>host.Evaluate(repeated,0,facts));
var diagonal=host.Sample(host.Begin(),8,0,1,-1);
diagonal=host.Sample(diagonal,10,0,1,-1);diagonal=host.Sample(diagonal,8,0,1,-1);diagonal=host.Sample(diagonal,0,0,1,-1);
Refuse(()=>host.Evaluate(diagonal,0,facts));
var turned=host.Sample(host.Begin(),0,0,1,-1);turned=host.Sample(turned,0,0,-1,1);
Refuse(()=>host.Evaluate(turned,0,facts));
Refuse(()=>host.Evaluate(early,0,facts with{HelperPresent=false}));
Refuse(()=>SourceCrouchHumanPrefix.Parse(root.Concat(new byte[]{32}).ToArray(),body,phy,new SourceCrouchCommandOpening(SourceOpeningPhysicalCommandClock.Parse(phy,Hash(phy),detector,bodies))));
Console.WriteLine($"Q224 SYNTHETIC PASS: original earlier CD priority and {rejects} explicit refusals.");
