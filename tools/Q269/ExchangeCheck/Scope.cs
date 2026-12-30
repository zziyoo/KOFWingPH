using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal sealed class Scope
{
    private readonly HashSet<(int Seat,string Why)> _done=[];
    public int Count=>_done.Count;
    public void Reject(int seat,string why,Action trial,string? reason=null)
    {
        if(_done.Contains((seat,why)))return;
        try {trial();}
        catch(Exception e) when(e is ArgumentException or InvalidDataException or JsonException)
        {
            if(reason!=null&&!e.Message.Contains(reason,StringComparison.Ordinal))throw;
            _done.Add((seat,why));
            return;
        }
        throw new InvalidDataException($"false acceptance seat={seat}: {why}");
    }

    public void Host(int z,BattleSimulation sim,BattleSimulation previous)
    {
        FrameInput Key(int at,InputBits peer,InputBits owned=0)=>new(at,z==0?owned:peer,z==0?peer:owned);
        var seed=sim.CreateOwnedBattleStart(-26,26,1);
        var old=previous.CreateOwnedBattleStart(-26,26,1);
        Reject(z,"old to ordered",()=>sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(old)),FrameInput.Empty(0)));
        Reject(z,"ordered to old",()=>previous.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(seed)),FrameInput.Empty(0)));
        Reject(z,"edge spawn",()=>sim.CreateOwnedBattleStart(-130,-78,1));
        Reject(z,"too near",()=>sim.CreateOwnedBattleStart(-16,17,1));
        Reject(z,"intro input",()=>sim.Step(seed,Key(0,InputBits.HeavyKick)));
        var far=sim.CreateOwnedBattleStart(-35,35,1);
        var close=previous.CreateOwnedBattleStart(-20,20,1);
        for(int t=0;t<209;t++)
        {
            old=previous.Step(old,FrameInput.Empty(t)).State;
            far=sim.Step(far,FrameInput.Empty(t)).State;
            close=previous.Step(close,FrameInput.Empty(t)).State;
            seed=sim.Step(seed,FrameInput.Empty(t)).State;
        }
        Reject(z,"old close A",()=>previous.Step(close,Key(close.Frame,InputBits.LightKick)),"targeting 231");
        Reject(z,"old far Y",()=>previous.Step(old,Key(old.Frame,InputBits.HeavyPunch)),"targeting 210");
        Reject(z,"old far B",()=>previous.Step(old,Key(old.Frame,InputBits.HeavyKick)),"targeting 240");
        Reject(z,"unsupported source C",()=>sim.Step(seed,Key(seed.Frame,InputBits.SourceC)));
        Reject(z,"unauthorized chord",()=>sim.Step(seed,Key(seed.Frame,InputBits.HeavyPunch|InputBits.LightKick)));
        Reject(z,"simultaneous trade",()=>sim.Step(seed,Key(seed.Frame,InputBits.HeavyKick,InputBits.HeavyPunch)));
        Reject(z,"custom target",()=>sim.Step(far,Key(far.Frame,0,InputBits.HeavyKick)),"targeting 230");
        for(int t=0;t<8;t++)seed=sim.Step(seed,Key(seed.Frame,InputBits.Down)).State;
        if(seed.Fighter(1-z).SourceActualNeutralHost!.Root.State!=11)throw new InvalidDataException("not crouching");
        Reject(z,"unfinished trip",()=>sim.Step(seed,Key(seed.Frame,InputBits.Down|InputBits.HeavyKick)),"targeting 440");
    }

    public void Check(BattleSimulation simulation,ExchangeCase route,BattleState current)
    {
        if(route.Own||route.Series||route.Gap!=52||route.Keys is not ("y" or "b"))return;
        int z=route.Zero,seat=1-z;
        var peer=current.Fighter(seat).SourceActualNeutralHost!;
        var owned=current.Fighter(z).SourceActualNeutralHost!;
        var d=peer.OwnedRound!;
        var m=d.Match!;
        var bank=m.Normals!;
        var root=peer.Root;
        var next=route.Input(current.Frame);
        void Bad(string label,SourceActualNeutralHostState mutant,bool target=false)
        {
            // Recompute the pair digest. Positive control exercises the same
            // fixture plus checkpoint round trip, so checksum-only refusal
            // cannot count as a state/clock/receipt test.
            if(_done.Contains((z,label)))return;
            int id=target?z:seat;
            void Step(SourceActualNeutralHostState item)=>simulation.Step(
                BattleCheckpoint.Read(BattleCheckpoint.Write(Negative.Fixture(current,id,item))),next);
            Step(target?owned:peer);
            Reject(z,label,()=>Step(mutant));
        }
        void Ledger(string label,SourceNormalBank b)=>Bad(label,peer with{OwnedRound=d with{Match=m with{Normals=b}}});
        if(bank.Filter is {} filter)
        {
            if(root.State==0)Ledger("discard return filter",bank with{Filter=null});
            if(root.ContactFreeze>0&&filter.Issued<current.Frame-1)
            {
                Ledger("lost frozen filter",bank with{Filter=null});
                Ledger("ticked frozen filter",bank with{Filter=filter with{Issued=current.Frame-1}});
                Ledger("wrong filter site",bank with{Filter=filter with{Line=filter.Line+1}});
                Ledger("foreign HitBy mask",bank with{Filter=filter with{Mask=1}});
            }
        }
        if(bank.Contacts.Count==0)return;
        var last=bank.Contacts[^1];
        var site=last.Site!.Value;
        void Receipt(string label,SourceNormalContact c)=>Ledger(label,bank with{
            Contacts=Array.AsReadOnly<SourceNormalContact>([..bank.Contacts.SkipLast(1),c])});
        if(root.Attack==null)
        {
            Receipt("retired activation drift",last with{Site=site with{Activation=site.Activation-1}});
            return;
        }
        if(last.Frame!=current.Frame-1)return;
        if(last.Guarded)
        {
            if(bank.Contacts.Count>1&&route.Guard!="none")
                Receipt("paid as hit "+route.Guard,last with{Guarded=false});
            return;
        }
        Reject(z,"cancel in pause",()=>simulation.Step(current,new FrameInput(current.Frame,
            seat==0?InputBits.HeavyPunch:0,seat==1?InputBits.HeavyPunch:0)));
        Receipt("no site",last with{Site=null});
        Receipt("wrong entry",last with{Site=site with{Entry=site.Entry-1}});
        Receipt("wrong line",last with{Site=site with{Line=site.Line+1}});
        Receipt("future activation",last with{Site=site with{Activation=last.Frame+1}});
        Bad("clock reset",peer with{OwnedRound=d with{MoveContact=0}});
        Bad("early power",peer with{Root=root with{Power=root.Power+1}});
        Bad("early freeze exit",peer with{Root=root with{ContactFreeze=root.ContactFreeze-1}});
        Bad("unspent site",peer with{Root=root with{Attack=root.Attack with{HitDefActive=true}}});
        if(bank.Contacts.Count<2)return;
        Receipt("paid site reused",last with{Site=bank.Contacts[0].Site});
        Ledger("missing older payment",bank with{Contacts=Array.AsReadOnly<SourceNormalContact>([last])});
        var o=owned.OwnedRound!;
        Bad("receiver wrong site",owned with{OwnedRound=o with{
            Duel=o.Duel! with{OriginSite=bank.Contacts[0].Site!.Value.Line}}},true);
        var special=m.Special!;
        var held=special.Relation??throw new InvalidDataException("missing acquisition");
        if(held.AcquiredFrame!=bank.Contacts[0].Frame)throw new InvalidDataException("target epoch restarted");
        Bad("reacquired same target",peer with{OwnedRound=d with{Match=m with{
            Special=special with{Relation=held with{AcquiredFrame=last.Frame}}}}});
    }
}
