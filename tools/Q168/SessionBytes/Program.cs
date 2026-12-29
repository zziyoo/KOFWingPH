using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Use only the frozen Q138 public API. Run the same executable against both assemblies.
if(args.Length!=6)throw new ArgumentException("SessionBytes PAIR SUBJECT PEER CAST FALL SESSION");
var docs=args.Select(File.ReadAllBytes).ToArray();
using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
int frames=0;
foreach(string route in LegacyPlan.Routes)
for(int seat=0;seat<2;seat++)
{
    var (a,b)=SourceActualNeutralProgram.ParseParentCastSession(docs[0],docs[1],docs[2],docs[3],docs[4],docs[5]);
    var sim=BattleSimulation.ForActualMixedSession(seat==0?a:b,seat==0?b:a,new(-600,600,0,60));
    var state=sim.CreatePublicOpeningStart(-60,60,1);
    hash.AppendData(BattleCheckpoint.Write(state));
    for(int t=0;t<600;t++)
    {
        InputBits Keys(int player)=>LegacyPlan.Input(route,seat==player?0:1,t,
            player==0?InputBits.Right:InputBits.Left,player==0?InputBits.Left:InputBits.Right);
        var input=new FrameInput(t,Keys(0),Keys(1));
        if(route=="trade" && t==476)
        {
            try{sim.Step(state,input);}
            catch(ArgumentException){break;}
            throw new InvalidDataException("Legacy session admitted competing strikes.");
        }
        var step=sim.Step(state,input);
        state=step.State;
        hash.AppendData(BattleCheckpoint.Write(state));
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.Events));
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.PublicOpeningRequests));
        frames++;
    }
}
Console.WriteLine($"Q138 {frames} {Convert.ToHexString(hash.GetHashAndReset())}");
