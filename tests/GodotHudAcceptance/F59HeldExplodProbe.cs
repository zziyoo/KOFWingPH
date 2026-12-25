using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;
using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

public partial class F59HeldExplodProbe : Node {
    public override void _Ready() {
        try { Run();GetTree().Quit(); } catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    private void Run() {
        string dir=OS.GetCmdlineUserArgs().Single();
        string Read(string name)=>System.IO.File.ReadAllText(System.IO.Path.Combine(dir,name));
        var fighter=FighterDataLoader.LoadDocument(Read("fighter.json"),"original effect fixture").Definition;
        var doc=new SourceObjectPlanDocument(fighter,Read("source-object-plan.json"),"original effects");
        var selected=SourceObjectPlanLoader.Load(doc,doc)!;var roster=new FightRoster(fighter,fighter);var plan=selected.ForRoster(roster);
        using var manifest=JsonDocument.Parse(Read("visual/manifest.json"));
        var regions=manifest.RootElement.GetProperty("sprites").EnumerateArray().ToDictionary(s=>(s.GetProperty("group").GetInt32(),s.GetProperty("image").GetInt32()),s=>{
            var r=s.GetProperty("region");return new Rect2(r.GetProperty("x").GetInt32(),r.GetProperty("y").GetInt32(),r.GetProperty("w").GetInt32(),r.GetProperty("h").GetInt32());});
        var characters=new Node2D();AddChild(characters);
        var source=MugenSpriteVisual.TryLoad(characters,"visual",true,dir+"/",path=>{
            using var bitmap=Image.LoadFromFile(path);if(bitmap==null||bitmap.IsEmpty())throw new Exception("No authored atlas: "+path);
            return ImageTexture.CreateFromImage(bitmap);
        })??throw new Exception("Required original visual did not load");
        int checks=0,renders=0,replays=0,forgeries=0;
        void Check(bool ok,string why){if(!ok)throw new Exception(why);checks++;}
        for(int winner=0;winner<=1;winner++){
            var layer=new SourceObjectVisualLayer();AddChild(layer);
            var match=new MatchSession(new(),(_,_)=>roster,
                _=>new BattleState(0,[FighterState.Create(0,1000,-130,Facing.Right),FighterState.Create(1,1000,130,Facing.Left)],30),
                sourceObjectsForRoster:selected.ForRoster);
            match.SelectFighters(fighter.FighterId,fighter.FighterId);match.StartMatch();
            var sim=new BattleSimulation(roster,sourceObjects:plan);
            BattleState? restored=null;var liveRoot=new Dictionary<int,int>();
            var history=new HashSet<(int,int)>();var retired=new HashSet<(int,SourceExplodExit)>();
            var instanceOwners=new Dictionary<int,int>(); int both=0,one=0,none=0,heldDraws=0,ownHelpers=0;
            for(int i=0;i<64;i++){
                var before=match.CurrentBattleState!;var keys=new[]{InputBits.None,InputBits.None};
                if(i==6)keys[0]=keys[1]=InputBits.LightPunch;
                if(i==32)keys[winner]=InputBits.HeavyPunch;
                if(i==47)keys[1-winner]=InputBits.HeavyPunch;
                var input=new FrameInput(before.Frame,keys[0],keys[1]);
                match.StepExact(1,_=>input);var s=match.CurrentBattleState!;
                if(restored!=null){restored=sim.Step(restored,input).State;Check(BattleCheckpoint.Write(s).SequenceEqual(BattleCheckpoint.Write(restored)),"restored subsequent state diverged "+i);replays++;}
                layer.ApplySprites(plan,s,source,source,Vector2.Zero,false);
                var domain=s.SourceObjects?.Explods;if(domain==null)continue;
                foreach(var e in domain.Instances) {
                    instanceOwners[e.InstanceId]=e.Owner.Seat;
                    if(e.Owner.HelperId==null && e.TerminalHold)liveRoot[e.Owner.Seat]=e.InstanceId;
                    if(e.Owner.HelperId!=null)ownHelpers++;
                    int sample=Math.Max(0,e.Time-1);
                    int expected=e.Animation==3311?(sample<2?0:1):sample<3?3:sample<5?2:4;
                    var node=layer.GetNode<Node2D>($"SourceExplod{e.InstanceId}");
                    var draw=node.GetChildren().OfType<Sprite2D>().Single();
                    Check(draw.IsVisibleInTree()&&draw.Texture!=null&&draw.RegionRect==regions[(1800,expected)],
                        $"wrong actual sprite region id={e.InstanceId} t={sample} anim={e.Animation}");
                    if(e.TerminalHold && e.Time>16)heldDraws++;renders++;
                }
                foreach(var removed in domain.Removals){
                    var n=layer.GetNodeOrNull<Node2D>($"SourceExplod{removed.InstanceId}");
                    Check(n==null||!n.IsVisibleInTree(),"retired sprite still drawn");
                    retired.Add((removed.InstanceId,removed.Reason));
                }
                for(int seat=0;seat<=1;seat++){var root=new SourceExplodOwner(seat,s.Fighter(seat).Id);history.Add((seat,domain.Count(root,46)));}
                int c=(new[]{0,1}).Count(seat=>domain.Instances.Any(e=>e.Owner.Seat==seat && e.Owner.HelperId==null));
                if(c==2)both++;if(c==1)one++;if(c==0&&one>0)none++;
                if(i==18){
                    var bytes=BattleCheckpoint.Write(s);restored=BattleCheckpoint.Read(bytes);
                    foreach(bool strip in new[]{false,true}){
                        var j=JsonNode.Parse(bytes)!;
                        var fx=j["SourceObjects"]!["Explods"]!["Instances"]!.AsArray().First(e=>e!["TerminalHold"]!=null)!;
                        if(strip){fx.AsObject().Remove("TerminalHold");fx.AsObject().Remove("HeldProgress");}else j["Format"]=(int)j["Format"]!-10240000;
                        bool rejected=false;try{var modified=BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(j.ToJsonString()));sim.Step(modified,FrameInput.Empty(modified.Frame));}
                        catch(Exception ex) when(ex is ArgumentException or JsonException or NotSupportedException){rejected=true;}
                        Check(rejected,"stale terminal lifetime allowed through loaded roster");forgeries++;
                    }
                }
            }
            Check(both>0 && one>0 && none>0 && ownHelpers>0 && heldDraws>0,"did not observe both actors, helper effects, or terminal region progression");
            for(int seat=0;seat<=1;seat++) {
                Check(new[]{0,1,2}.All(n=>history.Contains((seat,n))),"missing own 0/1/2 effect count");
                Check(retired.Contains((liveRoot[seat],SourceExplodExit.Explicit))&&
                    retired.Any(r=>r.Item2==SourceExplodExit.AnimationEnd && instanceOwners[r.Item1]==seat),"missing real actor retirement");
            }
            layer.Clear();layer.QueueFree();
        }
        GD.Print($"F59_HELD_EXPLOD_GODOT_PASS checks={checks} sourceNodeFrames={renders} restoredFrames={replays} staleRejected={forgeries}");
    }
}
