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
    internal static BattleState Fixture(BattleState state,int seat,SourceActualNeutralHostState changed)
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

    internal static int Check(BattleSimulation sim,BattleState start,int z,bool zeroAttack,
        string key,int gap,string guard,BattleState after)
    {
        bool standing=gap==70&&guard=="none"&&key=="a";
        bool low=gap==70&&guard=="none"&&key=="dx";
        bool block=gap==40&&guard=="high"&&key=="y";
        if(!standing&&!low&&!block)return 0;
        int seat=zeroAttack?z:1-z;
        var h=after.Fighter(seat).SourceActualNeutralHost!;
        var d=h.OwnedRound!;
        var m=d.Match!;
        var bank=m.Normals!;
        var f=h.Root;
        var attack=f.Attack;
        if(attack==null)return 0;
        int rejected=0;
        string Context(string reason)=>
            $"{reason} seat={seat} owner={(zeroAttack?"owned":"peer")} key={key} gap={gap} guard={guard} frame={after.Frame}";
        void Reject(Action run,string name)
        {
            try{run();}
            catch(Exception e)when(e is ArgumentException or InvalidOperationException or InvalidDataException)
            {
                rejected++;
                return;
            }
            throw new InvalidDataException("Unexpected acceptance: "+Context(name));
        }

        void InvalidInput(BattleState state,InputBits bits,string name)=>
            Reject(()=>sim.Step(state,new FrameInput(state.Frame,seat==0?bits:0,seat==1?bits:0)),name);
        // Confirm the input and the unmodified checkpoint actually work at
        // this frame, including while the attacker is frozen.
        FrameInput next=FrameInput.Empty(after.Frame);
        bool checkedFixture=false;
        void Wrong(SourceActualNeutralHostState bad,string name)
        {
            if(!checkedFixture)
            {
                sim.Step(Fixture(after,seat,h),next);
                checkedFixture=true;
            }
            Reject(()=>sim.Step(Fixture(after,seat,bad),next),name);
        }
        void WrongBank(SourceNormalBank bad,string name)=>
            Wrong(h with{OwnedRound=d with{Match=m with{Normals=bad}}},name);

        if(after.Frame==start.Frame+1)
        {
            if(standing)
            {
                // At this gap b selects either a foreign receiver state or
                // a multi-HitDef move. Neither has a single-hit contract.
                InvalidInput(start,InputBits.HeavyKick,"unsupported far b");
                if(!zeroAttack)InvalidInput(start,InputBits.HeavyPunch,"multi-HitDef far y");
                InvalidInput(start,InputBits.LightKick|InputBits.HeavyPunch,"unlinked attack chord");
                InvalidInput(start,InputBits.SourceC,"unlinked source command");
                InvalidInput(start,(f.Facing>0?InputBits.Right:InputBits.Left)|InputBits.LightPunch,
                    "unlinked forward attack");
                InvalidInput(after,InputBits.HeavyPunch,"early attack cancel");
                WrongBank(bank with{Button="y"},"wrong attack button");
                WrongBank(bank with{Moves=bank.Crouch},"foreign normal authority");
                Wrong(h with{Root=f with{State=zeroAttack?230:240}},"unlinked attack state");
                Wrong(h with{Root=f with{Attack=attack with{HitDefSite=attack.HitDefSite+1}}},
                    "wrong activation site");
            }
            if(low)
            {
                InvalidInput(start,InputBits.Down|InputBits.HeavyKick,"unlinked crouching sweep");
                WrongBank(bank with{Button=null},"missing low button");
                WrongBank(bank with{Posture=bank.Posture=="C"?"S":"C"},"inverted attack posture");
                Wrong(h with{Root=f with{AirTime=f.AirTime+1}},"advanced attack AIR");
            }
        }
        if(standing&&after.Frame==attack.EntryFrame+2)
            WrongBank(bank with{Button="a"},"repeated button without edge");

        if(d.LastContact==after.Frame-1)
        {
            if(bank.Contacts.Count==0)
                throw new InvalidDataException(Context("Missing normal contact"));
            var list=bank.Contacts.ToArray();
            var receipt=list[^1];
            void Replace(SourceNormalContact entry,string name)=>
                WrongBank(bank with{Contacts=[..list[..^1],entry]},name);
            WrongBank(bank with{Contacts=list[..^1]},"missing strike receipt");
            Replace(receipt with{Frame=receipt.Frame-1},"displaced contact");
            Replace(receipt with{Guarded=!receipt.Guarded},"hit or guard substitution");
            Replace(receipt with{State=receipt.State==400?410:400},"foreign strike receipt");
            Wrong(h with{Root=f with{Attack=attack with{HitDefActive=true}}},"reactivated spent HitDef");
            if(f.ContactFreeze>0)
                Wrong(h with{Root=f with{ContactFreeze=f.ContactFreeze-1}},"shortened attack pause");
        }
        if(low&&d.LastContact==after.Frame-2&&f.ContactFreeze>0)
            Wrong(h with{OwnedRound=d with{Duel=d.Duel! with{AttackPauseTicks=0}}},"missing consumed pause");
        return rejected;
    }
}
