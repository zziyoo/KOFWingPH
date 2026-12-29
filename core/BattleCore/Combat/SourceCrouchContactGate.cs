namespace NewKOF.BattleCore.Combat;

/// <summary>Pending first-contact receipt; payment is a separate next-update
/// operation and does not change either fighter in this isolated source slice.</summary>
public sealed record SourceCrouchPending(int DueTick,int Outcome,int Damage,int GetPower,int GivePower,int AttackerPause,
    int AttackerLife,int AttackerPower,int ReceiverLife,int ReceiverPower,int AttackerMax,int ReceiverMax);
public sealed record SourceCrouchPaid(int AttackerLife,int AttackerPower,int ReceiverLife,int ReceiverPower);
public sealed record SourceCrouchContactCursor(int NextTick,int AttackerId,int ReceiverId,SourceOpeningNormalHitDef? Active,
    bool Consumed,int? ActiveTarget,SourceCrouchPending? Pending,bool Paid);
public sealed record SourceCrouchContactFacts(int Tick,int AttackerId,int ReceiverId,int AttackerLife,int AttackerPower,
    int ReceiverLife,int ReceiverPower,int AttackerMax,int ReceiverMax,bool Frozen,string TargetType,string TargetMove,
    bool TargetGuard,bool TargetGettingHit,bool TargetGuarded,bool AutoGuard,bool Unguardable,bool Kill,bool GuardKill,
    float AttackMultiplier,int AttackBase,double Defense);
public sealed record SourceCrouchContactStep(SourceCrouchContactCursor Cursor,SourceOpeningNormalHitDef? ActiveBefore,
    int[] BeforeTargets,int[] AfterTargets,SourceCrouchPending? Pending,SourceCrouchPaid? Paid);

