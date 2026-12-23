using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;
using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

public partial class R19CRootPaletteProbe:Node {
    private sealed record Pack(SourceObjectPlanDocument Doc,FighterVisual Actual,ShaderMaterial Material);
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
        var material=root.GetChildren().OfType<Sprite2D>().Single().Material as ShaderMaterial;
        return new(new(f,source.ToJsonString(),dir),form,material??throw new Exception("missing actual sprite material"));
    }
    private void Run(){
        var args=OS.GetCmdlineUserArgs();
        bool independent=args.Length==3&&args[2]=="independent-helper";
        bool authored=args.Length==3&&(args[2]=="authored"||independent);
        Check(args.Length==2||authored,"two original packages required");
        var packs=new[]{Load(args[0],0,authored),Load(args[1],1,authored)};
        var roster=new FightRoster(packs[0].Doc.Fighter,packs[1].Doc.Fighter);
        var plan=SourceObjectPlanLoader.Load(packs[0].Doc,packs[1].Doc)!.ForRoster(roster);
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
}
