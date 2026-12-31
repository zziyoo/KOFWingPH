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
SourceActionFacts Facts(int seat,int tick)=>new(0,default,Commands:[],Life:b.Profile.Life,LifeMax:b.Profile.Life,RoundState:2,PalNo:1,GameTime:tick,AutoTurn:false,Alive:true,HitCounts:new(0,0,0),NativeActorId:seat==0?17:64);
SourceActionOrigin Origin(int seat)=>new(0,0,"S","I","N",true,seat==0?1:-1,seat==0?0:70,0,0,0,seat==0?100:200,b.Profile.PowerMax,Enumerable.Range(0,60).ToDictionary(i=>i,_=>0),Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f),0,0,SourceRandomState.Begin(1));
var a=b.BeginSelected(proof,Origin(0),Facts(0,0)).After;
var c=b.BeginSelected(proof,Origin(1),Facts(1,0)).After;
SourceLiveRouteActor Actor(int seat,SourceActionCursor action,SourceExplodsState effects)
{
    uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);var r=b.PlayerBox(action.Execution.StateType);var air=b.ReadAir(action.Animation,action.AirTime,action.AirElement);
    return SourceLiveRouteActor.FromHost(seat,b.Archive,new(new SourceActualNeutralFrame(action.Identity,action.State,action.PreviousState,action.Time,action.Animation,action.AirTime,action.Facing,Bits(action.X),Bits(action.VelocityX),action.Power,Enumerable.Range(0,60).Select(i=>action.Execution.Variables[$"var({i})"]).ToArray()),action.Frame){OwnedRound=new(Control:action.Control)},new(action.Execution.StateType,action.Execution.MoveType,r.Right,r.Left,action.Y,action.VelocityY,1,action.PowerMax,b.Profile.Life,1,true,true){Unbound=true,FlatGround=true,P2RootAuthority=true,CameraX=0,MoveReversed=0,RoundsExisted=0,RoundNo=2,TeamMode=SourceRouteTeamMode.Single,TeamSide=seat+1,Alive=true,GetHitDamage=0,WinKo=false,Win=false,Lose=false,HitOver=true,EdgeBack=0,EdgeFront=0,LegacyEdgeBodyOffsets=true,GameWidth=320,GameHeight=240,RootDrawOffsetX=0,RootDrawOffsetY=0},new(b.OwnActions,air.Durations,action.AirTime,air.TotalTime),[],[],Enumerable.Range(0,60).ToArray(),action.Floats.ToDictionary(x=>x.Key,x=>Bits(x.Value)),nativeActorId:seat==0?17:64) with{Labels=root.Labels,StageBounds=new(-160,160),TargetHitIds=[],Explods=effects,ProjectileHistory=new(null,null,null)};
}
var pair=new SourceUnifiedRootPairProgram(root,root);
var initial=new SourceUnifiedRootPairCursor(root.Adopt(a,root.Commands.Begin(),17),root.Adopt(c,root.Commands.Begin(),64),new SourceExplodsState(1,[],[]),a.Random){Helpers=new SourceRootHelpersState(1,100,16,[])};
SourceUnifiedRootPairStep Step(SourceUnifiedRootPairCursor q,SourceCommandKeys left=SourceCommandKeys.None,SourceCommandKeys right=SourceCommandKeys.None)
{
    var l=Actor(0,q.Left.Action,q.Explods);var r=Actor(1,q.Right.Action,q.Explods);
    return pair.Step(q,l,r,new(left,l.Root.Facing),new(right,r.Root.Facing),Facts(0,l.BoundaryTick),Facts(1,r.BoundaryTick));
}
var failedBirth=Step(initial,SourceCommandKeys.None,SourceCommandKeys.Y);
Check(failedBirth.Status==SourceUnifiedRootStatus.Refused&&failedBirth.After==initial,"root refusal rolls back helper birth");
var noLose=Actor(0,initial.Left.Action,initial.Explods) with{Body=Actor(0,initial.Left.Action,initial.Explods).Body with{Lose=null}};
var noLoseStep=pair.Step(initial,noLose,Actor(1,initial.Right.Action,initial.Explods),new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,initial.Left.Action.Frame),Facts(1,initial.Right.Action.Frame));
Check(noLoseStep.Status==SourceUnifiedRootStatus.Refused&&noLoseStep.After==initial,"unknown native Lose not guessed");
var withNoHit=Actor(1,initial.Right.Action,initial.Explods);
var unknownHit=pair.Step(initial,Actor(0,initial.Left.Action,initial.Explods),withNoHit with{Body=withNoHit.Body with{HitOver=null}},new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,initial.Left.Action.Frame),Facts(1,initial.Right.Action.Frame));
Check(unknownHit.Status==SourceUnifiedRootStatus.Refused&&unknownHit.After==initial,"unknown parent hit timer rejects whole helper pair");
var unknownWinActor=Actor(0,initial.Left.Action,initial.Explods);
var noWin=pair.Step(initial,unknownWinActor with{Body=unknownWinActor.Body with{Win=null}},Actor(1,initial.Right.Action,initial.Explods),new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,initial.Left.Action.Frame),Facts(1,initial.Right.Action.Frame));
Check(noWin.Status==SourceUnifiedRootStatus.Refused&&noWin.After==initial,"unknown Win fact does not become false and rolls back effects");
var one=Step(initial);
Check(one.Status==SourceUnifiedRootStatus.Advanced,"helper birth and body advance: "+one.Reason);
Check(one.After.Left.Assertions.HasFlag(SourceRootAssertions.NoShadow)&&one.After.Right.Assertions.HasFlag(SourceRootAssertions.NoShadow),"root local visual flag");
var helpers=one.After.Helpers!;
Check(helpers.NextNativeId==102&&helpers.NextInstanceId==3&&helpers.Instances.Count==2&&one.HelperSteps!.Count==2,"distinct runtime allocator and native identity");
var left=helpers.Instances[0];var right=helpers.Instances[1];
Check(left.Birth is {NativeId:100,SourceId:8000,Seat:0,RootNativeId:17,X:10,Y:9,Facing:1,OwnPalette:true}&&right.Birth is {NativeId:101,SourceId:8000,Seat:1,RootNativeId:64,X:60,Y:9,Facing:-1},"P1-relative creation and owner identity");
Check(left.Cursor.State==8000&&left.Cursor.Time==1&&right.Cursor.Time==1&&left.Cursor.Frame==one.After.Left.Action.Frame,"new idle helper runs after roots in same world tick");
Check(one.After.Left.Action.Execution.Variables["var(14)"]==1&&one.After.Right.Action.Execution.Variables["var(14)"]==1&&
      one.After.Left.Action.Execution.Variables["var(15)"]==0&&one.After.Right.Action.Execution.Variables["var(15)"]==1,"newborn count visible during both root scans");
