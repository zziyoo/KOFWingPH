namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchExchangeAttackFacts(int Seed,SourceOpeningBank Bank,int Config0,int RoundState);
public sealed record SourceCrouchExchangeContactInput(SourceCrouchContactFacts Facts,int PeerAnim,int PeerDraw,int AttackFacing,int PeerFacing,
    float AttackX,float AttackY,float PeerX,float PeerY,string PeerPhysics);
public sealed record SourceCrouchExchangeFacts(SourceCrouchExchangeAttackFacts? Attack,SourceCrouchExchangeContactInput? Contact,SourceCrouchChainFacts? Receiver);
public sealed record SourceCrouchExchangeReceipt(int Attack,SourceOpeningNormalHitDef Hit,string TargetType,int AttackFacing,int PeerFacing,int PeerAnim,string PeerPhysics,float PeerX,float PeerY,int Var40);
public sealed record SourceCrouchExchangeCursor(int Tick,int Facing,SourceCrouchAttackCursor? Attack,SourceCrouchContactCursor Ledger,
    SourceCrouchExchangeReceipt? Receipt,SourceCrouchChainCursor? Receiver,int? ReceiverFinal,int Outcome,int ContactAge,int Pause);
public sealed record SourceCrouchExchangeStep(SourceCrouchExchangeCursor? Next,SourceCrouchAttackExternal? AttackExternal,SourceCrouchAttackStep? Attack,
    SourceCrouchContactStep? Contact,SourceCrouchChainCursor? ReceiverBefore,SourceCrouchChainStep? Receiver);

