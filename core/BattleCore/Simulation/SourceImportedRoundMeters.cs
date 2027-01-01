using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Simulation;

public enum SourceImportedMeterPhase { None, DizzyPending, Dizzy, GuardBreakPending, GuardBreak }

/// <summary>Host-owned recoverable points. The pending phase completes the original
/// reaction; the active phase prevents action input but keeps the fighter hittable.
/// This is a NewKOF common status host, not execution of Ikemen's visual ZSS states.</summary>
public sealed record SourceImportedMeterSeat(int DizzyMax,int GuardMax,int Dizzy,int Guard,
    int DizzyCooldown,int GuardCooldown,SourceImportedMeterPhase Phase,int Remaining,int Age,SourceCommandKeys LastRawHeld,bool DizzyRearm=false)
{
    [JsonIgnore] public bool InputLocked=>Phase!=SourceImportedMeterPhase.None;
    [JsonIgnore] public bool Active=>Phase is SourceImportedMeterPhase.Dizzy or SourceImportedMeterPhase.GuardBreak;
    public int? Animation(string posture)=>Phase switch
    {
        SourceImportedMeterPhase.Dizzy=>5300,
        SourceImportedMeterPhase.GuardBreak=>Age<65?(posture=="C"?5012:5002):(posture=="C"?5017:5007),
        _=>null
    };
    [JsonIgnore] public bool Pending=>Phase is SourceImportedMeterPhase.DizzyPending or SourceImportedMeterPhase.GuardBreakPending;
    internal bool Valid=>DizzyMax>=0&&GuardMax>=0&&Dizzy>=0&&Dizzy<=DizzyMax&&Guard>=0&&Guard<=GuardMax&&
        DizzyCooldown is >=0 and <=60&&GuardCooldown is >=0 and <=60&&((ushort)LastRawHeld&~16383)==0&&
        (Phase switch
        {
            SourceImportedMeterPhase.None=>Remaining==0&&Age==0,
            SourceImportedMeterPhase.DizzyPending=>DizzyMax>0&&Dizzy==0&&Remaining==0&&Age==0,
            SourceImportedMeterPhase.GuardBreakPending=>GuardMax>0&&Guard==0&&Remaining==0&&Age==0,
            SourceImportedMeterPhase.Dizzy=>DizzyMax>0&&Dizzy==0&&Remaining is >=0 and <=180&&Age is >=0 and <180&&(Remaining>0||Age<60),
            SourceImportedMeterPhase.GuardBreak=>GuardMax>0&&Guard==0&&Remaining is >0 and <=80&&Age>=0&&Age+Remaining==80,
            _=>false
        });

    internal static SourceImportedMeterSeat Begin(SourceActionProfile profile)
    {
        var defaults=profile.ContactMeters??throw new ArgumentException("Unproved imported meter defaults.");
        int dizzy=profile.DataDizzyPoints??throw new ArgumentException("Unproved dizzy limit.");
        int guard=profile.DataGuardPoints??throw new ArgumentException("Unproved guard limit.");
        if(!defaults.EnableDizzy)dizzy=0;
        if(!defaults.EnableGuard)guard=0;
        return new(dizzy,guard,dizzy,guard,0,0,SourceImportedMeterPhase.None,0,0,KNone);
    }
    private const SourceCommandKeys KNone=SourceCommandKeys.None;
    internal bool Bound(SourceActionProfile profile)
    {
        var initial=Begin(profile);
        return DizzyMax==initial.DizzyMax&&GuardMax==initial.GuardMax;
    }
    private SourceImportedMeterSeat ClearStatus()
        =>this with{Dizzy=Phase is SourceImportedMeterPhase.Dizzy or SourceImportedMeterPhase.DizzyPending?DizzyMax:Dizzy,
            Guard=Phase is SourceImportedMeterPhase.GuardBreak or SourceImportedMeterPhase.GuardBreakPending?GuardMax:Guard,
            Phase=SourceImportedMeterPhase.None,Age=0,Remaining=0};

    internal SourceImportedMeterSeat Advance(SourceActionCursor actor,SourceImportedGroundExchange? reaction,
        SourceImportedContactReceipt? paid,SourceCommandKeys raw,bool ko,bool allowLock=true)
    {
        // A raw button edge contributes once to mash, even though it is not
        // forwarded to the character's command recognizer during the lock.
        const SourceCommandKeys mash=SourceCommandKeys.Up|SourceCommandKeys.Down|SourceCommandKeys.Left|SourceCommandKeys.Right|
            SourceCommandKeys.A|SourceCommandKeys.B|SourceCommandKeys.C|SourceCommandKeys.X|SourceCommandKeys.Y|SourceCommandKeys.Z;
        bool mashed=(raw&~LastRawHeld&mash)!=0;
        var next=this with{LastRawHeld=raw};
        if(ko)return next.ClearStatus();
        bool hitReaction=reaction is {Recovered:false,Receipt.Guarded:false};
        bool guardReaction=reaction is {Recovered:false,Receipt.Guarded:true}||paid?.Guarded==true;
        bool locked=Phase is SourceImportedMeterPhase.Dizzy or SourceImportedMeterPhase.GuardBreak;
        if(locked&&reaction is {Paid:false,Receipt.Guarded:false})next=next.ClearStatus() with{DizzyRearm=Phase==SourceImportedMeterPhase.Dizzy||DizzyRearm};
        if(paid?.MeterDamage is {} damage)
        {
            if(damage.Dizzy<0||damage.Guard<0||paid.Guarded&&damage.Dizzy!=0||!paid.Guarded&&damage.Guard!=0)
                throw new ArgumentException("Invalid paid meter damage.");
            if(!next.InputLocked)
            {
                int dizzy=next.DizzyRearm?next.Dizzy:Math.Max(0,next.Dizzy-damage.Dizzy),guard=Math.Max(0,next.Guard-damage.Guard);
                next=next with{Dizzy=dizzy,Guard=guard};
                if(dizzy==0&&next.DizzyMax>0&&damage.Dizzy>0)
                    next=next with{Phase=SourceImportedMeterPhase.DizzyPending};
                else if(guard==0&&next.GuardMax>0&&damage.Guard>0)
                    next=next with{Phase=SourceImportedMeterPhase.GuardBreakPending};
            }
        }
        int dc=hitReaction||next.Phase is SourceImportedMeterPhase.DizzyPending or SourceImportedMeterPhase.Dizzy?60:Math.Max(0,next.DizzyCooldown-1);
        int gc=guardReaction||next.Phase is SourceImportedMeterPhase.GuardBreakPending or SourceImportedMeterPhase.GuardBreak?60:Math.Max(0,next.GuardCooldown-1);
        next=next with{DizzyCooldown=dc,GuardCooldown=gc,
            Dizzy=dc==0?(int)Math.Min((long)next.Dizzy+3,next.DizzyMax):next.Dizzy,
            Guard=gc==0?(int)Math.Min((long)next.Guard+2,next.GuardMax):next.Guard};
        if(allowLock&&next.Pending&&actor.Y==0&&actor.State is 0 or 11&&actor.Control&&actor.Execution.MoveType=="I"&&reaction is not {Recovered:false})
            return next with{Phase=next.Phase==SourceImportedMeterPhase.DizzyPending?SourceImportedMeterPhase.Dizzy:SourceImportedMeterPhase.GuardBreak,
                Remaining=next.Phase==SourceImportedMeterPhase.DizzyPending?180:80,Age=0};
        if(next.Phase==SourceImportedMeterPhase.Dizzy&&Phase==SourceImportedMeterPhase.Dizzy)
        {
            next=next with{Age=next.Age+1,Remaining=Math.Max(0,next.Remaining-1-(mashed?3:0))};
            if(next.Age>=60&&next.Remaining==0)next=next.ClearStatus();
        }
        else if(next.Phase==SourceImportedMeterPhase.GuardBreak&&Phase==SourceImportedMeterPhase.GuardBreak)
        {
            next=next with{Age=next.Age+1,Remaining=next.Remaining-1};
            if(next.Remaining==0)next=next.ClearStatus();
        }
        if(next.DizzyRearm&&actor.Control&&actor.Execution.MoveType!="H")next=next with{DizzyRearm=false};
        return next;
    }
}

public sealed record SourceImportedRoundMeters(int Frame,SourceImportedMeterSeat Left,SourceImportedMeterSeat Right)
{
    public SourceImportedMeterSeat At(int seat)=>seat==0?Left:Right;
    internal bool Valid=>Frame>0&&Left is {Valid:true}&&Right is {Valid:true};
    internal static SourceImportedRoundMeters Begin(int frame,SourceActionProfile left,SourceActionProfile right)
        =>new(frame,SourceImportedMeterSeat.Begin(left),SourceImportedMeterSeat.Begin(right));
}
