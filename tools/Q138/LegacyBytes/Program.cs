using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// This test references only the Q137 API. Run unchanged against the two revisions.
if(args.Length!=5)throw new ArgumentException("LegacyBytes PAIR SUBJECT PEER CAST FALL");
var docs=args.Select(File.ReadAllBytes).ToArray();
foreach(bool fall in new[]{false,true})
{
    using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    int frames=0;
    foreach(var (gap,power,turn,held) in new[]{(120,1000,197,1),(300,1000,197,1),(120,0,197,1),
                                              (120,1000,199,38),(300,1000,199,38)})
    for(int seat=0;seat<2;seat++)
    {
        var (a,b)=fall?SourceActualNeutralProgram.ParseParentCastRecovery(docs[0],docs[1],docs[2],docs[3],docs[4],power):
            SourceActualNeutralProgram.ParseParentCast(docs[0],docs[1],docs[2],docs[3],power);
        var sim=BattleSimulation.ForActualMixedSession(seat==0?a:b,seat==0?b:a,new(-600,600,0,60));
        var s=sim.CreatePublicOpeningStart(-gap/2f,gap/2f,1);
        hash.AppendData(BattleCheckpoint.Write(s));
        bool hit=gap==120 && power==1000;
        int end=hit?(fall?490:turn==197?269:275):400;
        InputBits forward=seat==0?InputBits.Right:InputBits.Left;
        InputBits back=seat==0?InputBits.Left:InputBits.Right;
        for(int t=0;t<end;t++)
        {
            var k=t==184 || t==turn?forward:t>184 && t<turn?back:
                t>turn && t<=turn+held?InputBits.LightPunch:0;
            var d=t is >=400 and <412?back:t==464?InputBits.LightPunch:0;
            var step=sim.Step(s,new(t,seat==0?k:d,seat==0?d:k));
            s=step.State;
            hash.AppendData(BattleCheckpoint.Write(s));
            hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.Events));
            hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.PublicOpeningRequests));
            frames++;
        }
    }
    Console.WriteLine($"{(fall?"Q137":"Q133")} {frames} {Convert.ToHexString(hash.GetHashAndReset())}");
}
