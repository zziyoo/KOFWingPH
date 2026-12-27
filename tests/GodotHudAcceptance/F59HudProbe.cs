using System.Reflection;
using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Simulation;
using NewKOF.Game;

// Only compiled with -p:NewKofHudAcceptance=true. No settings or roster writes.
public partial class F59HudProbe : Node
{
    public override void _Ready()
    {
        try {
            string[] args=OS.GetCmdlineUserArgs();
            bool retained=args.Length==2 && args[1]=="retained-opening";
            if(args.Length!=1 && !retained)throw new ArgumentException("Pass the generated owned fixture directory and optional retained-opening after --.");
            string Read(string name)=>System.IO.File.ReadAllText(System.IO.Path.Combine(args[0],name));
            var fighter=FighterDataLoader.LoadDocument(Read("fighter.json"),"F59C original fixture").Definition;
            var roster=new FightRoster(fighter,fighter);
            var document=new SourceObjectPlanDocument(fighter,Read("source-object-plan.json"),"F59C original fixture");
            var plan=SourceObjectPlanLoader.Load(document,document)!;
            var match=new MatchSession(new MatchRules(roundTimeSeconds:30),(_,_)=>roster,
                sourceObjectsForRoster:plan.ForRoster);
            match.SelectFighters(fighter.FighterId,fighter.FighterId);match.StartMatch();
            var round=match.CurrentRound!;round.Scheduler.Pause();
            match.PrimeSourceOpeningInputs(Enumerable.Range(0,5).Select(FrameInput.Empty).ToArray(),
                Enumerable.Range(5,3).Select(FrameInput.Empty).ToArray());
            round.Scheduler.Resume();
            var font=ThemeDB.FallbackFont;
            var hud=new GameHud(RosterDatabase.Load(),font,font,font);
            AddChild(hud);hud.SetTrainingVisible(true);hud.ShowPause(true);hud.ShowBanner("independent round call");
            Control Element(string name)=>(Control)(typeof(GameHud).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(hud)
                ??throw new Exception("Missing real HUD element: "+name));
            int hidden=0,checks=0,restored=0;
            for(int i=retained?-1:0;i<(retained?6:28);i++) {
                if(i>=0)match.StepExact(1);
                var s=match.CurrentBattleState!;
                bool supposedHidden=s.SourceObjects!.RootVariables![0]["var(25)"]==1;
                if(retained && supposedHidden!=(i==-1))throw new Exception("Expected only the selected opening stage to assert after prime");
                hud.UpdateDuel(match.State,s);
                if((s.SourceObjects.BarAssertion is not null)!=supposedHidden)throw new Exception("Runtime writer and global output diverged");
                foreach(var key in new[]{"_p1Bar","_p2Bar","_p1Power","_p2Power","_timer","_p1Portrait","_p2Name","_round"})
                    Check(Element(key).IsVisibleInTree()!=supposedHidden,key,i);
                foreach(var key in new[]{"_banner","_trainingPanel","_pauseOverlay"})
                    Check(Element(key).IsVisibleInTree(),key,i);
                if(supposedHidden)hidden++;else if(hidden>0)restored++;
            }
            if(hidden!=(retained?1:6) || restored==0)throw new Exception("Missing assertion or restoration window");
            GD.Print($"F59_GLOBAL_BARS_HUD_PASS hidden={hidden} restored={restored} checks={checks}");
            GetTree().Quit();
            void Check(bool value,string tag,int frame){if(!value)throw new Exception($"{tag} draw eligibility on sample {frame}");checks++;}
        } catch(Exception ex){GD.PushError("F59_GLOBAL_BARS_HUD_FAIL: "+ex);GetTree().Quit(1);}
    }
}
