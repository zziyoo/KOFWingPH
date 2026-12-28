using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// This executable references only the frozen public pair ABI. Run the same
// inputs against the parent and candidate to catch silent schema drift.
if(args.Length!=3)throw new ArgumentException("DefaultBytes PAIR SUBJECT PEER");
var blobs=args.Select(File.ReadAllBytes).ToArray();
using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
foreach(int slot in new[]{1,10})
foreach(int seat in new[]{0,1})
{
    var (a,b)=SourceActualNeutralProgram.ParsePublicPair(blobs[0],blobs[1],blobs[2],slot,1);
    var stage=new StageDefinition(-600,600,0,60);
    var sim=seat==0?BattleSimulation.ForActualMixedSession(a,b,stage):BattleSimulation.ForActualMixedSession(b,a,stage);
    var state=sim.CreatePublicOpeningStart(-35,35,1);
    hash.AppendData(BattleCheckpoint.Write(state));
    for(int t=0;t<320;t++)
    {
        int active=t==184?seat:1-seat;
        var key=t is 184 or 282?InputBits.LightPunch:t>=227&&t<230?(active==0?InputBits.Right:InputBits.Left):0;
        var step=sim.Step(state,new(t,active==0?key:0,active==1?key:0));
        state=step.State;
        hash.AppendData(BattleCheckpoint.Write(state));
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.Events));
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.PublicOpeningRequests));
    }
}
Console.WriteLine(Convert.ToHexString(hash.GetHashAndReset()));
