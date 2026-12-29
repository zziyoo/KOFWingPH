using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceCrouchChainFacts(bool HeldDown,int PeerFacing,int Var1,int Seed,int Var59,int Var55,int Var4,SourceCrouchReleaseFacts? Release);
public sealed record SourceCrouchChainCursor(int Tick,int Attack,int AttackerFacing,int Life,int Slide,float HitX,float HitY,float X,float Y,int Var40,
    SourceCrouchShakeCursor? Shake=null,SourceCrouchRecoveryCursor? Ground=null,SourceCrouchGuardCursor? Guard=null,SourceCrouchTripCursor? Flight=null,SourceCrouchBounceCursor? Bounce=null,SourceCrouchDownCursor? Down=null,SourceCrouchReleaseCursor? Release=null);
public sealed record SourceCrouchChainStep(SourceCrouchChainCursor? Next,int? FinalState,
    SourceCrouchShakeStep? Shake,SourceCrouchRecoveryCursor? GroundBefore,SourceCrouchRecoveryStep? Ground,SourceCrouchGuardCursor? GuardBefore,SourceCrouchGuardStep? Guard,
    SourceCrouchTripCursor? FlightBefore,SourceCrouchTripStep? Flight,SourceCrouchBounceStep? Bounce,SourceCrouchDownStep? Down,SourceCrouchReleaseStep? Release);

