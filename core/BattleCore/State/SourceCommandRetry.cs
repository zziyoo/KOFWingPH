namespace NewKOF.BattleCore.State;

/// <summary>Cursor for one new direction sequence. Press is the consumed
/// button edge. The charge at recognition remains fixed after later hits.</summary>
public sealed record SourceCommandRetry(int Meter,int Turn=-1,int Press=-1);

public sealed record SourceBodyPush(uint Left,uint Right,uint Overlap);
public sealed record SourceCloseSelection(int Selected=0,uint OwnerX=0,uint PeerX=0,SourceBodyPush? Push=null);

public sealed partial record SourceRecast
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceCloseSelection? Close {get;init;}

    internal SourceActualNeutralHostState PublishInput(SourceActualNeutralHostState host)=>
        host.QuietSource
            ?host with{Punch=new(true,Ready),LastForwardFrame=Attempt!.Turn,LastBackFrame=Attempt.Turn-1}
            :host with{LastForwardFrame=PeerForward};

    private void ValidateRetry(SourcePublicCast cast,SourceActualNeutralHostState h)
    {
        ValidateSequence(h);
        if(Close is {} c && (Sequence==null && h.Frame>600 || cast.StartPower>=2000 ||
            (Ready<0 ? c.Selected!=0 || c.OwnerX!=0 || c.PeerX!=0 :
                c.Selected is not (200 or 205) || c.Push!=null ||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(c.OwnerX)) ||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(c.PeerX))) ||
            c.Push!=null && cast.Recovery!.ReturnFrame<0))
            throw new ArgumentException("Invalid close command cursor.");
        if(Funding is {} flow)
        {
            if(cast.StartPower!=1999 || Sequence!=null || Close!=null || Interlude==null || Attempt!=null ||
               GuardReturn>=0 || cast.Contact?.Guarded==true || flow.Normal< -1 ||
               (flow.Receipt!=null || FundingSuspended)!=(Earlier!=null) ||
               flow.Window is {} window && (window.Exit< -1 || window.Exit>=h.Frame || window.Skipped<0 ||
                   Earlier==null && window.Skipped!=0 || window.Exit>=0 && Earlier==null &&
                   (!FundingActive || Interlude.Fresh<0 || window.Exit<Interlude.Fresh+3-window.OverlapSlots ||
                    h.Frame>Interlude.Fresh+3 || h.Frame-window.Exit>window.OverlapSlots) ||
                   FundingSuspended && (window.Exit!=-1 || h.Frame-cast.Press-window.Skipped<1 ||
                       h.Frame-cast.Press-window.Skipped>window.OverlapSlots)) ||
               FundingActive && Ready!=flow.Normal ||
               Earlier==null && !FundingActive && Ready!=-1 ||
               FundingActive && (h.LastDirection!=0 || h.LastForwardFrame!=-1 || h.LastBackFrame!=-1 ||
                   h.Punch!=(h.QuietSource?new SourceActualPunchHistory(h.Frame==flow.Normal+1,flow.Normal):new())) ||
               flow.Receipt is {} paid && (paid is not {Paid:true,Clock.Reaction.TerminalRequested:true} ||
                   paid.Boundary.Frame<=flow.Normal || paid.Boundary.Frame+paid.Clock.ActiveTicks+1+(flow.Window?.Skipped??0)!=(flow.Window?.Exit??cast.Press) ||
                   paid.Boundary.Frame<=Earlier!.ReturnFrame || paid.AttackPower+Earlier.OwnerPower<1000))
                throw new ArgumentException("Invalid hit-funded lifetime.");
            return;
        }
        if(cast.StartPower==2000)
        {
            if(Attempt!=null)throw new ArgumentException("Unowned command attempt.");
            return;
        }
        if(Earlier!=null || LastId>58 || GuardReturn>=0)
            throw new ArgumentException("Unfunded second allocation.");
        var r=cast.Recovery!;
        var f=h.Root;
        if(Attempt is not {} input)
        {
            if(Ready!=-1 || h.QuietSource && r.ReturnFrame>=0 && f.State==20 && Forward!=h.Frame-1 && Interlude is not {Back:>=0})
                throw new ArgumentException("Lost retry cursor.");
            return;
        }
        int age=h.Frame-1-Forward;
        // The short command follows an independent, fully recovered X.
        // Unlike the original held-Back retry it is published atomically
        // when the source has selected an actual ordinary attack.
        int turnAge=Interlude==null?13:2;
        int pressAge=turnAge+1;
        if(input.Meter!=cast.StartPower-1000 || Forward<=r.ReturnFrame || r.ReturnFrame<=r.RetiredFrame ||
           r.RetiredFrame<0 || r.Cursor is not {ThrowImmune:0,AllImmune:0} || age<1 ||
           cast.Contact is not {Paid:true,Guarded:false} || cast.Helper!=null || cast.Effects!=null ||
           !cast.Released || cast.Pause!=0 || cast.Protected!=0 || cast.MoveTime!=0 ||
           Interlude!=null && (age<pressAge || Interlude.Fresh!=Forward || Interlude.Return<0) ||
           PeerForward>Forward+turnAge-1 || input.Turn!=(age>=turnAge?Forward+turnAge:-1) ||
           input.Press!=(age>=pressAge?Forward+pressAge:-1) || Ready!=input.Press)
            throw new ArgumentException("Invalid recovered command consumption.");
        if(Ready<0)
        {
            if(h.QuietSource && (f.State!=20 || f.Time!=age+1 || f.Animation!=(input.Turn<0?21:20)) ||
               !h.QuietSource && (f.State==20)!=(PeerForward==h.Frame-1))
                throw new ArgumentException("Invalid held direction.");
            return;
        }
        if(h.QuietSource)
        {
            if(h.Punch is not {} punch || punch.LastPressFrame<Ready ||
               h.LastForwardFrame<input.Turn || h.LastBackFrame<input.Turn-1 ||
               punch.LastPressFrame==Ready && punch.Held!=(age==pressAge) ||
               age==pressAge && (f.State!=(Close?.Selected??200) || f.Time!=1 || f.PreviousState!=0 ||
                   f.Attack?.EntryFrame!=Ready || f.Attack.ActivatedFrame!=Ready || !f.Attack.HitDefActive ||
                   f.Power!=input.Meter || h.LastForwardFrame!=input.Turn || h.LastBackFrame!=input.Turn-1))
                throw new ArgumentException("Missing physical button receipt.");
        }
        else if(h.LastForwardFrame<PeerForward || age==pressAge && (f.State!=0 || h.LastForwardFrame!=PeerForward))
            throw new ArgumentException("Lost opposing movement history.");
    }
}
