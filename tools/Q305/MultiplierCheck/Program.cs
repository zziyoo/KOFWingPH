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
SourceActionOrigin Origin(int seat)=>new(0,0,"S","I","N",true,seat==0?1:-1,seat==0?0:70,0,0,0,0,b.Profile.PowerMax,Enumerable.Range(0,60).ToDictionary(i=>i,_=>0),Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f),0,0,SourceRandomState.Begin(1));
var a=b.BeginSelected(proof,Origin(0),Facts(0,0)).After;
var c=b.BeginSelected(proof,Origin(1),Facts(1,0)).After;
SourceLiveRouteActor Actor(int seat,SourceActionCursor action,SourceExplodsState effects)
{
    uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);var r=b.PlayerBox(action.Execution.StateType);var air=b.ReadAir(action.Animation,action.AirTime,action.AirElement);
    return SourceLiveRouteActor.FromHost(seat,b.Archive,new(new SourceActualNeutralFrame(action.Identity,action.State,action.PreviousState,action.Time,action.Animation,action.AirTime,action.Facing,Bits(action.X),Bits(action.VelocityX),action.Power,Enumerable.Range(0,60).Select(i=>action.Execution.Variables[$"var({i})"]).ToArray()),action.Frame){OwnedRound=new(Control:action.Control)},new(action.Execution.StateType,action.Execution.MoveType,r.Right,r.Left,action.Y,action.VelocityY,1,action.PowerMax,b.Profile.Life,1,true,true){Unbound=true,FlatGround=true,P2RootAuthority=true,CameraX=0,MoveReversed=0,RoundsExisted=0,RoundNo=2,TeamMode=SourceRouteTeamMode.Single,TeamSide=seat+1,Alive=true,GetHitDamage=0,WinKo=false,EdgeBack=0,EdgeFront=0,LegacyEdgeBodyOffsets=true,GameWidth=320,GameHeight=240,RootDrawOffsetX=0,RootDrawOffsetY=0},new(b.OwnActions,air.Durations,action.AirTime,air.TotalTime),[],[],Enumerable.Range(0,60).ToArray(),action.Floats.ToDictionary(x=>x.Key,x=>Bits(x.Value)),nativeActorId:seat==0?17:64) with{Labels=root.Labels,StageBounds=new(-160,160),TargetHitIds=[],Explods=effects,ProjectileHistory=new(null,null,null)};
}
var pair=new SourceUnifiedRootPairProgram(root,root);
var initial=new SourceUnifiedRootPairCursor(root.Adopt(a,root.Commands.Begin(),17),root.Adopt(c,root.Commands.Begin(),64),new SourceExplodsState(1,[],[]),a.Random);
SourceUnifiedRootPairStep Step(SourceUnifiedRootPairCursor q,SourceCommandKeys left=SourceCommandKeys.None,SourceCommandKeys right=SourceCommandKeys.None)
{
    var l=Actor(0,q.Left.Action,q.Explods);var r=Actor(1,q.Right.Action,q.Explods);
    return pair.Step(q,l,r,new(left,l.Root.Facing),new(right,r.Root.Facing),Facts(0,l.BoundaryTick),Facts(1,r.BoundaryTick));
}
var one=Step(initial);
Check(one.Status==SourceUnifiedRootStatus.Advanced,"first dual root advances "+one.Reason);
var rng=new SourceRandomFrame(initial.Random!.Value);
int firstDraw=rng.Next(),secondDraw=rng.Next();
Check(one.After.Left.Action.Execution.Variables["var(20)"]==firstDraw&&one.After.Right.Action.Execution.Variables["var(20)"]==secondDraw&&one.After.Random==rng.State,"native seat order draws from shared stream");
var initL=Actor(0,initial.Left.Action,initial.Explods);var initR=Actor(1,initial.Right.Action,initial.Explods);
var missingAir=pair.Step(initial,initL with{Air=null},initR,new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,initL.BoundaryTick),Facts(1,initR.BoundaryTick));
Check(missingAir.Status==SourceUnifiedRootStatus.Refused&&missingAir.After==initial,"unknown AIR is not known out of range");
var missingRound=pair.Step(initial,initL with{Body=initL.Body with{RoundNo=null}},initR,new(SourceCommandKeys.None,1),new(SourceCommandKeys.None,-1),Facts(0,initL.BoundaryTick),Facts(1,initR.BoundaryTick));
Check(missingRound.Status==SourceUnifiedRootStatus.Refused&&missingRound.After==initial,"round number not inferred");
Check(one.After.Explods.NextInstanceId==5&&one.After.Explods.Instances.Count==4&&one.After.Explods.Instances.All(e=>e.Time==1),"shared ID allocator and exactly one world update");
Check(one.After.Left.Action.Execution.Variables["var(10)"]==0&&one.After.Right.Action.Execution.Variables["var(10)"]==1,"later root sees earlier root's staged creation");
Check(one.After.Left.Action.Execution.Variables["var(11)"]==b.Profile.Life&&one.After.Left.Action.Execution.Variables["var(12)"]==0&&one.After.Left.Action.Execution.Variables["var(13)"]==0,"direct undefined comparison vs legacy skip, undefined interval, real const life and round number");
var firstLeftHold=one.After.Explods.Instances.Single(e=>e.Owner.Seat==0&&e.SourceId==74);
var firstRightHold=one.After.Explods.Instances.Single(e=>e.Owner.Seat==1&&e.SourceId==74);
Check(firstLeftHold.RootVisual!.ScaleX==0&&firstLeftHold.RootVisual.ScaleY==1&&firstRightHold.RootVisual!.ScaleX==1,"same-frame zero scale modifies only the creating owner");
Check(one.After.Left.Attack==new SourceRootAttack(.5f)&&one.After.Right.Attack is null,"local scalar attack state does not affect other seat");
var numbers=new SourceContactNumbers(90,0,0,0,0,0,0,0);
Check(numbers.BoundedDamage(999,one.After.Left.Attack!.Value,100,1)==45,"attack factor has real contact payment semantics");
var two=Step(one.After,SourceCommandKeys.X,SourceCommandKeys.X);
Check(two.Status==SourceUnifiedRootStatus.Advanced&&two.After.Explods.Removals.Select(r=>r.InstanceId).SequenceEqual(new[]{1,3}),"both root removals retained");
Check(two.After.Explods.Instances.All(e=>e.SourceId==74&&e.TerminalHold&&e.Time==2)&&two.After.Explods.NextInstanceId==5,"hold not expired");
Check(two.After.Left.Attack==new SourceRootAttack(1.25f)&&two.After.Right.Attack==new SourceRootAttack(1.25f),"later phase overrides attack multiplier");
Check(numbers.BoundedDamage(999,two.After.Right.Attack!.Value,100,1)==113,"updated attack factor changes rounded contact payment");
Check(two.After.Explods.Instances.All(e=>e.RootVisual!.ScaleX==.75f&&e.RootVisual.ScaleY==.5f&&e.IgnoreHitPause),"authored scale overwrite retains absent ignorehitpause flag");
Check(two.After.Explods.Instances.Select(e=>e.InstanceId).SequenceEqual(new[]{firstLeftHold.InstanceId,firstRightHold.InstanceId}),"modify does not reallocate");
var fail=Step(two.After,SourceCommandKeys.None,SourceCommandKeys.Y);
Check(fail.Status==SourceUnifiedRootStatus.Refused&&fail.After==two.After,"right refusal rolls back first root and object allocator");
var three=Step(two.After);
Check(three.Status==SourceUnifiedRootStatus.Advanced&&three.After.Explods.NextInstanceId==7&&three.After.Explods.Removals.Count==0,"new world clears previous removal receipts");
Check(three.After.Left.Attack==new SourceRootAttack(.5f)&&three.After.Right.Attack==new SourceRootAttack(1.25f),"no write retains last root multiplier");
var bytes=SourceUnifiedRootPairCheckpoint.Capture(two.After);
var restored=SourceUnifiedRootPairCheckpoint.Restore(bytes);
Check(SourceUnifiedRootPairCheckpoint.Capture(restored).SequenceEqual(bytes),"raw fixed-point checkpoint roundtrip");
Check(SourceUnifiedRootPairCheckpoint.Capture(Step(restored).After).SequenceEqual(SourceUnifiedRootPairCheckpoint.Capture(three.After)),"two-root restore");
var clockLeft=Actor(0,one.After.Left.Action,one.After.Explods);var clockRight=Actor(1,one.After.Right.Action,one.After.Explods);
int clockTick=clockLeft.BoundaryTick;
var paused=SourceRootExplodClock.Advance(one.After.Explods,clockTick,clockLeft,clockRight,one.After.Left.Action,one.After.Right.Action,SourceObjectPause.Scripted);
Check(paused.Instances.SequenceEqual(one.After.Explods.Instances),"scripted pause freezes both owned timers");
var hitstopLeft=clockLeft with{Root=clockLeft.Root with{ContactFreeze=1}};
var frozen=SourceRootExplodClock.Advance(one.After.Explods,clockTick,hitstopLeft,clockRight,one.After.Left.Action,one.After.Right.Action,SourceObjectPause.Hitstop);
Check(frozen.Instances.Single(e=>e.Owner.Seat==0&&e.SourceId==73).Time==1&&frozen.Instances.Single(e=>e.Owner.Seat==0&&e.SourceId==74).Time==2&&frozen.Instances.All(e=>e.Owner.Seat==0||e.Time==2),"owner hitstop and ignorehitpause clock");

var next=three.After;int retiredFinite=0;
for(int i=0;i<15;i++){var s=Step(next);Check(s.Status==SourceUnifiedRootStatus.Advanced,"continuous held effect clock");next=s.After;retiredFinite+=next.Explods.Removals.Count(e=>e.Reason==SourceExplodExit.AnimationEnd);}
Check(retiredFinite>0,"finite AIR reaches native animation-end retirement");
Check(next.Explods.Instances.Where(e=>e.SourceId==74).All(e=>e.Time==18&&e.AnimationTick==2&&e.HeldProgress!.LastAdvanceFrame==next.Left.Action.Frame-1),"terminal hold survives finite AIR and logical clock");
Console.WriteLine("root AttackMulSet payment, ModifyExplod owned scale/zero, preserve clock/allocation, atomic refusal and checkpoint PASS");
