using System.Text.Json.Serialization;

namespace NewKOF.BattleCore.State;

/// <summary>One physical X consumed by a source transfer. Includes misses,
/// which have no entry in the damage or block ledger.</summary>
public sealed record SourceNormalChoice(int Frame,int Attacker,int State,uint AttackerX,
    uint DefenderX,int IdleAirTime,SourceNormalChoice? Earlier);

public sealed record SourceNormalSequence(SourceNormalChoice? Last=null,SourceBodyPush? Push=null);

public sealed partial record SourceRecast
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceNormalSequence? Sequence {get;init;}

    private void ValidateSequence(SourceActualNeutralHostState h)
    {
        if(Sequence==null)return;
        if(Close==null || (Ready<0)!=(Sequence.Last==null) || Sequence.Push!=null && Ready<0)
            throw new ArgumentException("Missing standing sequence.");
        int seat=h.Root.Facing==1?0:1;
        int previous=h.Frame,count=0;
        int lastButton=-1;
        for(var entry=Sequence.Last;entry!=null;entry=entry.Earlier)
        {
            if(++count>4 || entry.Frame>=previous || entry.Frame<Ready || entry.Attacker is not (0 or 1) ||
               entry.State is not (200 or 205) || entry.State==205 && (entry.Attacker==seat)!=h.QuietSource ||
               entry.IdleAirTime<1 || entry.Earlier==null && (entry.Frame!=Ready || entry.State!=Close.Selected ||
                  (entry.Attacker==seat)!=h.QuietSource || entry.AttackerX!=Close.OwnerX || entry.DefenderX!=Close.PeerX))
                throw new ArgumentException("Unverified normal order.");
            if(lastButton<0 && entry.Attacker==seat)lastButton=entry.Frame;
            previous=entry.Frame;
        }
        if(Ready>=0 && (h.Punch?.LastPressFrame!=lastButton || h.Punch.Held!=(lastButton==h.Frame-1) ||
           h.Root.Attack is {} active && (Sequence.Last!.Attacker!=seat ||
               active.EntryFrame!=Sequence.Last.Frame || h.Root.State!=Sequence.Last.State)))
            throw new ArgumentException("Unverified normal input receipt.");
    }
}
