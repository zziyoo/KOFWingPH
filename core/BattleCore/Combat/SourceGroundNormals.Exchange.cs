using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // The older round host reserves 32 units on each side. After an ordered
    // hit the defender can slide inside that reserve without its *body*
    // reaching the edge. Keep a full body plus one unit on the stage. A
    // walk, turn, guard, throw, corner push or competing body has no grant.
    internal int GroundInteriorMargin(SourceActualNeutralHostState h,SourceActualNeutralHostState other)
    {
        if(_session?.Ground?.Moves.BorrowOwner!=null&&h.OwnedRound is {Foreign:true} b&&
           (b.BorrowedNormal!=null||b.Match?.BorrowHistory?.LastOrDefault() is {} end&&end.Cursor.PositionX==h.Root.PositionX))return 0;
        if(_session?.Ground?.Moves is not {Identity:SourceGroundNormals.ExchangeDigest} moves||
           h.OwnedRound is not {Foreign:false,Guard:null,GuardHit:null,Duel:{OriginSite:>0} origin} d||
           other.OwnedRound is not {Foreign:true,Match.Normals:{} bank} opponent||
           bank.Contacts.LastOrDefault() is not {Guarded:false,Site:{} site} contact||
           contact.Frame!=opponent.LastContact||contact.State!=origin.OriginState||site.Line!=origin.OriginSite||
           !moves.Ordered(false,contact.State)||h.Root.Facing!=-other.Root.Facing||
           other.Root.VelocityX!=0||other.Root.State!=0&&other.Root.State!=contact.State||
           d.Reaction!=null&&(h.Root.State is not (5000 or 5001)||F(h.Root.VelocityX)>0)||
           d.Reaction==null&&(h.Root.VelocityX!=0||h.Root.State!=0&&
                !(moves.Supports(true,h.Root.State)&&moves.Posture(true,h.Root.State)=="S")))
            return 32;
        return Math.Max(SourceFront,SourceBack)+1;
    }

    // Opt in on the complete two-owner match. Neither the Q92 input schema,
    // the old no-contact product nor a pause checkpoint grants this authority.
    public static SourceActualNeutralProgram ParseGroundExchangeSession(
        byte[] battle,byte[] root,byte[] motion,byte[] mixed,byte[] peer,byte[] session,
        byte[] roll,byte[] match,byte[] knockout,byte[] victory,byte[] jump,byte[] air,
        byte[] ownedKnockout,byte[] peerVictory,byte[] commands,byte[] normals,byte[] crouch,
        byte[] special,byte[] grapple,byte[] recovery,byte[] rootThrow,byte[] flight,byte[] landing,
        byte[] exchange)
    {
        var program=ParsePauseSession(battle,root,motion,mixed,peer,session,roll,match,knockout,
            victory,jump,air,ownedKnockout,peerVictory,commands,normals,crouch,special,grapple,
            recovery,rootThrow,flight,landing);
        var ground=program._session!.Ground!;
        ground.Moves.LinkExchange(exchange,crouch,ground.Targets);
        return program;
    }
}

internal sealed partial class SourceGroundNormals
{
    internal const string ExchangeDigest="8AC83B99605ECBF355B9B68D636AF421CC2F48903735FB51888F1B9B7B3B96A4";
    private int _peerFront,_ownedFront;
    internal bool Ordered(bool own,int state)=>_moves.TryGetValue((own,state),out var m)&&m.Ordered;

