using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// The executable references only the frozen public APIs. Use identical IL
// with the parent and candidate DLLs, including ordered payment observations.
if(args.Length!=8)throw new ArgumentException("PriorBytes PAIR SUBJECT PEER CAST FALL SESSION COMMANDS RECAST");
var d=args.Select(File.ReadAllBytes).ToArray();
foreach(bool recast in new[]{true,false})
{
    using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    int count=0;
    foreach(var name in recast?Recast.Routes:Continuous.Routes)
    for(int seat=0;seat<2;seat++)
    {
        var (a,b)=recast
            ?SourceActualNeutralProgram.ParseRecastSession(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7])
            :SourceActualNeutralProgram.ParseContinuousSession(d[0],d[1],d[2],d[3],d[4],d[5],d[6]);
        var sim=BattleSimulation.ForActualMixedSession(seat==0?a:b,seat==0?b:a,new(-600,600,0,60));
        var state=sim.CreatePublicOpeningStart(-60,60,1);
        hash.AppendData(BattleCheckpoint.Write(state));
        for(int t=0;t<(recast?920:600);t++)
        {
            InputBits Sample(int player)
            {
                int role=player==seat?0:1;
                var f=player==0?InputBits.Right:InputBits.Left;
                var back=player==0?InputBits.Left:InputBits.Right;
                return recast?Recast.Input(name,role,t,f,back):Continuous.Input(name,role,t,f,back);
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
    Console.WriteLine($"Q{(recast?169:168)} {count} {Convert.ToHexString(hash.GetHashAndReset())}");
}