/// <summary>One admission and chronological joint clock over the proven quiet
/// Terry normal exchanges. Before first contact the external opponent geometry
/// and negative scheduler are inputs. Once consumed, the actual HitDef receipt
/// owns pause/age/outcome, payment seeds receiver custody, and prior receiver
/// move type drives the attacker. Each actor stops at its genuine handoff.
/// This is opt-in source-positive ownership, not a full BattleSession.</summary>
public sealed class SourceCrouchExchangeHost(SourceCrouchAttackClock attacker,SourceCrouchGeometry geometry,SourceCrouchContactGate contact,SourceCrouchReceiverSequence receiver)
{
    private static void Need(bool yes,string why){if(!yes)throw new ArgumentException(why);}
    public SourceCrouchExchangeCursor Begin(int tick,int attackerId,int receiverId,SourceCrouchSelectorFacts selection,int facing)
    {
        var c=attacker.Begin(selection,facing)??throw new ArgumentException("Unproved exchange admission");
        return new(tick,facing,c,contact.Begin(tick,attackerId,receiverId),null,null,null,0,0,0);
    }
    private static string PeerMove(SourceCrouchExchangeCursor c)
    {
        if(c.Receipt!=null)return "H"; // contact committed H before next-update payment
        if(c.Receiver is not {} r)return "I";
        if(r.Release!=null)return r.Release.Move;
        if(r.Down!=null)return r.Down.Move;
        if(r.Shake!=null)return r.Shake.Move;
        return "H"; // authored 5001/151/153/5071/5100/5101
    }
    private static void Validate(SourceCrouchExchangeCursor c)
    {
        Need(c.Tick>=0&&c.Facing is -1 or 1&&c.Pause is >=0 and <=11&&c.ContactAge>=0&&c.Outcome is 0 or 1 or 2&&
            (c.Attack==null||c.Ledger.NextTick==c.Tick&&c.Attack.Facing==c.Facing)&&
            (c.Receipt!=null)==(c.Ledger.Pending!=null)&&
            (c.Outcome is 1 or 2)==c.Ledger.Consumed&&
            (c.Outcome==0?c.ContactAge==0&&c.Pause==0:c.ContactAge>0)&&
            (c.Receiver==null||c.Receiver.Tick==c.Tick&&c.Ledger.Paid&&c.ReceiverFinal==null)&&
            (c.ReceiverFinal==null||c.ReceiverFinal is 0 or 11 or 20&&c.Ledger.Paid)&&
            (c.Ledger.Paid==(c.Receiver!=null||c.ReceiverFinal!=null))&&
            (c.Attack!=null||c.Receiver!=null),
            "Unproved shared exchange cursor");
    }
    public SourceCrouchExchangeStep Step(SourceCrouchExchangeCursor c,SourceCrouchExchangeFacts f)=>Advance(c,f,false);
    // An owned approach prepares the peer before the attack source body runs.
    // If that body returns, its computed offer is unused (never sent to the ledger).
    internal SourceCrouchExchangeStep StepPreparedApproach(SourceCrouchExchangeCursor c,SourceCrouchExchangeFacts f)=>Advance(c,f,true);
    private SourceCrouchExchangeStep Advance(SourceCrouchExchangeCursor c,SourceCrouchExchangeFacts f,bool preparedApproach)
    {
        Validate(c);Need((c.Attack!=null)==(f.Attack!=null),"Foreign attacker scheduler facts");
        var source=c.Attack;var ledger=c.Ledger;var receipt=c.Receipt;var rx=c.Receiver;var final=c.ReceiverFinal;
        int outcome=c.Outcome,age=c.ContactAge,pause=c.Pause;
        SourceCrouchAttackExternal? ext=null;SourceCrouchAttackStep? a=null;SourceCrouchContactStep? pay=null;
        if(source!=null){
            var af=f.Attack!;
            ext=new(af.Seed,af.Bank,af.Config0,af.RoundState,PeerMove(c),pause>0,age,outcome==1?age:0,outcome==2?age:0,0);
            a=attacker.Step(source,ext);
            if(a.Attack==null){Need(f.Contact==null||preparedApproach,"Geometry at actual return");contact.Finish(ledger,a.Body);}
            else if(ledger.Consumed){Need(f.Contact==null,"Post-contact geometry is not a source input");pay=contact.StepConsumed(ledger,a.Body);}
            else {
                var input=f.Contact??throw new ArgumentException("Missing first-contact geometry");
                Need(input.AttackFacing==source.Facing&&input.PeerFacing==-source.Facing&&
                    input.Facts.Frozen==ext.Hitpause&&input.Facts.TargetMove==ext.PeerMove&&input.Facts.TargetType==input.PeerPhysics,
                    "Unproved first-contact peer boundary");
                var g=geometry.Probe(a.Body.Anim,a.Body.Air,input.PeerAnim,input.PeerDraw,input.AttackFacing,input.PeerFacing,input.AttackX,input.AttackY,input.PeerX,input.PeerY);
                pay=contact.Step(ledger,a.Body,g,input.Facts);
                if(pay.Pending!=null){
                    receipt=new(a.Body.State,pay.ActiveBefore??throw new ArgumentException("Missing contact HitDef"),input.Facts.TargetType,
                        input.AttackFacing,input.PeerFacing,input.PeerAnim,input.PeerPhysics,input.PeerX,input.PeerY,af.Bank.Vars[40]);
                    outcome=pay.Pending.Outcome;age=1;pause=pay.Pending.AttackerPause-1;
                }
            }
            if(pay!=null){ledger=pay.Cursor;if(pay.Paid!=null){
                var r=receipt??throw new ArgumentException("Payment without receiver admission");
                rx=receiver.Begin(c.Tick,r.Attack,r.Hit,c.Ledger.Pending??throw new ArgumentException("Missing due receipt"),pay.Paid,
                    r.TargetType,r.AttackFacing,r.PeerFacing,r.PeerAnim,r.PeerPhysics,r.PeerX,r.PeerY,r.Var40);receipt=null;
            }}
            if(c.Outcome!=0){if(ext.Hitpause)pause=checked(pause-1);else age=checked(age+1);}
            source=a.Attack;
        }else Need(f.Contact==null,"Contact facts after attacker return");
        Need((rx!=null)==(f.Receiver!=null),"Unproved receiver scheduler facts");
        var rb=rx;SourceCrouchChainStep? rstep=null;
        if(rx!=null){rstep=receiver.Step(rx,f.Receiver!);rx=rstep.Next;if(rstep.FinalState.HasValue)final=rstep.FinalState;}
        SourceCrouchExchangeCursor? next=source==null&&rx==null?null:new(checked(c.Tick+1),c.Facing,source,ledger,receipt,rx,final,outcome,age,pause);
        if(next!=null)Validate(next);
        return new(next,ext,a,pay,rb,rstep);
    }
}