    internal void LinkExchange(byte[] wire,byte[] crouch,Dictionary<(bool,int),int> targets)
    {
        ArgumentNullException.ThrowIfNull(wire);
        if(Identity!=Digest||Convert.ToHexString(SHA256.HashData(wire))!=ExchangeDigest)
            throw new ArgumentException("Unproved ordered normal product.");
        using var doc=JsonDocument.Parse(wire);
        var d=doc.RootElement;
        var authority=d.GetProperty("authority");
        if(Text(authority,"normals").ToUpperInvariant()!=Digest||
           Text(authority,"crouch").ToUpperInvariant()!=SourceCrouch.Digest||
           Text(authority,"commands").ToUpperInvariant()!=SourceActualNeutralProgram.CommandsDigest)
            throw new ArgumentException("Unlinked ground dependencies.");
        int Front(bool own)
        {
            var b=d.GetProperty(own?"owned":"peer");
            if(Text(b,"archive")!=Archive(own)||Int(b,"weight")!=100||Int(b,"pushFactor")!=1||
               Int(b,"front")<1||Int(b,"height")<1)
                throw new ArgumentException("Unlinked push profile.");
            return Int(b,"front");
        }
        _peerFront=Front(false);
        _ownedFront=Front(true);
        if(_peerFront+_ownedFront+1!=MinimumGap)throw new ArgumentException("Front width mismatch.");
        using var target=SourceCrouch.Open(crouch);
        foreach(var row in target.RootElement.GetProperty("owned").GetProperty("reactions").EnumerateArray())
            _tracks.Add((true,Int(row,"action")),new(row,reaction:true));

        foreach(var row in d.GetProperty("moves").EnumerateArray())
        {
            int state=Int(row,"state");
            int action=int.Parse(Text(row.GetProperty("header"),"anim"),CultureInfo.InvariantCulture);
            var air=new Track(row.GetProperty("track"));
            var move=new Move(false,row,action,air,_peerDistance,_attackMul,_receiveMul,ordered:true);
            // Q92 authenticated a missing terminal hit-spark sprite. Consume the authored
            // FX lifetime only. No missing sprite is substituted or marked drawable.
            if(!targets.TryGetValue((false,move.Entry),out int dest)||dest!=state||move.Type!="S"||
               move.Return!=0||move.Sites.Values.Any(h=>h.GuardFlag!="ma"||h.Fall||h.P2State!=0||
                SparkDuration(false,h.Payment.Spark)<=0||!SparkComplete(false,h.Payment.GuardSpark)))
                throw new ArgumentException("Unproved route, target or spark for ordered normal.");
            _tracks.Add((false,action),air);
            _moves.Add((false,state),move);
        }
        Identity=ExchangeDigest;
    }

    // The native width controller changes player and edge widths for this
    // action only. Player push precedes attack collision. Remain strictly
    // inside the stage, with ordered centres, unit scale and equal mass.
    internal void ApplyWidth(ref SourceActualNeutralFrame actor,ref SourceActualNeutralFrame target,int front)
    {
        int sign=actor.Facing;
        float x=Float(actor.PositionX),y=Float(target.PositionX);
        int reach=checked(_peerFront+front);
        if(!Ordered(false,actor.State)||!Owner(false,actor)||!Owner(true,target)||
           target.Facing!=-sign||target.State is not(0 or 20 or 120 or 130 or 131)||
           target.Attack!=null||actor.Attack?.ActivatedFrame!=null||
           (IsSweep(false,actor.State)?(y-x)*sign<MinimumGap:(y-x)*sign<=Math.Max(reach,_ownedFront))||Math.Abs(x)+reach>=160||Math.Abs(y)+_ownedFront>=160)
            throw new ArgumentException("Unproved width, wall or competing body.");
        float overlap=((x+sign*reach)-(y-sign*_ownedFront))*sign;
        if(overlap<=0)return;
        var a=Body(false,actor.State).Air.At(actor.AirTime,false);
        var b=_tracks[(true,target.Animation)].At(target.AirTime,false);
        if(!Overlap(actor,target,a,b))return;
        float displacement=sign*(overlap*.5f);
        if(Math.Abs(x-displacement)+reach>=160||Math.Abs(y+displacement)+_ownedFront>=160)
            throw new ArgumentException("Unlinked width edge correction.");
        actor=actor with{PositionX=BitConverter.SingleToUInt32Bits(x-displacement)};
        target=target with{PositionX=BitConverter.SingleToUInt32Bits(y+displacement)};
    }

    private static bool Overlap(SourceActualNeutralFrame actor,SourceActualNeutralFrame target,Box[] src,Box[] dst)
    {
        foreach(var a in src)
        foreach(var b in dst)
        {
            if(a.Bottom<b.Top||b.Bottom<a.Top)continue;
            var x=a.World(actor);
            var y=b.World(target);
            if(x.Right>=y.Left&&y.Right>=x.Left)return true;
        }
        return false;
    }