Check(left.Cursor.Execution.Variables["var(2)"]==1&&right.Cursor.Execution.Variables["var(2)"]==1&&
      left.Cursor.Execution.Variables["var(3)"]==100&&right.Cursor.Execution.Variables["var(3)"]==200&&left.Cursor.Execution.Variables["var(4)"]==4&&left.Cursor.Execution.Variables["var(5)"]==1&&right.Cursor.Execution.Variables["var(5)"]==2,"typed parent/root reads and own register bank");
Check(one.After.Left.Action.Execution.Variables["var(25)"]==104&&one.After.Right.Action.Execution.Variables["var(25)"]==104,"parent writes and same-frame readback");
Check(left.Cursor.Floats[6]==.75f&&right.Cursor.Floats[6]==.75f&&one.After.Left.Action.Floats[8]==.75f&&one.After.Right.Action.Floats[8]==.75f,"float writes preserve ownership and immediate readback");
Check(left.Cursor.Execution.Variables["var(7)"]==100&&right.Cursor.Execution.Variables["var(7)"]==101&&left.Cursor.Execution.Variables["var(8)"]==1&&left.Cursor.Execution.Variables["var(9)"]==1&&left.Cursor.Execution.Variables["var(10)"]==1,"helper native self ID and IsHelper");
var refusedOperand=Step(initial,SourceCommandKeys.X,SourceCommandKeys.None);
Check(refusedOperand.Status==SourceUnifiedRootStatus.Refused&&refusedOperand.After==initial,"invalid operand refuses when capacity permits creation");
var effects=one.After.Explods;
var rootOwner=new SourceExplodOwner(0,0);
var hOwner=new SourceExplodOwner(0,0,1);
var rOwner=new SourceExplodOwner(1,1,2);
Check(effects.NextInstanceId==15&&effects.Instances.Count==14&&effects.Instances.All(e=>e.Time==1),"single shared effect allocator and one world clock");
Check(effects.Count(rootOwner,73)==1&&effects.Count(hOwner,73)==1&&effects.Count(rOwner,73)==1,"same source ID isolated by creator");
Check(one.After.Left.Action.Execution.Variables["var(30)"]==1&&one.After.Right.Action.Execution.Variables["var(30)"]==1&&left.Cursor.Execution.Variables["var(11)"]==1&&right.Cursor.Execution.Variables["var(11)"]==1,"positive root and helper count see immediately created local objects");
Check(one.After.Left.Action.Execution.Variables["var(31)"]==1,"explicit Win=false");
Check(one.After.Left.Action.Execution.Variables["var(32)"]==1&&one.After.Right.Action.Execution.Variables["var(32)"]==1&&!one.Left!.Positive!.Destroyed,"root DestroySelf evaluates its authored param but does not destroy root");
var le=effects.Instances.Single(e=>e.Owner==hOwner&&e.SourceId==73);var re=effects.Instances.Single(e=>e.Owner==rOwner&&e.SourceId==73);
Check(le.RootVisual is {NativeActorId:100,ScreenLeft:true,ScreenRight:false,X:5,Y:45,ScaleX:.5f}&&re.RootVisual is {NativeActorId:101,ScreenLeft:false,ScreenRight:true,X:-5,Y:45,ScaleX:.5f},"left/right screen anchors preserve offsets and own modification");
Check(one.HelperSteps![0].Action.Effects.Any(e=>e.Kind=="explod"&&e.Values["id"].AsInt==73&&e.Values["scalex"].AsFloat==0),"true zero initial scale captured");
var world=effects.Instances.Single(e=>e.Owner==hOwner&&e.SourceId==74);
var rightWorld=effects.Instances.Single(e=>e.Owner==rOwner&&e.SourceId==74);
Check(world.X==NewKOF.BattleCore.Numerics.FixedPoint.FromInt(16)&&world.Y==NewKOF.BattleCore.Numerics.FixedPoint.FromInt(-6)&&rightWorld.X==NewKOF.BattleCore.Numerics.FixedPoint.FromInt(54),"world effects bind exact post-controller helper pose");
var before=SourceUnifiedRootPairCheckpoint.Capture(one.After);
var failed=Step(one.After,SourceCommandKeys.None,SourceCommandKeys.X);
Check(failed.Status==SourceUnifiedRootStatus.Refused&&failed.Reason!.Contains("helper",StringComparison.OrdinalIgnoreCase)&&failed.After==one.After&&SourceUnifiedRootPairCheckpoint.Capture(failed.After).SequenceEqual(before),"late second helper refusal rolls back first helper writes and full pair");
var restored=SourceUnifiedRootPairCheckpoint.Restore(before);
var two=Step(one.After);var replay=Step(restored);
Check(two.Status==SourceUnifiedRootStatus.Advanced&&two.After.Helpers!.Instances.Count==2&&
      two.After.Helpers.Instances.All(h=>h.Cursor.Time==2)&&SourceUnifiedRootPairCheckpoint.Capture(two.After).SequenceEqual(SourceUnifiedRootPairCheckpoint.Capture(replay.After)),"continuous helper clock and exact checkpoint replay");
