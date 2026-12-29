namespace NewKOF.BattleCore.State;

/// <summary>Cursor for one new direction sequence. Press is the consumed
/// button edge. The charge at recognition remains fixed after later hits.</summary>
public sealed record SourceCommandRetry(int Meter,int Turn=-1,int Press=-1);

public sealed partial record SourceRecast
{
    internal SourceActualNeutralHostState PublishInput(SourceActualNeutralHostState host)=>
        host.QuietSource
            ?host with{Punch=new(true,Ready),LastForwardFrame=Attempt!.Turn,LastBackFrame=Attempt.Turn-1}
            :host with{LastForwardFrame=PeerForward};

    private void ValidateRetry(SourcePublicCast cast,SourceActualNeutralHostState h)
    {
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
            if(Ready!=-1 || h.QuietSource && r.ReturnFrame>=0 && f.State==20 && Forward!=h.Frame-1)
                throw new ArgumentException("Lost retry cursor.");
            return;
        }
        int age=h.Frame-1-Forward;
        if(input.Meter!=cast.StartPower-1000 || Forward<=r.ReturnFrame || r.ReturnFrame<=r.RetiredFrame ||
           r.RetiredFrame<0 || r.Cursor is not {ThrowImmune:0,AllImmune:0} || age<1 ||
           cast.Contact is not {Paid:true,Guarded:false} || cast.Helper!=null || cast.Effects!=null ||
           !cast.Released || cast.Pause!=0 || cast.Protected!=0 || cast.MoveTime!=0 ||
           PeerForward>Forward+12 || input.Turn!=(age>=13?Forward+13:-1) ||
           input.Press!=(age>=14?Forward+14:-1) || Ready!=input.Press)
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
               punch.LastPressFrame==Ready && punch.Held!=(age==14) ||
               age==14 && (f.State!=200 || f.Time!=1 || f.PreviousState!=0 ||
                   f.Attack?.EntryFrame!=Ready || f.Attack.ActivatedFrame!=Ready || !f.Attack.HitDefActive ||
                   f.Power!=input.Meter || h.LastForwardFrame!=input.Turn || h.LastBackFrame!=input.Turn-1))
                throw new ArgumentException("Missing physical button receipt.");
        }
        else if(h.LastForwardFrame<PeerForward || age==14 && (f.State!=0 || h.LastForwardFrame!=PeerForward))
            throw new ArgumentException("Lost opposing movement history.");
    }
}
