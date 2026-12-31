using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
string p=args[0];byte[] Read(string n)=>File.ReadAllBytes(Path.Combine(p,n));
var manifest=Read("source-unified-root.json");
var root=SourceUnifiedRootProgram.Parse(manifest,Convert.ToHexString(SHA256.HashData(manifest)).ToLowerInvariant(),Read("source-command-bank.json"),Read("source-ordered-selection.json"),Read("source-ordered-negative.json"),Read("source-action-bank.json"));
var b=root.Actions;
var proof=new SourceActionSelection(b.Archive,b.CommandSource,0,Definition:b.Definition,DefinitionSource:b.DefinitionSource);
SourceActionFacts Facts(int seat,int tick)=>new(0,default,Commands:[],Life:b.Profile.Life,LifeMax:b.Profile.Life,RoundState:2,PalNo:seat==0?7:3,GameTime:tick,CameraX:13,AutoTurn:false,Alive:true,HitCounts:new(0,0,0),NativeActorId:seat==0?17:64);
SourceActionOrigin Origin(int seat)=>new(0,0,"S","I","N",true,seat==0?1:-1,seat==0?0:70,0,0,0,seat==0?100:200,b.Profile.PowerMax,Enumerable.Range(0,60).ToDictionary(i=>i,_=>0),Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f),0,0,SourceRandomState.Begin(1));
var a=b.BeginSelected(proof,Origin(0),Facts(0,0)).After;
var c=b.BeginSelected(proof,Origin(1),Facts(1,0)).After;
SourceLiveRouteActor Actor(int seat,SourceActionCursor action,SourceExplodsState effects)
{
    uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);var r=b.PlayerBox(action.Execution.StateType);var air=b.ReadAir(action.Animation,action.AirTime,action.AirElement);
    return SourceLiveRouteActor.FromHost(seat,b.Archive,new(new SourceActualNeutralFrame(action.Identity,action.State,action.PreviousState,action.Time,action.Animation,action.AirTime,action.Facing,Bits(action.X),Bits(action.VelocityX),action.Power,Enumerable.Range(0,60).Select(i=>action.Execution.Variables[$"var({i})"]).ToArray()),action.Frame){OwnedRound=new(Control:action.Control)},new(action.Execution.StateType,action.Execution.MoveType,r.Right,r.Left,action.Y,action.VelocityY,1,action.PowerMax,b.Profile.Life,seat==0?7:3,true,true){Unbound=true,FlatGround=true,P2RootAuthority=true,CameraX=13,MoveReversed=0,RoundsExisted=0,RoundNo=2,TeamMode=SourceRouteTeamMode.Single,TeamSide=seat+1,Alive=true,GetHitDamage=0,GetHitTime=-1,GetHitVariables=new(2,4,3,5,true,seat==0?.61f:.42f,2.5f),ScreenLeft=-147,WinKo=false,MatchOver=false,Lose=false,Win=false,HitOver=true,EdgeBack=0,EdgeFront=0,LegacyEdgeBodyOffsets=true,GameWidth=320,GameHeight=240,RootDrawOffsetX=0,RootDrawOffsetY=0},new(b.OwnActions,air.Durations,action.AirTime,air.TotalTime),[],[],Enumerable.Range(0,60).ToArray(),action.Floats.ToDictionary(x=>x.Key,x=>Bits(x.Value)),nativeActorId:seat==0?17:64) with{Labels=root.Labels,StageBounds=new(-160,160),TargetHitIds=[],Explods=effects,ProjectileHistory=new(null,null,null)};
}
var pair=new SourceUnifiedRootPairProgram(root,root);
var initial=new SourceUnifiedRootPairCursor(root.Adopt(a,root.Commands.Begin(),17),root.Adopt(c,root.Commands.Begin(),64),new SourceExplodsState(1,[],[]),a.Random){Helpers=new SourceRootHelpersState(1,100,16,[])};
SourceUnifiedRootPairStep Step(SourceUnifiedRootPairCursor q,SourceCommandKeys left=SourceCommandKeys.None,SourceCommandKeys right=SourceCommandKeys.None)
{
    var l=Actor(0,q.Left.Action,q.Explods);var r=Actor(1,q.Right.Action,q.Explods);
    return pair.Step(q,l,r,new(left,l.Root.Facing),new(right,r.Root.Facing),Facts(0,l.BoundaryTick),Facts(1,r.BoundaryTick));
}

