namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceRugalOwnedSession
{
    private bool _wideUnified;

    /// <summary>One explicit source owner with the prior single, dual and Trip
    /// source programs. Selects the reaction authority only after the actual
    /// original positive state has been chosen by physical input and distance.
    /// This remains a one-action quiet-peer scope, not a character import.</summary>
    public static SourceRugalOwnedSession ParseWideUnifiedNormals(byte[] global,byte[] slice,byte[] ids,byte[] motion,byte[] horizontal,
        byte[] normals,byte[] geometry,byte[] peer,byte[] crouch,byte[] idle,byte[] reactionGeometry,byte[] trip)
    {
        var p=ParseWideTwoHitSet(global,slice,ids,motion,horizontal,normals,geometry,peer,crouch,idle,reactionGeometry);
        p._wideTrip=new SourceRugalTripProgram(trip);
        p._wideUnified=true;return p;
    }

    // Q116 explicitly proved these first-hit-to-second-hit ranges. Outside
    // them the existing single/last-hit source path still rejects an
    // unproved earlier activation rather than claiming a second settlement.
    private static bool SelectUnifiedDouble(SourceRugalNormalSetFrame cursor)
    {
        float gap=cursor.BodyGap+33;
        return cursor.OriginalState switch
        {
            215 or 235=>gap is >=40 and <56,
            230=>gap is >=60 and <=65,
            _=>false
        };
    }
    private static SourceRugalWideNormalTrack SelectUnifiedRoute(SourceRugalWideNormalTrack track,SourceRugalNormalSetFrame cursor)
    {
        if(track.Unified!=true||track.Cursor!=null||track.TwoHit!=null||track.TwoHitSet!=null||track.TripProduct!=null)
            throw new ArgumentException("Unproved unified route selection.");
        bool two=SelectUnifiedDouble(cursor),trip=cursor.OriginalState==430;
        return track with{TwoHit=two?true:null,TwoHitSet=two?true:null,TripProduct=trip?SourceRugalTripProgram.Digest:null};
    }
    private static void ValidateUnifiedRoute(SourceRugalOwnedFrame f,SourceRugalWideNormalTrack t)
    {
        if(t.Settlement!=true||t.EarlyReturn!=true||t.IdleProduct!=SourceRugalPeerIdleProgram.Digest||
           t.Walk!=null||f.OpeningHandoff!=null||
           t.Cursor==null&&(t.TwoHit!=null||t.TwoHitSet!=null||t.TripProduct!=null||t.Second!=null||t.Trip!=null))
            throw new ArgumentException("Unproved unified normal scope.");
        if(t.Cursor is {} c)
        {
            bool two=SelectUnifiedDouble(c),trip=c.OriginalState==430;
            if(t.TwoHit!=(two?true:null)||t.TwoHitSet!=(two?true:null)||t.TripProduct!=(trip?SourceRugalTripProgram.Digest:null)||
               !two&&t.Second!=null||!trip&&t.Trip!=null||trip&&t.Receiver!=null)
                throw new ArgumentException("Unproved unified selected normal authority.");
        }
    }
}
