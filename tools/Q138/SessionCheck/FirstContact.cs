using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class FirstContact
{
    internal static void Verify(BattleSimulation funded,Func<int,BattleSimulation> whiff,int seat,int seed,
        Func<BattleState,Func<SourceActualNeutralFrame,SourceActualNeutralFrame>,
            Func<SourcePublicCast,SourcePublicCast>?,BattleState> alter,
        Action<Action> reject,Action<bool,string> check,Action<string> label)
    {
        var f=seat==0?InputBits.Right:InputBits.Left;
        var b=seat==0?InputBits.Left:InputBits.Right;
        FrameInput Keys(int t,InputBits x,InputBits y)=>new(t,seat==0?x:y,seat==0?y:x);
        SourcePublicCast Cast(BattleState s)=>s.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!;
        SourceActualNeutralFrame Root(BattleState s,int side)=>s.Fighter(seat^side).SourceActualNeutralHost!.Root;
        var snapshots=new List<(BattleSimulation Sim,BattleState State,FrameInput Keys)>();
        foreach(string name in new[]{"over","stride","saved-low","stride-zero","dry","saved"})
        {
            bool hit=name=="over";
            bool full=name=="saved";
            int stock=hit?1999:full?2000:WhiffFallback.Cases[name].Stock;
            var sim=hit?funded:whiff(stock);
            var state=sim.CreatePublicOpeningStart(-60,60,seed);
            InputBits Sample(int role,int t,InputBits next,InputBits prev)=>hit?
                HitFunded.Input(name,role,t,next,prev):
                full?WhiffRecast.Input(name,role,t,next,prev):WhiffFallback.Input(name,role,t,next,prev);
            FrameInput Input(int t)=>Keys(t,Sample(0,t,f,b),Sample(1,t,b,f));
            while(Cast(state).Recovery!.ReturnFrame<0)
            {
                check(state.Frame<600,"first helper never recovered");
                state=sim.Step(state,Input(state.Frame)).State;
            }
            void Edit(string what,Func<SourcePublicCast,SourcePublicCast> change)
            {
                label($"{name} {what} at {state.Frame} seat {seat}");
                reject(()=>sim.Step(alter(state,r=>r,change),Input(state.Frame)));
            }
            void Change(string what,int role,Func<SourceActualNeutralFrame,SourceActualNeutralFrame> change)
            {
                label($"{name} {what} at {state.Frame} seat {seat}");
                reject(()=>sim.Step(alter(state,r=>r.Facing==Root(state,role).Facing?change(r):r,null),Input(state.Frame)));
            }
            var first=Cast(state);
            check(first.Contact is {ActorId:58,Paid:true} && first.Helper==null &&
                first.Recovery!.RetiredFrame>first.Contact.Boundary.Frame+1 &&
                Root(state,0).Power==stock-1000 && Root(state,1).Power==first.Contact.GivePower,"first epoch");
            Edit("unrelated launch",c=>c with{Recovery=c.Recovery! with{
                Cursor=c.Recovery.Cursor! with{OriginX=c.Recovery.Cursor.OriginX^1}}});
            Edit("stale fall duration",c=>c with{Recovery=c.Recovery! with{FallTime=c.Recovery.FallTime-1}});
            Edit("lost payment",c=>c with{Contact=c.Contact! with{Paid=false}});
            Edit("wrong retirement",c=>c with{Recovery=c.Recovery! with{RetiredFrame=c.Recovery.RetiredFrame-1}});
            Edit("missing child",c=>c with{Chain=c.Chain! with{LastId=57}});
            while(Input(state.Frame).Player1!=InputBits.LightPunch && Input(state.Frame).Player2!=InputBits.LightPunch)
            {
                int t=state.Frame;
                check(t<600,"missing physical X");
                var keys=Input(t);
                if(t is 435 or 436 or 437 or 438)
                {
                    var next=Keys(t,f,b);
                    var release=Keys(t,0,b);
                    bool mayWalk=hit?t<=437:full?t<=435:t<=436 && Root(state,0).State==20;
                    bool mayStop=hit?t>=438:t>=436;
                    label($"{name} physical stop {t} seat {seat}");
                    if(mayWalk)sim.Step(state,next);else reject(()=>sim.Step(state,next));
                    if(mayStop)sim.Step(state,release);else reject(()=>sim.Step(state,release));
                }
                if(t==480)
                {
                    Change("lost accumulated walk",1,r=>r with{Time=r.Time-1});
                    Change("wrong braking age",0,r=>r with{Time=r.Time+1});
                    reject(()=>sim.Step(state,Keys(t,b,b)));
                }
                state=sim.Step(state,keys).State;
            }
            var input=Input(state.Frame);
            snapshots.Add((sim,state,input));
            if(!full)
                Edit("shifted first origin",c=>c with{Chain=c.Chain! with{
                    Interlude=c.Chain.Interlude! with{Approach=c.Chain.Interlude.Approach! with{
                        OwnerX=c.Chain.Interlude.Approach.OwnerX^1}}}});
            Change("misordered brake",1,r=>r with{PreviousState=0});
            Change("missing turn",0,r=>r with{Animation=21});
            Edit("incorrect first release",c=>c with{Chain=c.Chain! with{
                Interlude=c.Chain.Interlude! with{Turn=-1}}});
            reject(()=>sim.Step(state,Keys(state.Frame,f|InputBits.LightPunch,0)));
            var start=sim.Step(state,input).State;
            check(Root(start,0) is {State:200,Time:1} && Root(start,1).Hit==null,"first selection");
            state=start;
            while(Cast(state).Chain!.Interlude!.Return<0)
            {
                check(state.Frame<600,"normal never returned");
                state=sim.Step(state,Input(state.Frame)).State;
            }
            check(Root(state,0).Power==stock-1000+(hit?16:0) && Root(state,1).Power==150+(hit?13:0)
                && (Root(state,1).Hit is {Paid:true})==hit,"first X payment");
            if(hit || full)
            {
                while(Cast(state).Chain!.Earlier==null)
                {
                    check(state.Frame<600,"missing recast");
                    state=sim.Step(state,Input(state.Frame)).State;
                }
                Edit("lost launch after recast",c=>c with{Chain=c.Chain! with{
                    PreviousCursor=c.Chain.PreviousCursor! with{OriginX=c.Chain.PreviousCursor.OriginX^1}}});
            }
        }
        foreach(var (sim,state,input) in snapshots)
        foreach(var (_,other,_) in snapshots.Where(x=>Cast(x.State).StartPower==Cast(state).StartPower && x.State!=state))
        {
            label($"different walk receipt, seat {seat}");
            var donor=Cast(other).Chain!.Interlude!;
            reject(()=>sim.Step(alter(state,r=>r,c=>c with{Chain=c.Chain! with{
                Forward=donor.LastWalk,Interlude=donor}}),input));
        }
        Console.WriteLine($"seat={seat} legal={snapshots.Count} paid=1 missed=5");
    }
}
