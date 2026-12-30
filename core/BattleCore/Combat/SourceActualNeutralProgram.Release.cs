using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private (string Name,string Keys,int Window)[]? _release;
    private uint? _walkExitX;
    internal bool HasRelease=>_release!=null;
    private int MixedLimit=>HasRelease?SourceNormalSequence.ReleaseContacts:SessionLimit;

    /// <summary>Bind physical command names to the existing horizontal proof.
    /// State 20 and standing friction remain owned by each root.</summary>
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseReleaseSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release)
    {
        if(Convert.ToHexString(SHA256.HashData(release))!=
           "2B382580A9A03A5C0644DAD9F3FA649465C2B7E7B142F90B6390B4A53E546ECC")
            throw new ArgumentException("Unverified release commands.");
        var (a,b)=ParseReselectSession(pair,subject,peer,cast,recovery,session,commands,recast,close,1000);
        using var doc=JsonDocument.Parse(release);
        var roots=doc.RootElement.GetProperty("roots");
        void Attach(SourceActualNeutralProgram p,JsonElement proof)
        {
            var rows=proof.GetProperty("windows").EnumerateArray().ToArray();
            if(proof.GetProperty("source").GetString()!=p._archiveSha256 ||
               !p._horizontalX.SequenceEqual(rows.Select(r=>(r.GetProperty("forward").GetBoolean(),
                 r.GetProperty("back").GetBoolean(),r.GetProperty("ticks").GetInt32()))))
                throw new ArgumentException("Foreign release window.");
            p._release=p._closeVariant!._release=rows.Select(r=>(r.GetProperty("name").GetString()!,
                r.GetProperty("keys").GetString()!,r.GetProperty("ticks").GetInt32()-1)).ToArray();
            if(p._release.Any(c=>!p._commands.Contains(c.Name)))
                throw new ArgumentException("Missing command owner.");
            if(p._quietStand==null)
            {
                // The peer uses its own State 0. Bind the x assignment
                // reached via the PrevStateNo=20 trigger, not the y reset.
                var stop=p._states[0].EnumerateArray().Single(c=>c.GetProperty("kind").GetString()=="velset" &&
                    c.GetProperty("effect").TryGetProperty("x",out _));
                var test=stop.GetProperty("groups")[2][0].GetProperty("args")[0];
                if(test.GetProperty("value").GetString()!="=" ||
                   test.GetProperty("args")[0].GetProperty("value").GetString()!="prevstateno" ||
                   test.GetProperty("args")[1].GetProperty("value").GetString()!="20")
                    throw new ArgumentException("Unverified walk exit.");
                p._walkExitX=p._closeVariant!._walkExitX=Bits(stop.GetProperty("effect").GetProperty("x").GetSingle());
            }
        }
        Attach(a,roots[0]);
        Attach(b,roots[1]);
        return (a,b);
    }

    // With neither horizontal held, native braking changes 20 -> 0 before
    // -1. No stand physics has run on this tick when ChangeState sees X.
    internal SourceWalkRelease? ReleaseEdge(SourceActualNeutralHostState host,InputBits key)
    {
        if(AirButton(host))return null;
        if(!HasRelease || key!=InputBits.LightPunch || host.PublicRound?.Cast?.AfterRise!=true)return null;
        var f=host.Root;
        int forward=host.LastForwardFrame,back=host.LastBackFrame;
        int delay=host.Frame-1-Math.Max(forward,back);
        bool recent=delay<=SourceWalkRelease.CoastLimit;
        bool advance=forward>back;
        if(f.State==20 && (f.Time<=0 || f.Animation!=(advance?20:21) ||
                host.LastDirection!=(advance?1:-1) || delay!=0) ||
           f.State==0 && (host.LastDirection!=0 || f.Animation!=0 || delay<1 ||
               recent && (f.PreviousState!=20 || f.Time!=delay)) ||
           host.Punch is not {Held:false} || host.Punch.LastPressFrame>=0 &&
               host.Frame-host.Punch.LastPressFrame<=AfterPunchWindow && !IsWallRepeat(host) && !IsWhiffPress(host))
            throw new ArgumentException("Inconsistent walk release.");
        var receipt=new SourceWalkRelease(forward,back,f.Time,f.VelocityX,null);
        return receipt with{Command=ReleaseCommand(receipt,host.Frame,host.PublicRound.Cast.Chain?.Sequence?.Wall,host.PublicRound.Cast.Chain)};
    }

    private string? ReleaseCommand(SourceWalkRelease edge,int frame,SourceWallWalk? wall=null,SourceRecast? chain=null)
    {
        int last=Math.Max(edge.Forward,edge.Back);
        int delay=frame-1-last;
        bool advance=edge.Forward>edge.Back;
        if(edge.Forward< -1 || edge.Back< -1 || delay<0 || edge.Time<=0 || edge.Time>frame)
            throw new ArgumentException("Invalid release age.");
        if(delay>SourceWalkRelease.CoastLimit)
        {
            // One certified held Forward, then only neutral samples. There
            // is no second edge for FF and the opposing key has expired.
            bool isolated=HasWallWalk && HasQuietSource && wall is {Stop:>=0,Back:-1} &&
                edge.Forward==wall.Stop-1 && edge.Back<wall.Start && WallButtonRest(delay) &&
                _horizontalX.All(c=>c.Back && frame-edge.Back>c.Ticks);
            if(edge.VelocityX!=0 || !isolated && !IsolatedPunch(frame,edge.Forward,edge.Back))
                throw new ArgumentException("Unproved delayed button.");
            return null;
        }
        if(last<0 || edge.Forward==edge.Back || delay!=0 && edge.Time!=delay)
            throw new ArgumentException("Invalid walk direction.");
        uint v=_walk.StandMotion(advance?_walk.ForwardBits:_walk.BackBits).VelocityAfterX;
        for(int tick=0;tick<delay;tick++)
        {
            if(_quietStand!=null)
            {
                int anim=tick==0?(advance?20:21):0;
                var stand=_quietStand.Execute(new(tick,anim,tick-Duration(anim),v,0,true,true,0));
                if(stand.RequestedState!=null || stand.After.Animation!=0 || stand.After.VelocityY!=0)
                    throw new ArgumentException("Unproved coast.");
                v=_walk.StandMotion(stand.After.VelocityX).VelocityAfterX;
            }
            else
            {
                // ActRoot runs the full controller list during live steps.
                v=_walkExitX??throw new ArgumentException("Missing brake controller.");
            }
        }
        if(v!=edge.VelocityX)throw new ArgumentException("Wrong pre-brake velocity.");
        string? matched=null;
        foreach(var (name,keys,window) in _release!)
        {
            if(keys=="~F,B,F,x")
            {
                if(Math.Min(edge.Forward,edge.Back)>=0 && frame-Math.Min(edge.Forward,edge.Back)<=window+1)
                {
                    if(!FreshRelease(chain,edge,frame,out bool complete))
                        throw new ArgumentException("Unresolved opposing direction in command window.");
                    if(complete)matched=name;
                }
                continue;
            }
            if(delay<window && keys==(advance?"/F,x":"/B,x"))matched=name;
        }
        return matched;
    }

    private static bool ValidPressPose(SourceActualNeutralFrame f,bool allowRelease)=>
        f.State==0 && f.VelocityX==0 || allowRelease && (f.State==20 || f.State==0 && f.PreviousState==20);
}
