using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// Immutable pre-hit evidence. The AIR reply retains the integration sample,
// while the pose and both host roots publish the translated positions.
public sealed record SourceAirPush(int Frame,SourceBodyPush Before,int AirElement,int GroundElement,
    int AirHurt,int GroundHurt,SourceAirPush? Previous);

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasAirPush=>_launch?.Intercept?.Bodies!=null;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseAirPushSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (flyer,runner)=ParseAirInterceptSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        var lib=flyer._launch!;
        if(lib!=runner._launch || lib.Victim.GetProperty("resources").GetProperty("archiveSha256").GetString()!=flyer._archiveSha256 ||
           lib.Owner.GetProperty("owner").GetProperty("archiveSha256").GetString()!=runner._archiveSha256)
            throw new ArgumentException("Unbound player push owners.");
        // The authenticated launch victim is now the aerial attacker. The
        // route library has already checked both weights and push factors.
        var size=lib.Victim.GetProperty("constants");
        if(size.GetProperty("front").GetInt32()!=flyer.SourceFront)
            throw new ArgumentException("Unbound standing width.");
        lib.Intercept!.Bodies=new(size.GetProperty("airFront").GetInt32(),lib.Routes!.ReceiveHeight,
            runner.SourceFront,lib.Routes.AttackHeight);
        return (flyer,runner);
    }

    // Applicable after push and throughout the frozen contact. A landing or
    // any unpaired action immediately restores the ordinary ground contract.
    internal static int? InterceptGap(SourceActualNeutralProgram left,SourceActualNeutralProgram right,
        SourceActualNeutralFrame a,SourceActualNeutralFrame b)
    {
        if(left._launch?.Intercept?.Bodies is not {} bodies || left._launch!=right._launch ||
           a.Pursuit!=b.Pursuit || a.Pursuit?.Run is not {Running:true,Body:{} pose})return null;
        var flyer=left.HasQuietSource?a:b;
        var ground=left.HasQuietSource?b:a;
        if(flyer.State!=600 || ground.State is not (100 or 150 or 5000) || !pose.Matches(ground) ||
           flyer.Pursuit?.Hit is not {Pose.State:600,Reply.Active:true} hit ||
           hit.Pose.X!=flyer.PositionX || flyer.Facing!=-ground.Facing)return null;
        return bodies.Fronts;
    }

    // Pinned engine, local scale 1, inward-facing pair, horizontal stage,
    // equal priority, unit push factors and equal mass. No wall correction.
    private sealed class AirGroundBodies(int airFront,int airHeight,int groundFront,int groundHeight)
    {
        internal int Fronts=>airFront+groundFront;

        private static bool Intersects(LocalBox a,LocalBox b,float x,float y,float z,int facing)
        {
            float aLeft=x+(facing>0?-a.R:a.L),aRight=x+(facing>0?-a.L:a.R);
            float bLeft=z+(facing>0?b.L:-b.R),bRight=z+(facing>0?b.R:-b.L);
            return Math.Min(aRight,bRight)>=Math.Max(aLeft,bLeft) &&
                Math.Min(a.B+y,b.B)>=Math.Max(a.T+y,b.T);
        }

        internal SourceReplyRun Resolve(SourceReplyRun run,ref SourceAirImpact hit,int frame,int facing,
            ContactAir air,int ai,ContactAir ground,int gi)
        {
            var p=run.Body!;
            float x=F(hit.Pose.X),y=F(hit.Pose.Y),z=F(p.X);
            if((x-z)*facing<=Math.Max(airFront,groundFront) || p.State is not (100 or 101 or 120))
                throw new ArgumentException("Unproved body order.");
            // With ordered centres outside each other's fronts, these are
            // exactly the two inner X edges. Preserve each float32 rounding.
            float overlap=facing*((z+facing*groundFront)-(x-facing*airFront));
            if(overlap<=0)return run;
            if(y < -groundHeight || y>airHeight)
                throw new ArgumentException("Unlinked vertical pass.");
            var hurt=air.Hurt[ai];
            var other=ground.Hurt[gi];
            for(int i=0;i<hurt.Length;i++)
            for(int j=0;j<other.Length;j++)
            {
                if(!Intersects(hurt[i],other[j],x,y,z,facing))continue;
                if(p.State!=100 || run.Push?.Previous?.Previous!=null)
                    throw new ArgumentException("Unproved guard or extended pushing.");
                uint left=facing==1?p.X:hit.Pose.X,right=facing==1?hit.Pose.X:p.X;
                var before=new SourceBodyPush(left,right,Bits(overlap));
                float shift=facing*(overlap*0.5f);
                hit=hit with{Pose=hit.Pose with{X=Bits(x+shift)}};
                return run with{Body=p with{X=Bits(z-shift)},
                    Push=new(frame,before,ai+1,gi+1,i,j,run.Push)};
            }
            throw new ArgumentException("Unlinked pass without hurt overlap.");
        }
    }
}
