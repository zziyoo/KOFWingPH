using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Archive-derived attacker sites and independent receiver body.
/// Binds the actual participants at the contact boundary; no live reaction
/// continuation or native payment timing is authorized by this audit.</summary>
internal sealed class SourceGuardContactOwner
{
    private readonly JsonElement _owner;
    private readonly Dictionary<int,JsonElement> _attacks=new();
    internal bool NeutralPaymentBase {get;}
    internal SourceGuardContactOwner(JsonElement doc,uint standBits,uint crouchBits)
    {
        _owner=doc.Clone();
        if(doc.GetProperty("format").GetInt32()!=1||doc.GetProperty("charSha256").GetString()!="57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed"||
            doc.GetProperty("dependencyClosed").GetBoolean()||doc.GetProperty("finalLinked").GetBoolean())
            throw new ArgumentException("Unproved guard contact owner.");
        if(BitConverter.SingleToUInt32Bits(doc.GetProperty("standFriction").GetSingle())!=standBits||
            BitConverter.SingleToUInt32Bits(doc.GetProperty("crouchFriction").GetSingle())!=crouchBits)
            throw new ArgumentException("Guard contact receiver movement drift.");
        if(doc.TryGetProperty("neutralPaymentBase",out var paymentBase))
        {
            if(paymentBase.GetProperty("file").GetString()!=doc.GetProperty("receiverFile").GetString()||
                paymentBase.GetProperty("sha256").GetString()!=doc.GetProperty("receiverSha256").GetString()||
                paymentBase.GetProperty("line").GetInt32()<0||paymentBase.GetProperty("attack").GetInt32()!=100||
                paymentBase.GetProperty("defence").GetInt32()!=100||paymentBase.GetProperty("power").GetInt32()!=3000)
                throw new ArgumentException("Unproved native guard payment base.");
            NeutralPaymentBase=true;
        }
        var records=doc.GetProperty("attackReceipts");
        if(records.GetArrayLength() is <2 or >8)throw new ArgumentException("Unproved guard contact inventory.");
        foreach(var r in records.EnumerateArray())
        {
            int id=r.GetProperty("state").GetInt32();
            foreach(var key in new[]{"receiverFile","receiverLine","receiverSha256"})
                if(r.GetProperty(key).GetRawText()!=doc.GetProperty(key).GetRawText())throw new ArgumentException("Guard receipt receiver owner drift.");
            if(r.GetProperty("attackerFile").GetString()==doc.GetProperty("receiverFile").GetString()&&
                r.GetProperty("attackerSha256").GetString()!=doc.GetProperty("receiverSha256").GetString())
                throw new ArgumentException("Same source file has different guard receipt digests.");
            foreach(string friction in new[]{"standFriction","crouchFriction"})
                if(r.GetProperty("origins").GetProperty(friction).GetString()=="receiver"&&
                    r.GetProperty(friction).GetSingle()!=doc.GetProperty(friction).GetSingle())
                    throw new ArgumentException("Guard fallback friction drift.");
            if(!_attacks.TryAdd(id,r.Clone()))throw new ArgumentException("Duplicate guard contact owner.");
        }
        foreach(var r in _attacks.Values)_=Bind(r.GetProperty("state").GetInt32(),this);
    }
    internal void ValidateMoves(IReadOnlyList<MoveDefinition> moves)
    {
        if(moves.Count!=_attacks.Count)throw new ArgumentException("Missing guard contact site.");
        foreach(var m in moves)
        {
            var p=m.SourceProgram??throw new ArgumentException("Missing source contact move.");
            if(!_attacks.TryGetValue(p.State,out var r))throw new ArgumentException("Wrong guard contact move.");
            int site=r.GetProperty("controllerIndex").GetInt32();
            if(site<0||site>=p.Controllers.Count||p.Controllers.Count(c=>c.Kind=="hitdef")!=1||
                p.Controllers[site].Kind!="hitdef"||p.AttackOwners.Any(i=>i!=site)||
                p.Controllers[site].Persistent!=1||p.Controllers[site].IgnoreHitPause||p.Controllers[site].Values.Count!=0)
                throw new ArgumentException("Guard receipt not owned by actual HitDef.");
            var cond=p.Controllers[site].Condition;
            var args=cond.GetProperty("args");
            if(cond.GetProperty("kind").GetString()!="binary"||cond.GetProperty("value").GetString()!="="||
                args.GetArrayLength()!=2||args[0].GetProperty("kind").GetString()!="symbol"||args[0].GetProperty("value").GetString()!="time"||
                args[1].GetProperty("kind").GetString()!="number"||!int.TryParse(args[1].GetProperty("value").GetString(),out int time)||
                time!=r.GetProperty("triggerTime").GetInt32())
                throw new ArgumentException("Guard receipt activation time drift.");
            ValidateClockSource(r);
            int Timer(string k)=>r.GetProperty(k).GetInt32();
            if(Timer("hitTime")<0||
                m.Attacks.Select(x=>x.ContactGroup).Distinct().Count()!=1||
                m.Attacks.Any(a=>a.BlockKnockback!=Knockback(p.State)||a.DynamicGuardDamage!=null||
                    a.BlockstunFrames!=Math.Max(1,Timer("hitTime"))||a.GuardDamage!=Timer("guardDamage")||
                    a.GetPowerGuard!=Timer("attackerPower")||a.GivePowerGuard!=Timer("receiverPower")||
                    a.ResolveMeleeHitstop(true)!=new HitstopPair(Timer("attackerPause"),Timer("shakeTime"))))
                throw new ArgumentException("Guard receipt differs from actual generated contact.");
        }
    }
    // The old single-timer carrier has no independent slide/ctrl or
    // omitted-field semantics. Recompute from the source literal receipt.
    private static void ValidateClockSource(JsonElement r)
    {
        int Value(string k)=>r.GetProperty(k).GetInt32();
        var origins=r.GetProperty("origins");
        float vel=r.GetProperty("guardVelocity").GetSingle();
        if(!r.TryGetProperty("clockSource",out var raw))
        {
            if(Value("hitTime")==0||Value("slideTime")!=Value("hitTime")||Value("ctrlTime")!=Value("slideTime")||
                vel!=0&&origins.GetProperty("velocity").GetString()=="ground.velocity")
                throw new ArgumentException("Missing independent source guard clocks.");
            return;
        }
        int? Opt(string k){var v=raw.GetProperty(k);if(v.ValueKind==JsonValueKind.Null)return null;
            int n=v.GetInt32();return n is >=0 and <=600?n:throw new ArgumentException("Unproved authored guard timer.");}
        float? Scalar(string k){var v=raw.GetProperty(k);if(v.ValueKind==JsonValueKind.Null)return null;float n=v.GetSingle();
            return float.IsFinite(n)&&Math.Abs(n)<=32?n:throw new ArgumentException("Unproved authored guard velocity.");}
        int[] Pair(JsonElement v)
        {
            if(v.ValueKind!=JsonValueKind.Array||v.GetArrayLength()!=2)throw new ArgumentException("Unproved authored guard pause.");
            var p=v.EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            if(p.Any(x=>x<0||x>600))throw new ArgumentException("Unproved authored guard pause.");
            return p;
        }
        var ordinary=Pair(raw.GetProperty("ordinaryPause"));var authored=raw.GetProperty("guardPause");
        var guard=authored.ValueKind==JsonValueKind.Null?ordinary:Pair(authored);
        var ground=Opt("groundSlide");var hit=Opt("guardHit");var slide=Opt("guardSlide");var control=Opt("guardCtrl");
        var gv=Scalar("guardVelocity");var groundV=Scalar("groundVelocity");
        int resolvedHit=hit??ground??0,resolvedSlide=slide??resolvedHit,resolvedCtrl=control??resolvedSlide;
        bool Origin(string key,string expected)=>origins.GetProperty(key).GetString()==expected;
        if(resolvedHit!=Value("hitTime")||resolvedSlide!=Value("slideTime")||resolvedCtrl!=Value("ctrlTime")||
            guard[0]!=Value("attackerPause")||guard[1]!=Value("shakeTime")||
            (gv??groundV??0)!=vel||
            !Origin("hitTime",hit.HasValue?"guard.hittime":"ground.slidetime")||
            !Origin("groundSlide",ground.HasValue?"ground.slidetime":"zero-constructor")||
            !Origin("slideTime",slide.HasValue?"guard.slidetime":"guard.hittime")||
            !Origin("ctrlTime",control.HasValue?"guard.ctrltime":"guard.slidetime")||
            !Origin("pause",authored.ValueKind==JsonValueKind.Null?"pausetime":"guard.pausetime")||
            !Origin("velocity",gv.HasValue?"guard.velocity":"ground.velocity"))
            throw new ArgumentException("Resolved source guard clock drift.");
    }