var idle=Step(initial);
Check(idle.Status==SourceUnifiedRootStatus.Advanced,"ordered sound receipt: "+idle.Reason);
int V(SourceActionCursor q,int i)=>q.Execution.Variables[$"var({i})"];
var random=new SourceRandomFrame(initial.Random!.Value);
void Sounds(SourceUnifiedRootStep step,int nativeId)
{
    var first=random.Next()%2;var following=random.Next();var second=random.Next()%3;
    var sounds=step.Negative!.SoundPlays;
    Check(sounds.Count==2&&sounds[0].Phase==-3&&sounds[1].Phase==-2,"sound phase order");
    Check(sounds[0].NativeActorId==nativeId&&sounds[0].Bank=="S"&&sounds[0].Group==7&&sounds[0].Sample==first&&sounds[0].Channel==0&&sounds[0].StopOnGetHit&&!sounds[0].LowPriority,"actual first PlaySnd metadata and RNG");
    Check(sounds[1].NativeActorId==nativeId&&sounds[1].Bank=="F"&&sounds[1].Group==2&&sounds[1].Sample==second&&sounds[1].Channel==-1&&!sounds[1].StopOnGetHit,"actual second PlaySnd metadata");
    Check(V(step.After.Action,11)==following&&V(step.After.Action,12)==second,"later RNG/write is ordered and sound operand evaluated once");
}
Sounds(idle.Left!,17);Sounds(idle.Right!,64);
Check(idle.After.Random==random.State,"shared sound RNG committed once");
var failure=Step(initial,SourceCommandKeys.Y);
Check(failure.Status==SourceUnifiedRootStatus.Refused&&failure.After==initial&&failure.Left==null,"late refusal commits no sound requests or RNG");
var attack=Step(initial,SourceCommandKeys.X);
Check(attack.Status==SourceUnifiedRootStatus.Advanced,"CNS reaction and receiver metadata: "+attack.Reason);
var action=attack.After.Left.Action;
var transfer=action.HitState.ReceiverState;
Check(transfer is {State:231,UseAttackerLibrary:true,KeepState:false,Facing:1}&&transfer.ActionOwner==b.Identity&&action.ActiveHit!.Values["animtype"].Text=="HARD","native first letter CNS reaction and P2StateNo owner default");
var other=Step(initial,SourceCommandKeys.A);
Check(other.Status==SourceUnifiedRootStatus.Advanced&&other.After.Left.Action.HitState.ReceiverState is {State:232,UseAttackerLibrary:false},"explicit P2GetP1State overrides native default");
var replay=SourceUnifiedRootPairCheckpoint.Restore(SourceUnifiedRootPairCheckpoint.Capture(attack.After));
Check(replay.Left.Action.HitState.ReceiverState==transfer,"receiver metadata survives checkpoint");
var guarded=b.Step(action,Facts(0,action.Frame) with{Contact=new(0,1,0)});
Check(guarded.Contact.Guarded==1&&guarded.After.State==action.State,"guard does not request borrowed state");
try
{
    _=b.Step(action,Facts(0,action.Frame) with{Contact=new(1,0,0)});
    throw new Exception("unlinked hit transfer accepted");
}
catch(SourceActionRefusedException e){Check(e.Message.Contains("receiver state transfer"),"actual receiver gate: "+e.Message);}
Console.WriteLine("ordered sound metadata/RNG, rollback, CNS reaction, receiver owner/destination, guard and unlinked hit gate PASS");
