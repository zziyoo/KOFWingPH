using System.Diagnostics;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F53RootNeutralClockTests
{
    private sealed record Owned(SourceObjectPlanDocument Doc,SpriteBinding Sprite);
    private static readonly Lazy<Owned> Early=new(()=>Generate("early")),Late=new(()=>Generate("late")),
        Reset=new(()=>Generate("reset")),Other=new(()=>Generate("other-branch")),Ordered=new(()=>Generate("ordered-reader")),ZeroSpelling=new(()=>Generate("zero-spelling"));

    private static Owned Generate(string name)
    {
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        string output=Path.Combine(root,"build/validation/f53-clock",Guid.NewGuid().ToString("N"));
        var info=new ProcessStartInfo("python"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"tools/R19F/root_neutral_clock_acceptance.py","--out",output,"--case",name})
            info.ArgumentList.Add(arg);
        using var process=Process.Start(info)!;
        var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(90000));
        Assert.True(process.ExitCode==0,stdout.GetAwaiter().GetResult()+stderr.GetAwaiter().GetResult());
        string build=Path.Combine(output,"generated");
        var fighter=FighterDataLoader.Load(File.ReadAllText(Path.Combine(build,"fighter.json")));
        Assert.NotNull(fighter.SourceNeutral);
        return new(new(fighter,File.ReadAllText(Path.Combine(build,"source-object-plan.json")),name),
            SpriteBinding.Parse(File.ReadAllText(Path.Combine(build,"binding.json")),"owned-f53-air-clock"));
    }

    private static BattleState Start()=>new(0,[FighterState.Create(0,1000,-160,Facing.Right),
        FighterState.Create(1,1000,160,Facing.Left)],BattleState.CurrentStateVersion);
    private static readonly StageDefinition Stage=new(-640,640,0,1);
    private static FighterDefinition Rival()=>new("FreezeClock",
        [new CommandDefinition("Freeze",[],InputBits.HeavyPunch)],
        [new MoveDefinition("Freeze","Freeze",5,1,2,MoveAllowedStates.GroundIdle,
            superPause:new SuperPauseDefinition(3,0))]);
    private static BattleState Step(BattleSimulation sim,BattleState s,int seat=0,InputBits own=0,InputBits rival=0)
    {
        var input=R19F44C1ObjectHitStatesTests.Input(s,seat,own,rival);
        var next=sim.Step(s,input).State;
        var replay=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(s)),input).State;
        Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(replay));
        return next;
    }
    private static void Air(FighterState fighter,Owned owned,int anim,int current,int next,int width)
    {
        var actual=Assert.IsType<SourceRootNeutralState>(fighter.SourceNeutral);
        Assert.Equal((anim,current,(int?)next),(actual.Animation,actual.AnimationTick,actual.AirControlTick));
        Assert.Equal(anim,owned.Sprite.Clips[$"sourceNeutral_{anim}"].Action);
        Assert.Contains(FighterBoxes.GetHurtboxes(fighter,owned.Doc.Fighter),b=>(b.MaxX-b.MinX).ToDouble()==width);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void FiniteLoopPresentsItsRealElementsAndReadsEachSeatsModeAtTheNativeBoundary(int earlySeat)
    {
        var early=Early.Value;var late=Late.Value;
        var (p1,p2)=earlySeat==0?(early,late):(late,early);
        var roster=new FightRoster(p1.Doc.Fighter,p2.Doc.Fighter);
        var plan=SourceObjectPlanLoader.Load(p1.Doc,p2.Doc)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,Stage,sourceObjects:plan);
        var s=Start();
        for(int t=0;t<=12;t++) {
            s=Step(sim,s);
            Assert.Equal(t>=5?1:0,s.SourceObjects!.RootVariables![earlySeat]["var(31)"]);
            Assert.Equal(t>=11?1:0,s.SourceObjects!.RootVariables![1-earlySeat]["var(31)"]);
            if(t<=6){
                int width=t<2?22:t<4?24:26;
                Air(s.Fighter(earlySeat),early,9900,t,t+1,width);
                Air(s.Fighter(1-earlySeat),late,9900,t,t+1,width);
            }
            if(t==7){
                Air(s.Fighter(earlySeat),early,9902,0,1,34);
                Air(s.Fighter(1-earlySeat),late,9900,2,3,24); // real nonzero LoopStart
            }
            if(t is >=8 and <=11)Air(s.Fighter(1-earlySeat),late,9900,t-5,t-4,t==8?24:26);
            if(t==12)Air(s.Fighter(1-earlySeat),late,9902,0,1,34);
        }
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void FreshOpponentSuperPauseDefersTheActualAirBoundaryWithoutLosingTheClock(int seat)
    {
        var owned=Early.Value;var rival=Rival();
        var roster=seat==0?new FightRoster(owned.Doc.Fighter,rival):new FightRoster(rival,owned.Doc.Fighter);
        var plan=(seat==0?SourceObjectPlanLoader.Load(owned.Doc,null):SourceObjectPlanLoader.Load(null,owned.Doc))!.ForRoster(roster);
        var sim=new BattleSimulation(roster,Stage,sourceObjects:plan);
        var s=Start();
        for(int t=0;t<=11;t++){
            s=Step(sim,s,seat,rival:t==6?InputBits.HeavyPunch:0);
            if(t is >=5 and <=9)Air(s.Fighter(seat),owned,9900,5,6,26);
            if(t==10)Air(s.Fighter(seat),owned,9900,6,7,26);
            if(t==11)Air(s.Fighter(seat),owned,9902,0,1,34);
        }
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void IdenticalChangeAnimResetsAndLaterControllerSeesItAndBothIfElseOutcomesArePlayable(int seat)
    {
        foreach(var (variant,tick) in new[]{(Reset.Value,3),(Other.Value,7),(ZeroSpelling.Value,7)}){
            var rival=Rival();
            var roster=seat==0?new FightRoster(variant.Doc.Fighter,rival):new FightRoster(rival,variant.Doc.Fighter);
            var plan=(seat==0?SourceObjectPlanLoader.Load(variant.Doc,null):SourceObjectPlanLoader.Load(null,variant.Doc))!.ForRoster(roster);
            var sim=new BattleSimulation(roster,Stage,sourceObjects:plan);
            var s=Start();
            for(int t=0;t<=tick;t++)s=Step(sim,s,seat);
            Air(s.Fighter(seat),variant,9902,0,1,34);
        }
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void ActualGeneratedModeCannotRunWithTheOtherSeatsBankOrNoBank(int seat)
    {
        var owned=Early.Value;var rival=Rival();
        var roster=seat==0?new FightRoster(owned.Doc.Fighter,rival):new FightRoster(rival,owned.Doc.Fighter);
        Assert.Contains("source provider",Assert.Throws<ArgumentException>(()=>new BattleSimulation(roster,Stage)).Message);
        var wrong=seat==0?SourceObjectPlanLoader.Load(null,owned.Doc):SourceObjectPlanLoader.Load(owned.Doc,null);
        Assert.Throws<ArgumentException>(()=>new BattleSimulation(roster,Stage,sourceObjects:wrong!.ForRoster(roster)));
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void TypedLoaderRequiresTheRealModeInitializerBeforeEarlierSourceReads(int seat)
    {
        var owned=Ordered.Value;var rival=Rival();
        var roster=seat==0?new FightRoster(owned.Doc.Fighter,rival):new FightRoster(rival,owned.Doc.Fighter);
        IsolatedSourceObjectPlan Load(SourceObjectPlanDocument document)=>
            (seat==0?SourceObjectPlanLoader.Load(document,null):SourceObjectPlanLoader.Load(null,document))!;
        var sim=new BattleSimulation(roster,Stage,sourceObjects:Load(owned.Doc).ForRoster(roster));
        var s=Step(sim,Start(),seat);
        Assert.Equal(1,s.SourceObjects!.RootVariables![seat]["var(31)"]);
        for(int t=1;t<=7;t++)s=Step(sim,s,seat);
        Air(s.Fighter(seat),owned,9902,0,1,34);

        // Same otherwise valid typed sidecar; test the loader's ordinary DSL
        // ordering contract directly without rewriting a checkpoint.
        var edited=JsonNode.Parse(owned.Doc.Json)!;
        var writers=edited["globalControllers"]!.AsArray().Where(w=>w!["slot"]!.GetValue<string>()=="var(31)").ToArray();
        var init=writers.Single(w=>w!["condition"]!["kind"]!.GetValue<string>()=="number")!;
        var read=writers.Single(w=>!ReferenceEquals(w,init))!;
        int earlier=init["order"]!.GetValue<int>(),later=read["order"]!.GetValue<int>();
        init["order"]=later;read["order"]=earlier;
        var rejected=owned.Doc with {Json=edited.ToJsonString()};
        Assert.Contains("precedes unconditional -2",Assert.Throws<ArgumentException>(()=>Load(rejected)).Message);
        init["order"]=earlier;read["order"]=later;
        init["value"]=read["condition"]!["args"]![0]!.DeepClone();
        Assert.Contains("integral RHS",Assert.Throws<ArgumentException>(()=>Load(
            owned.Doc with {Json=edited.ToJsonString()})).Message);
    }

    [Theory][InlineData(0)][InlineData(1)]
    public void FiniteReturnCarriesTheActualEndingAirAndControlPhaseAcrossAnOpponentPause(int seat)
    {
        var owned=Early.Value;var rival=Rival();
        var roster=seat==0?new FightRoster(owned.Doc.Fighter,rival):new FightRoster(rival,owned.Doc.Fighter);
        var plan=(seat==0?SourceObjectPlanLoader.Load(owned.Doc,null):SourceObjectPlanLoader.Load(null,owned.Doc))!.ForRoster(roster);
        var sim=new BattleSimulation(roster,Stage,sourceObjects:plan);
        var s=Start();
        for(int t=0;t<=18;t++) {
            s=Step(sim,s,seat,t==1?InputBits.LightPunch:0,t==13?InputBits.HeavyPunch:0);
            if(t is >=13 and <=16) {
                Air(s.Fighter(seat),owned,1810,11,12,34);
                Assert.Equal(0,s.Fighter(seat).SourceNeutral!.Ticks);
            }
            if(t==17)Air(s.Fighter(seat),owned,1810,0,1,34);
            if(t==18)Air(s.Fighter(seat),owned,1810,1,2,34);
        }
    }
}
