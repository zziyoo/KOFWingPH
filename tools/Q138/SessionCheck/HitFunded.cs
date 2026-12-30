using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class HitFunded
{
    internal static int Observe(int seat,BattleState before,BattleStepResult step,
        IEnumerable<string> buffers,IEnumerable<string> reads,IEnumerable<string> body,
        IEnumerable<string> air,IEnumerable<string> pushes,Action<bool,string> check)
    {
        int t=before.Frame;
        var owner=step.State.Fighter(seat).SourceActualNeutralHost!;
        var target=step.State.Fighter(1-seat).SourceActualNeutralHost!;
        var cast=owner.PublicRound!.Cast!;
        var chain=cast.Chain!;
        var flow=chain.Funding!;
        var h=chain.Interlude!;
        string x=$"{56+seat}/x",special=$"{56+seat}/Orochinagi";
        string[] cmds=t is 198 or 518?[x,special]:t==494?[x]:[];
        check(buffers.SequenceEqual(cmds) && reads.SequenceEqual(cmds.Length==0?[]:[cmds[^1],cmds[^1]]),
            "fresh command or candidate order");
        float X(int i)=>BitConverter.UInt32BitsToSingle(before.Fighter(i).SourceActualNeutralHost!.Root.PositionX);
        check(body.SequenceEqual(t==494?[$"{56+seat}/{(int)(X(1)-X(0)-34)}"]:Array.Empty<string>()),
            "body distance");
        if(t>=494)
        {
            check(h.FirstPress==198 && h.LastWalk==437 && h.Back==481 && h.Turn==493 && h.Miss==-1 &&
                flow.Normal==494 && h.Attack is {EntryFrame:494,ActivatedFrame:494,HitDefSite:18,HitDefActive:true} &&
                h.Return==(t>=510?510:-1) && h.Fresh==(t>=515?515:-1) && chain.Attempt==null,
                "normal history");
            check(owner.Root.Power==(t<497?999:t<518?1015:15) &&
                target.Root.Power==(t<497?150:t<569?163:313) &&
                step.State.Fighter(1-seat).Health==(t<497?950:t<569?927:677),"payment persistence");
            check(chain.Ready==(t<518?494:t<705?-1:705) &&
                (t<518?cast.Contact is {ActorId:58,Paid:true} && cast.Press==198 && chain.Earlier==null:
                 cast.Press==518 && chain.Earlier is {ActorId:58,Born:246,PaidFrame:249,RetiredFrame:298,
                    ReturnFrame:385,OwnerPower:999,Payment.Paid:true} && chain.LastId==(t<566?58:59) &&
                 (t<568?cast.Contact==null:cast.Contact is {ActorId:59} next &&
                    next.Boundary.Frame==568 && next.Paid==(t>=569))),"child identity or handoff");
            if(t==518)check(before.Fighter(1-seat).SourceActualNeutralHost!.Root.State==5001 &&
                target.Root is {State:0,Time:1,PreviousState:5001} && owner.Root is {State:2000,Time:1},
                "same-slot terminal response");
            if(t>=705)check(owner.Root.PrecedingHelper==target.Root.PrecedingHelper &&
                owner.Root.PrecedingHelper is {ActorId:59,Born:566,PaidFrame:569,RetiredFrame:618,
                    ReturnFrame:705,OwnerPower:15} epoch && epoch.FundingHit==flow.Receipt &&
                    epoch.Earlier==chain.Earlier,"terminal ledger");
        }
        var hit=target.Root.Hit??flow.Receipt;
        check((t<496?hit==null:hit is {Boundary.Frame:496,Damage:23,AttackPower:16,ReceivePower:13} &&
               hit.Paid==(t>=497)) && (flow.Receipt!=null)==(t>=518) &&
               (target.Root.Hit!=null)==(t is >=496 and <518),"ground hit lifetime");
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
