using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceTerryGroundDetectorCursor(SourceCrouchCommandCursor Commands,SourceOrderedQueueSnapshot Queue);
public sealed record SourceTerryGroundDetectorSeat(string[] Commands,int PriorHuman,int Human,int? Write);
public sealed record SourceTerryGroundDetectorStep(SourceTerryGroundDetectorCursor Next,SourceTerryGroundDetectorSeat[] Seats);

/// <summary>Authenticated dual-seat physical clock and detector queue in the
/// original neutral-intro and ground-posture domain. Does not admit attacks,
/// movement of arbitrary actors, or externally supplied per-frame command names.</summary>
public sealed class SourceTerryGroundDetector
{
    readonly SourceOrderedDetectorProgram _detector;
    readonly SourceCrouchCommandOpening _commands;
    readonly HashSet<string> _names;
    SourceTerryGroundDetector(SourceOrderedDetectorProgram detector,SourceCrouchCommandOpening commands,HashSet<string> names)
        =>(_detector,_commands,_names)=(detector,commands,names);
    static string H(byte[] x)=>Convert.ToHexString(SHA256.HashData(x)).ToLowerInvariant();
    static void Need(bool b,string why)=>SourceOrderedActorQueue.Require(b,why);
    public static SourceTerryGroundDetector Parse(byte[] detector,byte[] command,byte[] body,byte[] physical)
    {
        var d=SourceOrderedDetectorProgram.Parse(detector,H(detector),command);
        var o=SourceOrderedOpeningBodyProgram.Parse(body,H(body),d);
        var c=new SourceCrouchCommandOpening(SourceOpeningPhysicalCommandClock.Parse(physical,H(physical),d,o));
        using var doc=JsonDocument.Parse(command);
        var names=doc.RootElement.GetProperty("definitions").EnumerateArray().Select(e=>e.GetProperty("name").GetString()!).ToHashSet(StringComparer.Ordinal);
        return new(d,c,names);
    }
    SourceOrderedActorQueue New()=>new(_detector,56,new Dictionary<int,int>{{0,56},{1,57}},new[]{0,1});
    public SourceTerryGroundDetectorCursor Begin()=>new(_commands.Begin(),New().Capture());
    public SourceTerryGroundDetectorStep Step(SourceTerryGroundDetectorCursor c,int keys0,int keys1,int roundPhase)
    {
        int tick=c.Commands.Tick;
        Need(tick>=0&&tick<=490&&tick==c.Queue.Tick,"Unproved detector epoch");
        Need(tick<309?keys0==0&&keys1==0&&roundPhase is 0 or 1 or 2:
            roundPhase==2&&(keys0 is 0 or 2 or 8)&&(keys1 is 0 or 2 or 4)&&(keys0==0||keys1==0),
            "Unproved grounded physical detector input");
        return Advance(c,keys0,keys1,roundPhase,1,-1);
    }
    internal SourceTerryGroundDetectorStep StepCrossed(SourceTerryGroundDetectorCursor c,int keys0,int keys1,int face0,int face1)
    {
        int tick=c.Commands.Tick;Need(tick is >=309 and <=490&&tick==c.Queue.Tick&&face0 is 1 or -1&&face1 is 1 or -1&&keys0 is 0 or 2 or 8 or 9&&keys1 is 0 or 2 or 4 or 5,"Unproved crossed physical detector boundary");
        return Advance(c,keys0,keys1,2,face0,face1);
    }
    SourceTerryGroundDetectorStep Advance(SourceTerryGroundDetectorCursor c,int keys0,int keys1,int roundPhase,int face0,int face1)
    {
        var q=New();q.Restore(c.Queue);
        var next=_commands.Sample(c.Commands,keys0,keys1,face0,face1);
        string[][] names=[_commands.Active(next,0),_commands.Active(next,1)];
        int[] before=[q.Root(0).Var59,q.Root(1).Var59];int?[] writes=[null,null];
        q.Execute((a,actor)=>{
            if(actor.Slot==0){
                Need(actor.Move==SourceOrderedActorQueue.Idle&&actor.Var59 is -1 or 0,"Unproved grounded root detector actor");
                writes[actor.Seat]=a.Negative(actor.Id).Write?.After;
            }else{
                Need(actor.Source==30000,"Unproved grounded detector helper");
                a.Negative(actor.Id);a.DetectorBody(actor.Id,roundPhase,names[actor.Seat].Where(_names.Contains));
            }
        });
        return new(new(next,q.Capture()),Enumerable.Range(0,2).Select(s=>new SourceTerryGroundDetectorSeat(names[s],before[s],q.Root(s).Var59,writes[s])).ToArray());
    }
}