/// <summary>First owned contact for the supported original Terry crouch normal
/// epoch. Repeated whiff HitDefs re-arm their own latch; a consumed normal
/// cannot invent a second contact. Empty-attr definitions explicitly clear the
/// active target ledger. Eligibility, pending receipt and next-update payment
/// remain distinct; receiver reaction and full game scheduling are external.</summary>
public sealed class SourceCrouchContactGate
{
    private static void Require(bool condition,string why)=>SourceOrderedActorQueue.Require(condition,why);
    public SourceCrouchContactCursor Begin(int tick,int attackerId,int receiverId)
    {
        Require(tick>=0&&attackerId>=0&&receiverId>=0&&attackerId!=receiverId,"Unproved first-contact identity/clock");
        return new(tick,attackerId,receiverId,null,false,null,null,false);
    }
    private static void Validate(SourceCrouchContactCursor c)
    {
        Require(c.NextTick>=0&&c.AttackerId>=0&&c.ReceiverId>=0&&c.AttackerId!=c.ReceiverId&&
            (c.ActiveTarget==null||c.ActiveTarget==c.ReceiverId&&c.Active!=null&&c.Consumed)&&
            (!c.Paid||c.Consumed&&c.Pending==null)&&
            (c.Pending==null?!c.Consumed||c.Paid:c.Consumed&&!c.Paid&&c.Pending.DueTick==c.NextTick)&&
            (c.Active==null||c.Active.Attr==66),"Unproved source contact cursor");
    }
    public void Finish(SourceCrouchContactCursor c,SourceGroundNormalResult body)
    {
        Validate(c);
        Require(c.Pending==null&&body.ReturnRequested&&body.State==11,"Unfinished source contact/attack epoch");
    }
    private static SourceCrouchPaid Pay(SourceCrouchPending p)
    {
        Require(p.Outcome is 1 or 2&&p.Damage>=0&&p.GetPower>=0&&p.GivePower>=0&&p.ReceiverLife>p.Damage&&
            p.AttackerLife>0&&p.AttackerPower>=0&&p.ReceiverPower>=0&&p.AttackerPower<=p.AttackerMax&&p.ReceiverPower<=p.ReceiverMax,
            "Unproved first payment");
        return new(p.AttackerLife,Math.Min(p.AttackerMax,checked(p.AttackerPower+p.GetPower)),
            p.ReceiverLife-p.Damage,Math.Min(p.ReceiverMax,checked(p.ReceiverPower+p.GivePower)));
    }
    public SourceCrouchContactStep Step(SourceCrouchContactCursor c,SourceGroundNormalResult body,
        SourceCrouchGeometryResult geometry,SourceCrouchContactFacts f)
    {
        Validate(c);
        Require(f.Tick==c.NextTick&&f.AttackerId==c.AttackerId&&f.ReceiverId==c.ReceiverId&&
            body.State is 400 or 410 or 430 or 440&&!body.ReturnRequested,"Unproved contact step identity/clock");
        return Advance(c,body,geometry,f);
    }
    /// <summary>Advance the already consumed attack ledger without supplying
    /// a future receiver geometry or vitality observation. A second collision
    /// is outside the supported single-contact epoch.</summary>
    public SourceCrouchContactStep StepConsumed(SourceCrouchContactCursor c,SourceGroundNormalResult body)
    {
        Validate(c);
        Require(c.Consumed&&body.State is 400 or 410 or 430 or 440&&!body.ReturnRequested,"Unproved consumed contact advance");
        return Advance(c,body,null,null);
    }
    private static SourceCrouchContactStep Advance(SourceCrouchContactCursor c,SourceGroundNormalResult body,
        SourceCrouchGeometryResult? geometry,SourceCrouchContactFacts? f)
    {
        var paid=c.Pending==null?null:Pay(c.Pending);
        var active=c.Active;int? target=c.ActiveTarget;
        foreach(var h in body.Hits)
        {
            Require(h.Site is 2 or 3,"Unproved crouch HitDef controller");
            if(h.ClearsPriorHitDef)
            {
                Require(h.Site==3,"Unproved clear site");active=null;target=null;
            }
            else
            {
                Require(h.Site==2&&h.Definition.Attr==66&&!c.Consumed,"Unsupported re-arm after contact");
                active=h.Definition;target=null;
            }
        }
        int[] Before()=>target.HasValue?[target.Value]:[];
        var before=Before();
        SourceCrouchPending? pending=null;
        if(active!=null&&!c.Consumed&&f!=null&&geometry!=null&&!f.Frozen&&geometry.Overlap&&body.Move=="A")
        {
            Require(!f.AutoGuard&&!f.Unguardable&&!f.TargetGettingHit&&f.TargetMove=="I"&&
                f.TargetType is "S" or "C"&&f.Kill&&f.GuardKill&&
                f.AttackerLife>0&&f.ReceiverLife>0&&f.AttackerMax==3000&&f.ReceiverMax==3000&&
                f.AttackerPower>=0&&f.AttackerPower<=f.AttackerMax&&f.ReceiverPower>=0&&f.ReceiverPower<=f.ReceiverMax&&
                f.AttackBase==100&&float.IsFinite(f.AttackMultiplier)&&f.AttackMultiplier>0&&
                double.IsFinite(f.Defense)&&f.Defense>0,"Unproved native first-contact receiver or multipliers");
            int mask=f.TargetType=="S"?1:2;
            Require((active.HitFlag&mask)!=0&&active.GroundType>0&&active.Pause.Length==2&&active.GuardPause.Length==2,
                "Unproved grounded source HitDef");
            int outcome=f.TargetGuard&&(active.GuardFlag&mask)!=0?2:1;
            int raw=outcome==2?active.GuardDamage:active.Damage;
            Require(raw>=0,"Unproved healing or negative contact");
            // Engine computeDamage multiplies float64 raw damage by
            // float64(atkmul) / finalDefense, clamps small positive damage, and
            // rounds half away from zero. Source definition is MugenVersion 1.
            double amount=raw==0?0:Math.Max(1,raw*((double)(f.AttackMultiplier*(f.AttackBase/100f))/f.Defense));
            Require(amount<f.ReceiverLife,"Unproved lethal contact");
            int damage=checked((int)Math.Round(amount,MidpointRounding.AwayFromZero));
            Require(damage<f.ReceiverLife,"Unproved lethal rounded contact");
            int pause=Math.Max(1,checked((outcome==2?active.GuardPause[0]:active.Pause[0])+1));
            pending=new(checked(f.Tick+1),outcome,damage,active.GetPower,active.GivePower,pause,
                f.AttackerLife,f.AttackerPower,f.ReceiverLife,f.ReceiverPower,f.AttackerMax,f.ReceiverMax);
            target=f.ReceiverId;
        }
        var next=new SourceCrouchContactCursor(checked(c.NextTick+1),c.AttackerId,c.ReceiverId,active,c.Consumed||pending!=null,
            target,pending,c.Paid||paid!=null);
        Validate(next);
        return new(next,active,before,Before(),pending,paid);
    }
}
