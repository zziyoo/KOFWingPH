using System.Reflection;
using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.State;
using NewKOF.Game;

// Runs only on generated original assets with the explicit acceptance build flag.
public partial class F59CountHudProbe : Node
{
    public override void _Ready(){
        try {
            string[] args=OS.GetCmdlineUserArgs();if(args.Length!=2)throw new ArgumentException("Pass active and unread original fixture directories.");
            SourceObjectPlanDocument Load(string dir){
                string Read(string name)=>System.IO.File.ReadAllText(System.IO.Path.Combine(dir,name));
                return new(FighterDataLoader.LoadDocument(Read("fighter.json"),"original count fixture").Definition,Read("source-object-plan.json"),dir);
            }
            var read=Load(args[0]);var plain=Load(args[1]);int checkedWidgets=0,actualSources=0;
            var font=ThemeDB.FallbackFont;var hud=new GameHud(RosterDatabase.Load(),font,font,font);AddChild(hud);
            hud.SetTrainingVisible(true);hud.ShowPause(true);hud.ShowBanner("independent overlay");
            Control Elem(string key)=>(Control)(typeof(GameHud).GetField(key,BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(hud)??throw new Exception(key));
            foreach(int seat in new[]{0,1}){
                var a=seat==0?read:plain;var b=seat==1?read:plain;var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!;
                var match=new MatchSession(new MatchRules(roundTimeSeconds:30),(_,_)=>roster,
                    _=>new BattleState(0,[FighterState.Create(0,1000,-185,Facing.Right),FighterState.Create(1,1000,185,Facing.Left)],BattleState.CurrentStateVersion),
                    sourceObjectsForRoster:plan.ForRoster);
                match.SelectFighters(a.Fighter.FighterId,b.Fighter.FighterId);match.StartMatch();var round=match.CurrentRound!;
                round.Scheduler.Pause();match.PrimeSourceOpeningInputs(Enumerable.Range(0,5).Select(FrameInput.Empty).ToArray(),Enumerable.Range(5,3).Select(FrameInput.Empty).ToArray());round.Scheduler.Resume();
                var edges=new HashSet<(int,int)>();int helperOnly=0,enemyOnly=0,on=0,off=0;
                for(int i=8;i<78;i++){
                    var prev=match.CurrentBattleState!;var inputs=new InputBits[2];if(i==14)inputs[seat]=InputBits.LightPunch;if(i==26)inputs[1-seat]=InputBits.LightPunch;if(i==47)inputs[seat]=InputBits.HeavyPunch;
                    var input=new FrameInput(prev.Frame,inputs[0],inputs[1]);match.StepExact(1,_=>input);var s=match.CurrentBattleState!;
                    int Count(BattleState state,int n)=>state.SourceObjects!.Explods?.Instances.Count(e=>e.SourceId==58 && e.Owner.Seat==n && e.Owner.RootId==state.Fighter(n).Id && !e.Owner.HelperId.HasValue)??0;
                    int before=Count(prev,seat),after=Count(s,seat);bool hidden=before==1;edges.Add((before,after));hud.UpdateDuel(match.State,s);
                    if((s.SourceObjects!.BarAssertion is not null)!=hidden)throw new Exception("wrong actual assertion on frame "+i);
                    foreach(string key in new[]{"_p1Bar","_p2Bar","_p1Power","_p2Power","_timer","_p1Portrait","_p2Name","_round"}){
                        if(Elem(key).IsVisibleInTree()==hidden)throw new Exception("incorrect bar visibility: "+key+" "+i);checkedWidgets++;
                    }
                    foreach(string key in new[]{"_banner","_trainingPanel","_pauseOverlay"}){
                        if(!Elem(key).IsVisibleInTree())throw new Exception("non-bar overlay hidden: "+key+" "+i);checkedWidgets++;
                    }
                    if(hidden)on++;else off++;if(before==0 && Count(prev,1-seat)>0)enemyOnly++;
                    if(before==0 && prev.SourceObjects!.Explods?.Instances.Any(x=>x.Owner.Seat==seat&&x.Owner.HelperId.HasValue)==true)helperOnly++;
                    actualSources+=after;
                }
                if(on==0||off==0||helperOnly==0||enemyOnly==0||new[]{(0,1),(1,2),(2,1),(1,0)}.Any(p=>!edges.Contains(p)))
                    throw new Exception($"missing real owner/count contrast: seat={seat} edges={string.Join(',',edges)} on={on} off={off} helperOnly={helperOnly} enemyOnly={enemyOnly}");
            }
            GD.Print($"F59_OWNED_EFFECT_COUNT_HUD_PASS widgets={checkedWidgets} realRootEffectSamples={actualSources} seats=2");
            GetTree().Quit();
        }catch(Exception e){GD.PushError("F59_OWNED_EFFECT_COUNT_HUD_FAIL: "+e);GetTree().Quit(1);}
    }
}