Check(two.After.Explods.Count(hOwner,74)==0&&two.After.Explods.Count(rOwner,74)==0&&two.After.Explods.Count(rootOwner,74)==1&&
      two.After.Explods.Count(hOwner,75)==0&&two.After.Explods.Count(rOwner,75)==0&&two.After.Explods.Count(rootOwner,76)==0,"explicit helper removal and finite expiry cannot remove root's matching effect");
Check(two.After.Explods.Instances.Single(e=>e.Owner==hOwner&&e.SourceId==73).InstanceId==le.InstanceId&&two.After.Explods.Instances.Single(e=>e.Owner==hOwner&&e.SourceId==73).Time==2,"modify preserves allocation, age");
var three=Step(two.After);
Check(three.Status==SourceUnifiedRootStatus.Advanced&&three.After.Helpers!.Instances.Count==0&&three.HelperSteps!.All(h=>h.Action.Destroyed),"destroy self prunes both at their native turns");
Check(three.After.Left.Action.Execution.Variables["var(25)"]==4&&three.After.Right.Action.Execution.Variables["var(25)"]==4,"DestroySelf aborts positive tail");
var orphan=three.After.Explods.Instances.Single(e=>e.Owner==hOwner&&e.SourceId==73);
var orphanWorld=three.After.Explods.Instances.Single(e=>e.Owner==hOwner&&e.SourceId==77);
Check(orphan.RootVisual!.Helper!.RetiredFrame==two.After.Left.Action.Frame&&orphan.Time==3&&three.After.Explods.Count(rOwner)==0,"default DestroySelf keeps left effect; removeexplods=1 removes right");
var four=Step(three.After);
Check(four.Status==SourceUnifiedRootStatus.Advanced&&four.After.Helpers!.NextNativeId==102&&four.After.Helpers.NextInstanceId==3&&four.After.Left.Action.Execution.Variables["var(14)"]==0&&four.After.Right.Action.Execution.Variables["var(14)"]==0,"destroyed inventory gone, no reused IDs");
var capped=initial with{Helpers=new SourceRootHelpersState(1,17,1,[])};
var bounded=Step(capped,SourceCommandKeys.X,SourceCommandKeys.None);
Check(bounded.Status==SourceUnifiedRootStatus.Advanced&&bounded.After.Helpers!.Instances[0].Birth.NativeId==18&&bounded.After.Helpers.Instances.Count==2,"allocator skips live root ID and full owner skips invalid operand");
Check(four.After.Explods.Instances.Single(e=>e.InstanceId==orphan.InstanceId).Time==4&&four.After.Explods.Instances.Single(e=>e.InstanceId==orphanWorld.InstanceId).X==orphanWorld.X,"orphan clocks continue without rebinding to root");
var restoredOrphan=SourceUnifiedRootPairCheckpoint.Restore(SourceUnifiedRootPairCheckpoint.Capture(three.After));
Check(SourceUnifiedRootPairCheckpoint.Capture(Step(restoredOrphan).After).SequenceEqual(SourceUnifiedRootPairCheckpoint.Capture(four.After)),"orphan provenance checkpoint replay");
var five=Step(four.After);
Check(five.Status==SourceUnifiedRootStatus.Advanced&&five.After.Helpers!.Instances.Select(h=>h.Birth.NativeId).SequenceEqual(new[]{102,103}),"replacement helper allocates new creator identity");
Check(five.After.Explods.Count(hOwner,73)==1&&five.After.Explods.Count(new SourceExplodOwner(0,0,3),73)==1&&five.After.Helpers!.Instances[0].Cursor.Execution.Variables["var(11)"]==1,"replacement cannot count or modify previous helper's persistent effects");
var forged=three.After.Explods.Instances.Select(e=>e.InstanceId==orphan.InstanceId?e with{RootVisual=e.RootVisual! with{NativeActorId=64}}:e).ToArray();
bool refusedForgery=false;
try{_=SourceUnifiedRootPairCheckpoint.Capture(three.After with{Explods=new SourceExplodsState(three.After.Explods.NextInstanceId,forged,three.After.Explods.Removals)});}
catch(ArgumentException){refusedForgery=true;}
Check(refusedForgery,"forged orphan cannot impersonate other native root");
Console.WriteLine("candidate positive root/helper Explod creation, owned same-tick count, native screen/P1 binding, modification, retirement, orphan clock and rollback PASS");
