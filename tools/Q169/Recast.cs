using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

static class Recast
{
    internal static readonly string[] Routes=["paid","trade","wide","guard","miss"];

    internal static InputBits Input(string route,int role,int t,InputBits fwd,InputBits back)
    {
        if(t<386)return LegacyPlan.Input("repeat",role,t,fwd,back);
        if(route!="miss" && t<386+(route=="wide"?(role==0?46:27):(role==0?44:42)))return fwd;
        const InputBits punch=InputBits.LightPunch;
        if(role==0 && t is >=480 and <=494)return t switch{480 or 493=>fwd,494=>punch,_=>back};
        if(route=="guard" && role==1)
            return t is >=543 and <556?back:t is >=660 and <669?fwd:t==730?punch:0;
        if(route=="miss")
            return t>=660 && t<660+(role==0?42:43)?fwd:role==1 && t==772?punch:0;
        if(route=="wide")
            return t>=682 && t<682+(role==0?55:61)?fwd:role==1 && t==810?punch:0;
        if(route is "trade" or "paid")
        {
            if(t>=682 && t<682+(role==0?45:57))return fwd;
            if(t==790 && (role==1 || route=="trade"))return punch;
            if(route=="paid" && role==1 && t is >=828 and <838)return fwd;
            if(route=="paid" && role==0 && t==878)return punch;
        }
        return 0;
    }

    internal static string Target(SourcePublicCast cast,SourceActualNeutralFrame victim,int seat)
    {
        var hit=cast.Contact;
        int shake=victim.State==5000?hit!.Shake-victim.Time:victim.Block?.Impact?.Shake??0;
        int time=hit?.Guarded==true?victim.Block?.Impact?.Hit??-1:hit?.HitTime??-1;
        var last=hit??cast.Chain!.Earlier?.Payment;
        string prior=last==null?"0/0/0/0":FormattableString.Invariant(
            $"{(last.Guarded?2:3)}/1/{victim.Facing*last.VelocityX}/{last.VelocityY}");
        if(hit==null && cast.Chain!.Funding?.Receipt is {} normal)
        {
            var gh=normal.Clock.Reaction.Contact;
            prior=FormattableString.Invariant($"{gh.AnimType}/{gh.GroundType}/{BitConverter.UInt32BitsToSingle(gh.WorldVelocityX)}/0");
        }
        return $"{(hit==null?-1:57-seat)}/250/150/10/-5/-5.5/{(hit is {Paid:false}?hit.Damage:0)}/{shake}/{time}/{prior}";
    }

    internal static void VerifyFlight(SourcePublicCast data,SourceActualNeutralFrame root,
        int role,string[] flags,string[] fall,Action<bool,string> check)
    {
        var chain=data.Chain!;
        if(role==0)
        {
            int attack=root.State is 2010 or 200?131072:32768;
            check(flags[2]==$"0/0/0/0/false/false/0/-1/0/-1/0/0/0/-1/1/{attack}/0","owner flags");
            return;
        }
        var live=data.Recovery!;
        var cursor=live.Cursor??chain.PreviousCursor;
        var receipt=data.Contact;
        bool guarded=receipt?.Guarded==true;
        bool launched=receipt!=null && !guarded && root.State is 5000 or 5030 or 5050 or 5100 or 5101 or 5110;
        int motion=root.State switch
        {
            5000 when root.Time>0=>4,
            5030 or 5050=>4,
            5100 or 5101 or 5110 or 5120=>8,
            _=>1
        };
        int move=launched || root.Block?.Impact!=null?65536:32768;
        int hit=receipt==null?-1:guarded?root.Block?.Impact?.Hit??-1:receipt.HitTime;
        int shake=root.State==5000?receipt!.Shake-root.Time:root.Block?.Impact?.Shake??0;
        int powerSpeed=cursor?.GroundSpeed??0;
        int pending=receipt is {Paid:false}?receipt.Damage:0;
        int count=receipt!=null || chain.Earlier!=null?1:0;
        int time=receipt==null?(chain.Funding?.Receipt!=null?0:chain.Earlier?.FallTime??0):live.FallTime;
        int inv=cursor?.ThrowImmune??0;
        int all=cursor?.AllImmune??0;
        // The rising state's NotHitBy uses slot zero for SCA. On return
        // the throw-only exclusion takes that slot, SCA moves to slot one.
        int mask=inv==0?0:9344;
        if(root.State==5120){inv=all;mask=7;all=0;}
        string target=data.Helper!=null && receipt!=null?$"1/{chain.LastId}":"0/-1";
        static string Flag(bool yes)=>yes?"true":"false";
        string expected=$"0/0/0/0/{Flag(chain.InGuardDistance)}/{Flag(guarded)}/0/-1/{target}/{pending}/{count}/{shake}/{hit}/{motion}/{move}/{powerSpeed}";
        check(flags[3]==expected,$"receiver ledger {expected} native {flags[3]}");
        string clock=$"{shake}/{hit}/{time}/{cursor?.FallCount??0}/{Flag(launched)}/false/{cursor?.DownTime??30}/{powerSpeed}";
        string immunity=$"{motion}/{move}/{inv}/{mask}/{all}/{(all>0?7:0)}";
        check(fall[4]==clock && fall[5]==immunity && fall[6]==$"{pending}/{count}",
            $"recovery {clock} {immunity} native {fall[4]} {fall[5]} {fall[6]}");
    }

