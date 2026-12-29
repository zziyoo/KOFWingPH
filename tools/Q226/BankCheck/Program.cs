using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
var det=File.ReadAllBytes(args[0]);var cmd=File.ReadAllBytes(args[1]);var body=File.ReadAllBytes(args[2]);var phy=File.ReadAllBytes(args[3]);
var detector=SourceOrderedDetectorProgram.Parse(det,Hash(det),cmd);
var opening=SourceOrderedOpeningBodyProgram.Parse(body,Hash(body),detector);
var clock=SourceOpeningPhysicalCommandClock.Parse(phy,Hash(phy),detector,opening);
var prefix=SourceCrouchHumanPrefix.Parse(File.ReadAllBytes(args[5]),body,phy,new SourceCrouchCommandOpening(clock));
var root=SourceCrouchRootBankChain.Parse(File.ReadAllBytes(args[5]),File.ReadAllBytes(args[7]),File.ReadAllBytes(args[8]));
var bank=new BankOracle(args[9],root);
var oracle=new PrefixOracle(args[4],args[6],prefix,bank);
SourceCrouchPrefixCursor? selected=null;
foreach(var route in oracle.Routes){var c=oracle.Begin(route);for(int t=308;t<=366;t++)c=oracle.Step(route,c,t,1,-1);oracle.Complete(route,c);if(route=="0-x-near")selected=c;}
oracle.Finish();bank.Finish();
// Test the actual reached bank-read boundary separately from source-derived samples.
var facts=oracle.SelectedFacts("0-x-near",0);var c0=prefix.Sample(prefix.Begin(),32|256,0,1,-1);
int rejects=0;
void Refuse(Action a){try{a();}catch(ArgumentException){rejects++;return;}throw new Exception("Unexpectedly admitted unknown bank");}
Refuse(()=>prefix.Evaluate(c0,0,facts with{Known=new bool[60]}));
Refuse(()=>prefix.Evaluate(c0,0,facts with{Known=new bool[59]}));
var fmask=new bool[60];fmask[59]=true;
Refuse(()=>prefix.Evaluate(selected!,0,facts with{Known=fmask}));
var extreme=facts.Bank.ToArray();extreme[36]=int.MaxValue;extreme[37]=int.MinValue;
if(System.Text.Json.JsonSerializer.Serialize(prefix.Evaluate(selected!,0,facts))!=System.Text.Json.JsonSerializer.Serialize(prefix.Evaluate(selected!,0,facts with{Bank=extreme})))throw new Exception("Unknown masked placeholders influenced selection");
Console.WriteLine($"Q226 MASK PASS: {rejects} explicit boundary refusals.");
