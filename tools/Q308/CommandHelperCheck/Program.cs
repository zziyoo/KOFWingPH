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
    return SourceLiveRouteActor.FromHost(seat,b.Archive,new(new SourceActualNeutralFrame(action.Identity,action.State,action.PreviousState,action.Time,action.Animation,action.AirTime,action.Facing,Bits(action.X),Bits(action.VelocityX),action.Power,Enumerable.Range(0,60).Select(i=>action.Execution.Variables[$"var({i})"]).ToArray()),action.Frame){OwnedRound=new(Control:action.Control)},new(action.Execution.StateType,action.Execution.MoveType,r.Right,r.Left,action.Y,action.VelocityY,1,action.PowerMax,b.Profile.Life,seat==0?7:3,true,true){Unbound=true,FlatGround=true,P2RootAuthority=true,CameraX=13,MoveReversed=0,RoundsExisted=0,RoundNo=2,TeamMode=SourceRouteTeamMode.Single,TeamSide=seat+1,Alive=true,GetHitDamage=0,GetHitTime=-1,ScreenLeft=-147,WinKo=false,Lose=false,HitOver=true,EdgeBack=0,EdgeFront=0,LegacyEdgeBodyOffsets=true,GameWidth=320,GameHeight=240,RootDrawOffsetX=0,RootDrawOffsetY=0},new(b.OwnActions,air.Durations,action.AirTime,air.TotalTime),[],[],Enumerable.Range(0,60).ToArray(),action.Floats.ToDictionary(x=>x.Key,x=>Bits(x.Value)),nativeActorId:seat==0?17:64) with{Labels=root.Labels,StageBounds=new(-160,160),TargetHitIds=[],Explods=effects,ProjectileHistory=new(null,null,null)};
}
var pair=new SourceUnifiedRootPairProgram(root,root);
var initial=new SourceUnifiedRootPairCursor(root.Adopt(a,root.Commands.Begin(),17),root.Adopt(c,root.Commands.Begin(),64),new SourceExplodsState(1,[],[]),a.Random){Helpers=new SourceRootHelpersState(1,100,16,[])};
SourceUnifiedRootPairStep Step(SourceUnifiedRootPairCursor q,SourceCommandKeys left=SourceCommandKeys.None,SourceCommandKeys right=SourceCommandKeys.None)
{
    var l=Actor(0,q.Left.Action,q.Explods);var r=Actor(1,q.Right.Action,q.Explods);
    return pair.Step(q,l,r,new(left,l.Root.Facing),new(right,r.Root.Facing),Facts(0,l.BoundaryTick),Facts(1,r.BoundaryTick));
}
var leftBoundary=Actor(0,initial.Left.Action,initial.Explods);
var rightBoundary=Actor(1,initial.Right.Action,initial.Explods);
var missingScreen=pair.Step(initial,leftBoundary with{Body=leftBoundary.Body with{ScreenLeft=null}},rightBoundary,new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,leftBoundary.BoundaryTick),Facts(1,rightBoundary.BoundaryTick));
Check(missingScreen.Status==SourceUnifiedRootStatus.Refused&&missingScreen.After==initial,"missing screen origin refuses atomic helper allocation");
var missingTimer=pair.Step(initial,leftBoundary,rightBoundary with{Body=rightBoundary.Body with{GetHitTime=null}},new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,leftBoundary.BoundaryTick),Facts(1,rightBoundary.BoundaryTick));
Check(missingTimer.Status==SourceUnifiedRootStatus.Refused&&missingTimer.After==initial,"missing native hit timer not assumed reset");
var one=Step(initial,SourceCommandKeys.Right|SourceCommandKeys.X,SourceCommandKeys.Left|SourceCommandKeys.X);
Check(one.Status==SourceUnifiedRootStatus.Advanced,"birth: "+one.Reason);
Check(one.After.Left.Action.Floats[20]==1f&&one.After.Right.Action.Floats[20]==1f,"own and peer DEF yaccel read");
Check(V(one.After.Left.Action,28)==0&&one.After.Left.Action.Floats[28]==2.5f&&V(one.After.Left.Action,29)==1,"legacy assignment and idle opponent hit attribute");
Check(V(one.After.Left.Action,22)==-1&&V(one.After.Right.Action,22)==-1,"explicit reset hit timer");
var lh=one.After.Helpers!.Instances.Single(h=>h.Birth.Seat==0&&h.Birth.SourceId==8000);var rh=one.After.Helpers.Instances.Single(h=>h.Birth.Seat==1&&h.Birth.SourceId==8000);
int V(SourceActionCursor c,int n)=>c.Execution.Variables[$"var({n})"];
Check(one.After.Helpers.Instances.Where(h=>h.Birth.SourceId==8001).Count()==2&&one.After.Helpers.Instances.Where(h=>h.Birth.SourceId==8001).All(h=>h.Birth.X==-142f&&h.Birth.Y==-9999f&&h.Birth.Facing==1),"screen helper anchor and facing");
Check(V(lh.Cursor,2)==0&&V(rh.Cursor,2)==0&&V(lh.Cursor,3)==1&&V(rh.Cursor,3)==1,"birth nil command differs from root active input");
Check(V(lh.Cursor,4)==7&&V(rh.Cursor,4)==3&&lh.Cursor.Floats[3]==-13f&&rh.Cursor.Floats[3]==57f,"root palette and camera-relative X");
Check(V(lh.Cursor,6)==1&&V(rh.Cursor,6)==1,"newborn -1 actually executed with native preheader ctrl");
var two=Step(one.After,SourceCommandKeys.Right|SourceCommandKeys.X,SourceCommandKeys.Left|SourceCommandKeys.X);
Check(two.Status==SourceUnifiedRootStatus.Advanced,"independent command tick: "+two.Reason);
lh=two.After.Helpers!.Instances.Single(h=>h.Birth.Seat==0&&h.Birth.SourceId==8000);rh=two.After.Helpers.Instances.Single(h=>h.Birth.Seat==1&&h.Birth.SourceId==8000);
Check(V(lh.Cursor,2)==1&&V(rh.Cursor,2)==1&&V(lh.Cursor,5)==1&&V(rh.Cursor,5)==1,"held X and reversed helper facing independent of root");
Check(V(lh.Cursor,6)==2&&V(rh.Cursor,6)==2,"helper -1 has independent actual writes");
var wire=SourceUnifiedRootPairCheckpoint.Capture(two.After);
var three=Step(two.After);var replay=Step(SourceUnifiedRootPairCheckpoint.Restore(wire));
Check(three.Status==SourceUnifiedRootStatus.Advanced&&SourceUnifiedRootPairCheckpoint.Capture(three.After).SequenceEqual(SourceUnifiedRootPairCheckpoint.Capture(replay.After)),"command and RNG checkpoint replay");
var switched=Step(two.After,SourceCommandKeys.Z,SourceCommandKeys.None);
Check(switched.Status==SourceUnifiedRootStatus.Advanced&&switched.After.Helpers!.Instances.Single(h=>h.Birth.Seat==0&&h.Birth.SourceId==8000).Cursor.State==8002&&V(switched.After.Helpers.Instances.Single(h=>h.Birth.Seat==0&&h.Birth.SourceId==8000).Cursor,7)==99,"actual existing helper -1 selection enters and executes its body");
try
{
    _=new SourceRootHelpersState(two.After.Helpers!.NextInstanceId,two.After.Helpers.NextNativeId,two.After.Helpers.MaxPerSeat,
       two.After.Helpers.Instances.Select(h=>h.Birth.KeyControl?h with{Commands=root.Commands.Begin()}:h).ToArray());
    throw new Exception("forged helper input clock accepted");
}
catch(ArgumentException){}
var fail=Step(two.After,SourceCommandKeys.None,SourceCommandKeys.Y);
Check(fail.Status==SourceUnifiedRootStatus.Refused&&fail.After==two.After&&SourceUnifiedRootPairCheckpoint.Capture(fail.After).SequenceEqual(wire),"late helper failure rolls back command buffer and both roots");
Console.WriteLine("independent helper command birth, facing, redirect, authored -1 and rollback PASS");
