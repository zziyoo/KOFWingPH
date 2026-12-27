using System.Globalization;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceActualHit(SourceActualContactBoundary Boundary,SourceGroundHitClockFrame Clock,
    int Damage,int AttackPower,int ReceivePower,bool Paid=false);

public sealed partial class SourceActualNeutralProgram
{
    private SourceCommonGroundHitProgram? _hitBody;
    private int _damage,_attackPower,_receivePower,_pause,_shake,_hitTime,_slide;
    private uint _stand,_crouch;
    private float _hitVelocity;
    internal bool HasContactSettlement=>_hitBody is not null;

    private void ParseSettlement(JsonElement proof,Dictionary<string,string?> payload,JsonElement document)
    {
        if(!HasContactGeometry||document.GetProperty("version").GetString()?.ToLowerInvariant()!="06,14,2003b"||
            proof.GetProperty("constantsSha256").GetString()!="bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081"||
            proof.GetProperty("attack").GetInt32()!=100||proof.GetProperty("defence").GetInt32()!=100||
            payload["attr"]!.Replace(" ","").ToUpperInvariant()!="S,NA"||payload["hitflag"]!.ToUpperInvariant()!="MAF"||
            payload["ground.type"]!.ToLowerInvariant()!="high"||payload["animtype"]!.ToLowerInvariant()!="light"||
            payload["priority"]!.Split(',')[1].Trim().ToLowerInvariant()!="hit")
            throw new ArgumentException("Unproved normal contact settlement proof.");
        int[] Pair(string key)=>payload[key]!.Split(',').Select(v=>int.Parse(v.Trim(),CultureInfo.InvariantCulture)).ToArray();
        int Scalar(string key)=>int.Parse(payload[key]!,CultureInfo.InvariantCulture);
        var dmg=Pair("damage");var pause=Pair("pausetime");
        _damage=dmg[0];_pause=pause[0];_shake=pause[1];_hitTime=checked(Scalar("ground.hittime")+1);_slide=Scalar("ground.slidetime");
        _hitVelocity=float.Parse(payload["ground.velocity"]!,CultureInfo.InvariantCulture);
        var power=proof.GetProperty("multipliers");
        float attack=power.GetProperty("default.attack.lifetopowermul").GetSingle(),receive=power.GetProperty("default.gethit.lifetopowermul").GetSingle();
        if(attack!=0.7f||receive!=0.6f||dmg.Length!=2||dmg[1]!=0||pause.Length!=2||_damage<1||_damage>=SourceLife||
            _pause is <2 or >90||_shake is <2 or >90||_hitTime is <2 or >200||_slide is <0 or >200||!float.IsFinite(_hitVelocity)||_hitVelocity is >=0 or < -32)
            throw new ArgumentException("Unproved normal contact literal payment.");
        _attackPower=(int)(attack*_damage);_receivePower=(int)(receive*_damage);
        _stand=proof.GetProperty("standFriction").GetUInt32();_crouch=proof.GetProperty("crouchFriction").GetUInt32();
        var body=proof.GetProperty("groundHit");var owner=body.GetProperty("program");
        if(owner.GetProperty("airSha256").GetString()!=document.GetProperty("airSha256").GetString()||
            owner.GetProperty("ownerSha256").GetString()!=document.GetProperty("horizontalInput").GetProperty("carrier").GetProperty("sha256").GetString())
            throw new ArgumentException("Unproved actual receiver product owner.");
        _hitBody=SourceCommonGroundHitProgram.Parse(body);
    }
    private SourceGroundHitClock BindActualHit(int facing)
    {
        if(_hitBody is null)throw new ArgumentException("Actual hit settlement disabled.");
        return new(_hitBody,new(1,0,Bits(_hitVelocity*facing),facing,_slide,_stand,_crouch),_shake,_hitTime,_pause-1,_owner);
    }
    private void CommitActualHit(ref SourceActualNeutralFrame a,ref SourceActualNeutralFrame b,SourceActualContactBoundary boundary)
    {
        if(!HasContactSettlement)throw new SourceActualContactBoundaryException(boundary);
        var attacker=boundary.Attacker==0?a:b;var to=boundary.Attacker==0?b:a;
        if(attacker.Power!=0||to.Power!=0||attacker.Attack?.ActivatedFrame!=boundary.Frame||to.State!=0||attacker.ContactFreeze!=0||to.Hit!=null)
            throw new ArgumentException("Unproved first isolated actual hit.");
        var clock=BindActualHit(to.Facing).Enter(false);
        attacker=attacker with{ContactFreeze=_pause-1};
        to=to with{State=5000,PreviousState=0,Time=0,Hit=new(boundary,clock,_damage,_attackPower,_receivePower)};
        if(boundary.Attacker==0){a=attacker;b=to;}else{a=to;b=attacker;}
    }
    private void ValidateActualHit(SourceActualNeutralFrame f)
    {
        var h=f.Hit??throw new ArgumentException("Missing actual source reaction.");
        var bound=BindActualHit(f.Facing);
        var expected=bound.Enter(false);
        if(h.Paid)expected=bound.Step(expected,false).After;
        if(h.Boundary.SourceOwner!=_owner||h.Boundary.HitDefPayloadSha256!=_contactPayloadSha||
            h.Damage!=_damage||h.AttackPower!=_attackPower||h.ReceivePower!=_receivePower||h.Clock!=expected||
            f.State!=5000||f.PreviousState!=0||f.Time!=expected.Reaction.Time||f.Power!=(h.Paid?_receivePower:0)||
            f.Animation!=(h.Paid?expected.Reaction.Animation:0)||h.Paid&&f.AirTime!=expected.Reaction.ControlTick||f.ContactFreeze!=0||f.Attack!=null)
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
        if(hit.Paid||a.Count!=0||b.Count!=0||to.Hit!=hit||attacker.Hit!=null||
            hit.Boundary.Attacker is <0 or >1||hit.Boundary.Defender!=1-hit.Boundary.Attacker||
            attacker.ContactFreeze!=_pause-1||attacker.Attack?.ActivatedFrame!=hit.Boundary.Frame||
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
