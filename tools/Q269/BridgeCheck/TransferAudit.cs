using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Keep retired normals in the same round as a cancel, a borrowed target and
// later control. Require independently identified payments in addition to HP.
internal sealed class TransferAudit(int z,bool cancel)
{
    private readonly HashSet<string> _rejected=[];
    private readonly HashSet<(int,int)> _paid=[];
    private SourceNormalContact[]? _retired;
    private bool _opened,_followed,_walked;
    public int Refusals=>_rejected.Count;
    public int BindTicks {get;private set;}
    public int Payments=>_paid.Count;

    public void Check(BattleSimulation sim,BattleState before,BattleStepResult result)
    {
        var state=result.State;
        var d=state.Fighter(1-z).SourceActualNeutralHost!;
        var o=state.Fighter(z).SourceActualNeutralHost!;
        var peer=d.OwnedRound!;
        var m=peer.Match!;
        var bank=m.Special!;
        var normals=m.Normals!;
        var target=o.OwnedRound!.Match!.Special!;
        int t=before.Frame;
        var list=normals.Contacts;
        if(target.Bound)BindTicks++;
        if(!_opened&&list.Count==2&&o.Root.State==0&&d.Root.State==0&&o.OwnedRound.Control&&peer.Control)
        {
            if(list.Any(r=>r.Guarded||r.Site==null)||list[0].Site!.Value.Entry!=list[1].Site!.Value.Entry||
                list[0].Site!.Value.Line==list[1].Site!.Value.Line||bank.Relation!=null)
                throw new InvalidDataException("Wrong ground epoch before transfer");
            _retired=list.ToArray();
            _opened=true;
        }
        if(_opened&&!list.Take(2).SequenceEqual(_retired!))throw new InvalidDataException("Overwritten ground history");
        var hit=result.Events.Where(e=>e.Type is BattleEventType.Hit or BattleEventType.Blocked).ToArray();
        int debit=before.Fighter(z).Health-state.Fighter(z).Health;
        var normal=list.SingleOrDefault(c=>c.Frame==t-1);
        bool release=bank.Attack?.Released==t;
        if(debit<0||hit.Length!=(debit==0?0:1)||(debit>0)!=(normal.State>0||release))
            throw new InvalidDataException("Payment/receipt desynchronization");
        if(debit>0)
        {
            var e=hit.Single();
            int origin=release?1012:normal.State;
            if(e.Frame!=t||e.SourceFighterId!=1-z||e.TargetFighterId!=z||e.Type!=BattleEventType.Hit||
               e.MoveId!="source-state-"+origin||e.Amount!=debit||!_paid.Add((origin,release?0:normal.Site?.Line??0)))
                throw new InvalidDataException("Duplicate or foreign debit");
        }

        if(bank.Attack is not {} attack)return;
        if(!_opened||attack.Origin!=(cancel?230:12)||list.Count!=(cancel?3:2)||
            cancel&&(list[^1].State!=attack.Origin||list[^1].Site!=null||list[^1].Guarded))
            throw new InvalidDataException("Interrupted normal ownership at special entry");
        if(d.Root.State==20)_walked=true;
        if(d.Root.State==200)_followed=true;
        void Refuse(string reason,Action run)
        {
            if(_rejected.Contains(reason))return;
            try{run();}
            catch(Exception e)when(e is ArgumentException or JsonException or InvalidDataException)
            {
                _rejected.Add(reason);
                return;
            }
            throw new InvalidDataException("unproven transfer accepted: "+reason);
        }
        if(t==attack.Entry)
        {
            var next=FrameInput.Empty(state.Frame);
            void Test(SourceMatchSeat edited)
            {
                var fixture=Negative.Fixture(state,1-z,d with{OwnedRound=peer with{Match=edited}});
                sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(fixture)),next);
            }
            Test(m);
            Refuse("lost first payment",()=>Test(m with{Normals=normals with{Contacts=list.Skip(1).ToArray()}}));
            Refuse("cancel origin",()=>Test(m with{Special=bank with{Attack=attack with{Origin=cancel?12:230}}}));
            Refuse("command edge",()=>Test(m with{Special=bank with{Command=bank.Command with{Edge=bank.Command.Edge+1}}}));
        }
        if(d.Root.State==0&&peer.Control&&o.Root.State==0&&o.OwnedRound.Control&&attack.Contacts.Count==0)
        {
            var back=d.Root.Facing==1?InputBits.Left:InputBits.Right;
            FrameInput Command(InputBits key)=>z==0?new(state.Frame,0,key):new(state.Frame,key,0);
            Refuse("retreat after whiff",()=>sim.Step(state,Command(back)));
            Refuse("new motion",()=>sim.Step(state,Command(InputBits.Down)));
            Refuse("unproven heavy",()=>sim.Step(state,Command(InputBits.HeavyKick)));
        }
    }

    public void Done(SourceSpecialAttack attack)
    {
        bool grabbed=attack.Contacts.Count==1;
        if(!_opened||!_walked||!_followed||grabbed!=(attack.Released>=0)||grabbed!=(BindTicks>0)||
           _paid.Count!=2+(cancel?1:0)+(grabbed?1:0)||Refusals!=(grabbed?3:6))
            throw new InvalidDataException("Incomplete normal/special/recovery proof");
    }
}
