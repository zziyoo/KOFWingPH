using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

public sealed record SourcePursuitChoice(int State,int Site,int TargetState,uint TargetX,int Front,int Distance);
public sealed record SourceRecoveryDrive(int Press,int Release=-1,int Walk=-1);

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasPursuitChoices=>_launch?.Choices!=null;
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseClosePursuitSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices)
    {
        var (d,a)=ParseRetreatContactSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air);
        if(Convert.ToHexString(SHA256.HashData(choices))!="863EBA4DC5714A7304F7F80B0617D859160CF1E98AFC70BD972D5F0D7EB9D4C5")
            throw new ArgumentException("Unknown pursuit normal set.");
        using var doc=JsonDocument.Parse(choices);
        using var source=JsonDocument.Parse(pair);
        var p=doc.RootElement;
        var roots=source.RootElement.GetProperty("roots");
        var cue=p.GetProperty("cue");
        var near=ParseSet(p.GetProperty("normalSet"))._profiles![cue.GetProperty("state").GetInt32()];
        if(near._archiveSha256!=a._archiveSha256 || near._hitSite!=cue.GetProperty("line").GetInt32() ||
           near._pause!=a._pause || near.SourceFront!=a.SourceFront || near._attackDistance!=a._attackDistance)
            throw new ArgumentException("Pursuit owner or airborne profile mismatch.");
        near._profiles=null;
        near._owner=a.Owner;
        near._publicEntry=new SourceMixedOpening(roots[1],true,
            roots[0].GetProperty("host").GetProperty("name").GetString(),1,a.Owner,cue);
        near._launch=a._launch;
        near._standard=a;
        near._closeVariant=a._closeVariant;
        near.HasCastSession=a.HasCastSession;
        near.HasContinuous=a.HasContinuous;
        near._strikePriority=a._strikePriority;
        near._standingGuard=a._standingGuard;
        near._cast=a._cast;
        near._castFall=a._castFall;
        near._recastGuard=a._recastGuard;
        var sites=p.GetProperty("sites");
        a._launch!.Choices=new(near,p.GetProperty("limit").GetInt32(),sites[0].GetInt32(),sites[1].GetInt32());
        return (d,a);
    }

    // Predict only the library to bind. ActRoot must still execute the actual
    // ordered -1 controllers and publish the same ChangeState site.
    private sealed record PursuitLibrary(SourceActualNeutralProgram Near,int Limit,int NearSite,int FarSite)
    {
        internal SourcePursuitChoice Choose(SourceActualNeutralProgram a,SourceActualNeutralProgram d,
            uint x,uint enemyX,int state,int facing)
        {
            int front=state switch
            {
                105=>a._launch!.Fall.ReceiverAirFront,
                20 or 106=>d.SourceFront,
                _=>throw new ArgumentException("Unknown retreat posture.")
            };
            int distance=a.StandingDistance((F(enemyX)-F(x))*facing,front);
            return distance<=Limit ? new(Near.AttackState,NearSite,state,enemyX,front,distance)
                :new(a.AttackState,FarSite,state,enemyX,front,distance);
        }
    }

    internal static bool TouchingFronts(SourceActualNeutralProgram left,SourceActualNeutralProgram right,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b)=>
        left.HasPursuitChoices && a.Pursuit?.Choice!=null &&
        F(a.PositionX)+left.SourceFront==F(b.PositionX)-right.SourceFront &&
        F(b.PositionX)-F(a.PositionX)>=MathF.BitDecrement(MathF.BitDecrement((float)(left.SourceFront+right.SourceFront)));

    private SourceActualNeutralProgram PursuitBody(SourcePursuit p)=>
        _launch?.Choices is {} set && p.Choice?.State==set.Near.AttackState ? set.Near:this;
}
