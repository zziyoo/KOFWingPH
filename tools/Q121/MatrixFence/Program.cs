using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Simulation;
var d=args.Take(12).Select(File.ReadAllBytes).ToArray();var stage=new StageDefinition(-500,500,0,0);
var p=SourceRugalOwnedSession.ParseWideRepeatMatrix(d[0],d[1],d[2],d[3],d[4],d[5],d[6],d[7],d[8],d[9],d[10],d[11]);
var host=BattleSimulation.ForRugalOwned(p,stage);int refused=0;
foreach(int seat in new[]{0,1})foreach(var case0 in new[]{(200,70f,15,InputBits.LightPunch),(200,85f,16,InputBits.LightPunch),(200,104f,16,InputBits.LightPunch),(200,70f,16,InputBits.HeavyKick),(200,70f,16,InputBits.Down|InputBits.LightPunch),(410,40f,16,InputBits.Down|InputBits.LightPunch),(430,40f,16,InputBits.Down|InputBits.HeavyKick)}){
 var (action,gap,wait,second)=case0;int face=seat==0?1:-1;float left=MathF.Floor(gap/2);bool down=action>=400;var neutral=down?InputBits.Down:InputBits.None;
 var raw=(action==200?InputBits.LightPunch:action==410?InputBits.HeavyPunch:InputBits.HeavyKick)|neutral;
 var s=host.CreateRugalOwnedStart(seat,-left*face,(gap-left)*face,false,1,3,80);bool done=false;
 FrameInput In(InputBits input)=>new(s.Frame,seat==0?input:0,seat==1?input:0);
 void Tick(InputBits input){s=host.Step(s,In(input)).State;var t=s.Fighter(seat).SourceRugalOwnedHost!.WideNormalSet!;done=t.Cursor?.Returned==true&&(t.Trip?.Cursor.TerminalRequested==true||t.Second?.Clock.Reaction.TerminalRequested==true||t.Second==null&&t.Receiver?.Clock.Reaction.TerminalRequested==true);}
 for(int n=0;n<30;n++)Tick(InputBits.None);if(down)for(int n=0;n<8;n++)Tick(neutral);Tick(raw);for(int i=0;i<150&&!done;i++)Tick(neutral);
 if(!done)throw new Exception("first terminal unavailable");for(int n=0;n<wait;n++)Tick(neutral);
 try{host.Step(s,In(second));throw new Exception("unproved new matrix action accepted");}catch(ArgumentException e){refused++;Console.WriteLine($"seat={seat} first={action} gap={gap} tail={wait} raw={second} refused: {e.Message}");}
}
if(refused!=14)throw new Exception("matrix fence coverage");Console.WriteLine($"Actual unproved matrix scope {refused} refusals");
