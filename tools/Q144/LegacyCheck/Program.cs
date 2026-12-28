using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Intentionally references only the pre-Q144 default host. Compile unchanged
// against the exact parent Core and the candidate; compare complete bytes.
using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
int steps=0;
for(int run=0;run<8;run++)
{
    var stage=new StageDefinition(-600,600,0,60);
    var sim=new BattleSimulation(stage:stage);
    var state=BattleState.CreateDefault();
    hash.AppendData(BattleCheckpoint.Write(state));
    ulong rng=(ulong)(run+1);
    for(int t=0;t<240;t++)
    {
        rng=unchecked(rng*6364136223846793005UL+1442695040888963407UL);
        var a=(InputBits)((rng>>32)&255);
        var b=(InputBits)((rng>>40)&255);
        if((a& (InputBits.Left|InputBits.Right))==(InputBits.Left|InputBits.Right))a&=~InputBits.Left;
        if((b& (InputBits.Left|InputBits.Right))==(InputBits.Left|InputBits.Right))b&=~InputBits.Right;
        var input=new FrameInput(state.Frame,a,b);
        var old=BattleCheckpoint.Write(state);
        var stepped=sim.Step(state,input);
        var other=new BattleSimulation(stage:stage).Step(BattleCheckpoint.Read(old),input);
        var next=BattleCheckpoint.Write(stepped.State);
        if(!next.SequenceEqual(BattleCheckpoint.Write(other.State))
            ||!JsonSerializer.SerializeToUtf8Bytes(stepped.Events).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(other.Events)))
            throw new InvalidDataException("Legacy checkpoint replay");
        state=stepped.State;steps++;
        hash.AppendData(next);hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(stepped.Events));hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(stepped.PublicOpeningRequests));
    }
}
Console.WriteLine($"{steps} legacy steps/restores {Convert.ToHexString(hash.GetHashAndReset())}");
