using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class FundingGate
{
    internal static void Verify(BattleSimulation sim,int seat,int seed,
        Func<BattleState,Func<SourceActualNeutralFrame,SourceActualNeutralFrame>,
            Func<SourcePublicCast,SourcePublicCast>?,BattleState> alter,
        Action<Action> reject,Action<bool,string> check,Action<string> label)
    {
        var forward=seat==0?InputBits.Right:InputBits.Left;
        var back=seat==0?InputBits.Left:InputBits.Right;
        FrameInput Keys(int t,InputBits key,InputBits other=0)=>new(t,seat==0?key:other,seat==0?other:key);
        SourceActualNeutralFrame Root(BattleState s,int role)=>s.Fighter(seat^role).SourceActualNeutralHost!.Root;
        SourcePublicCast Cast(BattleState s)=>s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!;
        BattleState Step(BattleState s,InputBits key)=>sim.Step(s,Keys(s.Frame,key)).State;
        BattleState Change(BattleState s,int role,Func<SourceActualNeutralFrame,SourceActualNeutralFrame> change)=>
            alter(s,r=>r.Facing==Root(s,role).Facing?change(r):r,null);

        var origin=sim.CreatePublicOpeningStart(-60,60,seed);
        while(Cast(origin).Chain!.Interlude!.Return<0)
        {
            int t=origin.Frame;
            check(t<920,"missing original return");
            origin=sim.Step(origin,Keys(t,HitFunded.Input("over",0,t,forward,back),
                HitFunded.Input("over",1,t,back,forward))).State;
        }
        var wait=origin;
        var paths=new List<BattleState[]>();
        // Branch once at every neutral scan. Only the frozen test key
        // programs determine when a branch is expected; no trace is read.
        var pending=new HashSet<string>{"edge-516","early","over","late","edge-520"};
        int count=pending.Count;
        while(pending.Count>0)
        {
            check(wait.Frame<920,"incomplete physical programs");
            label($"first edge at {wait.Frame} seat {seat}");
            var route=pending.SingleOrDefault(name=>HitFunded.Input(name,0,wait.Frame,forward,back)==forward);
            if(route!=null)
            {
                pending.Remove(route);
                var first=Step(wait,forward);
                var second=Step(first,back);
                var third=Step(second,forward);
                var start=Step(third,InputBits.LightPunch);
                check(Root(start,0) is {State:2000,Power:15} && Cast(start).Press==third.Frame,"funded choice");
                paths.Add([wait,first,second,third,start]);
            }
            else reject(()=>Step(wait,forward));
            if(pending.Count>0)wait=Step(wait,0);
        }
        reject(()=>Step(wait,0));
        check(paths.Count==count,"missing path");
        for(int i=1;i<paths.Count;i++)
        {
            var at=paths[i][1];
            var adjacent=paths[i-1][2];
            var donor=Root(adjacent,0);
            check(at.Frame==adjacent.Frame && donor.Animation!=Root(at,0).Animation,"cross-route setup");
            label($"walk AIR from adjacent prefix at {at.Frame} seat {seat}");
            reject(()=>Step(Change(at,0,r=>r with{Animation=donor.Animation}),back));
        }
        foreach(var path in paths)
        {
            label($"state, power or sequence at {path[3].Frame} seat {seat}");
            reject(()=>Step(Change(path[0],0,r=>r with{PreviousState=20}),forward));
            reject(()=>Step(Change(path[1],0,r=>r with{PreviousState=200}),back));
            reject(()=>Step(Change(path[2],0,r=>r with{AirTime=r.AirTime+1}),forward));
            reject(()=>Step(Change(path[0],1,r=>r with{Hit=null}),forward));
            reject(()=>Step(Change(path[0],1,r=>r with{Hit=r.Hit! with{Paid=false}}),forward));
            reject(()=>Step(Change(path[0],1,r=>r with{Hit=r.Hit! with{
                Clock=r.Hit.Clock with{Shake=1}}}),forward));
            reject(()=>Step(Change(path[3],0,r=>r with{Power=999}),InputBits.LightPunch));
            reject(()=>Step(alter(path[3],r=>r,c=>c with{Chain=c.Chain! with{
                Interlude=c.Chain.Interlude! with{Return=-1}}}),InputBits.LightPunch));
            reject(()=>Step(alter(path[3],r=>r,c=>c with{Chain=c.Chain! with{
                Interlude=c.Chain.Interlude! with{Fresh=-1}}}),InputBits.LightPunch));
            reject(()=>Step(path[0],back));
            reject(()=>Step(path[1],forward));
            reject(()=>Step(path[2],InputBits.LightPunch));
            reject(()=>Step(path[3],0));
            reject(()=>Step(path[3],forward|InputBits.LightPunch));
            reject(()=>sim.Step(path[3],Keys(path[3].Frame,InputBits.LightPunch,forward)));
        }

        // Same match time and identical HP/meter. Swap the entire receiver
        // or the disabled-slot count across two real pauses, then re-seal.
        var early=Step(Step(paths[0][4],0),0);
        var later=Step(paths[1][4],0);
        check(early.Frame==later.Frame && Root(early,1).Hit!.Clock!=Root(later,1).Hit!.Clock,
            "distinct active slots");
        foreach(var (state,other) in new[]{(early,later),(later,early)})
        {
            label($"foreign reaction at {state.Frame} seat {seat}");
            reject(()=>Step(Change(state,1,_=>Root(other,1)),0));
            reject(()=>Step(alter(state,r=>r,c=>c with{Chain=c.Chain! with{
                Funding=Cast(other).Chain!.Funding}}),0));
            reject(()=>Step(alter(state,r=>r,c=>c with{Pause=Cast(other).Pause,
                MoveTime=Cast(other).MoveTime}),0));
        }
        // Full admission must stop at the second paid helper.
        var finish=paths[0][4];
        while(Cast(finish).Chain!.Ready<0)
        {
            check(finish.Frame<920,"second helper never retired");
            finish=Step(finish,0);
        }
        label($"third command at {finish.Frame} seat {seat}");
        check(Cast(finish).Chain!.LastId==59 && Root(finish,0).Power==15 &&
            Root(finish,1).PrecedingHelper is {ActorId:59,Earlier.ActorId:58,FundingHit.Paid:true},
            "payment chronology");
        reject(()=>Step(finish,forward));
        reject(()=>Step(Change(finish,0,r=>r with{Power=1000}),forward));
        Console.WriteLine($"seat={seat} funded={paths.Count} recovered={finish.Frame}");
    }
}
