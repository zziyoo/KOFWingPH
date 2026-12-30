using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class HitFunded
{
    private static int Press(string route)=>route switch
    {
        "edge-516"=>516,"early"=>517,"over"=>518,"late"=>519,"edge-520"=>520,
        _=>throw new ArgumentException("Unknown funded input.")
    };

    internal static InputBits Input(string route,int role,int t,InputBits forward,InputBits back)
    {
        if(role==1 || t<=494)
            return role==0 && t is 436 or 437?forward:WhiffRecast.Input("saved",role,t,forward,back);
        return (t-Press(route)) switch
        {
            -3 or -1=>forward,-2=>back,0=>InputBits.LightPunch,_=>0
        };
    }

    internal static int Observe(string route,int seat,BattleState before,BattleStepResult step,
        IEnumerable<string> buffers,IEnumerable<string> reads,IEnumerable<string> body,
        IEnumerable<string> air,IEnumerable<string> pushes,Action<bool,string> check)
    {
        int t=before.Frame;
        int press=Press(route);
        int exit=press<518?550:518;
        int archive=Math.Max(press,exit);
        var owner=step.State.Fighter(seat).SourceActualNeutralHost!;
        var target=step.State.Fighter(1-seat).SourceActualNeutralHost!;
        var cast=owner.PublicRound!.Cast!;
        var chain=cast.Chain!;
        var flow=chain.Funding!;
        var h=chain.Interlude!;
        string x=$"{56+seat}/x",special=$"{56+seat}/Orochinagi";
        string[] cmds=t==198 || t==press?[x,special]:t==494?[x]:[];
        check(buffers.SequenceEqual(cmds) && reads.SequenceEqual(cmds.Length==0?[]:[cmds[^1],cmds[^1]]),
            "fresh command or candidate order");
        float X(int i)=>BitConverter.UInt32BitsToSingle(before.Fighter(i).SourceActualNeutralHost!.Root.PositionX);
        check(body.SequenceEqual(t==494?[$"{56+seat}/{(int)(X(1)-X(0)-34)}"]:Array.Empty<string>()),
            "body distance");
        if(flow.Window is {} w)
        {
            int age=t-press;
            check(w.Exit==(t>=exit?exit:-1) && w.Skipped==(press<518?Math.Clamp(age,0,32):0),
                "receiver slot history");
            if(age is >=0 and <=33)
            {
                check(owner.Root is {State:2000,PreviousState:0} && owner.Root.Time==age+1 &&
                    owner.Root.AirTime==age+1 && cast.Pause==(age==0?0:33-age) &&
                    cast.Buffer==(age==0?-33:32) && cast.MoveTime==Math.Max(0,32-age),"cast clock");
                if(t<exit)
                    check(target.Root.Time==press-506+(age==33?1:0) &&
                        target.Root is {State:5001,PreviousState:5000,Animation:5005,
                        Hit:{Paid:true,Clock.Reaction.TerminalRequested:false}} &&
                        target.Root.Signals!.TargetedBySeat==seat && owner.Root.Signals!.TargetSeat==1-seat &&
                        owner.Root.PrecedingHelper==chain.Earlier && target.Root.PrecedingHelper==chain.Earlier,
                        "interrupted receiver lost its live targets");
                else
                    check(target.Root is {State:0,PreviousState:5001,Hit:null,Signals:null} &&
                        target.Root.Time==1+Math.Max(0,press-exit)+(age==33 && exit<=press?1:0),
                        "early, late or repeated receiver exit");
            }
        }
        if(t>=494)
        {
            check(h.FirstPress==198 && h.LastWalk==437 && h.Back==481 && h.Turn==493 && h.Miss==-1 &&
                flow.Normal==494 && h.Attack is {EntryFrame:494,ActivatedFrame:494,HitDefSite:18,HitDefActive:true} &&
                h.Return==(t>=510?510:-1) && h.Fresh==(t>=press-3?press-3:-1) && chain.Attempt==null,
                "normal history");
            check(owner.Root.Power==(t<497?999:t<press?1015:15) &&
                target.Root.Power==(t<497?150:t<press+51?163:313) &&
                step.State.Fighter(1-seat).Health==(t<497?950:t<press+51?927:677),"payment persistence");
            check(chain.Ready==(t<press?494:t<press+187?-1:press+187) &&
                (t<press?cast.Contact is {ActorId:58,Paid:true} && cast.Press==198 && chain.Earlier==null:
                 cast.Press==press && chain.Earlier is {ActorId:58,Born:246,PaidFrame:249,RetiredFrame:298,
                    ReturnFrame:385,OwnerPower:999,Payment.Paid:true} && chain.LastId==(t<press+48?58:59) &&
                 (t<press+50?cast.Contact==null:cast.Contact is {ActorId:59} next &&
                    next.Boundary.Frame==press+50 && next.Paid==(t>=press+51))),"child identity or handoff");
            if(t==exit)check(before.Fighter(1-seat).SourceActualNeutralHost!.Root.State==5001 &&
                target.Root is {State:0,Time:1,PreviousState:5001} && (press!=518 || owner.Root is {State:2000,Time:1}),
                "same-slot terminal response");
            if(t>=press+187)check(owner.Root.PrecedingHelper==target.Root.PrecedingHelper &&
                owner.Root.PrecedingHelper is {ActorId:59,OwnerPower:15} epoch &&
                    epoch.Born==press+48 && epoch.PaidFrame==press+51 && epoch.RetiredFrame==press+100 &&
                    epoch.ReturnFrame==press+187 && epoch.FundingHit==flow.Receipt &&
                    epoch.Earlier==chain.Earlier,"terminal ledger");
        }
        bool retired=t>exit && t<press;
        check(retired ? owner.Root.Session is [var prior] && target.Root.Session is [var receipt] &&
              prior==receipt && prior.Clock.Reaction.TerminalRequested &&
              target.Root is {State:0,Time:2,PreviousState:5001,Hit:null}
            : owner.Root.Session==null && target.Root.Session==null,"standing ledger");
        var hit=target.Root.Hit??flow.Receipt??target.Root.Session?.SingleOrDefault();
        check((t<496?hit==null:hit is {Boundary.Frame:496,Damage:23,AttackPower:16,ReceivePower:13} &&
               hit.Paid==(t>=497)) && (flow.Receipt!=null)==(t>=archive) &&
               (target.Root.Hit!=null)==(t>=496 && !retired && t<archive),"ground hit lifetime");
        uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
        string[] contact=hit?.Boundary is {} c && t==c.Frame?
            [$"{56+c.Attacker}/{56+c.Defender}/{Bits(c.OverlapX):x8}/{Bits(c.OverlapY):x8}"]:[];
        check(air.SequenceEqual(contact),"ordinary attack overlap");
        var left=step.State.Fighter(0).SourceActualNeutralHost!.Root;
        var right=step.State.Fighter(1).SourceActualNeutralHost!.Root;
        string[] displacement=h.Push is {} p?
            [$"56/57/{p.Left:x8}/{p.Right:x8}/{p.Overlap:x8}/{left.PositionX:x8}/{right.PositionX:x8}/0.5/0.5/100/100"]:[];
        check(pushes.SequenceEqual(displacement),"parent push");
        int id=t*BattleEvent.MaxEventsPerFrame;
        check(step.Events.All(e=>e.EventId==id++),"event order");
        return displacement.Length;
    }

    internal static void PauseNegatives(string route,int seat,BattleState state,BattleSimulation sim,
        Action<Action> reject,Action<Func<SourcePublicCast,SourcePublicCast>> edit,
        Action<Func<SourceActualNeutralFrame,SourceActualNeutralFrame>> change)
    {
        int t=state.Frame;
        int press=Press(route);
        int age=t-press;
        var f=seat==0?InputBits.Right:InputBits.Left;
        void RejectKey(InputBits key,InputBits other=0)=>reject(()=>sim.Step(state,
            new(t,seat==0?key:other,seat==0?other:key)));
        void Patch(Func<SourceHitFunding,SourceHitFunding> patch)=>edit(c=>c with{
            Chain=c.Chain! with{Funding=patch(c.Chain.Funding!)}});
        void Clock(Func<SourceFundingWindow,SourceFundingWindow> patch)=>
            Patch(p=>p with{Window=patch(p.Window!)});
        void Receiver(Func<SourceActualNeutralFrame,SourceActualNeutralFrame> patch)=>
            change(r=>r.Facing==(seat==0?-1:1)?patch(r):r);
        bool extended=state.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!.Chain!.Funding!.Window!.ContinueSlots;
        if(t==(extended?512:513))RejectKey(f);
        if(t is 497 or 498)Receiver(r=>r with{Hit=r.Hit! with{Paid=!r.Hit.Paid}});
        if(t==press-3 && press==(extended?520:519))RejectKey(0);
        if(age==-2)RejectKey(f);
        if(age==-1)RejectKey(InputBits.LightPunch);
        if(age==0)
        {
            RejectKey(0);
            RejectKey(InputBits.LightPunch,f);
            edit(c=>c with{Contact=c.Contact! with{Paid=false}});
            change(r=>r.State==20?r with{Power=999}:r);
            if(route=="edge-520")
            {
                Receiver(r=>r with{Session=null});
                Receiver(r=>r with{Session=[r.Session![0] with{Paid=false}]});
                change(r=>r with{Session=[r.Session![0],r.Session[0]]});
                change(r=>r with{Session=[r.Session![0] with{AttackPower=0}]});
                Receiver(r=>r with{Time=r.Time-1,AirTime=r.AirTime-1});
                Receiver(r=>r with{PositionX=r.PositionX^1});
                Clock(w=>w with{Exit=w.Exit+1});
            }
            else Receiver(r=>r with{Hit=r.Hit! with{Paid=false}});
        }
        if(extended && age is 1 or 33 or 34)
        {
            Clock(w=>w with{ContinueSlots=false});
            change(r=>r.State==2000?r with{Power=r.Power+1000}:r);
            Receiver(r=>r with{Power=r.Power-13});
            if(age==34 && route=="edge-516")
            {
                Clock(w=>w with{Skipped=w.Skipped+1});
                Receiver(r=>r with{Hit=r.Hit! with{Clock=r.Hit.Clock with{
                    ActiveTicks=r.Hit.Clock.ActiveTicks-1}}});
            }
        }
        if(age is 1 or 2 or 17 or 33 or 34)
        {
            RejectKey(InputBits.LightPunch);
            RejectKey(0,InputBits.LightPunch);
            edit(c=>c with{Pause=c.Pause==32?31:c.Pause+1});
            edit(c=>c with{MoveTime=c.MoveTime==32?31:c.MoveTime+1});
            edit(c=>c with{Buffer=c.Buffer==32?-33:32});
            Clock(w=>w with{Skipped=w.Skipped+1});
            Clock(w=>w with{Exit=w.Exit<0?t-1:w.Exit-1});
            Patch(p=>p with{Window=null});
            Receiver(r=>r with{PositionX=r.PositionX^1});
            Receiver(r=>r with{Time=r.Time+1,AirTime=r.AirTime+1});
            if(press<518 && t<=550)
            {
                Receiver(r=>r with{Hit=null});
                Receiver(r=>r with{Signals=r.Signals! with{TargetedBySeat=-1}});
                Receiver(r=>r with{Hit=r.Hit! with{Clock=r.Hit.Clock with{
                    ActiveTicks=r.Hit.Clock.ActiveTicks+1}}});
                Receiver(r=>r with{State=0,PreviousState=5001,Animation=0,Time=1,AirTime=1});
            }
        }
        if(age==(press==516?35:34) || age is 51 or 52 or 188)
        {
            edit(c=>c with{Chain=c.Chain! with{Earlier=c.Chain.Earlier! with{PaidFrame=250}}});
            Patch(p=>p with{Receipt=p.Receipt! with{Paid=false}});
            Patch(p=>p with{Receipt=p.Receipt! with{Boundary=p.Receipt.Boundary with{Frame=497}}});
            Clock(w=>w with{Skipped=w.Skipped+1,Exit=w.Exit+1});
        }
        if(age is 51 or 52)
        {
            edit(c=>c with{Contact=c.Contact! with{Paid=!c.Contact.Paid}});
            edit(c=>c with{Contact=c.Contact! with{Boundary=c.Contact.Boundary with{Frame=press+49}}});
        }
        if(age==188)change(r=>r with{PrecedingHelper=r.PrecedingHelper! with{FundingHit=null}});
    }

    internal static void Negatives(int seat,BattleState state,BattleSimulation sim,Action<Action> reject,
        Action<Func<SourcePublicCast,SourcePublicCast>> edit,Action<Func<SourceActualNeutralFrame,SourceActualNeutralFrame>> change)
    {
        int t=state.Frame;
        var f=seat==0?InputBits.Right:InputBits.Left;
        var b=seat==0?InputBits.Left:InputBits.Right;
        void Deny(InputBits key,InputBits peer=0)=>reject(()=>sim.Step(state,new(t,seat==0?key:peer,seat==0?peer:key)));
        void Chain(Func<SourceRecast,SourceRecast> patch)=>edit(c=>c with{Chain=patch(c.Chain!)});
        void History(Func<SourceWhiffRecast,SourceWhiffRecast> patch)=>Chain(c=>c with{Interlude=patch(c.Interlude!)});
        void AlterHit(Func<SourceActualHit,SourceActualHit> patch)=>Chain(c=>c with{
            Funding=c.Funding! with{Receipt=patch(c.Funding.Receipt!)}});
        if(t==437)Deny(0,b);
        if(t==438 || t==480)Deny(f,b);
        if(t==494){Deny(0);Deny(f|InputBits.LightPunch);}
        if(t is 497 or 498)change(r=>r.Hit==null?r:r with{Hit=r.Hit with{Paid=!r.Hit.Paid}});
        if(t==510){History(h=>h with{Return=t-1});Deny(f);}
        if(t==514)Deny(f);
        if(t==515)Deny(0);
        if(t==516)
        {
            Deny(f);
            change(r=>r.State==20?r with{VelocityX=r.VelocityX^1}:r);
            History(h=>h with{Fresh=-1});
        }
        if(t==517)Deny(InputBits.LightPunch);
        if(t==518)
        {
            Deny(0);Deny(InputBits.HeavyPunch);Deny(InputBits.LightPunch,b);
            edit(c=>c with{StartPower=2000});
            edit(c=>c with{Contact=c.Contact! with{Paid=false}});
            Chain(c=>c with{Ready=c.Ready-1});
            History(h=>h with{LastWalk=h.LastWalk-1});
            History(h=>h with{Miss=494});
            change(r=>r.State==20?r with{Power=999}:r);
        }
        if(t is 519 or 569 or 706)
        {
            Deny(InputBits.LightPunch);
            AlterHit(h=>h with{Paid=false});
            AlterHit(h=>h with{AttackPower=h.AttackPower-1});
            AlterHit(h=>h with{ReceivePower=h.ReceivePower+1});
            AlterHit(h=>h with{Boundary=h.Boundary with{Frame=h.Boundary.Frame+1}});
            AlterHit(h=>h with{Origin=h.Origin! with{ReceiverX=h.Origin.ReceiverX^1}});
            Chain(c=>c with{Earlier=c.Earlier! with{OwnerPower=1000}});
            Chain(c=>c with{Funding=null});
            History(h=>h with{Fresh=h.Fresh-1});
            edit(c=>c with{Turn=c.Turn-1});
        }
        if(t==567)
        {
            Chain(c=>c with{LastId=58});
            edit(c=>c with{Helper=c.Helper! with{X=c.Helper.X^1}});
        }
        if(t is 569 or 570)edit(c=>c with{Contact=c.Contact! with{Paid=!c.Contact.Paid}});
        if(t==572)History(h=>h with{Push=h.Push! with{Overlap=0}});
        if(t==706)change(r=>r with{PrecedingHelper=r.PrecedingHelper! with{FundingHit=null}});
    }
}
