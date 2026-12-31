using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // Committed standing authority only. Positive states and a general
    // pre-minus-one scheduler are not yet bound by this inspection entry.
    internal SourceLiveRouteActor LiveStandingActor(FighterState fighter)
    {
        var host=fighter.SourceActualNeutralHost??throw new ArgumentException("Missing actual host.");
        var data=host.OwnedRound??throw new ArgumentException("Missing actual round.");
        var p=data.Foreign?Foreign??throw new ArgumentException("Missing independent peer source."):this;
        if(host.Root.Owner!=p.Owner||host.Root.State!=0||host.Root.Attack!=null||host.Root.ContactFreeze!=0||
           !data.Control||data.Match?.Clock is not {Phase:2,Pause:null or {Remaining:0,Buffer:>=0}}||data.Guard!=null||data.GuardHit!=null||data.Reaction!=null||data.BorrowedNormal!=null||data.Sweep!=null||data.Match?.Jump!=null||data.Match?.Lethal!=null||
           data.Match?.Special is {} sp&&sp.StateOwner!=fighter.Id||fighter.PositionY!=FixedPoint.Zero||fighter.VelocityY!=FixedPoint.Zero||data.SwitchAlive||data.Match?.FlashTime>=0)
            throw new ArgumentException($"Outside committed standing source authority: owner={host.Root.Owner==p.Owner} seat={fighter.Id} state={host.Root.State} attack={host.Root.Attack!=null} freeze={host.Root.ContactFreeze} control={data.Control} phase={data.Match?.Clock.Phase} pause={data.Match?.Clock.Pause!=null} guard={data.Guard!=null}/{data.GuardHit!=null} rx={data.Reaction!=null} borrowed={data.BorrowedNormal!=null} sweep={data.Sweep!=null} jump={data.Match?.Jump!=null} lethal={data.Match?.Lethal!=null} special={data.Match?.Special?.StateOwner} y={fighter.PositionY}/{fighter.VelocityY} switch={data.SwitchAlive} flash={data.Match?.FlashTime}.");
        var body=new SourceLiveRouteBody("S","I",p.SourceFront,-p.SourceBack,0,0,1,3000,p.SourceLife,data.BirthPalette?.Slot??1,true,true)
            {Unbound=true,FlatGround=true,P2RootAuthority=true};
        // The admitted host forbids projectile objects. Other helper and AIR
        // queries remain unavailable: its specialized actor receipts are not
        // an inventory of all native animations or complete helper values.
        return SourceLiveRouteActor.FromHost(fighter.Id,p._archiveSha256,host,body,null,null,[],Enumerable.Range(0,60).ToArray());
    }
}
