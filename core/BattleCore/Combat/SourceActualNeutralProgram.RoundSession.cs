using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal const string SessionDigest="D10BAFE30EC0E62EFB607848A42FDC7AAB702FCB1D1A94752D151F9419DB2CBC";
    private DuelLibrary? _session;
    internal bool HasRoundSession=>_session!=null;

    private sealed record DuelLibrary(SourceDuelContact Contact,SourceOwnedGuard OwnGuard,
        SourcePeerGuard PeerGuard,SourceActualNeutralProgram Near)
    {
        internal SpecialLibrary? Special {get;init;}
        internal CaptureLibrary? Capture {get;init;}
        internal GroundLibrary? Ground {get;init;}
        internal SourceJump? Air {get;init;}

        // Near and far variants on each side have identical economic
        // terms (checked at load). A contact is payable on the next action.
        internal void ValidateLedger(SourceActualNeutralHostState a,SourceActualNeutralHostState b)
        {
            if((a.OwnedRound!.Match?.Special!=null)!=(Special!=null)||
               (b.OwnedRound!.Match?.Special!=null)!=(Special!=null))
                throw new ArgumentException("Unmatched special session.");
            var receipt=(a.OwnedRound.Foreign?a:b).OwnedRound!.Match?.Special?.Attack;
            var capture=ValidateCapture(Capture,a.OwnedRound.Foreign?b:a,a.OwnedRound.Foreign?a:b);
            int caught=capture is {Acquired:>=0}?1:0;
            if(Special!=null&&capture==null)ValidateSpecial(Special,a.OwnedRound.Foreign?a:b,a.OwnedRound.Foreign?b:a);
            int grabs=receipt?.Contacts.Count(c=>!c.Guarded)??0;
            int guards=receipt?.Contacts.Count(c=>c.Guarded)??0;
            void Verify(SourceActualNeutralHostState actor,SourceActualNeutralHostState target)
            {
                var x=actor.OwnedRound!;
                var y=target.OwnedRound!;
                if(Ground?.Moves.SweepOwner!=null)ValidateSweepHistory(Ground.Moves,actor,target);
                if(Ground?.Moves.BorrowOwner!=null)ValidateBorrowHistory(Ground.Moves,actor,target);
                if(x.Sweep is {} sweep&&
                   (Ground?.Moves.SweepOwner==null||sweep.ContactFrame!=y.LastContact||
                    y.Match?.Normals?.Contacts.LastOrDefault() is not {Guarded:false} sr||
                    sr.Frame!=sweep.ContactFrame||sr.State!=sweep.State||
                    !Ground.Moves.IsSweep(!y.Foreign,sweep.State)||
                    x.Duel?.StruckVelocityX!=sweep.OriginVelocityX))
                    throw new ArgumentException("Sweep receiver lost directed contact authority.");
                if((Ground!=null)!=(x.Match?.Normals!=null)||(Ground!=null)!=(y.Match?.Normals!=null)||
                   Ground!=null&&(x.Match!.Normals!.Moves!=Ground.Moves.Identity||y.Match!.Normals!.Moves!=Ground.Moves.Identity))
                    throw new ArgumentException("Ground command and receipt libraries must match the session.");
                var own=Contact.Hit(!x.Foreign);
                var other=Contact.Hit(x.Foreign);
                int Hits(SourceOwnedRound d)=>d.Received-(d.Foreign?caught:grabs)-(d.Reaction is {ActiveTicks:0}||d.Sweep is {ActiveTicks:0}||d.BorrowedNormal is {Cursor.ActiveTicks:0}||d.Match?.Lethal is {ActiveTicks:0}?1:0);
                int Blocks(SourceOwnedRound d)=>d.Blocked-(d.Foreign?0:guards)-(d.GuardHit is {ActiveTicks:0}&&d.Duel!.OriginState!=1010?1:0);
                int power=(x.Match?.OpeningPower??0)+own.AttackPower*Hits(y)+own.GuardAttackPower*Blocks(y)+
                    other.ReceivePower*Hits(x)+other.GuardReceivePower*Blocks(x);
                int frozen=(x.Hits*Math.Max(0,own.Pause-1)+x.Blocks*Math.Max(0,own.GuardPause-1))-actor.Root.ContactFreeze;
                int damage=Hits(x)*Contact.Damage(x.Foreign,other.Damage);
                if(capture!=null)
                {
                    if(x.Foreign)damage+=capture.Damage;
                    else
                    {
                        power+=Capture!.Body.EntryPower;
                        frozen-=caught*Math.Max(0,own.Pause-1);
                    }
                }
                if((x.Foreign?y:x).Match?.AirHitFrame is >=0 and int edge)
                {
                    var h=Air?.AirHit??throw new ArgumentException("Missing aerial authority.");
                    if(!x.Foreign)frozen+=h.Pause-1-Math.Max(0,own.Pause-1);
                    // Attack and receiver power are committed in different
                    // queue slots on the first action following contact.
                    if(actor.Frame>edge+1)
                    {
                        if(x.Foreign)
                        {
                            damage+=Contact.Damage(true,h.Damage)-Contact.Damage(true,other.Damage);
                            power+=h.ReceivePower-other.ReceivePower;
                        }
                        else power+=h.AttackPower-own.AttackPower;
                    }
                }
                if(receipt!=null)
                {
                    var lib=Special!;
                    if(x.Foreign)
                    {
                        power+=lib.Body.EntryPower;
                        frozen-=grabs*Math.Max(0,own.Pause-1)+guards*Math.Max(0,own.GuardPause-1);
                    }
                    foreach(var c in receipt.Contacts)
                    {
                        var h=lib.Body.Guard(c.Site).Payment;
                        if(c.Guarded)
                        {
                            if(x.Foreign)frozen+=Math.Max(0,h.GuardPause-1);
                            if(actor.Frame<=c.Frame+1)continue;
                            power+=x.Foreign?h.GuardAttackPower:h.GuardReceivePower;
                            if(!x.Foreign)damage+=h.Damage;
                        }
                        else
                        {
                            if(x.Foreign&&actor.Frame>c.Frame+1)power+=lib.Throw.OwnerPower;
                            if(!x.Foreign&&receipt.Released>=0)damage+=lib.Throw.ThrowDamage;
                        }
                    }
                }
                bool latestNormal=false;
                if(Ground!=null)
                {
                    if(Ground.Moves.Identity==SourceGroundNormals.ExchangeDigest)
                        Ground.Moves.ValidateSites(actor,target);
                    // Replace the legacy near/far terms exactly once per
                    // extended receipt. The just-queued hit has not paid yet.
                    if(Ground.Moves.MultiGap(x.Foreign,x.Duel!.OriginState)>0||
                       x.Match!.Normals!.Contacts.Any(c=>Ground.Moves.MultiGap(!x.Foreign,c.State)>0)||
                       y.Match!.Normals!.Contacts.Any(c=>Ground.Moves.MultiGap(!y.Foreign,c.State)>0))
                        throw new ArgumentException("Noncontact ground body cannot own a payment receipt.");
                    int prior=x.Match!.Clock.StartFrame-1,hits=0,blocks=0;
                    foreach(var item in x.Match.Normals!.Contacts)
                    {
                        var h=Ground.Moves.Receipt(!x.Foreign,item).Payment;
                        bool guard=item.Guarded;
                        if(guard)blocks++;else hits++;
                        if(item.Frame<=prior||item.Frame>x.LastContact||hits>x.Hits||blocks>x.Blocks||
                           item.Frame==x.LastContact&&(y.Duel!.OriginState!=item.State||
                             actor.Root.Attack is {} active&&active.EntryFrame<=item.Frame&&
                             (actor.Root.State!=item.State||x.Guarded!=guard)))
                            throw new ArgumentException("Inconsistent ground receipt.");
                        prior=item.Frame;
                        frozen+=Math.Max(0,(guard?h.GuardPause:h.Pause)-1)-Math.Max(0,(guard?own.GuardPause:own.Pause)-1);
                        if(actor.Frame>item.Frame+1)
                            power+=guard?h.GuardAttackPower-own.GuardAttackPower:h.AttackPower-own.AttackPower;
                    }
                    foreach(var item in y.Match!.Normals!.Contacts)
                    {
                        var h=Ground.Moves.Receipt(x.Foreign,item).Payment;
                        if(item.Frame==y.LastContact)latestNormal=true;
                        if(actor.Frame<=item.Frame+1)continue;
                        power+=item.Guarded?h.GuardReceivePower-other.GuardReceivePower:h.ReceivePower-other.ReceivePower;
                        if(!item.Guarded)damage+=Contact.Damage(x.Foreign,h.Damage)-Contact.Damage(x.Foreign,other.Damage);
                    }
                    if(latestNormal!=Ground.Moves.Supports(x.Foreign,x.Duel!.OriginState))
                        throw new ArgumentException("Missing ground contact receipt.");
                }
                if(x.Damage!=Math.Min(x.Foreign?1200:1500,damage)||
                    actor.Root.Power!=power||power>=3000||
                    frozen!=x.Duel!.FrozenTicks||Hits(x)<0||Blocks(x)<0||
                    x.Duel.OriginState!=0&&!latestNormal&&(x.Foreign?x.Duel.OriginState is not(200 or 205)&&
                        !(x.Duel.OriginState==1500&&caught==1)&&!(x.Duel.OriginState==600&&y.Match?.AirHitFrame is >=0):
                        x.Duel.OriginState is not(200 or 201)&&!(x.Duel.OriginState==1010&&grabs+guards>0)))
                    throw new ArgumentException("Unbalanced hit, guard or freeze ledger.");
            }
            Verify(a,b);Verify(b,a);
        }

        // The defender's immutable receipt identifies the original HitDef
        // even after the attack has returned to idle or been cancelled.
        internal SourceGroundHit? SpecialGuard(SourceOwnedRound d)=>
            Special!=null&&d.Duel!.OriginState==1010&&d.Match!.Special!.GuardSite!=0?
                Special.Body.Guard(d.Match.Special.GuardSite) with{Fall=false,P2State=0}:null;

        internal SourceOwnedHitDef Incoming(SourceOwnedRound defender)
        {
            var d=defender.Duel!;
            if(SpecialGuard(defender) is {} guard)return guard.Payment;
            if(defender.Foreign&&d.OriginState==600&&Air!=null)return Air.AirHit;
            if(Ground?.Incoming(defender.Foreign,d) is {} hit)return hit.Payment;
            return Contact.Hit(defender.Foreign,d.OriginPrevious,d.OriginState);
        }
    }

    public static SourceActualNeutralProgram ParseRoundSession(byte[] battle,byte[] root,byte[] motion,
        byte[] mixed,byte[] peer,byte[] session)
    {
        if(Convert.ToHexString(SHA256.HashData(session))!=SessionDigest)
            throw new ArgumentException("Unknown two-library ground session.");
        var p=ParseMixedOwnedBattle(battle,root,motion,mixed,peer);
        using var doc=JsonDocument.Parse(session);
        var source=doc.RootElement;
        var contact=new SourceDuelContact(source.GetProperty("contact"));
        var near=Parse(source.GetProperty("nearProfile"));
        var q=p.Foreign!;
        if(near.AttackState!=201||!near.HasContactSession||near._archiveSha256!=q._archiveSha256||
           contact.Archive(true)!=p._archiveSha256||contact.Archive(false)!=q._archiveSha256||
           contact.MinimumGap!=p.SourceFront+q.SourceFront+1)
            throw new ArgumentException("Near or far library mismatch.");
        foreach(bool owned in new[]{true,false})
        {
            var far=contact.Hit(owned);
            var close=contact.Hit(owned,0,owned?205:201);
            if((far.Damage,far.AttackPower,far.ReceivePower,far.GuardAttackPower,far.GuardReceivePower,far.Pause,far.GuardPause)!=
               (close.Damage,close.AttackPower,close.ReceivePower,close.GuardAttackPower,close.GuardReceivePower,close.Pause,close.GuardPause))
                throw new ArgumentException("Independent payment terms require per-hit receipts.");
        }
        // Q49's 201 profile shares the Q63 authored globals and standing
        // library. Only the selected positive body is new.
        foreach(var state in new[]{-3,-2,-1,0})
            if(near._states[state].GetRawText()!=q._states[state].GetRawText())
                throw new ArgumentException("Near normal global or neutral source mismatch.");
        near._owner=q.Owner;
        var link=source.GetProperty("link");
        p._battle!.Links.Add((-1,link.GetProperty("line").GetInt32(),"changestate"),link.Clone());
        p._session=new(contact,p._battle.Guard.WithLow(source.GetProperty("ownedGuard")),
            new(source.GetProperty("peerGuard")),near);
        return p;
    }

    private static string Posture(SourceOwnedRound data)=>data.BorrowedNormal is {} bn?(bn.Cursor.State==231&&bn.Cursor.ActiveTicks>0?"A":bn.Cursor.State==231?"S":"L"):data.Sweep is {} sweep?(sweep.ActiveTicks==0?(data.Duel!.StruckState is 10 or 11 or 12 or 130 or 131?"C":"S"):sweep.Cursor.State is 5070 or 5071?"A":"L"):data.Match?.Special?.Recovery!=null?"L":
        data.Foreign&&data.Match?.Capture is {BorrowedTicks:>0,Landing:-1}&&data.Match.Special is {} b&&b.StateOwner!=b.Seat&&b.AirOwner==b.Seat?"A":data.Match?.Jump?.Posture??data.Match?.Lethal?.Posture??data.Guard?.Posture??data.GuardHit?.Reaction.Posture??data.Match?.Normals?.Posture??"S";
    private static string MoveType(SourceActualNeutralFrame f,SourceOwnedRound? round=null)=>round?.BorrowedNormal is {Cursor.State:231 or 232}?"H":f.State==100 && f.Pursuit?.Run!=null || f.Attack!=null||f.State is 600 or 1010 or 1012 or 1500 or 1501?"A":
        f.State is 1013 or 1014 or 1502 or 1406 or 5000 or 5001 or 5070 or 5071 or 5030 or 5035 or 5050 or 5100 or 5101 or 5110 or 5150 or 150 or 151 or 152 or 153?"H":"I";

    private void ValidateDuelCursor(SourceActualNeutralHostState host)
    {
        var s=_session!;
        var d=host.OwnedRound!;
        var f=host.Root;
        ValidateSweep(host);
        ValidateBorrowedNormal(host);
        bool normal=d.BorrowedNormal==null&&s.Ground?.Moves.Supports(!d.Foreign,f.State)==true;
        if(d.Match?.Normals is {} bank)
        {
            bool free=SourceCrouch.IsPose(f.State)&&d.Guard==null;
            if(free)s.Ground!.Crouch.Validate(f,d.Foreign);
            if(d.Duel!.Down&&d.Match.LastDown!=host.Frame-1||
               normal&&(f.Attack?.EntryFrame!=host.Punch!.LastPressFrame||
                   host.Punch.Held!=(bank.Button!=null)||d.Duel.Down&&host.LastDirection!=0)||
               bank.Posture!=(normal?s.Ground!.Moves.Posture(!d.Foreign,f.State):free&&f.State!=12?"C":"S")||
               bank.Button!=null&&(!normal||s.Ground!.Buttons[(!d.Foreign,f.State)]!=bank.Button)||
               free&&!d.Control||f.State is >=210 and <500&&!normal&&d.BorrowedNormal==null)
                throw new ArgumentException("Ground action posture, button or owner drift.");
        }
        if(f.Attack is {} attack)
        {
            var cursor=d.Duel!;
            bool touched=d.LastContact>=attack.EntryFrame;
            bool ordered=normal&&s.Ground!.Moves.Ordered(!d.Foreign,f.State);
            int contact=touched?host.Frame-d.LastContact-cursor.AttackPauseTicks:0;
            if(attack.EntryFrame<0||attack.EntryFrame>host.Punch!.LastPressFrame||
                d.Control!=(normal?s.Ground!.Moves.Control(!d.Foreign,f.State,f.Time):!d.Foreign&&d.Match?.Clock.Phase is not(3 or 4)&&s.Contact.Owned(f.State).Control(f.Time))||
                !ordered&&(d.MoveContact!=contact||touched&&contact<=0||!touched&&d.Guarded||
                attack.HitDefActive!=(attack.ActivatedFrame.HasValue&&!touched)))
                throw new ArgumentException("Invalid contact, cancellation or control window.");
            if(normal)s.Ground!.Moves.Validate(!d.Foreign,f,host.Frame,cursor.AttackPauseTicks,d.Guarded,BufferedNormal(f,d,attack.EntryFrame));
            else if(!d.Foreign)s.Contact.Owned(f.State).Validate(f,host.Frame);
            else
            {
                var body=f.State==201?s.Near:Foreign!;
                int elapsed=host.Frame-attack.EntryFrame;
                bool active=f.Time>body._activationTick;
                if(f.Time is <1||f.Time>body.Duration(f.State)||f.Time!=f.AirTime||f.Animation!=f.State||
                    attack.HitDefSite!=body._hitSite||attack.Juggle!=body._juggle||attack.SpritePriority!=body._priority||
                    attack.ActivatedFrame!=(active?attack.EntryFrame+body._activationTick:null)||
                    attack.HitDefActive!=(active&&d.LastContact<attack.EntryFrame)||
                    elapsed!=f.Time+d.Duel!.AttackPauseTicks)
                    throw new ArgumentException("Peer attack clock or activation drift.");
            }
        }
        else if(d.Match?.Jump is {Connected:true} jump&&f.State==600)
        {
            if(d.MoveContact!=1+jump.ActiveTicks-jump.ContactTick||d.Guarded)
                throw new ArgumentException("Aerial contact window drift.");
        }
        else if(d.MoveContact!=0&&!(s.Capture!=null&&f.State==1501&&f.Time==0&&d.MoveContact==1)&&!(s.Special!=null&&f.State is 1010 or 1012))
            throw new ArgumentException("Inactive attack retained a contact window.");
        // A collision queues 5000, but its header clears the previous
        // velocity at the following action, not during collision itself.
        if(d.Reaction is {ActiveTicks:0} && (f.VelocityX!=d.Duel!.StruckVelocityX||
            d.Duel.StruckState is not(0 or 5001)&&!(s.Ground?.Incoming(d.Foreign,d.Duel)!=null&&
                d.Duel.StruckState is 120 or 130 or 131)||d.Duel.StruckState==0&&f.VelocityX!=0))
            throw new ArgumentException("Receiver entry velocity or prior state drift.");
        var extended=s.SpecialGuard(d)??s.Ground?.Incoming(d.Foreign,d.Duel!,d.GuardHit!=null);
        if(d.Reaction is {} receipt&&extended!=null)s.Ground!.Receiver.Validate(d.Foreign,receipt,extended);
        else if(d.Reaction is {} rx&&!d.Foreign)
        {
            var h=s.Incoming(d);
            _battle!.Receiver.Validate(rx,h.Shake,h.GroundHitTime);
        }
        if(d.Guard is {} g)
        {
            if(d.Foreign)s.PeerGuard.Validate(g);else s.OwnGuard.Validate(g);
        }
        if(d.GuardHit is {} gh)
        {
            if(extended!=null)
            {
                if(d.Foreign)s.PeerGuard.ValidateHit(gh,extended);else s.OwnGuard.ValidateHit(gh,extended);
            }
            else if(d.Foreign)s.PeerGuard.ValidateHit(gh);else s.OwnGuard.ValidateHit(gh);
        }
    }

    // Hardware input is converted once in actionPrepare. This slice has
    // no buffered specials, double taps, trades or AI. Free crouch requires its own library.
    private SourceActualNeutralHostState PrepareDuel(SourceActualNeutralHostState host,
        SourceActualNeutralHostState opponent,InputBits raw,int phase,int remaining,HashSet<string> commands)
    {
        int frame=host.Frame;
        var f=host.Root;
        var data=host.OwnedRound!;
        var s=data.Duel!;
        if(_session!.Ground!=null&&PrepareGround(host,opponent,raw,phase,commands) is {} preparedGround)
            return preparedGround;
        if(_match!=null&&!data.Foreign&&(raw==InputBits.Up||data.Match!.Jump!=null))
        {
            bool airPress=_match.Jump.HasAir&&raw==InputBits.LightPunch&&data.Match!.Jump is {Released:true,Air:null}
                &&f.State==50&&data.Control&&!host.Punch!.Held;
            if(phase!=2||!airPress&&raw is not(InputBits.Up or InputBits.None)||host.LastDirection!=0||
               data.Match!.Jump?.Connected!=true&&(opponent.Root.State!=0||opponent.Root.Animation!=0||
               opponent.Root.VelocityX!=0||!opponent.OwnedRound!.Control))
                throw new ArgumentException("Unlinked jump command or opponent.");
            var m=data.Match!;
            if(m.Jump==null)
            {
                // char.go:12244 checks the up direction before the negative states.
                if(host.Punch!.Held||!data.Control||f.State!=0||f.Animation!=0||f.VelocityX!=0||
                   m.LastDown>=0&&frame-m.LastDown<=19)
                    throw new ArgumentException("Jump requires stationary control.");
                f=f with{State=40,PreviousState=f.State,Time=0};
                m=m with{Jump=_match.Jump.Enter(f,(F(opponent.Root.PositionX)-F(f.PositionX))*f.Facing)};
                commands.Add("up");
            }
            if(raw==InputBits.Up)commands.Add("holdup");
            if(airPress)commands.UnionWith(["x","holdx"]);
            return host with{Root=f,Frame=frame+1,Punch=new(airPress,airPress?frame:host.Punch!.LastPressFrame),
                OwnedRound=data with{Match=m,Intro=false,HideBar=false,ThrowImmunity=false}};
        }
        if(HasCrossing&&data.Foreign&&raw is Chord or InputBits.SourceZ)
        {
            // Only one neutral edge with a forced release is linked. A
            // chord also matches recovery and the individual button names.
            if(raw==Chord)commands.UnionWith(["a+x","recovery","a","x","hold_a","hold_x"]);
            else commands.UnionWith(["z","hold_z"]);
            return host with{Frame=frame+1,Punch=raw==Chord?new(true,frame):new(false,host.Punch!.LastPressFrame),
                OwnedRound=data with{Intro=false,HideBar=false,ThrowImmunity=false}};
        }
        bool punch=raw==InputBits.LightPunch, down=raw.HasFlag(InputBits.Down);
        if(down&&data.Match!=null)data=data with{Match=data.Match with{LastDown=frame}};
        var horizontal=raw&~InputBits.Down;
        int dir=horizontal==InputBits.Right?f.Facing:horizontal==InputBits.Left?-f.Facing:0;
        bool posture=data.Guard!=null||data.GuardHit!=null;
        bool struckBack=(data.Reaction!=null||data.Sweep!=null)&&dir==-1&&!down&&host.LastDirection==-1&&
            _session.Ground?.Incoming(data.Foreign,s)?.GuardFlag=="l"&&s.StruckState is 120 or 130;
        if(raw!=0&&!struckBack && (phase!=2||data.Match?.Lethal!=null||opponent.OwnedRound?.Match?.Lethal!=null||(data.Reaction!=null||data.Sweep!=null)||f.ContactFreeze>0||
            !punch&&dir==0||down&&dir!=-1||posture&&dir!=-1||
            !posture&&dir!=0&&(!data.Control&&data.Countdown==0||f.State is not (0 or 20))||
            punch&&(f.State is not (0 or 200 or 201 or 205)||host.LastDirection!=0||
                    opponent.Root.Attack!=null||opponent.Root.State==20)))
            throw new ArgumentException("Unlinked simultaneous action or command.");
        if(phase==2&&data.Countdown>0)
        {
            if(f.State!=0)throw new ArgumentException("Premature round control.");
            data=data with{Control=true};
        }
        data=data with{Countdown=remaining,Intro=false,HideBar=false,ThrowImmunity=false,
            Duel=s with{Down=down}};
        bool edge=punch&&!host.Punch!.Held;
        if(edge)commands.Add("x");
        if(punch)commands.Add(data.Foreign?Foreign!.AttackHold:"holdx");
        if(down)commands.Add("holddown");
        if(dir!=0)
        {
            commands.Add(dir==1?"holdfwd":"holdback");
            if(dir!=host.LastDirection)
            {
                var library=data.Foreign?Foreign!:this;
                int last=dir==1?host.LastForwardFrame:host.LastBackFrame;
                if(last>=0&&frame-last<=(dir==1?library.ForwardTapWindow:library.BackTapWindow)+1)
                    throw new ArgumentException("Unlinked double tap.");
                if(!data.Foreign&&!down)commands.Add(dir==1?"fwd":"back");
            }
        }
        // Standing walk or crouch release can preempt the remainder of
        // guard recovery once ctrl is on. Keep outgoing AIR through -1.
        if(posture&&data.Control&&_session.Ground?.Incoming(data.Foreign,s)!=null)
        {
            bool leave=Posture(data)=="C"&&!down;
            bool walk=Posture(data)=="S"&&!down&&!data.InGuardDistance&&dir==-1;
            if(leave||walk)
            {
                f=f with{PreviousState=f.State,State=leave?12:20,Time=0};
                data=data with{Guard=null,GuardHit=null};
            }
        }
        if(data.Guard is {} guard && data.Foreign)
        {
            var prepared=_session!.PeerGuard.Prepare(guard,dir==-1,data.InGuardDistance,down);
            if(prepared.State!=guard.State)
            {
                data=data with{Guard=prepared};
                f=f with{State=prepared.State,PreviousState=guard.State,Time=0,VelocityX=prepared.State==10?0:f.VelocityX};
            }
        }
        if(!posture)
        {
            if(dir==-1&&data.GuardReady&&data.InGuardDistance&&data.Control&&f.State==20)
            {
                data=data with{Guard=data.Foreign?_session!.PeerGuard.Enter():_session!.OwnGuard.Enter()};
                f=f with{State=120,PreviousState=20,Time=0};
            }
            else if(down)throw new ArgumentException("Down-back requires a prepared guard.");
            else if(dir!=0&&f.State==0&&!(dir==-1&&data.InGuardDistance))f=f with{State=20,PreviousState=0,Time=0};
            else if(dir==0&&f.State==20)f=f with{State=0,PreviousState=20,Time=0};
        }
        return host with{Root=f,OwnedRound=data,Frame=frame+1,LastDirection=dir,
            LastForwardFrame=dir==1?frame:host.LastForwardFrame,LastBackFrame=dir==-1?frame:host.LastBackFrame,
            Punch=new(punch,edge?frame:host.Punch!.LastPressFrame)};
    }

    private sealed partial class RoundPass
    {
        // char.go 12267 and 12473–12509. Back pressed for the first
        // time inside guard distance suppresses the walk. It is checked
        // again after the current state and before the single posUpdate.
        internal bool LateGuard(SourceActualNeutralFrame f,HashSet<string> commands)=>
            Session!=null&&f.State==0&&Data.Control&&Data.InGuardDistance&&commands.Contains("holdback");

        internal SourceActualNeutralFrame StartLateGuard(SourceActualNeutralFrame f,HashSet<string> commands)
        {
            if(f.VelocityX!=0||commands.Contains("holddown"))
                throw new ArgumentException("Unlinked moving or crouching late guard.");
            Data=Data with{Guard=Data.Foreign?Session!.PeerGuard.Enter():Session!.OwnGuard.Enter()};
            return AdvanceGuard(f with{State=120,PreviousState=0,Time=0},commands);
        }

        internal SourceActualNeutralFrame AdvanceGuard(SourceActualNeutralFrame f,HashSet<string> commands)
        {
            bool back=commands.Contains("holdback"),down=commands.Contains("holddown");
            var s=Session!;
            SourceCommonGuardStep pose;
            int prior=f.State;
            if(Data.GuardHit is {} contact)
            {
                var normal=GroundIncoming;
                var step=normal!=null?
                    Data.Foreign?s.PeerGuard.StepHit(contact,down,normal):s.OwnGuard.StepHit(contact,down,normal):
                    Data.Foreign?s.PeerGuard.StepHit(contact,down):s.OwnGuard.StepHit(contact,down);
                var r=step.After.Reaction;
                if(step.Reaction.Feedback is {} feedback)Aux(f.State,0,"forcefeedback",feedback.Duration);
                uint dx=step.Reaction.LocalDisplacementX;
                f=f with{PositionX=SourceFloat32.Add(f.PositionX,f.Facing==1?dx:SourceFloat32.Negate(dx)),
                    VelocityX=r.VelocityX,State=r.State,Time=r.Time,Animation=r.Animation,AirTime=r.ControlTick,
                    PreviousState=f.State==r.State?f.PreviousState:f.State};
                if(step.Reaction.ReturnState is not {} exit)
                {
                    Data=Data with{GuardHit=step.After,Control=r.Control};
                    return f;
                }
                prior=exit;
                pose=normal!=null?
                    Data.Foreign?s.PeerGuard.FromHitReturn(step.After,back,Data.InGuardDistance,down,normal):
                    s.OwnGuard.FromHitReturn(step.After,back,Data.InGuardDistance,down,normal):
                    Data.Foreign?s.PeerGuard.FromHitReturn(step.After,back,Data.InGuardDistance,down):
                    s.OwnGuard.FromHitReturn(step.After,back,Data.InGuardDistance,down);
                if(normal!=null&&pose.After.State==exit)prior=r.State;
                Data=Data with{GuardHit=null};
            }
            else
            {
                var g=Data.Guard!.Value;
                pose=Data.Foreign?s.PeerGuard.Step(g,back,Data.InGuardDistance,down):
                    s.OwnGuard.Step(g,back,Data.InGuardDistance,down);
            }
            var a=pose.After;
            if(pose.ReturnState!=null)
            {
                if(pose.ReturnState!=0)throw new ArgumentException("Unlinked guard return.");
                Data=Data with{Guard=null,Control=true};
                return f with{PreviousState=a.State,State=0,Time=0};
            }
            Data=Data with{Guard=a,Control=a.Control};
            uint v=f.VelocityX;
            return f with{PositionX=SourceFloat32.Add(f.PositionX,f.Facing==1?v:SourceFloat32.Negate(v)),
                VelocityX=Data.Foreign?s.PeerGuard.PoseVelocity(a,v):s.OwnGuard.AfterFriction(a,v),
                State=a.State,Time=a.Time,Animation=a.Animation,AirTime=a.ControlTick,
                PreviousState=a.State==f.State?f.PreviousState:pose.SecondTransfer.HasValue?pose.FirstTransfer!.Value:prior};
        }
    }
}
