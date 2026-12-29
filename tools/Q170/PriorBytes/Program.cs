using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// The executable references only the frozen public APIs. Use identical IL
// with the parent and candidate DLLs, including ordered payment observations.
bool release=args.Length==11 && args[8]=="--release";
bool reselect=release || args.Length==10 && args[8]=="--reselect";
bool close=reselect || args.Length==10 && args[8]=="--close";
bool retry=close || args.Length==9 && args[8]=="--retry";
if(!retry && args.Length!=8)throw new ArgumentException("PriorBytes PAIR SUBJECT PEER CAST FALL SESSION COMMANDS RECAST [--retry | --close CLOSE | --reselect CLOSE | --release CLOSE RELEASE]");
var d=args.Take(8).Select(File.ReadAllBytes).ToArray();
foreach(bool recast in retry?new[]{true}:new[]{true,false})
{
    using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    int count=0;
    foreach(var name in release?Release.Routes:reselect?Reselect.Routes:close?Close.Routes:retry?Retry.Routes:recast?Recast.Routes:Continuous.Routes)
    for(int seat=0;seat<2;seat++)
    {
        var (a,b)=release?SourceActualNeutralProgram.ParseReleaseSession(
            d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],File.ReadAllBytes(args[9]),File.ReadAllBytes(args[10])):reselect?SourceActualNeutralProgram.ParseReselectSession(
            d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],File.ReadAllBytes(args[9]),Reselect.Power(name)):close?SourceActualNeutralProgram.ParseCloseRetrySession(
            d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],File.ReadAllBytes(args[9]),Close.Power(name)):retry?SourceActualNeutralProgram.ParseRetrySession(
            d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],Retry.Power(name)):recast
            ?SourceActualNeutralProgram.ParseRecastSession(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7])
            :SourceActualNeutralProgram.ParseContinuousSession(d[0],d[1],d[2],d[3],d[4],d[5],d[6]);
        var sim=BattleSimulation.ForActualMixedSession(seat==0?a:b,seat==0?b:a,new(-600,600,0,close?34:60));
        var state=sim.CreatePublicOpeningStart(-60,60,1);
        hash.AppendData(BattleCheckpoint.Write(state));
        for(int t=0;t<(release && name=="unlinked"?538:reselect?700:close?600:retry?700:recast?920:600);t++)
        {
            InputBits Sample(int player)
            {
                int role=player==seat?0:1;
                var f=player==0?InputBits.Right:InputBits.Left;
                var back=player==0?InputBits.Left:InputBits.Right;
                return release?Release.Input(name,role,t,f,back):reselect?Reselect.Input(name,role,t,f,back):close?Close.Input(name,role,t,f,back):retry?Retry.Input(name,role,t,f,back):recast?Recast.Input(name,role,t,f,back):Continuous.Input(name,role,t,f,back);
            }
            var step=sim.Step(state,new(t,Sample(0),Sample(1)));
            state=step.State;
            hash.AppendData(BattleCheckpoint.Write(state));
            hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.Events));
            hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.PublicOpeningRequests));
            hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.SourceContactWrites));
            count++;
        }
    }
    Console.WriteLine($"Q{(release?173:reselect?172:close?171:retry?170:recast?169:168)} {count} {Convert.ToHexString(hash.GetHashAndReset())}");
}
