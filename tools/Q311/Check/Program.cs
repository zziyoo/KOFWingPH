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

int V(SourceActionCursor c,int n)=>c.Execution.Variables[$"var({n})"];
var one=Step(initial);
Check(one.Status==SourceUnifiedRootStatus.Advanced,"member birth: "+one.Reason);
var l=one.After.Helpers!.Instances.Single(h=>h.Birth.Seat==0);
var r=one.After.Helpers.Instances.Single(h=>h.Birth.Seat==1);
Check(V(l.Cursor,1)==1&&V(r.Cursor,1)==1,"actual single enemy count");
Check(V(l.Cursor,2)==1&&V(r.Cursor,2)==2&&V(l.Cursor,3)==1&&V(r.Cursor,3)==1,"parent team side/mode");
Check(V(l.Cursor,4)==1&&V(r.Cursor,4)==1&&V(l.Cursor,5)==0&&V(r.Cursor,5)==0,"separate trigger lines suppress absent second enemy");
Check(V(l.Cursor,6)==0&&V(r.Cursor,6)==0&&one.After.Left.Action.Floats[38]==1&&one.After.Right.Action.Floats[38]==1,"drawgame false before round result, parent register write");
Check(l.Cursor.X==-10&&r.Cursor.X==80,"actual Member movement");
var wire=SourceUnifiedRootPairCheckpoint.Capture(one.After);
var two=Step(one.After);var replay=Step(SourceUnifiedRootPairCheckpoint.Restore(wire));
Check(two.Status==SourceUnifiedRootStatus.Advanced&&SourceUnifiedRootPairCheckpoint.Capture(two.After).SequenceEqual(SourceUnifiedRootPairCheckpoint.Capture(replay.After)),"Member state and shared clock replay");
var lb=Actor(0,initial.Left.Action,initial.Explods);var rb=Actor(1,initial.Right.Action,initial.Explods);
var missing=pair.Step(initial,lb with{Body=lb.Body with{P2RootAuthority=false}},rb,new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,lb.BoundaryTick),Facts(1,rb.BoundaryTick));
Check(missing.Status==SourceUnifiedRootStatus.Refused&&missing.After==initial,"unknown enemy inventory refuses atomic member creation");
var missingParent=pair.Step(initial,lb with{Body=lb.Body with{TeamSide=null}},rb,new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,lb.BoundaryTick),Facts(1,rb.BoundaryTick));
Check(missingParent.Status==SourceUnifiedRootStatus.Refused&&missingParent.After==initial,"unknown native parent side not presumed");
var missingWin=pair.Step(initial,lb with{Body=lb.Body with{Win=null}},rb,new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,lb.BoundaryTick),Facts(1,rb.BoundaryTick));
Check(missingWin.Status==SourceUnifiedRootStatus.Refused&&missingWin.After==initial,"unknown native parent result not presumed");
try
{
    _=pair.Step(initial,lb,rb,new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,lb.BoundaryTick) with{NumEnemy=2},Facts(1,rb.BoundaryTick));
    throw new Exception("contradictory NumEnemy accepted");
}
catch(ArgumentException){}
var lateDraw=pair.Step(initial,lb with{Body=lb.Body with{DrawGame=true}},rb with{Body=rb.Body with{DrawGame=true}},new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,lb.BoundaryTick) with{RoundState=4},Facts(1,rb.BoundaryTick) with{RoundState=4});
Check(lateDraw.Status==SourceUnifiedRootStatus.Advanced&&lateDraw.After.Helpers!.Instances.All(h=>V(h.Cursor,6)==1),"explicit native drawgame in finished round");
var unknownDraw=pair.Step(initial,lb,rb,new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,lb.BoundaryTick) with{RoundState=4},Facts(1,rb.BoundaryTick) with{RoundState=4});
Check(unknownDraw.Status==SourceUnifiedRootStatus.Refused&&unknownDraw.After==initial,"unknown finished-round draw result not guessed");
Console.WriteLine("Member helper: actual NumEnemy, direct parent team/result reads, trigger groups, parent writes, movement and atomic replay PASS");
