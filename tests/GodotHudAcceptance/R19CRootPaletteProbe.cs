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
        var args=OS.GetCmdlineUserArgs();bool authored=args.Length==3&&args[2]=="authored";
        Check(args.Length==2||authored,"two original packages required");
        var packs=new[]{Load(args[0],0,authored),Load(args[1],1,authored)};
        var roster=new FightRoster(packs[0].Doc.Fighter,packs[1].Doc.Fighter);
        var plan=SourceObjectPlanLoader.Load(packs[0].Doc,packs[1].Doc)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,sourceObjects:plan);
        var state=BattleState.CreateDefault();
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
}