    internal static void RejectChanges(BattleState state,FrameInput input,int seat,BattleSimulation sim,
        Action<Action> reject,Action<Func<SourcePublicCast,SourcePublicCast>> corrupt)
    {
        var cast=state.Fighter(seat).SourceActualNeutralHost!.PublicRound!.Cast!;
        var chain=cast.Chain!;
        int tick=input.Frame;
        void Try(InputBits owner,InputBits peer)=>reject(()=>sim.Step(state,
            new(tick,seat==0?owner:peer,seat==0?peer:owner)));
        void Slot(Func<SourceRecast,SourceRecast> change)=>corrupt(c=>c with{Chain=change(chain)});
        if(tick==198 || tick==494)Try(InputBits.LightKick,0);
        if(tick is 247 or 543)
        {
            Slot(c=>c with{Born=c.Born-1});
            Slot(c=>c with{LastId=c.LastId-1});
            corrupt(c=>c with{Helper=c.Helper! with{X=0}});
            corrupt(c=>c with{Helper=c.Helper! with{BindWrites=0}});
            Try(InputBits.LightPunch,0);
        }
        if(tick==386)Try(InputBits.LightPunch,0);
        if(tick==481)Try(0,InputBits.LightPunch);
        if(tick==400 && state.Fighter(seat).SourceActualNeutralHost!.Root.State==20)
            Try(seat==0?InputBits.Left:InputBits.Right,0);
        if(tick==495)Try(InputBits.LightPunch,0);
        if(tick==494)
        {
            Slot(c=>c with{Earlier=null});
            Slot(c=>c with{PreviousCursor=null});
            Slot(c=>c with{Earlier=c.Earlier! with{PaidFrame=c.Earlier.PaidFrame+1}});
            Slot(c=>c with{Earlier=c.Earlier! with{RetiredFrame=c.Earlier.RetiredFrame-1}});
            Slot(c=>c with{Earlier=c.Earlier! with{Payment=c.Earlier.Payment with{
                Boundary=c.Earlier.Payment.Boundary with{AttackBox=999}}}});
        }
        if(cast.Contact is {Paid:false} hit)
        {
            corrupt(c=>c with{Contact=hit with{Paid=true}});
            corrupt(c=>c with{Contact=hit with{ActorId=hit.ActorId-1}});
            corrupt(c=>c with{Contact=hit with{GivePower=hit.GivePower+1}});
            corrupt(c=>c with{Contact=hit with{Origin=hit.Origin! with{HelperX=0}}});
            corrupt(c=>c with{Contact=hit with{Boundary=hit.Boundary with{HurtBox=999}}});
        }
        if(cast.Contact is {Paid:true} settled && settled.Boundary.Frame==tick-2)
            corrupt(c=>c with{Contact=settled with{Paid=false}});
        if(tick==600)Slot(c=>c with{Frozen=c.Frozen+1});
        // Fork the two-helper/two-way trade only. Walk back into range,
        // allow the real startup, and refuse specifically the fifth contact.
        if(tick==819 && cast.Contact is {Guarded:false} &&
           state.Fighter(seat).SourceActualNeutralHost!.Root.Exchanges!=null)
        {
            var probe=BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            for(int t=tick;t<882;t++)
            {
                var owner=t==880?InputBits.LightPunch:InputBits.None;
                var peer=t<837?(seat==0?InputBits.Left:InputBits.Right):InputBits.None;
                probe=sim.Step(probe,new(t,seat==0?owner:peer,seat==0?peer:owner)).State;
            }
            var snapshot=BattleCheckpoint.Write(probe);
            reject(()=>{
                try{sim.Step(probe,FrameInput.Empty(882));}
                catch(ArgumentException e) when(e.Message!="Actual mixed contact session limit reached.")
                {throw new InvalidDataException("Wrong fifth contact failure",e);}
            });
            if(!snapshot.SequenceEqual(BattleCheckpoint.Write(probe)))
                throw new InvalidDataException("Fifth contact mutated the previous receipt.");
        }
        if(tick==700)
        {
            Slot(c=>c with{Ready=-1});
            Slot(c=>c with{Earlier=c.Earlier! with{ActorId=c.LastId}});
            corrupt(c=>c with{StartPower=1000});
        }
    }
}
