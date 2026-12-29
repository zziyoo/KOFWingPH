using NewKOF.BattleCore.Numerics;
using System.Globalization;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceActualHit(SourceActualContactBoundary Boundary,SourceGroundHitClockFrame Clock,
    int Damage,int AttackPower,int ReceivePower,bool Paid=false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceActualHitOrigin? Origin {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? VoiceRoll {get;init;}
}
public sealed record SourceActualHitOrigin(uint AttackerX,uint ReceiverX,int IdleAirTime,int InitialFreeze)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Interrupted {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Mutual {get;init;}
    // The paid predecessor remains in the session with its actual, nonterminal clock.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? RehitFrom {get;init;}
}

public sealed partial class SourceActualNeutralProgram
{
    private SourceCommonGroundHitProgram? _hitBody;
    private int _damage,_attackPower,_receivePower,_pause,_shake,_hitTime,_slide,_groundType,_animType;
    private uint _stand,_crouch;
    private float _hitVelocity;
    internal bool HasContactSettlement=>_hitBody is not null;
    internal bool HasContactRecovery {get;private set;}

    private void ParseSettlement(JsonElement proof,Dictionary<string,string?> payload,JsonElement document)
    {
        if(!HasContactGeometry||!HasQuietSettlement&&document.GetProperty("version").GetString()?.ToLowerInvariant()!="06,14,2003b"||
            proof.GetProperty("constantsSha256").GetString()!="bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081"||
            proof.GetProperty("attack").GetInt32()!=100||proof.GetProperty("defence").GetInt32()!=100||
            payload["attr"]!.Replace(" ","").ToUpperInvariant()!="S,NA"||(AttackState==200||HasQuietNear?(payload["hitflag"]!.ToUpperInvariant()!="MAF"||
            payload["ground.type"]!.ToLowerInvariant()!="high"||payload["animtype"]!.ToLowerInvariant()!="light"||
            payload["priority"]!.Split(',')[1].Trim().ToLowerInvariant()!="hit"):
            (AttackState==201?(payload.ContainsKey("hitflag")||!int.TryParse(payload["priority"],out int priority)||priority is <1 or >7||
                payload["ground.type"]!.ToLowerInvariant()!="high"||payload["animtype"]!.ToLowerInvariant()!="light"):
            (payload.ContainsKey("hitflag")||payload.ContainsKey("priority")||payload["ground.type"]!.ToLowerInvariant()!="low"||
            payload["animtype"]!.ToLowerInvariant()!="medium"))))
            throw new ArgumentException("Unproved normal contact settlement proof.");
        if(AttackState!=200&&!HasQuietNear&&!payload.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(new[]{
            "attr","animtype","damage","guardflag","pausetime","sparkno","guard.sparkno","sparkxy","hitsound","guardsound",
            "ground.type","ground.slidetime","ground.hittime","ground.velocity","air.velocity","air.hittime"}.Concat(AttackState==201?new[]{"priority"}:Array.Empty<string>())))
            throw new ArgumentException("Unproved alternate HitDef field inventory.");
        int[] Pair(string key)=>payload[key]!.Split(',').Select(v=>int.Parse(v.Trim(),CultureInfo.InvariantCulture)).ToArray();
        int Scalar(string key)=>int.Parse(payload[key]!,CultureInfo.InvariantCulture);
        _groundType=AttackState==230?2:1;_animType=AttackState==230?1:0;
        var dmg=AttackState!=200&&!HasQuietNear?new[]{Scalar("damage"),0}:Pair("damage");var pause=Pair("pausetime");
        _damage=dmg[0];_pause=pause[0];_shake=pause[1];_hitTime=checked(Scalar("ground.hittime")+1);_slide=Scalar("ground.slidetime");
        var velocity=payload["ground.velocity"]!.Split(',');
        if(HasQuietSettlement&&(velocity.Length!=2||float.Parse(velocity[1],CultureInfo.InvariantCulture)!=0))throw new ArgumentException("Unproved quiet ground vertical velocity.");
        _hitVelocity=float.Parse(HasQuietSettlement?velocity[0]:payload["ground.velocity"]!,CultureInfo.InvariantCulture);
        var power=proof.GetProperty("multipliers");
        float attack=power.GetProperty("default.attack.lifetopowermul").GetSingle(),receive=power.GetProperty("default.gethit.lifetopowermul").GetSingle();
        if(attack!=0.7f||receive!=0.6f||dmg.Length!=2||dmg[1]!=0||pause.Length!=2||_damage<1||_damage>=SourceLife||
            _pause is <2 or >90||_shake is <2 or >90||_hitTime is <2 or >200||_slide is <0 or >200||!float.IsFinite(_hitVelocity)||_hitVelocity is >=0 or < -32)
            throw new ArgumentException("Unproved normal contact literal payment.");
        _attackPower=(int)(attack*_damage);_receivePower=(int)(receive*_damage);
        _stand=proof.GetProperty("standFriction").GetUInt32();_crouch=proof.GetProperty("crouchFriction").GetUInt32();
        var body=proof.GetProperty("groundHit");var owner=body.GetProperty("program");
        if(owner.GetProperty("airSha256").GetString()!=document.GetProperty("airSha256").GetString()||
            owner.GetProperty("ownerSha256").GetString()!=document.GetProperty(HasQuietSettlement?"quietInput":"horizontalInput").GetProperty("carrier").GetProperty("sha256").GetString())
            throw new ArgumentException("Unproved actual receiver product owner.");
        _hitBody=SourceCommonGroundHitProgram.Parse(body);
        if(HasQuietSettlement&&proof.TryGetProperty("recoveryScope",out _)!=HasQuietRecovery)throw new ArgumentException("Quiet recovery marker drift.");
        if(proof.TryGetProperty("recoveryScope",out var recovery))
        {
            if(HasQuietSettlement&&!HasQuietRecovery||recovery.GetString()!="single-ground-return-v1")throw new ArgumentException("Unknown actual hit recovery domain.");
            HasContactRecovery=true;
        }
        if(proof.TryGetProperty("sessionScope",out var session))
        {
            if(HasQuietRecovery&&!HasQuietSession||!HasContactRecovery||!_sessionWalk||session.GetString()!="bounded-four-contacts-v1")
                throw new ArgumentException("Unproved actual session scope.");
            HasContactSession=true;
        }
        else if(_sessionWalk||HasQuietSession)throw new ArgumentException("Walk contact proof without session ownership.");
    }
    private SourceGroundHitClock BindActualHit(int facing,SourceActualNeutralProgram? receiver=null)
    {
        var target=receiver??this;
        if(_hitBody is null||target._hitBody is null)throw new ArgumentException("Actual hit settlement disabled.");
        string owner=receiver==null?_owner:Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(_owner+":"+target._owner)));
        return new(target._hitBody,new(_groundType,_animType,Bits(_hitVelocity*facing),facing,_slide,target._stand,target._crouch),_shake,_hitTime,_pause-1,owner);
    }
    private (int Element,int Tick) FirstStrike()
    {
        var air=_contactAir[AttackState];
        int first=Array.FindIndex(air.Attack,boxes=>boxes.Length>0);
        if(first<0)throw new ArgumentException("Missing strike geometry.");
        return (first+1,air.Durations.Take(first).Sum());
    }
    private bool ActualActivationAtContact(SourceActualNeutralFrame attacker,SourceActualContactBoundary boundary)
    {
        if(!HasQuietSettlement)return attacker.Attack?.ActivatedFrame==boundary.Frame;
        if(attacker.Attack is not {HitDefActive:true,ActivatedFrame:int activation} a)return false;
        var (element,start)=FirstStrike();
        return activation==a.EntryFrame+_activationTick&&boundary.Frame==a.EntryFrame+start&&attacker.AirTime==start+1&&boundary.AttackElement==element;
    }
    private void CommitActualHit(ref SourceActualNeutralFrame a,ref SourceActualNeutralFrame b,SourceActualContactBoundary boundary)
    {
        if(!HasContactSettlement)throw new SourceActualContactBoundaryException(boundary);
        var attacker=boundary.Attacker==0?a:b;var to=boundary.Attacker==0?b:a;
        if(HasContactSession&&(attacker.Session?.Count??0)>=SessionLimit)throw new ArgumentException("Actual contact session limit reached.");
        if(attacker.Power!=PriorPower(attacker)||to.Power!=PriorPower(to)||PriorDamage(to)+_damage>=SourceLife||
            !ActualActivationAtContact(attacker,boundary)||to.State!=0||attacker.ContactFreeze!=0||to.Hit!=null)
            throw new ArgumentException("Unproved first isolated actual hit.");
        var clock=BindActualHit(to.Facing).Enter(false);
        attacker=attacker with{ContactFreeze=_pause-1};
        to=to with{State=5000,PreviousState=0,Time=0,Hit=new(boundary,clock,_damage,_attackPower,_receivePower)
            {Origin=HasContactRecovery?new(attacker.PositionX,to.PositionX,to.AirTime,_pause-1):null}};
        if(boundary.Attacker==0){a=attacker;b=to;}else{a=to;b=attacker;}
    }
    private void ValidateActualHit(SourceActualNeutralFrame f,SourceActualNeutralProgram? receiver=null)
    {
        var h=f.Hit??throw new ArgumentException("Missing actual source reaction.");
        var bound=BindActualHit(f.Facing,receiver);
        var expected=bound.Enter(false);
        uint? pos=h.Origin?.ReceiverX;
        int n=h.Clock.ActiveTicks;
        if((receiver??this).HasQuietSession?(n>=2?h.VoiceRoll is null or <0 or >30:h.VoiceRoll!=null):h.VoiceRoll!=null)throw new ArgumentException("Unproved voice roll receipt.");
        if(HasContactRecovery!=(h.Origin!=null)||n<0||n>600||!HasContactRecovery&&n>1||h.Paid!=(n>0))
            throw new ArgumentException("Actual reaction extent drift.");
        if(h.Origin is {} origin&&(!SourceFloat32.Finite(origin.ReceiverX)||!SourceFloat32.Finite(origin.AttackerX)||
            origin.Mutual && (!origin.Interrupted || !HasContinuous || receiver?.HasContinuous!=true) ||
            origin.InitialFreeze!=(origin.Mutual?0:_pause-1)||!ValidImpactAir(receiver??this,origin)))throw new ArgumentException("Invalid actual origin.");
        for(int i=0;i<n;i++)
        {
            var tick=bound.Step(expected,false);
            if(tick.Reaction.ReturnState!=null)throw new ArgumentException("Actual active cursor beyond return.");
            expected=tick.After;
            if(pos is uint x)pos=SourceFloat32.Add(x,f.Facing==1?tick.Reaction.LocalDisplacementX:SourceFloat32.Negate(tick.Reaction.LocalDisplacementX));
        }
        if(WallHit(h) && pos is uint raw)pos=ScreenX(raw);
        bool terminal=h.Clock.Reaction.TerminalRequested;
        if(terminal)
        {
            if(!HasContactRecovery||bound.Step(expected,false) is not {Reaction.ReturnState:0} end)throw new ArgumentException("Unproved actual return.");
            expected=end.After;
        }
        var rx=expected.Reaction;
        int state=terminal?0:rx.State;
        bool counter=h.Origin?.Interrupted==true;
        if(counter && h.Origin?.Mutual!=true && (receiver is not {HasCastSession:true,HasQuietSource:true} || h.Origin!.IdleAirTime!=1))
            throw new ArgumentException("Unverified interrupted attack.");
        var prior=h.Origin?.RehitFrom is int id?InterruptedPose(receiver??this,f,id,h.Boundary.Frame):null;
        int previous=terminal?5001:rx.State==5001?5000:prior!=null?5001:counter?200:0;
        int time=terminal?1:rx.Time;
        int animation=terminal?0:h.Paid?rx.Animation:prior?.Animation??(counter?200:0);
        int? air=terminal?1:h.Paid?rx.ControlTick:prior?.AirTime??h.Origin?.IdleAirTime;
        if(h.Boundary.SourceOwner!=_owner||h.Boundary.ReceiverOwner!=receiver?.Owner||h.Boundary.HitDefPayloadSha256!=_contactPayloadSha||
            h.Damage!=_damage||h.AttackPower!=_attackPower||h.ReceivePower!=_receivePower||h.Clock!=expected||
            f.State!=state||f.PreviousState!=previous||f.Time!=time||f.Power!=Math.Min(3000,PriorPower(f)+(h.Paid?_receivePower+(h.Origin?.Mutual==true?receiver!._attackPower:0):0))||
            f.Animation!=animation||air.HasValue&&f.AirTime!=air.Value||f.ContactFreeze!=0||f.Attack!=null||
            f.VelocityX!=(terminal?0:!h.Paid && prior!=null?prior.VelocityX:rx.VelocityX)||pos.HasValue&&f.PositionX!=pos.Value)
            throw new ArgumentException("Actual hit receipt drift.");
    }
    private SourceActualHit? ValidateHitPair(SourceActualNeutralPair pair,HashSet<string> a,HashSet<string> b)
    {
        var hit=pair.P1.Hit??pair.P2.Hit;
        if(hit is null)
        {
            if(pair.P1.ContactFreeze!=0||pair.P2.ContactFreeze!=0)throw new ArgumentException("Actual pause without receiver.");
            return null;
        }
        var attacker=hit.Boundary.Attacker==0?pair.P1:pair.P2;var to=hit.Boundary.Attacker==0?pair.P2:pair.P1;
        if(HasContactRecovery)
        {
            if(a.Count!=0||b.Count!=0||to.Hit!=hit||attacker.Hit!=null||hit.Boundary.Attacker is <0 or >1||
                hit.Boundary.Defender!=1-hit.Boundary.Attacker||hit.Clock.Reaction.TerminalRequested&&!HasContactSession||hit.Origin is not {} origin)
                throw new ArgumentException("Unproved actual recovery continuation.");
            int ticks=hit.Clock.ActiveTicks;
            int elapsed=Math.Min(ticks,_pause-1),active=ticks-elapsed+(hit.Clock.Reaction.TerminalRequested?1:0);
            int contactTick=HasQuietRecovery?_contactAir[AttackState].Durations.Take(hit.Boundary.AttackElement-1).Sum():_activationTick;
            int bodyTime=contactTick+1+active;
            bool done=bodyTime>Duration(AttackState);
            if(pair.Frame!=hit.Boundary.Frame+1+ticks+(hit.Clock.Reaction.TerminalRequested?1:0)||attacker.ContactFreeze!=_pause-1-elapsed||
                attacker.Power!=Math.Min(3000,PriorPower(attacker)+(hit.Paid?_attackPower:0))||attacker.PositionX!=origin.AttackerX||attacker.VelocityX!=0||
                attacker.State!=(done?0:AttackState)||attacker.Time!=(done?bodyTime-Duration(AttackState):bodyTime)||
                (!done&&(attacker.Attack?.ActivatedFrame!=hit.Boundary.Frame-contactTick+_activationTick||attacker.AirTime!=bodyTime))||
                (done&&attacker.PreviousState!=AttackState))
                throw new ArgumentException("Actual recovery attacker clock drift.");
            var contactAttacker=attacker with{State=AttackState,Animation=AttackState,AirTime=contactTick+1,
                Attack=new(hit.Boundary.Frame-contactTick,_juggle,_priority,_hitSite,true,hit.Boundary.Frame-contactTick+_activationTick)};
            var contactReceiver=to with{State=0,Animation=0,AirTime=origin.IdleAirTime,PositionX=origin.ReceiverX,Hit=null};
            if(HasQuietRecovery&&!ActualActivationAtContact(contactAttacker,hit.Boundary)||FindContactBoundary(hit.Boundary.Attacker==0?contactAttacker:contactReceiver,hit.Boundary.Attacker==0?contactReceiver:contactAttacker,hit.Boundary.Frame)!=hit.Boundary)
                throw new ArgumentException("Actual recovered contact geometry drift.");
            return hit;
        }
        if(hit.Paid||a.Count!=0||b.Count!=0||to.Hit!=hit||attacker.Hit!=null||
            hit.Boundary.Attacker is <0 or >1||hit.Boundary.Defender!=1-hit.Boundary.Attacker||
            attacker.ContactFreeze!=_pause-1||!ActualActivationAtContact(attacker,hit.Boundary)||
            pair.Frame!=hit.Boundary.Frame+1||attacker.Power!=0)
            throw new ArgumentException("Unproved actual hit continuation.");
        // Reconstruct the pre-collision displayed cursor and verify the
        // geometry receipt, rather than accepting a forged pending owner.
        var before=to with{State=0,Time=to.AirTime,Hit=null};
        var x=hit.Boundary.Attacker==0?attacker:before;var y=hit.Boundary.Attacker==0?before:attacker;
        if(FindContactBoundary(x,y,hit.Boundary.Frame)!=hit.Boundary)
            throw new ArgumentException("Actual pending collision drift.");
        return hit;
    }
}
