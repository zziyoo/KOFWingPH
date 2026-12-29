using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Completed multi-root interactions. A block consumes one contact and
/// a trade consumes two. Ordinary single hits keep their original shared ledger.</summary>
public sealed record SourceExchange(int Frame,int End,SourceExchange? Previous,
    SourceStandingBlock? Guard=null,uint AttackerX=0,int Earned=0,int Given=0,
    SourceActualHit? ReceivedP1=null,SourceActualHit? ReceivedP2=null)
{
    internal int Count=>(Guard==null?2:1)+(Previous?.Count??0);
    internal int Damage(int seat)=>(Previous?.Damage(seat)??0)+
        ((seat==0?ReceivedP1:ReceivedP2)?.Damage??0);
    internal int Power(int seat)=>(Previous?.Power(seat)??0)+(Guard!=null?
        (Guard.Contact?.Attacker==seat?Earned:Given):
        ((seat==0?ReceivedP1:ReceivedP2)?.ReceivePower??0)+
        ((seat==0?ReceivedP2:ReceivedP1)?.AttackPower??0));
    internal int LastGuard(int seat)=>Guard?.Contact?.Defender==seat?Frame:Previous?.LastGuard(seat)??-1;
    internal SourceActualHit? LastHit(int seat)=>(seat==0?ReceivedP1:ReceivedP2)??Previous?.LastHit(seat);
}

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasContinuous {get;private set;}
    // The opt-in body solver may reach equal fronts after the paid Helper.
    // Other hosts keep their observed separation and post-guard bounds.
    internal float MixedGap(SourceActualNeutralFrame root)=>
        HasClose && root.PrecedingHelper!=null?_frontSum:HasContinuous && root.Exchanges!=null?67.230667f:69f;
    private int _strikePriority;
    private (bool Forward,bool Back,int Ticks)[] _horizontalX=[];

    // Every command containing X in this alphabet ends on the button.
    // Retain one full authored window even after release.
    internal int AfterPunchWindow=>HasContinuous
        ?Math.Max(_horizontalX.Max(c=>c.Ticks),Math.Max(ForwardTapWindow,BackTapWindow)+1)
        :QuietFrames;

    internal bool IsolatedPunch(int frame,int forward,int back)
    {
        bool Recent(int last,int ticks)=>last>=0 && frame-last<=ticks;
        if(!HasContinuous)return !Recent(forward,QuietFrames) && !Recent(back,QuietFrames);
        // Require a neutral gap beyond both dash windows. Any remaining
        // multi-key command must lack at least one required direction.
        return !Recent(forward,ForwardTapWindow+1) && !Recent(back,BackTapWindow+1) &&
            !_horizontalX.Any(c=>(!c.Forward || Recent(forward,c.Ticks)) &&
                                (!c.Back || Recent(back,c.Ticks)));
    }

    /// <summary>Opt in to standing exchanges. The Q138 parser keeps its terminal guard
    /// and single-hit behavior, including its original checkpoint schema.</summary>
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseContinuousSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,byte[] session,byte[] commands)
    {
        var (a,b)=ParseParentCastSession(pair,subject,peer,cast,recovery,session);
        static int Priority(byte[] input)
        {
            using var doc=JsonDocument.Parse(input);
            var def=doc.RootElement.GetProperty("states").EnumerateArray()
                .Single(s=>s.GetProperty("state").GetInt32()==200).GetProperty("controllers").EnumerateArray()
                .Single(c=>c.GetProperty("kind").GetString()=="hitdef").GetProperty("effect").GetProperty("payload");
            var fields=def.GetProperty("priority").GetString()!.Split(',',StringSplitOptions.TrimEntries);
            if(fields.Length!=2 || !fields[1].Equals("Hit",StringComparison.OrdinalIgnoreCase) ||
               !int.TryParse(fields[0],out int priority) || priority is <1 or >7 ||
               def.TryGetProperty("unhittabletime",out _) || def.TryGetProperty("p1stateno",out _) ||
               def.TryGetProperty("p2stateno",out _))
                throw new ArgumentException("Unproved competing attack.");
            return priority;
        }
        a._strikePriority=Priority(subject);
        b._strikePriority=Priority(peer);
        if(a._strikePriority!=b._strikePriority)throw new ArgumentException("Unequal attack priority.");
        using var proof=JsonDocument.Parse(commands);
        if(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(commands))!=
           "F1B95A08F6FDAC0EEDBD5458CBE5420C55077E903292731AFDB4A440EA30BF80")
            throw new ArgumentException("Unverified horizontal commands.");
        var roots=proof.RootElement.GetProperty("roots");
        void Link(SourceActualNeutralProgram owner,byte[] program,int index)
        {
            var root=roots[index];
            if(!System.Security.Cryptography.SHA256.HashData(program).AsSpan()
                    .SequenceEqual(Convert.FromHexString(root.GetProperty("program").GetString()!)))
                throw new ArgumentException("Command owner drift.");
            owner._horizontalX=root.GetProperty("windows").EnumerateArray()
                .Select(c=>(c.GetProperty("forward").GetBoolean(),c.GetProperty("back").GetBoolean(),
                            c.GetProperty("ticks").GetInt32())).ToArray();
            owner.HasContinuous=true;
        }
        Link(a,subject,0);
        Link(b,peer,1);
        return (a,b);
    }

    private static SourceActualHit? LastOrdinaryHit(SourceActualNeutralFrame root)
    {
        int seat=Seat(root);
        var normal=root.Session?.LastOrDefault(h=>h.Boundary.Defender==seat);
        var mutual=root.Exchanges?.LastHit(seat);
        return mutual!=null && (normal==null || mutual.Boundary.Frame>normal.Boundary.Frame)?mutual:normal;
    }

    // Retire only after the second owner has really returned. The faster
    // receiver continues to run its idle program while the slower one recovers.
    private static void RetireExchange(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        ref SourceActualNeutralFrame a,ref SourceActualNeutralFrame b,int frame)
    {
        SourceExchange entry;
        if((a.Block??b.Block) is {ReturnFrame:>=0,Contact:{} c} guard)
        {
            var owner=c.Attacker==0?first:second;
            var attacker=c.Attacker==0?a:b;
            var receiver=c.Attacker==0?second:first;
            receiver.ValidateBlock(c.Attacker==0?b:a,guard,frame,owner,attacker);
            entry=new(c.Frame,frame-1,a.Exchanges,guard,attacker.PositionX,owner._attackPower/2,owner._receivePower/2);
        }
        else if(a.Hit is {Origin.Mutual:true,Clock.Reaction.TerminalRequested:true} left &&
                b.Hit is {Origin.Mutual:true,Clock.Reaction.TerminalRequested:true} right)
            entry=new(left.Boundary.Frame,frame-1,a.Exchanges,ReceivedP1:left,ReceivedP2:right);
        else return;
        a=a with{Block=null,Hit=null,Exchanges=entry};
        b=b with{Block=null,Hit=null,Exchanges=entry};
        CheckExchanges(first,second,new(a,b,default,frame));
    }

    private static int CheckExchanges(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair)
    {
        var a=pair.P1;
        var b=pair.P2;
        int last=a.PrecedingHelper!.ReturnFrame;
        if(a.Exchanges!=b.Exchanges || ContactCount(a)>first.MixedLimit ||
           !(a.Session??[]).SequenceEqual(b.Session??[]))
            throw new ArgumentException("Unpaired contact ledger.");
        int before=pair.Frame;
        for(var e=a.Exchanges;e!=null;e=e.Previous)
        {
            if(e.Frame<=a.PrecedingHelper.ReturnFrame || e.End>=before || e.End<=e.Frame ||
               (a.Session??[]).Any(h=>h.Boundary.Frame<=e.End &&
                    h.Boundary.Frame+1+h.Clock.ActiveTicks>=e.Frame))
                throw new ArgumentException("Overlapping contact epochs.");
            if(e.Guard!=null)
            {
                if(e.Guard.Contact is not {} contact || contact.Attacker is not(0 or 1) ||
                   contact.Defender!=1-contact.Attacker || contact.Frame!=e.Frame ||
                   e.Guard.ReturnFrame!=e.End || !e.Guard.Released || e.ReceivedP1!=null || e.ReceivedP2!=null)
                    throw new ArgumentException("Invalid guard history.");
                var left=first;
                var right=second;
                if(first.HasReselect)SelectHistorical(ref left,ref right,contact);
                var owner=contact.Attacker==0?left:right;
                var receiver=contact.Attacker==0?right:left;
                var d=contact.Attacker==0?b:a;
                var s=contact.Attacker==0?a:b;
                receiver.VerifyGuardReturn(owner,d,s,e);
            }
            else
            {
                if(e.ReceivedP1 is not {Clock.Reaction.TerminalRequested:true} l ||
                   e.ReceivedP2 is not {Clock.Reaction.TerminalRequested:true} r ||
                   e.Frame!=l.Boundary.Frame || e.AttackerX!=0 || e.Earned!=0 || e.Given!=0 ||
                   e.End!=e.Frame+1+Math.Max(l.Clock.ActiveTicks,r.Clock.ActiveTicks))
                    throw new ArgumentException("Invalid trade history.");
                VerifyMutual(first,second,pair,l,r,false);
            }
            last=Math.Max(last,e.End);
            before=e.Frame;
        }
        return last;
    }

    private void VerifyGuardReturn(SourceActualNeutralProgram owner,SourceActualNeutralFrame receiver,
        SourceActualNeutralFrame attacker,SourceExchange e)
    {
        var g=e.Guard!;
        if(e.Earned!=owner._attackPower/2 || e.Given!=owner._receivePower/2 ||
           g.Impact!=null || g.Pose!=null || !float.IsFinite(F(e.AttackerX)) || Math.Abs(F(e.AttackerX))>600)
            throw new ArgumentException("Guard payout drift.");
        var body=_standingGuard!;
        var clock=body.Impact.Enter(false,receiver.Facing);
        int frame=e.Frame;
        SourceCommonGuardStep pose;
        while(true)
        {
            if(++frame>e.End)throw new ArgumentException("Truncated guard slide.");
            var hit=body.Impact.Step(clock,false,false);
            clock=hit.After;
            if(hit.Reaction.ReturnState is not {} exit)continue;
            pose=body.Pose.FromHitReturn(clock.Reaction,exit,false,false,false);
            break;
        }
        int stop=g.WalkForward?e.End-1:e.End;
        while(pose.ReturnState==null && frame<stop)
        {
            frame++;
            pose=body.Pose.Step(pose.After,false,false,false);
        }
        if(frame!=stop || (g.WalkForward?pose.ReturnState!=null ||
            pose.After is not {State:140,Control:true} || pose.After.ControlTick+1!=Duration(pose.After.Animation):
            pose.ReturnState!=0))throw new ArgumentException("Guard release time drift.");
        int age=e.End-g.StartFrame+2-(owner._pause-1)-owner.Duration(owner.AttackState);
        int state=g.WalkForward?20:0;
        uint velocity=g.WalkForward?_walk.StandMotion(_walk.ForwardBits).VelocityAfterX:0;
        ValidateBlock(receiver with{State=state,Animation=state,Time=1,VelocityX=velocity,PreviousState=140,Block=g,Attack=null,Hit=null},g,e.End+1,owner,
            attacker with{State=0,Time=age,VelocityX=0,PreviousState=owner.AttackState,ContactFreeze=0,
                PositionX=e.AttackerX,Attack=null,Hit=null,Block=null});
    }
}
