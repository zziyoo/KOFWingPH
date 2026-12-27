using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public readonly record struct SourceGroundHitClockFrame(SourceGroundHitFrame Reaction,int ActiveTicks,int Shake,int Hit,string Owner);
public readonly record struct SourceGroundHitClockStep(SourceGroundHitClockFrame After,SourceGroundHitStep Reaction);

/// <summary>Bound ordinary contact phase; no receiver legacy hitpause.
/// The clock advances only after the selected body's actionRun.</summary>
public sealed class SourceGroundHitClock
{
    private readonly SourceCommonGroundHitProgram _model;
    private readonly SourceGroundHitContact _contact;
    private readonly int _shake,_hit;
    private readonly string _owner;
    public int InitialAttackerPause {get;}
    internal SourceGroundHitClock(SourceCommonGroundHitProgram model,SourceGroundHitContact contact,int shake,int hit,int pause,string owner)
    {_model=model;_contact=contact;_shake=shake;_hit=hit;InitialAttackerPause=pause+1;_owner=owner;}
    public SourceGroundHitClockFrame Enter(bool crouching)=>new(_model.Enter(crouching,_contact),0,_shake,_hit,_owner);
    public SourceGroundHitClockStep Step(SourceGroundHitClockFrame f,bool paused)
    {
        int n=f.ActiveTicks;
        if(n is <0 or >1200||f.Owner!=_owner||f.Reaction.Contact!=_contact||f.Reaction.TerminalRequested||
            f.Shake!=Math.Max(0,_shake-n)||f.Hit!=Math.Max(-1,_hit-Math.Max(0,n-Math.Max(0,_shake-1)))||
            (f.Reaction.State%2==0?f.Reaction.Time!=n||n>_shake:f.Reaction.Time!=n-_shake||n<=_shake))
            throw new ArgumentException("Unproved ordinary hit clock cursor.");
        var step=_model.Step(f.Reaction,new(paused,f.Shake<=0,f.Hit<0));
        if(paused)return new(f,step);
        if(step.ReturnState.HasValue)return new(f with{Reaction=step.After},step);
        int shake=Math.Max(0,f.Shake-1);
        return new(new(step.After,n+1,shake,shake==0&&f.Hit>=0?f.Hit-1:f.Hit,_owner),step);
    }
}

