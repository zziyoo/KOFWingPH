using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal const string MixedBattleDigest="18CF4181B5E9098EA29C025670C80087E03CE69B3056B281ED5DA3C5DADB85B7";
    private sealed record MixedLibrary(SourceActualNeutralProgram Peer,SourceMixedOpening Opening,
        SourceMixedContact Contact,string Name,string Author);
    private sealed record ForeignOpeningPass(SourceMixedOpening Body,int Phase,bool Control,RoundPass? Round=null);
    private MixedLibrary? _duel;
    internal SourceActualNeutralProgram? Foreign=>_duel?.Peer;
    private int MeterBirth=>_duel==null?0:1;

    public static SourceActualNeutralProgram ParseMixedOwnedBattle(byte[] battle,byte[] root,byte[] motion,
        byte[] mixed,byte[] peer)
    {
        if(Convert.ToHexString(SHA256.HashData(mixed))!=MixedBattleDigest)
            throw new ArgumentException("Unknown first-round pair.");
        var p=ParseOwnedBattle(battle,root,motion);
        var q=ParseForeignReceiver(peer);
        using var doc=JsonDocument.Parse(mixed);
        var d=doc.RootElement;
        var opening=d.GetProperty("opening");
        var identity=opening.GetProperty("peer");
        var contact=new SourceMixedContact(d.GetProperty("contact"));
        var host=opening.GetProperty("host");
        using var own=JsonDocument.Parse(battle);
        using var other=JsonDocument.Parse(peer);
        var resources=own.RootElement.GetProperty("resources");
        foreach(string key in new[]{"name","author","airSha256","spriteSha256","soundSha256"})
            if(host.GetProperty(key).GetString()!=resources.GetProperty(key).GetString())
                throw new ArgumentException("Rival selection used another resource bank.");
        // The Q63 wire hash pins the decoded AIR text. Opening and contact
        // additionally share the exact bytes of the selected archive member.
        var target=d.GetProperty("contact").GetProperty("target");
        if(identity.GetProperty("airSha256").GetString()!=target.GetProperty("airSha256").GetString() ||
            identity.GetProperty("definitionSha256").GetString()!=other.RootElement.GetProperty("definitionSha256").GetString())
            throw new ArgumentException("Peer resource or definition mismatch.");
        if(contact.AttackerArchive!=p._archiveSha256 || contact.TargetArchive!=q._archiveSha256 ||
            contact.TargetLife!=q.SourceLife || contact.MinimumGap!=p.SourceFront+q.SourceFront+1 ||
            identity.GetProperty("archiveSha256").GetString()!=q._archiveSha256 ||
            host.GetProperty("archiveSha256").GetString()!=p._archiveSha256 ||
            host.GetProperty("definitionSha256").GetString()!=own.RootElement.GetProperty("definitionSha256").GetString() ||
            opening.GetProperty("sessionSha256").GetString()!=ForeignReceiverDigest.ToLowerInvariant())
            throw new ArgumentException("Foreign opening, contact and receiver identities disagree.");
        p._duel=new(q,new(opening),contact,identity.GetProperty("name").GetString()!,identity.GetProperty("author").GetString()!);
        var entry=d.GetProperty("entry");
        p._battle!.Links.Add((entry.GetProperty("state").GetInt32(),entry.GetProperty("line").GetInt32(),"changestate"),entry.Clone());
        var rival=opening.GetProperty("bodies").EnumerateArray().Single(b=>b.GetProperty("state").GetInt32()==193);
        p._battle.Durations.Add(193,rival.GetProperty("durations").EnumerateArray().Select(x=>x.GetInt32()).ToArray());
        return p;
    }

    internal SourceActualNeutralHostState FirstRoundSeat(int facing,float position,bool foreign,int seat=0)
    {
        var h=BattleEntry(facing,position);
        if(_duel==null)return h;
        return h with{Root=foreign?h.Root with{Owner=_duel.Peer.Owner,Owned=null}:h.Root,
            OwnedRound=new(){MixedOwner=HasRoundSession?SessionDigest:MixedBattleDigest,Foreign=foreign,
                Match=_match==null?null:new(MatchDigest,_match.Start(1,0,0),h.Root.PositionX,facing,[])
                    {Capture=_match.Capture==null?null:new(SourceRootThrow.Digest,new())
                        {HelperAllowance=foreign?0:_match.Capture.Flight.MeterAllowance},
                     Special=_match.Special==null?null:new(SourceSpecialBody.Digest,seat,seat,seat,new()),
                     Normals=_match.Ground==null?null:new(CommandsDigest,_match.Ground.Moves.Identity,SourceCrouch.Digest,null,"S",[]),
                     SweepOwner=_match.Ground?.Moves.SweepOwner,
                     BorrowOwner=_match.Ground?.Moves.BorrowOwner,
                     AirOwner=_match.Jump.HasAir?SourceJump.AirDigest:null,
                     PeerVictoryOwner=_match.PeerVictory==null?null:SourcePeerVictory.Digest,
                     OwnedKoOwner=_match.OwnedKo==null?null:SourceOwnedKnockout.Digest,
                     Defense=!foreign&&_match.PeerVictory!=null?new():null,
                     AirHitFrame=!foreign&&_match.Jump.HasContact?-1:null},
                Duel=HasRoundSession?new(facing){RollOwner=HasCrossing?SourcePeerRoll.Digest:null}:null}};
    }

    private sealed partial class RoundPass
    {
        private void ApplyIntro(IEnumerable<SourceActualRequest> events)
        {
            foreach(var e in events)
                if(e.Aux is {Kind:"intro"} flag)
                    Data=Data with{Intro=Data.Intro||flag.A!=0,HideBar=Data.HideBar||flag.B!=0};
            if(!Data.Intro)throw new ArgumentException("Rival state missing native intro assertion.");
        }

        internal SourceActualNeutralProgram? PeerProfile(int target)
        {
            if(Session==null)return null;
            var peer=program.Foreign!;
            return target==peer.AttackState?peer:target==Session.Near.AttackState?Session.Near:null;
        }

        internal SourceActualNeutralFrame ActRival(SourceActualNeutralFrame f,SourceActualNeutralFrame enemy,HashSet<string> commands)
        {
            var duel=program._duel!;
            var receiver=duel.Peer;
            if(Data.Reaction!=null)
            {
                var rx=Data.Reaction;
                var result=receiver.ActForeignReceiver(f,enemy,seat,frame,random,requests,program,ref rx,Data.Duel,commands);
                Data=Data with{Reaction=rx,Control=rx==null};
                return result;
            }
            var trace=new ActualRunTrace();
            // A currently executing body supplies AnimTime to the globals.
            // The ordered -1 AST, including its real distance guard, selects
            // any new target. A walk or contact never selects one here.
            var body=PeerProfile(f.State)??receiver;
            var next=body.ActRoot(f,enemy,commands,seat,frame,null,program.SourceFront,
                random,trace,prelude:new(duel.Opening,round,Data.Control,Session!=null?this:null));
            if(Session!=null&&next.State is not(1010 or 1012)&&f.State is not(1010 or 1012)&&!IsNormal(next.State)&&!IsNormal(f.State))
            {
                if(next.Attack is {} attack && attack.EntryFrame==frame)
                    Data=Data with{Control=false,Starts=Data.Starts+1,Cancels=Data.Cancels+(f.Attack!=null?1:0),
                        MoveContact=0,Guarded=false,Duel=Data.Duel! with{AttackPauseTicks=0}};
                else if(f.ContactFreeze>0)
                    Data=Data with{Duel=Data.Duel! with{FrozenTicks=Data.Duel.FrozenTicks+1,
                        AttackPauseTicks=Data.Duel.AttackPauseTicks+1}};
                else if(f.Attack!=null)
                    Data=Data with{Control=next.Attack==null,MoveContact=next.Attack==null||Data.MoveContact==0?0:Data.MoveContact+1};
            }
            if(f.State is 5900 or 192&&Data.Match?.Clock.Number!=2)ApplyIntro(trace.requests);
            requests.AddRange(trace.requests);
            return next;
        }
    }
}
