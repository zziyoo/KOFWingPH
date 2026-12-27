using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
var doc=JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var program=SourceActualNeutralProgram.Parse(doc);
BattleSimulation Make()=>BattleSimulation.ForActualNeutral(program,new StageDefinition(-600,600,0,60));
int steps=0,restores=0,walk=0,idle=0,rejects=0,draws=0,transfers=0;
for(int seed=1;seed<=4;seed++)
{
    var bank=new int[60];bank[5]=6;bank[7]=9;bank[8]=bank[9]=bank[11]=bank[12]=1;
    var sim=Make();var state=sim.CreateActualNeutralStart(-220,220,seed,bank,bank);
    var local=new SourceActualNeutralPair(program.Enter(1,-220,bank),program.Enter(-1,220,bank),SourceRandomState.Begin(seed),0);
    for(int i=0;i<112;i++)
    {
        string[] Input(int offset)=>i>=72?[]:((i+offset)%24) switch{>=4 and <8=>["holdfwd"],>=12 and <16=>["holdback"],_=>[]};
        InputBits Raw(string[] cmd,int seat)=>cmd.Length==0?0:(cmd[0]=="holdfwd")==(seat==0)?InputBits.Right:InputBits.Left;
        var a=Input(0);var b=Input(2);var input=new FrameInput(i,Raw(a,0),Raw(b,1));
        var bytes=BattleCheckpoint.Write(state);var expected=program.Step(local,a,b);
        var step=sim.Step(state,input);var replay=Make().Step(BattleCheckpoint.Read(bytes),input);
        Check(BattleCheckpoint.Write(step.State).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay.State))&&step.Events.SequenceEqual(replay.Events),"actual Step restore");
        Check(bytes.AsSpan().SequenceEqual(BattleCheckpoint.Write(state)),"prior mutated");
        Check(step.AdvancedExactlyOneFrame&&step.Events.Count==0&&step.Contacts.Count==0,"exclusive actual host output");
        for(int seat=0;seat<2;seat++)
        {
            var f=step.State.Fighter(seat);var r=f.SourceActualNeutralHost!.Root;var e=seat==0?expected.After.P1:expected.After.P2;
            Check(JsonSerializer.Serialize(r)==JsonSerializer.Serialize(e)&&f.Health==1200&&f.Power==e.Power,"native cursor projection");
            if(r.State==20)walk++;else idle++;
        }
        Check(step.State.SourceRandom==expected.After.Random,"shared RNG");
        draws+=expected.RandomReads;transfers+=expected.StateChanges;steps++;restores++;
        state=step.State;local=expected.After;
    }
    var prior=sim.CreateActualNeutralStart(-220,220,seed,bank,bank);
    void Refuse(Action a){try{a();}catch(ArgumentException){rejects++;return;}catch(InvalidOperationException){rejects++;return;}catch(JsonException){rejects++;return;}throw new Exception("unproved host accepted");}
    Refuse(()=>sim.Step(prior,new(0,InputBits.LightPunch,0)));
    Refuse(()=>sim.Step(prior,new(0,InputBits.Down,0)));
    Refuse(()=>sim.Step(prior,new(0,InputBits.Right|InputBits.Left,0)));
    Refuse(()=>new BattleSimulation().Step(prior,new(0,0,0)));
    Refuse(()=>sim.CreateActualNeutralStart(-599,220,seed,bank,bank));
    Refuse(()=>sim.CreateActualNeutralStart(-30,30,seed,bank,bank));
    var r1=sim.Step(prior,new(0,InputBits.Right,0)).State;
    var r2=sim.Step(r1,new(1,0,0)).State;
    Refuse(()=>sim.Step(r2,new(2,InputBits.Right,0)));
    var closing=sim.CreateActualNeutralStart(-40,40,seed,bank,bank);
    Refuse(()=>sim.Step(closing,new(0,InputBits.Right,InputBits.Left)));
    var nearWall=sim.CreateActualNeutralStart(-582,220,seed,bank,bank);
    Refuse(()=>sim.Step(nearWall,new(0,InputBits.Left,0)));
    Check(state.Fighter(0).SourceActualNeutralHost!.Root.Variables is System.Collections.ObjectModel.ReadOnlyCollection<int>,"immutable native variable bank");
    Check(BattleCheckpoint.Read(BattleCheckpoint.Write(state)).Fighter(0).SourceActualNeutralHost!.Root.Variables is System.Collections.ObjectModel.ReadOnlyCollection<int>,"immutable restored bank");
    var json=JsonNode.Parse(BattleCheckpoint.Write(state))!;
    Check(json["RootSchema"]!.GetValue<string>()=="Q41/C/ActualNeutralHost","root schema");
    void Edit(Action<JsonNode> e){var j=json.DeepClone();e(j);Refuse(()=>{var s=BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(j.ToJsonString()));Make().Step(s,new(s.Frame,0,0));});}
    Edit(j=>j.AsObject().Remove("RootSchema"));
    Edit(j=>j["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["Root"]!["Owner"]=new string('0',64));
    Edit(j=>j["Fighters"]![0]!["State"]!["PositionX"]=0);
    Edit(j=>j["Fighters"]![0]!["State"]!["SourceActualNeutralHost"]!["LastForwardFrame"]=state.Frame+10);
}
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,walk,idle,rejects,draws,transfers}));
