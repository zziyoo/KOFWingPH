using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

/// <summary>Committed global state for the controlled, no-contact source host.
/// Display IDs belong to the execution child of this seat, never to the root.</summary>
public sealed record SourceOwnedGlobalState(
    int Ticks, uint Float1, uint CustomDefense, bool DefenseMulDelay, bool NoAirGuard, bool NoJuggleCheck,
    int HelperId, int HelperTime, IReadOnlyList<int> DisplayIds, int DirectionAge, uint RecentDirections, long OtherDraws)
{
    public IReadOnlyList<int> DisplayIds {get;init;} =
        Array.AsReadOnly((DisplayIds ?? throw new ArgumentException("Missing display set.")).ToArray());
    internal static SourceOwnedGlobalState Empty => new(0,0,0x3f800000,false,false,false,0,0,[],0,0,0);

    internal void Validate(SourceActualNeutralFrame f)
    {
        const uint one = 0x3f800000;
        bool live = Ticks > 0;
        if (Ticks is <0 or >600 || f.Time < 0 || f.Time > Ticks ||
            f.State is not (0 or 20) || f.PreviousState is not (0 or 20) ||
            f.Power != 0 || f.ContactFreeze != 0 || f.Hit != null || f.Attack != null || f.Session != null ||
            f.Variables is not {Count:60} || f.Variables.Where((v,i)=>v!=(live&&i==8?1:0)).Any() ||
            Float1 != (live?one:0) || CustomDefense != one || DefenseMulDelay != live || NoAirGuard != live ||
            NoJuggleCheck != live || HelperId != (live?8000:0) || HelperTime != Ticks ||
            DisplayIds.Count != (live?2:0) || DirectionAge < 0 || DirectionAge > Ticks ||
            (!live && (f.Animation!=0 || f.VelocityX!=0 || f.AirTime!=0 || f.PreviousState!=0)))
            throw new ArgumentException("Unproved owned global bank, helper or clock.");
    }

    internal void ValidateHost(SourceActualNeutralHostState host,int seat,long draws)
    {
        var f = host.Root;
        Validate(f);
        // The last twelve samples cover the 10-tick double tap and
        // boundary guard. Clearing an earlier press on restore must not
        // turn an unproved dash into an ordinary walk.
        int direction=host.LastDirection==0?0:host.LastDirection==1?1:2;
        int lastForward=-1,lastBack=-1;
        for(int n=0;n<12;n++)
        {
            int sample=(int)(RecentDirections>>(n*2)) & 3;
            if(sample==3 || n>=Ticks && sample!=0 || n<DirectionAge && sample!=direction ||
                n<f.Time && (sample==0)!=(f.State==0))
                throw new ArgumentException("Invalid sampled direction.");
            if(sample==1 && lastForward==-1)lastForward=Ticks-1-n;
            if(sample==2 && lastBack==-1)lastBack=Ticks-1-n;
        }
        bool History(int expected,int last)=>expected==-1 ? last<Math.Max(0,Ticks-12) : expected==last;
        int lastMovement=Math.Max(host.LastForwardFrame,host.LastBackFrame);
        int opposite=host.LastDirection==1?host.LastBackFrame:host.LastForwardFrame;
        if (RecentDirections>=1u<<24 || !History(lastForward,host.LastForwardFrame) || !History(lastBack,host.LastBackFrame) ||
            (RecentDirections&3)!=direction ||
            (f.State==0 ? lastMovement!=Ticks-f.Time-1 || f.PreviousState!=(Ticks==f.Time?0:20) :
              f.PreviousState!=0 || (DirectionAge<f.Time?opposite!=Ticks-DirectionAge-1:
                  opposite>=0 && opposite>=Ticks-f.Time-1)))
            throw new ArgumentException("Unproved direction history or neutral transfer.");
        if (OtherDraws!=draws-Ticks || f.Owner != SourceActualNeutralProgram.OwnedDigest || host.Frame != Ticks ||
            f.Facing != (seat==0?1:-1) || host.QuietSource || host.Punch != null ||
            host.ContactGeometry || host.MixedWhiff || f.State != (host.LastDirection==0?0:20) ||
            f.Animation != (host.LastDirection==0?0:host.LastDirection==1?20:21) ||
            (Ticks!=0 && (f.Time==0 || DirectionAge==0 || DirectionAge>f.Time ||
              (f.State==0 && (DirectionAge!=f.Time || f.VelocityX!=0)) ||
              DisplayIds[0]!=4000+seat*100 || DisplayIds[1]!=DisplayIds[0]+2)))
            throw new ArgumentException("Owned display, action or command history drift.");
    }
}
