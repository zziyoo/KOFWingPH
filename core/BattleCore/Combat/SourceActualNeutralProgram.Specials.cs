using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private sealed record SpecialLibrary(SourceSpecialBody Body,SourceGrapple Throw,SourceLiveRecovery Landing);

    public static SourceActualNeutralProgram ParseSpecialSession(byte[] battle,byte[] root,byte[] motion,
        byte[] mixed,byte[] peer,byte[] session,byte[] roll,byte[] match,byte[] knockout,byte[] victory,
        byte[] jump,byte[] air,byte[] ownedKnockout,byte[] peerVictory,byte[] commands,byte[] normals,byte[] crouch,
        byte[] special,byte[] grapple,byte[] recovery)
    {
        var p=ParseGroundNormalSession(battle,root,motion,mixed,peer,session,roll,match,knockout,victory,
            jump,air,ownedKnockout,peerVictory,commands,normals,crouch);
        var q=p.Foreign!;
        var lib=new SpecialLibrary(new(special,q._archiveSha256,p._archiveSha256,q._states[-1]),new(grapple),new(recovery));
        if(lib.Throw.Archive(true)!=p._archiveSha256||lib.Throw.Archive(false)!=q._archiveSha256||
            lib.Landing.ArchiveSha256!=p._archiveSha256||lib.Landing.AttackerArchiveSha256!=q._archiveSha256)
            throw new ArgumentException("Special, grapple and recovery archive mismatch.");
        p._session=p._session! with{Special=lib};
        p._match=p._match! with{Special=lib};
        return p;
    }

    // A miss has no throw release and cannot manufacture a get-up. Require a
    // spent, returned cancel, the actual earlier paid exchange, a recovered
    // receiver and no target. Direct misses and guard chains stay unlinked.
    private static bool HasRecoveredMiss(SourceSpecialBody body,SourceActualNeutralHostState actor,
        SourceActualNeutralHostState target)
    {
        var d=actor.OwnedRound!;
        if(!d.Foreign||d.Cancels==0||d.Match?.Normals is not {Moves:SourceGroundNormals.ExchangeDigest} bank||
           d.Match.Special is not {Relation:null,Bound:false,Attack:{
               Contacts.Count:0,Available:false,Released:-1,Activated:>=0} miss}||
           actor.Frame-miss.Entry<=body.Duration||actor.Root.State is not(0 or 20 or 200)||
           target.Root is not {State:0,PreviousState:5001,VelocityX:0}||
           target.OwnedRound is not {Control:true,Reaction:null,GuardHit:null,Duel.OriginSite:0} victim||
           victim.Duel.OriginState!=miss.Origin)return false;
        return bank.Contacts.LastOrDefault() is {Guarded:false,Site:null} last&&
            last.State==miss.Origin&&last.Frame==d.LastContact&&last.Frame<miss.Entry&&
            bank.Contacts.Any(c=>c.Site!=null&&!c.Guarded&&c.Frame<last.Frame);
    }

    // A proved subset of the WinMUGEN matcher. Preserve the raw sequence
    // even when no direction can move the body (notably during hitpause).
    private SourceActualNeutralHostState PrepareSpecial(SourceActualNeutralHostState h,
        SourceActualNeutralHostState other,InputBits raw,int phase,int remaining,HashSet<string> commands)
    {
        var d=h.OwnedRound!;
        var m=d.Match!;
        var bank=m.Special!;
        var f=h.Root;
        var c=bank.Command;
        var body=_session!.Special!.Body;
        var projected=raw;
        if(d.Foreign)
        {
            var forward=f.Facing==1?InputBits.Right:InputBits.Left;
            int buffer=Math.Max(0,c.Buffer-(f.ContactFreeze>0?0:1));
            c=c with{Buffer=buffer};
            if(c.Progress>0&&h.Frame-c.Started>=body.Window)
                throw new ArgumentException("Motion outside linked command window.");
            if(c.Progress==0&&raw==InputBits.Down&&f.State is 0 or 230&&!d.Duel!.Down&&bank.Attack==null)
                c=c with{Progress=1,Started=h.Frame};
            else if(c.Progress==1&&raw==(InputBits.Down|forward))
            {
                c=c with{Progress=2};
                projected=InputBits.Down;
                commands.Add("holdfwd");
            }
            else if(c.Progress==2&&raw==forward)
            {
                c=c with{Progress=3};
                projected=0;
                commands.Add("holdfwd");
            }
            else if(c.Progress==3&&raw==InputBits.LightKick)
            {
                // Hitpause adds two ticks to the native one-tick buffer.
                c=c with{Progress=0,Edge=h.Frame,Buffer=f.ContactFreeze>0?3:1};
                projected=0;
                commands.UnionWith(["a","hold_a"]);
            }
            else if(c.Progress>0)
            {
                if(c.Progress==2||c.Progress==3&&raw!=0)
                    throw new ArgumentException("Unlinked motion continuation.");
                c=c with{Progress=0,Started=-1};
            }
            if(c.Recognized)commands.Add(body.Command);
        }
        if(raw!=0)
        {
            var victim=other.OwnedRound!;
            if(bank.Recovery!=null||bank.StateOwner!=bank.Seat||victim.Match!.Special!.Recovery!=null)
                throw new ArgumentException("Unlinked input during recovery.");
            if(bank.Attack is {} prior)
            {
                var forward=f.Facing==1?InputBits.Right:InputBits.Left;
                bool released=prior.Released>=0&&other.Root.PreviousState==5120;
                if(!d.Control||!victim.Control||other.Root.State!=0||raw!=forward&&raw!=InputBits.LightPunch||
                   !released&&!HasRecoveredMiss(body,h,other))
                    throw new ArgumentException("Unlinked post-special input.");
            }
        }
        var next=PrepareDuel(h,other,projected,phase,remaining,commands);
        var data=next.OwnedRound!;
        var updated=bank with{Command=c with{Raw=raw},AllImmune=Math.Max(0,bank.AllImmune-1)};
        if(updated.Attack is {Explod:>=0} fx&&h.Frame-fx.Explod>=_session.Special.Throw.ExplodDuration(7040))
            updated=updated with{Attack=fx with{Explod=-1}};
        return next with{OwnedRound=data with{Match=data.Match! with{Special=updated}}};
    }

    private sealed partial class RoundPass
    {
        internal bool Borrowed=>Data.Match?.Special is {} b&&b.Seat!=b.StateOwner;
        internal int ReleaseDamage {get;private set;}
        internal bool BeginSpecial(int line,ref SourceActualNeutralFrame f,List<SourceActualRequest> output)
        {
            if(!Data.Foreign||Session?.Special is not {} lib||line!=lib.Body.EntryLine)return false;
            var m=Data.Match!;
            var b=m.Special!;
            bool cancel=f.State==230&&Data.MoveContact!=0;
            if(!b.Command.Recognized||b.Attack!=null||!cancel&&(f.State!=12||!Data.Control)||
                f.ContactFreeze!=0||f.VelocityX!=0||m.Lethal!=null||peer().Match!.Lethal!=null)
                throw new ArgumentException("Unproved special origin or cancel.");
            Data=Data with{Control=false,Starts=Data.Starts+1,Cancels=Data.Cancels+(cancel?1:0),
                Duel=Data.Duel! with{AttackPauseTicks=0},MoveContact=0,Guarded=false,
                Match=m with{Special=b with{Attack=new(frame,f.State,[])},Normals=m.Normals! with{Posture="S",Button=null}}};
            f=f with{State=1010,Time=0,PreviousState=f.State,Attack=null};
            output.Add(new(seat,f.State,line,"start"));
            return true;
        }

        internal SourceActualNeutralFrame AdvanceSpecial(SourceActualNeutralFrame f,SourceActualNeutralFrame target,
            List<SourceActualRequest> output)
        {
            var lib=Session!.Special!;
            var m=Data.Match!;
            var b=m.Special!;
            var a=b.Attack!;
            var d=Data.Duel!;
            bool finished;
            if(f.State==1010)
            {
                if(f.ContactFreeze>0)
                {
                    Data=Data with{Duel=d with{FrozenTicks=d.FrozenTicks+1,AttackPauseTicks=d.AttackPauseTicks+1}};
                    return f with{ContactFreeze=f.ContactFreeze-1};
                }
                finished=lib.Body.Step(ref f,ref b,frame,seat,Data.MoveContact,Posture(peer()),output);
            }
            else
            {
                var g=lib.Throw;
                if(f.Time<g.ReleaseTick&&(b.Target!=1-seat||peer().Match!.Special!.StateOwner!=seat))
                    throw new ArgumentException("Grapple has no resolved target.");
                var result=g.StepOwner(ref f,target,seat,output);
                finished=result.Returned;
                f=f with{Power=f.Power+result.PowerAdd};
                if(result.Release)
                {
                    if(a.Released!=-1||result.Damage<=0)throw new ArgumentException("Repeated throw release.");
                    ReleaseDamage=result.Damage;
                    a=a with{Released=frame};
                }
                b=b with{Attack=a with{HitAdd=a.HitAdd+result.HitAdd,Width=finished?0:g.Width(f.Time),
                    Explod=f.Time==g.ExplodTick?frame:a.Explod}};
            }
            Data=Data with{Match=m with{Special=b},Duel=d with{Facing=f.Facing},Control=finished,
                MoveContact=finished||Data.MoveContact==0?0:Data.MoveContact+1,Guarded=!finished&&Data.Guarded};
            return f;
        }

        internal SourceActualNeutralFrame Transfer(SourceActualNeutralFrame target,RoundPass receiver)
        {
            var g=Session!.Special!.Throw;
            var d=receiver.Data;
            if(target.State!=1013||!receiver.Borrowed||d.Damage+ReleaseDamage>=program.SourceLife||
                d.Match!.FinalDefense!=Bits(1)||Data.Match!.Special!.Target!=1-seat)
                throw new ArgumentException("Unproved transfer, damage multiplier or lethal throw.");
            receiver.Data=d with{Damage=d.Damage+ReleaseDamage};
            requests.Add(new(seat,1012,g.DamageSite,"payment",ReleaseDamage));
            return target with{State=g.TargetState,PreviousState=target.State,Time=0};
        }

        private SourceActualNeutralFrame AdvanceTarget(SourceActualNeutralFrame f,SourceActualNeutralFrame actor)
        {
            var lib=Session!.Special!;
            var m=Data.Match!;
            var b=m.Special!;
            var live=b.Recovery;
            if(live==null)
            {
                if(!Borrowed||peer().Match!.Special!.Target!=seat)
                    throw new ArgumentException("Missing target owner.");
                bool release=lib.Throw.StepTarget(ref f,actor);
                int shake=Math.Max(0,b.Shake-1);
                b=b with{BindX=lib.Throw.BindX(actor.Time),BindY=lib.Throw.BindY(actor.Time),
                    Bound=!release&&lib.Throw.Bound(actor.Time),PositionY=lib.Throw.PositionY(actor.Time),
                    Shake=shake,Hit=shake>0?b.Hit:Math.Max(-1,b.Hit-1),
                    StateOwner=release?seat:1-seat,AirOwner=release?seat:1-seat};
                if(release)live=lib.Landing.Enter(ref f,seat,requests);
            }
            else live=lib.Landing.Step(ref f,live,seat,requests);
            if(live!=null)
                b=b with{Recovery=f.State==0?null:live,AllImmune=live.AllImmune,
                    PositionY=live.PositionY,VelocityY=live.VelocityY};
            Data=Data with{Match=m with{Special=b},Duel=Data.Duel! with{Facing=f.Facing},Control=f.State==0};
            return f;
        }
    }
}
