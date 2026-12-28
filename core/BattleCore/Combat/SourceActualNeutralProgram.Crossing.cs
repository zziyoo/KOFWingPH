using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    private SourcePeerRoll? _roll;
    internal bool HasCrossing=>_roll!=null;
    private const InputBits Chord=InputBits.LightKick|InputBits.LightPunch;

    public static SourceActualNeutralProgram ParseCrossingSession(byte[] battle,byte[] root,byte[] motion,
        byte[] mixed,byte[] peer,byte[] session,byte[] roll)
    {
        var p=ParseRoundSession(battle,root,motion,mixed,peer,session);
        var action=new SourcePeerRoll(roll);
        var entry=p.Foreign!._states[-1].EnumerateArray().Single(c=>c.GetProperty("line").GetInt32()==action.EntryLine);
        if(action.OwnArchive!=p._archiveSha256||action.PeerArchive!=p.Foreign._archiveSha256||
            entry.GetProperty("kind").GetString()!="changestate"||
            entry.GetProperty("effect").GetProperty("value").GetInt32()!=action.State||
            p._ownedMotion!.Duration(5)!=action.OwnTurnDuration||p.Foreign.Duration(5)!=action.PeerTurnDuration)
            throw new ArgumentException("Roll command or turn bank mismatch.");
        p._roll=action;
        return p;
    }

    // Animation committed for drawing on the just-completed action. This
    // differs from Ikemen's next-element cursor on the last tick of an element.
    public int CrossingDisplayElement(SourceActualNeutralHostState host)
    {
        var r=_roll??throw new ArgumentException("No crossing library.");
        if(host.OwnedRound?.Duel?.RollOwner!=SourcePeerRoll.Digest)
            throw new ArgumentException("Unrelated crossing cursor.");
        var f=host.Root;
        return f.Animation==5?r.TurnElement(host.OwnedRound.Foreign,f.AirTime):
            f.Animation==r.State&&host.OwnedRound.Foreign?r.DrawElement(f.AirTime):
            throw new ArgumentException("Expected the roll or a turn.");
    }

    private static uint RollPosition(uint x,int facing,float add,float velocity)
    {
        // PosAdd runs in the body. Velocity is integrated separately.
        x=SourceFloat32.Add(x,Bits(facing*add));
        return SourceFloat32.Add(x,Bits(facing*velocity));
    }

    private void PrepareCrossing(ref SourceActualNeutralHostState a,ref SourceActualNeutralHostState b,FrameInput input)
    {
        var r=_roll!;
        bool first=a.OwnedRound!.Foreign;
        var active=first?a:b;
        var fixedRoot=first?b:a;
        var actor=active.Root;
        var rival=fixedRoot.Root;
        var data=active.OwnedRound!;
        var peer=fixedRoot.OwnedRound!;
        var stride=data.Duel!.Crossing;
        InputBits key=first?input.Player1:input.Player2,other=first?input.Player2:input.Player1;
        bool entering=key is Chord or InputBits.SourceZ;
        if(entering)
        {
            float distance=(F(rival.PositionX)-F(actor.PositionX))*actor.Facing;
            if(stride!=null||other!=0||!data.Control||!peer.Control||actor.State!=0||rival.State!=0||
                actor.Animation!=0||rival.Animation!=0||actor.VelocityX!=0||rival.VelocityX!=0||
                active.Punch!.Held||active.LastDirection!=0||distance<34||distance>59)
                throw new ArgumentException("Unproved roll start or push geometry.");
            return;
        }
        if(stride==null)
        {
            if((actor.Animation==5||rival.Animation==5)&&(key!=0||other!=0))
                throw new ArgumentException("Unlinked command during standing turn.");
            return;
        }
        int age=input.Frame-stride.Entry;
        if(age<1||age>r.Duration+1||rival.PositionX!=stride.Opponent||rival.State!=0||!peer.Control||
            actor.Facing!=stride.Facing||key!=0||other!=0||rival.VelocityX!=0||actor.VelocityX!=0)
            throw new ArgumentException("Unproved interaction during crossing.");

        // Rebuild only the at-most-one roll's local displacement and push
        // flags. Dry evaluation issues no requests into the live queue.
        uint x=stride.Start;
        bool noPush=false;
        int turnAge=0;
        List<SourceActualRequest> dry=[];
        for(int t=0;t<age;t++)
        {
            if(SourceFloat32.RelativeXBehind(stride.Opponent,x,-stride.Facing,legacy:true))turnAge++;
            var step=r.Step(t,first?0:1,dry);
            x=RollPosition(x,stride.Facing,step.PosAddX,step.Velocity);
            noPush=step.NoPush;
        }
        bool returned=age==r.Duration+1;
        if(actor.PositionX!=x||stride.NoPush!=noPush||returned!=data.Control||
            (returned?actor.State!=0||actor.Time!=1||actor.Animation!=0||actor.AirTime!=1:
                actor.State!=r.State||actor.Animation!=r.State||actor.Time!=age||actor.AirTime!=age)||
            rival.Facing!=(turnAge==0?-stride.Facing:stride.Facing)||
            (turnAge is >0 && turnAge<=r.OwnTurnDuration?rival.Animation!=5||rival.AirTime!=turnAge:rival.Animation!=0))
            throw new ArgumentException("Crossing displacement, push flag or turn cursor drift.");

        // char.go 13889. A controlled standing root turns during command
        // update, before reading the facing-relative keys. The rolling root
        // does not acquire control until its ChangeState back to 0.
        static SourceActualNeutralHostState AutoTurn(SourceActualNeutralHostState h,SourceActualNeutralFrame enemy)
        {
            var f=h.Root;
            var d=h.OwnedRound!;
            if(!d.Control||f.State!=0||!SourceFloat32.RelativeXBehind(f.PositionX,enemy.PositionX,f.Facing,legacy:true))return h;
            return h with{Root=f with{Facing=-f.Facing,Animation=5,AirTime=0,VelocityX=SourceFloat32.Negate(f.VelocityX)},
                OwnedRound=d with{Duel=d.Duel! with{Facing=-f.Facing}}};
        }
        if(returned)active=active with{OwnedRound=data with{Duel=data.Duel with{Crossing=null}}};
        var one=AutoTurn(active,rival);
        var two=AutoTurn(fixedRoot,actor);
        a=first?one:two;b=first?two:one;
    }

    private sealed partial class RoundPass
    {
        internal SourcePeerRoll? Roll=>program._roll;
        internal bool BeginRoll(int line,int target,HashSet<string> keys,ref SourceActualNeutralFrame f,
            SourceActualNeutralFrame enemy)
        {
            if(Roll is not {} roll||target!=roll.State)return false;
            if(line!=roll.EntryLine||!Data.Foreign||!Data.Control||f.State!=0||
                !(keys.Contains("a+x")||keys.Contains("z")))
                throw new ArgumentException("Unproved roll transfer.");
            var cursor=new SourceCrossing(frame,f.PositionX,enemy.PositionX,f.Facing,false);
            Data=Data with{Control=false,Duel=Data.Duel! with{Crossing=cursor}};
            f=f with{PreviousState=f.State,State=target,Time=0,Animation=target,AirTime=0,VelocityX=0};
            requests.Add(new(seat,target,line,"start"));
            return true;
        }

        internal SourceActualNeutralFrame RollBody(SourceActualNeutralFrame f)
        {
            var roll=Roll!;
            var step=roll.Step(f.Time,seat,requests);
            if(step.Return)
            {
                Data=Data with{Control=true};
                return f with{State=0,PreviousState=f.State,Time=0};
            }
            var d=Data.Duel!;
            Data=Data with{Duel=d with{Crossing=d.Crossing! with{NoPush=step.NoPush}}};
            return f with{Time=f.Time+1,AirTime=f.AirTime+1,
                PositionX=RollPosition(f.PositionX,f.Facing,step.PosAddX,step.Velocity),
                VelocityX=Bits(roll.AfterFriction(step.Velocity))};
        }
    }
}
