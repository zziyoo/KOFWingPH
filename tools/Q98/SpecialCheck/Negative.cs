using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class Negative
{
    // As in Q74 SessionCheck, construct a consistent pair checksum so the
    // mutants exercise the actual snapshot and host invariants. Keep the
    // projected freeze clock in sync with the root for the pause test.
    private static BattleState Fixture(BattleState state,int seat,SourceActualNeutralHostState changed)
    {
        SourceActualNeutralHostState Bare(int i)
        {
            var h=i==seat?changed:state.Fighter(i).SourceActualNeutralHost!;
            return h with{OwnedRound=h.OwnedRound! with{PairDigest=""}};
        }
        var rng=state.SourceRandom!.Value;
        var digest=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new{One=Bare(0),Two=Bare(1),rng})));
        FighterState Actor(int i)
        {
            var h=Bare(i);
            return state.Fighter(i) with{
                HitstopRemainingFrames=h.Root.ContactFreeze,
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

    // Explicitly deny the opposite owner's unlinked quarter-circle-back.
    // Its positive body needs a different transfer and global pause clock.
    internal static int CheckReverseMotion(BattleSimulation host,BattleState before,int z,bool withPause=false)
    {
        FrameInput Zero(int frame,InputBits buttons)=>new(frame,z==0?buttons:0,z==1?buttons:0);
        var down=host.Step(before,Zero(before.Frame,InputBits.Down)).State;
        var back=z==0?InputBits.Left:InputBits.Right;
        var input=Zero(down.Frame,InputBits.Down|back);
        // Only the newer parser links DB after D. Repeating DB instead of
        // the required B is still outside its proved motion subset.
        if(withPause)
        {
            down=host.Step(down,input).State;
            input=Zero(down.Frame,InputBits.Down|back);
        }
        var saved=BattleCheckpoint.Write(down);
        Reject(()=>host.Step(down,input),"opposite owner motion");
        Reject(()=>host.Step(BattleCheckpoint.Read(saved),input),"restored opposite owner motion");
        if(!saved.SequenceEqual(BattleCheckpoint.Write(down)))
            throw new InvalidDataException("Rejected input mutated the command buffer.");
        return 2;
    }

    internal static int Check(BattleSimulation host,BattleState state,int z,FrameInput input)
    {
        int count=0;
        var fixtureOk=new bool[2];
        void Wrong(int seat,Func<SourceSpecialBank,SourceSpecialBank> corrupt,string label)
        {
            var h=state.Fighter(seat).SourceActualNeutralHost!;
            var d=h.OwnedRound!;
            var m=d.Match!;
            if(!fixtureOk[seat])
            {
                host.Step(Fixture(state,seat,h),input);
                fixtureOk[seat]=true;
            }
            var changed=h with{OwnedRound=d with{Match=m with{Special=corrupt(m.Special!)}}};
            Reject(()=>host.Step(Fixture(state,seat,changed),input),label);
            count++;
        }
        int k=1-z;
        var a=state.Fighter(k).SourceActualNeutralHost!;
        var t=state.Fighter(z).SourceActualNeutralHost!;
        var bank=a.OwnedRound!.Match!.Special!;
        if(bank.Command.Progress==2)
        {
            Wrong(k,b=>b with{Command=b.Command with{Started=b.Command.Started-1}},"stale direction");
            Wrong(k,b=>b with{Command=b.Command with{Raw=InputBits.Down}},"changed diagonal");
        }
        if(bank.Command.Recognized&&bank.Command.Edge==state.Frame-1)
        {
            Wrong(k,b=>b with{Command=b.Command with{Buffer=b.Command.Buffer+1}},"extra buffer tick");
            Wrong(k,b=>b with{Command=b.Command with{Edge=-1}},"unfunded motion");
        }
        if(bank.Attack is not {} attack)return count;
        void Attack(SourceSpecialAttack bad,string label)=>Wrong(k,b=>b with{Attack=bad},label);
        if(attack.Entry+1==state.Frame)
        {
            Attack(attack with{Entry=attack.Entry-1},"entry time");
            Attack(attack with{Available=true},"HitDef before activation");
            Wrong(k,b=>b with{AllImmune=0},"missing immunity");
        }
        if(attack.Contacts.Count>0&&attack.Contacts[^1].Frame==state.Frame-1)
        {
            var last=attack.Contacts[^1];
            Attack(attack with{Contacts=[..attack.Contacts,last]},"duplicate authorization");
            Attack(attack with{Available=true},"spent HitDef");
            Attack(attack with{Activated=attack.Activated-1},"activation drift");
            Wrong(k,b=>b with{Relation=null},"missing target");
            Wrong(k,b=>b with{Relation=b.Relation! with{Target=b.Relation.Target with{RoundSerial=2}}},"stale target");
            if(last.Guarded)Wrong(z,b=>b with{GuardSite=0},"missing guard receipt");
        }
        if(t.Root.State==1013&&t.Root.Time is 0 or 1 or 89)
        {
            Wrong(z,b=>b with{StateOwner=z},"wrong state owner");
            Wrong(z,b=>b with{AirOwner=1-b.AirOwner},"wrong AIR authority");
            Wrong(z,b=>b with{BindX=b.BindX+1},"binding offset");
            Wrong(z,b=>b with{Bound=!b.Bound},"binding duration");
            Wrong(z,b=>b with{Hit=b.Hit+1},"hit timer");
            Attack(attack with{HitAdd=attack.HitAdd+1},"hit count");
            Attack(attack with{Released=state.Frame-1},"early release");
        }
        if(t.Root.State==5100&&t.Root.Time==1)
        {
            Attack(attack with{Released=-1},"missing payment");
            Attack(attack with{Released=attack.Released-1},"release time");
            Wrong(z,b=>b with{Recovery=b.Recovery! with{OriginX=0}},"landing origin");
            Wrong(z,b=>b with{Recovery=b.Recovery! with{DownTime=0}},"lost down timer");
            Reject(()=>host.Step(state,new(state.Frame,z==0?InputBits.LightPunch:0,z==1?InputBits.LightPunch:0)),"quick recovery");
            count++;
        }
        if(attack.Explod==state.Frame-1)
            Attack(attack with{Explod=-1},"missing effect");
        if(t.Root.State==5120&&t.Root.Time==1)
        {
            Wrong(k,b=>b with{Relation=new(new(k,0,0,k),new(z,0,0,z),attack.Entry)},"revived target");
            Wrong(z,b=>b with{Recovery=b.Recovery! with{FallCount=1}},"fall defense after get-up");
        }
        return count;
    }
}