/// <summary>One source-owned receiver custody, linked to actual source contact
/// and its separately committed Q198 payment. It owns chronological transitions
/// across the previously proven quiet, non-KO grounded receiver paths; an actual
/// successor body executes when requested in the same native host tick. Source
/// negative scheduler facts and RNG inputs are external, not trace poses. This
/// is an opt-in source sequence, not a production BattleSession binding.</summary>
public sealed class SourceCrouchReceiverSequence
{
    public const string Fingerprint="f3cb82b60a9ef5a73bfd6521286237271a882ea8935b02a1d4a4939130a255d1";
    private readonly Dictionary<int,JsonElement> _attacks;
    private readonly SourceCrouchReceiverShake _shake;
    private readonly SourceCrouchGroundRecovery _ground;
    private readonly SourceCrouchGuardRecovery _guard;
    private readonly SourceCrouchTripFlight _flight;
    private readonly SourceCrouchTripBounce _bounce;
    private readonly SourceCrouchTripDown _down;
    private readonly SourceCrouchGuardRelease _release;
    private SourceCrouchReceiverSequence(Dictionary<int,JsonElement> attacks,SourceCrouchReceiverShake shake,SourceCrouchGroundRecovery ground,SourceCrouchGuardRecovery guard,SourceCrouchTripFlight flight,SourceCrouchTripBounce bounce,SourceCrouchTripDown down,SourceCrouchGuardRelease release)=>(_attacks,_shake,_ground,_guard,_flight,_bounce,_down,_release)=(attacks,shake,ground,guard,flight,bounce,down,release);
    private static void Need(bool ok,string why){if(!ok)throw new ArgumentException(why);}
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    public static SourceCrouchReceiverSequence Parse(byte[] bytes,SourceCrouchReceiverShake shake,SourceCrouchGroundRecovery ground,SourceCrouchGuardRecovery guard,SourceCrouchTripFlight flight,SourceCrouchTripBounce bounce,SourceCrouchTripDown down,SourceCrouchGuardRelease release)
    {
        Need(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==Fingerprint,"Unreviewed chain velocity authority");using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
        Need(d.GetProperty("format").GetInt32()==1&&d.GetProperty("sourceOnly").GetBoolean()&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign receiver chain product");var a=d.GetProperty("attacks").EnumerateArray().ToDictionary(v=>v.GetProperty("state").GetInt32(),v=>v.Clone());Need(a.Keys.Order().SequenceEqual(new[]{400,410,430,440}),"Foreign chain source attacks");return new(a,shake,ground,guard,flight,bounce,down,release);
    }
    public SourceCrouchChainCursor Begin(int tick,int attack,SourceOpeningNormalHitDef hit,SourceCrouchPending pending,SourceCrouchPaid paid,string targetType,int attackerFacing,int facing,int previousAnim,string previousPhysics,float x,float y,int var40)
    {
        Need(tick==pending.DueTick&&attackerFacing is -1 or 1&&facing==-attackerFacing&&var40==0&&float.IsFinite(x)&&y==0&&pending.Outcome is 1 or 2&&_attacks.ContainsKey(attack),"Unproved receiver chain admission");
        Need(paid.AttackerLife==pending.AttackerLife&&paid.ReceiverLife==pending.ReceiverLife-pending.Damage&&paid.ReceiverLife>0&&paid.AttackerPower==Math.Min(pending.AttackerMax,checked(pending.AttackerPower+pending.GetPower))&&paid.ReceiverPower==Math.Min(pending.ReceiverMax,checked(pending.ReceiverPower+pending.GivePower)),"Foreign committed contact payment");
        float Value(JsonElement e){string k=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");float A(int i)=>Value(a[i]);return k switch{"number"=>float.Parse(v,CultureInfo.InvariantCulture),"unary" when v=="-"=>-A(0),"binary" when v=="-"=>A(0)-A(1),"call" when v=="var"&&A(0)==40=>var40,"call" when v=="ifelse"=>A(0)!=0?A(1):A(2),_=>throw new ArgumentException("Foreign chain velocity expression")};}
        var body=_attacks[attack];var g=body.GetProperty("ground");float gx=Value(g[0]),gy=g.GetArrayLength()>1?Value(g[1]):0;Need(hit.GroundVel[0]==gx&&hit.GroundVel[1]==gy,"Active HitDef velocity disagrees with source");
        bool guarded=pending.Outcome==2;var guard=body.GetProperty("guard");float hx=-(guarded&&guard.ValueKind!=JsonValueKind.Null?Value(guard):gx)*attackerFacing,hy=guarded?0:gy;
        var shake=_shake.Begin(attack,hit,pending,targetType,facing,previousAnim,previousPhysics);return new(tick,attack,attackerFacing,paid.ReceiverLife,hit.Slide,hx,hy,x,y,var40,Shake:shake);
    }
    public SourceCrouchChainStep Step(SourceCrouchChainCursor c,SourceCrouchChainFacts f)
    {
        Need(c.Tick>=0&&c.Life>0&&new object?[]{c.Shake,c.Ground,c.Guard,c.Flight,c.Bounce,c.Down,c.Release}.Count(v=>v!=null)==1,"Unproved unique receiver custody");
        SourceCrouchShakeStep? shake=null;SourceCrouchRecoveryCursor? gb=null;SourceCrouchRecoveryStep? ground=null;SourceCrouchGuardCursor? ub=null;SourceCrouchGuardStep? guard=null;SourceCrouchTripCursor? fb=null;SourceCrouchTripStep? flight=null;SourceCrouchBounceStep? bounce=null;SourceCrouchDownStep? down=null;SourceCrouchReleaseStep? release=null;
        SourceCrouchChainStep Yield(SourceCrouchChainCursor? cursor,int? final=null)=>new(cursor==null?null:cursor with{Tick=checked(c.Tick+1)},final,shake,gb,ground,ub,guard,fb,flight,bounce,down,release);
        for(int depth=0;depth<3;depth++){
            if(c.Shake!=null){shake=_shake.Step(c.Shake,f.HeldDown,f.PeerFacing,f.Var1);if(shake.Transfer==null)return Yield(c with{Shake=shake.Cursor??throw new ArgumentException("Missing shake continuation")});var t=shake.Transfer;Need(t.Air==0,"Foreign nested reaction AIR");
                if(t.State==5001)c=c with{Shake=null,Ground=_ground.Begin(t.Anim,t.Previous,t.Facing,t.HitTime,c.Slide,c.HitX,c.X,0)};
                else if(t.State is 151 or 153){var a=_guard.Begin(c.Attack,t.State,t.Previous,t.Facing,c.HitX,c.X,0);Need(a.HitTime==t.HitTime&&a.Anim==t.Anim,"Guard timing handoff disagrees");c=c with{Shake=null,Guard=a};}
                else if(t.State==5071){var a=_flight.Begin(c.Attack,t.Previous,c.AttackerFacing,t.Facing,c.Var40,c.X,c.Y,0,0);Need(a.HitTime==t.HitTime&&a.HitX==c.HitX&&a.HitY==c.HitY&&t.Anim==5070,"Trip handoff disagrees");c=c with{Shake=null,Flight=a};}
                else throw new ArgumentException("Unproved receiver destination");continue;}
            if(c.Ground!=null){gb=c.Ground;ground=_ground.Step(gb,f.Seed);if(ground.TargetState.HasValue){Need(ground.TargetState==0,"Unproved grounded return");return Yield(null,0);}return Yield(c with{Ground=ground.Next??throw new ArgumentException("Missing grounded continuation")});}
            if(c.Guard!=null){ub=c.Guard;guard=_guard.Step(ub,f.Seed,f.HeldDown,f.Var59,f.Var55);if(guard.TargetState.HasValue){Need(guard.TargetState is 130 or 131&&guard.Control,"Unproved guard handoff");c=c with{Guard=null,Release=_release.Begin(guard.TargetState.Value,ub.State,ub.Anim,ub.Air,ub.Facing,c.Life,guard.X,0,guard.Vx,0)};continue;}return Yield(c with{Guard=guard.Next??throw new ArgumentException("Missing guard continuation")});}
            if(c.Flight!=null){fb=c.Flight;flight=_flight.Step(fb);if(flight.TargetState.HasValue){Need(flight.TargetState==5100,"Unproved landing handoff");c=c with{Flight=null,Bounce=_bounce.Begin(5071,5070,fb.Air,fb.Facing,c.Life,flight.X,flight.Y,flight.Vx,flight.Vy)};continue;}return Yield(c with{Flight=flight.Next??throw new ArgumentException("Missing flight continuation")});}
            if(c.Bounce!=null){bounce=_bounce.Step(c.Bounce,f.Var4);if(bounce.TargetState.HasValue){var t=bounce.Bodies[^1].Transfer??throw new ArgumentException("Missing second landing receipt");Need(t.State==5110&&t.ImpactY.HasValue,"Unproved trip landing handoff");c=c with{Bounce=null,Down=_down.Begin(5101,t.Anim,t.Air,t.Facing,t.Life,t.X,t.Y,t.Vx,t.Vy,0,t.ImpactY??throw new ArgumentException("Missing impact"),0)};continue;}return Yield(c with{Bounce=bounce.Next??throw new ArgumentException("Missing bounce continuation")});}
            if(c.Down!=null){down=_down.Step(c.Down);if(down.TargetState.HasValue){Need(down.TargetState==0,"Unproved getup return");return Yield(null,0);}return Yield(c with{Down=down.Next??throw new ArgumentException("Missing down continuation")});}
            if(c.Release!=null){release=_release.Step(c.Release,f.Release??throw new ArgumentException("Missing release facts"));if(release.Handoff!=null){Need(release.Handoff.State is 20 or 11,"Unproved release return");return Yield(null,release.Handoff.State);}return Yield(c with{Release=release.Next??throw new ArgumentException("Missing release continuation")});}
        }
        throw new ArgumentException("Unproved same-tick custody depth");
    }
}
