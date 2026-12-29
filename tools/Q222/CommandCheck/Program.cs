using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
var det=File.ReadAllBytes(args[0]);var cmd=File.ReadAllBytes(args[1]);var body=File.ReadAllBytes(args[2]);var physical=File.ReadAllBytes(args[3]);
var detector=SourceOrderedDetectorProgram.Parse(det,Hash(det),cmd);
var opening=SourceOrderedOpeningBodyProgram.Parse(body,Hash(body),detector);
var clock=SourceOpeningPhysicalCommandClock.Parse(physical,Hash(physical),detector,opening);
var pair=new SourceCrouchCommandOpening(clock);
var oracle=new CommandOracle(args[4],pair);
foreach(var route in oracle.Routes)
{
    var c=oracle.Begin(route);
    for(int t=308;t<=366;t++)c=oracle.Step(route,c,t,1,-1);
    oracle.Complete(route,c);
}
oracle.Finish();
