using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal const string MatchDigest="6443AC57E432CD10E1CAACB4C9F93858A65E6B177BEEBA741C8C312AACB61E7A";
    private MatchLibrary? _match;
    internal bool HasMatch=>_match!=null;

    internal int BattleFrameLimit=>_match==null?600:_match.PeerVictory==null?SourceMatchSeat.MaxFrames:SourceMatchSeat.PeerFrames;

    public static SourceActualNeutralProgram ParsePeerVictorySession(byte[] battle,byte[] root,byte[] motion,
        byte[] mixed,byte[] peer,byte[] session,byte[] roll,byte[] match,byte[] knockout,byte[] victory,byte[] jump,
        byte[] air,byte[] ownedKnockout,byte[] peerVictory)
    {
        var p=ParseAirContactSession(battle,root,motion,mixed,peer,session,roll,match,knockout,victory,jump,air);
        var receiver=new SourceOwnedKnockout(ownedKnockout);
        var winner=new SourcePeerVictory(peerVictory);
        if(receiver.ArchiveSha256!=p._archiveSha256||receiver.AttackerArchiveSha256!=p.Foreign!._archiveSha256||winner.ArchiveSha256!=p.Foreign._archiveSha256)
            throw new ArgumentException("Mismatched lethal receiver or winner.");
        p._match=p._match! with{OwnedKo=receiver,PeerVictory=winner};
        return p;
    }

    public static SourceActualNeutralProgram ParseMatchSession(byte[] battle,byte[] root,byte[] motion,
        byte[] mixed,byte[] peer,byte[] session,byte[] roll,byte[] match,byte[] knockout,byte[] victory,byte[] jump,byte[]? air=null)=>
        ParseMatch(battle,root,motion,mixed,peer,session,roll,match,knockout,victory,jump,air,false);

    public static SourceActualNeutralProgram ParseAirContactSession(byte[] battle,byte[] root,byte[] motion,
        byte[] mixed,byte[] peer,byte[] session,byte[] roll,byte[] match,byte[] knockout,byte[] victory,byte[] jump,byte[] air)=>
        ParseMatch(battle,root,motion,mixed,peer,session,roll,match,knockout,victory,jump,air,true);

    private static SourceActualNeutralProgram ParseMatch(byte[] battle,byte[] root,byte[] motion,
        byte[] mixed,byte[] peer,byte[] session,byte[] roll,byte[] match,byte[] knockout,byte[] victory,byte[] jump,
        byte[]? air,bool contact)
    {
        if(Convert.ToHexString(SHA256.HashData(match))!=MatchDigest)
            throw new ArgumentException("Unknown source match library.");
        var p=ParseCrossingSession(battle,root,motion,mixed,peer,session,roll);
        using var doc=JsonDocument.Parse(match);
        var d=doc.RootElement;
        var lib=p._match=new(d.GetProperty("timing").Clone(),d.GetProperty("owned").Clone(),
            d.GetProperty("peer").Clone(),new(knockout),new(victory),new(jump,air,contact));
        if(contact)p._session=p._session! with{Air=lib.Jump};
        static string OwnerOf(JsonElement body)=>body.GetProperty("resources").GetProperty("archiveSha256").GetString()!;
        if(OwnerOf(lib.Owned)!=p._archiveSha256||OwnerOf(lib.Peer)!=p.Foreign!._archiveSha256||
           lib.Jump.ArchiveSha256!=p._archiveSha256||
           lib.Jump.MotionSha256!=Convert.ToHexString(SHA256.HashData(motion)).ToLowerInvariant()||
           lib.Victory.ArchiveSha256!=p._archiveSha256||lib.Victory.MeterState!=p._display!.State||
           lib.Peer.GetProperty("life").GetInt32()!=p.Foreign.SourceLife||lib.Owned.GetProperty("life").GetInt32()!=p.SourceLife)
            throw new ArgumentException("Mixed match library mismatch.");
        if(lib.Jump.HasAir)
        {
            var link=lib.Jump.AirEntry;
            int line=link.GetProperty("line").GetInt32();
            var site=p._states[-1].EnumerateArray().Single(c=>c.GetProperty("line").GetInt32()==line);
            if(lib.Jump.TargetArchive!=p.Foreign._archiveSha256||
               site.GetProperty("kind").GetString()!="changestate"||
               site.GetProperty("all").GetRawText()!=link.GetProperty("all").GetRawText()||
               site.GetProperty("groups").GetRawText()!=link.GetProperty("groups").GetRawText())
                throw new ArgumentException("Unverified aerial route or receiver.");
            p._battle!.Links.Add((-1,line,"changestate"),link);
        }
        p._battle!.Links.Add((-2,lib.Flash.GetProperty("line").GetInt32(),"helper"),lib.Flash);
        return p;
    }

    private sealed record MatchLibrary(JsonElement Timing,JsonElement Owned,JsonElement Peer,
        SourceKnockout Knockout,SourceVictory Victory,SourceJump Jump)
    {
        internal SpecialLibrary? Special {get;init;}
        internal CaptureLibrary? Capture {get;init;}
        internal GroundLibrary? Ground {get;init;}
        internal SourceOwnedKnockout? OwnedKo {get;init;}
        internal SourcePeerVictory? PeerVictory {get;init;}
        internal bool MatchOver(SourceMatchClock clock)=>Math.Max(clock.Wins,clock.PeerWins)>=T("firstTo");
        internal JsonElement Flash=>Owned.GetProperty("flash");
        internal int FlashId=>Flash.GetProperty("id").GetInt32();
        private int T(string key)=>Timing.GetProperty(key).GetInt32();
        internal SourceMatchClock Start(int number,int frame,int wins)=>new(number,frame,0,
            T("start")+T("control")+1,T("forcewintime"),T("wintime"),wins,T("slow")){Pause=Capture==null?null:new()};

        // system.go stepRoundState runs before actionPrepare, using last
        // action's assertions. No timeout, skip, dialogue or custom motif.
        internal SourceMatchClock Advance(SourceMatchClock c,SourceOwnedRound own,SourceOwnedRound peer,
            int countdown,bool ready)
        {
            if(c.Over)throw new ArgumentException("Round already complete.");
            if(countdown==0&&c.Intro>=0&&c.Pause is not {Remaining:>0})c=c with{PlayTime=c.PlayTime+1};
            if(c.Pause!=null)c=c with{Pause=c.Pause.Prepare()};
            bool reverse=own.Match!.OwnedKnockout!=null;
            var loser=reverse?own:peer;
            var winner=reverse?peer:own;
            if(loser.Damage!=(reverse?Owned:Peer).GetProperty("life").GetInt32())
                return c with{Intro=countdown,Phase=countdown>T("control")+1?0:countdown>0?1:2};
            int intro=c.Intro-1, rs4=-T("waittime");
            int award=intro==-T("hittime")?1:0;
            if(c.WinWait>0&&intro==rs4-1&&(!ready||!winner.Control||loser.Match!.Lethal?.OverKo!=true))
                intro=rs4;
            int pose=c.WinPose-(intro<rs4?1:0);
            int fade=rs4-2-T("time")+T("fade");
            if(intro==fade&&c.RoundNotOver)intro++;
            return c with{Intro=intro,Phase=intro<rs4?4:3,Wins=c.Wins+(reverse?0:award),
                PeerWins=c.PeerWins+(reverse?award:0),WinPose=pose,
                FadeTime=intro>fade?0:intro-rs4+2+T("time"),SlowTime=Math.Max(0,c.SlowTime-1),
                WinWait=pose<=0?0:Math.Max(0,c.WinWait-1),RoundNotOver=false,Over=intro<rs4-T("time")};
        }

        private JsonElement Spark(bool foreign,int action)=>
            (foreign?Peer:Owned).GetProperty("sparks").EnumerateArray().Single(x=>x.GetProperty("action").GetInt32()==action);
        private static int Lifetime(JsonElement spark)=>
            spark.GetProperty("durations").EnumerateArray().Sum(t=>t.GetInt32());

        internal SourceOwnedRound Impact(SourceOwnedRound data,int action,bool guarded,int frame)
        {
            var m=data.Match!;
            if(m.Normals?.Contacts.LastOrDefault() is {State:>0} x&&x.Frame==frame)
                return data with{Match=m with{Sparks=Array.AsReadOnly<SourceMatchSpark>(
                    [..m.Sparks,new(action,frame,Ground!.Moves.SparkDuration(!data.Foreign,action))])}};
            var spark=Spark(data.Foreign,action);
            if(spark.GetProperty("guard").GetBoolean()!=guarded)
                throw new ArgumentException("Spark owner or guard mismatch.");
            return data with{Match=m with{Sparks=Array.AsReadOnly<SourceMatchSpark>(
                [..m.Sparks,new(action,frame,Lifetime(spark))])}};
        }

        internal SourceActualNeutralHostState Restart(SourceActualNeutralProgram program,SourceActualNeutralHostState h,int skipped)
        {
            var old=h.OwnedRound!;
            var saved=old.Match!;
            var c=saved.Clock;
            if(!c.Over||MatchOver(c)||c.Number!=1)
                throw new ArgumentException("No further source round.");
            var reset=program.FirstRoundSeat(saved.StartFacing,F(saved.StartX),old.Foreign,saved.Special?.Seat??0);
            int[] vars=h.Root.Variables.ToArray();
            int count=(old.Foreign?Peer:Owned).GetProperty("persist").GetInt32();
            Array.Clear(vars,0,count);
            var root=reset.Root with{Power=h.Root.Power,Variables=Array.AsReadOnly(vars)};
            var match=reset.OwnedRound!.Match! with{Clock=Start(c.Number+1,h.Frame,c.Wins)
                with{PeerWins=c.PeerWins,PastSkippedDraws=PeerVictory==null?0:skipped},OpeningPower=root.Power};
            return reset with{Frame=h.Frame,Root=root,OwnedRound=reset.OwnedRound with{Match=match}};
        }

        // Check the clock against the receiver. Our winner always
        // recovers before the loser enters terminal state 5150.
        internal void ValidateClocks(SourceActualNeutralHostState winner,SourceActualNeutralHostState loser)
        {
            var d=winner.OwnedRound!;
            var c=d.Match!.Clock;
            var k=loser.OwnedRound!.Match!.Knockout;
            if((Ground!=null)!=(d.Match.Normals!=null)||d.Match.SweepOwner!=Ground?.Moves.SweepOwner||d.Match.BorrowOwner!=Ground?.Moves.BorrowOwner)
                throw new ArgumentException("Mismatched normal authority.");
            if(d.Match.PeerVictoryOwner!=(PeerVictory==null?null:SourcePeerVictory.Digest))
                throw new ArgumentException("Mismatched victory authority.");
            if(Jump.HasAir!=(d.Match.AirOwner!=null)||Jump.HasContact!=d.Match.AirHitFrame.HasValue)
                throw new ArgumentException("Mismatched aerial command authority.");
            if(d.Match.Jump is {Connected:false} jump&&(loser.Root.State!=0||loser.Root.VelocityX!=0||
               jump.Distance!=Bits((F(loser.Root.PositionX)-F(winner.Root.PositionX))*winner.Root.Facing)))
                throw new ArgumentException("Opponent moved during vertical jump.");
            if(d.Match.AirHitFrame is >=0 and int edge)
            {
                var r=loser.OwnedRound;
                int age=winner.Frame-edge-1;
                int pause=Jump.AirHit.Pause-1;
                if(d.Match.Jump is {Connected:true} j&&
                      (age!=j.ActiveTicks-j.ContactTick+j.FrozenTicks||d.LastContact!=edge)||
                   (r.Duel!.OriginState==600)!=(d.LastContact==edge)||
                   age<pause&&d.Match.Jump?.Connected!=true||
                   (d.LastContact==edge||Ground==null)&&winner.Root.ContactFreeze!=Math.Max(0,pause-age)||
                   d.LastContact==edge&&(r.Duel is not {OriginPrevious:50,StruckState:0,StruckVelocityX:0}||
                     (r.Reaction?.ActiveTicks??-1)!=(age<=Jump.AirHit.Shake+Jump.AirHit.GroundHitTime+1?age:-1)))
                    throw new ArgumentException("Unreachable airborne contact history.");
            }
            else if(d.Match.Jump?.Connected==true||loser.OwnedRound.Duel!.OriginState==600)
                throw new ArgumentException("Missing airborne receipt.");
            bool reverse=d.Match.OwnedKnockout!=null;
            if(reverse)
            {
                k=d.Match.OwnedKnockout;
                (winner,loser)=(loser,winner);
                d=winner.OwnedRound!;
            }
            int elapsed=Math.Max(0,(k?.ActiveTicks??0)-1);
            int wait=T("waittime");
            int poses=k?.OverKo==true?Math.Max(0,Math.Min(elapsed-wait,loser.Root.Time-1)):0;
            int pose=T("wintime")-poses;
            if(elapsed==0)
            {
                if(c.Intro<0||c.Number>1&&c.Intro!=Math.Max(0,T("start")+T("control")+1-(winner.Frame-c.StartFrame)))
                    throw new ArgumentException("Unproved source countdown.");
            }
            else
            {
                int beforeFade=T("time")+1-T("fade");
                int freeTicks=Math.Max(0,poses-beforeFade);
                // The assertion is consumed before the next root action.
                int held=Math.Clamp(T("wintime")+(reverse?PeerVictory!.HoldTicks:Victory.HoldTicks)-beforeFade,0,freeTicks);
                if(c.Intro!=-Math.Min(elapsed,wait)-poses+held||d.LastContact!=winner.Frame-2-elapsed||
                    loser.OwnedRound.Duel is not {OriginState:200,OriginPrevious:0,StruckState:0,StruckVelocityX:0})
                    throw new ArgumentException("Unreachable post-round timer or lethal receipt.");
            }
            int fade=-wait-2-T("time")+T("fade");
            if(c.FadeTime!=(c.Intro>fade?0:c.Intro+wait+2+T("time"))||
                c.SlowTime!=Math.Max(0,T("slow")-elapsed)||c.WinPose!=pose||c.WinWait!=(pose<=0?0:Math.Max(0,T("forcewintime")-elapsed)))
                throw new ArgumentException("Unreachable victory timer.");
        }

        internal SourceMatchDefense Defense(SourceActualNeutralFrame f,SourceOwnedRound d)
        {
            // A collision already queued the new state, but its first action
            // and the on-hit defence update have not run at that boundary.
            bool incoming=d.Reaction is {ActiveTicks:0}||d.Sweep is {ActiveTicks:0}||d.GuardHit is {ActiveTicks:0}||
                d.Match!.OwnedKnockout is {ActiveTicks:0};
            var owner=f.Owned!;
            uint fall=d.Sweep?.Cursor.FallCount==1?OwnedKo!.FallDefense:
                d.Match!.Special?.Recovery?.FallCount==1?Special!.Landing.FallDefense:
                d.Match!.OwnedKnockout!=null&&f.State is 5100 or 5101 or 5110 or 5150
                ?OwnedKo!.FallDefense:Bits(1);
            float active=!owner.DefenseMulDelay||!incoming&&MoveType(f,d)=="H"?F(owner.CustomDefense):1;
            return new(Bits(100f*active*F(fall)/100f),fall);
        }

        internal void Validate(SourceActualNeutralHostState h,int seat)
        {
            var d=h.OwnedRound!;
            var m=d.Match!;
            var f=h.Root;
            int prior=-1;
            if(m.LastDown< -1||m.LastDown>=h.Frame||m.Sparks.Count>d.Hits+d.Blocks)
                throw new ArgumentException("Unproved input or spark history.");
            foreach(var spark in m.Sparks)
            {
                bool special=m.Special?.Attack?.Contacts.Any(x=>x.Frame==spark.Birth)==true;
                var normal=m.Normals?.Contacts.SingleOrDefault(x=>x.Frame==spark.Birth);
                if(normal is {State:>0} item)
                {
                    var h0=Ground!.Moves.Receipt(!d.Foreign,item).Payment;
                    if(spark.Action!=(item.Guarded?h0.GuardSpark:h0.Spark))
                        throw new ArgumentException("Normal spark mismatch.");
                }
                if(spark.Birth<=prior||spark.Birth<m.Clock.StartFrame||spark.Birth>d.LastContact||
                   h.Frame-spark.Birth>spark.Duration||spark.Duration!=(special?Special!.Body.Lifetime(spark.Action):normal is {State:>0}?
                       Ground!.Moves.SparkDuration(!d.Foreign,spark.Action):Lifetime(Spark(d.Foreign,spark.Action))))
                    throw new ArgumentException("Invalid active spark.");
                prior=spark.Birth;
            }
            if(d.LastContact>=0&&h.Frame-d.LastContact<=12&&prior!=d.LastContact&&m.Capture?.Receipt?.Acquired!=d.LastContact&&
                m.Special?.Attack?.Contacts.Any(x=>x.Frame==d.LastContact&&x.Guarded&&
                h.Frame-x.Frame>Special!.Body.Lifetime(Special.Body.Guard(x.Site).Payment.GuardSpark))!=true)
                throw new ArgumentException("Missing recent spark.");
            if(m.Knockout is {} ko)Knockout.Validate(f,ko);
            if(m.Defense!=null&&(d.Foreign||OwnedKo==null||m.Defense!=Defense(f,d)))
                throw new ArgumentException("Delayed or falling defence drift.");
            if(m.OwnedKnockout is {} fatal)
            {
                if(OwnedKo==null)throw new ArgumentException("Missing owned KO body.");
                // ExplodId validates and reconstructs the complete body.
                if(m.KoExplod!=OwnedKo.ExplodId(f,fatal,MatchOver(m.Clock)))
                    throw new ArgumentException("Drifting landing effect.");
            }
            if(m.Jump is {} jump)
            {
                Jump.Validate(f,jump);
                if(jump.Air is {} air&&(h.Punch!.LastPressFrame!=h.Frame-jump.ActiveTicks-jump.FrozenTicks+air.EntryTick||
                    h.Punch.Held!=(h.Punch.LastPressFrame==h.Frame-1)||air.HitDefActive!=(f.State==600&&!jump.Connected)))
                    throw new ArgumentException("Aerial input or activation drift.");
            }
            if(!d.Foreign)
            {
                Victory.ValidateDisplay(seat,f.Owned!.DisplayIds,f.Power,m.Clock.Phase,f.State);
                if(m.OwnedKnockout!=null)return;
                if(f.State is 181 or 182)Victory.Validate(f);
                if((f.State is 181 or 182)!=(m.Clock.WinPose<=0)||
                   m.Clock.WinPose<=0&&(f.Time!=1-m.Clock.WinPose||m.Clock.RoundNotOver!=(f.Time<=Victory.HoldTicks)))
                    throw new ArgumentException("Drifting source win pose.");
            }
            else if(m.Knockout==null&&m.Clock.WinPose<=0)
            {
                if(PeerVictory==null||f.State!=184||f.Time!=1-m.Clock.WinPose||
                    m.Clock.RoundNotOver!=(f.Time<=PeerVictory.HoldTicks))
                    throw new ArgumentException("Drifting peer victory.");
                PeerVictory.Validate(f);
            }
        }
    }

    internal void ValidateMatch(SourceActualNeutralHostState a,SourceActualNeutralHostState b)
    {
        if(_match==null)return;
        _match.Validate(a,0);
        _match.Validate(b,1);
        if(a.OwnedRound!.Foreign)_match.ValidateClocks(b,a);else _match.ValidateClocks(a,b);
    }

    private void PrepareMatch(ref SourceActualNeutralHostState a,ref SourceActualNeutralHostState b,int remaining,out int phase)
    {
        var x=a.OwnedRound!.Foreign?b:a;
        var y=a.OwnedRound.Foreign?a:b;
        var previous=x.OwnedRound!.Match!.Clock;
        bool reverse=x.OwnedRound.Match.OwnedKnockout!=null;
        var clock=_match!.Advance(previous,x.OwnedRound,y.OwnedRound!,remaining,(reverse?y:x).Root.State==0);
        phase=clock.Phase;
        SourceActualNeutralHostState Prepare(SourceActualNeutralHostState h)
        {
            var d=h.OwnedRound!;
            var f=h.Root;
            if(clock.Phase==2&&d.Countdown>0&&f.State==_match.Owned.GetProperty("heldEntry").GetInt32()
               &&!d.Foreign&&clock.Number>1)
                f=f with{PreviousState=f.State,State=0,Time=0};
            if(clock.Phase==4&&previous.Phase!=4)d=d with{Control=false};
            if(clock.WinPose==0&&d.Foreign==reverse)
            {
                if(f.State!=0||f.Attack!=null)throw new ArgumentException("Unproved forced victory interruption.");
                f=f with{State=180,PreviousState=f.State,Time=0};
            }
            var m=d.Match!;
            if(m.Sparks.Count>0)
                m=m with{Sparks=Array.AsReadOnly(m.Sparks.Where(s=>h.Frame-s.Birth<s.Duration).ToArray())};
            return h with{Root=f,OwnedRound=d with{Match=m with{Clock=clock}}};
        }
        a=Prepare(a);b=Prepare(b);
    }

    private sealed partial class RoundPass
    {
        internal SourceActualNeutralFrame AdvancePeerWin(SourceActualNeutralFrame f,HashSet<string> input,
            List<SourceActualRequest> trace)
        {
            var m=Data.Match!;
            if(!Data.Foreign||m.Clock.WinPose>0||peer().Match!.OwnedKnockout?.OverKo!=true)
                throw new ArgumentException("Unproved peer win transition.");
            bool hold=program._match!.PeerVictory!.Step(ref f,seat,random,trace,input);
            Data=Data with{Match=m with{Clock=m.Clock with{RoundNotOver=hold}}};
            return f;
        }

        internal SourceActualNeutralFrame AdvanceKo(SourceActualNeutralFrame f,List<SourceActualRequest> trace)
        {
            var m=Data.Match!;
            var cursor=program._match!.Knockout.Step(ref f,m.Knockout!,seat,trace);
            Data=Data with{Match=m with{Knockout=cursor}};
            return f;
        }

        internal SourceActualNeutralFrame ReturnEntry(SourceActualNeutralFrame f,List<SourceActualRequest> trace)
        {
            foreach(var site in program._match!.Peer.GetProperty("returnEntry").EnumerateArray())
            {
                int line=site.GetProperty("line").GetInt32();
                switch(site.GetProperty("kind").GetString())
                {
                    case "remappal":
                        var x=site.GetProperty("source");var y=site.GetProperty("dest");
                        trace.Add(new(seat,f.State,line,"aux"){Aux=new("remappal",line,x[0].GetInt32(),
                            x[1].GetInt32(),y[0].GetInt32(),y[1].GetInt32())});
                        break;
                    case "changestate":return f with{State=site.GetProperty("target").GetInt32(),PreviousState=f.State,Time=0};
                    default:throw new ArgumentException("Unlinked return controller.");
                }
            }
            throw new ArgumentException("Missing return entry.");
        }

        internal void StepFlash()
        {
            var m=Data.Match!;
            var lib=program._match!;
            int age=m.FlashTime;
            if(age<0||Data.Foreign)throw new ArgumentException("Invalid victory helper slot.");
            foreach(var row in lib.Flash.GetProperty("controllers").EnumerateArray())
            {
                int line=row.GetProperty("line").GetInt32();
                switch(row.GetProperty("kind").GetString())
                {
                    case "envcolor":
                        var test=row.GetProperty("test");
                        if(test.TryGetProperty("at",out var at)?age==at.GetInt32():
                            age<test.GetProperty("until").GetInt32()&&age%test.GetProperty("mod").GetInt32()==test.GetProperty("residue").GetInt32())
                        {
                            var rgb=row.GetProperty("rgb");
                            Aux(lib.FlashId,line,"envcolor",rgb[0].GetInt32(),rgb[1].GetInt32(),rgb[2].GetInt32(),row.GetProperty("time").GetInt32());
                        }
                        break;
                    case "destroyself":
                        if(round<row.GetProperty("first").GetInt32()||round>row.GetProperty("last").GetInt32())
                        {
                            Aux(lib.FlashId,line,"destroyself",lib.FlashId);
                            Data=Data with{Match=m with{FlashTime=-1}};
                            return;
                        }
                        break;
                    default:throw new ArgumentException("Unlinked victory helper controller.");
                }
            }
            Data=Data with{Match=m with{FlashTime=age+1}};
        }
    }
}
