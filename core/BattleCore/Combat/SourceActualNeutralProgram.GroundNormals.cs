using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal const string CommandsDigest="C4D234DCF5FB1DB7B381AB73D35C27BCBC3E6AED8A5EF57887E763F69FE877DF";

    public static SourceActualNeutralProgram ParseGroundNormalSession(byte[] battle,byte[] root,byte[] motion,
        byte[] mixed,byte[] peer,byte[] session,byte[] roll,byte[] match,byte[] knockout,byte[] victory,
        byte[] jump,byte[] air,byte[] ownedKnockout,byte[] peerVictory,byte[] commands,byte[] normals,byte[] crouch,byte[]? multiWhiff=null)
    {
        var p=ParsePeerVictorySession(battle,root,motion,mixed,peer,session,roll,match,knockout,victory,
            jump,air,ownedKnockout,peerVictory);
        var ground=new GroundLibrary(p,commands,normals,crouch,multiWhiff);
        p._session=p._session! with{Ground=ground};
        p._match=p._match! with{Ground=ground};
        return p;
    }

    // The same -1 sites that execute every frame also decide which new
    // bodies to enter. The key map only supplies command names.
    private sealed class GroundLibrary
    {
        internal readonly SourceGroundNormals Moves;
        internal readonly SourceCrouch Crouch;
        internal readonly SourceNormalReceiver Receiver;
        internal readonly Dictionary<(bool,int),int> Targets=[];
        internal readonly Dictionary<(bool,int),string> Buttons=[];
        private readonly Dictionary<bool,Dictionary<string,string>> keys=[];

        internal GroundLibrary(SourceActualNeutralProgram p,byte[] commands,byte[] normals,byte[] crouch,byte[]? multiWhiff=null)
        {
            if(Convert.ToHexString(SHA256.HashData(commands))!=CommandsDigest)
                throw new ArgumentException("Unknown command library.");
            Moves=new(normals,multiWhiff);
            Crouch=new(crouch);
            Receiver=new(crouch);
            using var doc=JsonDocument.Parse(commands);
            foreach(bool own in new[]{true,false})
            {
                var row=doc.RootElement.GetProperty("owners")[own?0:1];
                var body=own?p:p.Foreign!;
                if(row.GetProperty("archive").GetString()!=body._archiveSha256||
                   Moves.Archive(own)!=body._archiveSha256||Moves.MinimumGap!=p._session!.Contact.MinimumGap||
                   (own?Crouch.OwnedArchive:Crouch.PeerArchive)!=body._archiveSha256)
                    throw new ArgumentException("Command or body archive mismatch.");
                keys[own]=row.GetProperty("keys").EnumerateObject()
                    .ToDictionary(x=>x.Value.GetProperty("token").GetString()!,x=>x.Name);
                foreach(var c in row.GetProperty("entries").EnumerateArray())
                {
                    int line=c.GetProperty("line").GetInt32(), target=c.GetProperty("target").GetInt32();
                    var original=body._states[-1].EnumerateArray().Single(x=>x.GetProperty("line").GetInt32()==line);
                    if(original.GetProperty("kind").GetString()!="changestate"||
                       !own&&original.GetProperty("effect").GetProperty("value").GetInt32()!=target||
                       Moves.Supports(own,target)&&Moves.EntryLine(own,target)!=line||
                       new[]{"all","groups"}.Any(k=>original.GetProperty(k).GetRawText()!=c.GetProperty(k).GetRawText()))
                        throw new ArgumentException("CMD trigger or target mismatch.");
                    Targets.Add((own,line),target);
                    Buttons.Add((own,target),c.GetProperty("all").EnumerateArray()
                        .SelectMany(ButtonNames).Distinct().Single());
                }
            }

            static IEnumerable<string> ButtonNames(JsonElement node)
            {
                if(node.GetProperty("kind").GetString()=="string"&&
                   node.GetProperty("value").GetString() is ("a" or "b" or "x" or "y") and string key)
                    yield return key;
                foreach(var child in node.GetProperty("args").EnumerateArray())
                {
                    foreach(var name in ButtonNames(child))yield return name;
                }
            }
        }

        internal void Commands(HashSet<string> output,bool own,bool down,bool pressed,string? key)
        {
            var map=keys[own];
            if(down)
            {
                output.Add(map["/$D"]);
                if(pressed&&map.TryGetValue("D",out var edge))output.Add(edge);
            }
            if(key==null)return;
            output.Add(map[key]);
            output.Add(map["/$"+key]);
            if(down&&map.TryGetValue("/$D,"+key,out var chord))output.Add(chord);
        }

        internal SourceGroundHit? Incoming(bool foreign,SourceDuelSeat origin,bool blocked=false)
        {
            if(!Moves.Supports(foreign,origin.OriginState))return null;
            var hit=Moves.Hit(foreign,origin.OriginState,origin.OriginSite);
            return blocked&&Moves.IsBorrowed(foreign,origin.OriginState)?hit with{Fall=false,P2State=0}:hit;
        }
    }

    private SourceActualNeutralHostState? PrepareGround(SourceActualNeutralHostState h,
        SourceActualNeutralHostState other,InputBits raw,int phase,HashSet<string> commands)
    {
        var g=_session!.Ground!;
        var d=h.OwnedRound!;
        var m=d.Match!;
        var n=m.Normals!;
        var f=h.Root;
        bool down=raw.HasFlag(InputBits.Down);
        bool free=SourceCrouch.IsPose(f.State)&&d.Guard==null;
        bool active=d.BorrowedNormal==null&&g.Moves.Supports(!d.Foreign,f.State);
        if(!active&&!free&&raw is not(InputBits.LightKick or InputBits.HeavyKick or InputBits.HeavyPunch or InputBits.Down)
            &&(!down||(raw&~InputBits.Down) is InputBits.Left or InputBits.Right))return null;
        string? button=(raw&~InputBits.Down) switch
        {
            InputBits.None=>null,InputBits.LightPunch=>"x",InputBits.LightKick=>"a",
            InputBits.HeavyPunch=>"y",InputBits.HeavyKick=>"b",
            _=>throw new ArgumentException("Unlinked direction or chord in ground action.")
        };
        if(phase!=2||m.Lethal!=null||other.OwnedRound!.Match!.Lethal!=null||
           !active&&(!d.Control||!free&&f.State!=0||f.VelocityX!=0)||h.LastDirection!=0||
           button!=null&&(active||h.Punch!.Held||!d.Control||f.State!=(down?11:0)||
              other.Root.State!=0||!other.OwnedRound.Control||other.Root.VelocityX!=0||
              h.LastForwardFrame>=0&&h.Frame-h.LastForwardFrame<=20||
              h.LastBackFrame>=0&&h.Frame-h.LastBackFrame<=20))
            throw new ArgumentException("Unlinked ground move, cancel or input history.");
        g.Commands(commands,!d.Foreign,down,!d.Duel!.Down,button);
        // An early CtrlSet can expose a posture transition one action
        // before the attack's own ChangeState. It preempts that last body.
        if(active&&d.Control&&((n.Posture=="C")!=down))
        {
            if(f.ContactFreeze!=0)throw new ArgumentException("Frozen posture transition.");
            f=f with{State=down?10:12,PreviousState=f.State,Time=0,Attack=null};
            d=d with{MoveContact=0,Guarded=false};
        }
        else if(!active)f=g.Crouch.Prepare(f,d.Foreign,down);
        m=m with{LastDown=down?h.Frame:m.LastDown,Normals=n with{Button=button}};
        return h with{Frame=h.Frame+1,Root=f,Punch=new(button!=null,button==null?h.Punch!.LastPressFrame:h.Frame),
            OwnedRound=d with{Match=m,Intro=false,HideBar=false,ThrowImmunity=false,Duel=d.Duel! with{Down=down}}};
    }

    private sealed partial class RoundPass
    {
        internal bool IsNormal(int state)=>Data.BorrowedNormal==null&&Session?.Ground?.Moves.Supports(!Data.Foreign,state)==true;
        private SourceGroundHit? GroundIncoming=>Session?.SpecialGuard(Data)??Session?.Ground?.Incoming(Data.Foreign,Data.Duel!,Data.GuardHit!=null);
        internal int ExtraFront {get;private set;}
        internal bool BeginGround(int line,ref SourceActualNeutralFrame f,List<SourceActualRequest> output)
        {
            if(Session?.Ground is not {} g||!g.Targets.TryGetValue((!Data.Foreign,line),out int target)||
                target is 200 or 201 or 205)return false;
            // The same edge can lose the earlier special predicate and
            // select a normal. Keep the motion buffered while that body runs.
            if(!Data.Foreign&&target==220&&f.State==200&&!Data.Control&&Data.MoveContact==0&&
               Data.Match?.Capture?.Input is {Buffer:>0,Button:InputBits.LightKick} key&&key.Edge==frame&&
               Data.Match.Normals!.Button=="a"&&f.ContactFreeze==0)
            {
                Data=Data with{Control=false,Starts=Data.Starts+1,Guarded=false};
                f=f with{State=target,PreviousState=f.State,Time=0,Attack=null};
                requests.Add(new(seat,target,line,"start"));
                return true;
            }
            if(!IsNormal(target)||Data.Match!.Normals?.Button==null||!Data.Control||
                f.State is not(0 or 11)||f.Attack!=null)
                throw new ArgumentException($"Unlinked ground command at {line} targeting {target}.");
            Data=Data with{Control=false,Starts=Data.Starts+1,MoveContact=0,Guarded=false,
                Duel=Data.Duel! with{AttackPauseTicks=0}};
            f=f with{State=target,PreviousState=f.State,Time=0};
            (Data.Foreign?output:requests).Add(new(seat,target,line,"start"));
            return true;
        }

        internal bool HandlesGround(int state)=>IsNormal(state)||
            Session?.Ground!=null&&Data.Guard==null&&SourceCrouch.IsPose(state);

        internal SourceActualNeutralFrame AdvanceGround(SourceActualNeutralFrame f,SourceActualNeutralFrame enemy,
            List<SourceActualRequest> output)
        {
            var g=Session!.Ground!;
            var m=Data.Match!;
            bool own=!Data.Foreign;
            if(IsNormal(f.State))
            {
                if(f.ContactFreeze>0)
                {
                    var d=Data.Duel!;
                    Data=Data with{Duel=d with{FrozenTicks=d.FrozenTicks+1,AttackPauseTicks=d.AttackPauseTicks+1}};
                    return f with{ContactFreeze=f.ContactFreeze-1};
                }
                float gap=(F(enemy.PositionX)-F(f.PositionX))*f.Facing;
                if(g.Moves.MultiGap(own,f.State)>0&&(enemy.State!=0||enemy.Animation!=0||enemy.VelocityX!=0||
                   gap<g.Moves.MultiGap(own,f.State)||enemy.Attack!=null))
                    throw new ArgumentException("Unproved multihit stationary whiff peer.");
                int state=f.State;
                int firedEntry=f.Attack?.EntryFrame??frame;
                void Apply(int line,string kind,int first,int second)
                {
                    if(kind=="width"&&first>0&&second==0)ExtraFront=first;
                    else if(kind=="hitby"&&first==7&&second==1)
                        m=m with{Normals=m.Normals! with{Filter=new(firedEntry,line,frame,first,second)}};
                    else throw new ArgumentException("Unknown ground action effect.");
                    // Foreign roots batch their requests. Use the same body
                    // queue as HitDef, including when both fire in one slot.
                    output.Add(new(seat,state,line,"aux"){Aux=new(kind,line,first,second,0,0)});
                }
                if(g.Moves.Ordered(own,state)&&(enemy.Attack!=null||peer().Match!.Jump!=null||
                   peer().Match!.Special!.AllImmune!=0||peer().Match!.Special!.Recovery!=null||
                   enemy.State is not (0 or 20 or 120 or 130 or 131 or 140 or 150 or 151 or 152 or 153 or 5000 or 5001)&&!(g.Moves.IsSweep(own,state)&&peer().Sweep!=null)))
                    throw new ArgumentException("Unproved exchange opponent.");
                if(!g.Moves.Step(own,ref f,frame,seat,gap,random,output,Data.MoveContact,Data.Guarded,
                    BufferedNormal(f,Data,f.Attack?.EntryFrame??frame),Posture(peer()),Apply))
                {
                    Data=Data with{Control=g.Moves.Control(own,f.State,f.Time),
                        MoveContact=Data.MoveContact>0?Data.MoveContact+1:0,
                        Match=m with{Normals=m.Normals! with{Posture=g.Moves.Posture(own,f.State)}}};
                    return f;
                }
            }
            if(SourceCrouch.IsPose(f.State))f=g.Crouch.Step(f,Data.Foreign);
            Data=Data with{Control=true,MoveContact=0,Guarded=false,
                Match=m with{Normals=m.Normals! with{Posture=f.State is 10 or 11?"C":"S"}}};
            return f;
        }

        internal int PriorWalkAir(SourceActualNeutralFrame f)=>
            f.Time==0&&f.State==20&&f.PreviousState is 140 or 151&&GroundIncoming!=null?
                Session!.PeerGuard.Duration(f.Animation):0;

        private float? GroundTime(SourceActualNeutralFrame f)
        {
            if(Session?.Ground is not {} g)return null;
            if(Session.Capture is {} capture)
            {
                if(f.Animation is 1500 or 1501 or 1503 or 1504)return capture.Body.AnimTime(f.Animation,f.AirTime);
                if(Data.Foreign&&Data.Match!.Special!.Recovery!=null)return capture.Landing.AnimTime(f.Animation,f.AirTime);
                if(Data.Foreign&&Borrowed&&f.Animation is 5050 or 5052)return capture.Flight.AnimTime(f.Animation,f.AirTime);
            }
            if(Session.Special is {} special)
            {
                if(f.Animation==1010)return f.AirTime-special.Body.Duration;
                if(Borrowed&&f.Animation==5011)return g.Receiver.AnimTime(false,f.Animation,f.AirTime);
                if(f.Animation is 1012 or 1013)return special.Throw.AnimTime(f.Animation,f.AirTime);
                if(Data.Match!.Special!.Recovery!=null)return special.Landing.AnimTime(f.Animation,f.AirTime);
            }
            if(SourceCrouch.IsPose(f.Animation))return g.Crouch.AnimTime(Data.Foreign,f.Animation,f.AirTime);
            if(IsNormal(f.State)&&f.Time>0)return g.Moves.AnimTime(!Data.Foreign,f.State,f.AirTime);
            if(IsNormal(f.PreviousState)&&f.Time==0&&f.Animation==g.Moves.Animation(!Data.Foreign,f.PreviousState))
                return g.Moves.AnimTime(!Data.Foreign,f.PreviousState,f.AirTime);
            if(Data.Sweep is {} sweep&&f.Animation>=5000)
                return g.Moves.SweepReaction(Data.Foreign).AnimTime(sweep.Cursor);
            if(f.Animation>=5000&&Data.Reaction!=null&&GroundIncoming!=null)
                return g.Receiver.AnimTime(Data.Foreign,f.Animation,f.AirTime);
            return null;
        }
    }
}