internal sealed class SourceGroundHitContactOwner
{
    private readonly JsonElement _doc;
    private readonly SourceCommonGroundHitProgram _body;
    private readonly Dictionary<int,JsonElement> _sites=new();
    private readonly float _stand,_crouch;
    internal SourceGroundHitContactOwner(JsonElement doc,uint stand,uint crouch)
    {
        _doc=doc.Clone();
        _stand=doc.GetProperty("standFriction").GetSingle();_crouch=doc.GetProperty("crouchFriction").GetSingle();
        if(doc.GetProperty("format").GetInt32()!=1||doc.GetProperty("charSha256").GetString()!="57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed"||
            doc.GetProperty("dependencyClosed").GetBoolean()||doc.GetProperty("finalLinked").GetBoolean()||
            BitConverter.SingleToUInt32Bits(_stand)!=stand||BitConverter.SingleToUInt32Bits(_crouch)!=crouch||
            !ValidOwner(doc,"receiver"))
            throw new ArgumentException("Unproved ordinary hit owner.");
        var payment=doc.GetProperty("neutralPaymentBase");
        if(payment.GetProperty("file").GetString()!=doc.GetProperty("receiverFile").GetString()||payment.GetProperty("sha256").GetString()!=doc.GetProperty("receiverSha256").GetString()||
            Int(payment,"line")<0||Int(payment,"attack")!=100||Int(payment,"defence")!=100||Int(payment,"power")!=3000)
            throw new ArgumentException("Unproved ordinary payment base.");
        var body=doc.GetProperty("groundHit");_body=SourceCommonGroundHitProgram.Parse(body);
        var program=body.GetProperty("program");
        if(program.GetProperty("ownerFile").GetString()!=doc.GetProperty("receiverFile").GetString()||
            program.GetProperty("ownerSha256").GetString()!=doc.GetProperty("receiverSha256").GetString())
            throw new ArgumentException("Ordinary receiver AIR/body owner drift.");
        var sites=doc.GetProperty("attackReceipts");
        if(sites.GetArrayLength() is <2 or >8)throw new ArgumentException("Unproved ordinary hit inventory.");
        foreach(var r in sites.EnumerateArray())
        {
            int id=Int(r,"state"),h=Int(r,"authoredHit"),slide=r.GetProperty("authoredSlide").ValueKind==JsonValueKind.Null?0:Int(r,"authoredSlide");
            float v=r.GetProperty("groundVelocity").GetSingle();
            if(!ValidOwner(r,"attacker")||id<0||h is <1 or >598||Int(r,"hitTime")!=h+1||slide is <0 or >600||Int(r,"slideTime")!=slide||
                Int(r,"groundType") is not(1 or 2)||Int(r,"animType") is <0 or >2||!float.IsFinite(v)||v!=0||
                Int(r,"groundType")!=(r.GetProperty("groundTypeSource").GetString()?.ToLowerInvariant() switch{null or "high"=>1,"low"=>2,_=>-1})||
                Int(r,"animType")!=(r.GetProperty("animTypeSource").GetString()?.ToLowerInvariant() switch{null or "light"=>0,"medium"=>1,"hard"=>2,_=>-1})||
                new[]{"damage","attackerPower","receiverPower","attackerPause","shakeTime","triggerTime","controllerIndex"}.Any(k=>Int(r,k) is <0 or >600)||
                (r.GetProperty("attackerFile").GetString()==doc.GetProperty("receiverFile").GetString()&&r.GetProperty("attackerSha256").GetString()!=doc.GetProperty("receiverSha256").GetString())||
                !_sites.TryAdd(id,r.Clone()))
                throw new ArgumentException("Unproved ordinary hit receipt.");
            _=Bind(id,this,1);
        }
    }
    private static int Int(JsonElement r,string k)=>r.GetProperty(k).GetInt32();
    private static bool ValidOwner(JsonElement r,string n)=>r.GetProperty(n+"Sha256").GetString() is {Length:64} hash&&hash.All(Uri.IsHexDigit)&&
        r.GetProperty(n+"Line").GetInt32()>0&&!string.IsNullOrEmpty(r.GetProperty(n+"File").GetString());
    internal int Site(int state)=>Int(_sites[state],"controllerIndex");
    internal (int Damage,int AttackerPower,int ReceiverPower) Payment(int state)
    {var r=_sites[state];return(Int(r,"damage"),Int(r,"attackerPower"),Int(r,"receiverPower"));}
    internal FixedPoint Velocity(int state,int facing)=>FixedPoint.FromInt((int)_sites[state].GetProperty("groundVelocity").GetSingle()*facing);
    internal void ValidateMoves(IReadOnlyList<MoveDefinition> moves)
    {
        if(moves.Count!=_sites.Count)throw new ArgumentException("Missing ordinary source sites.");
        foreach(var m in moves)
        {
            var p=m.SourceProgram??throw new ArgumentException("Missing ordinary source attack.");
            var r=_sites[p.State];int i=Site(p.State);
            if(i>=p.Controllers.Count||p.Controllers.Count(c=>c.Kind=="hitdef")!=1||p.Controllers[i].Kind!="hitdef"||
                p.AttackOwners.Any(x=>x!=i)||p.Controllers[i].Persistent!=1||p.Controllers[i].IgnoreHitPause||p.Controllers[i].Values.Count!=0)
                throw new ArgumentException("Ordinary hit site drift.");
            var cond=p.Controllers[i].Condition;var args=cond.GetProperty("args");
            if(cond.GetProperty("kind").GetString()!="binary"||cond.GetProperty("value").GetString()!="="||args.GetArrayLength()!=2||
                args[0].GetProperty("kind").GetString()!="symbol"||args[0].GetProperty("value").GetString()!="time"||
                args[1].GetProperty("kind").GetString()!="number"||!int.TryParse(args[1].GetProperty("value").GetString(),out int t)||t!=Int(r,"triggerTime"))
                throw new ArgumentException("Ordinary hit trigger drift.");
            var reaction=(Int(r,"animType")==0,Int(r,"groundType")==2) switch{
                (true,false)=>GroundHitReaction.Light,(true,true)=>GroundHitReaction.LightLow,(false,false)=>GroundHitReaction.Heavy,_=>GroundHitReaction.HeavyLow};
            if(m.Attacks.Select(x=>x.ContactGroup).Distinct().Count()!=1||m.Attacks.Any(a=>
                a.GroundReaction!=reaction||a.GroundKnockback!=-Velocity(p.State,1)||a.HitstunFrames!=Int(r,"authoredHit")||
                a.Damage!=Int(r,"damage")||a.GetPowerHit!=Int(r,"attackerPower")||a.GivePowerHit!=Int(r,"receiverPower")||
                a.ResolveMeleeHitstop(false)!=new HitstopPair(Int(r,"attackerPause"),Int(r,"shakeTime"))))
                throw new ArgumentException("Ordinary hit carrier drift.");
        }
    }
    internal SourceGroundHitClock Bind(int state,SourceGroundHitContactOwner receiver,int facing)
    {
        if(facing is not(-1 or 1))throw new ArgumentException("Unproved ordinary hit facing.");
        var r=_sites[state];float Friction(string k,float f)
        {var x=r.GetProperty(k);float v=x.ValueKind==JsonValueKind.Null?f:x.GetSingle();return float.IsFinite(v)&&v>0&&v<=1?v:throw new ArgumentException("Unproved ordinary hit friction.");}
        var c=new SourceGroundHitContact(Int(r,"groundType"),Int(r,"animType"),BitConverter.SingleToUInt32Bits(r.GetProperty("groundVelocity").GetSingle()*facing),
            facing,Int(r,"slideTime"),BitConverter.SingleToUInt32Bits(Friction("standOverride",receiver._stand)),BitConverter.SingleToUInt32Bits(Friction("crouchOverride",receiver._crouch)));
        string hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{Receipt=r,Receiver=receiver._doc,Contact=c})));
        return new(receiver._body,c,Int(r,"shakeTime"),Int(r,"hitTime"),Int(r,"attackerPause"),hash);
    }
}

/// <summary>Real collision selected, ordinary native continuation not linked.</summary>
public sealed class SourceGroundHitBoundaryException : ArgumentException
{
    public int Frame {get;}
    public int AttackerSeat {get;}
    public int State {get;}
    public int Site {get;}
    public (int Damage,int AttackerPower,int ReceiverPower) Payment {get;}
    public SourceGroundHitClock Clock {get;}
    public SourceGroundHitClockFrame InitialReaction {get;}
    internal SourceGroundHitBoundaryException(int frame,int seat,int state,int site,(int,int,int) payment,SourceGroundHitClock clock,SourceGroundHitClockFrame initial)
        :base("Source-owned ordinary hit reached; live reaction not linked.")
    {Frame=frame;AttackerSeat=seat;State=state;Site=site;Payment=payment;Clock=clock;InitialReaction=initial;}
}
