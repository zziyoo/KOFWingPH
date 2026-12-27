using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R19LiveSettlementReplayTests
{
    [Fact]
    public void DefenseBandsArePaymentProbesOnly()
    {
        int[] life=[9,10,110,111,115,116,221,222,333,444,555,666,777,888,999,1000];
        int[] damage=[9,10,106,111,115,115,115,141,150,177,186,194,203,212,212,221];
        var payments=life.Select(hp=>RootLifePayment.Resolve(196,hp)).ToArray();
        Assert.Equal(damage,payments.Select(p=>p.Damage));
        Assert.All(payments,p=>Assert.Equal(-221,p.Request));
        var dir=Environment.GetEnvironmentVariable("R19_LIVE_OUTPUT");
        if (!string.IsNullOrEmpty(dir))
            File.WriteAllBytes(Path.Combine(dir,"payments.json"),JsonSerializer.SerializeToUtf8Bytes(payments));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RejectDamagedOwnershipAndClock(int seat)
    {
        var live=SourceRootThrowPair.OpenLive(true);
        var pad=Tape("hit"+seat,385);
        void Reject(Action<JsonNode> edit)
        {
            var tree=JsonNode.Parse(BattleCheckpoint.Write(live.CurrentState))!;
            edit(tree);
            Assert.ThrowsAny<ArgumentException>(()=>BattleCheckpoint.Read(Encoding.UTF8.GetBytes(tree.ToJsonString())));
        }
        void Until(int t) => live.StepExact(t+1-live.CurrentState.Frame,i=>pad[i]);
        Until(94);
        Assert.True(live.CurrentState.RootThrow!.Execution!.Pending);
        Reject(j=>j["RootThrow"]!["Execution"]!["Pending"]=false);
        Reject(j=>j["RootThrow"]!["Execution"]!["Grab"]!["Issuer"]=1-seat);
        Reject(j=>j["RootThrow"]!["Execution"]!["LibrarySeat"]=1-seat);
        Reject(j=>{
            j["RootThrow"]!["Execution"]!["Grab"]!["HitId"]=800;
            j["SourceTargets"]![0]!["HitId"]=800;
            j["SourceTargetedBy"]![0]!["HitId"]=800;
        });
        Assert.Throws<ArgumentException>(()=>SourceRootThrowPair.OpenLive(true,200,1500,live.CurrentState));
        Assert.Throws<NotSupportedException>(()=>new BattleSimulation().Step(live.CurrentState,pad[95]));
        var interrupted=SourceRootThrowPair.OpenLive(true,restore:live.CurrentState);
        Assert.Throws<NotSupportedException>(()=>interrupted.StepExact(1,t=>new(t,InputBits.Up,InputBits.Up)));
        Until(95);
        Reject(j=>j["RootThrow"]!["Execution"]!["BoundTo"]=null);
        // Loading while the scheduler is paused must not consume the one-tick bind.
        var atBind=BattleCheckpoint.Write(live.CurrentState);
        live.Scheduler.Pause();
        Assert.Equal(0,live.Advance(1,i=>pad[i]));
        Assert.Equal(atBind,BattleCheckpoint.Write(live.CurrentState));
        live.Scheduler.Resume();
        Until(96);
        Reject(j=>j["RootThrow"]!["Execution"]!["BoundTo"]=seat);
        Until(196);
        Reject(j=>j["RootThrow"]!["Execution"]!["Payment"]=null);
        Reject(j=>j["Fighters"]![1-seat]!["State"]!["Health"]=1058);
        Reject(j=>j["RootThrow"]!["Execution"]!["Payment"]!["Damage"]=442);
        Until(247);
        Reject(j=>j["RootThrow"]!["Execution"]!["NextPause"]=0);
        Until(248);
        Reject(j=>j["RootThrow"]!["Execution"]!["Pause"]=0);
        Reject(j=>j["Fighters"]![seat]!["State"]!["Recognition"]=null);
        Reject(j=>j["Fighters"]![1-seat]!["State"]!["Recognition"]=null);
        Until(291);
        Reject(j=>{
            j["RootThrow"]!["Execution"]!["LibrarySeat"]=1-seat;
            j["RootThrow"]!["Execution"]!["StateNumber"]=5100;
        });
        Until(292);
        Reject(j=>j["RootThrow"]!["Execution"]!["LibrarySeat"]=seat);
        Reject(j=>{ j["SourceTargets"]=new JsonArray(); j["SourceTargetedBy"]=new JsonArray(); });
        Until(345);
        Assert.Empty(live.CurrentState.SourceTargets!);
        Until(372);
        Assert.Null(live.CurrentState.RootThrow!.Execution);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void NoImplicitThrowDomainOrCounterfeitNormalThrow(int seat)
    {
        Assert.Throws<ArgumentException>(()=>SourceRootThrowPair.OpenLive(false));
        Assert.Throws<ArgumentException>(()=>SourceRootThrowPair.OpenLive(true,200,200));
        Assert.Throws<ArgumentException>(()=>SourceRootThrowPair.OpenLive(true,restore:BattleState.CreateDefault()));
        foreach (var name in new[]{"immune","nt","block","whiff"})
        {
            var key=name+seat;
            var tape=Tape(key,Math.Max(114,Cases.GetProperty(key).GetProperty("inputs").GetProperty("frames").GetInt32()));
            var match=SourceRootThrowPair.OpenLive(true);
            for(int t=0;t<Math.Min(114,tape.Length);t++)
            {
                match.StepExact(1,i=>tape[i]);
                Assert.Null(match.CurrentState.SourceTargets);
                Assert.Null(match.CurrentState.RootThrow!.Execution);
            }
        }
        var shifted=Tape("shift"+seat,315);
        var ko=SourceRootThrowPair.OpenLive(true,seat==0 ? 1500 : 1,seat==0 ? 1 : 1500);
        Assert.Throws<NotSupportedException>(()=>ko.StepExact(96,i=>shifted[i]));
    }

    private static readonly string F2 =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../docs/r19-root-throw-1500"));
    private static readonly JsonElement Cases = JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllBytes(Path.Combine(F2,"receipt.json"))).GetProperty("cases");

    // These are the original two pads before direction normalization. No game
    // time, position, state, damage or contact is fed from the expected rows.
    private static FrameInput[] Tape(string key,int length)
    {
        var pads = new InputBits[length,2];
        foreach (var slice in Cases.GetProperty(key).GetProperty("inputs").GetProperty("pads").EnumerateArray())
            for (int t=slice[1].GetInt32();t<=slice[2].GetInt32();t++)
                pads[t,slice[0].GetInt32()] |= (InputBits)slice[3].GetInt32();
        return Enumerable.Range(0,length).Select(t=>new FrameInput(t,pads[t,0],pads[t,1])).ToArray();
    }

    private static string Row(BattleStepResult step)
    {
        var s=step.State;
        var e=s.RootThrow!.Execution;
        int a=e?.Grab.Issuer ?? -1;
        object Fighter(int i)
        {
            var f=s.Fighter(i);
            bool victim=e!=null && i!=a;
            return new {
                x=f.PositionX.ToDouble(), y=f.PositionY.ToDouble(), facing=(int)f.Facing,
                life=f.Health,maxLife=f.MaxHealth, input=step.Input.ForPlayer(i).ToString(),
                state=victim ? e!.StateNumber : i==a ? e!.IssuerState :
                    f.IsInMove ? 1500 : f.LogicState==FighterLogicState.Crouching ? 10 :
                    (step.Input.ForPlayer(i)&(InputBits.Left|InputBits.Right))!=0 ? 20 : 0,
                time=victim ? e!.Time : i==a ? e!.IssuerTime : f.LogicStateTicks,
                library=victim ? e!.LibrarySeat : i, pending=e?.Pending ?? false,
                boundTo=victim ? e!.BoundTo ?? -1 : -1, target=i==a && s.SourceTargets?.Count==1 ? 1-i : -1
            };
        }
        return JsonSerializer.Serialize(new {
            frame=step.FrameBefore, pause=e?.Pause ?? 0, nextPause=e?.NextPause ?? 0,
            gameTime=s.SourceGameTimeBase+step.FrameBefore,
            events=step.Events.Select(x=>x.Type.ToString()), fighters=new[]{Fighter(0),Fighter(1)},
            payment=e?.Payment?.Frame==step.FrameBefore ? e.Payment : null,
            outcome=s.Round.Outcome.ToString()
        });
    }

    [Theory]
    [InlineData("repeat",0)] [InlineData("repeat",1)]
    [InlineData("lethal",0)] [InlineData("lethal",1)]
    [InlineData("ko",0)] [InlineData("ko",1)]
    [InlineData("hit",0)] [InlineData("hit",1)]
    [InlineData("shift",0)] [InlineData("shift",1)]
    [InlineData("guard",0)] [InlineData("guard",1)]
    [InlineData("whiff",0)] [InlineData("whiff",1)]
    public void RecordedPadsAreSufficientForRollback(string name,int seat)
    {
        string key=name+seat;
        int length=name switch { "repeat"=>800, "lethal"=>307, "whiff"=>145, _=>385 };
        int life=name switch { "lethal"=>1, "ko"=>200, _=>1500 };
        BattleSession Start(BattleState? s=null) =>
            SourceRootThrowPair.OpenLive(true,seat==1 ? life : 1500,seat==0 ? life : 1500,s);
        var original=Start();
        var tape=Tape(key,length);
        var steps=new List<BattleStepResult>();
        foreach (var input in tape)
        {
            original.StepExact(1,_=>input);
            steps.Add(original.LastCommittedStep!);
        }
        var output=Environment.GetEnvironmentVariable("R19_LIVE_OUTPUT");
        if (!string.IsNullOrEmpty(output))
        {
            string stem=key switch { "repeat0"=>"repeat","lethal0"=>"lethal","ko1"=>"low",_=>key };
            File.WriteAllLines(Path.Combine(output,stem+".jsonl"),steps.Select(Row),new UTF8Encoding(false));
        }
        Assert.True(original.IsFrameSyncIntact);
        var hits=steps.SelectMany(step=>step.Events).Where(x=>x.Type==BattleEventType.ThrowHit).ToArray();
        Assert.Equal(Cases.GetProperty(key).GetProperty("acquire").EnumerateArray().Select(x=>x.GetInt32()),hits.Select(h=>h.Frame));
        Assert.Equal(hits.Length,steps.SelectMany(x=>x.Events).Count(x=>x.Type==BattleEventType.ThrowDamage));
        Assert.Equal(hits.Length,steps.SelectMany(x=>x.Events).Count(x=>x.Type==BattleEventType.ThrowRelease));
        Assert.Equal(life==1,original.CurrentState.Round.IsFinished);
        if (life==1) Assert.Equal(seat,original.CurrentState.Round.WinnerFighterId);
        else Assert.All(original.CurrentState.Fighters,f=>Assert.Equal(FighterLogicState.Standing,f.LogicState));

        var records=File.ReadLines(Path.Combine(F2,key+".jsonl"))
            .Select(s=>JsonSerializer.Deserialize<JsonElement[]>(s)!)
            .Where(r=>r[1].GetString()=="end").ToArray();
        var replay=Start();
        var digests=new List<string>();
        var recordedInputs=JsonSerializer.Deserialize<FrameInput[]>(JsonSerializer.SerializeToUtf8Bytes(
            steps.Select(step=>step.Input)))!;
        for (int t=0;t<length;t++)
        {
            var state=steps[t].State;
            var before=BattleCheckpoint.Write(replay.CurrentState);
            replay=Start(BattleCheckpoint.Read(before));
            replay.StepExact(1,frame=>recordedInputs[frame]);
            Assert.Equal(steps[t].Events.ToArray(),replay.LastCommittedStep!.Events.ToArray());
            var checkpoint=BattleCheckpoint.Write(state);
            Assert.Equal(checkpoint,BattleCheckpoint.Write(replay.CurrentState));
            digests.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(checkpoint)));
            if (state.RootThrow!.Execution is not {} e || 2*t+1>=records.Length) continue;
            var a=records[2*t+seat];
            var b=records[2*t+1-seat];
            Assert.Equal(a[4].GetInt32(),e.IssuerState);
            Assert.Equal(a[6].GetInt32(),e.IssuerTime);
            Assert.Equal(b[4].GetInt32(),e.StateNumber);
            Assert.Equal(b[5].GetInt32(),e.LibrarySeat);
            Assert.Equal(b[6].GetInt32(),e.Time);
            Assert.Equal(b[10].GetInt32(),state.Fighter(1-seat).Health);
            Assert.Equal(b[18].GetBoolean(),e.Pending);
            Assert.Equal(a[18].GetBoolean(),e.Pending);
            Assert.Equal(b[22].GetInt32(),e.Pause);
            Assert.Equal(b[28][1].GetInt32(),state.SourceGameTimeBase+t);
            Assert.Equal(b[14].GetInt32()==-1 ? (int?)null : seat,e.BoundTo);
            Assert.Equal(a[16].GetArrayLength(),state.SourceTargets!.Count);
            Assert.Equal(b[26].GetArrayLength(),state.SourceTargetedBy!.Count);
            Assert.InRange(Math.Abs(state.Fighter(seat).PositionX.ToDouble()-a[11].GetDouble()),0,.0001);
            Assert.InRange(Math.Abs(state.Fighter(1-seat).PositionX.ToDouble()-b[11].GetDouble()),0,.0001);
            Assert.InRange(Math.Abs(e.Y-b[12].GetSingle()),0,.0001f);
        }
        if (!string.IsNullOrEmpty(output))
            File.WriteAllLines(Path.Combine(output,key+".sha256"),digests,new UTF8Encoding(false));
    }
}