    internal (int Damage,int AttackerPower,int ReceiverPower) Payment(int state)
    {
        var r=_attacks[state];
        return (r.GetProperty("guardDamage").GetInt32(),r.GetProperty("attackerPower").GetInt32(),r.GetProperty("receiverPower").GetInt32());
    }
    internal FixedPoint Knockback(int state)
    {
        var raw=_attacks[state];
        float v=raw.GetProperty("guardVelocity").GetSingle();
        if(!float.IsFinite(v)||v>0||v< -8||v!=MathF.Truncate(v)||
            v!=0&&(raw.GetProperty("hitTime").GetInt32()>16||
                raw.GetProperty("origins").GetProperty("velocity").GetString() is not ("guard.velocity" or "ground.velocity")||
                !raw.TryGetProperty("motionCornerpush",out var corner)||corner.GetInt32()!=0))
            throw new ArgumentException("Unproved source guard velocity.");
        return FixedPoint.FromInt((int)-v);
    }
    internal bool IsZeroPayment(int state)=>Payment(state)==(0,0,0);
    internal int Site(int state)=>_attacks[state].GetProperty("controllerIndex").GetInt32();
    internal SourceCommonGuardContactProgram Bind(int state,SourceGuardContactOwner receiver)
    {
        if(!_attacks.TryGetValue(state,out var r))throw new ArgumentException("Missing actual attacker receipt.");
        var receipt=JsonNode.Parse(r.GetRawText())!.AsObject();
        foreach(var key in new[]{"receiverFile","receiverLine","receiverSha256"})
            receipt[key]=JsonNode.Parse(receiver._owner.GetProperty(key).GetRawText());
        foreach(var key in new[]{"standFriction","crouchFriction"})
        {
            string? origin=r.GetProperty("origins").GetProperty(key).GetString();
            if(origin=="receiver")receipt[key]=JsonNode.Parse(receiver._owner.GetProperty(key).GetRawText());
            else if(origin!="hitdef")throw new ArgumentException("Unproved friction provenance.");
        }
        var composed=new JsonObject{
            ["format"]=1,["charSha256"]=_owner.GetProperty("charSha256").GetString(),["receipt"]=receipt,
            ["guardHit"]=JsonNode.Parse(receiver._owner.GetProperty("guardHit").GetRawText()),
            ["dependencyClosed"]=false,["finalLinked"]=false};
        return SourceCommonGuardContactProgram.Parse(JsonSerializer.SerializeToElement(composed));
    }
}

/// <summary>An actual collision reached the source-owned guard reaction
/// boundary. No BattleStepResult is committed: the host still rejects it.</summary>
public sealed class SourceGuardContactBoundaryException : ArgumentException
{
    public int Frame {get;}
    public int AttackerSeat {get;}
    public int SourceState {get;}
    public int HitDefSite {get;}
    public int InitialAttackerPause {get;}
    public int ProposedGuardDamage {get;}
    public int ProposedAttackerPower {get;}
    public int ProposedReceiverPower {get;}
    public SourceGuardClockFrame InitialReaction {get;}
    internal SourceGuardContactBoundaryException(int frame,int attacker,int state,int site,int pause,int damage,int gain,int give,SourceGuardClockFrame reaction)
        : base("Source-owned guard contact reached; live reaction not linked.")
    {Frame=frame;AttackerSeat=attacker;SourceState=state;HitDefSite=site;InitialAttackerPause=pause;
     ProposedGuardDamage=damage;ProposedAttackerPower=gain;ProposedReceiverPower=give;InitialReaction=reaction;}
}
