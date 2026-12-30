using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private sealed record CaptureLibrary(SourceRootThrow Body,SourceBorrowedFlight Flight,SourcePeerLanding Landing);

    public static SourceActualNeutralProgram ParsePauseSession(byte[] battle,byte[] root,byte[] motion,
        byte[] mixed,byte[] peer,byte[] session,byte[] roll,byte[] match,byte[] knockout,byte[] victory,
        byte[] jump,byte[] air,byte[] ownedKnockout,byte[] peerVictory,byte[] commands,byte[] normals,byte[] crouch,
        byte[] special,byte[] grapple,byte[] recovery,byte[] rootThrow,byte[] flight,byte[] landing)
    {
        var p=ParseSpecialSession(battle,root,motion,mixed,peer,session,roll,match,knockout,victory,
            jump,air,ownedKnockout,peerVictory,commands,normals,crouch,special,grapple,recovery);
        var q=p.Foreign!;
        var lib=new CaptureLibrary(new(rootThrow),new(flight,p._archiveSha256,q._archiveSha256,p._states[-2]),new(landing));
        lib.Body.ValidateEntry(p._states[-1]);
        if(lib.Body.Archive(true)!=p._archiveSha256||lib.Body.Archive(false)!=q._archiveSha256||
            lib.Landing.ArchiveSha256!=q._archiveSha256||lib.Landing.AttackerArchiveSha256!=p._archiveSha256||
           lib.Body.CaptureDistance!=lib.Flight.GuardDistance)
            throw new ArgumentException("Capture, flight and landing archive mismatch.");
        p._session=p._session! with{Capture=lib};
        p._match=p._match! with{Capture=lib};
        return p;
    }

    // Command updates consume a buffer tick even when actionPrepare
    // freezes both actors. Only consecutive edges are linked here.
    private SourceActualNeutralHostState PrepareCapture(SourceActualNeutralHostState h,
        SourceActualNeutralHostState other,InputBits raw,int phase,int remaining,HashSet<string> commands)
    {
        var d=h.OwnedRound!;
        var m=d.Match!;
        var cap=m.Capture!;
        var f=h.Root;
        var body=_session!.Capture!.Body;
        var bank=m.Special!;
        var c=cap.Input;
        var projected=raw;
        bool held=d.Foreign&&bank.StateOwner!=bank.Seat;
        bool locked=held||f.State==body.OwnerState;
        var back=(d.Foreign?-f.Facing:f.Facing)==1?InputBits.Left:InputBits.Right;
        var opposite=other.OwnedRound!.Match!;
        if(!d.Foreign||held)
        {
            bool cancel=f.State is 200 or 205;
            bool inactive=f.State==0&&d.Control&&bank.Attack==null&&cap.Receipt==null&&opposite.Special!.Attack==null;
            c=c with{Buffer=Math.Max(0,c.Buffer-1)};
            bool down=raw.HasFlag(InputBits.Down);
            if(c.Progress==0&&raw==InputBits.Down&&(inactive||cancel||locked)&&!d.Duel!.Down&&phase==2)
            {
                c=new(1,h.Frame);
                if(cancel||locked)projected=0;
            }
            else if(c.Progress==1&&raw==(InputBits.Down|back))
            {
                c=c with{Progress=2};
                projected=cancel||locked?0:InputBits.Down;
            }
            else if(c.Progress==2&&raw==back)
            {
                c=c with{Progress=3};
                projected=0;
            }
            else if(c.Progress==3&&raw is InputBits.LightKick or InputBits.HeavyKick)
            {
                if(h.Frame-c.Start>=body.Window||d.Foreign&&raw!=InputBits.LightKick)
                    throw new ArgumentException("Unlinked kick motion.");
                c=c with{Progress=0,Edge=h.Frame,Button=raw,Buffer=d.Foreign?1:body.Buffer};
                projected=0;
                _session.Ground!.Commands(commands,!d.Foreign,false,false,raw==InputBits.LightKick?"a":"b");
            }
            else if(c.Progress!=0)
            {
                if(c.Progress>1||locked&&raw!=0)throw new ArgumentException("Unlinked motion continuation.");
                c=new();
            }
            if(c.Progress>0)
            {
                if(down)commands.Add("holddown");
                if(c.Progress>1)commands.Add(d.Foreign?"holdfwd":"holdback");
            }
            if(c.Buffer>0)commands.Add(d.Foreign?_session.Special!.Body.Command:body.Command);
        }
        if(locked&&projected!=0||cap.Receipt!=null&&projected!=0&&
            (cap.Receipt.Returned<0||!other.OwnedRound.Control||projected!=back&&projected!=InputBits.LightPunch))
            throw new ArgumentException("Unproved input during throw.");
        var next=PrepareSpecial(h,other,projected,phase,remaining,commands);
        var data=next.OwnedRound!;
        var updated=data.Match!;
        if(!d.Foreign&&c.Edge==h.Frame&&f.State==200&&!d.Control&&d.MoveContact==0)
        {
            next=next with{Punch=new(true,h.Frame)};
            updated=updated with{Normals=updated.Normals! with{Button=raw==InputBits.LightKick?"a":"b"}};
        }
        bool frozen=updated.Clock.Pause!.Remaining>0;
        var special=updated.Special! with{Command=updated.Special!.Command with{Raw=raw},
            AllImmune=frozen?bank.AllImmune:updated.Special.AllImmune};
        cap=cap with{Input=c,ThrowImmune=Math.Max(0,cap.ThrowImmune-(frozen?0:1))};
        return next with{OwnedRound=data with{Match=updated with{Capture=cap,Special=special}}};
    }

    private static bool BufferedNormal(SourceActualNeutralFrame f,SourceOwnedRound d,int entry)=>
        !d.Foreign&&f.State==220&&f.PreviousState==200&&d.Match?.Capture?.Input is
        {Buffer:>0,Button:InputBits.LightKick} c&&c.Edge==entry;

    private sealed partial class RoundPass
    {
        internal bool BeginCapture(int line,ref SourceActualNeutralFrame f)
        {
            if(Data.Foreign||Session?.Capture?.Body is not {} body||line!=body.EntryLine)return false;
            var m=Data.Match!;
            var cap=m.Capture!;
            bool cancel=f.State is 200 or 205 or 220&&f.Attack!=null;
            if(cap.Input.Buffer<=0||cap.Receipt!=null||!cancel&&(f.State!=12||!Data.Control)||
               f.ContactFreeze!=0||f.VelocityX!=0||m.Lethal!=null||peer().Match!.Lethal!=null||
               peer().Match!.Special!.Attack!=null||round!=2)
                throw new ArgumentException("Unproved capture origin or cancel.");
            Data=Data with{Control=false,Starts=Data.Starts+1,Cancels=Data.Cancels+(cancel?1:0),
                Duel=Data.Duel! with{AttackPauseTicks=0},MoveContact=0,Guarded=false,
                Match=m with{Capture=cap with{Receipt=new(frame,f.State,Edge:cap.Input.Edge,Button:cap.Input.Button,OriginX:f.PositionX)},Normals=m.Normals! with{Posture="S",Button=null}}};
            f=f with{State=body.EntryState,Time=0,PreviousState=f.State,Attack=null};
            requests.Add(new(seat,f.State,line,"start"));
            return true;
        }

        internal bool PendingCapture {get;private set;}

        internal SourceActualNeutralFrame AdvanceThrow(SourceActualNeutralFrame f,SourceActualNeutralFrame target)
        {
            var body=Session!.Capture!.Body;
            var m=Data.Match!;
            var cap=m.Capture!;
            var b=m.Special!;
            var r=cap.Receipt!;
            var result=body.StepOwner(ref f,target,seat,requests);
            if(result.Damage>0&&r.Paid!=-1||result.Release&&r.Released!=-1)
                throw new ArgumentException("Duplicate throw transfer.");
            PendingCapture=result.Damage>0||result.Release;
            r=r with{Activation=result.Activate?frame:r.Activation,Width=result.Returned?0:result.Width,
                Effect=result.Explod?frame:r.Effect>=0&&frame-r.Effect>=body.ExplodDuration?-1:r.Effect,
                Paid=result.Damage>0?frame:r.Paid,Damage=r.Damage+result.Damage,Released=result.Release?frame:r.Released,
                Returned=result.Returned?frame:r.Returned};
            Data=Data with{Control=result.Control,MoveContact=0,Guarded=false,
                Match=m with{Special=b with{AllImmune=Math.Max(b.AllImmune,result.Immunity)},Capture=cap with{Receipt=r}}};
            return f;
        }

        internal SourceActualNeutralFrame TransferCapture(SourceActualNeutralFrame target,RoundPass receiver)
        {
            var body=Session!.Capture!.Body;
            var m=Data.Match!;
            var r=m.Capture!.Receipt!;
            var d=receiver.Data;
            if(m.Special!.Target!=1-seat||target.State!=body.TargetState||!receiver.Borrowed||
               d.Match!.Capture!.FallDefense!=Bits(1)||r.Paid<0)
                throw new ArgumentException("Unlinked throw transfer.");
            if(r.Paid==frame)
            {
                if(r.Damage<=0||d.Damage+r.Damage>=program.Foreign!.SourceLife)
                    throw new ArgumentException("Unlinked lethal transfer.");
                receiver.Data=d with{Damage=d.Damage+r.Damage};
                requests.Add(new(seat,body.OwnerState,body.DamageSite,"payment",r.Damage));
            }
            return r.Released==frame?target with{State=body.ReleaseState,PreviousState=target.State,Time=0}:target;
        }


        internal SourceActualNeutralFrame AdvanceCaptured(SourceActualNeutralFrame f,SourceActualNeutralFrame actor,
            List<SourceActualRequest> output)
        {
            var lib=Session!.Capture!;
            var m=Data.Match!;
            var cap=m.Capture!;
            var b=m.Special!;
            var live=b.Recovery;
            var pause=m.Clock.Pause!;
            if(live==null)
            {
                if(!Borrowed||peer().Match!.Special!.Target!=seat)
                    throw new ArgumentException("Missing throw owner.");
                cap=cap with{BorrowedTicks=cap.BorrowedTicks+1};
                b=b with{Hit=Math.Max(-1,b.Hit-1)};
                if(f.State==lib.Body.TargetState)
                {
                    if(lib.Body.StepTarget(ref f,actor))throw new ArgumentException("Unlinked early throw loss.");
                    b=b with{Bound=lib.Body.Bound(f.Time),AirOwner=1-seat,BindX=lib.Body.BindX,BindY=lib.Body.BindY};
                }
                else if(lib.Flight.Step(ref f,ref b,ref pause,frame,round,output))
                {
                    live=lib.Landing.Enter(ref f,seat,output,b.PositionY,b.VelocityY);
                    cap=cap with{Landing=frame};
                }
            }
            else live=lib.Landing.Step(ref f,live,seat,output);
            if(live!=null)
            {
                b=b with{Recovery=f.State==0?null:live,AllImmune=live.AllImmune,
                    PositionY=live.PositionY,VelocityY=live.VelocityY};
                cap=cap with{ThrowImmune=live.ThrowImmune,FallDefense=live.FallCount==1?lib.Landing.FallDefense:Bits(1)};
            }
            Data=Data with{Match=m with{Special=b,Capture=cap,Clock=m.Clock with{Pause=pause}},
                Duel=Data.Duel! with{Facing=f.Facing},Control=f.State==0};
            return f;
        }
    }

    private static void CaptureContact(SourceRootThrow body,int i,int j,SourceActualNeutralFrame[] roots,
        RoundPass[] pass,int frame,float gap)
    {
        var src=roots[i];
        var target=roots[j];
        var d=pass[i].Data;
        var m=d.Match!;
        var cap=m.Capture!;
        var r=cap.Receipt!;
        var other=pass[j].Data;
        int distance=src.State==body.OwnerState&&src.Time>0?body.CaptureDistance:body.Distance;
        pass[j].Data=other=other with{InGuardDistance=gap>0&&gap<distance,GuardReady=false};
        if(src.State!=body.EntryState||r.Activation<0||!body.Contact(src,target))return;
        var receiver=other.Match!;
        var b=receiver.Special!;
        if(target.State!=0||!other.Control||other.Guard!=null||other.Reaction!=null||
           receiver.Capture!.ThrowImmune>0||b.AllImmune>0||r.Acquired!=-1||m.Special!.Relation!=null||
           d.Hits+other.Hits+d.Blocks+other.Blocks>=m.ContactLimit)
            throw new ArgumentException("Unlinked acquisition.");
        roots[i]=src with{State=body.OwnerState,PreviousState=src.State,Time=0};
        roots[j]=target with{State=body.TargetState,PreviousState=5000,Time=0};
        pass[i].Data=d with{MoveContact=1,Hits=d.Hits+1,LastContact=frame,
            Match=m with{Capture=cap with{Receipt=r with{Acquired=frame}}}};
        // The HitDef omits hit times. Ikemen's default air_hittime (20)
        // is inherited by ground_hittime and includes the acquisition tick.
        pass[j].Data=other with{Control=false,Received=other.Received+1,
            Duel=other.Duel! with{OriginState=src.State,OriginSite=0,OriginPrevious=src.PreviousState,
                StruckState=target.State,StruckVelocityX=target.VelocityX},
            Match=receiver with{Special=b with{StateOwner=i,Hit=21,GuardSite=0}}};
    }
}
