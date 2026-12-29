using System.Text.Json;
using Godot;
using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

public partial class F59ScreenEffectProbe: Node {
    private sealed record Pack(SourceObjectPlanDocument Doc,MugenSpriteVisual Image,JsonElement Manifest);
    public override void _Ready(){
        try{Run();GetTree().Quit();}catch(Exception e){GD.PushError("F59_SCREEN_EFFECT_FAIL "+e);GetTree().Quit(1);}
    }
    private void Run(){
        var paths=OS.GetCmdlineUserArgs();if(paths.Length!=2)throw new Exception("Two distinct original packages required");
        Pack Load(string dir){
            string Read(string name)=>System.IO.File.ReadAllText(System.IO.Path.Combine(dir,name));
            var fighter=FighterDataLoader.LoadDocument(Read("fighter.json"),dir).Definition;
            using var manifest=JsonDocument.Parse(Read("visual/manifest.json"));
            var dummy=new Node2D();AddChild(dummy);
            var image=MugenSpriteVisual.TryLoad(dummy,"visual",true,dir+"/",p=>{
                using var bmp=Image.LoadFromFile(p);if(bmp==null||bmp.IsEmpty())throw new Exception(p);return ImageTexture.CreateFromImage(bmp);
            })??throw new Exception(dir);
            return new(new(fighter,Read("source-object-plan.json"),dir),image,manifest.RootElement.Clone());
        }
        var packages=paths.Select(Load).ToArray();int cases=0,geom=0,ordered=0,world=0,cleared=0,sameTick=0,restores=0,finite=0,held=0;
        int switches=0;
        (SourceObjectPlan Plan,BattleState State,Pack A,Pack B)? prior=null;
        void Check(bool ok,string why){if(!ok)throw new Exception(why);}
        foreach(var size in new[]{new Vector2I(1280,720),new Vector2I(640,480),new Vector2I(900,1200)})foreach(int swap in new[]{0,1}){
            var view=new SubViewport {Size=size};AddChild(view);
            var worldRoot=new Node2D();view.AddChild(worldRoot);
            var layer=new SourceObjectVisualLayer();worldRoot.AddChild(layer);
            var cam=new Camera2D {Position=new Vector2(190,40),Zoom=new Vector2(2.5f,2.5f),Enabled=true};worldRoot.AddChild(cam);cam.MakeCurrent();cam.ForceUpdateScroll();
            var gameOverlay=new CanvasLayer {Layer=10};view.AddChild(gameOverlay);var label=new Label{Text="application UI"};gameOverlay.AddChild(label);
            var a=packages[swap];var b=packages[1-swap];var roster=new FightRoster(a.Doc.Fighter,b.Doc.Fighter);
            var selected=SourceObjectPlanLoader.Load(a.Doc,b.Doc)!;var plan=selected.ForRoster(roster);
            var match=new MatchSession(new MatchRules(roundTimeSeconds:30),(_,_)=>roster,
                _=>new BattleState(0,[FighterState.Create(0,1000,-186,Facing.Right),FighterState.Create(1,1000,154,Facing.Left)],BattleState.CurrentStateVersion),
                sourceObjectsForRoster:selected.ForRoster);
            match.SelectFighters(a.Doc.Fighter.FighterId,b.Doc.Fighter.FighterId);match.StartMatch();var round=match.CurrentRound!;
            round.Scheduler.Pause();match.PrimeSourceOpeningInputs(Enumerable.Range(0,5).Select(FrameInput.Empty).ToArray(),Enumerable.Range(5,3).Select(FrameInput.Empty).ToArray());round.Scheduler.Resume();
            for(int i=8;i<65;i++){
                var inputs=new InputBits[2];if(i==14)inputs[0]=inputs[1]=InputBits.LightPunch;if(i==32)inputs[swap]=InputBits.HeavyPunch;if(i==48)inputs[1-swap]=InputBits.HeavyPunch;
                var input=new FrameInput(match.CurrentBattleState!.Frame,inputs[0],inputs[1]);match.StepExact(1,_=>input);var s=match.CurrentBattleState!;
                if(i==23){layer.Clear();s=BattleCheckpoint.Read(BattleCheckpoint.Write(s));restores++;}
                if(i==39){cam.Position=new(-250,71);cam.Zoom=new(1.25f,1.25f);cam.ForceUpdateScroll();worldRoot.Position=new(82,-5);}
                layer.ApplySprites(plan,s,a.Image,b.Image,new Vector2(313+i,229-i),false);
                if(i==21&&swap==0)prior=(plan,BattleCheckpoint.Read(BattleCheckpoint.Write(s)),a,b);
                if(i==21&&swap==1&&prior is {} before){
                    void ValidateOwners(SourceObjectPlan sourcePlan,BattleState snapshot,Pack pa,Pack pb){
                        layer.ApplySprites(sourcePlan,snapshot,pa.Image,pb.Image,Vector2.Zero,false);
                        foreach(var e in snapshot.SourceObjects!.Explods!.Instances){
                            string name="SourceExplod"+e.InstanceId;
                            string path=e.ScreenLeftTop==null?name:"SourceScreenForeground/"+name;
                            Check(layer.GetNodeOrNull<Node2D>(path)?.IsVisibleInTree()==true,"stale render domain "+path);
                        }
                    }
                    ValidateOwners(before.Plan,before.State,before.A,before.B);ValidateOwners(plan,s,a,b);switches+=2;
                    layer.ApplySprites(plan,s,a.Image,b.Image,new Vector2(313+i,229-i),false);
                }
                var fx=s.SourceObjects?.Explods?.Instances??[];var orderedFx=fx.Where(e=>e.ScreenLeftTop!=null).OrderBy(e=>e.CreatedFrame).ThenBy(e=>e.Owner.Seat).ThenBy(e=>e.InstanceId).ToArray();
                var front=layer.GetNodeOrNull<CanvasLayer>("SourceScreenForeground");if(orderedFx.Length>0){
                    Check(front!=null&&front.Layer>0&&front.Layer<gameOverlay.Layer&&!front.FollowViewportEnabled&&label.IsVisibleInTree(),"wrong gameplay draw slot");
                    var actual=front!.GetChildren().OfType<Node2D>().Where(n=>n.IsVisibleInTree()).Select(n=>n.Name.ToString()).ToArray();
                    Check(actual.SequenceEqual(orderedFx.Select(e=>"SourceExplod"+e.InstanceId)),"wrong within-pass order");ordered++;
                    if(orderedFx.GroupBy(e=>e.CreatedFrame).Any(g=>g.Select(e=>e.Owner.Seat).Distinct().Count()==2))sameTick++;
                }
                foreach(var effect in fx){
                    var src=effect.Owner.Seat==0?a:b;
                    if(effect.ScreenLeftTop is not {} scale){
                        var ordinary=layer.GetNode<Node2D>($"SourceExplod{effect.InstanceId}");Check(ordinary.GetCanvasLayerNode()!=front||front==null,"ordinary effect promoted");world++;continue;
                    }
                    var holder=front!.GetNode<Node2D>($"SourceExplod{effect.InstanceId}");var sp=holder.GetChildren().OfType<Sprite2D>().Single();
                    var transform=sp.GetGlobalTransformWithCanvas();var action=src.Manifest.GetProperty("actions").EnumerateArray().Single(x=>x.GetProperty("action").GetInt32()==effect.Animation);
                    int tick=effect.AnimationTick;var first=action.GetProperty("frames").EnumerateArray().First(f=>{int duration=f.GetProperty("time").GetInt32();if(duration<0||tick<duration)return true;tick-=duration;return false;});
                    var sprite=src.Manifest.GetProperty("sprites")[first.GetProperty("sprite_index").GetInt32()];var reg=sprite.GetProperty("region");
                    float units=size.Y/240f*(320f/src.Manifest.GetProperty("localcoord").GetInt32());
                    int V(JsonElement j,string k)=>j.GetProperty(k).GetInt32();
                    var factors=new Vector2(units*scale.ScaleX1024/1024f,units*scale.ScaleY1024/1024f);
                    var expected=new Vector2(V(first,"x")-V(sprite,"origin_x"),V(first,"y")-V(sprite,"origin_y"))*factors;
                    Check(sp.IsVisibleInTree()&&sp.Texture!=null&&sp.RegionRect==new Rect2(V(reg,"x"),V(reg,"y"),V(reg,"w"),V(reg,"h")),"wrong resolved atlas region");
                    Check(transform.Origin.IsEqualApprox(expected)&&transform.X.IsEqualApprox(new(factors.X,0))&&transform.Y.IsEqualApprox(new(0,factors.Y)),$"wrong source anchor/sprite axis: {size} {i} {transform} expected {expected}/{factors}");
                    if(effect.TerminalHold)held++;else finite++;geom++;
                }
            }
            layer.Clear();Check(layer.GetNodeOrNull("SourceScreenForeground")==null&&label.IsVisibleInTree(),"cleanup destroyed UI or kept source screen layer");cleared++;view.QueueFree();cases++;
        }
        Check(sameTick>0&&world>0&&finite>0&&held>0&&restores==cases&&switches==6,"missing mixed source coverage");
        GD.Print($"F59_SCREEN_EFFECT_PASS cases={cases} atlasTransforms={geom} held={held} finite={finite} orderFrames={ordered} sameTickAcrossSeats={sameTick} worldControls={world} restored={restores} cleared={cleared} liveBranchRebinds={switches}");
    }
}
