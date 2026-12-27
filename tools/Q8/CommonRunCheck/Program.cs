using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
string Read(string label)=>File.ReadAllText(Path.Combine(args[0],label+".json"));
int controllers=0,runSteps=0,exitSteps=0,neutralSteps=0,restores=0,loops=0,movingExits=0,zeroExits=0,rejects=0;
foreach(var label in new[]{"Amber","Slate","AmberThreshold","SlateThreshold"})
{
    var model=SourceCommonRunProgram.Parse(JsonDocument.Parse(Read(label)).RootElement);
    bool amber=label.StartsWith("Amber");
    float threshold=label.EndsWith("Threshold")?7:2;
    float speed=amber?6:4.5f,friction=amber?.82f:.91f;
    int total=amber?5:6;
    Check(model.Duration==total&&model.LoopStartTick==1,"source run AIR");
    foreach(bool ctrl in new[]{false,true})
    foreach(int sysvar in new[]{-1,0,1})
    foreach(float start in new[]{-4f,0f,5f})
    foreach(int beats in new[]{0,1,4,6,12,27})
    {
        var run=model.Enter(Bits(start),ctrl,sysvar);float vx=start;
        for(int t=0;t<beats;t++)
        {
            var local=model.Execute(run,true);
            Check(local.After.VelocityX==Bits(speed)&&local.After.Control==ctrl&&local.After.NoWalk&&local.After.NoAutoTurn&&local.RequestedState is null&&local.After.SystemVariable1==sysvar,"run source order/control");
            controllers++;
            var step=model.Step(run,true,Bits(1));
            var replay=model.Step(JsonSerializer.Deserialize<SourceCommonRunFrame>(JsonSerializer.Serialize(run)),true,Bits(1));
            Check(step==replay,"run restore");restores++;
            vx=speed*friction;if(Math.Abs(vx)<1)vx=0;
            Check(step.Run is {} r&&step.Exit is null&&step.LocalDisplacementX==Bits(speed)&&r.VelocityX==Bits(vx),"run physics");
            var next=step.Run!.Value;int tick=t+1<total?t+1:1+(t+1-total)%(total-1);
            Check(next.Time==t+1&&next.AnimationTick==tick,"run animation clock");
            if(t+1>=total&&tick==1)loops++;
            run=next;runSteps++;
        }
        var exitControl=model.Execute(run,false);controllers++;
        Check(exitControl.RequestedState==0&&exitControl.After.VelocityX==Bits(speed)&&exitControl.After.NoWalk&&exitControl.After.NoAutoTurn&&exitControl.After.Control==ctrl,"release after ordered velSet/flags");
        var exitStep=model.Step(run,false,Bits(1));
        Check(exitStep==model.Step(JsonSerializer.Deserialize<SourceCommonRunFrame>(JsonSerializer.Serialize(run)),false,Bits(1)),"exit restore");
        restores++;exitSteps++;
        var exit=exitStep.Exit!.Value;
        Check(exitStep.Run is null&&exit.NoWalk&&exit.NoAutoTurn&&exit.Standing.Time==1&&exit.Standing.Animation==0&&exit.Standing.Control==ctrl&&exit.Standing.SystemVariable1==sysvar,"same-tick state0 without ctrl override");
        float displaced=speed>=threshold?speed:0;vx=displaced*friction;if(Math.Abs(vx)<1)vx=0;
        Check(exitStep.LocalDisplacementX==Bits(displaced)&&exit.Standing.VelocityX==Bits(vx),"release velocity before friction");
        if(displaced!=0)movingExits++;else zeroExits++;
        for(int t=1;t<=7;t++)
        {
            var continuation=model.StepNeutral(exit,Bits(1));
            Check(continuation==model.StepNeutral(JsonSerializer.Deserialize<SourceCommonRunExit>(JsonSerializer.Serialize(exit)),Bits(1)),"neutral restore");
            restores++;neutralSteps++;
            if(t==4||Math.Abs(vx)<threshold)vx=0;
            Check(continuation.LocalDisplacementX==Bits(vx),"public0 stop threshold/time=4");
            vx*=friction;if(Math.Abs(vx)<1)vx=0;
            exit=continuation.Exit!.Value;
            Check(exit.Standing.VelocityX==Bits(vx)&&exit.Standing.Time==t+1&&exit.Standing.Control==ctrl&&!exit.NoWalk&&!exit.NoAutoTurn&&exit.Standing.SystemVariable1==sysvar,"post-run neutral clock and flag reset");
        }
        Check(vx==0,"public state0 failed to stop");
    }
}
void Reject(Action<JsonNode> edit)
{
    var j=JsonNode.Parse(Read("Amber"))!;edit(j);
    try{SourceCommonRunProgram.Parse(JsonDocument.Parse(j.ToJsonString()).RootElement);}
    catch(ArgumentException){rejects++;return;}
    throw new InvalidOperationException("tampered run product accepted");
}
Reject(j=>j["finalLinked"]=true);
Reject(j=>j["dependency"]!["target"]=105);
Reject(j=>j["program"]!["control"]=true);
Reject(j=>j["program"]!["constants"]!["velocity.run.fwd.x"]=Bits(-6));
Reject(j=>j["program"]!["animation"]!["loopStart"]=99);
Reject(j=>j["program"]!["instructions"]![1]![2]![0]![1]="noJump");
Reject(j=>j["standingProgram"]!["state"]=50);
var m=SourceCommonRunProgram.Parse(JsonDocument.Parse(Read("Amber")).RootElement);
var startRun=m.Enter(0,true,0);var active=m.Step(startRun,true,Bits(1)).Run!.Value;
var stop=m.Step(active,false,Bits(1)).Exit!.Value;
void RejectCursor(Action action){try{action();}catch(ArgumentException){rejects++;return;}throw new InvalidOperationException("tampered run cursor accepted");}
RejectCursor(()=>m.Step(active with{AnimationTick=0},true,Bits(1)));
RejectCursor(()=>m.Step(active with{NoAutoTurn=false},true,Bits(1)));
RejectCursor(()=>m.Step(active with{VelocityX=Bits(6)},true,Bits(1)));
RejectCursor(()=>m.Step(active,true,Bits(.5f)));
RejectCursor(()=>m.StepNeutral(stop with{NoWalk=false},Bits(1)));
RejectCursor(()=>m.StepNeutral(stop with{Standing=stop.Standing with{VelocityX=0}},Bits(1)));
Check(exitSteps==432&&neutralSteps==3024&&controllers==runSteps+exitSteps&&restores==runSteps+exitSteps+neutralSteps&&movingExits==216&&zeroExits==216&&rejects==13&&loops>0,"incomplete run matrix");
Console.WriteLine(JsonSerializer.Serialize(new{controllers,runSteps,exitSteps,neutralSteps,restores,loops,movingExits,zeroExits,rejects}));
