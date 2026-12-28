using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class Negative
{
    // Recompute the normal pair checksum after editing the two receipts.
    // Keep fighter health consistent with the ledger, including the double
    // debit test. Global clock mutations must agree on both seats.
    private static BattleState Fixture(BattleState state,int z,SourceOwnedRound owner,SourceOwnedRound peer)
    {
        SourceActualNeutralHostState Bare(int seat)
        {
            var h=state.Fighter(seat).SourceActualNeutralHost!;
            return h with{OwnedRound=(seat==z?owner:peer) with{PairDigest=""}};
        }
        var rng=state.SourceRandom!.Value;
        var digest=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new{One=Bare(0),Two=Bare(1),rng})));
        FighterState Actor(int seat)
        {
            var h=Bare(seat);
            var fighter=state.Fighter(seat);
            return fighter with{Health=fighter.MaxHealth-h.OwnedRound!.Damage,
                SourceActualNeutralHost=h with{OwnedRound=h.OwnedRound! with{PairDigest=digest}}};
        }
        return new BattleState(state.Frame,[Actor(0),Actor(1)],state.StateVersion,state.Round){SourceRandom=rng};
    }

    internal static void Reject(Action run,string label)
    {
        try{run();}
        catch(Exception e)when(e is ArgumentException or InvalidOperationException or InvalidDataException)
        {
            return;
        }
        throw new InvalidDataException($"Accepted invalid {label}.");
    }

    internal static int Check(BattleSimulation host,BattleState state,int z,FrameInput input)
    {
        int k=1-z;
        var a=state.Fighter(z).SourceActualNeutralHost!;
        var t=state.Fighter(k).SourceActualNeutralHost!;
        var owner=a.OwnedRound!;
        var peer=t.OwnedRound!;
        var x=owner.Match!;
        var y=peer.Match!;
        var cast=x.Capture!;
        var victim=y.Capture!;
        var b=x.Special!;
        var target=y.Special!;

        int count=0;
        void Wrong(SourceOwnedRound one,SourceOwnedRound two,string label)
        {
            // Exercise an unchanged, re-signed positive control first.
            if(count==0)host.Step(Fixture(state,z,owner,peer),input);
            Reject(()=>host.Step(Fixture(state,z,one,two),input),label);
            count++;
        }
        SourceOwnedRound Payment(SourceCaptureReceipt r)=>
            owner with{Match=x with{Capture=cast with{Receipt=r}}};
        void Receipt(SourceCaptureReceipt r,string label)=>Wrong(Payment(r),peer,label);
        void Victim(SourceCaptureFrame v,string label)=>Wrong(owner,peer with{Match=y with{Capture=v}},label);
        void Bank(SourceSpecialBank v,string label)=>Wrong(owner,peer with{Match=y with{Special=v}},label);
        void Target(SourceTargetRelation? link,string label)=>
            Wrong(owner with{Match=x with{Special=b with{Relation=link}}},peer,label);
        void Pause(SourceGlobalPause p,string label)
        {
            var clock=x.Clock with{Pause=p};
            Wrong(owner with{Match=x with{Clock=clock}},peer with{Match=y with{Clock=clock}},label);
        }

        void Cast(SourceCaptureFrame c,string label)=>Wrong(owner with{Match=x with{Capture=c}},peer,label);
        if(cast.Input.Progress>0)
        {
            Cast(cast with{Input=cast.Input with{Start=cast.Input.Start-1}},"stale motion prefix");
            if(cast.Input.Progress==3)
            {
                FrameInput invalid=z==0?new(input.Frame,InputBits.HeavyPunch,0):new(input.Frame,0,InputBits.HeavyPunch);
                Reject(()=>host.Step(state,invalid),"unlinked final button");
                count++;
            }
        }
        if(cast.Receipt is not {} receipt)return count;
        int action=state.Frame-1;
        if(receipt.Entry==action)
        {
            Cast(cast with{Input=cast.Input with{Buffer=cast.Input.Buffer-1}},"unsupported buffer duration");
            Receipt(receipt with{Entry=receipt.Entry-1},"entry time");
            Receipt(receipt with{Acquired=action},"unfunded target");
            Victim(victim with{Receipt=receipt},"receiver claiming the throw");
        }
        if(receipt.Acquired==action)
        {
            Receipt(receipt with{Activation=-1},"unactivated acquisition");
            Target(null,"missing target on acquisition");
            var link=b.Relation??throw new InvalidDataException("Acquisition lost its target.");
            Target(link with{Target=link.Target with{RoundSerial=link.Target.RoundSerial+1}},"stale target");
            Target(link with{Attacker=link.Target,Target=link.Attacker},"reversed target");
            Bank(target with{StateOwner=k},"missing borrowed state");
            Bank(target with{AirOwner=z},"premature borrowed AIR");
        }
        if(t.Root.State==1502&&t.Root.Time==1)
        {
            Bank(target with{StateOwner=k},"unowned captured body");
            Bank(target with{AirOwner=k},"wrong ChangeAnim2 owner");
            Bank(target with{Bound=false},"missing bind");
            Bank(target with{BindX=target.BindX+1},"bind offset");
            Victim(victim with{BorrowedTicks=victim.BorrowedTicks+1},"extra skipped global");
        }
        if(receipt.Paid==action)
        {
            if(receipt.Damage<=0)throw new InvalidDataException("Payment without positive damage.");
            Receipt(receipt with{Paid=-1,Damage=0},"cleared payment on a debited target");
            Receipt(receipt with{Paid=receipt.Paid-1},"shifted payment");
            Wrong(owner,peer with{Damage=peer.Damage+receipt.Damage},"duplicate debit");
            Wrong(Payment(receipt with{Damage=2*receipt.Damage}),
                peer with{Damage=peer.Damage+receipt.Damage},"duplicate debit with matching receipt");
            Target(null,"lost target after payment");
        }
        if(receipt.Released==action)
        {
            Receipt(receipt with{Released=-1},"missing flight handoff");
            Bank(target with{StateOwner=k},"premature SelfState");
            Bank(target with{AirOwner=z},"flight using thrower's AIR");
            Target(null,"flight detached from target");
        }
        // A request is pending for one commit before the frozen phase.
        // A forged duration must be detected even with both clocks changed.
        if(x.Clock.Pause is {} p&&p.Requests>0)
        {
            if(p.Buffer<0)
            {
                Pause(p with{Buffer=0},"lost pending pause");
                Pause(p with{Issuer=1-p.Issuer},"foreign pause issuer");
                Pause(p with{Requests=p.Requests+1},"duplicated pause request");
                Pause(p with{Background=!p.Background},"pause background drift");
            }
            if(p.Remaining>0&&p.Remaining==p.Buffer)
            {
                Cast(cast with{HelperAllowance=cast.HelperAllowance+1},"lost helper action");
                Bank(target with{PositionY=target.PositionY+1},"flight drift during pause");
                Pause(p with{Remaining=p.Remaining-1},"shortened global pause");
                Pause(p with{Frozen=p.Frozen+1},"duplicated frozen tick");
                Victim(victim with{BorrowedTicks=victim.BorrowedTicks+1},"borrowed action during global pause");
                Target(null,"target lost during pause");
            }
        }
        if(t.Root.State==5100&&t.Root.Time==1)
        {
            var live=target.Recovery??throw new InvalidDataException("Missing receiver clock.");
            Victim(victim with{Landing=-1},"lost landing");
            Victim(victim with{Landing=victim.Landing-1},"early landing");
            Bank(target with{StateOwner=z},"borrowed owner after SelfState");
            Bank(target with{AirOwner=z},"borrowed landing AIR");
            Bank(target with{Recovery=live with{DownTime=0}},"lost down timer");
            Bank(target with{Recovery=live with{GroundSpeed=live.GroundSpeed+1}},"forged impact speed");
            Receipt(receipt with{Paid=-1,Damage=0},"reusable payment after landing");
            Target(null,"lost target before get-up");
        }
        if(t.Root.State==5101&&t.Root.Time==1)
            Bank(target with{Recovery=target.Recovery! with{VelocityY=0}},"motionless bounce");
        if(t.Root.State==5110&&t.Root.Time==1)
            Bank(target with{Recovery=target.Recovery! with{ActiveTicks=1}},"second ground impact as first");
        if(t.Root.State==5120&&t.Root.Time==1)
        {
            Target(new(new(z,0,0,z,RoundSerial:x.Clock.Number),new(k,0,0,k,RoundSerial:x.Clock.Number),
                receipt.Acquired),"target revived on get-up");
            Bank(target with{Recovery=target.Recovery! with{FallCount=1}},"retained fall count");
            Victim(victim with{FallDefense=BitConverter.SingleToUInt32Bits(1.6f)},"retained fall defense");
        }
        if(t.Root is {State:0,PreviousState:5120,Time:1})
        {
            Victim(victim with{ThrowImmune=0},"lost throw protection");
            Bank(target with{AllImmune=0},"lost full protection");
        }
        return count;
    }
}
