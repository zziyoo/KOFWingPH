using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>Living fall attached to the paid receiver, independent of the lifetime
/// of the attacking helper. ReturnFrame is set only by the actual Ctrl transfer.</summary>
public sealed record SourceCastRecovery(SourceLiveRecoveryFrame? Cursor=null,int FallTime=0,
    int RetiredFrame=-1,int ReturnFrame=-1,int WalkStart=-1,int LastWalk=-1,int Punch=-1)
{
    internal void Validate(SourcePublicCast cast,SourceActualNeutralHostState h)
    {
        var f=h.Root;
        var receipt=cast.Contact;
        if(RetiredFrame < -1 || RetiredFrame>=h.Frame ||
           RetiredFrame>=0 && (cast.Helper!=null || cast.Press<0 || RetiredFrame<=cast.Press) ||
           ReturnFrame < -1 || ReturnFrame>=h.Frame || FallTime<0 || FallTime>h.Frame ||
           WalkStart < -1 || LastWalk < WalkStart || LastWalk>=h.Frame || LastWalk-WalkStart>=12 ||
           Punch < -1 || Punch>=h.Frame || Punch>=0 && (LastWalk<0 || Punch<=LastWalk) ||
           WalkStart>=0 && (ReturnFrame<0 || WalkStart<=ReturnFrame))
            throw new ArgumentException("Invalid fall or returned input clock.");
        if(Cursor==null)
        {
            if(ReturnFrame!=-1 || receipt!=null && RetiredFrame>=0 ||
               receipt==null && FallTime!=0 || !h.QuietSource && receipt!=null && FallTime!=f.Time)
                throw new ArgumentException("Invalid pre-launch cursor.");
            return;
        }
        if(receipt is not {Paid:true} || Cursor.ActiveTicks<1 || Cursor.ActiveTicks>h.Frame-receipt.Boundary.Frame ||
           Cursor.Facing!=(receipt.Boundary.Defender==0?1:-1) ||
           !SourceFloat32.Finite(Cursor.PositionY) || !SourceFloat32.Finite(Cursor.VelocityY) ||
           !SourceFloat32.Finite(Cursor.OriginX) || Cursor.DownTime is <0 or >30 ||
           Cursor.FallCount is <0 or >1 || Cursor.ThrowImmune is <0 or >12 || Cursor.AllImmune is <0 or >3)
            throw new ArgumentException("Unpaid or invalid public fall.");
        if(h.QuietSource)return;
        if(ReturnFrame<0)
        {
            if(f.State is not(5030 or 5050 or 5100 or 5101 or 5110 or 5120) || f.Time<1 ||
               FallTime!=receipt.Shake+Cursor.ActiveTicks-(f.State==5120?f.Time:0))
                throw new ArgumentException("Unlinked active public fall.");
            return;
        }
        int age=h.Frame-1-ReturnFrame;
        if(cast.ContinueSession)
        {
            if(WalkStart!=-1 || LastWalk!=-1 || Punch!=-1 || Cursor.PositionY!=0 || Cursor.VelocityY!=0 ||
               Cursor.ThrowImmune!=Math.Max(0,12-age) || Cursor.AllImmune!=Math.Max(0,3-age))
                throw new ArgumentException("Stale get-up mask or competing command owner.");
            return;
        }
        if(f.State is not(0 or 20 or 200) || RetiredFrame<0 || Cursor.PositionY!=0 || Cursor.VelocityY!=0 ||
           Cursor.ThrowImmune!=Math.Max(0,12-age) || Cursor.AllImmune!=Math.Max(0,3-age) ||
           f.State==200 && (Punch<0 || f.Attack?.EntryFrame!=Punch) ||
           (f.State==20)!=(LastWalk==h.Frame-1))
            throw new ArgumentException("Invalid control handoff.");
    }
}
