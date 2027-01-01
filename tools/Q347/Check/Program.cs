using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
SourceActionBank Read(string dir)
{
 var b=File.ReadAllBytes(Path.Combine(dir,"source-action-bank.json"));
 return SourceActionBank.Parse(b,Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant());
}
var owner=Read(args[0]);var receiver=Read(args[1]);
SourceActionSelection Select(SourceActionBank b,int state)=>new(b.Archive,b.CommandSource,state,Definition:b.Definition,DefinitionSource:b.DefinitionSource);
SourceActionOrigin Origin(SourceActionBank b,int frame,float y)=>new(frame,0,"A","I","N",false,1,0,y,0,0,0,b.Profile.PowerMax,
 Enumerable.Range(0,60).ToDictionary(i=>i,_=>0),Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f),0,0,SourceRandomState.Begin(1));
var reaction=new SourceActionReactionFacts(0,5,0,0,10,3,2,0,0,0,.5f,false,true){FallFacts=new(true,4,0,30,null,-3.5f)};
SourceActionFacts Facts(SourceActionBank b,int frame)=>new(0,default,Commands:[],Life:b.Profile.Life,LifeMax:b.Profile.Life,RoundState:2,PalNo:1,GameTime:frame,AutoTurn:false,Alive:true){Reaction=reaction,AirAwareGroundGuard=true};
var actor=receiver.BeginSelected(Select(receiver,0),Origin(receiver,0,-10),Facts(receiver,0)).After;
actor=receiver.Step(receiver.PrepareGroundReception(actor,5020),Facts(receiver,1)).After;
var hit=owner.BeginSelected(Select(owner,9000),Origin(owner,0,0),Facts(owner,0)).After.ActiveHit!;
if(hit.Values["p2stateno"].AsInt!=6000||!owner.BorrowedReactionCandidates.Contains(6000))throw new Exception("unproved fixture contact source");
actor=receiver.PrepareBorrowedReception(actor,owner,hit.Values["p2stateno"].AsInt);
SourceActionFacts F(int frame)=>Facts(receiver,frame) with{BorrowedStateBank=owner};
if(args.Contains("--dynamic-refuse"))
{
 try{receiver.Step(actor,F(actor.Frame));throw new Exception("unproved dynamic borrowed animation accepted");}
 catch(SourceActionRefusedException e)when(e.Message.Contains("borrowed AIR animation authority"))
 {Console.WriteLine("PASS dynamic borrowed AIR value refused");}
 return;
}
for(int tick=0;tick<3;tick++)
{
 var step=receiver.Step(actor,F(actor.Frame));
 var wire=JsonSerializer.SerializeToUtf8Bytes(actor);
 var replay=receiver.Step(JsonSerializer.Deserialize<SourceActionCursor>(wire)!,F(actor.Frame));
 if(!JsonSerializer.SerializeToUtf8Bytes(step.After).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(replay.After)))throw new Exception("borrowed AIR replay");
 actor=step.After;
 Console.WriteLine($"tick={tick} state={actor.State} anim={actor.Animation} clocks={actor.AirTime} vars={actor.Execution.Variables["var(10)"]}/{actor.Execution.Variables["var(11)"]}/{actor.Execution.Variables["var(12)"]}");
 if(tick==0)
 {
  if(actor.State!=6000||actor.Animation!=77||actor.AirTime!=1||actor.BorrowedStateOwner!=owner.Identity||
     actor.BorrowedAnimation is not {} origin||origin.Owner!=owner.Identity||origin.Animation!=77||actor.Identity!=receiver.Identity||
     actor.Execution.Variables["var(10)"]!=1||actor.Execution.Variables["var(12)"]!=0||step.Display.Frame.Group!=77||step.Local.Hurt.Single().Left!=-7||
     receiver.ReadCursorAir(actor,owner).Pose.Frame.Group!=77)throw new Exception("wrong borrowed AIR");
  void Reject(Action f){try{f();throw new Exception("forged AIR accepted");}catch(ArgumentException){}}
  Reject(()=>receiver.ValidateCursor(actor));
  Reject(()=>receiver.ValidateCursor(actor with{BorrowedAnimation=origin with{Owner=receiver.Identity}},owner));
  Reject(()=>receiver.ValidateCursor(actor with{BorrowedAnimation=origin with{Site=999}},owner));
  Reject(()=>receiver.ValidateCursor(actor with{BorrowedAnimation=origin with{Frame=actor.Frame}},owner));
  Reject(()=>receiver.ValidateCursor(actor with{BorrowedAnimation=null},owner));
 }
 if(tick==1&&(actor.State!=5020||actor.BorrowedStateOwner!=null||actor.Animation!=77||actor.AirTime!=2||actor.BorrowedAnimation?.Owner!=owner.Identity||actor.Execution.Variables["var(11)"]!=1||actor.Execution.Variables["var(12)"]!=0))throw new Exception("selfstate erased AIR");
 if(tick==2&&(actor.Animation!=88||actor.AirTime!=1||actor.BorrowedAnimation!=null||actor.Execution.Variables["var(12)"]!=1||step.Display.Frame.Group!=88))throw new Exception("own AIR not restored");
}
Console.WriteLine("PASS animation ownership path");
