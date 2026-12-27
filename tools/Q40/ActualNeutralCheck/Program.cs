using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
var doc=JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var m=SourceActualNeutralProgram.Parse(doc);
var counts=doc.GetProperty("states").EnumerateArray().Select(x=>x.GetProperty("controllers").GetArrayLength()).ToArray();
Check(counts.SequenceEqual(new[]{20,5,95,4}),"actual global inventory");
int steps=0,restores=0,reads=0,sites=0,writes=0,random=0,transfers=0,animations=0,rejects=0,walk=0,idle=0;
uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
var wp=doc.GetProperty("walk");var constants=wp.GetProperty("constants");float fwd=BitConverter.UInt32BitsToSingle(constants.GetProperty("velocity.walk.fwd.x").GetUInt32()),back=BitConverter.UInt32BitsToSingle(constants.GetProperty("velocity.walk.back.x").GetUInt32()),friction=BitConverter.UInt32BitsToSingle(constants.GetProperty("movement.stand.friction").GetUInt32());
for(int seed=1;seed<=4;seed++)
{
    var vars=new int[60];vars[5]=6;vars[7]=9;vars[8]=vars[9]=vars[11]=vars[12]=1;
    var initial=new SourceActualNeutralPair(m.Enter(1,-220,vars),m.Enter(-1,220,vars),SourceRandomState.Begin(seed),0);
    var state=initial;
    for(int i=0;i<112;i++)
    {
        string[] Input(int offset)=>i>=72?[]:((i+offset)%24) switch{>=4 and <8=>["holdfwd"],>=12 and <16=>["holdback"],_=>[]};
        var a=Input(0);var b=Input(2);
        var before=JsonSerializer.SerializeToUtf8Bytes(state);var after=m.Step(state,a,b);
        var restored=m.Step(JsonSerializer.Deserialize<SourceActualNeutralPair>(before)!,a,b);
        Check(JsonSerializer.Serialize(after)==JsonSerializer.Serialize(restored),"real source neutral restore");
        Check(before.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(state)),"input mutation");
        int ExpectedDraw(SourceActualNeutralFrame f,string[] cmd)
        {
            bool moving=cmd.Length!=0;int time=(f.State==20)!=moving?0:f.Time;
            // Source -3 reads random in final triggerall every active tick;
            // additionally two voice triggeralls read it at state Time=1.
            return time==1?3:1;
        }
        Check(after.RandomReads==ExpectedDraw(state.P1,a)+ExpectedDraw(state.P2,b)&&after.After.Random.Draws==state.Random.Draws+after.RandomReads,"native eager/trigger group RNG");
        void Oracle(SourceActualNeutralFrame prior,SourceActualNeutralFrame f,string[] cmd)
        {
            bool moving=cmd.Length>0;float v=moving?(cmd[0]=="holdfwd"?fwd:back):0; // authored stop on PrevStateNo20
            Check(f.State==(moving?20:0)&&f.VelocityX==Bits(Math.Abs(v*friction)<1?0:v*friction),"actual walk/stand physics");
            Check(f.PositionX==Bits(BitConverter.UInt32BitsToSingle(prior.PositionX)+v*f.Facing),"source position");
            Check(f.Variables[5]==0&&f.Variables[8]==0&&f.Variables[9]==0&&f.Variables[11]==0&&f.Variables[12]==0,"global writes");
            if(f.Time>40)Check(f.Variables[7]==0,"actual timed global reset");
            if(moving)walk++;else idle++;
        }
        Oracle(state.P1,after.After.P1,a);Oracle(state.P2,after.After.P2,b);
        state=after.After;steps++;restores++;reads+=after.TriggerReads;sites+=after.EvaluatedSites;writes+=after.VariableWrites;random+=after.RandomReads;transfers+=after.StateChanges;animations+=after.AnimationWrites;
    }
    foreach(var bad in new[]{"CPU1","x","FF","not-a-source-command"})
    {
        try{m.Step(initial,[bad],[]);throw new Exception("unlinked command accepted");}catch(ArgumentException){rejects++;}
    }
}
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,reads,sites,writes,random,transfers,animations,rejects,walk,idle}));
