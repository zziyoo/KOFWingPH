using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
bool effects=args.Length>1&&args[1]=="effects";
bool redirects=effects||args.Length>1&&args[1]=="redirects";
bool rootfacts=redirects||args.Length>1&&args[1]=="rootfacts";
if(rootfacts)args[1]="damage";
string p=args[0];byte[] Files(string name)=>File.ReadAllBytes(Path.Combine(p,name));
var manifest=Files("source-unified-root.json");var cmd=Files("source-command-bank.json");var sel=Files("source-ordered-selection.json");var neg=Files("source-ordered-negative.json");var act=Files("source-action-bank.json");
var root=SourceUnifiedRootProgram.Parse(manifest,Hash(manifest),cmd,sel,neg,act);var b=root.Actions;
if(args.Length>1&&args[1]=="parse"){Console.WriteLine($"{b.Definition}: {b.States.Count} own positive states; admitted={b.BattleAdmitted}");return;}
var proof=new SourceActionSelection(b.Archive,b.CommandSource,0,Definition:b.Definition,DefinitionSource:b.DefinitionSource);
int initialPower=args.Length>3&&args[1]=="actualhelpers"?int.Parse(args[3],System.Globalization.CultureInfo.InvariantCulture):0;
Check(initialPower>=0&&initialPower<=b.Profile.PowerMax,"bounded controlled initial power");
SourceActionOrigin Origin(int face,float x)=>new(0,0,"S","I","N",true,face,x,0,0,0,initialPower,b.Profile.PowerMax,Enumerable.Range(0,60).ToDictionary(i=>i,_=>0),Enumerable.Range(0,40).ToDictionary(i=>i,_=>0f),0,0,SourceRandomState.Begin(1));
var initialFacts=new SourceActionFacts(0,default,Commands:[],Life:b.Profile.Life,LifeMax:b.Profile.Life,RoundState:2,PalNo:1,GameTime:0,AutoTurn:false,Alive:true,HitCounts:new(0,0,0),NativeActorId:17);
SourceActionCursor self,peer;
SourceActionStep entry;
try{entry=b.BeginSelected(proof,Origin(1,0),initialFacts);self=entry.After;peer=b.BeginSelected(proof,Origin(-1,70),initialFacts with{NativeActorId=64}).After;}
catch(SourceActionRefusedException e)when(args.Length>1&&args[1]=="actual"){Console.WriteLine($"own state 0 entry refused: {e.Message}");return;}
if(args.Length>1&&args[1] is "ids" or "damage")Check(entry.Effects.Any(e=>e.Kind=="afterimage"&&e.Values["time"].AsInt==1),"entry emits a real AfterImage reset request");
var cursor=root.Adopt(self,root.Commands.Begin(),17);
SourceLiveRouteActor Actor(int seat,SourceActionCursor c){uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);var rect=b.PlayerBox(c.Execution.StateType);var air=b.ReadAir(c.Animation,c.AirTime,c.AirElement);return SourceLiveRouteActor.FromHost(seat,b.Archive,new(new SourceActualNeutralFrame(c.Identity,c.State,c.PreviousState,c.Time,c.Animation,c.AirTime,c.Facing,Bits(c.X),Bits(c.VelocityX),c.Power,Enumerable.Range(0,60).Select(i=>c.Execution.Variables[$"var({i})"]).ToArray()),c.Frame){OwnedRound=new(Control:c.Control)},new(c.Execution.StateType,c.Execution.MoveType,rect.Right,rect.Left,c.Y,c.VelocityY,1,c.PowerMax,b.Profile.Life,1,true,true){Unbound=true,FlatGround=true,P2RootAuthority=true,CameraX=0,MoveReversed=0,RoundsExisted=0,RoundNo=1,TeamMode=SourceRouteTeamMode.Single,TeamSide=seat+1,Alive=true,GetHitDamage=0,GetHitTime=-1,GetHitVariables=new(0,0,0,0,false,.35f,0),ScreenLeft=-160,WinKo=false,MatchOver=false,Win=false,Lose=false,HitOver=true,EdgeBack=0,EdgeFront=0,LegacyEdgeBodyOffsets=true,GameWidth=320,GameHeight=240,RootDrawOffsetX=0,RootDrawOffsetY=0},new(b.OwnActions,air.Durations,c.AirTime,air.TotalTime),[],[],Enumerable.Range(0,60).ToArray(),c.Floats.ToDictionary(x=>x.Key,x=>Bits(x.Value)),nativeActorId:seat==0?17:64) with{Labels=root.Labels,StageBounds=new(-160,160),TargetHitIds=[],Explods=new SourceExplodsState(1,[],[]),ProjectileHistory=new(null,null,null)};}
var lhs=Actor(0,self);var rhs=Actor(1,peer);var rect=b.PlayerBox(peer.Execution.StateType);
var facts=initialFacts with{NativeActorId=17,Opponent=new(peer.X,peer.Y,peer.Facing,peer.State,peer.Execution.StateType,peer.Execution.MoveType,b.Profile.Life,rect.Right,-rect.Left),GameTime=self.Frame,SharedRandom=self.Random};
if(args.Length>1&&args[1]=="actual")
{
    if(entry.Effects.Any(e=>e.Kind=="afterimage"))Console.WriteLine("own state 0 emitted "+entry.Effects.Count(e=>e.Kind=="afterimage")+" AfterImage reset requests");
    int accepted=0,refused=0;
    foreach(var keys in new[]{SourceCommandKeys.None,SourceCommandKeys.X,SourceCommandKeys.Y,SourceCommandKeys.A,SourceCommandKeys.B,SourceCommandKeys.Right|SourceCommandKeys.X,SourceCommandKeys.Down|SourceCommandKeys.X})
    {
        var step=root.Step(cursor,new(keys,1),lhs,rhs,facts);
        if(step.Status==SourceUnifiedRootStatus.Advanced){accepted++;Console.WriteLine($"{keys}: {step.After.Action.State}, selection={step.Selection!.Status}");}
        else{refused++;Check(step.After==cursor,"actual refusal committed");Console.WriteLine($"{keys} refused: {step.RefusedPhase} line {step.RefusedLine}: {step.Reason}");}
        var restored=JsonSerializer.Deserialize<SourceUnifiedRootCursor>(JsonSerializer.Serialize(cursor))!;
        Check(JsonSerializer.Serialize(step)==JsonSerializer.Serialize(root.Step(restored,new(keys,1),lhs,rhs,facts)),"actual restore");
    }
    Console.WriteLine($"actual controlled roots: {accepted} advanced, {refused} refused; no native parity claimed");
    return;
}
if(args.Length>1&&args[1] is "actualpair" or "actualhelpers")
{
    int horizon=args.Length>2?int.Parse(args[2],System.Globalization.CultureInfo.InvariantCulture):24;
    Check(horizon is >=1 and <=600,"bounded controlled candidate horizon");
    var pair=new SourceUnifiedRootPairProgram(root,root);
    var first=new SourceUnifiedRootPairCursor(cursor,root.Adopt(peer,root.Commands.Begin(),64),new SourceExplodsState(1,[],[]),self.Random){Helpers=args[1]=="actualhelpers"?new SourceRootHelpersState(1,65,128,[]):null};
    foreach(var keys in new[]{SourceCommandKeys.None,SourceCommandKeys.X,SourceCommandKeys.Y,SourceCommandKeys.A,SourceCommandKeys.B,SourceCommandKeys.Right|SourceCommandKeys.X,SourceCommandKeys.Down|SourceCommandKeys.X})
    {
        var current=first;int count=0;var soundReceipts=new List<SourceRouteSoundPlay>();
        for(int i=0;i<horizon;i++)
        {
            var l=current.Left.Action;var r=current.Right.Action;
            var left=Actor(0,l) with{Explods=current.Explods};var right=Actor(1,r) with{Explods=current.Explods};
            SourceActionFacts Live(SourceActionCursor a,SourceActionCursor other,int id)
            {
                var box=b.PlayerBox(other.Execution.StateType);
                return initialFacts with{NativeActorId=id,GameTime=a.Frame,Opponent=new(other.X,other.Y,other.Facing,other.State,other.Execution.StateType,other.Execution.MoveType,b.Profile.Life,box.Right,-box.Left)};
            }
            var li=new SourceCommandSample(i==0?keys:SourceCommandKeys.None,l.Facing);
            var ri=new SourceCommandSample(SourceCommandKeys.None,r.Facing);
            var lf=Live(l,r,17);var rf=Live(r,l,64);
            var step=pair.Step(current,left,right,li,ri,lf,rf);
            var replay=pair.Step(SourceUnifiedRootPairCheckpoint.Restore(SourceUnifiedRootPairCheckpoint.Capture(current)),left,right,li,ri,lf,rf);
            Check(step.Status==replay.Status&&step.Reason==replay.Reason&&step.RefusedPhase==replay.RefusedPhase&&step.RefusedLine==replay.RefusedLine&&SourceUnifiedRootPairCheckpoint.Capture(step.After).SequenceEqual(SourceUnifiedRootPairCheckpoint.Capture(replay.After)),"actual pair checkpoint replay");
            if(step.Status!=SourceUnifiedRootStatus.Advanced)
            {
                Check(step.After==current,"actual pair refusal committed");
                Console.WriteLine($"{keys}: {count} frames, next refused seat {step.RefusedSeat} {step.RefusedPhase} line {step.RefusedLine}: {step.Reason}");break;
            }
            current=step.After;count++;
            if(args.Length>4&&args[4]=="sound")
            {
                IEnumerable<SourceRouteSoundPlay> Sounds(SourceUnifiedRootPairStep frame)=>
                    new[]{frame.Left!,frame.Right!}.SelectMany(x=>x.Negative!.SoundPlays.Concat(x.Selection!.SoundPlays));
                var native=Sounds(step).ToArray();
                Check(JsonSerializer.Serialize(native)==JsonSerializer.Serialize(Sounds(replay).ToArray()),"actual sound metadata replay");
                Check(native.All(x=>x.NativeActorId is 17 or 64&&x.Bank is "S" or "F"),"actual sound owner/bank");
                soundReceipts.AddRange(native);
            }
            if(args.Length>4&&args[4]=="transfer"&&keys==SourceCommandKeys.B&&count==1)
            {
                var receiverProposal=current.Left.Action.HitState.ReceiverState;
                Check(receiverProposal is {State:231,UseAttackerLibrary:true,KeepState:false,Facing:1}&&receiverProposal.ActionOwner==b.Identity&&
                    replay.After.Left.Action.HitState.ReceiverState==receiverProposal,"actual source receiver proposal and ownership");
            }
            if(args.Length>4&&args[4]=="member"&&count>=2)
            {
                var members=current.Helpers!.Instances.Where(h=>h.Birth.SourceId==9900).OrderBy(h=>h.Birth.Seat).ToArray();
                Check(members.Length==2,"actual two Member helpers");
                foreach(var member in members)
                {
                    int seat=member.Birth.Seat;
                    int value(int index)=>member.Cursor.Execution.Variables[$"var({index})"];
                    Check(member.Birth.ParentNativeId==null&&member.Birth.RootNativeId==(seat==0?17:64)&&member.Cursor.State==9900,"actual Member ownership and state");
                    Check(value(33)==1&&value(22)==1&&value(41)==(seat==0?4:0)&&value(43)==(seat==0?5:6)&&value(42)==0&&value(44)==0,"actual Member configuration and team side");
                    Check(value(10)==b.Profile.Life&&value(11)==b.Profile.Life,"Member reads live enemy and parent life");
                    Check(member.Cursor.X==member.Birth.X-180*member.Birth.Facing&&member.Cursor.Y==-10&&member.Cursor.Facing==(seat==0?-member.Birth.Facing:member.Birth.Facing),"actual Member movement and turn");
                    var owned=current.Explods.Instances.Where(e=>e.Owner.HelperId==member.Birth.InstanceId&&e.SourceId==30000).ToArray();
                    Check(owned.Length==2&&owned.Select(e=>e.Animation).Order().SequenceEqual(seat==0?new[]{30040,30050}:new[]{30000,30060}),"actual two distinct Member Explod animations");
                    if(count==2)
                    {
                        var owner=seat==0?current.Left.Action:current.Right.Action;
                        Check(owner.Floats[38]==1f&&owner.Floats[39]==1f,"Member ParentVarSet visible");
                    }
                }
            }
        }
        if(count==horizon)Console.WriteLine($"{keys}: {count} controlled dual-root frames, end {current.Left.Action.State}/{current.Right.Action.State}, Explods={current.Explods.Instances.Count}, Helpers={current.Helpers?.Instances.Count}, helper clocks={string.Join(",",(current.Helpers?.Instances??[]).Select(h=>$"{h.Birth.Seat}/{h.Birth.SourceId}/{h.Cursor.State}/{h.Commands?.Frame}"))}, helper effect scales={string.Join(",",current.Explods.Instances.Where(e=>e.Owner.HelperId!=null).Select(e=>$"{e.Owner.Seat}/{e.Owner.HelperId}/{e.SourceId}/{e.RootVisual?.ScaleX:R}"))}");
        if(args.Length>4&&args[4]=="sound")
        {
            if(count==horizon&&keys is SourceCommandKeys.X or SourceCommandKeys.Y or SourceCommandKeys.A or SourceCommandKeys.B)Check(soundReceipts.Count>0,"actual input reaches source sound requests");
            Console.WriteLine($"{keys}: ordered local sound requests={soundReceipts.Count}, metadata={string.Join(";",soundReceipts.Take(12).Select(x=>$"{x.Phase}/{x.NativeActorId}/{x.Bank}/{x.Group}/{x.Sample}/{x.Channel}"))}");
        }

    }
    Console.WriteLine("controlled roots only, no collisions or native parity claimed");
    return;
}
var idle=root.Step(cursor,new(SourceCommandKeys.None,1),lhs,rhs,facts);
Check(idle.Status==SourceUnifiedRootStatus.Advanced&&idle.After.Action.Execution.Variables["var(3)"]==3&&idle.After.Action.State==0&&idle.After.Action.Random!.Value.Draws==(args.Length>1&&args[1] is "labels" or "ids" or "damage"?3:2),"negative phases apply with no command");
var hit=root.Step(cursor,new(SourceCommandKeys.X,1),lhs,rhs,facts);
Check(hit.Status==SourceUnifiedRootStatus.Advanced&&hit.After.Action.State==73&&hit.After.Action.Execution.Variables["var(3)"]==12&&hit.After.Action.Random!.Value.Draws==(args.Length>1&&args[1]=="damage"?7:args.Length>1&&args[1] is "labels" or "ids"?5:4),"-3 then -2 then -1 then positive sees ordered shared writes");
if(args.Length>1&&args[1] is "floats" or "labels" or "ids" or "damage")
{
    var unknown=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Body=lhs.Body with{RoundsExisted=null}},rhs,facts);
    Check(unknown.Status==SourceUnifiedRootStatus.Refused&&unknown.After==cursor,"unknown rounds not assumed zero");
    var wrongMode=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Body=lhs.Body with{TeamMode=SourceRouteTeamMode.Turns}},rhs,facts);
    Check(wrongMode.Status==SourceUnifiedRootStatus.Advanced&&wrongMode.After.Action.Floats[4]==0f,"turns and single differ");
    Check(idle.After.Action.Floats[4]==1.75f,"negative float ordering");
    Check(hit.After.Action.Floats[4]==2.375f&&hit.Negative!.PhaseFloatWrites[-3][4]==1.25f&&
        hit.Negative.PhaseFloatWrites[-2][4]==1.75f&&hit.Selection!.FloatWrites[4]==2.25f,"all three phase float writes applied to positive");
}
if(args.Length>1&&args[1] is "labels" or "ids" or "damage")
{
    Check(root.Labels is not null,"explicit manifest labels");
    var diagnostic=idle.Negative!.Diagnostics.Single();
    Check(diagnostic.Kind=="displaytoclipboard"&&diagnostic.Phase==-2&&diagnostic.Parameters.Count==3&&
        diagnostic.Parameters[0].AsFloat==1.25f&&diagnostic.Parameters[1].AsFloat==0f&&
        diagnostic.Parameters[2].AsInt is >=0 and <=999,"diagnostic evaluated in source order");
    var unknownPeer=root.Step(cursor,new(SourceCommandKeys.None,1),lhs,rhs with{Labels=null},facts);
    Check(unknownPeer.Status==SourceUnifiedRootStatus.Refused&&unknownPeer.After==cursor,"unknown peer name is not guessed");
    try{root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Labels=null},rhs,facts);throw new Exception("missing own label binding accepted");}catch(ArgumentException){}
    try{root.Step(cursor,new(SourceCommandKeys.None,1),lhs,rhs with{Root=rhs.Root with{Owner=new string('a',64)}},facts);throw new Exception("wrong peer label owner accepted");}catch(ArgumentException){}
}
if(args.Length>1&&args[1] is "ids" or "damage")
{
    Check(idle.After.Assertions==SourceRootAssertions.None&&hit.After.Assertions==(SourceRootAssertions.NoAirGuard|SourceRootAssertions.NoJuggleCheck),"local flags survive the positive transaction");
    Check(!SourceRootAssertionRules.CanAirGuard(hit.After.Assertions,true)&&SourceRootAssertionRules.CanJuggle(hit.After.Assertions,false)&&!SourceRootAssertionRules.DebitJuggle(hit.After.Assertions,true),"flags drive both juggle decisions and air guard");
    var pNext=b.Step(peer,initialFacts with{NativeActorId=64,GameTime=peer.Frame}).After;
    var nextFacts=facts with{GameTime=hit.After.Action.Frame,SharedRandom=hit.After.Action.Random,Opponent=new(pNext.X,pNext.Y,pNext.Facing,pNext.State,pNext.Execution.StateType,pNext.Execution.MoveType,b.Profile.Life,rect.Right,-rect.Left)};
    var next=root.Step(hit.After,new(SourceCommandKeys.None,1),Actor(0,hit.After.Action),Actor(1,pNext),nextFacts);
    Check(next.Status==SourceUnifiedRootStatus.Advanced&&next.After.Assertions==SourceRootAssertions.None&&SourceRootAssertionRules.DebitJuggle(next.After.Assertions,true),"unasserted flags reset on next ordinary frame");
    var frozenActor=Actor(0,hit.After.Action);
    var frozen=root.Step(hit.After,new(SourceCommandKeys.None,1),frozenActor with{Root=frozenActor.Root with{ContactFreeze=1}},Actor(1,pNext),nextFacts with{HitPause=1});
    Check(frozen.Status==SourceUnifiedRootStatus.Refused&&frozen.After==hit.After,"legacy hitpause assertion lifetime is never guessed");
    var unknownTargets=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{TargetHitIds=null},rhs,facts);
    Check(unknownTargets.Status==SourceUnifiedRootStatus.Refused&&unknownTargets.After==cursor,"unknown target inventory is not empty");
    var repeatedHitIds=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{TargetHitIds=new[]{73,73}},rhs,facts);
    Check(repeatedHitIds.Status==SourceUnifiedRootStatus.Advanced&&repeatedHitIds.After.Action.Floats[4]==0f,"target count is not set cardinality");
    var missing=root.Step(cursor,new(SourceCommandKeys.None,1),lhs,rhs with{NativeActorId=null},facts);
    Check(missing.Status==SourceUnifiedRootStatus.Refused&&missing.After==cursor,"unknown enemy ID is not guessed");
    try{root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{NativeActorId=18},rhs,facts);throw new Exception("changed owner ID accepted");}catch(ArgumentException){}
    try{root.Step(cursor,new(SourceCommandKeys.None,1),lhs,rhs with{NativeActorId=17},facts);throw new Exception("duplicate actor ID accepted");}catch(ArgumentException){}
}
if(args.Length>1&&args[1]=="damage")
{
    Check(idle.After.Action.Execution.Variables["var(52)"]==0,"legacy invalid AIR element skips comparison rather than comparing against zero");
    var absentStage=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{StageBounds=null},rhs,facts);
    Check(absentStage.Status==SourceUnifiedRootStatus.Refused&&absentStage.After==cursor,"unknown stage boundary is not zero");
    try{root.Step(cursor,new(SourceCommandKeys.None,1),lhs,rhs with{StageBounds=new(-80,160)},facts);throw new Exception("mixed stage boundary accepted");}catch(ArgumentException){}
    var absentAir=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Air=null},rhs,facts);
    Check(absentAir.Status==SourceUnifiedRootStatus.Refused&&absentAir.After==cursor,"missing AIR inventory is not known undefined");
    var expected=new SourceRandomFrame(self.Random!.Value);
    expected.Next();expected.Next();expected.Next();
    int range=expected.NextRange(95,105);expected.Next();expected.Next();int last=expected.NextRange(0,7);
    Check(hit.After.Action.Execution.Variables["var(50)"]==range&&hit.After.Action.Execution.Variables["var(51)"]==last&&hit.After.Action.Random==expected.State,"shared range draws ordered across negative and positive");
    Check(idle.Negative!.SoundStops.Count==0&&hit.Negative!.SoundStops.Single() is {NativeActorId:17,Channel:28,Phase:-2},"local audio channel request keeps native owner");
    Check(idle.After.Defense==new SourceRootDefense(2f,true)&&hit.After.Defense==new SourceRootDefense(.8f,false),"legacy default reciprocal and last ordered explicit defense");
    var numbers=new SourceContactNumbers(100,0,0,0,0,0,0,0);
    Check(numbers.BoundedDamage(999,1,100,idle.After.Defense!.Value.FinalDefense(100,1,1,"H"))==50&&
        numbers.BoundedDamage(999,1,100,idle.After.Defense!.Value.FinalDefense(100,1,1,"I"))==100&&
        numbers.BoundedDamage(999,1,100,hit.After.Defense!.Value.FinalDefense(100,1,1,"I"))==125,"native delayed defense affects damage payment, not past hits");
}
if(rootfacts)
{
    var damaged=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Body=lhs.Body with{GetHitDamage=23}},rhs,facts);
    Check(damaged.Status==SourceUnifiedRootStatus.Advanced&&damaged.After.Action.Execution.Variables["var(53)"]==23,"current GetHitVar damage, not cumulative life damage");
    var unknownDamage=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Body=lhs.Body with{GetHitDamage=null}},rhs,facts);
    Check(unknownDamage.Status==SourceUnifiedRootStatus.Refused&&unknownDamage.After==cursor,"unobserved gethitvar damage is not zero");
    var unknownTeam=root.Step(cursor,new(SourceCommandKeys.None,1),lhs,rhs with{Body=rhs.Body with{TeamSide=null}},facts);
    Check(unknownTeam.Status==SourceUnifiedRootStatus.Refused&&unknownTeam.After==cursor,"unobserved team side not seat");
    var neutral=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Body=lhs.Body with{TeamSide=0,GetHitDamage=23}},rhs,facts);
    Check(neutral.Status==SourceUnifiedRootStatus.Advanced&&neutral.After.Action.Execution.Variables["var(53)"]==0,"neutral team side differs from seat");
    var ko=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Body=lhs.Body with{Alive=false,GetHitDamage=23}},rhs,facts with{Alive=false});
    Check(ko.Status==SourceUnifiedRootStatus.Advanced&&ko.After.Action.Execution.Variables["var(53)"]==0,"KO flag independent of life");
    try{root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Body=lhs.Body with{Alive=false}},rhs,facts);throw new Exception("contradictory alive flag accepted");}catch(ArgumentException){}
}
if(redirects)
{
    Check(idle.After.Action.Execution.Variables["var(54)"]==90,"native edge-body distance and zero peer Explods");
    var narrower=root.Step(cursor,new(SourceCommandKeys.None,1),lhs,rhs with{Body=rhs.Body with{EdgeBack=11.75f}},facts);
    Check(narrower.Status==SourceUnifiedRootStatus.Advanced&&narrower.After.Action.Execution.Variables["var(54)"]==78,"uses native widthEdge not player collision box; subtract before truncation");
    var absent=root.Step(cursor,new(SourceCommandKeys.None,1),lhs,rhs with{Body=rhs.Body with{EdgeBack=null}},facts);
    Check(absent.Status==SourceUnifiedRootStatus.Refused&&absent.After==cursor,"unobserved Width edge is not zero");
    var absentExplods=root.Step(cursor,new(SourceCommandKeys.None,1),lhs,rhs with{Explods=null},facts);
    Check(absentExplods.Status==SourceUnifiedRootStatus.Refused&&absentExplods.After==cursor,"unobserved enemy Explod inventory not zero");
    var koWin=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Body=lhs.Body with{WinKo=true}},rhs,facts);
    Check(koWin.Status==SourceUnifiedRootStatus.Advanced&&koWin.After.Action.Execution.Variables["var(54)"]==0,"KO win is host result");
    var missingWin=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Body=lhs.Body with{WinKo=null}},rhs,facts);
    Check(missingWin.Status==SourceUnifiedRootStatus.Refused&&missingWin.After==cursor,"unknown KO win refuses");
}
if(effects)
{
    Check(idle.ExplodsAfterControllers is {} created&&created.Instances.Count==1&&created.NextInstanceId==2,"real screen creation");
    var screen=idle.ExplodsAfterControllers!.Instances.Single();
    Check(screen.SourceId==73&&screen.RootVisual is {ScreenLeft:true,X:10,Y:220,OwnPalette:true,OnTop:true,NativeActorId:17}&&screen.Owner==new SourceExplodOwner(0,0)&&screen.Time==0,"exact screen and source owner, before global clock");
    Check(idle.After.Action.Execution.Variables["var(55)"]==1,"later negative phase sees staged create");
    Check(hit.After.Action.Execution.Variables["var(56)"]==1,"positive shares staged inventory");
    var foreign=screen with{Owner=new SourceExplodOwner(1,1),RootVisual=screen.RootVisual! with{NativeActorId=64}};
    var shared=new SourceExplodsState(2,new[]{foreign},[]);
    var isolation=root.Step(cursor,new(SourceCommandKeys.X,1),lhs with{Explods=shared},rhs with{Explods=shared},facts);
    Check(isolation.Status==SourceUnifiedRootStatus.Advanced&&isolation.ExplodsAfterControllers!.Instances.Any(e=>e==foreign)&&
        isolation.ExplodsAfterControllers.Removals.Single().InstanceId==2&&isolation.ExplodsAfterControllers.Instances.Count==2,"opponent same ID preserved");
    try{root.Step(cursor,new(SourceCommandKeys.None,1),lhs,rhs,facts with{Subjects=new(ExplodIds:new[]{73})});throw new Exception("contradictory positive inventory accepted");}catch(ArgumentException){}
    var world=hit.ExplodsAfterControllers!.Instances.Single();
    Check(world.SourceId==74&&world.InstanceId==2&&world.RootVisual is {ScreenLeft:false,X:0,Y:-9999}&&world.Y.ToDouble()==9999&&world.RemoveTime==-1,"p1 world effect and monotonic ID");
    Check(hit.ExplodsAfterControllers.Removals.Single() is {InstanceId:1,Reason:SourceExplodExit.Explicit}&&lhs.Explods!.Instances.Count==0,"same-frame remove only staged instance, initial state unchanged");
    var missing=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Explods=null},rhs,facts);
    Check(missing.Status==SourceUnifiedRootStatus.Refused&&missing.ExplodsAfterControllers==null,"unknown object inventory refuses");
    var noDimensions=root.Step(cursor,new(SourceCommandKeys.None,1),lhs with{Body=lhs.Body with{GameHeight=null}},rhs,facts);
    Check(noDimensions.Status==SourceUnifiedRootStatus.Refused&&noDimensions.After==cursor,"missing screen dimensions not guessed");
}
var bad=root.Step(cursor,new(SourceCommandKeys.Y,1),lhs,rhs,facts);
Check(bad.Status==SourceUnifiedRootStatus.Refused&&bad.After==cursor&&bad.Negative is null&&bad.ExplodsAfterControllers is null,"positive barrier rolls back negative writes, command clock and RNG");
var restore=JsonSerializer.Deserialize<SourceUnifiedRootCursor>(JsonSerializer.Serialize(cursor))!;
Check(JsonSerializer.Serialize(root.Step(restore,new(SourceCommandKeys.X,1),lhs,rhs,facts))==JsonSerializer.Serialize(hit),"unified cursor restore");
try{root.Step(cursor,new(SourceCommandKeys.X,1),lhs with{Root=lhs.Root with{State=74}},rhs,facts);throw new Exception("contradictory root accepted");}catch(ArgumentException){}
try{var wrong=(byte[])neg.Clone();wrong[^1]^=1;SourceUnifiedRootProgram.Parse(manifest,Hash(manifest),cmd,sel,wrong,act);throw new Exception("wrong product accepted");}catch(ArgumentException){}
Console.WriteLine("unified root order, manifest, physical selection, rollback and restore PASS");
