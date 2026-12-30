using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private static SourceCaptureReceipt? ValidateCapture(CaptureLibrary? lib,
        SourceActualNeutralHostState owner,SourceActualNeutralHostState target)
    {
        var x=owner.OwnedRound!;
        var y=target.OwnedRound!;
        var m=x.Match;
        var n=y.Match;
        if(lib==null)
        {
            if(m?.Capture!=null||n?.Capture!=null||m?.Clock.Pause!=null||n?.Clock.Pause!=null)
                throw new ArgumentException("Unexpected capture library.");
            return null;
        }
        if(m?.Capture is not {} a||n?.Capture is not {} v||m.Clock.Pause is not {} pause||
            n.Clock.Pause!=pause||a.Owner!=SourceRootThrow.Digest||v.Owner!=a.Owner||
            a.HelperAllowance!=lib.Flight.MeterAllowance-pause.Frozen||v.HelperAllowance!=0||v.Receipt!=null)
            throw new ArgumentException("Unlinked pause or capture library.");
        int frame=owner.Frame;
        var b=m.Special!;
        var other=n.Special!;
        var body=lib.Body;
        var f=owner.Root;
        var t=target.Root;
        void Motion(SourceCaptureFrame cap,SourceSpecialBank bank,bool peer)
        {
            var c=cap.Input;
            if(c.Progress==0&&c.Edge==-1&&c==new SourceBackCommand())return;
            if(c.Start<0||c.Start>=frame)throw new ArgumentException("Invalid motion origin.");
            InputBits back=f.Facing==1?InputBits.Left:InputBits.Right;
            if(c.Progress!=0)
            {
                var raw=c.Progress switch{1=>InputBits.Down,2=>back|InputBits.Down,3=>back,
                    _=>throw new ArgumentException("Unproved capture motion step.")};
                if(bank.Command.Raw!=raw||c!=new SourceBackCommand(c.Progress,frame-c.Progress))
                    throw new ArgumentException("Invalid motion prefix.");
            }
            else if(c.Edge!=c.Start+3||c.Edge>=frame||c.Button is not(InputBits.LightKick or InputBits.HeavyKick)||
                peer&&c.Button!=InputBits.LightKick||c.Edge==frame-1&&bank.Command.Raw!=c.Button||
                c.Buffer!=Math.Max(0,(peer?1:body.Buffer)-(frame-c.Edge-1)))
                throw new ArgumentException("Unproved capture buffer.");
        }
        Motion(a,b,false);
        Motion(v,other,true);
        if(a.Receipt is not {} r)
        {
            if(pause!=new SourceGlobalPause()||v!=new SourceCaptureFrame(a.Owner,new())||
                a.ThrowImmune!=0||a.Input.Edge>=0&&(a.Input.Buffer==0||f.State is not(200 or 205 or 220)))
                throw new ArgumentException("Unexpected capture clocks.");
            return null;
        }
        if(b.Attack!=null||other.Attack!=null||b.Recovery!=null||b.Bound||b.PositionY!=0||b.VelocityY!=0||
            b.Hit!=-1||b.Shake!=0||b.GuardSite!=0||other.GuardSite!=0||other.Shake!=0||other.Relation!=null||
            b.Command!=new SourceSpecialCommand(b.Command.Raw)||other.Command!=new SourceSpecialCommand(other.Command.Raw)||
            r.Edge<3||r.Edge>r.Entry||r.Entry-r.Edge>=body.Buffer||r.Button is not(InputBits.LightKick or InputBits.HeavyKick)||
            r.Origin is not(12 or 200 or 205 or 220)||r.Origin==12&&r.Edge!=r.Entry||
            r.Origin!=12&&x.Cancels==0||r.Origin==220&&r.Button!=InputBits.LightKick||
            r.Released==-1&&a.Input.Start<r.Entry&&(a.Input.Edge!=r.Edge||a.Input.Button!=r.Button)||
            r.Entry>=frame||r.Entry<m.Clock.StartFrame||!SourceFloat32.Finite(r.OriginX))
            throw new ArgumentException("Capture authority, command or entry drift.");
        bool acquired=r.Acquired>=0;
        int activation=r.Entry+body.ActivationTick-1;
        int since=frame-1-r.Acquired;
        int elapsed=since-pause.Frozen;
        int ReturnAt(int start,int state)=>start+body.Duration(state);
        int end=acquired?ReturnAt(r.Acquired+1+pause.Frozen,body.OwnerState):ReturnAt(r.Entry,body.EntryState);
        int Due(int at)=>at<frame?at:-1;
        int Event(int tick)=>acquired?Due(r.Acquired+tick):-1;
        int birth=Event(body.ExplodTick);
        if(r.Activation!=Due(activation)||acquired&&r.Acquired!=activation||
            r.Returned!=Due(end)||r.Paid!=Event(body.DamageTick)||r.Released!=Event(body.ReleaseTick)||
            r.Damage!=(r.Paid<0?0:body.Damage(f))||r.Width!=(acquired&&r.Returned<0?body.Width(elapsed):0)||
            r.Effect!=(birth>=0&&frame-birth<=body.ExplodDuration?birth:-1))
            throw new ArgumentException("Throw event or settlement drift.");
        if(r.Returned<0)
        {
            body.ValidateOwner(f);
            int tick=acquired?elapsed:frame-r.Entry;
            var flags=body.Flags(tick==0?body.EntryState:f.State,tick==0?body.ActivationTick:tick);
            if(f.PositionX!=r.OriginX||x.Control!=flags.Control||b.AllImmune!=flags.Immune||
                f.State!=(acquired?body.OwnerState:body.EntryState)||f.Time!=tick||
                !acquired&&f.PreviousState!=r.Origin||x.MoveContact!=(tick==0?1:0))
                throw new ArgumentException("Throw body clock or controller drift.");
        }
        SourceTargetIdentity Id(int seat)=>new(seat,0,0,seat,RoundSerial:m.Clock.Number);
        SourceTargetRelation? link=MoveType(t,y)=="H"&&x.LastContact>=0?
            new(Id(b.Seat),Id(other.Seat),x.LastContact):null;
        if(b.Relation!=link||acquired&&(x.LastContact!=r.Acquired||y.Duel!.OriginState!=body.EntryState||
            y.Duel.OriginPrevious!=r.Origin||y.Duel.StruckState!=0||y.Duel.StruckVelocityX!=0)||
            other.Hit!=(acquired?Math.Max(-1,21-v.BorrowedTicks):-1)||
            other.Bound!=(acquired&&body.Bound(elapsed))||
            other.BindX!=(acquired&&elapsed>0?body.BindX:0)||other.BindY!=0)
            throw new ArgumentException("Target identity or binding drift.");
        if(r.Released<0)
        {
            if(acquired)body.ValidateTarget(t,f);
            if(pause!=new SourceGlobalPause()||other.Recovery!=null||v.Landing!=-1||
                v.BorrowedTicks!=(acquired?elapsed:0)||v.ThrowImmune!=0||a.ThrowImmune!=0||
                v.FallDefense!=Bits(1)||other.AllImmune!=0)
                throw new ArgumentException("Unreachable release clocks.");
            return r;
        }

        // Re-derive the flight and the global action budget from the source
        // controllers. Never trust a restored pause count to justify a gap in
        // the RNG stream. Contact is the time-zero tick, landing runs both
        // the outgoing and the new body but consumes one root action.
        var root=body.Launch(t,r.OriginX);
        var bank=other with{StateOwner=b.Seat,AirOwner=b.Seat,PositionY=0,VelocityY=0};
        var clock=new SourceGlobalPause();
        int landing=-1;
        for(int at=r.Released;at<frame;at++)
        {
            clock=clock.Prepare();
            if(clock.Remaining>0)continue;
            if(!lib.Flight.Step(ref root,ref bank,ref clock,at,m.Clock.Phase,null))continue;
            landing=at;
            break;
        }
        if(clock!=pause||v.Landing!=landing||
            v.BorrowedTicks!=(landing<0?frame-1:landing)-r.Acquired-clock.Frozen||
            v.FallDefense!=(other.Recovery?.FallCount==1?lib.Landing.FallDefense:Bits(1)))
            throw new ArgumentException("Pause budget, flight age or fall defense drift.");
        if(landing<0)
        {
            if(t!=root||other.PositionY!=bank.PositionY||other.VelocityY!=bank.VelocityY||
               other.Recovery!=null||other.AirOwner!=bank.AirOwner||other.AllImmune!=bank.AllImmune||
               v.ThrowImmune!=0||a.ThrowImmune!=0)
                throw new ArgumentException("Unreachable airborne transfer.");
        }
        else if(other.Recovery is {} live)
        {
            lib.Landing.Validate(t,live);
            int grant=t.State==5120&&lib.Landing.AnimTime(t.Animation,t.AirTime)==0?
                lib.Flight.Exclusions.Values.Single(e=>!e.All).Time:0;
            if(live.OriginX!=root.PositionX||live.ActiveTicks!=frame-landing||v.ThrowImmune!=live.ThrowImmune||
                a.ThrowImmune!=grant||b.AllImmune!=(landing==frame-1?
                    body.Flags(body.OwnerState,body.Duration(body.OwnerState)+1).Immune:0))
                throw new ArgumentException("Unreachable wall contact or wake-up exclusion.");
        }
        else
        {
            var handoff=lib.Landing.End(root);
            int age=frame-landing-handoff.ActiveTicks;
            int throwTime=lib.Flight.Exclusions.Values.Single(e=>!e.All).Time;
            if(age!=t.Time-1)throw new ArgumentException("Unproved stand time.");
            if(t.State!=0||t.PreviousState!=5120||age<0||!y.Control||other.AllImmune!=Math.Max(0,handoff.AllImmune-age)||
               a.ThrowImmune!=Math.Max(0,throwTime-1-age)||v.ThrowImmune!=Math.Max(0,handoff.ThrowImmune-age))
                throw new ArgumentException("Unproved recovery handoff or lost protection.");
        }
        return r;
    }
}
