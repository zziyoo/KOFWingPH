using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;
using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

public partial class R19CRootPaletteProbe:Node {
    private sealed record Pack(SourceObjectPlanDocument Doc,FighterVisual Actual,ShaderMaterial Material,Sprite2D Sprite);
    public override void _Ready(){
        try{Run();GetTree().Quit();}catch(Exception e){GD.PushError("R19C_ROOT_PALETTE_FAIL "+e);GetTree().Quit(1);}
    }
    private static object E(string kind,string value,params object[] args)=>new{kind,value,args};
    private static object Tint(int t,int[] add,int[] mul)=>new{order=100,condition=E("binary","=",E("symbol","gametime"),E("number","0")),
        time=t,add,mul,ignoreHitPause=false};
    private static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    private Pack Load(string dir,int seat,bool authored){
        string Read(string name)=>System.IO.File.ReadAllText(System.IO.Path.Combine(dir,name));
        var f=FighterDataLoader.Load(Read("fighter.json"));
        var source=JsonNode.Parse(Read("source-object-plan.json"))!;
        if(authored){
            Check(source["rootPaletteControllers"]?.AsArray().Count==2,"actual source PalFX lowering missing");
        }else{
            // Retain the independent direct runtime-wire presentation fixture.
            source["rootPaletteControllers"]=JsonSerializer.SerializeToNode(new[]{
                seat==0?Tint(2,[20,-30,40],[128,256,64]):Tint(1,[-10,15,25],[256,128,128])
            });
        }
        using var binding=JsonDocument.Parse(Read("visual/binding.json"));
        string visual=binding.RootElement.GetProperty("visualId").GetString()!;
        var root=new Node2D();AddChild(root);var body=new ColorRect();root.AddChild(body);
        var form=new FighterVisual(root,body,AnimationSet.CreateFallback(f.FighterId),visual);
        Check(form.SpriteSource is not null,"missing authored root visual");
        var sprite=root.GetChildren().OfType<Sprite2D>().Single();
        var material=sprite.Material as ShaderMaterial;
        return new(new(f,source.ToJsonString(),dir),form,material??throw new Exception("missing actual sprite material"),sprite);
    }
    private void Run(){
        var args=OS.GetCmdlineUserArgs();
        bool independent=args.Length==3&&args[2]=="independent-helper";
        bool animationEnd=args.Length==3&&args[2]=="native-opening-anim-exit";
        bool standingTurn=args.Length==3&&args[2]=="native-standing-turn";
        bool branchReturns=standingTurn||args.Length==3&&args[2]=="native-opening-branch-return";
        bool orderedBranches=branchReturns||args.Length==3&&(args[2]=="native-opening-branches"||args[2]=="native-opening-branch-identity");
        bool openingRandom=orderedBranches||args.Length==3&&args[2]=="native-opening-random";
        bool successor=openingRandom||args.Length==3&&args[2]=="native-opening-successor";
        bool openingHost=animationEnd||successor||args.Length==3&&(args[2]=="native-opening"||args[2]=="native-opening-state"||args[2]=="native-opening-exit");
        bool native=args.Length==3&&(args[2]=="native-entry"||openingHost);
        bool authored=args.Length==3&&(args[2]=="authored"||independent||native);
        Check(args.Length==2||authored,"two original packages required");
        var packs=new[]{Load(args[0],0,authored),Load(args[1],1,authored)};
        var roster=new FightRoster(packs[0].Doc.Fighter,packs[1].Doc.Fighter);
        var plan=SourceObjectPlanLoader.Load(packs[0].Doc,packs[1].Doc)!.ForRoster(roster);
        if(standingTurn){RunStandingTurn(plan,roster,packs);return;}
        if(native){RunNative(plan,roster,packs,openingHost,animationEnd,successor,openingRandom,orderedBranches,branchReturns);return;}
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:authored?new SourceMatchContext(1,0,0,2,5){SourceGameTimeBase=0}:null);
        var state=BattleState.CreateDefault();
        if(independent){RunIndependent(plan,sim,state,packs);return;}
        var companionRoot=new Node2D();AddChild(companionRoot);
        var companion=packs[0].Actual.SpriteSource!.CreateCompanion(companionRoot);
        var otherMaterial=(ShaderMaterial)companionRoot.GetChildren().OfType<Sprite2D>().Single().Material!;
        int active=0,cleared=0,unchanged=0,restores=0;
        for(int i=0;i<4;i++){
            state=sim.Step(state,FrameInput.Empty(state.Frame)).State;
            state=BattleCheckpoint.Read(BattleCheckpoint.Write(state));restores++;
            for(int seat=0;seat<2;seat++){
                var pack=packs[seat];var f=state.Fighter(seat);pack.Actual.Apply(f,state.Frame);
                Check(pack.Actual.SpriteSource!.VisibleWorldRect.HasValue,"not actual imported sprite");
                var fx=f.SourceLocalPaletteFx;
                Check(pack.Material.GetShaderParameter("source_palfx").AsBool()==(fx is not null),"runtime sample / actual palette shader mismatch");
                if(fx is not null){
                    var add=new Vector3(fx.Add.R/255f,fx.Add.G/255f,fx.Add.B/255f);
                    var mul=new Vector3(fx.Mul.R/256f,fx.Mul.G/256f,fx.Mul.B/256f);
                    Check(pack.Material.GetShaderParameter("source_palette_add").AsVector3().IsEqualApprox(add),"actual add uniform mismatch");
                    Check(pack.Material.GetShaderParameter("source_palette_mul").AsVector3().IsEqualApprox(mul),"actual multiply uniform mismatch");
                    active++;
                    pack.Actual.Apply(f,state.Frame);pack.Actual.Apply(f,state.Frame);
                    Check(pack.Material.GetShaderParameter("source_palette_add").AsVector3().IsEqualApprox(add),"repeated draw changed bound sample");
                    unchanged++;
                }else cleared++;
                Check(!otherMaterial.GetShaderParameter("source_palfx").AsBool(),"own root tint leaked to companion material");
            }
        }
        companion.Dispose();
        int expected=authored?4:3;
        Check(active==expected && cleared==8-expected && unchanged==expected && restores==4,"incomplete actual presentation matrix");
        GD.Print($"R19C_ROOT_PALETTE_PASS active={active} cleared={cleared} repeated={unchanged} restored={restores} companionIndependent=true screenPixelsVerified=false");
    }
    private void RunStandingTurn(SourceObjectPlan plan,FightRoster roster,Pack[] packs){
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:1);
        match.StartMatch();match.BeginNativeSourceOpening(8,2);
        var initial=match.CurrentBattleState!;
        var roots=initial.Fighters.Select((p,seat)=>p with {Facing=seat==0?Facing.Left:Facing.Right}).ToArray();
        var state=new BattleState(initial.Frame,roots,initial.StateVersion,initial.Round,initial.Projectiles,initial.NextProjectileId,
            initial.RoundTimerRemainingFrames,initial.PendingThrow,initial.ScriptedPause,initial.ThrowLock,initial.SuperPause,initial.RoundOutro,initial.SourceObjects){
                SourceOpening=initial.SourceOpening,SourceGameTimeBase=initial.SourceGameTimeBase,SourceRandom=initial.SourceRandom,
                TargetAcquisitions=initial.TargetAcquisitions,SourceTargets=initial.SourceTargets,SourceTargetedBy=initial.SourceTargetedBy,
                SourceTargetRoundSerial=initial.SourceTargetRoundSerial,SourceTargetSelection=initial.SourceTargetSelection};
        var sim=new BattleSimulation(roster,sourceObjects:plan,sourceMatch:match.CurrentSourceRound,sourceRandomSeed:997);
        int projected=0,restores=0;
        for(int frame=0;frame<11;frame++){
            var prior=BattleCheckpoint.Read(BattleCheckpoint.Write(state));state=sim.Step(state,FrameInput.Empty(frame)).State;
            Check(BattleCheckpoint.Write(state).SequenceEqual(BattleCheckpoint.Write(sim.Step(prior,FrameInput.Empty(frame)).State)),"standing Turn replay diverged");restores++;
            for(int seat=0;seat<2;seat++){
                var f=state.Fighter(seat);var pack=packs[seat];
                var expected=seat==0?(frame==0?Facing.Left:Facing.Right):(frame<6?Facing.Right:Facing.Left);
                Check(f.Facing==expected,"actual source turn occurred on the wrong logical frame");
                pack.Actual.Apply(f,state.Frame);Check(pack.Actual.SpriteSource!.VisibleWorldRect.HasValue&&pack.Sprite.Visible&&pack.Sprite.Texture is not null,
                    "actual linked standing/branch AIR sprite missing");
                float x=pack.Sprite.Transform.X.X;Check(x!=0,"degenerate authored sprite transform");
                var mirror=f with {Facing=f.Facing==Facing.Left?Facing.Right:Facing.Left};
                pack.Actual.Apply(mirror,state.Frame);Check(Mathf.IsEqualApprox(pack.Sprite.Transform.X.X,-x),"actual sprite transform did not mirror with source facing");
                pack.Actual.Apply(f,state.Frame);Check(Mathf.IsEqualApprox(pack.Sprite.Transform.X.X,x),"restored actual pose lost source-facing transform");
                projected++;
            }
        }
        Check(projected==22&&restores==11,"incomplete native standing-turn projection matrix");
        GD.Print($"R19C_ROOT_PALETTE_PASS nativeStandingTurn=true branchReturnFrames=0,6 turnFrames=1,6 projected={projected} restored={restores} screenPixelsVerified=false");
    }
    private void RunIndependent(SourceObjectPlan plan,BattleSimulation sim,BattleState state,Pack[] packs){
        var layer=new SourceObjectVisualLayer();AddChild(layer);
        int[] max=[0,0];int[] colored=[0,0];int posesChecked=0,restores=0;
        for(int i=0;i<60;i++){
            var input=i==0?new FrameInput(state.Frame,InputBits.LightPunch,InputBits.HeavyPunch):FrameInput.Empty(state.Frame);
            state=sim.Step(state,input).State;
            state=BattleCheckpoint.Read(BattleCheckpoint.Write(state));restores++;
            for(int seat=0;seat<2;seat++){
                var f=state.Fighter(seat);packs[seat].Actual.Apply(f,state.Frame);
                Check(packs[seat].Material.GetShaderParameter("source_palfx").AsBool()==(f.SourceLocalPaletteFx is not null),
                    "root color differs from its real committed sample");
            }
            layer.Apply(plan,state,packs[0].Actual,packs[1].Actual,Vector2.Zero,false);
            var poses=plan.VisualPoses(state);
            foreach(var p in poses){
                var root=layer.GetNode<Node2D>("SourceObject"+p.InstanceId);
                var sprite=root.GetChildren().OfType<Sprite2D>().Single();
                Check(root.Visible&&sprite.Visible&&sprite.Texture is not null,"missing actual visible authored Helper");
                var material=(ShaderMaterial)sprite.Material!;
                Check(!material.GetShaderParameter("source_palfx").AsBool(),"independently born visible Helper inherited its root tint");
                if(state.Fighter(p.OwnerSeat).SourceLocalPaletteFx is not null)colored[p.OwnerSeat]++;
                posesChecked++;
            }
            for(int seat=0;seat<2;seat++)max[seat]=Math.Max(max[seat],poses.Count(p=>p.OwnerSeat==seat));
        }
        Check(max.SequenceEqual(new[]{2,1})&&colored.All(n=>n>0)&&posesChecked>0&&restores==60,
            "incomplete actual independent Helper birth and palette matrix");
        Check(plan.VisualPoses(state).Count==0&&state.Fighters.All(f=>f.SourceLocalPaletteFx is null),"retired Helper or expired root tint retained");
        Check(layer.GetChildren().OfType<Node2D>().All(root=>!root.Visible),"retired visible source Helper leaked");
        layer.Clear();
        GD.Print($"R19C_ROOT_PALETTE_PASS independentHelpers={posesChecked} simultaneous=2,1 coloredPoseSamples={colored[0]},{colored[1]} restored={restores} retired=true screenPixelsVerified=false");
    }
    private void RunNative(SourceObjectPlan plan,FightRoster roster,Pack[] packs,bool openingHost,bool animationEnd,bool successor,bool openingRandom,bool orderedBranches,bool branchReturns){
        var layer=new SourceObjectVisualLayer();AddChild(layer);
        var match=new MatchSession(new(roundTimeSeconds:1),(_,_)=>roster,sourceObjectsForRoster:_=>plan,sourceRandomSeed:openingRandom?1:null);
        match.StartMatch();
        int colorSamples=0,effectSamples=0,coloredEffects=0,restores=0;
        int preIntro=animationEnd||successor?8:3;int openingTicks=openingHost?preIntro+2:0;
        int[] openingStates=packs.Select(p=>JsonNode.Parse(p.Doc.Json)!["nativeRoundEntry"]!["target"]!.GetValue<int>()).ToArray();
        int?[] openingExits=packs.Select(p=>JsonNode.Parse(p.Doc.Json)!["nativeRoundEntry"]!["openingExitTick"]?.GetValue<int>()).ToArray();
        int[] exitTargets=packs.Select(p=>JsonNode.Parse(p.Doc.Json)!["nativeRoundEntry"]!["openingSuccessor"]?["state"]?.GetValue<int>()??0).ToArray();
        if(orderedBranches){
            // The original fixed shared seed gives seat 0 low and seat 1
            // high; both high conditions overlap and first source site wins.
            exitTargets=[1751,1747];
        }
        int?[] observedAnimationExits=new int?[2];int?[] observedBranches=new int?[2];int?[] observedBranchReturns=new int?[2];
        int? ExpectedExit(int seat)=>orderedBranches?(seat==0?0:1):successor?(seat==0?2:6):animationEnd?(seat==0?6:8):openingExits[seat];



        if(openingHost)match.BeginNativeSourceOpening(preIntro,2);
        void Draw(){
            var state=BattleCheckpoint.Read(BattleCheckpoint.Write(match.CurrentBattleState!));restores++;
            for(int i=0;i<2;i++){
                var pack=packs[i];var f=state.Fighter(i);pack.Actual.Apply(f,state.Frame);
                if(openingHost && state.Frame<=openingTicks+1)
                    Check(pack.Actual.SpriteSource!.VisibleWorldRect.HasValue,"missing actual opening or first-live AIR sprite");

                var fx=f.SourceLocalPaletteFx;
                Check(pack.Material.GetShaderParameter("source_palfx").AsBool()==(fx is not null),"native root color projection mismatch");
                if(fx is not null){
                    Check(pack.Actual.SpriteSource!.VisibleWorldRect.HasValue,"missing actual native root sprite");
                    var add=new Vector3(fx.Add.R/255f,fx.Add.G/255f,fx.Add.B/255f);
                    var mul=new Vector3(fx.Mul.R/256f,fx.Mul.G/256f,fx.Mul.B/256f);
                    Check(pack.Material.GetShaderParameter("source_palette_add").AsVector3().IsEqualApprox(add)&&
                          pack.Material.GetShaderParameter("source_palette_mul").AsVector3().IsEqualApprox(mul),"native root color values differ");
                    colorSamples++;
                }
            }
            layer.Apply(plan,state,packs[0].Actual,packs[1].Actual,Vector2.Zero,false);
            foreach(var e in state.SourceObjects?.Explods?.Instances??[]){
                Check(e.ScreenLeftTop is not null&&e.SourceState==5900,"unexpected native effect owner");
                var canvas=layer.GetNode<CanvasLayer>("SourceScreenForeground");
                var root=canvas.GetNode<Node2D>("SourceExplod"+e.InstanceId);
                var sprite=root.GetChildren().OfType<Sprite2D>().Single();
                Check(root.Visible&&sprite.Visible&&sprite.Texture is not null,"missing actual independently authored opening sprite");
                Check(!((ShaderMaterial)sprite.Material!).GetShaderParameter("source_palfx").AsBool(),"native ownpal=1 opening effect inherited root tint");
                effectSamples++;
                if(state.Fighter(e.Owner.Seat).SourceLocalPaletteFx is not null)coloredEffects++;
            }
        }
        for(int i=0;i<60+openingTicks;i++){
            // Commit actual ready-state input ticks, not buffered synthetic intro samples.
            match.RoundInputBuffer.Sample(InputBits.None,InputBits.None);
            Check(match.Advance(FixedStepScheduler.FixedStepSeconds)==1,"actual native scheduler failed to commit one tick");
            var state=match.CurrentBattleState!;
            if(openingRandom){
                Check(state.SourceRandom?.Draws==4&&state.SourceRandom.Value.Seed==984943658,
                    "actual opening random cursor drew again or diverged");
                Check(state.SourceObjects!.RootVariables![0]["var(17)"]==0&&state.SourceObjects.RootVariables[1]["var(17)"]==2,
                    "actual opening own root bank lost a draw");
                if(i==0&&branchReturns)Check(state.SourceObjects!.RootVariables![0]["var(31)"]==0,"first-team-round 5900 must clear the earlier -2 mode write before State 0");
                if(i==0)Check(state.Fighter(0).SourceNeutral!.Animation==(orderedBranches?9901:9902)&&state.Fighter(1).SourceNeutral!.Animation==9900,
                    "actual opening sprite AIR did not read the immediately preceding own draw");
            }
            if(openingHost && i<openingTicks){
                Check(state.RoundTimerRemainingFrames==60&&state.SourceOpening?.NativeRootExecution==true&&
                    Enumerable.Range(0,2).All(seat=>{
                        bool transferred=ExpectedExit(seat) is int exit&&exit<=i;
                        int entry=transferred?ExpectedExit(seat)!.Value:0;
                        if(!orderedBranches&&(animationEnd||successor&&seat==1)&&transferred){
                            var receipt=state.Fighter(seat).SourceNeutral?.NativeOpeningExitReceipt;
                            Check(receipt?.AtFrame==entry&&receipt.ControlTick==4&&receipt.Animation==9902,
                                "actual animation-end source receipt or post-ChangeAnim timing differs");
                            observedAnimationExits[seat]=receipt!.AtFrame;
                        }
                        if(orderedBranches&&transferred){
                            var receipt=state.Fighter(seat).SourceNeutral?.NativeOpeningBranchReceipt;
                            Check(receipt?.AtFrame==entry&&receipt.Index==(seat==0?1:0)&&receipt.TargetState==exitTargets[seat]&&
                                receipt.Bank["var(17)"]==(seat==0?0:2),"actual ordered opening choice and own observed bank disagree");
                            observedBranches[seat]=receipt!.Index;
                            if(branchReturns){
                                int due=seat==0?0:6;
                                if(i>=due){
                                    Check(receipt.Return?.AtFrame==due,"actual branch destination did not return at its own clock");
                                    if(seat==1){
                                        Check(receipt.Return!.Animation==9901&&receipt.Return.ControlTick==4,
                                            "actual branch destination animation-end receipt differs");
                                        if(i==due)Check(state.Fighter(seat).SourceNeutral!.Animation==9901&&
                                            state.Fighter(seat).SourceNeutral!.AnimationTick==2,"source standing did not inherit and draw the exact returned AIR");
                                    }else Check(receipt.Return!.Animation is null&&receipt.Return.ControlTick is null,
                                        "time-based actual return fabricated an animation-end receipt");
                                    observedBranchReturns[seat]=due;
                                }else Check(receipt.Return is null,"actual branch returned before its source predicate");
                            }
                        }
                        if(successor&&i==entry&&transferred){
                            var cursor=state.Fighter(seat).SourceNeutral!;
                            Check(cursor.Animation==(seat==0?(orderedBranches?9901:9902):9900)&&cursor.AnimationTick==0,
                                "source successor lost the actual inherited or explicit target first draw");
                        }
                        int expected=transferred?exitTargets[seat]:openingStates[seat];
                        if(branchReturns&&observedBranchReturns[seat] is int returned){entry=returned;expected=0;}
                        return state.Fighter(seat).SourceNeutral?.State==expected&&
                            state.Fighter(seat).SourceNeutral!.EntryFrame==entry&&state.Fighter(seat).SourceNeutral!.Ticks==i+1-entry&&
                            state.Fighter(seat).MoveId is null;
                    }),
                    "actual native opening cursor or clock differs");
            }else if(openingHost&&i==openingTicks){
                for(int seat=0;seat<2;seat++){
                    var cursor=state.Fighter(seat).SourceNeutral!;
                    int entry=branchReturns?observedBranchReturns[seat]!.Value:ExpectedExit(seat) is int at&&at<openingTicks&&exitTargets[seat]==0?at:openingStates[seat]==0?0:openingTicks;
                    Check(cursor.State==0&&cursor.EntryFrame==entry,
                        "FIGHT did not enter the actual distinct source State 0 or restarted an existing one");
                }
            }
            Draw();
        }
        Check(match.State.Phase==MatchPhase.BetweenRounds,"native host did not finish the first original round");
        match.StartNextRound();Check(match.CurrentSourceRound.SourceGameTimeBase==60+openingTicks,"native round clock was restarted");
        if(openingHost)match.BeginNativeSourceOpening(preIntro,2);
        match.StepExact(1);Draw();
        if(openingRandom){
            var carried=match.CurrentBattleState!;
            Check(carried.SourceRandom?.Draws==8&&carried.SourceRandom.Value.Seed==1457850878&&
                carried.SourceObjects!.RootVariables![0]["var(17)"]==1&&carried.SourceObjects.RootVariables[1]["var(17)"]==0&&
                carried.Fighters.All(f=>f.SourceNeutral!.Animation==9902),"actual second-round source random stream did not carry and run new entry draws");
        }
        Check(colorSamples==4&&effectSamples==3&&coloredEffects==2&&restores==61+openingTicks,"incomplete native root color and independent screen effect matrix");
        Check(match.CurrentBattleState!.Fighters.All(f=>f.SourceLocalPaletteFx is null),"GameTime palette repeated at second native round");
        layer.Clear();
        string returnEvidence=branchReturns?$" observedBranchReturns={string.Join(",",observedBranchReturns.Select(v=>v?.ToString()??"-"))}":"";
        GD.Print($"R19C_ROOT_PALETTE_PASS nativeRootColors={colorSamples} independentOpeningEffects={effectSamples} coloredOwnerEffects={coloredEffects} restored={restores} secondRoundGameTime={60+openingTicks} openingTicks={openingTicks} authoredOpeningStates={openingStates[0]},{openingStates[1]} authoredExitTicks={string.Join(",",openingExits.Select(t=>t?.ToString()??"-"))} observedAnimEndTicks={string.Join(",",observedAnimationExits.Select(t=>t?.ToString()??"-"))} authoredOpeningSuccessors={exitTargets[0]},{exitTargets[1]} openingRandomDraws={match.CurrentBattleState!.SourceRandom?.Draws??0}{returnEvidence} observedBranches={string.Join(",",observedBranches.Select(t=>t?.ToString()??"-"))} screenPixelsVerified=false");
    }
}
