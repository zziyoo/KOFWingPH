using System.Text.Json;
using Godot;
using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// An actual game Sprite2D, atlas and root winner AIR; no formal roster or installed material.
public partial class F59WinnerClockProbe:Node {
    public override void _Ready(){
        try {Run();GetTree().Quit();}catch(Exception e){GD.PushError("F59_WINNER_CLOCK_FAIL "+e);GetTree().Quit(1);}
    }
    private void Run(){
        var paths=OS.GetCmdlineUserArgs();if(paths.Length!=1)throw new Exception("Expected the long authored fixture directory.");
        string dir=paths[0];string Read(string name)=>System.IO.File.ReadAllText(System.IO.Path.Combine(dir,name));
        var doc=new SourceObjectPlanDocument(FighterDataLoader.LoadDocument(Read("fighter.json"),dir).Definition,Read("source-object-plan.json"),dir);
        using var manifest=JsonDocument.Parse(Read("visual/manifest.json"));var m=manifest.RootElement;
        int observations=0,writes=0,snapshots=0,heldSpriteChanges=0;
        foreach(int winner in new[]{0,1}){
            var parent=new Node2D();AddChild(parent);var image=MugenSpriteVisual.TryLoad(parent,"visual",true,dir+"/",p=>{
                using var bmp=Image.LoadFromFile(p);if(bmp==null||bmp.IsEmpty())throw new Exception(p);return ImageTexture.CreateFromImage(bmp);})??throw new Exception(dir);
            var roster=new FightRoster(doc.Fighter,doc.Fighter);var plan=SourceObjectPlanLoader.Load(doc,doc)!.ForRoster(roster);
            foreach(var branch in plan.WinnerRootBranches(winner))image.ValidateWinnerRoot(branch);
            var stage=new StageDefinition(-640,640,0,1);
            var match=new MatchSession(new MatchRules(roundTimeSeconds:1),(_,_)=>roster,_=>new BattleState(0,
                [FighterState.Create(0,1000,-24,Facing.Right) with{Health=winner==0?1000:600},
                 FighterState.Create(1,1000,24,Facing.Left) with{Health=winner==1?1000:600}],BattleState.CurrentStateVersion,roundTimerRemainingFrames:60),
                stageFactory:_=>stage,roundEndOutro:true,sourceObjectsForRoster:_=>plan);
            match.SelectFighters(doc.Fighter.FighterId,doc.Fighter.FighterId);match.StartMatch();var session=match.CurrentRound!;
            session.Scheduler.Pause();match.PrimeSourceOpeningInputs(Enumerable.Range(0,5).Select(FrameInput.Empty).ToArray(),Enumerable.Range(5,3).Select(FrameInput.Empty).ToArray());session.Scheduler.Resume();
            var s=session.CurrentState;int prev=-1;Rect2? prevRegion=null;
            for(int i=8;i<600&&!s.Round.IsFinished;i++){
                var input=FrameInput.Empty(s.Frame);match.StepExact(1,_=>input);var next=session.CurrentState;
                if(plan.WinnerRootPose(next) is {} p){
                    int local=next.RoundOutro.WinnerTick!.Value-4;int want=local>=100&&local<=189?1:0;
                    if(next.SourceObjects!.RootVariables![winner]["var(25)"]!=want||next.SourceObjects.RootVariables[1-winner]["var(25)"]!=0)throw new Exception("wrong winner bank");
                    if(!image.Apply(p.Clip,p.AnimationTick,0,false,p.Facing==Facing.Left)||image.VisibleWorldRect==null)throw new Exception("actual winning sprite was not drawn");
                    var sp=parent.GetChildren().OfType<Sprite2D>().Single(n=>n.IsVisibleInTree());
                    var sprite=m.GetProperty("sprites").EnumerateArray().Single(n=>n.GetProperty("group").GetInt32()==1800&&n.GetProperty("image").GetInt32()==4);
                    var r=sprite.GetProperty("region");int V(string k)=>r.GetProperty(k).GetInt32();
                    if(sp.Texture==null||sp.RegionRect!=new Rect2(V("x"),V("y"),V("w"),V("h")))throw new Exception("wrong actual source atlas region");
                    if(prev>=0&&prev!=want&&prevRegion==sp.RegionRect){
                        if(p.AnimationTick>=local)throw new Exception("state clock confused with AIR tick");
                        heldSpriteChanges++;
                    }
                    prev=want;prevRegion=sp.RegionRect;observations++;writes+=want;
                    if(local is 99 or 100 or 150 or 189 or 190){var bytes=BattleCheckpoint.Write(next);var copy=BattleCheckpoint.Read(bytes);
                        var again=plan.WinnerRootPose(copy)??throw new Exception("missing restored winner pose");
                        if(!bytes.SequenceEqual(BattleCheckpoint.Write(copy))||again.AnimationTick!=p.AnimationTick||again.Clip!=p.Clip ||
                            copy.SourceObjects!.RootVariables![winner]["var(25)"]!=want||!image.Apply(again.Clip,again.AnimationTick,0,false,again.Facing==Facing.Left)||
                            sp.RegionRect!=prevRegion)throw new Exception("restored authoritative sprite or integer diverged");snapshots++;}
                }
                s=next;
            }
            if(!s.Round.IsFinished)throw new Exception("source outcome did not exit");
        }
        if(heldSpriteChanges!=4||writes!=180||snapshots!=10)throw new Exception($"bad coverage {heldSpriteChanges}/{writes}/{snapshots}");
        GD.Print($"F59_WINNER_CLOCK_PASS actualSpriteSamples={observations} timedWrites={writes} heldSpriteEdges={heldSpriteChanges} snapshotVisualReads={snapshots} seats=2");
    }
}