    // Reconstruct each body's *local* clock: an activation advances once
    // even if it misses. Only actual contacts insert pause between sites.
    // The time of the previous contact (not total pause) drives MoveContact.
    private static int CheckSites(Move m,int entry,IReadOnlyList<SourceNormalContact> contacts,
        int now,SourceActualNeutralFrame? live,int frozen=0,int moveContact=0,bool guarded=false)
    {
        int elapsed=live?.Time??m.Air.Duration;
        int next=0,paused=0,last=-1,site=m.Site,pause=0;
        int? activation=null;
        bool blocked=false,spent=false;
        foreach(var (line,tick) in m.Activations)
        {
            if(tick>=elapsed)break;
            var row=m.Rows.EnumerateArray().Single(r=>Int(r,"line")==line);
            int contact=last<0?0:tick-last;
            if(!m.Enabled(row,tick,0,1,null,contact,blocked))continue;
            site=line;
            activation=checked(entry+tick+paused);
            spent=false;
            if(next==contacts.Count||contacts[next].Site!.Value.Line!=line)continue;
            var item=contacts[next++];
            int at=item.Frame-entry-paused;
            if(item.State!=m.State||item.Site!=new SourceNormalSite(entry,line,activation.Value)||
               at<tick||at>=elapsed||at<=last||item.Frame>=now||m.Air.At(at+1,true).Length==0||
               m.Activations.Any(candidate=>candidate.Tick>tick&&candidate.Tick<=at))
                throw new ArgumentException("Wrong site, contact epoch or AIR.");
            last=at;
            spent=true;
            blocked=item.Guarded;
            var payment=m.Sites[line].Payment;
            pause=Math.Max(0,(blocked?payment.GuardPause:payment.Pause)-1);
            paused+=pause;
        }
        if(next!=contacts.Count)throw new ArgumentException("Unreachable or duplicate HitDef.");
        if(live!=null)
        {
            int remaining=last<0?0:Math.Max(0,pause-(now-1-contacts[^1].Frame));
            if(live.Attack is not {} cursor||cursor.HitDefSite!=site||cursor.ActivatedFrame!=activation||
               cursor.HitDefActive!=(activation.HasValue&&!spent)||guarded!=blocked||
               live.ContactFreeze!=remaining||frozen!=paused-remaining||
               entry+elapsed+frozen!=now||moveContact!=(last<0?0:elapsed-last))
                throw new ArgumentException("Ordered strike, freeze or contact clock drift.");
        }
        return checked(entry+m.Air.Duration+paused);
    }

    internal void ValidateSites(SourceActualNeutralHostState actor,SourceActualNeutralHostState target)
    {
        var x=actor.OwnedRound!;
        var y=target.OwnedRound!;
        var root=actor.Root;
        var items=x.Match!.Normals!.Contacts;
        var duel=y.Duel!;
        var latest=items.LastOrDefault();
        if(duel.OriginSite!=(latest.Frame==x.LastContact?latest.Site?.Line??0:0)||
           Ordered(y.Foreign,duel.OriginState)!=(duel.OriginSite>0))
            throw new ArgumentException("Receiver has lost its activation owner.");
        int end=x.Match.Clock.StartFrame-1;
        SourceNormalFilter? expected=null;
        foreach(var group in items.Where(r=>r.Site.HasValue).GroupBy(r=>r.Site!.Value.Entry))
        {
            var first=group.First();
            int entry=group.Key;
            if(entry<=end||entry>actor.Frame||!Ordered(!x.Foreign,first.State)||
               items.Any(r=>r.Frame>=entry&&r.Frame<=group.Last().Frame&&r.Site?.Entry!=entry))
                throw new ArgumentException("Overlapping authored actions.");
            if(root.Attack?.EntryFrame==entry&&root.State==first.State)continue;
            var move=Body(!x.Foreign,first.State);
            end=CheckSites(move,entry,group.ToArray(),actor.Frame,null);
            if(end>=actor.Frame||root.Attack?.EntryFrame<=end||items.Any(r=>r.Frame>=entry&&r.Frame<=end&&r.Site?.Entry!=entry))
                throw new ArgumentException("Ordered body cannot already have retired.");
            if(end==actor.Frame-1)
            {
                if(root.State!=move.Return||root.PreviousState!=move.State||root.Time!=1)
                    throw new ArgumentException("Ordered return was lost.");
                expected=ExpectedFilter(move,entry,move.Air.Duration,end,group);
            }
        }
        if(x.BorrowedNormal==null&&Ordered(!x.Foreign,root.State))
        {
            var cursor=root.Attack??throw new ArgumentException("Missing source activation.");
            var active=items.Where(r=>r.Site?.Entry==cursor.EntryFrame).ToArray();
            var move=Body(!x.Foreign,root.State);
            CheckSites(move,cursor.EntryFrame,active,actor.Frame,root,
                x.Duel!.AttackPauseTicks,x.MoveContact,x.Guarded);
            // Hitpause suppresses the actor's action slot. The filter set
            // *before* that collision therefore survives the entire pause.
            int issued=x.MoveContact==1?x.LastContact:actor.Frame-1;
            expected=ExpectedFilter(move,cursor.EntryFrame,root.Time-1,issued,active);
        }
        if(x.Match.Normals.Filter!=expected)
            throw new ArgumentException("Missing, stale or unowned HitBy.");
    }

    private static SourceNormalFilter? ExpectedFilter(Move move,int entry,int tick,int issued,
        IEnumerable<SourceNormalContact> contacts)
    {
        var last=contacts.LastOrDefault(c=>c.Frame<issued);
        foreach(var r in move.Rows.EnumerateArray())
        {
            if(Text(r,"kind")!="hitby"||!move.Enabled(r,tick,0,1,null,last.Site==null?0:1,last.Guarded))continue;
            return new(entry,Int(r,"line"),issued,7,Int(r.GetProperty("effect"),"time"));
        }
        return null;
    }
}
