using System.Text.Json;
using System.Security.Cryptography;

namespace NewKOF.BattleCore.Combat;

/// <summary>Selected ground guard contact, after collision but before the
/// next admitted actionRun. This does not detect a collision, pay damage,
/// schedule the native attacker, or model global pauses.</summary>
public readonly record struct SourceGuardClockFrame(SourceCommonGuardHitFrame Reaction,int ActiveTicks,int Shake,int Hit,string ReceiptFingerprint);
public readonly record struct SourceGuardClockStep(SourceGuardClockFrame After,SourceCommonGuardHitStep Reaction);
public sealed class SourceCommonGuardContactProgram
{
    private readonly SourceCommonGuardHitProgram _model;
    private readonly string _fingerprint;
    private readonly int _shake,_hit,_slide,_ctrl;
    private readonly float _velocity,_stand,_crouch;
    public int InitialAttackerPause { get; }
    public int State { get; }
    static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    public static SourceCommonGuardContactProgram Parse(JsonElement doc)=>new(doc);
    private SourceCommonGuardContactProgram(JsonElement doc)
    {
        if(doc.GetProperty("format").GetInt32()!=1||
            doc.GetProperty("charSha256").GetString()!="57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed"||
            doc.GetProperty("dependencyClosed").GetBoolean()||doc.GetProperty("finalLinked").GetBoolean())
            throw new ArgumentException("Unproved ground guard contact scope.");
        _fingerprint=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(doc)));
        _model=SourceCommonGuardHitProgram.Parse(doc.GetProperty("guardHit"));
        var r=doc.GetProperty("receipt");
        int Timer(string key){int n=r.GetProperty(key).GetInt32();return n is >=0 and <=600?n:throw new ArgumentException("Unproved timer.");}
        float Scalar(string key,float max,bool positive=false){float v=r.GetProperty(key).GetSingle();return float.IsFinite(v)&&Math.Abs(v)<=max&&(!positive||v>0)?v:throw new ArgumentException("Unproved scalar.");}
        _shake=Timer("shakeTime");_hit=Timer("hitTime");_slide=Timer("slideTime");_ctrl=Timer("ctrlTime");
        if(_hit>599)throw new ArgumentException("Guard hit exceeds local body bound.");
        _velocity=Scalar("guardVelocity",32);_stand=Scalar("standFriction",1,true);_crouch=Scalar("crouchFriction",1,true);
        InitialAttackerPause=Math.Max(1,Timer("attackerPause")+1); // Mugen 1.x hpFix
        State=r.GetProperty("state").GetInt32();
        if(State<0||r.GetProperty("controllerIndex").GetInt32()<0)throw new ArgumentException("Unproved guard site.");
        foreach(string owner in new[]{"attacker","receiver"})
        {
            string? hash=r.GetProperty(owner+"Sha256").GetString();
            if(hash is null||hash.Length!=64||!hash.All(Uri.IsHexDigit)||r.GetProperty(owner+"Line").GetInt32()<1||string.IsNullOrWhiteSpace(r.GetProperty(owner+"File").GetString()))
                throw new ArgumentException("Missing source owner.");
        }
    }
    // Q92 runs the same selected bodies with the current attacker's own
    // evaluated HitDef. Neither the Q74 timers nor their proof are reused.
    internal static void CheckNormal(SourceGroundHit hit,bool crouching)
    {
        var h=hit.Payment;
        if(hit.P2State!=0 || hit.Fall&&hit.GroundType!="trip" || hit.GuardFlag is not ("m" or "ma" or "l" or "ha") || hit.GuardFlag=="ha"&&crouching ||
           hit.GuardFlag=="l" && !crouching || !float.IsFinite(h.Velocity) || h.Velocity is < -32 or >=0 ||
           h.Slide is <1 or >60 || h.GuardCtrlTime<0 || h.GuardCtrlTime>h.Slide ||
           h.GuardShake is <1 or >44 || h.GuardPause is <0 or >44)
            throw new ArgumentException("Unlinked normal guard mask, duration or velocity.");
    }

    internal SourceCommonGuardContactProgram(SourceCommonGuardHitProgram model,string receiver,
        uint stand,uint crouch,SourceGroundHit hit,bool low)
    {
        CheckNormal(hit,low);
        _model=model;
        _stand=BitConverter.UInt32BitsToSingle(stand);
        _crouch=BitConverter.UInt32BitsToSingle(crouch);
        var h=hit.Payment;
        // WinMUGEN char.go:937-943. No guard.hittime or guard.slidetime
        // was authored, so both inherit ground.slidetime (without +1).
        _hit=_slide=h.Slide;
        _ctrl=h.GuardCtrlTime;
        _shake=h.GuardShake;
        _velocity=h.Velocity;
        State=h.Id;
        InitialAttackerPause=h.GuardPause+1;
        _fingerprint=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new {receiver,stand,crouch,hit,low})));
    }

    SourceCommonGuardHitContact Contact(int facing)
    {
        if(facing is not(-1 or 1))throw new ArgumentException("Unproved opposed facing.");
        // For a guarded root HitDef, byf=attacker.facing=-receiver.facing.
        // Unit scaleratio; native expression is guard_velocity * -byf.
        return new(Bits(_velocity*facing),facing,_slide,_ctrl,Bits(_stand),Bits(_crouch));
    }
    public SourceGuardClockFrame Enter(bool crouching,int receiverFacing)
        =>new(_model.Enter(crouching,Contact(receiverFacing)),0,_shake,_hit,_fingerprint);
    // A verified standing guard keeps its outgoing animation at collision. The
    // incoming 150 controllers own the next ChangeAnim, not this receipt.
    internal SourceGuardClockFrame Enter(bool crouching,int facing,int origin)
    {
        var start=Enter(crouching,facing);
        if(origin==130)return start;
        if(crouching || origin is not (120 or 140))throw new ArgumentException("Wrong standing guard origin.");
        return start with{Reaction=start.Reaction with{Animation=origin}};
    }

    public SourceGuardClockStep Step(SourceGuardClockFrame input,bool paused,bool down)
        =>Step(input,paused,down,130);

    internal SourceGuardClockStep Step(SourceGuardClockFrame input,bool paused,bool down,int origin)
    {
        int n=input.ActiveTicks;
        if(n<0||n>1201)throw new ArgumentException("Unproved guard contact phase.");
        // With zero shake, HitTime decreases on the first active phase;
        // with nonzero shake it decreases on the phase reducing shake to 0.
        int expectedShake=Math.Max(0,_shake-n);
        int decreases=Math.Max(0,n-Math.Max(0,_shake-1));
        int expectedHit=Math.Max(-1,_hit-decreases);
        if(input.ReceiptFingerprint!=_fingerprint||input.Shake!=expectedShake||input.Hit!=expectedHit||
            input.Reaction.Contact!=Contact(input.Reaction.Contact.Facing)||input.Reaction.TerminalRequested||
            (input.Reaction.State%2==0?input.Reaction.Time!=n||n>_shake:
                input.Reaction.Time!=n-_shake||n<=_shake))
            throw new ArgumentException("Unproved guard contact clock cursor.");
        var step=_model.Step(input.Reaction,new(paused,input.Shake<=0,input.Hit<0,down),Bits(1),origin);
        if(paused)return new(input,step);
        // Once the selected guard body asks to leave H, the next state's
        // execution and counter reset belong to a future live host.
        if(step.ReturnState.HasValue)return new(input with{Reaction=step.After},step);
        int shake=Math.Max(0,input.Shake-1);
        int hit=shake<=0&&input.Hit>=0?input.Hit-1:input.Hit;
        return new(new(step.After,n+1,shake,hit,_fingerprint),step);
    }
}
