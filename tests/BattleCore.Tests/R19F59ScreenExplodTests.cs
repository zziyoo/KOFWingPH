using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
namespace NewKOF.BattleCore.Tests;

public class R19F59ScreenExplodTests
{
    private static readonly Lazy<SourceObjectPlanDocument> Wide=new(()=>Make("wide")), Both=new(()=>Make("root-and-helper"));
    private static SourceObjectPlanDocument Make(string name)=>R19F55OpeningInputTests.Generate("input-preintro-config-global-bars-retained-count-screen-"+name);
    [Theory][InlineData(0)][InlineData(1)]
    public void ActualMixedSeatsKeepIndependentScreenAnchorOwnerAndClock(int seat){
        var a=seat==0?Wide.Value:Both.Value;var b=seat==1?Wide.Value:Both.Value;
        var roster=new FightRoster(a.Fighter,b.Fighter);var plan=SourceObjectPlanLoader.Load(a,b)!.ForRoster(roster);
        var sim=new BattleSimulation(roster,new StageDefinition(-640,640,0,1),sourceObjects:plan,sourceMatch:new SourceMatchContext(1,0,0,2,5){TeamRoundAges=new(0,0)});
        var s=new BattleState(0,[FighterState.Create(0,1000,-186,Facing.Right),FighterState.Create(1,1000,154,Facing.Left)],BattleState.CurrentStateVersion,roundTimerRemainingFrames:300);
        var op=sim.BuildTeamOpening(s,5,3);int mirrors=0,world=0,formatChecks=0;var present=new HashSet<(int,bool,bool)>();
        for(int i=0;i<78;i++){
            var buttons=new InputBits[2];if(i==14)buttons[0]=buttons[1]=InputBits.LightPunch;if(i==42)buttons[seat]=InputBits.HeavyPunch;
            var input=new FrameInput(s.Frame,buttons[0],buttons[1]);
            BattleState Next(BattleState q)=>i<8?sim.SampleOpeningInput(q,input,op).State:sim.Step(q,input).State;
            var bytes=BattleCheckpoint.Write(s);var next=Next(s);Assert.Equal(BattleCheckpoint.Write(next),BattleCheckpoint.Write(Next(BattleCheckpoint.Read(bytes))));
            foreach(var e in s.SourceObjects?.Explods?.Instances??[]){
                bool helper=e.Owner.HelperId.HasValue;var j=JsonSerializer.SerializeToNode(e)!;
                if(e.BindTarget!=3){Assert.True(helper&&e.Owner.Seat==seat);Assert.Null(j["ScreenLeftTop"]);world++;continue;}
                var scale=j["ScreenLeftTop"]!;
                Assert.Equal(e.Owner.Seat==seat?512000:7680,scale["ScaleX1024"]!.GetValue<int>());Assert.Equal(e.Owner.Seat==seat?10240:2048,scale["ScaleY1024"]!.GetValue<int>());
                Assert.Null(e.BindHelperId);Assert.Equal(0,e.X.RawValue);Assert.Equal(0,e.Y.RawValue);Assert.Equal(Facing.Right,e.Facing);Assert.Equal(-1,e.BindTime);
                mirrors+=s.Fighter(e.Owner.Seat).Facing==Facing.Left?1:0;present.Add((e.Owner.Seat,helper,e.TerminalHold));
                if(i==19 && !helper){
                    foreach(string bad in new[]{"format","scale","point","owner","strip"}){
                        var j2=JsonNode.Parse(bytes)!;var fx=j2["SourceObjects"]!["Explods"]!["Instances"]!.AsArray().Single(n=>(int)n!["InstanceId"]! ==e.InstanceId)!;
                        switch(bad){case "format":j2["Format"]=(int)j2["Format"]!-20480000;break;case "strip":fx.AsObject().Remove("ScreenLeftTop");break;case "scale":fx["ScreenLeftTop"]!["ScaleY1024"]=777;break;case "point":fx["X"]=15;break;case "owner":fx["BindHelperId"]=12;break;}
                        var error=Record.Exception(()=>Next(BattleCheckpoint.Read(Encoding.UTF8.GetBytes(j2.ToJsonString()))));Assert.True(error is ArgumentException or NotSupportedException or JsonException,error?.ToString()??bad);formatChecks++;
                    }
                }
            }
            s=next;
        }
        Assert.True(mirrors>0&&world>0&&formatChecks>=10);
        foreach(int n in new[]{0,1})foreach(bool held in new[]{false,true})Assert.Contains((n,false,held),present);
        Assert.Contains((1-seat,true,true),present);
    }
    [Theory][InlineData("missing")][InlineData("zero")][InlineData("overflow")][InlineData("actor")][InlineData("partial")][InlineData("offset")][InlineData("face")][InlineData("bind")][InlineData("wrong-width")][InlineData("missing-air")]
    public void LoaderCannotBindAnIncompleteOrContradictoryScreenProgram(string bad){
        var dir=Both.Value;var js=JsonNode.Parse(dir.Json)!;
        var row=js["definitions"]!.AsArray().SelectMany(def=>def!["program"]?["controllers"]?.AsArray()??[]).First(c=>c!["kind"]!.GetValue<string>()=="explod")!["values"]!;
        void N(string k,int n)=>row[k]!["value"]=n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        switch(bad){case "wrong-width":N("screenlocalcoord",640);break;case "missing-air":row.AsObject().Remove("screenair7");break;case "missing":row.AsObject().Remove("screenscalex");row.AsObject().Remove("screenscaley");break;case "partial":row.AsObject().Remove("screenscaley");break;case "zero":N("screenscalex",0);break;case "overflow":N("screenscaley",2097153);break;case "actor":N("target",0);break;case "offset":N("x",3);break;case "face":N("facing",-1);break;case "bind":N("bindtime",2);break;}
        var malformed=new SourceObjectPlanDocument(dir.Fighter,js.ToJsonString(),"invalid screen source");
        foreach(int n in new[]{0,1}) Assert.Throws<ArgumentException>(()=>SourceObjectPlanLoader.Load(n==0?malformed:dir,n==1?malformed:dir)!.ForRoster(new FightRoster(dir.Fighter,dir.Fighter)));
    }
    // The earlier typed path accepted nonzero LoopStart for a *finite* foreground clip even
    // when the raw AIR and its renderer required no marker. First-frame encoded zero means
    // the ordinary repeat from tick zero; a raw/manifest explicit first marker is rejected earlier.
    [Theory][InlineData(false,0)][InlineData(false,2)][InlineData(true,0)][InlineData(true,2)]
    public void ScreenClockAdmitsOnlyTheImplicitZeroAndNeverTruncatesTheFiniteAnimation(bool held,int loop){
        var dir=Wide.Value;
        var typed=dir.Fighter.Moves.Where(m=>m.SourceProgram!=null).Select(m=>JsonSerializer.Deserialize<JsonElement>(m.SourceProgram!.ToJson())).First(n=>n.GetProperty("controllers").EnumerateArray().Any(c=>c.GetProperty("kind").GetString()=="explod"));
        var row=typed.GetProperty("controllers").EnumerateArray().Where(c=>c.GetProperty("kind").GetString()=="explod")
            .Select(c=>c.GetProperty("values")).Single(v=>v.TryGetProperty("terminalhold",out _)==held);
        var spec=row.EnumerateObject().ToDictionary(p=>p.Name,p=>int.Parse(p.Value.GetProperty("value").GetString()!,System.Globalization.CultureInfo.InvariantCulture));
        spec["loopstart"]=loop; spec["removetime"]=-1;
        if(loop!=0)Assert.Throws<InvalidOperationException>(()=>SourceExplodFrame.ValidateOperands(spec));
        else SourceExplodFrame.ValidateOperands(spec);
        if(!held){ // Legacy finite world-space loops may still restart from a nonzero source offset.
            var legacy=R19F34ExplodTests.Spec(lifetime:-1);legacy["loopstart"]=loop;
            SourceExplodFrame.ValidateOperands(legacy);
        }
    }

    [Theory][InlineData(false,0)][InlineData(false,1)][InlineData(true,0)][InlineData(true,1)]
    public void ScreenIgnoreHitPausePairComesFromOneSourceField(bool controller,int clock){
        var move=Wide.Value.Fighter.Moves.First(m=>m.SourceProgram?.Controllers.Any(c=>c.Kind=="explod")==true);
        var prog=JsonNode.Parse(move.SourceProgram!.ToJson())!;
        var row=prog["controllers"]!.AsArray().First(n=>(string?)n!["kind"]=="explod")!;
        row["ignoreHitPause"]=controller;row["values"]!["ignorehitpause"]!["value"]=clock.ToString();
        SourceControllerProgram Load()=>SourceControllerProgram.Parse(JsonSerializer.SerializeToElement(prog),move.Attacks.Count,move.TotalFrames);
        if(controller&&clock==0)Assert.Throws<ArgumentException>(()=>Load());else Assert.NotNull(Load());
    }

}
